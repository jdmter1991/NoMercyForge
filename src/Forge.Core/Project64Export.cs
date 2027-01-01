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
    const int Looks=0x8f88,Moves=0x13dd8,LookSize=328,MoveSize=352,Count=14;
    static (byte[] bytes,int[] pages,byte[] image) PreviewSix(byte[] input){
        var save=Read(input);
        Require(save.image.AsSpan(0x1488,16).SequenceEqual(new byte[]{84,116,25,36,125,143,215,0,0,0,0,0,0,0,0,0}),
            "Expected a Preview 6 save. The base roster could not be verified.");
        return save;
    }
    static void CheckInstall(string root,string rom,string target){
        Require(File.Exists(Path.Combine(root,"Project64.exe")) && IsSix(rom),"Select Project64 and your verified Preview 6 ROM.");
        Require(Process.GetProcessesByName("Project64").Length==0,"Close Project64 first so it cannot overwrite the export.");
        Require(!string.IsNullOrWhiteSpace(target) && Path.GetFileName(target).Equals(Title+".fla",StringComparison.OrdinalIgnoreCase),
            "Select a Preview 6 save destination.");
        Require(Path.GetFullPath(target).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(root,"Save")))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),
            "Select a save in this installation's Save folder.");
    }
    static byte[] Apply(byte[] target,NativeRecords pack){
        var (bytes,pages,dst)=PreviewSix(target);
        Require(pack.Outfits.Length==Count*LookSize && pack.Profiles.Length==Count*MoveSize,"Incomplete native records.");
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
    sealed record NativeRecords(byte[] Outfits,byte[] Profiles);
    static NativeRecords Selections(){
        var rows=Enumerable.Range(1,Count).Select(NativeSelection.Get).ToArray();
        return new NativeRecords(rows.SelectMany(x=>x.Types).SelectMany(x=>x).Select(x=>checked((byte)x)).ToArray(),
            rows.SelectMany(x=>Convert.FromHexString(x.Profile)).ToArray());
    }


    internal static IEnumerable<(string path,byte[] data)> GlideSettings(string plugin){
        plugin=Path.GetFullPath(plugin);
        static List<string> ReadIni(string path)=>File.Exists(path)?File.ReadAllLines(path).ToList():new();
        static byte[] Encode(List<string> lines)=>Encoding.UTF8.GetBytes(string.Join("\r\n",lines)+"\r\n");
        static string? Field(string line,string key){
            int i=line.IndexOf('=');
            return i>0 && line[..i].Trim().Equals(key,StringComparison.OrdinalIgnoreCase)?line[(i+1)..].Trim():null;
        }
        static int Section(List<string> lines,string name){
            string header="["+name+"]";
            int index=lines.FindIndex(l=>l.Trim().Equals(header,StringComparison.OrdinalIgnoreCase));
            if(index>=0)return index;
            lines.Add(header);return lines.Count-1;
        }
        static void Set(List<string> lines,int section,string key,string value,bool onlyBroken=false){
            int i=section+1;
            bool found=false;
            for(;i<lines.Count && !lines[i].TrimStart().StartsWith("[");i++){
                if(Field(lines[i],key) is not {} old)continue;
                found=true;
                if(!onlyBroken || !Directory.Exists(old.Trim('"')))lines[i]=key+"="+value;
            }
            if(!found)lines.Insert(i,key+"="+value);
        }
        var main=Path.Combine(plugin,"GLideN64.ini");
        var profile=ReadIni(main);
        int general=Section(profile,"General");
        string active=profile.Skip(general+1).TakeWhile(l=>!l.TrimStart().StartsWith("["))
            .Select(l=>Field(l,"profile")).LastOrDefault(v=>!string.IsNullOrWhiteSpace(v))?.Trim('"')??"User";
        Require(active.Length>0 && active.IndexOfAny(['[',']','\r','\n'])<0,"Invalid GLideN64 profile.");
        Set(profile,general,"profile",active);
        int user=Section(profile,active);
        Set(profile,user,@"generalEmulation\enableCustomSettings","1");
        var custom=Path.Combine(plugin,"GLideN64.custom.ini");
        var lines=ReadIni(custom);
        int game=Section(lines,Uri.EscapeDataString(Title.ToUpperInvariant()));
        foreach(var (key,folder) in new[]{("txPath","hires_texture"),("txCachePath","cache"),("txDumpPath","texture_dump")}){
            string path=Path.Combine(plugin,folder).Replace('\\','/');
            Set(profile,user,@"textureFilter\"+key,path,true);
            Set(lines,game,@"textureFilter\"+key,path);
        }
        Set(lines,game,@"textureFilter\txHiresEnable","1");
        Set(lines,game,@"textureFilter\txHiresFullAlphaChannel","1");
        Set(lines,game,@"textureFilter\txSaveCache","0");
        Set(lines,game,@"textureFilter\txHiresTextureFileStorage","0");
        yield return (main,Encode(profile));
        yield return (custom,Encode(lines));
    }

    internal static string EnsureSave(string root,string rom,string target,Action<string,string>? initialize=null){
        if(File.Exists(target))return target;
        var found=Find(root);
        Require(found.Length!=0,"Multiple Preview 6 saves found. Select one to update.");
        if(File.Exists(found))return found;
        Require(Path.GetFullPath(target).Equals(Path.GetFullPath(found),StringComparison.OrdinalIgnoreCase),
            "Save location changed. Refresh the Project64 tab.");
        // The ROM initializes its own roster, progress and FlashRAM page table.
        // Never ship a starter save or use another player's progress.
        (initialize??InitializeSave)(root,rom);
        found=Find(root);
        Require(found.Length!=0 && File.Exists(found),"Project64 did not create a unique Preview 6 save. Check the save directory and refresh.");
        return found;
    }

    static void InitializeSave(string root,string rom){
        using var client=Process.Start(new ProcessStartInfo(Path.Combine(root,"Project64.exe")){
            WorkingDirectory=root,ArgumentList={rom}
        })??throw new IOException("Could not start Project64.");
        var timer=Stopwatch.StartNew();
        while(!client.WaitForExit(500)){
            var path=Find(root);
            if(File.Exists(path)){
                bool ready=false;
                try{
                    // Project64 keeps the FlashRAM writer open until shutdown.
                    // This is a read-only probe. Reopen normally after it exits.
                    using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
                    if(stream.Length is >=775*128 and <=131072){
                        var sample=new byte[stream.Length];
                        stream.ReadExactly(sample);
                        PreviewSix(sample);
                        ready=true;
                    }
                }catch(Exception e) when(e is IOException or InvalidDataException){ /* Emulation is still writing pages. */ }
                if(ready){
                    client.Refresh();
                    if(client.CloseMainWindow() && client.WaitForExit(15000))return;
                    throw new IOException("Preview 6 initialized. Close Project64 and export again.");
                }
            }
            if(timer.Elapsed.TotalSeconds>=90)
                throw new IOException("Project64 is still initializing. Check its window, then close it and export again.");
        }
    }

    public sealed record Proportions(int Body,int Arms);
    public static Proportions[] Defaults()=>Enumerable.Range(1,Count).Select(i=>{
        var type=NativeSelection.Get(i).Types[0];
        return new Proportions(type[32],type[71]);
    }).ToArray();
    internal static byte[] WithProportions(byte[] outfits,Proportions[] choices){
        Require(outfits.Length==Count*LookSize && choices.Length==Count &&
            choices.All(c=>c is {Body:>=0 and <=5,Arms:>=1 and <=4}),"Invalid Preview 6 body or arm selection.");
        var copy=outfits.ToArray();
        // Confirmed by saving Body and Arms separately from skin and head.
        for(int i=0;i<Count;i++)for(int type=0;type<4;type++){
            int at=i*LookSize+82*type;
            copy[at+32]=(byte)choices[i].Body;
            copy[at+71]=(byte)choices[i].Arms;
        }
        return copy;
    }

    public static string InstallNative(string root,string rom,string target,bool keepTextures=false,Proportions[]? sizes=null){
        CheckInstall(root,rom,target);
        target=EnsureSave(root,rom,target);
        CheckInstall(root,rom,target);
        var before=File.ReadAllBytes(target);
        var pack=Selections();
        var save=Apply(before,sizes==null?pack:pack with{Outfits=WithProportions(pack.Outfits,sizes)});
        var plugin=Path.Combine(root,"Plugin","GFX","GLideN64");
        bool enable=!keepTextures && File.Exists(Path.Combine(plugin,"GLideN64.dll"));
        var hires=Path.Combine(plugin,"hires_texture",Title);
        string status=keepTextures?"GLideN64 settings unchanged.":"GLideN64 not found. Texture settings unchanged.";
        var backup=Path.Combine(root,"Forge backups",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]);
        var writes=new List<(string path,byte[] data)>();var retire=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if(enable){
            writes.AddRange(GlideSettings(plugin));
            var folder=Path.Combine(hires,"Forge CAWs");
            var art=PreviewSixArt.Build(folder,rom:rom);
            bool hasArt=art.Count>0;
            int blocked=0;
            foreach(string path in art.Keys.Where(PreviewSixArt.Protected).ToArray()){
                art.Remove(path);
                blocked++;
            }
            // Existing personal CAW files stay unless they affect stock.
            foreach(int slot in Enumerable.Range(1,14)){
                var dir=Path.Combine(folder,slot.ToString("00"));
                if(!Directory.Exists(dir))continue;
                foreach(var png in Directory.EnumerateFiles(dir,"*.png")){
                    if(!PreviewSixArt.Owned(png))continue;
                    if(PreviewSixArt.Protected(png) || (hasArt && slot>=7 && !art.ContainsKey(png)))retire.Add(png);
                }
            }
            foreach(var file in retire)writes.Add((file,Array.Empty<byte>()));
            writes.AddRange(art.Select(p=>(p.Key,p.Value)));
            status=hasArt ? $"{art.Count} Preview 6 PNGs installed. {blocked} shared panels left native.":
                "GLideN64 enabled. CommunityLooks.json missing, no custom PNGs installed.";
            if(retire.Count>0)status+=$" {retire.Count} legacy or shared files backed up.";
            if(hasArt && !File.Exists(Path.Combine(SavedRoster.Folder,"P6NativePanels.json")))
                status+=" P6NativePanels.json missing. Using stock Steiner and Sting details.";
        }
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
                    Require(File.ReadAllBytes(target).SequenceEqual(before),"Save changed while exporting.");
                    if(before.SequenceEqual(save))continue;
                }
                if(file!=target && File.Exists(file) && File.ReadAllBytes(file).SequenceEqual(data))continue;
                string? old=null;
                if(File.Exists(file)){
                    old=Path.Combine(backup,relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(old)!);File.Copy(file,old);
                }
                if(retire.Contains(file)){Require(old!=null,"Missing texture backup.");File.Delete(file);done.Push((file,old));continue;}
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
        return $"14 Preview 6 CAWs installed. {status}"+(Directory.Exists(backup)?$" Backup folder: {backup}":"");
    }
}
