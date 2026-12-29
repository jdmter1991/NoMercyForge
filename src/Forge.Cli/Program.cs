using Forge.Core;
using System.Text.Json;
using System.Globalization;
using System.Numerics;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
var stop=new CancellationTokenSource();
Console.CancelKeyPress+=(_,ev)=>{ev.Cancel=true;stop.Cancel();};
void Print(object result)=>Console.WriteLine(JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
string? Option(string name){
    int i=Array.IndexOf(args,"--"+name);
    if(i<0)return null;
    if(i+1==args.Length || args[i+1].StartsWith("--"))throw new ArgumentException("Expected --"+name+" VALUE");
    return args[i+1];
}
string Need(string key)=>Option(key)??throw new ArgumentException("Missing --"+key);
bool Flag(string key)=>args.Contains("--"+key);
void Save(string path,byte[] bytes){
    path=Path.GetFullPath(path);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    if(File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))return;
    using var file=new FileStream(path,FileMode.CreateNew);
    file.Write(bytes);
}
object Run(){
    string op=args.FirstOrDefault()??"help";
    if(op is "help" or "--help" or "-h")return new {
        usage="forge OPERATION --source PATH [--entry CH2/EMD2/0322] [--game PORTABLE] [--out PATH]",
        editor="pac-list, pac-extract or pac-inject --source ARCHIVE --out NEW_FILE [--target MEMBER] [--unpack] [--inject FILE] [--editor PATH_TO_pac_CMD.exe for list/extract]",
        operations="export-folder scan inspect extract preview-report map moves titles convert validate plan install verify rollback",
        flags="--stands FILE.w13d --member NUMBER (decimal) --matches [--select 0070,0322] --titles --apply --undo --sym-size --all --one-outfit --no-theme --no-video --upgrade --donor ID --glb --rom PATH --id ID --pelvis HEIGHT"
    };
    Install Game()=>new(Need("game"));
    if(op=="verify" && Flag("titles"))return TitlePack.Verify(Need("game"));
    if(op=="rollback" && Flag("matches"))return Game().RestoreMatches();
    if(op is "verify" or "rollback"){
        var id=Option("id")??Package.Hollywood;
        if(id==ArenaInstall.Identity){var arena=new ArenaInstall(Need("game"));return op=="verify"?arena.Verify():arena.Rollback();}
        return op=="verify"?Game().Verify(id):Game().Rollback(id);
    }
    if(op=="validate" && Option("rom") is string rom)return new{normalizedSha1=Formats.CheckRom(rom),accepted=true};
    if(op is "pac-list" or "pac-extract" or "pac-inject"){
        var target=op=="pac-list"?null:Need("target");
        string source=Need("source");
        if(Flag("unpack") && op!="pac-extract" || Flag("inject") && op!="pac-inject")
            throw new ArgumentException("Use --unpack with pac-extract or --inject with pac-inject.");
        if(Flag("editor") && (op=="pac-inject" || Flag("unpack")))throw new ArgumentException("External editor supports raw list and extract only.");
        var data=Option("editor") is string editor?PacEditor.Run(editor,source,target,stop.Token):
            PacArchive.Run(source,target,op=="pac-inject"?Need("inject"):null,Flag("unpack"));
        Save(Need("out"),data);
        return new{bytes=data.Length};
    }
    var c=new Catalog(Need("source"),stop.Token);
    HashSet<string>? selected=null;
    if(Option("select") is string selection){
        if(!Flag("matches") || op is not ("export-folder" or "install" or "plan"))throw new ArgumentException("Use --select with --matches.");
        selected=selection.Split(',',StringSplitOptions.TrimEntries).Select(id=>c.Find(id).Key).ToHashSet();
    }
    if(op=="export-folder"){
        using var export=new CopyExport(Need("out"));
        if(Flag("matches"))export.AddMatches(c,selected,stop.Token,theme:!Flag("no-theme"),video:!Flag("no-video"));
        else if(Flag("titles"))export.AddTitles(c);
        else{
            var input=c.Find(Need("entry"));
            if(input.Kind=="Stage")export.Add(ArenaExport.Export(c,input,Option("stands")));
            else export.Add(Package.Create(c,input,Option("donor"),Flag("upgrade")?Package.Candidate(input):null,
                !Flag("one-outfit"),null,!Flag("no-theme"),!Flag("no-video"),stop.Token,null,Flag("sym-size")));
        }
        return new{folder=export.Commit(stop.Token),export.Count};
    }
    if(op=="titles"){
        var game=Game();
        if(Flag("apply") && Flag("undo"))throw new ArgumentException("Choose apply or undo");
        if(Flag("apply") || Flag("undo"))return game.SyncTitles(c,Flag("undo"));
        return new{champions=game.Champions(),mapped=new[]{ "world 0172","tag 0176","ic 0174","european 0177","hardcore 0175" }};
    }
    if(op=="scan")return new{profile=c.Game,c.Boot,c.Volume,c.Reviewed,c.Build,counts=c.Entries.GroupBy(e=>e.Kind).ToDictionary(g=>g.Key,g=>g.Count()),entries=c.Entries};
    if(Flag("matches") && op is "plan" or "install"){
        var game=Game();
        if(op=="plan")return selected==null?game.Matching(c):game.Matching(c).Where(r=>selected.Contains(r.Source)).ToArray();
        return game.ApplyMatches(c,selected,stop.Token,theme:!Flag("no-theme"),video:!Flag("no-video"));
    }
    if(op=="map" || op=="plan" && Flag("all")){
        var game=Game();var rows=game.Map(c).ToArray();
        return new{c.Build,activeFolders=game.Rows().Count,proposed=rows.GroupBy(x=>x.Recommendation).ToDictionary(g=>g.Key,g=>g.Count()),rows};
    }
    if(op=="validate" && Flag("all")){
        var results=new List<object>();int ok=0,bad=0;
        foreach(var e in c.Entries.Where(x=>x.Kind is "Wrestler" or "Belt" or "Accessory" or "Stage" or "Untextured")){
            stop.Token.ThrowIfCancellationRequested();
            try{
                var a=e.Kind=="Stage"?Stage.Assemble(c,e):c.Decode(e);
                BodySize? size=null;
                if(e.Kind=="Wrestler"){
                    if(c.Reviewed)size=BodySize.Read(c,e,useSymSize:Flag("sym-size"));
                    Weighted.Read(size!=null?size.Encode(a):Unm.Model(a.Scene,a.Textures),e);
                }
                results.Add(new{e.Key,triangles=a.Scene.Triangles.Length,a.OpaqueCorrections,size});ok++;
            }catch(Exception ex){results.Add(new{e.Key,error=ex.Message});bad++;}
        }
        if(bad>0)Environment.ExitCode=3;
        return new{ok,bad,results};
    }
    var entry=c.Find(Option("entry")??(c.Hctp?"0000":"0322"));
    int? member=Option("member") is string value?int.Parse(value):null;
    if(op=="moves"){
        var profile=SymMoveProfile.Read(c,entry);
        var plan=NewMoves.Suggest(entry,profile);
        return new{entry.Key,entry.Name,source=profile,plan.Donor,plan.Overrides,plan.Report};
    }
    if(op=="extract"){
        byte[] raw=member.HasValue?c.Member(entry,member.Value):c.Raw(entry);
        Save(Need("out"),raw);return new{entry.Key,member,bytes=raw.Length,sha256=Formats.Sha(raw)};
    }
    if(op=="inspect"){
        var raw=c.Raw(entry);
        return new{entry,c.Build,sha256=Formats.Sha(raw),members=raw.AsSpan().StartsWith("PAC "u8)?Formats.Members(raw).Select(x=>new{id=x.Key,offset=x.Value.Start.Value,length=x.Value.End.Value-x.Value.Start.Value}):null};
    }
    if(op is "preview-report" or "validate" || op=="convert" && Flag("glb")){
        var a=entry.Kind=="Stage" && member==null?Stage.Assemble(c,entry):c.Decode(entry,member);
        var s=a.Scene;
        if(op=="convert"){
            var bytes=Glb.Export(s,a.Textures);
            Save(Need("out"),bytes);
            return new{entry.Key,format="GLB",bytes=bytes.Length,sha256=Formats.Sha(bytes)};
        }
        if(Option("out") is string output)Save(output,Png.Encode(Portraits.Render(a,512,false)));
        var size=entry.Kind=="Wrestler" && c.Reviewed?BodySize.Read(c,entry,Flag("upgrade")?Package.Candidate(entry):null,Flag("sym-size")):null;
        var fit=entry.Kind=="Wrestler"?Unm.Measure(s,size?.BodyPelvis??91.7f):null;
        if(op=="validate" && fit!=null)Weighted.Read(size!=null?size.Encode(a):Unm.Model(s,a.Textures),entry);
        return new{entry,a.Member,size,a.OpaqueCorrections,s.Name,vertices=s.Vertices.Length,triangles=s.Triangles.Length,joints=s.Joints.Length,
            materialGroups=s.Triangles.Select(t=>t.Material).Distinct().Count(),textures=a.Textures.Select(t=>new{t.Name,t.Width,t.Height}),
            missing=s.TextureNames.Except(a.Textures.Select(t=>t.Name),StringComparer.OrdinalIgnoreCase),fit,
            bounds=new[]{s.Vertices.Select(v=>v.Position).Aggregate(Vector3.Min).ToString(),s.Vertices.Select(v=>v.Position).Aggregate(Vector3.Max).ToString()}};
    }
    if(op is not ("convert" or "install" or "plan"))throw new ArgumentException("Unknown operation");
    if(Flag("all"))throw new ArgumentException("Use map or plan --all for roster review");
    if(entry.Kind=="Belt" && op=="convert"){
        var belt=c.Decode(entry);var body=c.Decode(c.Find(Option("wearer")??"0322"));
        var dir=Path.Combine(Need("out"),"SYM-"+entry.Id);
        foreach(var (label,img) in BeltExport.Previews(belt,body,512))
            Save(Path.Combine(dir,label+".png"),Png.Encode(img));
        var fitted=BeltExport.Fit(belt,body);
        Save(Path.Combine(dir,"waist.glb"),Glb.Export(fitted.Scene,fitted.Textures));
        return new{dir,format="Belt preview",installed=false};
    }
    if(entry.Kind=="Stage" && op!="convert"){
        var install=new ArenaInstall(Need("game"));
        var arena=ArenaExport.Export(c,entry,Option("stands"));
        return op=="plan"?install.Plan(arena):install.Apply(arena);
    }
    if(op=="convert" && entry.Kind=="Stage"){
        var arena=ArenaExport.Export(c,entry,Option("stands"));
        string dest=Path.Combine(Need("out"),"SYM 2002 Stage 00");
        foreach(var file in arena.Files())Save(Path.Combine(dest,file.Key),file.Value);
        Save(Path.Combine(dest,"fit.json"),arena.Report);
        return new{dest,experimental=true,installed=false};
    }
    if(entry.Kind!="Wrestler")throw new InvalidDataException("This asset supports inspection and convert --glb only");
    var p=Package.Create(c,entry,Option("donor"),Flag("upgrade")?Package.Candidate(entry):null,!Flag("one-outfit"),Option("pelvis") is string height?float.Parse(height):null,!Flag("no-theme"),!Flag("no-video"),stop.Token,null,Flag("sym-size"));
    if(op=="convert"){
        string folder=Path.Combine(Need("out"),"wrestlers",c.Game,p.Identity);
        if(p.Replace!=null)throw new ArgumentException("Use plan and install --upgrade for an in-place stock change");
        if(File.Exists(Path.Combine(Need("out"),"Ultimate No Mercy.exe")))throw new ArgumentException("Use install for a game directory");
        p.Export(folder);
        return new{folder,p.Identity,p.Donor,files=p.Files.ToDictionary(k=>k.Key,k=>Formats.Sha(k.Value))};
    }
    return op=="plan"?Game().Plan(p):Game().Apply(p);
}
try{Print(Run());}
catch(Exception ex){
    Environment.ExitCode=ex switch{OperationCanceledException=>130,ArgumentException=>2,InvalidDataException=>3,IOException=>4,_=>1};
    Console.Error.WriteLine(JsonSerializer.Serialize(new{error=ex.Message,code=Environment.ExitCode}));
}
