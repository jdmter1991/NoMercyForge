using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Forge.Core.Formats;
namespace Forge.Core;

public sealed record SmoothEntry(string Id,string Name,int FirstSlot,string[] Outfits,int[] EntrancePieces,bool HasTheme,bool HasVideo)
{
    public string? SourceGame {get;init;}
    public string? FrontSpecial {get;init;}
    public bool HasCpuSettings {get;init;}
}

internal sealed class SmoothExport
{
    internal const string Root="Smooth Play";
    readonly string stage;
    readonly HashSet<string> ids=new(StringComparer.OrdinalIgnoreCase);
    readonly List<string> hidden=[];
    readonly List<string> contents=[];
    SmoothWardrobe wardrobe=new();
    int slot,pack;
    public List<string> Packs{get;}=[];
    readonly List<SmoothEntry> entries=[];
    public SmoothExport(string stage,int startingPack){this.stage=stage;pack=startingPack;}
    string Folder=>Path.Combine(stage,Root,$"Roster {pack:D2}");
    string Roster=>Path.Combine(Folder,"wrestlers");
    internal static void Write(string dir,string name,byte[] data){
        string path=Path.Combine(dir,name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream=new FileStream(path,FileMode.CreateNew);
        stream.Write(data);
    }
    public void Add(Package p,CancellationToken cancel,string? firstOutfit=null){
        var profile=JsonNode.Parse(p.Files["wrestler.json"])!.AsObject();
        var models=profile["wwe13_models"]!.AsArray().Select(v=>v!.GetValue<string>()).ToArray();
        Require(models.Length is >=1 and <=4,"Expected one to four outfits.");
        Require(models.All(m=>p.Files.ContainsKey(m) && m.EndsWith(".w13w",StringComparison.OrdinalIgnoreCase)) && models.Distinct().Count()==models.Length,"Invalid model list.");
        Require(p.Files.GetValueOrDefault("photo.bin")?.Length==2080,"Invalid wrestler portrait.");
        if(firstOutfit!=null){
            int index=Array.FindIndex(models,m=>Path.GetFileNameWithoutExtension(m).Split('_').Last()==firstOutfit);
            Require(index>=0,"The selected outfit is missing from this wrestler.");
            (models[0],models[index])=(models[index],models[0]);
        }
        var walk=new byte[]?[models.Length];
        var looks=new SmoothModel.Layer[models.Length][];
        for(int i=0;i<models.Length;i++){
            cancel.ThrowIfCancellationRequested();
            var entrance=p.FolderLooks?.Single(x=>x.Model==models[i]).Entrance;
            if(models.Length==1)entrance=p.Files.GetValueOrDefault("entrance.w13w");
            walk[i]=entrance;
            looks[i]=SmoothModel.Layers(p.Files[models[i]],entrance);
        }
        if(slot+models.Length>14 || wardrobe.Count+looks.Sum(x=>x.Length)>SmoothWardrobe.Capacity)Finish();
        if(slot==0)pack++;
        ids.Add(p.Identity);
        string[] outfits=models.Select(m=>Path.GetFileNameWithoutExtension(m).Split('_').Last()).ToArray();
        int[] pieces=looks.Select(l=>l.Length).ToArray();
        string label=profile["name"]?.GetValue<string>()??p.Identity.Replace('_',' ').ToUpperInvariant();
        bool chain=p.Files.ContainsKey(HoganChain.Index);
        bool hasCpu=profile.ContainsKey("moveset");
        string? special=chain?HoganChain.Title:(p.Identity==Package.Hollywood || p.Identity.StartsWith("sym_032_",StringComparison.Ordinal)) && p.Files.ContainsKey("moves.json")?"Strong Lariat":null;
        entries.Add(new(p.Identity,label,slot,outfits,pieces,p.Files.ContainsKey("theme.wav"),p.Files.ContainsKey("titantron.m2v")){
            FrontSpecial=special,HasCpuSettings=hasCpu,SourceGame=p.SourceCategory
        });
        if(p.SourceCategory!=null && entries.Count==1)contents.Add(p.SourceCategory+"   /   Separate wrestlers, original No Mercy roster retained");
        contents.Add(label+"   |   "+string.Join("   /   ",outfits.Select((m,i)=>$"Type {i+1}  {m}"+(pieces[i]>0?" + entrance":""))));
        if(special!=null){
            contents.Add("    Front SPECIAL   /   "+special+"   /   S damage");
            contents.Add("    Taunt with full spirit. Hold A for a front grapple and flick the stick during SPECIAL.");
            if(chain)contents.Add("    For the Irish whip SPECIAL, grapple with A, press C-Down and flick the stick as they rebound. Hogan boots them, cups his ear and runs for the leg drop.");
        }
        profile.Remove("wwe13_models");profile.Remove("entrance_model");
        var files=new Dictionary<string,byte[]>();
        files["wrestler.json"]=JsonSerializer.SerializeToUtf8Bytes(profile);
        files["photo.bin"]=p.Files["photo.bin"];
        if(p.Files.TryGetValue("photo.png",out var png))files["photo.png"]=png;
        if(p.Files.TryGetValue("moves.json",out var moves))files["moves.json"]=moves;
        foreach(var (name,data) in p.Files)
            if(HoganChain.IsFile(name))files.Add(name,data);
        // One source-quality copy per wrestler for the optional companion. Play.cmd
        // can still run the stock client alone using its own encoded tracks.
        var media=Path.Combine(Folder,"Media",p.Identity);
        if(p.Files.TryGetValue("theme.wav",out var theme)){
            Write(media,"theme.wav",theme);
            NativeMedia.Theme(theme,files,cancel);
        }
        if(p.Files.TryGetValue("titantron.m2v",out var video)){
            if(p.Files.ContainsKey("clip31.m2v")){
                byte[] Clip(string outfit)=>p.Files[outfit=="0322"?"clip31.m2v":"clip32.m2v"];
                video=Clip(outfits[0]);
                for(int j=1;j<outfits.Length;j++)if(Clip(outfits[j])!=video)Write(media,$"titantron_c{j}.m2v",Clip(outfits[j]));
            }
            Write(media,"titantron.m2v",video);
            files["video.bin"]=NativeMedia.Video(video,cancel);
        }
        string Main(int n)=>Path.Combine(Roster,"Forge",$"model_{n:D2}");
        string root=Main(slot);
        var costumes=new List<object>();
        // Pack numbers follow the game's path sort. Extra folders hold only the alternate
        // full meshes, with the primary profile's costume descriptors selecting the packs.
        for(int i=0;i<models.Length;i++,slot++){
            cancel.ThrowIfCancellationRequested();
            string dir=Main(slot);
            // A complete second skin uses the same HD blend, camera and interpolation
            // as the face. Keep the legacy layers only for older clients.
            if(walk[i] is byte[] complete && looks[i].Length>0){
                var combined=SmoothModel.Encode(complete,slot);
                foreach(string k in new[]{"hd.bin","hd.json","pictures.pak"})Write(Path.Combine(dir,"Entrance"),k,combined[k]);
            }
            var layers=wardrobe.Register(Roster,hidden,looks[i]);
            var hd=SmoothModel.Encode(p.Files[models[i]],slot,layers);
            foreach(string k in new[]{"hd.bin","hd.json","pictures.pak"})Write(dir,k,hd[k]);
            if(i==0)Write(root,"model/part.bin",hd["model/part.bin"]);
            else{
                string id=$"forge_costume_{slot:D2}";
                hidden.Add(id);
                Write(dir,"wrestler.json",JsonSerializer.SerializeToUtf8Bytes(new{id,name="FORGE",short_name="FORGE",based_on=p.Donor,@class="wrestler"}));
                Write(dir,"photo.bin",p.Files["photo.bin"]);
            }
            string descriptor=$"c{i}.bin";
            Write(root,"model/"+descriptor,hd["model/smooth.bin"]);
            var c=JsonNode.Parse(hd["model/model.json"])!["costumes"]![0]!.DeepClone();
            c["descriptor"]=descriptor;costumes.Add(c);
        }
        while(costumes.Count<4)costumes.Add(costumes[0]);
        files["model/model.json"]=JsonSerializer.SerializeToUtf8Bytes(new{files=new[]{"part.bin"},costumes});
        foreach(var (name,data) in files)Write(root,name,data);
    }
    public bool Finish(){
        if(slot==0)return false;
        foreach(string id in Install.StockIds.Except(ids)){
            Write(Path.Combine(Roster,"No Mercy",id),"wrestler.json",JsonSerializer.SerializeToUtf8Bytes(new{id,builtin=id}));
        }
        Write(Roster,"families.json",JsonSerializer.SerializeToUtf8Bytes(new{hidden=hidden.Select(wrestler=>new{wrestler})}));
        string script="""
@echo off
setlocal DisableDelayedExpansion
pushd "%~dp0..\.."
if not exist "Ultimate No Mercy.exe" (
  echo Copy the Smooth Play folder beside Ultimate No Mercy.exe first.
  pause
  popd
  exit /b 1
)
if exist "NoMercyForge\NoMercyForge.exe" (
  "NoMercyForge\NoMercyForge.exe" --play "%CD%" "%~dp0."
  popd
  exit /b
)
set "WCW_CONTENT_DIR=%CD%\content"
set "WCW_WRESTLERS_DIR=%~dp0wrestlers"
set "WCW_MEDIA=0"
"Ultimate No Mercy.exe"
popd
""";
        Write(Folder,"Play.cmd",Encoding.ASCII.GetBytes(script.ReplaceLineEndings("\r\n")+"\r\n"));
        Write(Folder,"Roster.txt",Encoding.UTF8.GetBytes(string.Join(Environment.NewLine,contents)));
        Write(Folder,"Roster.json",JsonSerializer.SerializeToUtf8Bytes(entries,new JsonSerializerOptions{WriteIndented=true}));
        Packs.Add(Path.GetFileName(Folder));
        ids.Clear();hidden.Clear();contents.Clear();entries.Clear();wardrobe=new();slot=0;return true;
    }
}
