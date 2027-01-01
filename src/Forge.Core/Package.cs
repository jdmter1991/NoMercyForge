using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Numerics;
using static Forge.Core.Formats;

namespace Forge.Core;

public sealed record Package(string Identity, string Donor, string? Replace, Dictionary<string,byte[]> Files)
{
    internal sealed record FolderLook(string Model,string Name,string ShortName,int Height,byte[]? Entrance);
    internal Package? Ministry {get;init;}
    internal FolderLook[]? FolderLooks {get;init;}
    public string? SourceCategory {get;init;}

    // Distinct from both a stock replacement and a normal addition. Prefix
    // the source family so repeated names and legacy select-page IDs cannot
    // claim a stock box. Keep the donor only for inherited game behavior.
    public Package AsSourceEntry(Entry entry,string game)
    {
        Require(Replace==null && entry.Kind=="Wrestler" && entry.Family.All(char.IsAsciiDigit),
            "Create an independent wrestler before assigning a source category.");
        var profile=JsonNode.Parse(Files["wrestler.json"])!.AsObject();
        Require(!profile.ContainsKey("replaces") && !profile.ContainsKey("builtin"),"Invalid source-game entry.");
        bool ultimate=game==Catalog.UltimateGame;
        string id=(ultimate?"hctpu_":entry.Hctp?"hctp_":"sym_")+entry.Family+"_"+SafeId(entry.Name);
        id=id[..Math.Min(id.Length,63)].TrimEnd('_');
        profile["id"]=id;
        profile["group"]=ultimate?Catalog.UltimateGame:entry.Hctp?"HCTP 2003":"SHUT YOUR MOUTH";
        profile["source"]=new JsonObject{["game"]=game,["code"]=entry.Family};
        var files=new Dictionary<string,byte[]>(Files,Files.Comparer){
            ["wrestler.json"]=JsonSerializer.SerializeToUtf8Bytes(profile)
        };
        return this with{Identity=id,Files=files,SourceCategory=game};
    }

    public const string Hollywood="sym_hollywood_hogan_2002";
    public static bool IsHogan(Entry e)=>e.Hctp?e.Name is "Hulk Hogan" or "Hollywood Hulk Hogan":e.Family=="032";
    public static string SafeId(string name)=>Regex.Replace(name.ToLowerInvariant(),"[^a-z0-9]+","_").Trim('_');
    public static string NewId(Entry e)=>e.Hctp?"hcp_"+SafeId(e.Name)+"_2003":!e.Hctp && e.Id.StartsWith("032")?Hollywood:"sym_"+SafeId(e.Name)+"_2002";
    public static string Candidate(Entry e)=>!e.Hctp && e.Id.StartsWith("032")?"hollywood_hogan":SafeId(e.ReplacementName??e.Name) switch{
        "d_von"=>"d_von_dudley","billy"=>"mr_ass","the_big_valbowski"=>"val_venis","bubba_ray_dudley"=>"buh_buh_ray_dudley","scotty_2_hotty"=>"scotty_too_hotty",var id=>id};
    public static Entry[] Slots(Catalog c,Entry e){
        Require(e.Kind=="Wrestler","Select a wrestler to resolve outfit slots");
        if(c.Hctp){
            if(e.Key.StartsWith("Stock/",StringComparison.Ordinal))return c.StockLooks(Candidate(e));
            if(c.PickedLooks(e) is { } picks)return picks;
            var looks=c.AvailableLooks(e);
            if(c.UltimateFree && e.Family=="03")return looks.Where(x=>x.BikerFirst || x.Id=="0300" || x.MinistryLook).ToArray();
            if(c.UltimateFree && e.Family=="80")
                return looks.Where(x=>x.Id is "8000" or "8020" or "8040").ToArray();
            if(c.UltimateFree && looks.Any(x=>!x.Id.EndsWith("90",StringComparison.Ordinal)))
                looks=looks.Where(x=>!x.Id.EndsWith("90",StringComparison.Ordinal)).ToArray();
            Require(looks.Length>0,"Review HCTP attire slots");
            return looks.Take(4).ToArray();
        }
        // Select the full-detail look from paired meshes and the reviewed standalone suffix-9 outfits. Drop three byte-identical duplicates.
        var slots=c.Entries.Where(x=>x.Archive==e.Archive && x.Kind=="Wrestler" && x.Id[..3]==e.Id[..3] && (x.Id[3]%2==0 || x.Id[3]=='9') && x.Id is not ("0274" or "0294" or "0564"))
            .GroupBy(x=>x.Id).Select(g=>g.First()).OrderByDescending(x=>x.PreferredOutfit).ThenBy(x=>x.Id,StringComparer.Ordinal).ToArray();
        Require(slots.Length is >0 and <=4,"Unresolved full-detail costume slots");
        return slots;
    }
    // A shared override hides every costume except the first one.
    internal static bool UseEntranceOverride(int count)=>count==1;
    // Edge's coat has different arm landmarks and Jeff's cap intersects his hair.
    public static string? EntranceLayer(Entry body)=>body.Kind!="Wrestler" || body.Hctp?null:body.Id switch{
        // PAL moves these pieces. Match the same geometry and texture sets.
        "0002" or "0004" when body.Pal=>"0008","0030" when body.Pal=>"0037",
        "0150" when body.Pal=>"0157","0160" when body.Pal=>"0167",
        "0002" or "0004"=>"0007","0010"=>"0016","0030"=>"0036","0050"=>"0056",
        "0150"=>"0156","0160"=>"0166","0190"=>"0196","0270"=>"0276",
        "0300"=>"0306","0322"=>"0327","0320" or "0324"=>"0326","0340"=>"0346",
        "0350"=>"0356","0400"=>"0406","0480"=>"0486","0650"=>"0656","0660"=>"0666",
        _=>null
    };
    public static Asset? Entrance(Catalog c,Entry body){
        if(!c.Reviewed || c.Hctp || EntranceLayer(body) is not string layer)return null;
        return Unm.WithAccessories(c.Decode(body),c.Decode(c.Find(layer)));
    }
    public static int? Video(Catalog c,Entry e){
        if(c.Hctp)return c.EntranceCue(e,true);
        if(!c.Reviewed || c.Pal || e.Kind!="Wrestler" || !int.TryParse(e.Id[..3],out int n) || n>66)return null;
        byte[] record=c.Raw(c.Find("M/CHAR/0"+e.Id[..3]));
        Require(record.Length>320 && record[320]==n,"Unexpected video profile");
        if(e.Id=="0322")return 31; // Hollywood solo video. 0320 and 0324 use the Hulk Rules profile.
        int video=record[318];
        return video<120 && video!=64?video:null;
    }
    public static Package Create(Catalog c,Entry e,string? donor=null,string? replace=null,bool alternatives=true,float? pelvis=null,bool theme=true,bool video=true,CancellationToken cancel=default,string? belt=null,bool useSymSize=false,bool folderLooks=false,PlayStyle? inheritedStyle=null)
    {
        Require(c.Reviewed && e.Kind=="Wrestler" && e.Length>0,"Only verified disc wrestlers can target UNM");
        bool hogan=IsHogan(e);
        if(alternatives && c.UltimateFree && replace=="mick_foley" && e.Key=="CH/EMD/1800" && c.PickedLooks(e)==null)
            e=c.StockLooks(replace)[0];
        if(alternatives)e=Slots(c,e)[0];
        var id=NewId(e);
        string full=(c.Edits.Name(e) is {Length:>0} label?label:hogan?"Hollywood Hulk Hogan":e.Name).ToUpperInvariant();
        // HCTP slot 63 is a catalog warning, longer than the in-game
        // display field. Keep the warning in review and use a neutral label
        // until the user supplies a name.
        if(e.Hctp && e.Family=="63" && full.Length>20)full="UNVERIFIED 6300";
        string shortName=hogan?"HOGAN":full.Split(' ')[^1];
        if(shortName.Length>10)shortName=shortName[..10];
        donor??=replace??NewMoves.Suggest(e).Donor;
        Require(!hogan || !donor.Equals("kane",StringComparison.OrdinalIgnoreCase),
            "Hogan cannot inherit from Kane. Choose jim_ross for the Brisco and Patterson base.");
        Require(!hogan || replace!=null || donor==Unm.HoganBase,
            "The Hogan preset requires jim_ross, the Brisco and Patterson roster entry.");
        string person=Candidate(e);
        bool shared=folderLooks && replace!=null && SharedSlots.Host(person)==replace;
        Require(replace==null || replace==person || shared,"Upgrade target differs from the reviewed source identity");
        var fight=FightPlan.Review(c,e,donor,replace!=null,inheritedStyle);
        Require(!hogan || !fight.Options.SourceMoves || fight.Options.BootLegDrop!=true || fight.ChainActive,
            "Big Boot → Leg Drop requires your verified No Mercy USA Rev 1 ROM.");
        Require(fight.Options.Custom==null || fight.Packed!=null,
            "Custom CPU settings require a verified USA Rev 1 ROM and a stock No Mercy base.");
        var accessory=belt==null?null:c.Decode(c.Find("BG/SOBJ/"+belt));
        Require(accessory==null || accessory.Source.Kind=="Belt","Select a reviewed SYM championship belt");
        // The disc has one physical size record for all three stock Foley entries.
        var size=BodySize.Read(c,c.ProfileSource(e),replace,useSymSize);
        var files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        var models=new List<string>();
        Entry[] entries=alternatives?Slots(c,e):[e];
        Package? ministry=null;
        if(folderLooks && entries.Length>1 && entries.SingleOrDefault(x=>x.MinistryLook) is Entry dark){
            // A native family can switch audio as well as video. Keep the two profiles
            // together on the select screen, each with its own media and portrait.
            ministry=Create(c,dark,donor,null,false,pelvis,theme,video,cancel,belt,useSymSize,false,replace!=null?fight.Options:null);
            entries=entries.Where(x=>!x.MinistryLook).ToArray();
            e=entries[0];
        }
        foreach(var entry in entries){
            cancel.ThrowIfCancellationRequested();
            var asset=c.Decode(entry);
            var suffix=entry.Key.StartsWith("Stock/",StringComparison.Ordinal)?"_"+Candidate(entry)+"_"+entry.Key[^1]:"";
            var file=c.ModelPrefix+entry.Id+suffix+".w13w";
            byte[] binary=size.Encode(asset,pelvis);
            Weighted.Read(binary,entry);
            models.Add(file);files.Add(file,binary);
            if(models.Count==1){
                var headshot=Portraits.Render(asset,512);
                files.Add("photo.bin",Unm.Portrait(headshot));
                files.Add("photo.png",Png.Encode(headshot));
            }
        }
        // Triple H's stock appearance carries a water bottle even with a different walk.
        // Keep the combat donor for FightPlan, but inherit an empty-handed appearance.
        var appearance=replace==null && donor=="triple_h" && SharedStyle.Signature(e.ReplacementName??e.Name)!=null
            ? "the_rock" : donor;
        var meta=JsonNode.Parse(Unm.Metadata(id,full,shortName,appearance,models.ToArray()))!.AsObject();
        if(c.Hctp){meta["group"]=c.Game;meta["source"]=new JsonObject{["game"]=c.Game};}
        if(replace==null)meta["height"]=size.HeightCode;
        if(hogan && replace==null)meta["weight"]=175; // UNM stores pounds above 100.
        if(replace==null && e.Hctp && e.Family is "19" or "47")
            meta["weight"]=e.Family=="19"?176:185; // WWE billed weights minus 100 lb.
        bool single=UseEntranceOverride(entries.Length);
        Require(single || accessory==null,"Select one outfit to fit a 3D entrance belt. A shared belt would hide the other outfits.");
        Asset? entrance=single?Entrance(c,e):null;
        if(hogan && !c.Hctp && !c.Pal && e.Id=="0322"){
            var sub=c.Member(c.Find("MENU/MNCM/TIM2"),2);
            var portrait=SymTexture.Portrait(Expand(sub[Members(sub)[21]]));
            files["photo.bin"]=Unm.Portrait(portrait);
            files["photo.png"]=Png.Encode(portrait);
        }
        // UNM has one entrance model per folder. A belt belongs exclusively to
        // this separate file and never changes the match model or the portrait.
        if(accessory!=null)entrance=BeltExport.Fit(accessory,entrance??c.Decode(e));
        if(entrance!=null){
            files["entrance.w13w"]=size.Encode(entrance,pelvis);
            Weighted.Read(files["entrance.w13w"],e);
            meta["entrance_model"]="entrance.w13w";
        }
        if(fight.Options.SourceMoves && fight.Moves.Moves is string moves)
            files["moves.json"]=Encoding.UTF8.GetBytes(moves);
        if(fight.ChainActive)
            foreach(var (name,bytes) in c.Records!.ChainFiles)files.Add(name,(byte[])bytes.Clone());
        if(fight.Packed!=null)meta["moveset"]=Convert.ToHexString(fight.Packed);
        if(shared){
            // A linked profile always starts on its own first outfit, even if its
            // stock counterpart occupied a different Type. 500/501 are presets.
            meta["height"]=size.HeightCode;
            meta["weight"]=person switch{
                "ivory" or "debra" or "terri" or "jacqueline" or "mae_young" or "fabulous_moolah"=>500,
                "jim_ross" or "jerry_lawler" or "michael_cole" or "earl_hebner" or "howard_finkel" or "paul_bearer" or "pat_patterson" or "gerald_brisco"=>501,
                _=>null
            };
            if(meta["weight"]==null)meta.Remove("weight");
            id=SharedSlots.Member(person);
            meta["id"]=id;
            meta["class"]=person switch{
                "ivory" or "jacqueline" or "debra" or "terri" or "mae_young" or "fabulous_moolah"=>"woman",
                "earl_hebner"=>"referee","jim_ross" or "jerry_lawler" or "michael_cole" or "howard_finkel"=>"announcer",
                _=>"wrestler"};
            meta.Remove("group");meta.Remove("source");
            replace=null;
        }else if(replace!=null){
            meta["replaces"]=replace;meta["id"]=replace;
            meta.Remove("class"); // Inherit the stock roster tag from the game's numeric ID.
            meta.Remove("nick");meta.Remove("name");meta.Remove("short_name");meta.Remove("keep_relations");meta.Remove("group");meta.Remove("source");
        }
        c.Edits.ApplyName(e,meta);
        if(theme && Theme.Track(c,e) is int track)
            files.Add("theme.wav",c.Hctp?c.EntranceStream(track,false,cancel):Theme.Wav(c.Media(Theme.PathFor(track)),cancel));
        if(video && Video(c,e) is int clip)
            files.Add("titantron.m2v",c.Hctp?c.EntranceStream(clip,true,cancel):TitanTron.Convert(c.Media(FormattableString.Invariant($"MOVIE/TT{clip/30}/{clip:000}.IPU")),cancel));
        if(folderLooks && video && hogan && !c.Hctp && entries.Length>1 && files.TryGetValue("titantron.m2v",out var primary)){
            foreach(int number in new[]{31,32})
                files[$"clip{number}.m2v"]=Video(c,e)==number?primary:TitanTron.Convert(c.Media($"MOVIE/TT1/{number:000}.IPU"),cancel);
        }
        files.Add("wrestler.json",Encoding.UTF8.GetBytes(meta.ToJsonString(new JsonSerializerOptions{WriteIndented=true})));
        FolderLook[]? looks=null;
        if(folderLooks && !single && !c.Hctp && entries.Any(x=>EntranceLayer(x)!=null)){
            looks=entries.Select((entry,i)=>{
                cancel.ThrowIfCancellationRequested();
                byte[]? extra=Entrance(c,entry) is Asset gear?size.Encode(gear,pelvis):null;
                if(extra!=null)Weighted.Read(extra,entry);
                return new FolderLook(models[i],full,shortName,size.HeightCode,extra);
            }).ToArray();
        }
        return new(replace??id,donor,replace,files){FolderLooks=looks,Ministry=ministry};
    }
    public void Export(string path){
        Directory.CreateDirectory(path);
        foreach(var (file,bytes) in Files){
            var dest=Path.Combine(path,file);
            if(HoganChain.IsFile(file)){
                string moves=Path.Combine(path,"moves");
                var dir=new DirectoryInfo(moves);
                Require(dir.LinkTarget==null && (!dir.Exists || !dir.Attributes.HasFlag(FileAttributes.ReparsePoint)),
                    "Refusing a linked moves folder.");
                Directory.CreateDirectory(moves);
            }
            if(File.Exists(dest)){Require(File.ReadAllBytes(dest).AsSpan().SequenceEqual(bytes),"Output conflict. Use a new folder.");continue;}
            using var stream=new FileStream(dest,FileMode.CreateNew);stream.Write(bytes);
        }
    }
}

// Read the serialized payload independently, including the draw spans and normalized weights.
// The returned target scene is a bind-space preview, not a live game pose.
public static class Weighted
{
    public static Asset Read(byte[] data,Entry entry){
        using var r=new BinaryReader(new MemoryStream(data,false));
        int Count(int max,int min=1){int n=r.ReadInt32();Require(n>=min && n<=max,"W13W count out of range");return n;}
        float F(){var f=r.ReadSingle();Require(float.IsFinite(f),"Nonfinite W13W field");return f;}
        Vector3 V()=>new(F(),F(),F());
        Require(r.ReadUInt32()==0x57313357 && r.ReadInt32()==1,"Bad W13W version");
        float scale=F();Require(scale>0,"Bad model scale");
        List<Surface> maps=[];
        for(int i=0;i<2;++i){
            int w=Count(4096,i==0?1:0),h=Count(4096,i==0?1:0);int n=w*h*4;
            Require((w==0)==(h==0) && n<=r.BaseStream.Length-r.BaseStream.Position,"W13W texture exceeds payload");
            if(n!=0)maps.Add(new(i==0?"Body":"Cutout",w,h,r.ReadBytes(n)));
        }
        Joint[] joints=new Joint[Count(1024)];
        for(int i=0;i<joints.Length;++i){
            var name=Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
            int parent=Count(i-1,-1);Vector3 t=V()*new Vector3(scale,-scale,-scale);
            Require(V()==Vector3.Zero,"Expected baked joint axes in Forge output");
            var m=Matrix4x4.CreateTranslation(t);
            if(parent>=0)m*=joints[parent].Bind;
            Require(Matrix4x4.Invert(m,out var inv),"Invalid bind matrix");
            joints[i]=new(name,parent,m,inv);
        }
        var vertices=new Vertex[Count(1000000)];
        for(int i=0;i<vertices.Length;i++){
            Vector3 p=V(),normal=V();Vector2 uv=new(F(),F());
            var bones=new[]{r.ReadUInt16(),r.ReadUInt16(),r.ReadUInt16()};
            var weights=bones.Select(b=>new Influence(b,F())).ToArray();
            Require(weights.All(w=>w.Bone<joints.Length && w.Weight>=0)&&Math.Abs(weights.Sum(w=>w.Weight)-1)<0.0001,"Bad W13W weights");
            vertices[i]=new(p,normal,uv,Vector4.One,weights.Where(w=>w.Weight>0).ToArray());
        }
        var indices=new int[Count(3000000)];
        for(int i=0;i<indices.Length;i++)indices[i]=Count(vertices.Length-1,0);
        List<Triangle> triangles=[];int runs=Count(65535),last=0;
        for(int j=0;j<runs;j++){
            int tex=r.ReadByte();Require(tex<maps.Count && r.ReadByte() is 0 or 2,"Invalid draw state");
            int start=Count(indices.Length,0),n=Count(indices.Length);
            Require(start==last && start+n<=indices.Length && n%3==0,"Invalid draw span");
            for(int i=start;i<start+n;i+=3)triangles.Add(new(indices[i],indices[i+1],indices[i+2],tex,j));
            last=start+n;
        }
        Require(last==indices.Length && r.BaseStream.Position==data.Length,"Unconsumed W13W data");
        return new(entry,0,new(entry.Name,joints,maps.Select(t=>t.Name).ToArray(),vertices,triangles.ToArray()),maps);
    }
}
