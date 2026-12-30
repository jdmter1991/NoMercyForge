using System.Diagnostics;
using System.Text.Json;
using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>Stock No Mercy championship pictures. The game retains its title
/// slots, holders, histories, rules, waist meshes and attachment points.</summary>
public static class TitlePack
{
    public const string Identity = "NoMercyForge_SYM_Titles";
    // USA Rev 1. The renderer names a PNG by XXH3 of the original RGBA bytes
    // with seed (width << 32) | height. CI8 waist and CI4 menu pictures use
    // RGBA5551 with floor(channel * 255 / 31). See arcade_view.cpp texture_of.
    // The alternate world title 0173 has no separate stock slot.
    static readonly (string Source,string Waist,string Menu)[] Titles = [
        ("0172","66A5B34E8E9BDF44","288ACEAD0CFF0D77"), // World     0027/0028 461F
        ("0176","8CD732B04CA78977","29A02EC4F9D62695"), // Tag       0029/002A 4620
        ("0174","5FBFB9B7460CC718","3742C52816FE382D"), // IC        002B/002C 4622
        ("0177","FEC4C4C732B5279E","82778501B4488194"), // European  002D/002E 4623
        ("0175","094ECBBDF80458FF","94BE645C1BE778FB")  // Hardcore  002F/0030 4624
    ];
    static readonly string[] Names = Titles.SelectMany(t=>new[]{t.Waist+".png",t.Menu+".png"}).ToArray();
    sealed record Receipt(string State,Guid Token,string Build,Dictionary<string,string> Hashes);

    public static string Apply(string game,Catalog c,string[]? choices=null)
    {
        Require(c.Reviewed,"The complete reviewed SYM source is required for championship art.");
        var target=new Target(game);
        using var held=target.Lock(true);
        target.CheckCompatibility();
        return target.Install(c.Build,Pictures(c,choices));
    }
    internal static Dictionary<string,byte[]> Pictures(Catalog c,string[]? choices=null){
        Require(c.Reviewed,"Load a reviewed SYM or HCTP disc.");
        var files=new Dictionary<string,byte[]>();
        var selected=TitleModels.Resolve(c,choices);
        for(int i=0;i<Titles.Length;i++){
            var title=Titles[i];
            var art=TitleModels.Pictures(i==0 && c.WorldTitleOverride!=null?c.WorldTitleOverride:TitleModels.Read(c,selected[i]));
            files.Add(title.Waist+".png",Png.Encode(art.WaistHD));
            files.Add(title.Menu+".png",Png.Encode(art.MenuHD));
        }
        return files;
    }

    public static string Verify(string game)
    {
        var target=new Target(game);
        using var held=target.Lock(false,readOnly:true);
        target.CheckCompatibility();
        target.VerifyActive();
        return "Verified the waist and menu pictures for five No Mercy titles.";
    }

    public static string Undo(string game)
    {
        var target=new Target(game);
        using var held=target.Lock(false);
        return target.Restore();
    }

    // Only the dedicated directory is ever moved. No existing PNG or other pack is overwritten.
    sealed class Target
    {
        readonly string root,exe,packs,active,history,home,receipt,session;
        public Target(string game)
        {
            root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(game));
            exe=Path.Combine(root,"Ultimate No Mercy.exe");
            packs=Path.Combine(root,"texturepacks");
            active=Path.Combine(packs,Identity);
            history=Path.Combine(root,".NoMercyForge");
            home=Path.Combine(history,"titles");
            receipt=Path.Combine(home,"receipt.json");
            session=Path.Combine(history,"session.lock");
            CheckPaths();
            Require(File.Exists(exe) && File.Exists(Path.Combine(root,"portable.txt")) &&
                Directory.Exists(packs),"Choose an initialized portable Ultimate No Mercy folder.");
        }

        static void NoLink(string path)
        {
            var node=new FileInfo(path);
            Require(node.LinkTarget==null && (!node.Exists && !Directory.Exists(path) ||
                !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)),
                "Linked title pack paths are unsupported. Check "+path);
        }

        void CheckPaths()
        {
            for(DirectoryInfo? p=new(root);p!=null;p=p.Parent)NoLink(p.FullName);
            foreach(string path in new[]{exe,Path.Combine(root,"portable.txt"),packs,active,history,home,receipt,session})
                NoLink(path);
        }

        void CheckClosed()
        {
            foreach(var p in Process.GetProcessesByName("Ultimate No Mercy"))
                using(p) Require(p.HasExited || !string.Equals(p.MainModule?.FileName,exe,StringComparison.OrdinalIgnoreCase),
                    "Close this copy of Ultimate No Mercy before changing championship pictures.");
        }

        public FileStream Lock(bool create,bool readOnly=false)
        {
            if(!readOnly)CheckClosed();
            CheckPaths();
            if(create)Directory.CreateDirectory(home);
            else Require(File.Exists(receipt) && File.Exists(session),"No title pack installation recorded.");
            return new FileStream(session,create?FileMode.OpenOrCreate:FileMode.Open,
                readOnly?FileAccess.Read:FileAccess.ReadWrite,FileShare.None);
        }

        public void CheckCompatibility()
        {
            string? other=Environment.GetEnvironmentVariable("WCW_TEXTURE_PACKS_DIR");
            Require(string.IsNullOrEmpty(other) || string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(other)),
                packs,StringComparison.OrdinalIgnoreCase),"The game's texture pack directory is redirected.");
            var roms=Path.Combine(root,"roms");
            NoLink(roms);
            bool found=false;
            if(Directory.Exists(roms))
                foreach(string file in Directory.EnumerateFiles(roms)){
                    if(Path.GetExtension(file).ToLowerInvariant() is not (".z64" or ".n64" or ".v64"))continue;
                    NoLink(file);
                    try{CheckRom(file);found=true;break;}
                    catch(InvalidDataException){ /* Other supported games may be in roms too. */ }
                }
            Require(found,"No Mercy USA Rev 1 is required in the game's roms folder.");
            CheckConflicts();
        }

        void CheckConflicts()
        {
            // The native loader skips disabled top-level packs and scans enabled packs recursively.
            var folders=new Stack<string>();
            foreach(string dir in Directory.EnumerateDirectories(packs)){
                if(Path.GetFileName(dir).StartsWith('_'))continue;
                NoLink(dir);
                if(!dir.Equals(active,StringComparison.Ordinal))folders.Push(dir);
            }
            while(folders.TryPop(out string? folder)){
                foreach(string path in Directory.EnumerateFileSystemEntries(folder)){
                    NoLink(path);
                    if(Directory.Exists(path))folders.Push(path);
                    else Require(!Names.Contains(Path.GetFileName(path),StringComparer.OrdinalIgnoreCase),
                        "An enabled texture pack already supplies this title picture. Preserving "+path);
                }
            }
        }

        Receipt? Read()
        {
            CheckPaths();
            if(!File.Exists(receipt))return null;
            Require(new FileInfo(receipt).Length<=8192,"Invalid title pack receipt.");
            var r=JsonSerializer.Deserialize<Receipt>(File.ReadAllBytes(receipt))??
                throw new InvalidDataException("Missing title pack receipt data.");
            Require(r.State is "Pending" or "Active" or "Retiring" or "Restored" && r.Token!=Guid.Empty &&
                r.Build is {Length:64} && r.Hashes?.Count==Names.Length &&
                Names.All(name=>r.Hashes.TryGetValue(name,out var hash) && hash is {Length:64}),
                "Invalid title pack receipt.");
            return r;
        }

        void Save(Receipt r)
        {
            CheckPaths();
            string temp=Path.Combine(home,Guid.NewGuid().ToString("N")+".tmp");
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){
                JsonSerializer.Serialize(f,r);
                f.Flush(true);
            }
            File.Move(temp,receipt,true);
        }

        string Folder(string kind,Receipt r)=>Path.Combine(home,kind+"-"+r.Token.ToString("N"));

        static void CheckOwned(string path,Receipt r)
        {
            NoLink(path);
            Require(Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Select(Path.GetFileName)
                .Order(StringComparer.Ordinal).SequenceEqual(Names.Order(StringComparer.Ordinal)),
                "Title pack folder missing, renamed or changed. Preserving later edits.");
            foreach(string name in Names){
                var file=Path.Combine(path,name);
                NoLink(file);
                Require(File.Exists(file) && new FileInfo(file).Length<=4*1024*1024 &&
                    Sha(File.ReadAllBytes(file))==r.Hashes[name],"Title picture edited or missing. Preserving "+name);
            }
        }

        public Receipt VerifyActive()
        {
            var r=Read();
            if(r is not {State:"Active" or "Pending"})throw new InvalidDataException("No active title pack. Check rollback status.");
            CheckOwned(active,r);
            return r;
        }

        public string Install(string build,Dictionary<string,byte[]> files)
        {
            var previous=Read();
            if(Directory.Exists(active)){
                var installed=VerifyActive();
                if(installed.Build==build && Names.Skip(2).All(name=>Sha(files[name])==installed.Hashes[name]) &&
                    Names.Take(2).Any(name=>Sha(files[name])!=installed.Hashes[name])){
                    CheckClosed();
                    var next=installed with{Token=Guid.NewGuid(),State="Active",Hashes=files.ToDictionary(x=>x.Key,x=>Sha(x.Value))};
                    var staging=Folder("stage",next);var backup=Folder("backup",installed);
                    NoLink(staging);NoLink(backup);
                    Require(!Directory.Exists(backup) && !Directory.Exists(staging),"Title backup conflict.");
                    Directory.CreateDirectory(staging);
                    foreach(var f in files)File.WriteAllBytes(Path.Combine(staging,f.Key),f.Value);
                    CheckOwned(staging,next);CheckOwned(active,installed);CheckClosed();
                    Directory.Move(active,backup);
                    try{Directory.Move(staging,active);Save(next);}
                    catch{
                        if(Directory.Exists(active))Directory.Move(active,staging);
                        Directory.Move(backup,active);throw;
                    }
                    return "Updated only the WWF Championship pictures. Other championships preserved.";
                }
                Require(installed.Build==build && files.All(f=>Sha(f.Value)==installed.Hashes[f.Key]),
                    "Another title pack version is installed. Restore it first.");
                if(installed.State=="Pending")Save(installed with{State="Active"});
                return "The five No Mercy championship replacements are already installed.";
            }
            Require(!File.Exists(active) && previous is null or {State:"Restored"} or {State:"Pending"},
                "Title pack path occupied or installation interrupted. Check for renamed files and restore first.");
            if(previous is {State:"Pending"})CheckOwned(Folder("stage",previous),previous);
            var r=new Receipt("Pending",Guid.NewGuid(),build,files.ToDictionary(f=>f.Key,f=>Sha(f.Value)));
            string stage=Folder("stage",r);
            NoLink(stage);
            Directory.CreateDirectory(stage);
            foreach(var f in files){
                using var output=new FileStream(Path.Combine(stage,f.Key),FileMode.CreateNew,FileAccess.Write);
                output.Write(f.Value);
                output.Flush(true);
            }
            CheckOwned(stage,r);
            CheckClosed();
            CheckConflicts();
            Save(r);
            Directory.Move(stage,active);
            CheckOwned(active,r);
            Save(r with{State="Active"});
            return "Replaced five No Mercy championship pictures for menus and waist belts. Enable texture packs in the game.";
        }

        public string Restore()
        {
            var r=Read()??throw new InvalidDataException("No title pack installation recorded.");
            string backup=Folder("backup",r);
            NoLink(backup);
            if(!Directory.Exists(active)){
                Require(!File.Exists(active),"Title pack path is occupied.");
                if(r.State=="Restored")return "The title pack is already removed.";
                if(r.State=="Pending")CheckOwned(Folder("stage",r),r);
                else if(r.State=="Retiring")CheckOwned(backup,r);
                else throw new InvalidDataException("Installed title pack is missing. Check for a renamed folder.");
            }else{
                Require(r.State!="Restored","Unmanaged title pack folder. No files moved.");
                CheckOwned(active,r);
                CheckClosed();
                Save(r with{State="Retiring"});
                CheckOwned(active,r);
                Directory.Move(active,backup);
                CheckOwned(backup,r);
            }
            Save(r with{State="Restored"});
            return "Removed the five championship replacements. Stock slots and title histories are unchanged.";
        }
    }
}
