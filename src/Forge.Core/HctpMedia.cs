using System.Buffers.Binary;
using System.Diagnostics;
using static Forge.Core.Formats;

namespace Forge.Core;

public sealed partial class Catalog
{
    readonly Dictionary<(bool Video,int Cue),(long Offset,int Size)> clips=new();
    readonly Dictionary<string,(int Music,int Video)> cues=new();

    readonly HashSet<int> placeholderVideos=new();
    public bool PlaceholderVideo(Entry e)=>Hctp && e.Kind=="Wrestler" &&
        cues.TryGetValue(e.MinistryLook?"72":e.Family,out var cue) && placeholderVideos.Contains(cue.Video);

    // AFS is positional. BGM003 even labels both 156 and 157 as bgm156.adx.
    void ReadAfs(long offset,int size,bool video,int bank)
    {
        Require(size>=2048,"Incomplete AFS archive");
        var toc=Read(Source,offset,2048);
        int count=I32(toc,4);
        Require(toc.AsSpan().StartsWith("AFS\0"u8) && count is >0 and <=40,"Invalid entrance AFS directory");
        int names=I32(toc,8+count*8);
        Require(names>=2048 && names<=size-count*48,"Invalid AFS name table");
        var table=Read(Source,offset+names,count*48);
        for(int i=0;i<count;i++){
            int pos=I32(toc,8+i*8),bytes=I32(toc,12+i*8);
            Require(pos>=2048 && bytes>=0 && pos<=names-bytes,"Invalid AFS media extent");
            string label=Label(table,i*48,32);
            // The original logo and "missing" card are reused across profiles.
            // Compare actual bytes so a mod can supply a real movie at the same cue.
            if(video && bytes is 1198080 or 1562624){
                var hash=System.Security.Cryptography.SHA256.HashData(Read(Source,offset+pos,bytes));
                if(Convert.ToHexString(hash) is
                    "818E6620B7688B4DB1EF2731025F6CC3647506EA9F04FB7E62449D5416020FFB" or
                    "753DFD32AA9510DAD0F6A279A9CE5BB8FB28F3ECB2BFEBBA7536705026F7211D"){
                    placeholderVideos.Add(bank*20+i);
                    continue;
                }
            }
            if(!(label.StartsWith(video?"nmv":"bgm",StringComparison.OrdinalIgnoreCase) ||
                video && label.Equals("missing.sfd",StringComparison.OrdinalIgnoreCase)) || bytes<40)continue;
            int id=bank*(video?20:40)+i;
            Require(bytes<=64*1024*1024 && clips.TryAdd((video,id),(offset+pos,bytes)),"Invalid entrance media entry");
        }
    }

    internal int? EntranceCue(Entry e,bool video)
    {
        if(!Hctp || e.Kind!="Wrestler" || !cues.TryGetValue(e.MinistryLook?"72":e.Family,out var pair))return null;
        int cue=video?pair.Video:pair.Music;
        return clips.ContainsKey((video,cue))?cue:null;
    }

    internal byte[] EntranceStream(int cue,bool video,CancellationToken cancel)
    {
        var file=clips[(video,cue)];
        var data=Read(Source,file.Offset,file.Size);
        return HctpMedia.Convert(data,video,cancel);
    }
}

internal static class HctpMedia
{
    // Remux the original Sofdec MPEG-1 pictures without an audio stream. Convert
    // ADX to stereo PCM at the disc rate using the same bundled decoder as SYM.
    public static byte[] Convert(byte[] data,bool video,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        int samples=0;
        if(video)Require(data.AsSpan().StartsWith(new byte[]{0,0,1,0xba}),"Invalid HCTP Sofdec header");
        else{
            Require(data.Length>=40 && data[0]==128 && data[1]==0 && data[4]==3 &&
                data[5]==18 && data[6]==4 && data[7]==2 &&
                BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(8))==48000,"Expected HCTP stereo ADX");
            samples=BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(12));
            Require(samples is >0 and <=14400000,"Invalid HCTP ADX duration");
        }
        var exe=Path.Combine(AppContext.BaseDirectory,File.Exists(Path.Combine(AppContext.BaseDirectory,"ForgeLive.v1"))?"Forge":"","ffmpeg.exe");
        Require(File.Exists(exe),"Place ffmpeg.exe beside Forge to export HCTP entrances.");
        var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-v","error","-protocol_whitelist","pipe","-f",video?"mpeg":"adx","-i","pipe:0"})start.ArgumentList.Add(arg);
        foreach(string arg in video?new[]{"-map","0:v:0","-an","-c:v","copy","-f","mpeg1video","pipe:1"}:
            new[]{"-map","0:a:0","-vn","-ac","2","-ar","48000","-f","s16le","pipe:1"})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)??throw new IOException("Unable to start FFmpeg.");
        void Stop(){try{if(!proc.HasExited)proc.Kill();}catch(InvalidOperationException){}}
        using var stop=cancel.Register(Stop);
        var errors=proc.StandardError.ReadToEndAsync();
        var input=Task.Run(async ()=>{
            using var pipe=proc.StandardInput.BaseStream;
            try{await pipe.WriteAsync(data,cancel);}catch(IOException){/* Decoder diagnostics below. */}
        });
        try{
            int cap=video?data.Length:checked(44+4*(samples+64));
            using var output=new MemoryStream(cap);
            if(!video)output.SetLength(44);
            output.Position=output.Length;
            byte[] buf=new byte[65536];
            int n;
            while((n=proc.StandardOutput.BaseStream.Read(buf))>0){
                Require(output.Length+n<=cap,"Unexpected HCTP stream size");
                output.Write(buf,0,n);
            }
            proc.WaitForExit();cancel.ThrowIfCancellationRequested();
            input.GetAwaiter().GetResult();
            Require(proc.ExitCode==0 && output.Length>44,"HCTP conversion failed. "+errors.GetAwaiter().GetResult());
            if(video)return output.ToArray();
            Require(output.Length>=44+samples*4,"Truncated HCTP ADX");
            output.SetLength(44+samples*4);
            var wav=output.ToArray();
            "RIFF"u8.CopyTo(wav);
            "WAVEfmt "u8.CopyTo(wav.AsSpan(8));
            "data"u8.CopyTo(wav.AsSpan(36));
            void Word(int p,int v)=>BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(p),v);
            Word(4,wav.Length-8);Word(16,16);Word(20,0x20001);Word(24,48000);
            Word(28,192000);Word(32,0x100004);Word(40,wav.Length-44);
            return wav;
        }finally{Stop();}
    }
}
