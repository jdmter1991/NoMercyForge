using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>Build a portable overlay with no game, save data or machine-specific history.</summary>
public sealed class CopyExport : IDisposable
{
    readonly string stage;
    readonly List<string> folders=[];
    public string Destination {get;}
    public int Count=>folders.Count;
    public CopyExport(string parent){
        Require(!string.IsNullOrWhiteSpace(parent),"Choose a parent folder for Export.");
        var dir=new DirectoryInfo(parent);
        Require(dir.Exists,"Choose an existing folder for Export.");
        Destination=dir.Name.Equals("Export",StringComparison.OrdinalIgnoreCase)?dir.FullName:Path.Combine(dir.FullName,"Export");
        for(var node=new DirectoryInfo(Destination);node!=null;node=node.Parent){
            Require(node.LinkTarget==null && (!node.Exists || !node.Attributes.HasFlag(FileAttributes.ReparsePoint)),"Choose a folder without links.");
            Require(!File.Exists(Path.Combine(node.FullName,"Ultimate No Mercy.exe")),"Choose a folder outside the game.");
        }
        stage=Path.Combine(Path.GetDirectoryName(Destination)!,".forge-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
    }
    void Add(string relative,Dictionary<string,byte[]> files){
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
    public void Add(Package p){
        Require(Unm.StockHeightCode(p.Donor)!=null,"Choose a built-in No Mercy donor for a portable export.");
        string group=p.Replace!=null?"No Mercy":p.Identity.StartsWith("hcp_")?"Here Comes the Pain":"Shut Your Mouth";
        Require(p.Replace==null || p.Identity==p.Replace && Unm.StockHeightCode(p.Identity)!=null,"Unknown stock wrestler");
        Require(p.Identity==Package.SafeId(p.Identity) && p.Identity.Length>0,"Invalid wrestler ID");
        Add(Path.Combine("wrestlers",group,p.Identity),p.Files);
    }
    public void Add(ArenaPackage p)=>Add(Path.Combine("arenas",ArenaInstall.Identity),new(){["arena.w13"]=p.Picture,["arena.json"]=p.Metadata});
    public void AddTitles(Catalog c)=>Add(Path.Combine("texturepacks",TitlePack.Identity),TitlePack.Pictures(c));
    public void AddMatches(Catalog c,IReadOnlySet<string>? selected,CancellationToken cancel,IProgress<string>? progress=null,bool theme=true,bool video=true){
        var rows=Install.StockMatches(c).Where(x=>x.Status=="Ready" && (selected==null || selected.Contains(x.Source))).ToArray();
        Require(rows.Length>0 && (selected==null || selected.Count==rows.Length),"Review the selected stock matches.");
        int n=0;
        foreach(var row in rows){
            cancel.ThrowIfCancellationRequested();
            progress?.Report($"Packaging {row.Name}   •   {++n} of {rows.Length}");
            Add(Package.Create(c,c.Find(row.Source),replace:row.Target,theme:theme,video:video,cancel:cancel));
        }
    }
    public string Commit(CancellationToken cancel=default){
        cancel.ThrowIfCancellationRequested();
        Require(Count>0,"No files to export");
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
