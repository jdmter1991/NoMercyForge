using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Forge.Core;

// No arguments or game data. Each filesystem test receives a new, empty fixture.
internal static class Program
{
    static int Main()
    {
        (string Name, Action Run)[] suites =
        [
            ("Preview 6 save discovery and creation",()=>WithFolder(root=>{
                int starts=0;
                var target=Project64Export.Find(root);
                var actual=Path.Combine(root,"Save",Project64Export.Title+".fla");
                void Start(string r,string rom){
                    starts++;
                    Directory.CreateDirectory(Path.GetDirectoryName(actual)!);
                    File.WriteAllBytes(actual,[1,2,3]);
                }
                Check(Project64Export.EnsureSave(root,"",target,Start)==actual && starts==1,"create and rediscover the actual path");
                Check(Project64Export.EnsureSave(root,"",target,Start)==actual && starts==1,"reuse a save created after detection");
                Check(Project64Export.EnsureSave(root,"",actual,Start)==actual && starts==1,"never reinitialize an existing file");
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target,[4]);
                Check(Project64Export.Find(root)=="" && Project64Export.EnsureSave(root,"",actual,Start)==actual && starts==1,"honor explicit selection among multiple saves");
            })),
            ("Preview 6 GLideN64 texture settings",()=>WithFolder(root=>{
                var plugin=Path.Combine(root,"GLideN64");Directory.CreateDirectory(plugin);
                File.WriteAllText(Path.Combine(plugin,"GLideN64.ini"),"[General]\nprofile=Local\n[Local]\ngeneralEmulation\\enableCustomSettings=0\ntextureFilter\\txPath=missing_drive/folder\n[User]\ntextureFilter\\txHiresEnable=0\n");
                File.WriteAllText(Path.Combine(plugin,"GLideN64.custom.ini"),"[WWF%20BACKLASH%20P6]\ntextureFilter\\txHiresEnable=0\n[OTHER]\ntextureFilter\\txHiresEnable=0\n");
                var writes=Project64Export.GlideSettings(plugin).ToArray();
                var profile=Encoding.UTF8.GetString(writes[0].data);
                var game=Encoding.UTF8.GetString(writes[1].data);
                Check(profile.Contains("enableCustomSettings=1") && !profile.Contains("missing_drive") && profile.Contains("[User]\r\ntextureFilter\\txHiresEnable=0"),"repair active profile only");
                Check(game.Contains("txHiresEnable=1") && game.Contains("txHiresFullAlphaChannel=1") && game.Contains("[OTHER]\r\ntextureFilter\\txHiresEnable=0") && game.Contains(plugin.Replace('\\','/')+"/hires_texture"),"use Preview 6 artwork and preserve other games");
                foreach(var (path,data) in writes)File.WriteAllBytes(path,data);
                Check(Project64Export.GlideSettings(plugin).All(x=>File.ReadAllBytes(x.path).SequenceEqual(x.data)),"stable repeat export");
            })),
            ("Preview 6 shared texture guards",()=>{
                const string common="WWF Backlash P6#DBF4B274#2#1#38BAE045_ciByRGBA.png";
                Check(PreviewSixArt.Protected(common.ToLowerInvariant()) && PreviewSixArt.Owned(common),"block stock arm");
                Check(!PreviewSixArt.Protected(common.Replace("38BAE045","00000000")),"independent palettes");
                Check(!PreviewSixArt.Owned("fan.png") && !PreviewSixArt.Protected("other.png"),"unrelated artwork");
            }),
            ("Preview 6 isolated body and arm changes",()=>{
                var source=Enumerable.Range(1,14).SelectMany(i=>NativeSelection.Get(i).Types).SelectMany(b=>b).Select(i=>(byte)i).ToArray();
                var sizes=Project64Export.Defaults();
                Check(Project64Export.WithProportions(source,sizes).SequenceEqual(source),"preserve all originals");
                sizes[0]=new(2,4);
                var result=Project64Export.WithProportions(source,sizes);
                Check(Enumerable.Range(0,source.Length).Where(i=>result[i]!=source[i]).SequenceEqual(Enumerable.Range(0,4).SelectMany(i=>new[]{82*i+32,82*i+71})),"only sizes change");
                Check(result[43]==0 && result[44]==154,"keep original Niksan face");
            }),
            ("Preview 6 community texture mapping",()=>WithFolder(root=>{
                foreach(int i in new[]{1,2}){var types=NativeSelection.Get(i).Types;Check(types.All(x=>x.SequenceEqual(types[0])),"personal CAW fallback Types");}
                var output=Path.Combine(root,"Forge CAWs");
                Check(PreviewSixArt.Build(output,root).Count==0,"missing local pack");
                var parts=Enumerable.Range(1,24).ToDictionary(n=>n,n=>new byte[2560]);
                var art=new[]{7,11,12,13,14,15,16,17}.ToDictionary(n=>n,n=>parts);
                var path=Path.Combine(root,"CommunityLooks.json");
                File.WriteAllBytes(path,JsonSerializer.SerializeToUtf8Bytes(art));
                var files=PreviewSixArt.Build(output,root);
                Check(!files.Keys.Any(k=>k.Contains("208FFD7A#")),"no stock trunks");
                Check(NativeSelection.Get(13).Types.All(t=>t[72]==3) && NativeSelection.Get(14).Types.All(t=>t[72]==1),"separate Leviathan and Prototype skin selections");
                var tattoos=files.Keys.Where(k=>k.Contains("636ED5D2#")||k.Contains("12D67C62#")).ToArray();
                Check(tattoos.Length==2 && tattoos.All(k=>Path.GetFileName(Path.GetDirectoryName(k))=="13" && !PreviewSixArt.Protected(k)),"only Leviathan gets the two non-stock tattoos");
                Check(NativeSelection.Get(10).Types.All(t=>t[58]==t[60] && t[59]==6 && t[61]==6),"matching Warrior knee pads");
                Check(NativeSelection.Get(13).Types.All(t=>t[34]==0 && t[35]==0),"black Leviathan trunks");
                byte[] sample=new byte[64*32*4];
                Array.Fill<byte>(sample,255,4*(64*5+47),4*17);
                PreviewSixArt.OrtonTrunks(sample);
                Check(sample[4*(64*5+47)]==255 && sample[4*(64*5+50)]==0 && sample[4*(64*5+50)+3]==255,"keep trim and alpha on mirrored Orton panel");
                Check(files.Count==81 && files.Keys.All(k=>k.StartsWith(output) && k.EndsWith("_ciByRGBA.png")),"unique full texture keys");
                Check(files.Values.All(b=>b.Length>50 && b[0]==137 && b[1]==80),"encoded PNGs");
                Check(files.Keys.Count(k=>Path.GetFileName(Path.GetDirectoryName(k))=="07")==40,"four Hogan Types");
                File.WriteAllText(path,"{}");
                bool rejected=false;
                try{PreviewSixArt.Build(output,root);}catch(InvalidDataException){rejected=true;}
                Check(rejected && !Directory.Exists(output),"reject incomplete art before writes");
            })),
            ("Bundled Backlash recipes",()=>{
                var list=SavedRoster.Preset2002();
                list.Validate();
                var vanilla=SavedRoster.Replacements();
                vanilla.Validate();
                Check(vanilla.Items.Length==47 && vanilla.Items.All(i=>i.Mode=="Replace"),"Vanilla roster");
                Check(list.Items.Length==64 && list.PersonalSlots().Length==6,"Expanded roster");
                Check(list.Items.Single(i=>i.Name=="John Cena").DisplayName=="The Prototype" &&
                      list.Items.Single(i=>i.Name=="Batista").DisplayName=="Leviathan","OVW export identities");
                var all=SavedRoster.BacklashOnly();
                Check(all.Items.Skip(6).All(x=>x.Original==null),"Native CAWs resolve from the selected ROM");
                Check(typeof(Project64Export).GetMethod("InstallNative")!=null && typeof(Project64Export).GetMethod("Capture")==null,"Only native Project64 export is available");
                Check(all.Items.Select(i=>string.Join(",",i.Caw!.Abilities.Skip(42))).Distinct().Count()==14,"individual CAW CPU logic");
                Check(all.Items.Select(i=>string.Join(",",i.Caw!.Moves.Select(m=>m[0]))).Distinct().Count()==14,"individual CAW moves");
                Check(all.Items[7].Caw!.Abilities[45]==156 && all.Items[7].Caw!.Moves[156][0]==11670,"Steiner prioritizes Recliner substitute");
                Check(all.Items[8].Caw!.Abilities[48]==157 && all.Items[8].Caw!.Moves[157][0]==16770,"Sting Deathlock");
                byte[] NativeLook(int slot)=>Convert.FromHexString(all.Items.Single(x=>x.Caw!.Slot==slot).Caw!.Appearance);
                Check(NativeLook(7)[12..17].SequenceEqual(new byte[]{145,28,1,0,40}),"Hollywood Hogan face and beard");
                Check(NativeLook(9)[13..18].SequenceEqual(new byte[]{34,7,13,0,7}),"Sting hair and Phantom paint");
                Check(NativeLook(9)[5]==7,"Sting black top with white trim");
                Check(NativeLook(8)[8]==2 && NativeLook(8)[17]==0 && NativeLook(9)[8]==23,"Steiner shades and Sting coat are entrance only");
                Check(NativeLook(8)[2]==13 && NativeLook(8)[3]==3 && NativeLook(8)[4]==1,"Steiner striped short tights");
                Check(NativeLook(9)[20]==2 && NativeLook(9)[22]==2,"Sting wears plain pads on both elbows");
                Check(NativeLook(8)[33]==0,"Steiner has no tattoo layers");
                Check(NativeLook(8)[12]==97,"Steiner face matches vanilla Male 79");
                Check(NativeLook(10)[17]==6,"Warrior butterfly paint");
                using(var stream=typeof(SavedRoster).Assembly.GetManifestResourceStream("Forge.NativeSelections.json")!)
                using(var data=System.Text.Json.JsonDocument.Parse(stream)){
                    Check(data.RootElement.EnumerateArray().Select(e=>e.GetProperty("Profile").GetString()![..640]).Distinct().Count()==14,"Preview 6 native move banks");
                    var types=data.RootElement[6].GetProperty("Types");
                    Check(types.EnumerateArray().Select(t=>t[34].GetInt32()).SequenceEqual(new[]{22,63,22,63}),"Hogan tights and jeans order");
                    Check(types.EnumerateArray().Select(t=>t[67].GetInt32()).SequenceEqual(new[]{4,4,6,6}),"Hogan bandana order");
                    for(int i=6;i<14;i++){
                        var look=data.RootElement[i].GetProperty("Types")[0].EnumerateArray().Skip(32).Take(38).Select(x=>x.GetByte());
                        Check(NativeLook(i+1).SequenceEqual(look),"native selection parity");
                    }
                }
                all.Validate();
                Check(all.Items.Select(i=>i.Caw!.Slot).SequenceEqual(Enumerable.Range(1,14)) && !all.Titles && !all.BacklashMusic,"Backlash Only slots");
                var roster=BacklashRom.Bundled;
                roster.Validate();
                Check(roster.Items.Length==6 && roster.Items.All(x=>x.Original==null && x.Disc=="Backlash"),"six recipes only");
                Check(roster.Items.Select(x=>x.Caw!.Slot).SequenceEqual(Enumerable.Range(1,6)),"personal order");
                var full=SavedRoster.Default().WithPersonalSlots(roster.Items);
                Check(full.Items.Length==64 && !full.BacklashMusic,"optional music");
                Check(SavedRoster.Parse(System.Text.Json.JsonSerializer.Serialize(full with {BacklashMusic=true})).BacklashMusic,"music roundtrip");
            }),
            ("Native Backlash roster",()=>WithFolder(NativeBacklash)),
            ("Export names and isolated texture edits", CustomExports),
            ("Shared stock Types", SharedTypes),("SYM title models", TitleCatalog),
            ("Championship casts", ChampionshipCasts),("YOBJ and GLB", GeometryTests.Run),
            ("Textures and portraits", TextureTests.Run),
            ("Weighted models, moves and video", UnmTests.Run),
            ("Stock height codes and scale", Heights),
            ("Opaque fabric, intentional cutouts and title holders", () => WithFolder(Materials)),
            ("Smooth Play only, slots and entrances", () => WithFolder(PortableOverlay)),
            ("Entrance telemetry and media cues", EntranceCues),
            ("Existing mixed roster and shared identities", () => WithFolder(RosterHistory)),
            ("Saved roster lists and source priority", () =>
            {
                var list=SavedRoster.Default();
                var again=SavedRoster.Parse(list.Json());
                var stageOnly=new SavedRoster(1,false,[],Arenas:[new("OriginalSYM","BG/STG/0000","SmackDown")]);
                Check(SavedRoster.Parse(stageOnly.Json()).Needs("OriginalSYM") && !stageOnly.Needs("SYM"),"arena-only source");
                using var rtc=JsonDocument.Parse(SharedSlots.Families([],[],true));
                Check(again.GoodfatherFirst==true && rtc.RootElement.GetProperty("families")[0].GetProperty("variants")[0].GetProperty("variant").GetInt32()==2,"Goodfather first");
                Check(again.Arenas is not {Length:>0},"built-in roster starts without arenas");
                Check(list.Titles && again.Items.Length==58 && again.Items.Count(x=>x.Mode=="Replace")==47,"default roster");
                var stock=SavedRoster.Replacements();
                Check(stock.Items.Length==47 && stock.Items.All(x=>x.Mode=="Replace") && stock.Items.Count(x=>x.Name is "Mankind" or "Cactus Jack" or "Mick Foley")==3,"stock-only roster");
                Check(!again.HdUndisputed && (again with{HdUndisputed=true}).Needs("OriginalSYM"),"optional HD world title");
                Check(!again.Needs("OriginalSYM") && (again with{TitleDisc="OriginalSYM"}).Needs("OriginalSYM"),"original SYM optional");
                Check(again.Items.Single(x=>x.Name=="Batista").Looks!.Single()=="6040","Batista selection");
                Check(again.Items.Single(x=>x.Red).Name=="Brock Lesnar","Lesnar trunks");
                Check(again.Items.Count(x=>x.Disc=="HCTP")==1,"source priorities");
                var taker=again.Items.Single(x=>x.Name=="Undertaker");
                var bikerOnly=again with{Items=[taker],Titles=false};
                Check(bikerOnly.Needs("SYM") && bikerOnly.Needs("Ultimate"),"bikers need both sources");
                Check(!SavedRoster.BikerMedia(taker with{Looks=["7210"]}) && SavedRoster.BikerMedia(taker with{Looks=["0300"]}),"Ministry keeps its own media");
                foreach(var preset in new[]{again,stock})
                    Check(preset.Items.Single(x=>x.Name=="Undertaker") is {Disc:"Ultimate",Key:"CH/EMD/0300",Mode:"Replace",Looks:null},"one Ultimate Undertaker in the stock slot");
                try{(again with{Items=[again.Items[0],again.Items[0]]}).Validate();}
                catch(InvalidDataException){return;}
                throw new Exception("Accepted a duplicate roster row");
            }),
            ("Nested PAC and BPE", () => WithFolder(Archives)),
            ("PNG and ADS", Media),
            ("Arena and ROM rejection", () => WithFolder(Arena)),
            ("Install, conflicts and recovery", () => WithFolder(InstallChecks)),
            ("Stock upgrades and batch rollback", () => WithFolder(Upgrades))
        ];
        int failed = 0;
        foreach (var (name, run) in suites)
        {
            try { run(); Console.WriteLine("PASS  " + name); }
            catch (Exception ex) { failed++; Console.Error.WriteLine($"FAIL  {name}{Environment.NewLine}{ex}"); }
        }
        Console.WriteLine($"{suites.Length-failed}/{suites.Length} suites passed");
        return failed == 0 ? 0 : 1;
    }

    static void TitleCatalog(){
        var png=new Surface("n70",3,1,[3,4,5,128,6,7,8,255,9,10,11,0]);
        var material=TitleModels.SolidMaterial(png);
        Check(material.Rgba.SequenceEqual(new byte[]{3,4,5,255,6,7,8,255,9,10,11,255}) && png.Rgba[3]==128 && png.Rgba[11]==0,"opaque leather without changing pack");
        Check(Enumerable.Range(2001,27).Count(n=>TitleModels.PainName(n.ToString())!=null)==26 && TitleModels.PainName("2012")=="European","HCTP props and closed title models");
        Check(PainTitles.Key("2001",false)==PainTitles.Key("2019",false) &&
            PainTitles.Key("2019",false)!=PainTitles.Key("2020",false) &&
            PainTitles.Art("2012")!="2003" && PainTitles.Art("2014")!="2005","HCTP aliases and distinct plates");
        var dds=new byte[128+128*128];
        "DDS "u8.CopyTo(dds);dds[4]=124;dds[12]=dds[16]=128;"DXT5"u8.CopyTo(dds.AsSpan(84));
        dds[137]=248;dds[138]=31;dds[140]=0xe4;
        var bc=PainTitles.DecodeDds("plate",dds,false);
        Check(bc.Rgba.Take(16).SequenceEqual(new byte[]{255,0,0,255,0,0,255,255,170,0,85,255,85,0,170,255}),"BC3 color survives transparent material");
        try{PainTitles.DecodeDds("plate",dds.AsSpan(0,dds.Length-1),false);throw new Exception("Truncated BC3 accepted");}catch(InvalidDataException){}
        string[] ids=["0070","0071","0072","0073","0075","0077","0078","0172","0173","0174","0175","0176","0177"];
        foreach(bool fixes in new[]{false,true}){
            Check(ids.All(i=>TitleModels.Name(i,fixes)!=null) && ids.Count(TitleModels.Flat)==7,"seven props and six waist models");
            Check(TitleModels.Name("0077",fixes)!.Contains("Big Gold") && TitleModels.Name("0167",fixes)==null,"title vs clothing");
            Check(TitleModels.Name("0173",fixes)==(fixes?"Big Gold":"Intercontinental"),"disc-specific plate");
        }
    }
    static void ChampionshipCasts(){
        Check(Championship.Paths.Length==7,"seven championship paths");
        foreach(var story in Championship.Paths){
            var extended=story.Targets(true);
            Check(story.Targets(false).All(extended.Contains) && extended.Length==extended.Distinct().Count(),"cast union");
        }
        Check(Championship.Paths[0].Targets(false).Contains("the_rock"),"world championship");
        var orton=new Entry("CH2/EMD2/0610","CH2","EMD2","0610",0,1,"Randy Orton","Wrestler","");
        Check(Package.Candidate(orton)=="randy_orton" && Package.Candidate(orton with{Fixes=true})=="shane_mcmahon","FIXES stock identity");
    }
    static void SharedTypes(){
        foreach(var (name,front,back,finish,move) in new[]{
            ("Sting",1850,7580,157,16770),("Ultimate Warrior",790,2730,209,7800),("Warrior",790,2730,209,7800)}){
            var member=new Entry("8000","","","8000",0,1,name,"Wrestler",""){Hctp=true};
            var plan=NewMoves.Suggest(member);
            using var data=JsonDocument.Parse(plan.Moves!);
            var slots=data.RootElement.GetProperty("slots");
            Check(slots[224][0].GetInt32()==12990 &&
                slots[225][0].GetInt32()==(name=="Sting"?16020:16040) &&
                slots[226][0].GetInt32()==(name=="Sting"?13950:13870),
                "Individual entrance motions for "+name);
            Check(slots[70][0].GetInt32()==front && slots[81][0].GetInt32()==back &&
                slots[finish][0].GetInt32()==move && slots[finish][3].GetInt32()==1 &&
                slots[228][0].ValueKind==JsonValueKind.Number && new ExportEdits().Style(member,false).SourceLogic && !new ExportEdits().Style(member,true).SourceLogic,
                "Individual signature and taunt slots for "+name);
        }
        var plans=new HashSet<string>();
        foreach(var (name,id) in new[]{("Jim Ross","0520"),("Jerry Lawler","0530"),("Earl Hebner","0510"),
            ("Michael Cole","5000"),("Ivory","0600"),("Debra","0540")}){
            var member=new Entry(id,"","",id,0,1,name,"Wrestler",""){Hctp=id=="5000"};
            var edits=new ExportEdits();
            var defaults=edits.Style(member,true);
            Check(!defaults.SourceMoves && !defaults.SourceLogic,"Stock replacement defaults for "+name);
            Check(edits.Style(member,false).SourceMoves && edits.Style(member,false).SourceLogic,"Additions retain individual defaults for "+name);
            edits.UseSourceOnMatches=true;
            Check(edits.Style(member,true).SourceMoves && edits.Style(member,true).SourceLogic,"Optional individual style for "+name);
            var plan=NewMoves.Suggest(member);
            Check(plan.Overrides>=7 && plans.Add(plan.Moves!),"Distinct slots for "+name);
            edits.SetStyle(member,true,new(false,false,null));
            Check(!edits.Style(member,true).SourceMoves && !edits.Style(member,true).SourceLogic,"Respect stock choices");
        }
        SmoothEntry Row(string id,params string[] outfits)=>new("forge_type_"+id,id,0,outfits,new int[outfits.Length],false,false);
        using var doc=JsonDocument.Parse(SharedSlots.Families([Row("jim_ross","0520"),Row("jerry_lawler","5300","5330"),Row("ivory","0600"),Row("debra","0540"),Row("michael_cole","5000")],["extra"]));
        var root=doc.RootElement;
        string Read(string host)=>string.Join(",",root.GetProperty("families").EnumerateArray().Single(x=>x.GetProperty("id").GetString()=="forge_"+host).GetProperty("variants").EnumerateArray().Select(x=>x.GetProperty("wrestler").GetString()+x.GetProperty("variant").GetInt32()));
        Check(Read("jim_ross")=="jim_ross1,forge_type_jim_ross1,forge_type_jerry_lawler1,jim_ross3,jim_ross4,forge_type_jerry_lawler2","Lawler and extra look preserve Patterson and Brisco");
        Check(Read("ivory")=="ivory1,forge_type_ivory1,ivory2,forge_type_ivory2,ivory4","Jacqueline variants");
        Check(Read("terri")=="terri1,forge_type_debra1,terri3,forge_type_debra2","Debra and Terri");
        Check(Read("earl_hebner")=="earl_hebner1,earl_hebner2,earl_hebner3,forge_type_michael_cole1","Cole");
        Check(root.GetProperty("hidden").GetArrayLength()==8,"Only replaced Types plus prior hidden rows");
        const string page="""{"pages":[{"wrestlers":["kurt_angle","chris_benoit","big_show"]}]}""";
        var typed=SharedSlots.PageLayout(page,["forge_benoit_box"]);
        Check(SharedSlots.PageLayout(page,["sym_chris_benoit"])==page,"Source category unaffected");
        var order=JsonDocument.Parse(typed).RootElement.GetProperty("pages")[0].GetProperty("wrestlers");
        Check(order.GetArrayLength()==4 && order[1].GetString()=="forge_benoit_box" && order[2].GetString()=="chris_benoit" && order[3].GetString()=="big_show","Benoit box and rollback");
        Check(SharedSlots.PageLayout(typed,["forge_benoit_box"])==typed,"No duplicate Benoit box");
        Check(SharedSlots.Label("jerry_lawler")=="jim_ross · Type 2","Show owner and slot");
    }
    static void NativeBacklash(string dir){
        var c=new CustomFighter(1,1,1,"TEST",12,230,100,100,"0030","-","-","230000","000000","770000","000000",
            Enumerable.Range(0,292).Select(_=>new int[4]).ToArray(),new int[55],new string('0',76),new string('0',64));
        var b=new BacklashModel(new byte[624],[[8,0]],[[1,2]],new byte[2080],new string('0',368),LiveBytes:[12,13]);
        var pick=new ListPick("Backlash","CAW/01","TEST","Add",Caw:c,Original:b);
        var list=new SavedRoster(1,false,[pick]);
        var copy=SavedRoster.Parse(list.Json());
        var selection=list with{Items=Enumerable.Range(1,14).Reverse().Select(slot=>pick with{Key=$"CAW/{slot:00}",Caw=c with{Slot=slot}}).ToArray()};
        Check(selection.PersonalSlots().Select(x=>x.Caw!.Slot).SequenceEqual(Enumerable.Range(1,6)),"Add CAWs uses personal slots in order");
        var mixed=SavedRoster.Default().WithPersonalSlots(selection.Items).WithPersonalSlots(selection.Items);
        Check(mixed.Items.Length==64 && mixed.Titles && mixed.Items.TakeLast(6).Select(x=>x.Caw!.Slot).SequenceEqual(Enumerable.Range(1,6)),"2002 includes only personal CAWs once");
        Check(!SavedRoster.Order.Any(copy.Needs),"originals do not require a disc");
        var bad=pick with {Original=b with {Hires=new(){{"../bad.png",new byte[30]}}}};
        Reject<InvalidDataException>(()=>(list with{Items=[bad]}).Validate(),"invalid texture path");
        Reject<InvalidDataException>(()=>(list with{Items=[pick,pick]}).Validate(),"duplicate personal slot");
        File.WriteAllText(Path.Combine(dir,"Ultimate No Mercy.exe"),"");
        Directory.CreateDirectory(Path.Combine(dir,"content"));
        var pages=Path.Combine(dir,"select_pages.json");
        File.WriteAllText(pages,"{\"pages\":[]}");
        for(int i=0;i<2;i++)copy.Export(new(),dir,true,null,default);
        var target=Path.Combine(dir,"wrestlers","Backlash CAWs","backlash_01");
        using var meta=JsonDocument.Parse(File.ReadAllText(Path.Combine(target,"wrestler.json")));
        Check(meta.RootElement.GetProperty("source").GetProperty("ordinal").GetInt32()==1,"stable slot order");
        Check(File.Exists(Path.Combine(target,"model","c0.bin")) && File.Exists(Path.Combine(target,"photo.bin")),"native parts and photo");
        using var layout=JsonDocument.Parse(File.ReadAllText(pages));
        Check(layout.RootElement.GetProperty("pages").GetArrayLength()==1,"one Backlash page after re-export");
        Check(meta.RootElement.GetProperty("looks")[0][8].GetInt32()==0,"no inherited entrance");
        var image=Enumerable.Repeat((byte)255,256*256*4).ToArray();
        var portrait=pick with{Original=b with{PortraitRgba=image}};
        (list with{Items=[portrait]}).Export(new(),dir,true,null,default);
        using var cawProfile=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(target,"wrestler.json")));
        Check(cawProfile.RootElement.GetProperty("music").GetInt32()==0,"Backlash No Music setting");
        var silence=File.ReadAllBytes(Path.Combine(target,"theme.wav"));
        Check(silence.Length==44+90*8000*2 && silence.AsSpan(0,4).SequenceEqual("RIFF"u8)
            && BitConverter.ToInt32(silence,40)==silence.Length-44 && !silence.AsSpan(44).ContainsAnyExcept((byte)0),"silent Backlash entrance override");
        Check(File.Exists(Path.Combine(target,"photo.png")) && !File.ReadAllBytes(Path.Combine(target,"photo.bin")).SequenceEqual(b.Photo),"final ring portrait in both formats");
        Reject<InvalidDataException>(()=>(list with{Items=[pick with{Original=b with{PortraitRgba=[1]}}]}).Validate(),"truncated ring portrait");
        var exe=Path.Combine(dir,"Ultimate No Mercy.exe");
        File.WriteAllText(exe,"UNM_NATIVE_ROSTER_V2"+new string(' ',131045)+"UNM_HD_MUSIC_NONE_V1");
        (list with{Items=[portrait]}).Export(new(),dir,true,null,default);
        Check(!File.Exists(Path.Combine(target,"theme.wav")),"updated HD engine drops the old silent fallback");
        File.WriteAllText(exe,"UNM_NATIVE_ROSTER_V2");
        (list with{Items=[portrait]}).Export(new(),dir,true,null,default);
        Check(File.Exists(Path.Combine(target,"theme.wav")),"legacy HD retains the fallback");
        foreach(var (gear,field) in new[]{(1,0x18c),(12,0x158),(23,0x150),(29,0x18c)}){
            var selector=new byte[38];selector[8]=(byte)gear;
            var model=b with{LiveBytes=null,Fields=[[field,0]],Parts=[[1],[2]]};
            var variant=pick with{Caw=c with{Appearance=Convert.ToHexString(selector)},Original=model};
            (list with{Items=[variant]}).Export(new(),dir,true,null,default);
            using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(target,"model","model.json")));
            var costume=json.RootElement.GetProperty("costumes")[0];
            Check(costume.GetProperty("keep").EnumerateArray().Any(v=>v.GetInt32()==field) &&
                costume.GetProperty("fields").GetArrayLength()==0,"entrance field left to stock switch");
            using var profile=JsonDocument.Parse(File.ReadAllText(Path.Combine(target,"wrestler.json")));
            Check(profile.RootElement.GetProperty("looks")[0][8].GetInt32()==gear,"correct entrance selector");
        }
    }
    static void CustomExports(){
        var e=new Entry("CH2/EMD2/0610","CH2","EMD2","0610",0,1,"Randy Orton","Wrestler","");
        var hall=e with{Id="0410",Fixes=true};
        Check(hall.ReplacementName=="Scott Hall" && NewMoves.Suggest(hall).Donor=="triple_h" && e.ReplacementName==null,"disc-specific replacement");
        Check((e with{Id="0052",Fixes=true}).PreferredOutfit && !(e with{Id="0052"}).PreferredOutfit,"Angle hair default only on modified disc");
        var edits=new ExportEdits();
        var meta=new System.Text.Json.Nodes.JsonObject{["id"]="unchanged"};
        edits.Rename(e," Shane McMahon ");
        edits.ApplyName(e with{Id="0612"},meta);
        Check(meta["name"]!.ToString()=="SHANE MCMAHON" && meta["short_name"]!.ToString()=="MCMAHON" && meta["id"]!.ToString()=="unchanged","display names only");
        Reject<InvalidDataException>(()=>edits.Rename(e,new string('X',21)),"long name");
        edits.Rename(e,"");
        Check(edits.Name(e)=="","clear name");
        var t=new Surface("Boa",1,1,[1,2,3,4]);
        var a=new Asset(e,2,new Scene("test",[],[],[],[]),[t]);
        var donor=new Surface("Other",1,1,[5,6,7,8]);
        Reject<InvalidDataException>(()=>edits.Replace(a,t,donor with{Width=2}),"wrong size");
        edits.Replace(a,t,donor);
        donor.Rgba[0]=0;
        List<Surface> maps=[t,t with{Name="Shirt"}];
        edits.Apply(e,1,maps);
        edits.Apply(e with{Key="another"},2,maps);
        Check(maps[0]==t,"scoped to one entry and member");
        edits.Apply(e,2,maps);
        Check(maps[0].Name=="Boa" && maps[0].Rgba[0]==5 && maps[1].Rgba[0]==1 && t.Rgba[0]==1,"one texture only");
        edits.Restore(a,t);
        Check(!edits.Changed(a,t),"reset");
    }

    static void RosterHistory(string path)
    {
        Entry Model(string id,string name)=>new("CH/EMD/"+id,"CH","EMD",id,0,1,name,"Wrestler",""){Hctp=true};
        var rock=Model("0000","The Rock");
        var lawler=Model("5300","Jerry Lawler");
        var ross=Model("5200","Jim Ross");
        Check(!ExportedRoster.Read(path).Contains(rock),"clean destination");
        string active=Path.Combine(path,"wrestlers","Forge");
        Directory.CreateDirectory(active);
        SmoothEntry[] old=[new("the_rock","Renamed",0,["0000"],[0],true,true),
            new("forge_type_jerry_lawler","King",1,["0530"],[0],false,false),
            new("sym_014_lita","Changed",2,["0140"],[0],true,true),
            new("hctpu_80_sting","STING",3,["8000"],[0],true,true)];
        File.WriteAllBytes(Path.Combine(active,"Roster.json"),JsonSerializer.SerializeToUtf8Bytes(old));
        var existing=ExportedRoster.Read(path);
        Check(existing.Contains(rock) && existing.Contains(lawler) && !existing.Contains(ross),"stock and independent shared identities");
        Check(existing.Contains(Model("1400","Lita")) && existing.Contains(Model("8000","Sting")),"source categories");
        Check(!existing.Contains(Model("8200","Andre The Giant")),"new match");
        foreach(var parent in new[]{"undertaker","hctpu_03_undertaker"}){
            string dark=parent+SharedSlots.MinistrySuffix;
            SmoothEntry[] pair=[new(parent,"UNDERTAKER",0,["0340","0300"],[0,0],true,true),
                new(dark,"THE UNDERTAKER",2,["7210"],[0],true,true)];
            using var families=JsonDocument.Parse(SharedSlots.Families(pair,[]));
            var groups=families.RootElement.GetProperty("families").EnumerateArray();
            var types=groups.Single(g=>g.GetProperty("id").GetString()==parent).GetProperty("variants");
            Check(types[0].GetProperty("wrestler").GetString()==parent &&
                types[1].GetProperty("wrestler").GetString()==parent && types[1].GetProperty("variant").GetInt32()==2 &&
                types[2].GetProperty("wrestler").GetString()==dark,"biker, bandana, Ministry");
        }
    }
    static void Materials(string path)
    {
        var hidden=new byte[16];
        SymTexture.AdjustAlpha("rhyno_Fhair",hidden,false);
        Check(hidden[3]==0 && hidden[15]==0,"unused front hair plane");
        var strands=new Surface("UT_Hair1",4,1,[1,2,3,0,1,2,3,12,1,2,3,35,1,2,3,108]);
        SymTexture.AdjustAlpha(strands.Name,strands.Rgba,false);
        Check(!SymTexture.ResolveBodyCoverage(strands) && strands.Rgba[3]==0 && strands.Rgba[15]==216,"soft hair alpha");
        var cloth=new Surface("fabric",4,1,[1,2,3,0,1,2,3,4,1,2,3,12,1,2,3,255]);
        Check(SymTexture.ResolveBodyCoverage(cloth),"cloth correction");
        Check(Enumerable.Range(0,4).All(i=>cloth.Rgba[i*4+3]==255),"cloth coverage");
        var mask=new Surface("hair",2,1,[1,2,3,0,4,5,6,255]);
        Check(!SymTexture.ResolveBodyCoverage(mask) && mask.Rgba[3]==0,"preserve cutout");
        var hogan=new Entry("synthetic","","","0322",0,0,"Hollywood Hulk Hogan","Wrestler","");
        Check(Package.UseEntranceOverride(1) && !Enumerable.Range(2,3).Any(Package.UseEntranceOverride),"multi-slot entrances use selected gear");
        Check(Package.EntranceLayer(hogan with {Id="0320"})=="0326","yellow bandanna entrance");
        Check(Package.NewId(hogan)==Package.Hollywood,"shared Hogan installation ID");
        Check(NewMoves.Suggest(hogan).Donor=="jim_ross","Hogan uses the Brisco and Patterson slot");
        Check(Package.Candidate(hogan with{Id="0160",Name="D-Von",Pal=true})=="d_von_dudley","PAL D-Von alias");
        Check(Package.EntranceLayer(hogan)=="0327" && Package.EntranceLayer(hogan with {Id="0324"})=="0326","shirt palettes");
        Check(Package.EntranceLayer(hogan with {Id="0030"})=="0036","vest and glasses");
        Check(Package.EntranceLayer(hogan with {Id="0000"})==null &&
              Package.EntranceLayer(hogan with {Id="0002"})=="0007" &&
              Package.EntranceLayer(hogan with {Id="0004"})=="0007","Rock wears shades with shirt and pants only");
        Check(Package.EntranceLayer(hogan with {Id="0002",Pal=true})=="0008" &&
              Package.EntranceLayer(hogan with {Id="0030",Pal=true})=="0037" &&
              Package.EntranceLayer(hogan with {Id="0160",Pal=true})=="0167" &&
              Package.EntranceLayer(hogan with {Id="0000",Pal=true})==null &&
              Package.EntranceLayer(hogan with {Id="0002",Hctp=true})==null,"region-specific entrance keys");
        Check(Package.EntranceLayer(hogan with {Id="0100"})==null && Package.EntranceLayer(hogan with {Kind="Stage"})==null,"skip incompatible layers");
        Directory.CreateDirectory(Path.Combine(path,"wrestlers"));
        Directory.CreateDirectory(Path.Combine(path,"saves"));
        File.WriteAllText(Path.Combine(path,"portable.txt"),"");
        File.WriteAllText(Path.Combine(path,"Ultimate No Mercy.exe"),"");
        var save=Path.Combine(path,"saves","wwf.nomercy.us.bin.career.json");
        var fixture="""{"schema_version":1,"titles":[{"id":"tag","stock_index":1,"reigns":[{"active":false,"holder_id":"old"},{"active":true,"holder_id":"first","partner_id":"second","holder_costume":2}]},{"id":"womens","stock_index":6,"reigns":[]}]}""";
        File.WriteAllText(save,fixture);
        var holders=new Install(path).Champions();
        Check(holders.Length==2 && holders[0].Costume==2 && holders[1].Holder=="second" && holders.All(x=>x.Model=="0176"),"title slot and tag partners");
        Check(File.ReadAllText(save)==fixture,"save unchanged");
    }

    static void Check(bool ok, string issue)
    {
        if (!ok) throw new InvalidOperationException(issue);
    }

    static void Reject<T>(Action action, string issue) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException("Accepted " + issue);
    }

    static void WithFolder(Action<string> test)
    {
        var fixture = Directory.CreateTempSubdirectory("Forge.Tests-");
        try { test(fixture.FullName); }
        finally { fixture.Delete(recursive: true); }
    }

    static void Put(byte[] data, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(offset), value);

    static void Heights()
    {
        Check(Unm.StockHeightCode("kane")==24 && Unm.StockHeightCode("the_rock")==17 &&
              Unm.StockHeightCode("chris_benoit")==10 && Unm.StockHeightCode("addition")==null,
              "native ID and height lookup");
        foreach (var (code, size) in new[]{ (0,0), (12,85), (17,120), (24,170), (35,247),
                                           (36,0), (37,106), (38,247), (39,56), (40,247) })
            Check(Math.Abs(Unm.NativeScale(code)-(.97+.12*size/255))<1e-6, "scale for code " + code);
        Reject<ArgumentOutOfRangeException>(()=>Unm.NativeScale(-1), "negative height code");
    }

    static void PortableOverlay(string root)
    {
        Check(Install.StockIds.Distinct().Count()==64 && Install.StockIds.All(x=>Unm.StockHeightCode(x)!=null),"stock roster");
        var outfit=UnmTests.SampleOutfit();
        Package Make(string id,int count,bool gear=false){
            var slots=Enumerable.Range(0,count).Select(n=>$"sym_{n:D4}.w13w").ToArray();
            var data=slots.ToDictionary(k=>k,_=>outfit.Body);
            data["wrestler.json"]=JsonSerializer.SerializeToUtf8Bytes(new{id,name=id,wwe13_models=slots});
            data["photo.bin"]=new byte[2080];
            if(gear)data["entrance.w13w"]=outfit.Entrance;
            return new(id,id==Package.Hollywood?Unm.HoganBase:"kane",id=="kane"?id:null,data);
        }
        var separateRoot=Directory.CreateDirectory(Path.Combine(root,"Source")).FullName;
        var sourceEntry=new Entry("0070","CH2","EMD2","0070",0,10,"Kane","Wrestler","");
        var independent=Make("sym_kane_2002",2).AsSourceEntry(sourceEntry,"Shut Your Mouth");
        var pain=Make("hcp_kane_2003",2).AsSourceEntry(sourceEntry with{Hctp=true,Id="0700"},"Here Comes the Pain");
        Check(independent.Identity!=pain.Identity && independent.Identity!="kane","source identity scope");
        using(var export=new CopyExport(separateRoot)){
            export.Add(independent);export.Commit();
            var roster=SmoothRoster.Open(export.FirstRoster!);
            Check(roster.Entries.Single().SourceGame=="Shut Your Mouth" &&
                !Directory.Exists(Path.Combine(roster.Wrestlers,"No Mercy")),"stock and source coexist");
            using var json=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(roster.Wrestlers,"Forge","model_00","wrestler.json")));
            Check(json.RootElement.GetProperty("group").GetString()=="SHUT YOUR MOUTH" &&
                !json.RootElement.TryGetProperty("replaces",out _),"separate game category");
        }
        var secondRoot=Directory.CreateDirectory(Path.Combine(root,"Second")).FullName;
        using(var export=new CopyExport(secondRoot)){
            export.Add(pain);
            export.Add(Make("gear",1,true).AsSourceEntry(sourceEntry with{Id="0190"},"Shut Your Mouth"));
            export.Commit();
        }
        var a=MatchLineup.Library(separateRoot).Single();
        var b=MatchLineup.Library(secondRoot).ToArray();
        var mixed=MatchLineup.Build(Path.Combine(root,"Mixed"),[b[1],a,b[0] with{Outfit=1}]);
        Check(mixed.Entries.Length==3 && mixed.Entries[2].FirstSlot==3 && mixed.Entries[2].Outfits.Single()=="0001","cross-game lineup");
        Check(File.ReadAllBytes(Path.Combine(mixed.Wrestlers,"Forge","model_03","model","c0.bin"))[0x264]==0xe3,"rebound outfit");
        Check(MatchLineup.Problem([a,a])!=null && MatchLineup.Problem([a with{Outfit=3}])!=null,"invalid lineup");
        var stock=Make("kane",1,true);
        var added=Make(Package.Hollywood,3);
        static byte[] Index(bool legacy){
            string[][] pairs=legacy?
                [["boot","fall"],["pivot","down"],["shift","down"],["step","down"],["leg","down"]]:
                [["boot","fall"],["turn","down"],["step","down"],["cup","rest"],["leg","hit"]];
            var moves=pairs.ToDictionary(p=>p[0],p=>new{anims=p.Select(x=>x+".bin").ToArray()});
            return JsonSerializer.SerializeToUtf8Bytes(new{moves});
        }
        added.Files.Add("moves/movex.json",Index(false));
        foreach(string part in new[]{"boot","fall","turn","step","down","cup","rest","leg","hit"})
            added.Files.Add("moves/"+part+".bin",[1,2,3,4,5]);
        added.Files.Add("moves.json",[1,2,3,4,5]);
        using(var export=new CopyExport(root)){
            export.Add(stock);export.Add(added,firstOutfit:"0002");
            Reject<InvalidDataException>(()=>export.Add(stock),"duplicate ID");
            export.Commit();
            Check(export.Count==2 && export.FirstRoster!=null,"export counts");
        }
        string path=Path.Combine(root,"Export");
        string active=Path.Combine(path,"wrestlers","Forge");
        Check(File.Exists(Path.Combine(active,"model_03","hd.bin")) && File.Exists(Path.Combine(active,"Wardrobe","forge_layer_01","gear.w13w")) &&
            !Directory.Exists(Path.Combine(path,"wrestlers","No Mercy")),"active overlay without builtin stubs");
        var pack=SmoothRoster.Open(SmoothRoster.Folders(root).Single());
        Check(pack.Entries[1].FrontSpecial=="Big Boot → Leg Drop" && pack.Entries[0].FrontSpecial==null,"finisher stays with Hogan");
        foreach(string part in new[]{"leg","turn","step","cup","rest","hit"}){
            string clip=Path.Combine(pack.Wrestlers,"Forge","model_01","moves",part+".bin");
            File.Delete(clip);
            Reject<InvalidDataException>(()=>SmoothRoster.Open(pack.Folder),"incomplete finisher");
            File.WriteAllBytes(clip,added.Files[$"moves/{part}.bin"]);
        }
        var motion=Path.Combine(pack.Wrestlers,"Forge","model_01","moves");
        var index=Path.Combine(motion,"movex.json");
        File.WriteAllBytes(index,[1,2,3,4,5]);
        Reject<InvalidDataException>(()=>SmoothRoster.Open(pack.Folder),"invalid move index");
        File.WriteAllBytes(index,Index(true));
        Reject<InvalidDataException>(()=>SmoothRoster.Open(pack.Folder),"incomplete legacy finisher");
        foreach(string part in new[]{"pivot","shift"})File.WriteAllBytes(Path.Combine(motion,part+".bin"),[1,2,3,4,5]);
        Check(SmoothRoster.Open(pack.Folder).Entries.Length==2,"legacy finisher compatibility");
        foreach(string part in new[]{"pivot","shift"})File.Delete(Path.Combine(motion,part+".bin"));
        File.WriteAllBytes(index,Index(false));
        Check(pack.Entries[1].Outfits.SequenceEqual(new[]{"0002","0001","0000"}),"preferred outfit");
        Check(pack.Entries[0].EntrancePieces[0]==1 && pack.Entries[1].EntrancePieces.All(n=>n==0),"entrance independence");
        var dir=Path.Combine(pack.Wardrobe,"forge_layer_01");
        Check(File.Exists(Path.Combine(dir,"gear.w13w")) && File.ReadAllBytes(Path.Combine(dir,"off.w13w")).Length==44 &&
            File.ReadAllText(Path.Combine(pack.Folder,"families.json")).Contains("forge_layer_01"),"hidden accessory and empty match mesh");
        Check(!Directory.EnumerateFiles(pack.Wrestlers,"sym_*.w13w",SearchOption.AllDirectories).Any(),"no weighted body export");
        using(var export=new CopyExport(root)){
            for(int i=0;i<5;i++)export.Add(Make("person_"+i,4));
            export.Commit();
        }
        var all=SmoothRoster.Folders(root).Select(SmoothRoster.Open).ToArray();
        Check(all.Sum(p=>p.Entries.Length)==7 && all.Length==2 && !Directory.Exists(Path.Combine(path,"Smooth Play")),"all selections kept without duplicate roster folders");
        using(var export=new CopyExport(root)){
            Reject<InvalidDataException>(()=>export.Add(stock with{Files=new(){["../escape"]=[7]}}),"unsafe file");
            Reject<InvalidDataException>(()=>export.Add(stock,firstOutfit:"9999"),"invalid type");
            Reject<OperationCanceledException>(()=>export.Add(stock,new CancellationToken(true)),"cancelled export");
        }
        File.WriteAllBytes(Path.Combine(root,"Ultimate No Mercy.exe"),[]);
        Reject<InvalidDataException>(()=>new CopyExport(root),"export inside game");
        Directory.CreateDirectory(Path.Combine(root,"content"));
        using(var game=CopyExport.ForGame(root)){game.Add(stock);game.Commit();}
        Check(!Directory.Exists(Path.Combine(root,"Smooth Play")) && !File.Exists(Path.Combine(root,"wrestlers","Forge","Ultimate No Mercy.cmd")) &&
            File.Exists(Path.Combine(root,"wrestlers","Forge","model_00","hd.bin")),"game export active");
        var native=Directory.CreateDirectory(Path.Combine(root,"Native")).FullName;
        File.WriteAllText(Path.Combine(native,"Ultimate No Mercy.exe"),"UNM_NATIVE_ROSTER_V1");
        Directory.CreateDirectory(Path.Combine(native,"content"));
        using(var target=CopyExport.ForGame(native)){target.Add(stock);target.Commit();}
        using(var target=CopyExport.ForGame(native)){target.Add(independent);target.Commit();Check(target.ActiveCount==2,"native append");}
        Check(File.Exists(Path.Combine(native,"wrestlers",".forge-library")) &&
            !Directory.EnumerateFiles(native,"*.cmd",SearchOption.AllDirectories).Any() &&
            !Directory.Exists(Path.Combine(native,"Smooth Play")),"native data only");
        var v2=Directory.CreateDirectory(Path.Combine(root,"V2")).FullName;
        File.WriteAllText(Path.Combine(v2,"Ultimate No Mercy.exe"),"UNM_NATIVE_ROSTER_V2");
        Directory.CreateDirectory(Path.Combine(v2,"content"));
        using(var target=CopyExport.ForGame(v2)){
            target.Add(stock);
            for(int i=1;i<40;i++)target.Add(Make("test_"+i,1));
            target.Commit();Check(target.ActiveCount==40,"40 visible wrestlers");
        }
        using(var target=CopyExport.ForGame(v2)){target.Add(independent);target.Commit();Check(target.ActiveCount==41,"V2 append");}
        var collection=Path.Combine(v2,"wrestlers","Forge");
        Check(File.Exists(Path.Combine(collection,"_hd","41","hd.bin")) &&
            File.Exists(Path.Combine(collection,"_hd","2","Entrance","hd.bin")) &&
            !Directory.Exists(Path.Combine(collection,"Wardrobe")) && !Directory.Exists(Path.Combine(v2,".forge")) &&
            !Directory.Exists(Path.Combine(collection,"_extra")),"standalone native HD collection");
        using(var launch=new GameLaunch(v2,null))Check(launch.Independent && launch.Media==null,"no V2 helper");
        using(var launch=new GameLaunch(native,null))Check(launch.Media==null,"native launch without companion");
        using(var launch=new GameLaunch(root,null))Check(launch.Start.Environment["WCW_MEDIA"]=="0","stock eager launch");
        string staged;
        using(var launch=new GameLaunch(root,path)){
            staged=launch.Start.Environment["WCW_WRESTLERS_DIR"]!;
            Check(File.Exists(Path.Combine(staged,"Forge","model_02","hd.bin")),"portable launch without source");
        }
        Check(!Directory.Exists(staged),"portable session cleanup");
        File.WriteAllText(Path.Combine(root,"wrestlers","Forge","mine.txt"),"custom");
        using var blocked=CopyExport.ForGame(root);
        blocked.Add(stock);
        Reject<InvalidDataException>(()=>blocked.Commit(),"preserve unmanaged changes");
    }
    static void EntranceCues(){
        var tracker=new EntranceEvents();
        void Slot(string id,long ms,int slot=0)=>tracker.Log($"[wrestlers] numbers: {id} costume 1 slot {slot}: 1 game file numbers",ms);
        void State(int step)=>tracker.State($"8715,1,1,0,0,0,42,0,0,{step},1,2");
        State(4);Slot("the_rock",0);
        Check(tracker.Poll(1)==null,"no menu media");
        tracker.Log("[entrance] begin: venue 0",5);State(3);
        Slot("the_rock",6);State(4);
        Check(tracker.Poll(7)==new EntranceCue("the_rock",0,true),"video step");
        State(5);Check(tracker.Poll(15)==new EntranceCue("the_rock",0,false),"theme through walkout");
        State(9);Slot("the_rock",20,1);State(10);
        Check(tracker.Poll(21)==null,"no stale audio");
        Slot("hogan",22);Check(tracker.Poll(23)==new EntranceCue("hogan",1,true),"next entrant");
        State(12);Check(tracker.Poll(25)==new EntranceCue("hogan",1,false),"exit fullscreen");
        tracker.Log("[entrance] end: camera",28);
        Check(tracker.Poll(30)==null,"stop in match");
    }
    static void Archives(string root)
    {
        // Dictionary entry 0 expands to AB. Skip the remaining identity entries.
        byte[] bpe = [.."BPE "u8, ..new byte[12], 0,65,66,255,129,253, 3,0, 0,33,0];
        Put(bpe,4,256); Put(bpe,8,bpe.Length-16); Put(bpe,12,5);
        Check(Formats.Expand(bpe).AsSpan().SequenceEqual("AB!AB"u8), "BPE pair order");
        byte[] damaged = (byte[])bpe.Clone();
        damaged[18] = 0;
        Reject<InvalidDataException>(()=>Formats.Expand(damaged), "recursive BPE dictionary");
        Put(damaged,12,33_554_433);
        Reject<InvalidDataException>(()=>Formats.Expand(damaged), "oversized BPE output");
        Reject<InvalidDataException>(()=>Formats.Expand(bpe[..^1]), "short BPE stream");

        byte[] pac = [.."PAC "u8, 2,0,0,0, 2,0,0,0,0,(byte)bpe.Length,0,0,
            9,0,(byte)bpe.Length,0,0,2,0,0, ..bpe, 8,9];
        var parts = Formats.Members(pac);
        Check(parts.Count == 2 && pac[parts[9]].SequenceEqual(new byte[]{8,9}), "PAC member range");
        var bad = (byte[])pac.Clone();
        bad[18]--;
        Reject<InvalidDataException>(()=>Formats.Members(bad), "overlapping members");
        bad[18]++; bad[16] = 2;
        Reject<InvalidDataException>(()=>Formats.Members(bad), "conflicting duplicate members");

        string source = Path.Combine(root,"0001.pac");
        File.WriteAllBytes(source,pac);
        var edited=Path.Combine(root,"edited.pac");
        var replace=Path.Combine(root,"payload.dat");
        File.WriteAllBytes(replace,[1,2,3,4,5]);
        Check(PacArchive.Run(source,"0002.bpe",unpack:true).AsSpan().SequenceEqual("AB!AB"u8),"unpack BPE");
        File.WriteAllBytes(edited,PacArchive.Run(source,"0002.bpe",replace));
        Check(PacArchive.Run(edited,"0002.dat").SequenceEqual(File.ReadAllBytes(replace)) &&
              PacArchive.Run(edited,"0009.dat").SequenceEqual(new byte[]{8,9}),"PAC shift");
        Check(File.ReadAllBytes(source).SequenceEqual(pac),"PAC source unchanged");
        Reject<InvalidDataException>(()=>PacArchive.Run(source,"missing"),"missing member");
        byte[] dp=new byte[20480];
        "DPAC"u8.CopyTo(dp);Put(dp,4,16);Put(dp,8,4096);Put(dp,12,7);
        "EMD "u8.CopyTo(dp.AsSpan(2048));Put(dp,2052,0x8002);
        Put(dp,2056,0x10000);Put(dp,2060,0x10001);dp[18432]=15;
        File.WriteAllBytes(source+".dp",dp);
        File.WriteAllBytes(replace,new byte[2049]);
        File.WriteAllBytes(edited,PacArchive.Run(source+".dp","EMD/0000.dat",replace));
        Check(PacArchive.Run(edited,"EMD/0001.dat")[0]==15 &&
              PacArchive.Run(edited,"EMD/0000.dat").Length==2304,"DPAC sector alignment");
        var catalog = new Catalog(source);
        var entry = catalog.Entries.Single();
        Check(!catalog.Reviewed && catalog.Member(entry,2).AsSpan().SequenceEqual("AB!AB"u8), "editor PAC read");
        Check(SymMoveProfile.Read(catalog,entry)==null,"invented source profile from editor PAC");
        Reject<InvalidDataException>(()=>catalog.Raw(entry with { Offset = 1 }), "foreign slice");
        Reject<InvalidDataException>(()=>catalog.Media("../theme.wav"), "relative media escape");
        Reject<InvalidDataException>(()=>Package.Create(catalog,entry), "unverified installation source");
        Reject<OperationCanceledException>(()=>new Catalog(source,new CancellationToken(true)), "cancelled scan");
        Check(File.ReadAllBytes(source).SequenceEqual(pac), "source file changed");
    }

    static void Media()
    {
        var tex = new Surface("pixels",1,2,[255,0,0,255, 0,1,2,0]);
        byte[] png = Png.Encode(tex);
        Check(png.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) &&
              png.AsSpan(12,4).SequenceEqual("IHDR"u8) &&
              png.AsSpan(37,4).SequenceEqual("IDAT"u8) &&
              png.AsSpan(png.Length-8,4).SequenceEqual("IEND"u8), "PNG framing");
        using var idat = new MemoryStream(png,41,BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(33)));
        using var zip = new ZLibStream(idat,CompressionMode.Decompress);
        using var raw = new MemoryStream();
        zip.CopyTo(raw);
        Check(raw.ToArray().SequenceEqual(new byte[]{0,255,0,0,255,0,0,1,2,0}), "PNG row filters or pixels");

        byte[] ads = new byte[72];
        "SShd"u8.CopyTo(ads); "SSbd"u8.CopyTo(ads.AsSpan(32));
        Put(ads,4,24); Put(ads,8,16); Put(ads,12,44100);
        Put(ads,16,2); Put(ads,20,16); Put(ads,36,32);
        ads[40]=ads[56]=12;
        ads[42]=0xF1; ads[58]=0x87;
        byte[] wav = Theme.Wav(ads);
        short Sample(int n) => BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(44+n*2));
        Check(wav.Length==156 && wav.AsSpan().StartsWith("RIFF"u8) &&
              BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(24))==44100 &&
              Sample(0)==1 && Sample(1)==7 && Sample(2)==-1 && Sample(3)==-8, "ADS stereo decode");
        Reject<OperationCanceledException>(()=>Theme.Wav(ads,new CancellationToken(true)), "cancelled audio");
        ads[40]=0x50;
        Reject<InvalidDataException>(()=>Theme.Wav(ads), "unknown ADPCM filter");
    }

    // Only the two marker files are relevant. The fake executable is empty and never started.
    static Install Portable(string root)
    {
        File.WriteAllBytes(Path.Combine(root,"Ultimate No Mercy.exe"),[]);
        File.WriteAllText(Path.Combine(root,"portable.txt"),"");
        Directory.CreateDirectory(Path.Combine(root,"wrestlers"));
        Directory.CreateDirectory(Path.Combine(root,"arenas"));
        return new Install(root,Formats.Sha("Stock fixture"u8.ToArray()));
    }

    static void Arena(string root)
    {
        Check(Stage.Layer(new Surface("ground",1,1,[1,2,3,255]))==0 &&
            Stage.Layer(new Surface("enkage01",1,1,[0,0,0,60]))==1 &&
            Stage.Layer(new Surface("tesuri",1,1,[0,0,0,0]))==2,"arena opacity pass order");
        var parent=Directory.CreateDirectory(Path.Combine(root,"bonus-check")).FullName;
        var dest=Directory.CreateDirectory(Path.Combine(parent,"Export","arenas")).FullName;
        var path=Path.Combine(dest,"groups.json");
        File.WriteAllText(path,"""{"groups":[{"id":"local","name":"My other venues","arenas":["a"]}]}""");
        for(int pass=0;pass<2;pass++){
            using var overlay=new CopyExport(parent);
            overlay.AddBonus(new ArenaPackage([1,2], [3], []){Folder="forge_sym_0000"});
            overlay.BonusGroup(null);
            overlay.Commit();
            using var groupFile=JsonDocument.Parse(File.ReadAllText(path));
            var groups=groupFile.RootElement.GetProperty("groups");
            Check(groups.GetArrayLength()==2 && groups[0].GetProperty("id").GetString()=="local" && groups[1].GetProperty("arenas").GetArrayLength()==1,"preserve groups and avoid duplicate arena");
        }
        Portable(root);
        Reject<InvalidDataException>(()=>ArenaCrowd.Validate("W13D"u8.ToArray()),"missing crowd version");
        Reject<InvalidDataException>(()=>ArenaCrowd.Validate([87,49,51,68,3,0,0,0,1]),"bad crowd chunks");
        Check(ArenaCrowd.Stock(root)==null,"no crowd fallback");
        var target = new ArenaInstall(root);
        // A single structural W13A draw. The reviewed installation hash must still reject it.
        byte[] bytes = new byte[188];
        Put(bytes,0,0x41333157); Put(bytes,4,5); Put(bytes,8,1);
        Put(bytes,12,3); Put(bytes,16,3); Put(bytes,20,1);
        Put(bytes,24,1); Put(bytes,28,1);
        Put(bytes,148,1); Put(bytes,152,2); Put(bytes,164,3);
        Put(bytes,184,BitConverter.SingleToInt32Bits(1));
        ArenaExport.Validate(bytes);
        Reject<InvalidDataException>(()=>target.Plan(new ArenaPackage(bytes,[],[])), "unreviewed W13A");
        Reject<InvalidDataException>(()=>target.Verify(), "missing arena receipt");
        Put(bytes,148,3);
        Reject<InvalidDataException>(()=>ArenaExport.Validate(bytes), "invalid W13A index");
        string tiny = Path.Combine(root,"empty.z64");
        File.WriteAllBytes(tiny,[0x80,0x37,0x12,0x40]);
        Reject<InvalidDataException>(()=>Formats.CheckRom(tiny), "short ROM");
    }

    static string Stock(string root,string id)
    {
        string folder = Path.Combine(root,"wrestlers","No Mercy",id);
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder,"wrestler.json");
        File.WriteAllText(file,JsonSerializer.Serialize(new
        {
            about="Stock fixture", id, builtin=id,
            source=new{game="WWF No Mercy",made_by="the game's first start: a built-in Superstar's own folder"}
        })+"\n");
        return file;
    }

    static Package Sample(string id,string donor,bool replace=false)
    {
        var metadata = replace ? JsonSerializer.Serialize(new{id, based_on=donor, replaces=id}) :
            Unm.Metadata(id,"A Sample","Sample",donor,["sym_0000.w13w"]);
        // Transaction fixtures only. The real model and photo codecs have their own tests.
        return new Package(id,donor,replace ? id : null,new(StringComparer.OrdinalIgnoreCase)
        {
            ["wrestler.json"]=Encoding.UTF8.GetBytes(metadata),
            ["sym_0000.w13w"]=[1,2,3,4],
            ["photo.bin"]=[2,4,6,8]
        });
    }

    static void InstallChecks(string root)
    {
        Reject<InvalidDataException>(()=>new Install(root), "uninitialized target");
        var target = Portable(root);
        Stock(root,"kane");
        Stock(root,"_hidden");
        Check(target.Rows().Single().Id=="kane","hidden folder discovery");
        var model = Sample("addition","kane");
        model.Files["moves/movex.json"]=[1,2,3,4,5];
        model.Files["moves/boot.bin"]=[1,2,3,4,5];
        Reject<InvalidDataException>(()=>target.Plan(model with { Identity="../outside" }), "identity traversal");
        Reject<InvalidDataException>(()=>target.Plan(model with { Donor="missing" }), "absent donor");
        var plan = target.Plan(model);
        string history = Path.Combine(root,".NoMercyForge");
        Check(plan.Action=="Add" && plan.Bytes==model.Files.Values.Sum(b=>b.Length) &&
              !Directory.Exists(plan.Folder) && !Directory.Exists(history), "dry run modified target");

        var installed = target.Apply(model);
        var receipt = target.Verify(model.Identity);
        Check(installed.Action=="Add" && receipt.State=="Active" && receipt.Files.All(f=>f.Before==null) &&
              target.Apply(model).Action=="Unchanged", "repeated add");
        string journal = Path.Combine(history,model.Identity,"install.json");
        void Record(Transaction update) => File.WriteAllBytes(journal,JsonSerializer.SerializeToUtf8Bytes(update));
        Record(receipt with { Relative="../outside" });
        Reject<InvalidDataException>(()=>target.History(model.Identity), "receipt traversal");
        Record(receipt with { Files=[receipt.Files[0] with { Name="save.bin" }] });
        Reject<InvalidDataException>(()=>target.History(model.Identity), "unmanaged filename in receipt");
        Record(receipt);
        string photo = Path.Combine(plan.Folder,"photo.bin");
        string metadata = Path.Combine(plan.Folder,"wrestler.json");
        File.WriteAllText(photo,"later edit");
        Reject<InvalidDataException>(()=>target.Verify(model.Identity), "edited file verification");
        Reject<InvalidDataException>(()=>target.Rollback(model.Identity), "destructive restore over later edit");
        Check(File.Exists(metadata) && File.ReadAllText(photo)=="later edit","conflict changed installed files");
        File.WriteAllBytes(photo,model.Files["photo.bin"]);

        // Simulate an interrupted activation before the final metadata rename.
        Record(receipt with { State="Pending" });
        File.Delete(metadata);
        Reject<InvalidDataException>(()=>target.Plan(model), "interrupted install as active");
        Check(target.Rollback(model.Identity).State=="Restored" && !Directory.Exists(plan.Folder) &&
              target.Rollback(model.Identity).State=="Restored","pending recovery or repeated rollback");

        using (var held = File.Open(Path.Combine(history,"session.lock"),FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            Reject<IOException>(()=>target.Apply(model), "second concurrent install");
        target.Apply(model);
        string extra = Path.Combine(plan.Folder,"personal.txt");
        File.WriteAllText(extra,"keep");
        target.Rollback(model.Identity);
        Check(File.ReadAllText(extra)=="keep" && !File.Exists(photo),"unmanaged sidecar removed");
        Reject<InvalidDataException>(()=>target.Plan(model), "reuse of occupied folder");
    }

    static void Upgrades(string root)
    {
        Upgrade[] offers=[new("a","A","kane",["0000"],"Ready",""),new("b","B",null,["0010"],"Add",""),new("c","C",null,[],"Protected","")];
        Check(Install.SelectRoster(offers,null).Single().Source=="a","default batch stays stock-only");
        Check(Install.SelectRoster(offers,new HashSet<string>{"b"}).Single().Target==null,"new wrestler only");
        Check(Install.SelectRoster(offers,new HashSet<string>{"a","b"}).Length==2,"mixed selection");
        Reject<InvalidDataException>(()=>Install.SelectRoster(offers,new HashSet<string>{"a","c"}),"protected selection");
        var target = Portable(root);
        string first = Stock(root,"the_rock"), second = Stock(root,"kane");
        byte[] before = File.ReadAllBytes(first), other = File.ReadAllBytes(second);
        var a = Sample("the_rock","the_rock",true);
        var b = Sample("kane","kane",true);
        Reject<InvalidDataException>(()=>new Install(root).Plan(a),"synthetic metadata on normal target");
        foreach (var (original,replacement) in new[]{
            ("Stock fixture","edited"), ("WWF No Mercy","other game"), ("the_rock","unknown")})
        {
            File.WriteAllText(first,Encoding.UTF8.GetString(before).Replace(original,replacement));
            Reject<InvalidDataException>(()=>target.Plan(a),"altered stock metadata "+replacement);
        }
        var mismatched = System.Text.Json.Nodes.JsonNode.Parse(before)!;
        mismatched["id"]="kane";
        File.WriteAllText(first,mismatched.ToJsonString());
        Reject<InvalidDataException>(()=>target.Plan(a),"different ID and builtin");
        Reject<InvalidDataException>(()=>target.Plan(b),"second folder claiming the same donor");
        File.WriteAllBytes(first,before);
        string duplicate = Stock(root,"custom_alias");
        File.WriteAllBytes(duplicate,before);
        Reject<InvalidDataException>(()=>target.Plan(a),"duplicate stock identity");
        File.Delete(duplicate);
        string custom = Path.Combine(Path.GetDirectoryName(first)!,"custom.bin");
        File.WriteAllText(custom,"local");
        Reject<InvalidDataException>(()=>target.Plan(a), "upgrade of customized wrestler");
        Check(File.ReadAllText(custom)=="local","custom file changed");
        File.Delete(custom);
        Check(target.Apply(a).Action=="Upgrade" && target.Apply(b).Action=="Upgrade","stock upgrade");
        var receipt = target.Verify(a.Identity);
        var change = receipt.Files.Single(x=>x.Name=="wrestler.json");
        string history = Path.Combine(root,".NoMercyForge");
        string backup = Path.Combine(history,a.Identity,change.Before+".bak");
        Check(change.Before==Formats.Sha(before) && File.ReadAllBytes(backup).SequenceEqual(before),"stock backup");
        File.WriteAllText(backup,"damaged");
        Reject<InvalidDataException>(()=>target.Rollback(a.Identity), "damaged backup");
        Check(target.Verify(a.Identity).State=="Active","partial restore with a damaged backup");
        File.WriteAllBytes(backup,before);

        // A pending multi-wrestler receipt can be recovered without a source disc.
        string batch = Path.Combine(history,"matches.json");
        void RecordBatch(string state)
        {
            string[] ids=[a.Identity,b.Identity];
            var tokens=ids.ToDictionary(id=>id,id=>target.Verify(id).Token);
            Check(tokens.Values.All(t=>t!=Guid.Empty) && tokens.Values.Distinct().Count()==2,"receipt tokens");
            File.WriteAllBytes(batch,JsonSerializer.SerializeToUtf8Bytes(new {Build="synthetic",State=state,Ids=ids,Tokens=tokens}));
        }
        RecordBatch("Pending");
        File.WriteAllText(first,"changed by user");
        Reject<InvalidDataException>(()=>target.RestoreMatches(),"batch rollback despite conflict");
        Check(File.ReadAllText(first)=="changed by user" && target.Verify(b.Identity).State=="Active",
              "batch conflict failed to preserve both entries");
        File.WriteAllBytes(first,a.Files["wrestler.json"]);
        Check(target.RestoreMatches().SequenceEqual(new[]{"kane","the_rock"}) && target.RestoreMatches().Length==0,
              "batch restore order or idempotence");
        Check(File.ReadAllBytes(first).SequenceEqual(before) && File.ReadAllBytes(second).SequenceEqual(other) &&
              target.Rows().Count(r=>r.Stock)==2, "stock bytes were not restored");

        target.Apply(a);
        target.Apply(b);
        RecordBatch("Active");
        Guid oldToken=target.Verify(a.Identity).Token;
        target.Rollback(a.Identity);
        target.Apply(a);
        Guid newToken=target.Verify(a.Identity).Token;
        Check(newToken!=oldToken && target.RestoreMatches().SequenceEqual(new[]{b.Identity}) &&
              target.Verify(a.Identity).Token==newToken && target.Verify(a.Identity).State=="Active",
              "stale roster receipt rolled back a later standalone installation");
        target.Rollback(a.Identity);
        Check(File.ReadAllBytes(first).SequenceEqual(before),"individual reinstall failed to preserve the original");
    }
}
