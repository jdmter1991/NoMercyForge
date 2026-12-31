using System.Buffers.Binary;
using System.Diagnostics;
using static Forge.Core.Formats;
namespace Forge.Core;

internal static class NativeMedia
{
    // The HD client fills its audio queue on the same thread that reads the movie.
    // Index the affected intra-frame SYM clips so late playback can seek instead
    // of decoding through a backlog. Preserve the original separate stereo WAV.
    internal static bool IndexForPlayback(string id)=>id is
        "buh_buh_ray_dudley" or "chris_jericho" or "forge_type_debra" or "scotty_too_hotty";

    internal static void IndexMovie(string source,string output,CancellationToken cancel){
        cancel.ThrowIfCancellationRequested();
        var exe=Path.Combine(AppContext.BaseDirectory,File.Exists(Path.Combine(AppContext.BaseDirectory,"ForgeLive.v1"))?"Forge":"","ffmpeg.exe");
        Require(File.Exists(exe),"Place ffmpeg.exe beside Forge to index entrance videos.");
        string tmp=output+"."+Guid.NewGuid().ToString("N")+".mp4";
        try{
            var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
            foreach(var arg in new[]{"-nostdin","-loglevel","error","-xerror","-fflags","+genpts","-f","mpegvideo","-i",source,
                "-map","0:v:0","-an","-c:v","copy","-movflags","+faststart","-n",tmp})start.ArgumentList.Add(arg);
            using var proc=Process.Start(start)??throw new IOException("Unable to start FFmpeg.");
            using var stop=cancel.Register(()=>{try{proc.Kill();}catch(InvalidOperationException){}});
            string error=proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            cancel.ThrowIfCancellationRequested();
            Require(proc.ExitCode==0 && File.Exists(tmp) && new FileInfo(tmp).Length>32,"Could not index entrance video. "+error.Trim());
            File.Move(tmp,output);
        }finally{File.Delete(tmp);}
    }

    // ALADPCM, order 2. Four stable first-order predictors, with the older tap zero.
    // The second row contains the impulse response at lag 1..8 in Q11.
    public static void Theme(byte[] wav,Dictionary<string,byte[]> files,CancellationToken cancel)
    {
        Require(wav.Length>=108 && wav.AsSpan(0,4).SequenceEqual("RIFF"u8) &&
            I32(wav,20)==0x20001 && I32(wav,32)==0x100004,"Expected a Forge stereo PCM theme.");
        int rate=I32(wav,24);
        Require(rate is 41000 or 44100 or 48000,"Unknown theme sample rate.");
        int frames=(int)((wav.Length-44L)*10787/(4L*rate*16));
        Require(frames>0,"Theme has no complete frames.");
        var data=new byte[9*frames];
        var meta=new byte[216];
        void Word(int at,int v)=>BinaryPrimitives.WriteInt32BigEndian(meta.AsSpan(at),v);
        Word(4,data.Length);meta[9]=1;Word(24,2);Word(28,4);
        int[] taps=[0,1024,1792,2048];
        var book=new int[4,8];
        for(int p=0;p<4;p++){
            int q=2048;
            for(int i=0;i<8;i++){
                q=(q*taps[p]+1024)>>11;
                book[p,i]=q;
                BinaryPrimitives.WriteInt16BigEndian(meta.AsSpan(48+32*p+2*i),(short)q);
            }
        }
        Word(164,frames*16);Word(168,-1);meta[209]=1;Word(212,unchecked((int)0xc2400000));
        int[] pcm=new int[16],res=new int[16],best=new int[16];
        int history=0;
        for(int f=0;f<frames;f++){
            if(f%512==0)cancel.ThrowIfCancellationRequested();
            for(int j=0;j<16;j++){
                long sample=16L*f+j;
                int a=(int)(sample*rate/10787),b=(int)((sample+1)*rate/10787);
                int sum=0;
                for(int k=a;k<b;k++){
                    int pos=44+4*k;
                    sum+=BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(pos))+BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(pos+2));
                }
                pcm[j]=sum/(2*(b-a));
            }
            long bestError=long.MaxValue;
            int last=history;
            for(int p=0;p<4;p++){
                int peak=0;
                for(int j=0;j<16;j++)peak=Math.Max(peak,Math.Abs(pcm[j]-(((j==0?history:pcm[j-1])*taps[p])>>11)));
                int shift=0;
                while(shift<12 && peak>(7<<shift))shift++;
                for(int s=Math.Max(0,shift-1);s<=shift;s++){
                    long error=0;int prev=history;
                    for(int j=0;j<16;j++){
                        int i=j&7;
                        int y=prev*book[p,i];
                        for(int k=0;k<i;k++)y+=res[j-1-k]*book[p,k];
                        y>>=11;
                        res[j]=Math.Clamp((pcm[j]-y+((1<<s)>>1))>>s,-8,7)<<s;
                        int actual=Math.Clamp(y+res[j],-32768,32767);
                        long d=pcm[j]-actual;error+=d*d;
                        if(i==7)prev=actual;
                    }
                    if(error>=bestError)continue;
                    bestError=error;last=prev;data[9*f]=(byte)(s*16+p);
                    for(int j=0;j<16;j++)best[j]=(res[j]>>s)&15;
                }
            }
            history=last;
            for(int j=0;j<8;j++)data[9*f+1+j]=(byte)(best[2*j]*16+best[2*j+1]);
        }
        files["theme.bin"]=data;files["theme.meta"]=meta;
    }

    public static byte[] Video(byte[] movie,CancellationToken cancel)
    {
        var exe=Path.Combine(AppContext.BaseDirectory,File.Exists(Path.Combine(AppContext.BaseDirectory,"ForgeLive.v1"))?"Forge":"", "ffmpeg.exe");
        Require(File.Exists(exe),"Place ffmpeg.exe beside Forge to export native TitanTrons.");
        var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"-v","error","-f","mpegvideo","-i","pipe:0","-vf","fps=15/2,crop=ih:ih,scale=64:64:flags=area","-pix_fmt","rgb8","-f","rawvideo","pipe:1"})start.ArgumentList.Add(arg);
        using var proc=Process.Start(start)??throw new IOException("Unable to start video decoder.");
        using var stop=cancel.Register(()=>{try{proc.Kill();}catch(InvalidOperationException){}});
        var errors=proc.StandardError.ReadToEndAsync();
        var input=Task.Run(async ()=>{
            using var pipe=proc.StandardInput.BaseStream;
            await pipe.WriteAsync(movie,cancel);
        });
        using var output=new MemoryStream();
        var header=Convert.FromHexString("54455800004000400802010000000000");
        var palette=new byte[512];
        for(int i=0;i<256;i++){
            int r=(i>>5)*31/7,g=(i>>2&7)*31/7,b=(i&3)*31/3;
            BinaryPrimitives.WriteUInt16BigEndian(palette.AsSpan(i*2),(ushort)(r<<11|g<<6|b<<1|1));
        }
        byte[] frame=new byte[4096];
        var video=proc.StandardOutput.BaseStream;
        while(true){
            int n=video.ReadAtLeast(frame,4096,false);
            if(n==0)break;
            Require(n==4096,"Partial TitanTron frame.");
            output.Write(header);output.Write(palette);output.Write(frame);
        }
        proc.WaitForExit();cancel.ThrowIfCancellationRequested();
        Require(proc.ExitCode==0 && output.Length>0,"TitanTron conversion failed. "+errors.GetAwaiter().GetResult());
        input.GetAwaiter().GetResult();
        return output.ToArray();
    }
}
