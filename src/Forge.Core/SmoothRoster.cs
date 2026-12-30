using System.Diagnostics;
using System.Text.Json;
using static Forge.Core.Formats;

namespace Forge.Core;

public sealed record SmoothPack(string Folder,SmoothEntry[] Entries)
{
    internal string? NativeHD {get;init;}
    public bool Installed=>Path.GetFileName(Folder)=="Forge" && File.Exists(Path.Combine(Folder,"families.json"));
    public string Wrestlers=>Installed?Path.GetDirectoryName(Folder)!:Path.Combine(Folder,"wrestlers");
    public string Wardrobe=>Path.Combine(Installed?Folder:Wrestlers,"Wardrobe");
    public string Title=>Path.GetFileName(Folder)+(Entries.FirstOrDefault()?.SourceGame is string game?"   /   "+game:"")+"   /   "+Entries.Length+" wrestlers   /   "+Entries.Sum(e=>e.Outfits.Length)+" outfits";
    public string Media(SmoothEntry e,string file)=>NativeHD!=null?Path.Combine(Folder,$"model_{e.FirstSlot:D2}",file):Path.Combine(Folder,Installed?"_media":"Media",e.Id,file);
}

public static class SmoothRoster
{
    static bool Manifest(string folder)=>File.Exists(Path.Combine(folder,"Roster.json"));
    public static string[] Folders(string path){
        if(string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))return [];
        string source=Path.GetFullPath(path);
        foreach(var active in new[]{source,Path.Combine(source,"wrestlers","Forge"),Path.Combine(source,"Export","wrestlers","Forge")}){
            if(!Manifest(active))continue;
            string extra=Path.Combine(active,"_extra");
            if(!Directory.Exists(extra))return [active];
            return [active,..Directory.EnumerateDirectories(extra).Order().Select(d=>Path.Combine(d,"Forge")).Where(Manifest)];
        }
        if(Path.GetFileName(source)=="wrestlers" && Path.GetDirectoryName(source) is string parent && Manifest(parent))return [parent];
        foreach(var root in new[]{Path.Combine(source,"Export",SmoothExport.Root),Path.Combine(source,SmoothExport.Root),source}){
            if(!Directory.Exists(root))continue;
            var found=Directory.EnumerateDirectories(root,"Roster *").Where(Manifest)
                .OrderBy(f=>int.TryParse(Path.GetFileName(f).AsSpan(7),out int n)?n:int.MaxValue).ToArray();
            if(found.Length>0)return found;
        }
        return [];
    }

    public static SmoothPack Open(string path){
        var folder=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var file=new FileInfo(Path.Combine(folder,"Roster.json"));
        Require(file.Exists && file.Length is >0 and <131072,"Choose an exported Smooth Play roster containing Roster.json.");
        var entries=JsonSerializer.Deserialize<SmoothEntry[]>(File.ReadAllBytes(file.FullName))??[];
        Require(entries.Length is >0 and <=14,"Invalid roster size.");
        var pack=new SmoothPack(folder,entries);
        HashSet<string> ids=[];
        int slot=0,pieces=0;
        foreach(var e in entries){
            Require(e.Id.Length is >0 and <=63 && e.Id==Package.SafeId(e.Id) && ids.Add(e.Id),"Invalid wrestler identity.");
            Require(e.FirstSlot==slot && e.Outfits.Length is >=1 and <=4 && slot+e.Outfits.Length<=14 &&
                e.EntrancePieces.Length==e.Outfits.Length && e.EntrancePieces.All(x=>x is >=0 and <=8),"Invalid outfit slots.");
            foreach(var look in e.Outfits){
                Require(look.Length is >0 and <=10 && look.All(char.IsAsciiDigit),"Invalid outfit ID.");
                string f=Path.Combine(pack.Wrestlers,"Forge",$"model_{slot++:D2}");
                foreach(string part in new[]{"hd.bin","hd.json","pictures.pak","wrestler.json"})
                    Require(File.Exists(Path.Combine(f,part)),"Missing "+part+" for "+e.Name);
                using var profile=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(f,"wrestler.json")));
                if(slot==e.FirstSlot+1){
                    Require(profile.RootElement.GetProperty("id").GetString()==e.Id,"Roster order has changed.");
                    if(e.FrontSpecial==HoganChain.Title)HoganChain.Verify(f);
                    if(e.HasCpuSettings)Require(profile.RootElement.TryGetProperty("moveset",out var moveset) &&
                        moveset.ValueKind==JsonValueKind.String && moveset.GetString() is {Length:432} hex && hex.All(char.IsAsciiHexDigit),
                        "Incomplete CPU settings for "+e.Name+".");
                }
            }
            pieces+=e.EntrancePieces.Sum();
        }
        Require(pieces<=SmoothWardrobe.Capacity,"Too many entrance attachments.");
        for(int i=1;i<=pieces;i++){
            string dir=Path.Combine(pack.Wardrobe,$"forge_layer_{i:D2}");
            foreach(string part in new[]{"off.w13w","gear.w13w","wrestler.json"})
                Require(File.Exists(Path.Combine(dir,part)),"Incomplete entrance layer "+i);
        }
        return pack;
    }

    public static ProcessStartInfo Game(string game,string roster){
        game=Path.GetFullPath(game);
        var exe=Path.Combine(game,"Ultimate No Mercy.exe");
        Require(File.Exists(exe) && Directory.Exists(Path.Combine(game,"content")),"Select an initialized Ultimate No Mercy folder.");
        Require(Directory.Exists(roster),"The exported roster is missing.");
        var start=new ProcessStartInfo(exe){WorkingDirectory=game,UseShellExecute=false};
        start.Environment["WCW_WRESTLERS_DIR"]=Path.GetFullPath(roster);
        start.Environment["WCW_CONTENT_DIR"]=Path.Combine(game,"content");
        // Eager model registration is required before UNM freezes the HD pack list.
        start.Environment["WCW_MEDIA"]="0";
        return start;
    }
    public static Process Launch(string game,string roster)=>
        Process.Start(Game(game,roster))??throw new InvalidOperationException("Could not start Ultimate No Mercy.");
}
