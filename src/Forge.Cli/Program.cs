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
    if(op=="export-list"){
        var roster=Option("list") is string list?SavedRoster.Parse(File.ReadAllText(list)):SavedRoster.Preset2002();
        if(Flag("backlash-music"))roster=roster with{BacklashMusic=true};
        if(Flag("add-caws"))roster=roster.WithPersonalSlots(SavedRoster.LoadPersonalSlots());
        var paths=new Dictionary<string,string>{{"SYM",Option("sym")??""},{"Ultimate",Option("ultimate")??""},{"HCTP",Option("hctp")??""},{"OriginalSYM",Option("original-sym")??""}};
        paths["Backlash"]=Option("backlash")??"";
        return roster.Export(paths,Option("game")??Need("out"),Option("game")!=null,Option("game"),stop.Token,new Progress<string>(Console.Error.WriteLine),Option("sym-hd"));
    }
    if(op=="live-index"){
        var root=Need("source");
        var folder=Path.GetFullPath(root);
        return new{folder,catalog=LivePlay.Activate(folder,stop.Token)};
    }
    if(op=="lineup"){
        _=Need("source");
        var library=args.Select((arg,i)=>(arg,i)).Where(x=>x.arg=="--source")
            .SelectMany(x=>MatchLineup.Library(x.i+1<args.Length?args[x.i+1]:throw new ArgumentException("Expected --source EXPORT"))).GroupBy(p=>p.Entry.Id).Select(g=>g.Last()).ToDictionary(p=>p.Entry.Id);
        if(Option("pick")==null)return library.Values.Select(p=>new{p.Entry.Id,p.Entry.SourceGame,p.Entry.Outfits});
        var picks=Need("pick").Split(',',StringSplitOptions.TrimEntries).Select(value=>{
            var parts=value.Split(':');
            if(parts.Length>2 || !library.TryGetValue(parts[0],out var p))throw new ArgumentException("Unknown source wrestler "+value);
            return p with{Outfit=parts.Length==2?int.Parse(parts[1])-1:null};
        }).ToArray();
        var built=MatchLineup.Build(Path.GetFullPath(Need("out")),picks,stop.Token);
        return new{built.Folder,built.Entries};
    }
    if(op=="smooth-play"){
        var folders=SmoothRoster.Folders(Need("source"));
        int choice=Option("roster") is string n?int.Parse(n):1;
        if(choice<1 || choice>folders.Length)throw new ArgumentException("Choose a numbered Smooth Play roster exported by Forge.");
        var pack=SmoothRoster.Open(folders[choice-1]);
        if(Option("game") is string dir){
            var launch=SmoothRoster.Game(dir,pack.Wrestlers);
            if(Flag("companion")){
                launch=new System.Diagnostics.ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"NoMercyForge.exe")){UseShellExecute=false};
                foreach(string arg in new[]{"--play",Path.GetFullPath(dir),pack.Folder})launch.ArgumentList.Add(arg);
            }
            using var client=System.Diagnostics.Process.Start(launch)??throw new InvalidOperationException("Could not launch.");
            return new{pack.Folder,client.Id,sourceMedia=Flag("companion")};
        }
        return new{pack.Folder,pack.Entries,rosters=folders};
    }
    if(op is "help" or "--help" or "-h")return new {
        usage="forge OPERATION --source PATH [--entry CH2/EMD2/0322] [--game PORTABLE] [--out PATH]",
        editor="pac-list, pac-extract or pac-inject --source ARCHIVE --out NEW_FILE [--target MEMBER] [--unpack] [--inject FILE] [--editor PATH_TO_pac_CMD.exe for list/extract]",

        hogan="--hogan-special boot-drop|lariat. A verified USA Rev 1 ROM enables Hogan’s Irish whip SPECIAL, Big Boot, ear cup and running Leg Drop. Strong Lariat is the fallback.",
        cpu="New wrestlers use a verified Rev 1 ROM beside the source, in --game/roms or via --rom. Use --source-moves for upgrades, --inherit-cpu to retain stock logic, --cpu v1,...,v13 for one --entry.",
        outfit="Use --first-outfit 0320 to set a preferred Type 1 in an export.",
        operations="export-list export-folder scan inspect extract preview-report map moves titles convert validate plan install verify rollback",
        flags="--native-folders (export-folder only) --stands FILE.w13d --member NUMBER (decimal) --matches | --source-game [--select 0070,0322] --titles --apply --undo --sym-size --all --one-outfit --no-theme --no-video --upgrade --donor ID --glb --rom PATH --id ID --pelvis HEIGHT"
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
    if(Option("rom") is string explicitRom)c.UseLogicRom(explicitRom);
    else if(Option("game") is string gameRoot)c.TryGameRom(gameRoot);
    c.Edits.UseSourceOnMatches=Flag("source-moves");
    c.Edits.InheritCpu=Flag("inherit-cpu");
    c.Edits.BootLegDrop=Option("hogan-special") switch{
        null=>null,"boot-drop"=>true,"lariat"=>false,_=>throw new ArgumentException("Expected --hogan-special boot-drop or lariat.")
    };
    bool sourceGame=Flag("source-game"),batch=Flag("matches") || sourceGame;
    if(sourceGame && (op is not ("export-folder" or "install" or "plan") || Flag("matches") ||
        Flag("upgrade") || Flag("titles") || Flag("one-outfit") || Flag("entry") || Flag("donor")))
        throw new ArgumentException("Use --source-game alone or with --select on plan, export-folder or install.");
    if(Option("cpu") is string choices){
        if(batch || Flag("inherit-cpu"))throw new ArgumentException("Use --cpu on one wrestler without --inherit-cpu.");
        var who=c.Find(Need("entry"));
        var cpu=CpuLogic.FromValues(choices.Split(',').Select(x=>int.Parse(x,CultureInfo.InvariantCulture)).ToArray());
        c.Edits.SetStyle(who,Flag("upgrade"),new(!Flag("upgrade") || Flag("source-moves"),true,cpu,c.Edits.BootLegDrop));
    }
    HashSet<string>? selected=null;
    if(Option("select") is string selection){
        if(!batch || op is not ("export-folder" or "install" or "plan"))throw new ArgumentException("Use --select with --matches or --source-game.");
        selected=selection.Split(',',StringSplitOptions.TrimEntries).Select(id=>c.Find(id).Key).ToHashSet();
    }
    if(op=="export-folder"){
        using var export=new CopyExport(Need("out"));
        if(batch)export.AddMatches(c,selected,stop.Token,theme:!Flag("no-theme"),video:!Flag("no-video"),firstOutfit:Option("first-outfit"),sourceGame:sourceGame);
        else if(Flag("titles"))export.AddTitles(c);
        else{
            var input=c.Find(Need("entry"));
            if(input.Kind=="Stage")export.Add(ArenaExport.Export(c,input,Option("stands")));
            else export.Add(Package.Create(c,input,Option("donor"),Flag("upgrade")?Package.Candidate(input):null,
                !Flag("one-outfit"),null,!Flag("no-theme"),!Flag("no-video"),stop.Token,null,Flag("sym-size"),folderLooks:true),stop.Token,Option("first-outfit"));
        }
        var folder=export.Commit(stop.Token,integrated:op=="export-folder" && Flag("native-folders"),targetGame:Option("game"));
        return new{folder,export.Count,export.FirstRoster,export.ActiveCount,export.LibraryCount};
    }
    if(op=="titles"){
        var game=Game();
        if(Flag("apply") && Flag("undo"))throw new ArgumentException("Choose apply or undo");
        if(Flag("apply") || Flag("undo"))return game.SyncTitles(c,Flag("undo"));
        return new{champions=game.Champions(),mapped=new[]{ "world 0172","tag 0176","ic 0174","european 0177","hardcore 0175" }};
    }
    if(op=="scan")return new{profile=c.Game,c.Boot,c.Volume,c.Reviewed,c.Build,counts=c.Entries.GroupBy(e=>e.Kind).ToDictionary(g=>g.Key,g=>g.Count()),entries=c.Entries};
    if(batch && op is "plan" or "install"){
        if(op=="plan"){
            var stock=sourceGame?Install.SourceRoster(c):Install.StockMatches(c);
            return selected==null?stock:stock.Where(r=>selected.Contains(r.Source)).ToArray();
        }
        using var export=CopyExport.ForGame(Need("game"));
        export.AddMatches(c,selected,stop.Token,theme:!Flag("no-theme"),video:!Flag("no-video"),firstOutfit:Option("first-outfit"),sourceGame:sourceGame);
        var folder=export.Commit(stop.Token,integrated:op=="export-folder" && Flag("native-folders"),targetGame:Option("game"));
        return new{folder,export.Count,export.FirstRoster,export.ActiveCount,export.LibraryCount};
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
        var fight=FightPlan.Review(c,entry,Option("donor")??(Flag("upgrade")?Package.Candidate(entry):plan.Donor),Flag("upgrade"));
        return new{entry.Key,entry.Name,source=profile,donor=fight.Base,fight.Moves.Overrides,fight.Moves.Report,fight.ChainActive,
            rev1=c.LogicRom!=null,fight.Stock,fight.Suggested,fight.Options,fight.Summary,fight.CanWriteLogic};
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
        if(Flag("red-trunks")){SavedRoster.RedTrunks(c,entry);a=c.Decode(entry,member);}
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
        var arena=ArenaExport.Export(c,entry,Option("stands")??ArenaCrowd.Stock(Need("game")));
        if(arena.Folder!=ArenaInstall.Identity){
            if(op=="plan")return new{arena.Folder,experimental=true};
            using var batchArena=CopyExport.ForGame(Need("game"));batchArena.Add(arena);
            return new{folder=batchArena.Commit(stop.Token)};
        }
        return op=="plan"?install.Plan(arena):install.Apply(arena);
    }
    if(op=="convert" && entry.Kind=="Stage"){
        var arena=ArenaExport.Export(c,entry,Option("stands"));
        string dest=Path.Combine(Need("out"),arena.Folder);
        foreach(var file in arena.Files())Save(Path.Combine(dest,file.Key),file.Value);
        Save(Path.Combine(dest,"fit.json"),arena.Report);
        return new{dest,experimental=true,installed=false};
    }
    if(entry.Kind!="Wrestler")throw new InvalidDataException("This asset supports inspection and convert --glb only");
    var p=Package.Create(c,entry,Option("donor"),Flag("upgrade")?Package.Candidate(entry):null,!Flag("one-outfit"),Option("pelvis") is string height?float.Parse(height):null,!Flag("no-theme"),!Flag("no-video"),stop.Token,null,Flag("sym-size"),folderLooks:true);
    if(op=="plan")return new{action="Update Forge wrestler collection",p.Identity,p.Donor,destination=Path.Combine(Need("game"),"wrestlers","Forge"),stockFoldersPreserved=true};
    using(var output=op=="install"?CopyExport.ForGame(Need("game")):new CopyExport(Need("out"))){
        output.Add(p,stop.Token,Option("first-outfit"));
        return new{folder=output.Commit(stop.Token,targetGame:Option("game")),p.Identity,p.Donor,output.FirstRoster};
    }
}
try{Print(Run());}
catch(Exception ex){
    Environment.ExitCode=ex switch{OperationCanceledException=>130,ArgumentException=>2,InvalidDataException=>3,IOException=>4,_=>1};
    Console.Error.WriteLine(JsonSerializer.Serialize(new{error=ex.Message,code=Environment.ExitCode}));
}
