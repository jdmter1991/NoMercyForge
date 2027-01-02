using System.Text.Json.Nodes;
using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>Build a portable overlay with no game, save data or machine-specific history.</summary>
public sealed class CopyExport : IDisposable
{
    readonly string stage;
    readonly List<string> folders=[];
    public string Destination {get;}
    readonly SmoothExport smooth;
    readonly HashSet<string> wrestlers=new(StringComparer.OrdinalIgnoreCase);
    readonly bool gameTarget;
    bool? nativeNone;
    public int Count=>wrestlers.Count+folders.Count(f=>f!=Active && f!=CatalogPath && f!=IndexPath && f!=Pages && f!=Groups);
    public string? FirstRoster{get;private set;}
    public CopyExport(string parent):this(parent,false){}
    public static CopyExport ForGame(string game)=>new(game,true);
    CopyExport(string parent,bool game){
        Require(!string.IsNullOrWhiteSpace(parent),"Choose a destination.");
        var dir=new DirectoryInfo(parent);
        Require(dir.Exists,"Choose an existing folder.");
        gameTarget=game;
        if(game)Require(File.Exists(Path.Combine(dir.FullName,"Ultimate No Mercy.exe")) && Directory.Exists(Path.Combine(dir.FullName,"content")),"Select an initialized Ultimate No Mercy folder.");
        Destination=game || dir.Name.Equals("Export",StringComparison.OrdinalIgnoreCase)?dir.FullName:Path.Combine(dir.FullName,"Export");
        for(var node=new DirectoryInfo(Destination);node!=null;node=node.Parent){
            Require(node.LinkTarget==null && (!node.Exists || !node.Attributes.HasFlag(FileAttributes.ReparsePoint)),"Choose a folder without links.");
            Require(game || !File.Exists(Path.Combine(node.FullName,"Ultimate No Mercy.exe")) ||
                string.Equals(node.FullName,Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)),StringComparison.OrdinalIgnoreCase) && string.Equals(Destination,Path.Combine(AppContext.BaseDirectory,"Export"),StringComparison.OrdinalIgnoreCase) || string.Equals(Destination,Path.Combine(node.FullName,"Forge","Export"),StringComparison.OrdinalIgnoreCase),"Choose a folder outside the game.");
        }

        stage=Path.Combine(game?Destination:Path.GetDirectoryName(Destination)!,".forge-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        smooth=new SmoothExport(stage,0);
    }
    void Add(string relative,Dictionary<string,byte[]> files){
        Require(!gameTarget || relative.StartsWith("arenas"+Path.DirectorySeparatorChar,StringComparison.Ordinal),"Use the title installer for this game folder.");
        foreach(var part in relative.Split(Path.DirectorySeparatorChar).Concat(files.Keys))
            Require(part.Length>0 && part!="." && part!=".." && part.IndexOfAny(Path.GetInvalidFileNameChars())<0 &&
                part.TrimEnd(' ','.')==part && !part.Contains('/') && !part.Contains('\\'),"Invalid export path");
        string folder=Path.Combine(stage,relative);
        Require(!Directory.Exists(folder),"Duplicate export folder");
        Directory.CreateDirectory(folder);
        foreach(var (name,bytes) in files){
            var path=Path.Combine(folder,name);
            File.WriteAllBytes(path,bytes);
            Require(File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes),"File verification failed for "+name);
        }
        folders.Add(relative);
    }
    static readonly string MenuPath=Path.Combine("music","14.wav");
    static readonly string MenuStamp=Path.Combine("music",".forge-backlash-14");
    string? menuBefore;
    bool removeMenu;
    internal void MenuMusic(byte[]? audio){
        string dest=Path.Combine(Destination,"music");
        Require(new DirectoryInfo(dest).LinkTarget==null,"Music folder must not be a link.");
        string file=Path.Combine(Destination,MenuPath),stamp=Path.Combine(Destination,MenuStamp);
        if(audio==null && !File.Exists(stamp))return;
        if(Directory.Exists(dest) && audio!=null)
            foreach(string path in Directory.EnumerateFiles(dest)){
                var id=Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if(id is "14" or "0xe" or "0x0e" && Path.GetExtension(path).ToLowerInvariant() is ".wav" or ".ogg" or ".mp3" or ".flac")
                    Require(path.Equals(file,StringComparison.OrdinalIgnoreCase),"Move the existing main menu music override aside before exporting.");
            }
        Require(new FileInfo(file).LinkTarget==null && new FileInfo(stamp).LinkTarget==null,"Music override must not be linked.");
        if(File.Exists(file) || File.Exists(stamp)){
            Require(File.Exists(stamp) && File.Exists(file) && File.ReadAllText(stamp)==Sha(File.ReadAllBytes(file)),"Existing menu music is not an unchanged Forge export.");
            menuBefore=File.ReadAllText(stamp);
        }
        removeMenu=audio==null;
        if(audio!=null){
            Directory.CreateDirectory(Path.Combine(stage,"music"));
            File.WriteAllBytes(Path.Combine(stage,MenuPath),audio);
            File.WriteAllText(Path.Combine(stage,MenuStamp),Sha(audio));
        }
        folders.Add(MenuPath);folders.Add(MenuStamp);
    }
    readonly HashSet<string> originals=new(StringComparer.OrdinalIgnoreCase);
    internal void AddBacklash(ListPick row){
        string id=$"backlash_{row.Caw!.Slot:00}";
        var prior=Path.Combine(Destination,Active,"Roster.json");
        if(File.Exists(prior) && File.ReadAllText(prior).Contains("\""+id+"\"",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("A PS2 conversion already occupies "+id+". Use a clean export folder first.");
        var relative=Path.Combine("wrestlers","Backlash CAWs",id);
        Require(originals.Add(relative),"Duplicate Backlash slot.");
        var dir=Path.Combine(stage,relative);
        nativeNone ??= gameTarget && ScanEngine(Destination, true) != 0;
        row.Original!.Write(dir,row,nativeNone.Value);
        File.WriteAllText(Path.Combine(dir,Marker),Fingerprint(dir));
        folders.Add(relative);
    }
    public void Add(Package p,CancellationToken cancel=default,string? firstOutfit=null){
        if(p.Identity.StartsWith("backlash_",StringComparison.Ordinal) && Directory.Exists(Path.Combine(Destination,"wrestlers","Backlash CAWs",p.Identity)))
            throw new InvalidDataException("An original Backlash model already occupies this slot. Use a separate export folder.");
        Require(Unm.StockHeightCode(p.Donor)!=null,"Choose a built-in No Mercy donor for a portable export.");
        Require(p.Replace==null || p.Identity==p.Replace && Unm.StockHeightCode(p.Identity)!=null,"Unknown stock wrestler");
        Require(p.Identity==Package.SafeId(p.Identity) && p.Identity.Length>0,"Invalid wrestler ID");
        Require(p.Files.Keys.All(k=>HoganChain.IsFile(k) || k.Length>0 && k is not ("." or "..") && k.IndexOfAny(Path.GetInvalidFileNameChars())<0),"Invalid package path.");
        Require(!wrestlers.Contains(p.Identity),"Duplicate wrestler in this roster.");
        if(p.Ministry is Package ministry){
            Require(firstOutfit!="7210","Choose the Ministry outfit alone to export it first.");
            string id=p.Identity+SharedSlots.MinistrySuffix;
            var profile=System.Text.Json.Nodes.JsonNode.Parse(ministry.Files["wrestler.json"])!.AsObject();
            profile["id"]=id;
            profile["name"]="THE UNDERTAKER";
            profile["short_name"]="UNDERTAKER";
            var files=new Dictionary<string,byte[]>(ministry.Files){
                ["wrestler.json"]=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(profile)
            };
            smooth.Add(p,cancel,firstOutfit);
            smooth.Add(ministry with{Identity=id,Files=files,SourceCategory=p.SourceCategory},cancel);
        }else smooth.Add(p,cancel,firstOutfit);
        wrestlers.Add(p.Identity);
    }
    static readonly string Groups=Path.Combine("arenas","groups.json");
    string? priorGroups;
    readonly List<string> bonus=[];
    public void AddBonus(ArenaPackage p){
        Require(p.Folder.StartsWith("forge_") && p.Folder.All(ch=>char.IsAsciiLetterOrDigit(ch)||ch=='_'),"Bad arena folder.");
        Add(p);
        var folder=Path.Combine(stage,"arenas",p.Folder);
        File.WriteAllText(Path.Combine(folder,Marker),Fingerprint(folder));
        bonus.Add(p.Folder);
    }
    public void BonusGroup(string? target){
        var parent=new DirectoryInfo(Path.Combine(Destination,"arenas"));
        Require(parent.LinkTarget==null && (!parent.Exists || !parent.Attributes.HasFlag(FileAttributes.ReparsePoint)),"Linked arena folder.");
        var path=Path.Combine(Destination,Groups);
        Require(new FileInfo(path).LinkTarget==null,"Linked arena group file.");
        if(File.Exists(path))priorGroups=File.ReadAllText(path);
        string? text=priorGroups;
        if(text==null && target!=null && File.Exists(Path.Combine(target,Groups)))text=File.ReadAllText(Path.Combine(target,Groups));
        var root=text==null?new JsonObject{["groups"]=new JsonArray()}:JsonNode.Parse(text)!.AsObject();
        var groups=root["groups"]?.AsArray()??throw new InvalidDataException("Invalid arenas/groups.json.");
        if(groups.Count==0){
            foreach(var (id,name) in new[]{("nomercy","No Mercy"),("wm2000","WM 2000"),("revenge","Revenge"),("worldtour","World Tour"),("vpw64","VPW 64"),("vpw2","VPW 2"),("wwe13","WWE 13"),("wwe12","WWE 12"),("mods","Mods")})
                groups.Add(new JsonObject{["id"]=id,["name"]=name,["sources"]=new JsonArray(id)});
        }
        var group=groups.FirstOrDefault(g=>g?["id"]?.ToString()=="forge_bonus");
        if(group==null){group=new JsonObject{["id"]="forge_bonus",["name"]="Bonus Arenas",["arenas"]=new JsonArray()};groups.Add(group);}
        var ids=group["arenas"]!.AsArray();
        foreach(string id in bonus)if(!ids.Any(x=>x?.ToString()==id))ids.Add(id);
        File.WriteAllText(Path.Combine(stage,Groups),root.ToJsonString(new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        folders.Add(Groups);
    }
    public void Add(ArenaPackage p)=>Add(Path.Combine("arenas",p.Folder),p.Files());
    public void AddTitles(Catalog c,string[]? choices=null)=>Add(Path.Combine("texturepacks",TitlePack.Identity),TitlePack.Pictures(c,choices));
    public void AddMatches(Catalog c,IReadOnlySet<string>? selected,CancellationToken cancel,IProgress<string>? progress=null,bool theme=true,bool video=true,string? firstOutfit=null,bool sourceGame=false){
        var offers=sourceGame?Install.SourceRoster(c):Install.StockMatches(c);
        var rows=sourceGame && selected==null?offers:Install.SelectRoster(offers,selected);
        if(selected==null){
            var existing=ExportedRoster.Read(Destination);
            rows=rows.Where(r=>!existing.Contains(c.Find(r.Source))).ToArray();
            Require(rows.Length>0,"No unexported matches. Explicitly select a wrestler to export it again.");
        }
        Require(rows.Length>0 && (selected==null || selected.Count==rows.Length),"Review the selected stock matches.");
        if(firstOutfit!=null)Require(rows.Count(r=>Package.Slots(c,c.Find(r.Source)).Any(x=>x.Id==firstOutfit))==1,"Choose a first outfit from the selected wrestlers.");
        int n=0;
        foreach(var row in rows){
            cancel.ThrowIfCancellationRequested();
            progress?.Report($"Packaging {row.Name}   •   {++n} of {rows.Length}");
            var entry=c.Find(row.Source);
            var first=firstOutfit!=null && Package.Slots(c,entry).Any(x=>x.Id==firstOutfit)?firstOutfit:null;
            try{
                var package=Package.Create(c,entry,donor:sourceGame?row.Target:null,replace:sourceGame?null:row.Target,
                    theme:theme,video:video,cancel:cancel,folderLooks:true);
                Add(sourceGame?package.AsSourceEntry(entry,c.Game):package,cancel,first);
            }catch(InvalidDataException ex){
                throw new InvalidDataException($"{entry.Id} {row.Name} — {ex.Message}",ex);
            }
        }
    }
    static readonly string Active=Path.Combine("wrestlers","Forge");
    const string Marker=".forge-v1";
    public bool SkinSheen {get=>smooth.SkinSheen;set=>smooth.SkinSheen=value;}
    public int Lighting {get=>smooth.Lighting;set=>smooth.Lighting=value;}
    public bool? GoodfatherFirst{get;set;}
    public int ActiveCount{get;private set;}
    public int LibraryCount{get;private set;}
    public bool NativeFolders{get;private set;}
    public string Summary=>originals.Count>0?$"{originals.Count} Backlash originals   /   {ActiveCount} HD profiles   /   {Destination}":ActiveCount==0?Destination:NativeFolders?
        $"{ActiveCount} exported   /   {Path.Combine(Destination,Active)}   •   Start the game directly":
        $"{ActiveCount} of {LibraryCount} active   /   {Path.Combine(Destination,Active)}"+
        (ActiveCount<LibraryCount?"   •   Stock limit reached. Re-export preferred wrestlers to prioritize them.":"");

    static IEnumerable<string> Inventory(string root){
        foreach(var path in Directory.EnumerateFileSystemEntries(root).Order(StringComparer.Ordinal)){
            var attr=File.GetAttributes(path);
            Require(!attr.HasFlag(FileAttributes.ReparsePoint),"Links are not supported in Forge exports.");
            yield return path;
            if(attr.HasFlag(FileAttributes.Directory))
                foreach(var child in Inventory(path))yield return child;
        }
    }
    static string Fingerprint(string root){
        using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        foreach(var path in Inventory(root)){
            string relative=Path.GetRelativePath(root,path);
            if(relative==Marker)continue;
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes(relative+"\0"));
            if(File.Exists(path)){
                using var file=File.OpenRead(path);
                hash.AppendData(System.Security.Cryptography.SHA256.HashData(file));
            }
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
    const string Key="464F52474500000000000001";
    static readonly string CatalogPath=Path.Combine(".forge",Key,"HD");
    static readonly string IndexPath=Path.Combine("wrestlers",".forge-library");
    public static bool Native(string? game)=>Protocol(game)>0;
    public static int Protocol(string? game)=>ScanEngine(game,false);
    static int ScanEngine(string? game,bool checkMusic){
        if(string.IsNullOrWhiteSpace(game))return 0;
        string exe=Path.Combine(game,"Ultimate No Mercy.exe");
        if(!File.Exists(exe))return 0;
        using var file=File.OpenRead(exe);
        ReadOnlySpan<byte> tag=checkMusic ? "UNM_HD_MUSIC_NONE_V1"u8 : "UNM_NATIVE_ROSTER_V1"u8;
        int version=0;
        byte[] buffer=new byte[131072];
        int carry=0,n;
        while((n=file.Read(buffer,carry,buffer.Length-carry))>0){
            var data=buffer.AsSpan(0,carry+n);
            if(!checkMusic && data.IndexOf("UNM_NATIVE_ROSTER_V2"u8)>=0)return 2;
            if(data.IndexOf(tag)>=0)version=1;
            carry=Math.Min(tag.Length-1,data.Length);
            data[^carry..].CopyTo(buffer);
        }
        return version;
    }

    const string Pages="select_pages.json";
    string? priorPages;
    void PreparePages(string active,string previous,string? target){
        var current=Path.Combine(Destination,Pages);
        if(string.IsNullOrEmpty(target))return;
        var defaults=Path.Combine(target,"defaults",Pages);
        if(!File.Exists(defaults) || new FileInfo(current).LinkTarget!=null || Directory.Exists(current))return;
        if(!File.Exists(current) && gameTarget)return;
        string[] Members(string folder){
            string path=Path.Combine(folder,"Roster.json");
            return !File.Exists(path)?[]:System.Text.Json.JsonSerializer.Deserialize<SmoothEntry[]>(File.ReadAllBytes(path))!
                .Select(x=>x.Id).Where(x=>x.StartsWith("forge_type_",StringComparison.Ordinal)).ToArray();
        }
        var members=Members(active).ToList();
        var last=Members(previous).ToList();
        if(Directory.Exists(Path.Combine(previous,BenoitSelection.Box)))last.Add(BenoitSelection.Box);
        var row=System.Text.Json.JsonSerializer.Deserialize<SmoothEntry[]>(File.ReadAllBytes(Path.Combine(active,"Roster.json")))!
            .SingleOrDefault(e=>e.Id==BenoitSelection.Id);
        var bind=row!=null && BenoitSelection.BaseGame(target);
        if(bind)members.Add(BenoitSelection.Box);
        if(members.Count==0 && last.Count==0)return;
        string original=File.ReadAllText(defaults);
        string? before=File.Exists(current)?File.ReadAllText(current):null;
        if(before!=null && before!=original && before!=SharedSlots.PageLayout(original,last))return;
        if(before==null && File.Exists(Path.Combine(target,Pages)) && File.ReadAllText(Path.Combine(target,Pages))!=original)return;
        var next=SharedSlots.PageLayout(original,members);
        if(bind && next.Contains("\""+BenoitSelection.Box+"\"",StringComparison.Ordinal))BenoitSelection.Bind(active,row!,target);
        if(next==before)return;
        priorPages=before;
        File.WriteAllText(Path.Combine(stage,Pages),next);
        folders.Add(Pages);
    }

    void PrepareActive(CancellationToken cancel,int protocol,string? target){
        bool native=protocol>0;
        bool local=NativeFolders=protocol==2;
        var active=Path.Combine(stage,Active);
        var previous=Path.Combine(Destination,Active);
        var index=Path.Combine(Destination,IndexPath);
        var existingHD=local?Path.Combine(previous,"_hd"):Path.Combine(Destination,CatalogPath);
        foreach(var path in new[]{Path.Combine(Destination,"wrestlers"),previous,Path.Combine(Destination,".forge"),Path.GetDirectoryName(existingHD)!,existingHD})
            Require(new DirectoryInfo(path).LinkTarget==null,"Linked export directory.");
        Require(new FileInfo(index).LinkTarget==null && !Directory.Exists(index),"Invalid native catalog index.");
        bool localCatalog=Directory.Exists(Path.Combine(previous,"_hd"));
        Require(!localCatalog || local,"This collection requires native V2 support.");
        Require(!local || !File.Exists(index),"Use a clean destination for V2 or move the V1 collection and index aside.");
        bool oldNative=localCatalog || File.Exists(index);
        if(oldNative)Require(native && (localCatalog || File.ReadAllText(index)==Key) && Directory.Exists(previous) && Directory.Exists(existingHD),
            "This folder already contains a different engine catalog. Use a clean destination.");
        if(Directory.Exists(previous)){
            var marker=Path.Combine(previous,Marker);
            Require(File.Exists(marker) && Fingerprint(previous)==File.ReadAllText(marker),"The Forge collection has external changes. Move it aside before exporting.");
            Require(File.Exists(Path.Combine(previous,"Roster.json")),"Move the old 0.4.0 wrestlers/Forge folder aside before exporting.");
        }
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var groups=new List<List<LineupPick>>{new()};
        IEnumerable<string> sources=smooth.Packs.Select(n=>Path.Combine(stage,SmoothExport.Root,n));
        if(!oldNative && Directory.Exists(previous))sources=sources.Concat(SmoothRoster.Folders(previous));
        IEnumerable<LineupPick> ReadPrevious(){
            if(!oldNative)yield break;
            var rows=System.Text.Json.JsonSerializer.Deserialize<SmoothEntry[]>(File.ReadAllBytes(Path.Combine(previous,"Roster.json")))!;
            var pack=new SmoothPack(previous,rows){NativeHD=existingHD};
            foreach(var row in rows){
                // If this export explicitly removes Ministry, do not resurrect it
                // from the existing destination as an unrelated wrestler.
                if(row.Id.EndsWith(SharedSlots.MinistrySuffix,StringComparison.Ordinal) &&
                   wrestlers.Contains(row.Id[..^SharedSlots.MinistrySuffix.Length]))continue;
                Require(row.Id.Length>0 && Package.SafeId(row.Id)==row.Id && row.FirstSlot>=0 && row.Outfits.Length is >=1 and <=4 &&
                    row.EntrancePieces.Length==row.Outfits.Length,"Invalid native roster entry.");
                yield return new(pack,row);
            }
        }
        foreach(var pick in sources.SelectMany(MatchLineup.Library).Concat(ReadPrevious())){
            cancel.ThrowIfCancellationRequested();
            if(SharedSlots.Host(pick.Entry.Id)==pick.Entry.Id && ids.Contains(SharedSlots.Member(pick.Entry.Id)))continue;
            if(!ids.Add(pick.Entry.Id))continue;
            var group=native?groups[0]:groups.FirstOrDefault(g=>MatchLineup.Problem([..g,pick])==null);
            if(group==null){group=new();groups.Add(group);}
            group.Add(pick);
        }
        LibraryCount=ids.Count;
        ActiveCount=groups[0].Count;
        for(int i=0;i<groups.Count;i++){
            string temp=Path.Combine(stage,".lineup");
            string priorFamily=Path.Combine(previous,"families.json");
            bool rtc=GoodfatherFirst??(File.Exists(priorFamily) && File.ReadAllText(priorFamily).Contains("\"forge_rtc_goodfather\"",StringComparison.Ordinal));
            var pack=MatchLineup.Build(temp,groups[i],cancel,native,local,rtc);
            string dest=i==0?active:Path.Combine(active,"_extra",i.ToString("D3"),"Forge");
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            Directory.Move(Path.Combine(pack.Wrestlers,"Forge"),dest);
            var gear=Path.Combine(pack.Wrestlers,"Wardrobe");
            if(Directory.Exists(gear))Directory.Move(gear,Path.Combine(dest,"Wardrobe"));
            File.Move(Path.Combine(pack.Wrestlers,"families.json"),Path.Combine(dest,"families.json"));
            File.Move(Path.Combine(temp,"Roster.json"),Path.Combine(dest,"Roster.json"));
            if(Directory.Exists(Path.Combine(temp,"Media")))Directory.Move(Path.Combine(temp,"Media"),Path.Combine(dest,"_media"));
            if(local){
                Directory.Move(Path.Combine(temp,"HD"),Path.Combine(dest,"_hd"));
            }else if(native){
                string hd=Path.Combine(stage,CatalogPath);
                Directory.CreateDirectory(Path.GetDirectoryName(hd)!);
                Directory.Move(Path.Combine(temp,"HD"),hd);
                File.WriteAllText(Path.Combine(hd,Marker),Fingerprint(hd));
                folders.Add(CatalogPath);
                if(!oldNative){
                    Require(!Directory.Exists(existingHD),"Native model directory is occupied.");
                    File.WriteAllText(Path.Combine(stage,IndexPath),Key);
                    folders.Add(IndexPath);
                }
            }
            Directory.Delete(temp,true);
        }
        if(!native)FirstRoster=Path.Combine(Destination,Active);
        if(local)PreparePages(active,previous,target);
        File.WriteAllText(Path.Combine(active,Marker),Fingerprint(active));
        folders.Add(Active);
        Directory.Delete(Path.Combine(stage,SmoothExport.Root),true);
    }
    public string Commit(CancellationToken cancel=default,bool integrated=false,string? targetGame=null){
        cancel.ThrowIfCancellationRequested();
        Require(Count>0,"No files to export");
        smooth.Finish();
        if(smooth.Packs.Count>0){
            var target=gameTarget?Destination:!string.IsNullOrWhiteSpace(targetGame)?targetGame:Directory.GetParent(Path.GetDirectoryName(Destination)!)?.FullName;
            PrepareActive(cancel,integrated?2:Protocol(target),target);
        }
        cancel.ThrowIfCancellationRequested();
        if(gameTarget && originals.Count>0 && smooth.Packs.Count==0){
            var path=Path.Combine(Destination,Pages);
            if(File.Exists(path) && new FileInfo(path).LinkTarget==null){
                priorPages=File.ReadAllText(path);
                var layout=JsonNode.Parse(priorPages);
                if(layout?["pages"] is JsonArray pages && pages.Count<127 &&
                    !priorPages.Contains("Backlash CAWs",StringComparison.OrdinalIgnoreCase) &&
                    !priorPages.Contains("backlash_",StringComparison.OrdinalIgnoreCase)){
                    pages.Add(new JsonObject{["name"]="BACKLASH CAWS",["wrestlers"]=new JsonArray(new JsonObject{["game"]="Backlash CAWs"})});
                    File.WriteAllText(Path.Combine(stage,Pages),layout.ToJsonString(new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
                    folders.Add(Pages);
                }
            }
        }
        var backups=new Stack<string>();
        var moved=new Stack<string>();
        void Move(string from,string to,string relative){
            var dest=Path.Combine(to,relative);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            if(relative==IndexPath || relative==Pages || relative==Groups || relative==MenuPath || relative==MenuStamp)File.Move(Path.Combine(from,relative),dest);
            else Directory.Move(Path.Combine(from,relative),dest);
        }
        var backup=Path.Combine(stage,".previous");
        try{
            foreach(var relative in folders){
                cancel.ThrowIfCancellationRequested();
                if(relative==MenuPath || relative==MenuStamp){
                    var file=Path.Combine(Destination,relative);
                    Require(new DirectoryInfo(Path.GetDirectoryName(file)!).LinkTarget==null && new FileInfo(file).LinkTarget==null,"Linked music location.");
                    if(menuBefore!=null){
                        Require(File.Exists(file) && (relative==MenuPath?Sha(File.ReadAllBytes(file)):File.ReadAllText(file))==menuBefore,"Music changed during export.");
                        Move(Destination,backup,relative);backups.Push(relative);
                    }
                    if(!removeMenu){Move(stage,Destination,relative);moved.Push(relative);}
                    continue;
                }
                if(relative==Pages || relative==Groups){
                    var prior=relative==Groups?priorGroups:priorPages;
                    var page=Path.Combine(Destination,relative);
                    Require(new FileInfo(page).LinkTarget==null && (prior==null?!File.Exists(page):File.ReadAllText(page)==prior),"The page layout changed during export.");
                    if(prior!=null){
                        Move(Destination,backup,relative);
                        backups.Push(relative);
                    }
                    Move(stage,Destination,relative);
                    moved.Push(relative);
                    continue;
                }
                string current=Destination;
                foreach(string part in relative.Split(Path.DirectorySeparatorChar)){
                    current=Path.Combine(current,part);
                    var d=new DirectoryInfo(current);
                    Require(!File.Exists(current) && d.LinkTarget==null && (!d.Exists || !d.Attributes.HasFlag(FileAttributes.ReparsePoint)),"Cannot merge into a file or link");
                }
                if(Directory.Exists(current)){
                    var marker=Path.Combine(current,Marker);
                    Require((relative==Active || relative==CatalogPath || originals.Contains(relative) || bonus.Any(id=>relative==Path.Combine("arenas",id))) && File.Exists(marker) && Fingerprint(current)==File.ReadAllText(marker),
                        "Existing or edited files at "+relative+". Move them aside before exporting.");
                    Move(Destination,backup,relative);
                    backups.Push(relative);
                }
                Move(stage,Destination,relative);
                moved.Push(relative);
            }
        }catch{
            foreach(var relative in moved)Move(Destination,stage,relative);
            foreach(var relative in backups)Move(backup,Destination,relative);
            throw;
        }
        if(Directory.Exists(backup))Directory.Delete(backup,true);
        return Destination;
    }

    public void Dispose(){
        if(!Directory.Exists(Path.Combine(stage,".previous")) && Directory.Exists(stage) && new DirectoryInfo(stage).LinkTarget==null)Directory.Delete(stage,true);
    }
}
