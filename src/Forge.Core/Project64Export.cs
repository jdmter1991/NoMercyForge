using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Text;
using static Forge.Core.Formats;
namespace Forge.Core;

public static class Project64Export {
    public const string Title="WWF Backlash P6";
    public static string? Detect(string? hint=null){
        static bool Valid(string? root)=>root!=null && File.Exists(Path.Combine(root,"Project64.exe"));
        if(Valid(hint))return hint;
        var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var drive in DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed)){
            try{
                foreach(var dir in Directory.EnumerateDirectories(drive.RootDirectory.FullName,"Project64*"))
                    if(Valid(dir))roots.Add(dir);
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        }
        foreach(var dir in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData}){
            var root=Path.Combine(Environment.GetFolderPath(dir),"Project64");
            if(Valid(root))roots.Add(root);
        }
        return roots.Count==1?roots.Single():null;
    }
    public static string Find(string root,bool source){
        var folder=Path.Combine(root,"Save");
        if(!Directory.Exists(folder))return "";
        var title=source?"WWF BACKLASH PRE-3":Title;
        var dirs=Directory.EnumerateDirectories(folder,title+"-*").Append(folder);
        var files=dirs.Select(d=>Path.Combine(d,title+".fla")).Where(File.Exists).ToArray();
        return files.Length==1?files[0]:"";
    }
    public static string Textures(string root)=>Path.Combine(root,"Plugin","GFX","GLideN64","hires_texture",Title,"Forge CAWs");
    static int U(byte[] b,int at)=>BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(at));
    static uint D(byte[] b,int at)=>BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(at));
    static uint Check(byte[] b,int at){
        uint x=uint.MaxValue;
        for(int i=0;i<128;i+=4)x^=D(b,at+i);
        return x;
    }
    static void Flip(byte[] bytes){
        for(int i=0;i<bytes.Length;i+=4)Array.Reverse(bytes,i,4);
    }
    static (byte[] bytes,int[] pages,byte[] image) Read(byte[] input){
        Require(input.Length>=775*128 && input.Length<=131072 && input.Length%128==0,"Choose a full Project64 FlashRAM save.");
        var b=input.ToArray();Flip(b);
        int h=-1;
        for(int i=0;i<b.Length;i+=128)
            if(U(b,i+2)==0x4000 && b.AsSpan(i+16,8).SequenceEqual("WWF2 AKI"u8) && Check(b,i)==0 &&
                (h<0 || b.AsSpan(i+8,8).SequenceCompareTo(b.AsSpan(h+8,8))>0))h=i;
        Require(h>=0,"No valid WWF FlashRAM header.");
        int[] pages=Enumerable.Repeat(-1,774).ToArray();
        var seen=new HashSet<int>();// Save offsets include the first 120-byte header payload.
        byte[] image=new byte[775*120];
        for(int at=U(b,h)*128;at<b.Length && seen.Add(at);at=U(b,at)*128){
            int k=U(b,at+2);if(k>=4096)break;
            if(k>=pages.Length || pages[k]>=0)continue;
            Require(Check(b,at)==0,"Invalid FlashRAM page checksum.");
            pages[k]=at;Array.Copy(b,at+8,image,(k+1)*120,120);
        }
        Require(pages.All(p=>p>=0),"Missing FlashRAM records. Close Project64 and use a fully initialized save.");
        return (b,pages,image);
    }
    static readonly (int id,int type)[] Slots=[(96,0),(97,0),(99,0),(98,0),(98,1),(99,2),(100,0),(101,0),(102,0),(103,0),(108,0),(109,0),(110,0),(111,0)];
    public static byte[] ConvertSave(byte[] source,byte[] target){
        var src=Read(source).image;
        var (bytes,pages,dst)=Read(target);
        Require(src.AsSpan(0x2cb8+96*280,6).SequenceEqual(new byte[]{206,228,114,26,116,2}),"Expected your Preview 3 custom save with Niksan in slot 1.");
        Require(dst.AsSpan(0x1488,16).SequenceEqual(new byte[]{84,116,25,36,125,143,215,0,0,0,0,0,0,0,0,0}),"Expected a Preview 6 save. The base roster could not be verified.");
        for(int j=0;j<Slots.Length;j++){
            var (id,type)=Slots[j];
            for(int k=0;k<4;k++){
                int from=0x2cb8+280*id+70*(id is 98 or 99?type:k);
                int to=0x8f88+328*j+82*k;
                Array.Copy(src,from,dst,to,70);
                // P6 separates the original body selector into geometry, build and skin.
                // Keep the 12-byte extension intact except for the two build selectors.
                (int shape,int build,int skin)=src[from+32] switch{
                    0=>(0,1,1),1=>(0,1,2),2=>(1,2,1),3=>(1,2,2),
                    4=>(2,3,3),5=>(2,3,4),6=>(3,4,5),8=>(1,2,7),
                    10=>(1,2,9),12=>(2,3,11),
                    _=>throw new InvalidDataException($"Unsupported Preview 3 build at CAW {j+1}, type {k+1}.")
                };
                dst[to+32]=(byte)shape;dst[to+71]=(byte)build;dst[to+72]=(byte)skin;
                // Preview 6 removed shirt 39. Shirt 41 uses the same torso,
                // arm and hem meshes as the original Niksan and Ancho Ico looks.
                if(src[from+37]==39)dst[to+37]=41;
            }
            Array.Copy(src,0xb9d8+352*id,dst,0x13dd8+352*j,352);
            if(j>=6)Project64Profiles.Apply(j+1,dst.AsSpan(0x13dd8+352*j,352));
        }
        for(int i=0;i<pages.Length;i++){
            int at=pages[i];if(bytes.AsSpan(at+8,120).SequenceEqual(dst.AsSpan((i+1)*120,120)))continue;
            Array.Copy(dst,(i+1)*120,bytes,at+8,120);
            BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(at+4),Check(bytes,at)^D(bytes,at+4));
        }
        Flip(bytes);
        Require(Read(bytes).image.SequenceEqual(dst),"Converted FlashRAM verification failed.");
        return bytes;
    }

    public static bool IsSix(string file){
        if(!File.Exists(file) || new FileInfo(file).Length!=79251451)return false;
        using var s=File.OpenRead(file);
        return Convert.ToHexString(SHA1.HashData(s))=="C38CEE63440F5A114BDAB4E3760B79F7E770E145";
    }
    public static string? Rom(string root)=>Directory.EnumerateFiles(root,"*.z64").FirstOrDefault(IsSix);
    public static string Install(string root,string rom,string source,string target,string password){
        Require(File.Exists(Path.Combine(root,"Project64.exe")) && IsSix(rom),"Select Project64 and your verified Preview 6 ROM.");
        Require(Process.GetProcessesByName("Project64").Length==0,"Close Project64 first so it cannot overwrite the export.");
        Require(Path.GetFileName(target).Equals(Title+".fla",StringComparison.OrdinalIgnoreCase) && Path.GetFileName(source).Equals("WWF BACKLASH PRE-3.fla",StringComparison.OrdinalIgnoreCase),"Select the original Preview 3 and Preview 6 FlashRAM files.");
        Require(Path.GetFullPath(target).StartsWith(Path.GetFullPath(Path.Combine(root,"Save"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Select a save in this installation's Save folder.");
        var pack=PrivateLooks.UnlockProject64(rom,password);
        Require(pack.Items.Length==8 && pack.Items.All(p=>p.Original?.Hires?.Count>0),"All eight private texture sets are required.");
        var before=File.ReadAllBytes(target);
        var save=ConvertSave(File.ReadAllBytes(source),before);
        string textures=Textures(root);
        var plugin=Path.Combine(root,"Plugin","GFX","GLideN64");
        Require(File.Exists(Path.Combine(plugin,"GLideN64.dll")),"GLideN64 is required.");
        var ini=Path.Combine(plugin,"GLideN64.custom.ini");
        var lines=File.Exists(ini)?File.ReadAllLines(ini).ToList():new List<string>();
        var section="["+Uri.EscapeDataString(Title.ToUpperInvariant())+"]";
        int start=lines.FindIndex(l=>l.Trim().Equals(section,StringComparison.OrdinalIgnoreCase));
        if(start<0){lines.Add("");start=lines.Count;lines.Add(section);}
        else lines[start]=section;
        void Set(string key,string value){
            string prefix=@"textureFilter\"+key+"=";
            int k=start+1;
            for(;k<lines.Count && !lines[k].TrimStart().StartsWith("[");k++)
                if(lines[k].TrimStart().StartsWith(prefix,StringComparison.OrdinalIgnoreCase)){lines[k]=prefix+value;return;}
            lines.Insert(k,prefix+value);
        }
        Set("txHiresEnable","1");Set("txHiresFullAlphaChannel","1");
        Set("txPath",Path.Combine(plugin,"hires_texture").Replace('\\','/'));
        Set("txCachePath",Path.Combine(plugin,"cache").Replace('\\','/'));
        var backup=Path.Combine(root,"Forge backups",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(backup);
        var writes=new List<(string path,byte[]? data)>();
        foreach(var row in pack.Items){
            foreach(var pair in row.Original!.Hires!){
                int mark=pair.Key.IndexOf('#');
                var leaf=mark<0?pair.Key:Title+pair.Key[mark..];
                writes.Add((Path.Combine(textures,row.Caw!.Slot.ToString("00"),leaf),pair.Value));
            }
        }
        int skipped=0;
        var dump=Path.Combine(plugin,"texture_dump","WWF BACKLASH PRE-3","GLideNHQ");
        var originals=writes.ToDictionary(x=>x.path,x=>x.data,StringComparer.OrdinalIgnoreCase);
        foreach(var (slot,sourceName,targetName) in Project64Textures.Aliases){
            string folder=Path.Combine(textures,slot.ToString("00"));
            byte[]? data;
            if(slot<=6){
                var local=Path.Combine(dump,"WWF BACKLASH PRE-3"+sourceName);
                if(!File.Exists(local)){skipped++;continue;}
                Require(new FileInfo(local).Length<=1048576,"Unexpected Preview 3 texture size.");
                data=File.ReadAllBytes(local);
                Require(data.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10}),"Invalid Preview 3 PNG.");
            }else if(!originals.TryGetValue(Path.Combine(folder,Title+sourceName),out data)){
                skipped++;continue;
            }
            var output=Path.Combine(folder,Title+targetName);
            if(!originals.ContainsKey(output))writes.Add((output,data));
        }
        int count=writes.Count;
        Require(writes.Select(p=>p.path).Distinct(StringComparer.OrdinalIgnoreCase).Count()==count,"Conflicting texture names.");
        var cache=Path.Combine(plugin,"cache");
        if(Directory.Exists(cache))foreach(var path in Directory.GetFiles(cache,Title+"_HIRESTEXTURES.*"))writes.Add((path,null));
        writes.Add((ini,Encoding.UTF8.GetBytes(string.Join("\r\n",lines)+"\r\n")));
        writes.Add((target,save));
        var done=new Stack<(string file,string? previous)>();
        try{
            foreach(var (file,data) in writes){
                string relative=Path.GetRelativePath(root,file);
                Require(!relative.StartsWith("..") && !Path.IsPathRooted(relative),"Invalid export path.");
                for(var folder=Directory.GetParent(file);folder!=null;folder=folder.Parent){
                    Require(folder.LinkTarget==null,"Linked export folders are not supported.");
                    if(folder.FullName.Equals(Path.GetFullPath(root),StringComparison.OrdinalIgnoreCase))break;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                Require(new FileInfo(file).LinkTarget==null,"Linked export files are not supported.");
                if(file==target)Require(File.ReadAllBytes(target).SequenceEqual(before) && Process.GetProcessesByName("Project64").Length==0,"Save changed while exporting.");
                string? old=null;
                if(File.Exists(file)){
                    old=Path.Combine(backup,relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(old)!);File.Copy(file,old);
                }
                if(data==null){File.Delete(file);done.Push((file,old));continue;}
                var temp=file+"."+Guid.NewGuid().ToString("N");
                try{
                    File.WriteAllBytes(temp,data);File.Move(temp,file,true);done.Push((file,old));
                    Require(File.ReadAllBytes(file).SequenceEqual(data),"Could not verify "+relative);
                }finally{File.Delete(temp);}
            }
        }catch{
            foreach(var (file,old) in done){
                if(old!=null)File.Copy(old,file,true);else File.Delete(file);
            }
            throw;
        }
        return $"14 CAWs and {count} textures installed. Backup saved in {backup}"+
            (skipped==0?"":$"\n{skipped} optional texture aliases missing. Check the Preview 3 dumps and private pack.");
    }
}
