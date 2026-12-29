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
    public int Count=>wrestlers.Count+folders.Count(f=>!f.StartsWith(SmoothExport.Root+Path.DirectorySeparatorChar,StringComparison.Ordinal));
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
                (File.Exists(Path.Combine(node.FullName,"ForgeLive.v1")) && string.Equals(Destination,Path.Combine(node.FullName,"Forge","Export"),StringComparison.OrdinalIgnoreCase)),"Choose a folder outside the game.");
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
        Require(!gameTarget,"Use the arena or title installer for this game folder.");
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
    public void Add(ArenaPackage p)=>Add(Path.Combine("arenas",ArenaInstall.Identity),p.Files());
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
    public string Commit(CancellationToken cancel=default){
        cancel.ThrowIfCancellationRequested();
        Require(Count>0,"No files to export");
        smooth.Finish();
        foreach(string name in smooth.Packs){
            string relative=Path.Combine(SmoothExport.Root,name);
            folders.Add(relative);
            FirstRoster??=Path.Combine(Destination,relative);
        }
        if(!Directory.Exists(Destination)){Directory.Move(stage,Destination);return Destination;}
        foreach(var relative in folders){
            string current=Destination;
            foreach(string part in relative.Split(Path.DirectorySeparatorChar)){
                current=Path.Combine(current,part);
                var d=new DirectoryInfo(current);
                Require(!File.Exists(current) && d.LinkTarget==null && (!d.Exists || !d.Attributes.HasFlag(FileAttributes.ReparsePoint)),"Cannot merge into a file or link");
            }
            Require(!Directory.Exists(current),"Already exported. Choose another parent folder for "+relative);
        }
        Stack<string> moved=new();
        try{
            foreach(var relative in folders){
                var path=Path.Combine(Destination,relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                Directory.Move(Path.Combine(stage,relative),path);
                moved.Push(relative);
            }
        }catch{
            foreach(var relative in moved)Directory.Move(Path.Combine(Destination,relative),Path.Combine(stage,relative));
            throw;
        }
        return Destination;
    }
    public void Dispose(){
        if(Directory.Exists(stage) && new DirectoryInfo(stage).LinkTarget==null)Directory.Delete(stage,true);
    }
}
