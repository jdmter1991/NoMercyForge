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
    // Default unique-save directory for the verified USA Preview 6 ROM.
    const string GameDir=Title+"-64B1201BB3364700A585197105FE4566";
    public static string Find(string root){
        var folder=Path.Combine(root,"Save");
        var expected=Path.Combine(folder,GameDir,Title+".fla");
        if(!Directory.Exists(folder))return expected;
        var dirs=Directory.EnumerateDirectories(folder,Title+"-*").Append(folder);
        var files=dirs.Select(d=>Path.Combine(d,Title+".fla")).Where(File.Exists).ToArray();
        if(files.Length>1)return ""; // force explicit selection, never invent a third file
        if(files.Length==1)return files[0];
        if(!Directory.Exists(Path.Combine(folder,GameDir)) && Directory.EnumerateFiles(folder,"*.fla").Any() &&
            !Directory.EnumerateDirectories(folder).Any())return Path.Combine(folder,Title+".fla");
        return expected;
    }
    static void CheckNewTarget(string root,string target){
        var found=Find(root);
        Require(found.Length>0 && Path.GetFullPath(found).Equals(Path.GetFullPath(target),StringComparison.OrdinalIgnoreCase)
            && !File.Exists(found) && !Directory.Exists(found),"Save location changed or ambiguous. Refresh and verify the Preview 6 save.");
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
    public static string PackPath=>Path.Combine(SavedRoster.Folder,"Backlash-P6.forgepack");
    const int Looks=0x8f88,Moves=0x13dd8,LookSize=328,MoveSize=352,Count=14;
    static (byte[] bytes,int[] pages,byte[] image) PreviewSix(byte[] input){
        var save=Read(input);
        Require(save.image.AsSpan(0x1488,16).SequenceEqual(new byte[]{84,116,25,36,125,143,215,0,0,0,0,0,0,0,0,0}),
            "Expected a Preview 6 save. The base roster could not be verified.");
        return save;
    }
    sealed record Portable(string Format,byte[] Outfits,byte[] Profiles,Dictionary<string,byte[]> Textures,byte[]? Starter);
    const string Format="Forge/Backlash-P6/1";
    static string TextureKey(string relative,byte[] png){
        var parts=relative.Split('/');
        Require(parts.Length==2 && int.TryParse(parts[0],out int slot) && slot is >=1 and <=Count &&
            parts[0]==slot.ToString("00") && System.Text.RegularExpressions.Regex.IsMatch(parts[1],
            @"\A(?:WWF Backlash P6#[A-Za-z0-9_#]+|[0-9A-Fa-f]{32})\.png\z") &&
            png.Length<=8*1024*1024 && png.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10}),
            "Invalid Preview 6 texture in private pack.");
        return Path.Combine(parts[0],parts[1]);
    }
    static Portable Decode(byte[] file,string password){
        var plain=PrivateLooks.Open(file,password);
        try{
            var p=System.Text.Json.JsonSerializer.Deserialize<Portable>(plain)??throw new InvalidDataException("Empty pack.");
            Require(p.Format==Format && p.Outfits?.Length==LookSize*Count && p.Profiles?.Length==MoveSize*Count &&
                p.Textures is {Count:>0 and <=4096},"Select a Preview 6 portable pack.");
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var pair in p.Textures)Require(paths.Add(TextureKey(pair.Key,pair.Value)),"Duplicate texture.");
            return p;
        }finally{CryptographicOperations.ZeroMemory(plain);}
    }
    static void CheckInstall(string root,string rom,string target){
        Require(File.Exists(Path.Combine(root,"Project64.exe")) && IsSix(rom),"Select Project64 and your verified Preview 6 ROM.");
        Require(Process.GetProcessesByName("Project64").Length==0,"Close Project64 first so it cannot overwrite the export.");
        Require(!string.IsNullOrWhiteSpace(target) && Path.GetFileName(target).Equals(Title+".fla",StringComparison.OrdinalIgnoreCase),
            "Start Preview 6, wait for the main menu, close Project64 and refresh to find the save.");
        Require(Path.GetFullPath(target).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(root,"Save")))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),
            "Select a save in this installation's Save folder.");
    }
    // Snapshot only the 14 Preview 6 slots. No FlashRAM headers, progress, other slots or paths.
    public static string Capture(string root,string rom,string target,string password,string? emptySave=null){
        CheckInstall(root,rom,target);
        Require(!File.Exists(PackPath),"A Preview 6 pack already exists. Move it somewhere safe before capturing another.");
        var image=PreviewSix(File.ReadAllBytes(target)).image;
        var outfits=image.AsSpan(Looks,LookSize*Count).ToArray();
        for(int i=0;i<Count;i++)
            Require(!outfits.AsSpan(i*LookSize,7).SequenceEqual(new byte[]{191,223,239,7,0,0,0}),$"Slot {i+1} is empty. Capture from the populated Preview 6 installation.");
        var pngs=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        var folder=Textures(root);
        Require(Directory.Exists(folder) && new DirectoryInfo(folder).LinkTarget==null,"Missing Preview 6 Forge CAW textures.");
        for(int i=1;i<=Count;i++){
            string sub=i.ToString("00"),dir=Path.Combine(folder,sub);
            if(!Directory.Exists(dir))continue;
            Require(new DirectoryInfo(dir).LinkTarget==null,"Linked texture folder.");
            foreach(var file in Directory.EnumerateFiles(dir,"*.png")){
                var info=new FileInfo(file);
                Require(info.LinkTarget==null && info.Length<=8*1024*1024,"Unexpected texture file.");
                string key=sub+"/"+info.Name;
                var data=File.ReadAllBytes(file);
                TextureKey(key,data);
                pngs.Add(key,data);
            }
        }
        byte[]? starter=null;
        if(!string.IsNullOrWhiteSpace(emptySave)){
            starter=File.ReadAllBytes(emptySave);
            var fresh=PreviewSix(starter).image;
            for(int i=0;i<Count;i++)
                Require(fresh.AsSpan(Looks+i*LookSize,7).SequenceEqual(new byte[]{191,223,239,7,0,0,0}),
                    "Choose a fresh Preview 6 starter save with empty CAW slots.");
        }
        var snapshot=new Portable(Format,outfits,image.AsSpan(Moves,MoveSize*Count).ToArray(),pngs,starter);
        var plain=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(snapshot);
        Directory.CreateDirectory(SavedRoster.Folder);
        var tmp=PackPath+"."+Guid.NewGuid().ToString("N");
        try{
            File.WriteAllBytes(tmp,PrivateLooks.Seal(plain,password));
            var check=Decode(File.ReadAllBytes(tmp),password);
            Require(check.Outfits.SequenceEqual(outfits) && check.Profiles.SequenceEqual(snapshot.Profiles) &&
                (check.Starter??[]).SequenceEqual(starter??[]) && check.Textures.Count==pngs.Count && pngs.All(x=>check.Textures[x.Key].SequenceEqual(x.Value)),"Pack verification failed.");
            File.Move(tmp,PackPath);
        }finally{CryptographicOperations.ZeroMemory(plain);File.Delete(tmp);}
        return $"Saved 14 Preview 6 CAWs and {pngs.Count} textures to {PackPath}";
    }
    static byte[] Apply(byte[] target,Portable pack){
        var (bytes,pages,dst)=PreviewSix(target);
        pack.Outfits.CopyTo(dst,Looks);
        pack.Profiles.CopyTo(dst,Moves);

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
    public static string Install(string root,string rom,string target,string password,bool create=false,string? packPath=null){
        return InstallSelected(root,rom,target,password,create,packPath,false);
    }
    public static string InstallNative(string root,string rom,string target)=>
        InstallSelected(root,rom,target,"",false,null,true);

    static Portable Selections(){
        var rows=Enumerable.Range(1,Count).Select(NativeSelection.Get).ToArray();
        return new Portable(Format,rows.SelectMany(x=>x.Types).SelectMany(x=>x).Select(x=>checked((byte)x)).ToArray(),
            rows.SelectMany(x=>Convert.FromHexString(x.Profile)).ToArray(),new(),null);
    }

    static string InstallSelected(string root,string rom,string target,string password,bool create,string? packPath,bool native){
        CheckInstall(root,rom,target);
        packPath??=PackPath;
        Require(native || File.Exists(packPath),"Select an encrypted Preview 6 pack.");
        var pack=native?Selections():Decode(File.ReadAllBytes(packPath),password);
        if(create)CheckNewTarget(root,target);
        else Require(File.Exists(target),"Save missing. Refresh before creating a new one.");
        var before=create ? pack.Starter??throw new InvalidDataException("This pack has no starter. Start Preview 6 once, reach the menu and close Project64.") : File.ReadAllBytes(target);
        var save=Apply(before,pack);

        string textures=Textures(root);
        var plugin=Path.Combine(root,"Plugin","GFX","GLideN64");
        Require(native || File.Exists(Path.Combine(plugin,"GLideN64.dll")),"GLideN64 is required.");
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
        Set("txHiresEnable",native?"0":"1");
        if(!native){
        Set("txHiresFullAlphaChannel","1");
        Set("txPath",Path.Combine(plugin,"hires_texture").Replace('\\','/'));
        Set("txCachePath",Path.Combine(plugin,"cache").Replace('\\','/'));
        }
        var backup=Path.Combine(root,"Forge backups",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(backup);
        var writes=new List<(string path,byte[]? data)>();
        foreach(var pair in pack.Textures)
            writes.Add((Path.Combine(textures,TextureKey(pair.Key,pair.Value)),pair.Value));
        int count=writes.Count;
        Require(writes.Select(p=>p.path).Distinct(StringComparer.OrdinalIgnoreCase).Count()==count,"Conflicting texture names.");
        var cache=Path.Combine(plugin,"cache");
        if(!native && Directory.Exists(cache))foreach(var path in Directory.GetFiles(cache,Title+"_HIRESTEXTURES.*"))writes.Add((path,null));
        if(!native || File.Exists(Path.Combine(plugin,"GLideN64.dll")))writes.Add((ini,Encoding.UTF8.GetBytes(string.Join("\r\n",lines)+"\r\n")));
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
                if(file==target){
                    Require(Process.GetProcessesByName("Project64").Length==0,"Close Project64 before exporting.");
                    if(create)CheckNewTarget(root,target);
                    else{
                        Require(File.ReadAllBytes(target).SequenceEqual(before),"Save changed while exporting.");
                        if(before.SequenceEqual(save))continue;
                    }
                }
                string? old=null;
                if(File.Exists(file)){
                    old=Path.Combine(backup,relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(old)!);File.Copy(file,old);
                }
                if(data==null){File.Delete(file);done.Push((file,old));continue;}
                var temp=file+"."+Guid.NewGuid().ToString("N");
                try{
                    File.WriteAllBytes(temp,data);File.Move(temp,file,!(file==target && create));done.Push((file,old));
                    Require(File.ReadAllBytes(file).SequenceEqual(data),"Could not verify "+relative);
                }finally{File.Delete(temp);}
            }
        }catch{
            foreach(var (file,old) in done){
                if(old!=null)File.Copy(old,file,true);else File.Delete(file);
            }
            throw;
        }
        if(native)return $"14 Preview 6 CAWs installed using ROM parts only. Backup folder: {backup}";
        return (create?"Created a new save. ":"Kept the existing save. ")+$"14 Preview 6 CAWs and {count} textures installed. Backup folder: {backup}";
    }
}
