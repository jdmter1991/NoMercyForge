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
    public int Count=>wrestlers.Count+folders.Count(f=>f!=Active && !f.StartsWith(SmoothExport.Root+Path.DirectorySeparatorChar,StringComparison.Ordinal));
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
        var root=new DirectoryInfo(Path.Combine(Destination,SmoothExport.Root));
        Require(root.LinkTarget==null && !File.Exists(root.FullName),"Smooth Play must be a regular folder.");
        int number=0;
        if(root.Exists)foreach(var entry in root.EnumerateDirectories("Roster *"))
            if(int.TryParse(entry.Name.AsSpan(7),out int n)&&n>number)number=n;
        Require(number<9999,"Choose another Smooth Play destination.");
        stage=Path.Combine(game?Destination:Path.GetDirectoryName(Destination)!,".forge-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        smooth=new SmoothExport(stage,number);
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
    public void Add(Package p,CancellationToken cancel=default,string? firstOutfit=null){
        Require(Unm.StockHeightCode(p.Donor)!=null,"Choose a built-in No Mercy donor for a portable export.");
        Require(p.Replace==null || p.Identity==p.Replace && Unm.StockHeightCode(p.Identity)!=null,"Unknown stock wrestler");
        Require(p.Identity==Package.SafeId(p.Identity) && p.Identity.Length>0,"Invalid wrestler ID");
        Require(p.Files.Keys.All(k=>HoganChain.IsFile(k) || k.Length>0 && k is not ("." or "..") && k.IndexOfAny(Path.GetInvalidFileNameChars())<0),"Invalid package path.");
        Require(!wrestlers.Contains(p.Identity),"Duplicate wrestler in this roster.");
        smooth.Add(p,cancel,firstOutfit);
        wrestlers.Add(p.Identity);
    }
    public void Add(ArenaPackage p)=>Add(Path.Combine("arenas",p.Folder),p.Files());
    public void AddTitles(Catalog c,string[]? choices=null)=>Add(Path.Combine("texturepacks",TitlePack.Identity),TitlePack.Pictures(c,choices));
    public void AddMatches(Catalog c,IReadOnlySet<string>? selected,CancellationToken cancel,IProgress<string>? progress=null,bool theme=true,bool video=true,string? firstOutfit=null,bool sourceGame=false){
        var offers=sourceGame?Install.SourceRoster(c):Install.StockMatches(c);
        var rows=sourceGame && selected==null?offers:Install.SelectRoster(offers,selected);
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
    public int ActiveCount{get;private set;}
    public int LibraryCount{get;private set;}
    public string Summary=>ActiveCount==0?Destination:
        $"{ActiveCount} of {LibraryCount} active   /   {Path.Combine(Destination,Active)}"+
        (ActiveCount<LibraryCount?"   •   Play / Lineup for more":"");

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
    void PrepareActive(CancellationToken cancel){
        var picks=new List<LineupPick>();
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var library=Path.Combine(Destination,SmoothExport.Root);
        var previous=Directory.Exists(library)?SmoothRoster.Folders(library).Reverse():Enumerable.Empty<string>();
        foreach(var folder in smooth.Packs.Select(n=>Path.Combine(stage,SmoothExport.Root,n)).Concat(previous)){
            cancel.ThrowIfCancellationRequested();
            Require(!File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint),"Linked roster folder.");
            foreach(var file in Inventory(folder))cancel.ThrowIfCancellationRequested();
            foreach(var pick in MatchLineup.Library(folder)){
                if(!ids.Add(pick.Entry.Id))continue;
                if(MatchLineup.Problem([..picks,pick])==null)picks.Add(pick);
            }
        }
        LibraryCount=ids.Count;
        ActiveCount=picks.Count;
        var temp=Path.Combine(stage,".lineup");
        var pack=MatchLineup.Build(temp,picks,cancel);
        var active=Path.Combine(stage,Active);
        Directory.CreateDirectory(Path.GetDirectoryName(active)!);
        Directory.Move(Path.Combine(pack.Wrestlers,"Forge"),active);
        var gear=Path.Combine(pack.Wrestlers,"Wardrobe");
        if(Directory.Exists(gear))Directory.Move(gear,Path.Combine(active,"Wardrobe"));
        File.Move(Path.Combine(pack.Wrestlers,"families.json"),Path.Combine(active,"families.json"));
        // Stock lazy loading can assign different HD indices when the user changes Type.
        File.WriteAllText(Path.Combine(active,"Play.cmd"),"""
@echo off
setlocal DisableDelayedExpansion
pushd "%~dp0..\.."
if not exist "Ultimate No Mercy.exe" (
  echo Copy the contents of Export into the game folder first.
  pause
  popd
  exit /b 1
)
set "WCW_CONTENT_DIR=%CD%\content"
set "WCW_WRESTLERS_DIR=%CD%\wrestlers"
set "WCW_MEDIA=0"
"Ultimate No Mercy.exe"
popd
""".ReplaceLineEndings("\r\n")+"\r\n",System.Text.Encoding.ASCII);
        File.WriteAllText(Path.Combine(active,Marker),Fingerprint(active));
        Directory.Delete(temp,true);
        folders.Add(Active);
    }
    public string Commit(CancellationToken cancel=default,bool integrated=false){
        cancel.ThrowIfCancellationRequested();
        Require(Count>0,"No files to export");
        smooth.Finish();
        foreach(string name in smooth.Packs){
            string relative=Path.Combine(SmoothExport.Root,name);
            folders.Add(relative);
            FirstRoster??=Path.Combine(Destination,relative);
        }
        if(smooth.Packs.Count>0 && !(integrated && !gameTarget))PrepareActive(cancel);
        cancel.ThrowIfCancellationRequested();
        if(!Directory.Exists(Destination)){Directory.Move(stage,Destination);return Destination;}
        string? existing=null;
        foreach(var relative in folders){
            string current=Destination;
            foreach(string part in relative.Split(Path.DirectorySeparatorChar)){
                current=Path.Combine(current,part);
                var d=new DirectoryInfo(current);
                Require(!File.Exists(current) && d.LinkTarget==null && (!d.Exists || !d.Attributes.HasFlag(FileAttributes.ReparsePoint)),"Cannot merge into a file or link");
            }
            if(relative==Active && Directory.Exists(current)){
                var marker=Path.Combine(current,Marker);
                Require(File.Exists(marker) && Fingerprint(current)==File.ReadAllText(marker),
                    "The Forge folder contains unmanaged or edited files. Move it aside before exporting.");
                existing=current;
                continue;
            }
            Require(!Directory.Exists(current),"Already exported. Choose another parent folder for "+relative);
        }
        var backup=Path.Combine(stage,".previous");
        Stack<string> moved=new();
        cancel.ThrowIfCancellationRequested();
        if(existing!=null)Directory.Move(existing,backup);
        try{
            foreach(var relative in folders){
                var path=Path.Combine(Destination,relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                Directory.Move(Path.Combine(stage,relative),path);
                moved.Push(relative);
            }
        }catch{
            foreach(var relative in moved)Directory.Move(Path.Combine(Destination,relative),Path.Combine(stage,relative));
            if(existing!=null)Directory.Move(backup,existing);
            throw;
        }
        if(existing!=null)Directory.Delete(backup,true);
        return Destination;
    }
    public void Dispose(){
        if(!Directory.Exists(Path.Combine(stage,".previous")) && Directory.Exists(stage) && new DirectoryInfo(stage).LinkTarget==null)Directory.Delete(stage,true);
    }
}
