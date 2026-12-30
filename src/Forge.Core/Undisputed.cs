using System.Diagnostics;
using static Forge.Core.Formats;
namespace Forge.Core;

internal static class Undisputed
{
    // Only the two PAL material maps. No user art is embedded in the binary.
    public static Asset Read(Catalog source,string? folder,CancellationToken cancel,IReadOnlyDictionary<string,Surface>? maps=null){
        Require(source.Pal && source.Reviewed,"The HD Undisputed option needs original PAL SYM.");
        if(maps!=null){
            Require(maps.ContainsKey("n70") && maps.ContainsKey("n70_2"),"Missing HD Undisputed strap or plate.");
            var previous=source.TitleTextures;
            bool enabled=source.UseHdTitles;
            try{
                source.TitleTextures=maps;
                source.UseHdTitles=true;
                return TitleModels.Read(source,"0172");
            }finally{
                source.TitleTextures=previous;
                source.UseHdTitles=enabled;
            }
        }
        string root=string.IsNullOrEmpty(folder)?Path.Combine(AppContext.BaseDirectory,"TexturePacks","SYM-Titles"):folder;
        Require(Directory.Exists(root),"Choose a SYM title PNG folder with the Undisputed strap and plate.");
        Surface ReadMap(string prefix,string name,int height){
            var files=Directory.EnumerateFiles(root,prefix+"*.png").Take(2).ToArray();
            Require(files.Length==1,$"Expected one Undisputed PNG beginning with {prefix} in {root}.");
            using var input=File.OpenRead(files[0]);
            Require(input.Length is >32 and <=16777216,"Unexpected title PNG size.");
            var header=new byte[24];input.ReadExactly(header);
            Require(header.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) &&
                System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16))==1024 &&
                System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20))==height,"Expected the original SYM HD replacement dimensions.");
            input.Position=0;
            var start=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"ffmpeg.exe")){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
            };
            foreach(string arg in "-v error -f image2pipe -c:v png -i pipe:0 -frames:v 1 -pix_fmt rgba -f rawvideo pipe:1".Split(' '))start.ArgumentList.Add(arg);
            using var child=Process.Start(start)??throw new InvalidDataException("Unable to start the bundled PNG decoder.");
            using var reg=cancel.Register(()=>{try{child.Kill();}catch(InvalidOperationException){}});
            try{
                var pixels=new byte[1024*height*4];
                var read=child.StandardOutput.BaseStream.ReadExactlyAsync(pixels,cancel).AsTask();
                input.CopyTo(child.StandardInput.BaseStream);child.StandardInput.Close();
                read.GetAwaiter().GetResult();
                child.WaitForExit();cancel.ThrowIfCancellationRequested();
                Require(child.ExitCode==0,"Invalid Undisputed PNG.");
                return TitleModels.SolidMaterial(new Surface(name,1024,height,pixels));
            }finally{if(!child.HasExited)child.Kill();}
        }
        var belt=TitleModels.Read(source,"0172");
        foreach(var map in new[]{ReadMap("3eee4f08","n70",512),ReadMap("bdc974cc","n70_2",1024)}){
            int index=belt.Textures.FindIndex(x=>x.Name==map.Name);
            Require(index>=0,"Unexpected PAL Undisputed materials.");belt.Textures[index]=map;
        }
        return belt;
    }
}
