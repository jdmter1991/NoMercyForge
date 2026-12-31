using System.Text.Json;
using static Forge.Core.Formats;
namespace Forge.Core;

public sealed record ArenaPick(string Disc,string Key,string Name);
public sealed record ListPick(string Disc,string Key,string Name,string Mode,string[]? Looks=null,bool Red=false,CustomFighter? Caw=null,BacklashModel? Original=null){
    public string DisplayName=>Name switch{
        "Batista" when Disc is "Ultimate" or "HCTP"=>"Leviathan",
        "John Cena" when Disc is "Ultimate" or "HCTP"=>"The Prototype",
        _=>Name
    };
}
public sealed record SavedRoster(int Version,bool Titles,ListPick[] Items,bool? GoodfatherFirst=null,string TitleDisc="SYM",bool HdUndisputed=false,ArenaPick[]? Arenas=null,bool BacklashMusic=false)
{
    public const string CustomFile="Backlash Custom.json";
    public static string CustomPath(){
        var path=Path.Combine(Folder,CustomFile);
        var previous=Path.Combine(Folder,"Backlash Complete.json");
        if(!File.Exists(path) && File.Exists(previous))File.Move(previous,path);
        return path;
    }
    public ListPick[] PersonalSlots(){
        var picks=Items.Where(x=>x.Caw is {Slot:>=1 and <=6}).OrderBy(x=>x.Caw!.Slot).ToArray();
        Require(picks.Length>0,"No personal CAWs found in slots 1–6.");
        return picks;
    }
    public static ListPick[] LoadPersonalSlots(){
        var path=CustomPath();
        if(!File.Exists(path))return BacklashRom.Bundled.PersonalSlots();
        return Parse(File.ReadAllText(path)).PersonalSlots();
    }
    public static SavedRoster BacklashOnly(){
        var path=CustomPath();
        var local=File.Exists(path)?Parse(File.ReadAllText(path)).Items:[];
        var picks=BacklashRom.Complete.Items.Select(p=>local.FirstOrDefault(x=>
            x.Disc=="Backlash" && x.Caw?.Slot==p.Caw!.Slot)??p).ToArray();
        return new SavedRoster(1,false,picks);
    }
    public const string BonusFile="2002 + Bonus Arenas.json";
    public static SavedRoster Bonus(){
        string path=Path.Combine(Folder,BonusFile);
        return File.Exists(path)?Parse(File.ReadAllText(path)):Default();
    }
    public static readonly string[] Order=["SYM","Ultimate","HCTP","OriginalSYM"];
    public static string Folder=>Path.Combine(AppContext.BaseDirectory,"Lists");
    public static SavedRoster Default(){
        using var s=typeof(SavedRoster).Assembly.GetManifestResourceStream("Forge.Default2002.json")!;
        return Parse(new StreamReader(s).ReadToEnd());
    }
    // Keep private CAWs local and resolve the current saved versions on each load.
    public static SavedRoster Preset2002(){
        var roster=Default();
        return roster.WithPersonalSlots(LoadPersonalSlots());
    }
    public SavedRoster WithPersonalSlots(IEnumerable<ListPick> personal){
        var used=Items.Select(x=>x.Caw?.Slot).ToHashSet();
        var extra=personal.Where(p=>p.Caw is {Slot:>=1 and <=6} && used.Add(p.Caw.Slot)).OrderBy(p=>p.Caw!.Slot);
        return this with{Items=[..Items,..extra]};
    }
    public bool RequiresPrivatePack=>Items.Any(x=>x.Disc=="Backlash" && x.Caw?.Slot is >=7 and <=14);
    internal bool Unlocked {get;init;}
    public static SavedRoster BacklashReplacements(bool additions){
        // Preview 6 has only one Foley entry and no Andre, Linda McMahon or Mark Henry.
        var roster=Replacements();
        var rows=roster.Items.Where(x=>x.Name is not ("Mankind" or "Cactus Jack" or "Linda McMahon" or "Mark Henry" or "Andre The Giant")).ToList();
        // These are P6 roster members without native Rev 1 slots. Use added folders
        // to preserve the base game's unrelated characters and story assignments.
        void Match(string name,string key,string disc="SYM")=>rows.Add(new ListPick(disc,key,name,"Add"));
        Match("Big Show","CH/EMD/0260");
        Match("Billy Kidman","CH2/EMD2/0570");
        Match("Booker T","CH/EMD/0080");
        Match("Lance Storm","CH/EMD/0180");
        Match("Molly Holly","CH2/EMD2/0410","OriginalSYM");
        Match("Raven","CH2/EMD2/0460");
        Match("Rhyno","CH2/EMD2/0450");
        Match("Ric Flair","CH2/EMD2/0300");
        Match("Rob Van Dam","CH/EMD/0040");
        Match("Shawn Stasiak","CH2/EMD2/0640");
        Match("Spike Dudley","CH2/EMD2/0430");
        Match("Stacy Keibler","CH2/EMD2/0310");
        Match("Tajiri","CH/EMD/0280");
        Match("The Hurricane","CH2/EMD2/0400");
        Match("Torrie Wilson","CH2/EMD2/0420");
        Match("William Regal","CH/EMD/0170");
        Match("Chavo Guerrero","CH2/EMD2/3700","HCTP");
        Match("Iron Shiek","CH2/EMD2/7900","HCTP");
        Match("Jazz","CH2/EMD2/8400","HCTP");
        Match("Jonathan Coachman","CH2/EMD2/5400","HCTP");
        Match("Sean O'Haire","CH2/EMD2/7100","HCTP");
        if(additions)rows.AddRange(Preset2002().Items.Where(x=>x.Mode!="Replace"));
        return roster with {Items=rows.ToArray()};
    }
    public static SavedRoster Replacements(){
        var list=Default();
        return list with{Items=list.Items.Where(x=>x.Mode=="Replace").ToArray()};
    }
    public static IEnumerable<Upgrade> ListOffers(Catalog c){
        foreach(var row in Install.StockMatches(c)){
            yield return row;
            if(!c.UltimateFree || row.Target!="mick_foley" || row.Status!="Ready")continue;
            foreach(string target in new[]{"mankind","cactus_jack"}){
                var looks=c.StockLooks(target);
                yield return new Upgrade(looks[0].Key,looks[0].Name,target,looks.Select(x=>x.Id).ToArray(),"Ready","No Mercy Types 1–4");
            }
        }
    }
    public static SavedRoster Parse(string text){
        var list=JsonSerializer.Deserialize<SavedRoster>(text)??throw new InvalidDataException("Empty list.");
        list.Validate();return PrivateLooks.PublicList(list);
    }
    public void Validate(){
        Require(Version==1 && Items is {Length:<=400} && (Items.Length>0 || Titles || Arenas?.Length>0),"Choose a wrestler, titles or a bonus arena.");
        var stages=new HashSet<(string,string)>();
        foreach(var a in Arenas??[])
            Require(a!=null && Order.Contains(a.Disc) && !string.IsNullOrWhiteSpace(a.Name) && !string.IsNullOrWhiteSpace(a.Key) && stages.Add((a.Disc,a.Key)),"Invalid or duplicate arena.");
        Require(!HdUndisputed || Titles,"Enable championship belts for the HD Undisputed option.");
        Require(TitleDisc is "SYM" or "OriginalSYM","Choose a SYM disc for championships.");
        var keys=new HashSet<(string,string)>();
        var customSlots=new HashSet<int>();
        foreach(var i in Items){
            if(i==null)throw new InvalidDataException("Empty row.");
            Require((Order.Contains(i.Disc) || i.Disc=="Backlash") && !string.IsNullOrWhiteSpace(i.Name) && !string.IsNullOrWhiteSpace(i.Key)
                && i.Mode is "Replace" or "Add" or "Separate" && keys.Add((i.Disc,i.Key)),"Invalid or duplicate list entry.");
            Require(i.Looks==null || i.Looks.Length is >=1 and <=4 && i.Looks.Distinct().Count()==i.Looks.Length
                && i.Looks.All(x=>x is {Length:4} && x.All(char.IsAsciiDigit)),"Invalid outfit choices.");
            Require(i.Disc=="Backlash" ? i.Caw!=null && (i.Original!=null || i.Caw.Slot is >=1 and <=14) : i.Original==null,"Unknown Backlash wrestler recipe.");
            if(i.Caw!=null)Require(customSlots.Add(i.Caw.Slot),"Choose only one appearance per CAW slot.");
            i.Original?.Validate();
            i.Caw?.Validate(i);
            Require(!i.Red || i.Disc=="SYM" && i.Key=="CH2/EMD2/0440","Red trunks require SYM Lesnar.");
        }
    }
    public string Json()=>JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true});
    public void Save(string file){
        Validate();Directory.CreateDirectory(Folder);
        Require(Path.GetFileName(file)==file && file.EndsWith(".json",StringComparison.OrdinalIgnoreCase) && file.IndexOfAny(Path.GetInvalidFileNameChars())<0,"Choose a list filename.");
        var dst=Path.Combine(Folder,file);
        var tmp=dst+"."+Guid.NewGuid().ToString("N");
        try{File.WriteAllText(tmp,Json());File.Move(tmp,dst,true);}finally{File.Delete(tmp);}
    }
    public static bool BikerMedia(ListPick pick)=>pick is {Disc:"Ultimate",Key:"CH/EMD/0300",Mode:"Replace"}
        && (pick.Looks==null || pick.Looks.Any(id=>id!="7210"));
    public bool Needs(string disc)=>disc=="SYM" && Items.Any(BikerMedia) || disc=="HCTP" && Items.Any(x=>x.Caw?.Logo!=null) || Titles && disc==TitleDisc || HdUndisputed && disc=="OriginalSYM" || Items.Any(x=>x.Disc==disc) || Arenas?.Any(a=>a.Disc==disc)==true;
    public static string Disc(Catalog c)=>c.Fixes?"SYM":c.UltimateFree?"Ultimate":c.Reviewed && c.Hctp?"HCTP":c.Reviewed && c.Pal?"OriginalSYM":throw new InvalidDataException("Use SYM 2024 FIXES, HCTP Ultimate V1 Free, original HCTP or original PAL SYM.");
    static void PrototypeHair(Catalog c,Entry look){
        var a=c.Decode(look);
        foreach(var t in a.Textures){
            bool crown=t.Name=="JC_Head" && t.Width==128 && t.Height==128;
            bool face=t.Name=="JC_a7med7assan5" && t.Width==256 && t.Height==128;
            if(!face && !crown)continue;
            var p=t.Rgba.ToArray();
            for(int i=0;i<p.Length;i+=4){
                int y=i/4/t.Width;
                if(p[i+3]==0 || (face && y>49) || (crown && (y<14 || y>105)))continue;
                double fade=face?Math.Clamp((48-y)/20.0,0,1):Math.Clamp(Math.Min((y-14)/9.0,(106-y)/27.0),0,1);
                // The hairline shares the face map. Leave warm skin and the brows alone.
                fade*=Math.Clamp((43-(p[i]-p[i+2]))/18.0,0,1);
                double luma=(p[i]*3+p[i+1]*6+p[i+2])/10.0;
                double gold=Math.Clamp(39+(luma-11)*6.1,28,252);
                double[] rgb=[gold,Math.Max(20,gold*.85),Math.Max(15,gold*.62)];
                for(int ch=0;ch<3;ch++)p[i+ch]=(byte)Math.Round(p[i+ch]*(1-fade)+rgb[ch]*fade);
            }
            c.Edits.Replace(a,t,t with{Rgba=p});
        }
    }
    public static void RedTrunks(Catalog c,Entry entry){
        Require(c.Fixes && entry.Key=="CH2/EMD2/0440","Expected SYM Fixes Brock Lesnar.");
        var a=c.Decode(entry);
        var maps=a.Textures.Where(t=>t.Name is "PanMae" or "PanMoyo" or "PanYoko" or "AsiGuru").ToArray();
        Require(maps.Length==4,"Unexpected Lesnar trunks textures.");
        foreach(var t in maps){
            var p=t.Rgba.ToArray();
            for(int i=0;i<p.Length;i+=4){
                int v=(p[i]+p[i+1]+p[i+2])/3;
                if(p[i+3]==0 || v>120 || Math.Abs(p[i]-p[i+2])>30)continue;
                if(t.Name=="AsiGuru"){
                    // The knee pads share this map with skin and the hem of the trunks.
                    if(t.Width!=128 || t.Height!=256 || i/4/t.Width is <120 or >205)continue;
                    int gold=Math.Min(211,v*3+33);
                    p[i]=(byte)gold;p[i+1]=(byte)(gold*73/100);p[i+2]=(byte)(gold*18/100);
                }else{
                    // Preserve the original drape. Wine satin has very dark folds and
                    // a much brighter, cooler reflectance on the raised fabric.
                    int wine=Math.Clamp((v-23)*10+12,7,189);
                    p[i]=(byte)wine;p[i+1]=(byte)(wine/15);p[i+2]=(byte)(wine*46/100+4);
                }
            }
            c.Edits.Replace(a,t,t with{Rgba=p});
        }
    }
    public string Export(Dictionary<string,string> paths,string dest,bool game,string? target,CancellationToken token,IProgress<string>? log=null,string? hdFolder=null,IReadOnlyDictionary<string,Surface>? hdMaps=null){
        Validate();
        Require(!RequiresPrivatePack || Unlocked && Items.Where(x=>x.Disc=="Backlash" && x.Caw?.Slot>=7).All(x=>x.Original?.Hires?.Count>0),"Unlock the private Custom CAWs pack before exporting.");
        bool originalsOnly=Items.All(i=>i.Disc=="Backlash") && !Titles && Arenas is not {Length:>0};
        if(game && !originalsOnly){
            Require(CopyExport.Protocol(dest)==2,"Choose the HD folders v2 engine.");
            Require(File.Exists(Path.Combine(dest,"stories","_roster.json")) && File.Exists(Path.Combine(dest,"data","builtin_roster.json")) &&
                File.Exists(Path.Combine(dest,"select_pages.json")),"Start the game with the No Mercy ROM, reach the main menu and quit before exporting.");
        }
        using var output=game?CopyExport.ForGame(dest):new CopyExport(dest);
        output.GoodfatherFirst=GoodfatherFirst;
        BacklashRom? bp=null;
        if(BacklashMusic || Items.Any(i=>i.Disc=="Backlash" && i.Original==null)){
            bp=new BacklashRom(paths.GetValueOrDefault("Backlash"),game?dest:target);
            log?.Report("Backlash ROM   /   Reading local parts");
        }
        if(BacklashMusic || Items.Any(BikerMedia)){
            output.MenuMusic(BacklashMusic?bp!.Menu():null);
            if(BacklashMusic)log?.Report("Backlash   /   Replacing main menu music");
        }
        var discs=new Dictionary<string,Catalog>();
        foreach(string name in Order.Where(Needs)){
            Require(paths.ContainsKey(name),"Choose a disc for "+name);
            log?.Report($"Reading {name}   /   {Path.GetFileName(paths[name])}");
            var c=new Catalog(paths[name],token);
            Require(Disc(c)==name,"Source mismatch for "+name);
            if(game || !string.IsNullOrEmpty(target))c.TryGameRom(game?dest:target!);
            discs.Add(name,c);
        }
        if(HdUndisputed){
            log?.Report("Reading original SYM HD Undisputed textures for the WWF Championship");
            discs[TitleDisc].WorldTitleOverride=Undisputed.Read(discs["OriginalSYM"],hdFolder,token,hdMaps);
        }
        if(Arenas is {Length:>0}){
            var stands=ArenaCrowd.Stock(game?dest:target);
            foreach(var pick in Arenas){
                token.ThrowIfCancellationRequested();
                var catalog=discs[pick.Disc];
                var stage=catalog.Find(pick.Key);
                Require(ArenaExport.Supported(stage),"Unsupported arena "+pick.Name);
                log?.Report($"Bonus Arenas   /   {pick.Disc}   /   {stage.Name}");
                var pack=ArenaExport.Export(catalog,stage,stands);
                var meta=System.Text.Json.Nodes.JsonNode.Parse(pack.Metadata)!.AsObject();
                meta["name"]=stage.Name.Replace("•","-")+" ("+pick.Disc+")";
                output.AddBonus(pack with{Folder="forge_"+pick.Disc.ToLowerInvariant()+"_"+stage.Id,Metadata=JsonSerializer.SerializeToUtf8Bytes(meta)});
            }
            output.BonusGroup(game?dest:target);
        }
        int count=0;
        foreach(var pick in Items.Where(x=>x.Disc=="Backlash").OrderBy(x=>x.Caw!.Slot)){
            token.ThrowIfCancellationRequested();
            log?.Report($"{++count}/{Items.Length}   Backlash original   /   {pick.Name}");
            output.AddBacklash(pick.Original!=null?pick:pick with{Original=bp!.Resolve(pick)});
            log?.Report($"Ready   {pick.DisplayName}   /   Native model, saved appearance, moves and CPU");
        }
        foreach(var (name,c) in discs){
            var offers=ListOffers(c).ToDictionary(x=>x.Source);
            foreach(var pick in Items.Where(x=>x.Disc==name)){
                token.ThrowIfCancellationRequested();
                log?.Report($"{++count}/{Items.Length}   {name}   {pick.Name}");
                try{
                    if(pick.Caw is { } fighter){
                        output.Add(fighter.Export(pick,c,discs.GetValueOrDefault("HCTP")),token);
                        log?.Report($"Ready   {pick.DisplayName}   /   CAW {fighter.Slot:00}   /   292 move slots and 55 abilities");
                        continue;
                    }
                    var row=offers.GetValueOrDefault(pick.Key)??throw new InvalidDataException("Source slot missing.");
                    Require(row.Name==pick.Name && (pick.Mode switch{"Replace"=>row.Status=="Ready" && row.Target!=null,"Add"=>row.Status=="Add",_=>row.Status is "Ready" or "Add"}),"Identity or target changed. Review the list.");
                    var e=c.Find(pick.Key);
                    if(pick.Key.StartsWith("Stock/",StringComparison.Ordinal))
                        Require(pick.Mode=="Replace" && pick.Looks==null,"Stock outfits require their original replacement slot.");
                    if(c.UltimateFree && pick.Key=="CH/EMD/1800" && pick.Mode=="Replace" && pick.Looks==null)
                        e=c.StockLooks("mick_foley")[0];
                    bool all=true;
                    if(pick.Looks!=null){
                        if(c.UltimateFree)c.PickLooks(e,pick.Looks.Select(id=>c.AvailableLooks(e).Single(x=>x.Id==id)).ToArray());
                        else{
                            Require(pick.Looks.Length==1,"Choose one outfit or all default looks.");
                            e=Package.Slots(c,e).Single(x=>x.Id==pick.Looks[0]);all=false;
                        }
                    }
                    if(pick.DisplayName!=pick.Name){
                        c.Edits.Rename(e,pick.DisplayName);
                        if(pick.DisplayName=="The Prototype")
                            foreach(var selected in all?Package.Slots(c,e).ToArray():new[]{e})PrototypeHair(c,selected);
                    }
                    if(pick.Red)RedTrunks(c,e);
                    string looks=e.Key.StartsWith("Stock/",StringComparison.Ordinal)?"No Mercy Types 1–4":all?string.Join(", ",Package.Slots(c,e).Select(x=>x.Id)):e.Id;
                    log?.Report($"{pick.Mode}   /   {pick.DisplayName}   /   {looks}"+(pick.Red?"   /   Wine red and dark gold":""));
                    var p=Package.Create(c,e,replace:pick.Mode=="Replace"?row.Target:null,alternatives:all,cancel:token,folderLooks:true);
                    if(BikerMedia(pick)){
                        var sym=discs["SYM"];
                        var source=Install.StockMatches(sym).Single(x=>x.Target=="undertaker" && x.Status=="Ready");
                        var biker=sym.Find(source.Source);
                        if(Theme.Track(sym,biker) is not int track || Package.Video(sym,biker) is not int video)
                            throw new InvalidDataException("SYM Fixes Undertaker entrance media is incomplete.");
                        log?.Report($"Undertaker   /   HCTP Ultimate models   /   SYM Fixes {biker.Id} theme {track} and TitanTron {video:000}");
                        // Ministry is a separate linked package and retains its own cues.
                        p.Files["theme.wav"]=Theme.Wav(sym.Media(Theme.PathFor(track)),token);
                        p.Files["titantron.m2v"]=TitanTron.Convert(sym.Media(FormattableString.Invariant($"MOVIE/TT{video/30}/{video:000}.IPU")),token);
                    }
                    output.Add(pick.Mode=="Separate"?p.AsSourceEntry(e,c.Game):p,token);
                    log?.Report($"Ready   {pick.DisplayName}   /   Theme {(p.Files.ContainsKey("theme.wav")?"yes":"unavailable")}   /   TitanTron {(p.Files.ContainsKey("titantron.m2v")?"yes":c.PlaceholderVideo(e)?"off (disc placeholder)":"unavailable")}");
                }catch(Exception ex) when(ex is not OperationCanceledException){throw new InvalidDataException($"{name} {pick.Name} ({pick.Key}) — {ex.Message}",ex);}
            }
        }
        token.ThrowIfCancellationRequested();
        if(Titles)log?.Report($"{TitleDisc} titles   /   World, Tag, Intercontinental, European, Hardcore");
        if(Titles && !game)output.AddTitles(discs[TitleDisc]);
        if(Titles && game && Items.Length==0 && Arenas is not {Length:>0})return new Install(dest).SyncTitles(discs[TitleDisc]).Pack;
        if(Titles && game)TitlePack.Pictures(discs[TitleDisc]);
        log?.Report(originalsOnly?"Checking Backlash wrestler folders…":"Verifying files and building the HD roster…");
        output.Commit(token,integrated:!game,targetGame:target);
        if(Titles && game){
            log?.Report("Installing championship textures…");
            try{new Install(dest).SyncTitles(discs[TitleDisc]);}
            catch(Exception ex){throw new InvalidDataException("Roster saved. Title installation failed. "+ex.Message,ex);}
        }
        return output.Summary;
    }
}
