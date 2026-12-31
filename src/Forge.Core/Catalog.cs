using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using static Forge.Core.Formats;

namespace Forge.Core;

public sealed record Entry(string Key,string Archive,string Group,string Id,long Offset,int Length,string Name,string Kind,string Variant){
    public bool Hctp{get;init;}
    public bool Pal{get;init;}
    public bool Fixes{get;init;}
    public string? ReplacementName=>Fixes && Kind=="Wrestler"?Family switch{"041"=>"Scott Hall","061"=>"Shane McMahon",_=>null}:null;
    public bool BikerFirst{get;init;}
    public bool MinistryLook{get;init;}
    public bool PreferredOutfit=>BikerFirst || !Hctp && (Id=="0322" || Fixes && Id=="0052");
    public string Family=>MinistryLook?"03":Id[..Math.Min(Id.Length,Hctp?2:3)];
}
public sealed record Asset(Entry Source,int Member,Scene Scene,List<Surface> Textures){
    public string[] OpaqueCorrections{get;init;}=[];
}
public sealed partial class Catalog
{
    public ExportEdits Edits {get;}=new();
    public IReadOnlyDictionary<string,Surface> TitleTextures {get;set;}=new Dictionary<string,Surface>();
    internal Asset? WorldTitleOverride {get;set;}
    public bool UseHdTitles {get;set;}
    const int Sector=2048;
    static readonly string[] Titles=["WWF Undisputed","World Heavyweight","Intercontinental","Hardcore","Tag Team","European"];
    readonly Dictionary<string,(string Path,long Offset,int Size)> archives=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,string> names=[];
    readonly Dictionary<string,(long Offset,int Size)> media=[];
    (string Path,long Offset,int Size)? moves,halo;
    readonly Lazy<StockRecords?> nearby;
    StockRecords? selected;
    internal StockRecords? Records=>selected??nearby.Value;
    public string? LogicRom=>Records?.PathUsed;
    public void UseLogicRom(string file)=>selected=new StockRecords(file);
    public bool TryGameRom(string folder){
        if(Records==null)selected=StockRecords.Discover(Path.Combine(folder,"roms"));
        return Records!=null;
    }
    internal SymMoveTable? MoveTable {get; private set;}
    public byte[] Media(string name){
        Require(Regex.IsMatch(name,@"\A(ADS/BGM[0-4]/BGM[0-9]{3}\.ADS|MOVIE/TT[0-3]/[0-9]{3}\.IPU)\z"),"Invalid SYM media path");
        if(media.TryGetValue(name,out var slice))return Read(Source,slice.Offset,slice.Size);
        if(Directory.Exists(Source)){
            var f=Path.Combine(Source,name);
            return Read(f,0,checked((int)new FileInfo(f).Length));
        }
        throw new FileNotFoundException("Missing disc media "+name);
    }
    readonly Dictionary<string,Entry> index=new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyCollection<Entry> Entries => index.Values;
    public string Build {get;private set;}="";
    public string Boot {get;private set;}="Extracted files";
    public bool Hctp{get;private set;}
    public bool Fixes=>Build=="c929cc0bccf79ff6b0bf132ca0ec4a478c0e75b62642bbe7a5345e43f157e0a3";
    public bool Pal{get;private set;}
    internal readonly System.Collections.Concurrent.ConcurrentDictionary<string,float> StandingRatios=new();
    public string ModelPrefix=>Hctp?"hcp_":Pal?"pal_":"sym_";
    public bool UltimateFree {get;}
    readonly Dictionary<string,Entry[]> outfitPicks=new();
    public Entry[] AvailableLooks(Entry e)=>Entries.Where(x=>x.Kind=="Wrestler" && x.Length>0 && x.Family==e.Family)
        .OrderByDescending(x=>x.BikerFirst).ThenByDescending(x=>UltimateFree && x.Family=="03" && x.Id=="0300").ThenByDescending(x=>x.MinistryLook).ThenBy(x=>x.Id,StringComparer.Ordinal).ToArray();
    public void PickLooks(Entry e,Entry[] picks){
        Require(UltimateFree && picks.Length is >=1 and <=4 && picks.Distinct().Count()==picks.Length &&
            picks.All(AvailableLooks(e).Contains),"Select one to four outfits from this wrestler.");
        outfitPicks[e.Family]=picks.ToArray();
    }
    internal Entry[]? PickedLooks(Entry e)=>outfitPicks.GetValueOrDefault(e.Family)?.ToArray();
    public const string UltimateGame="HCTP Ultimate Edition V1 Free";
    public string Game=>UltimateFree?UltimateGame:Hctp?"Here Comes the Pain":"Shut Your Mouth";
    public string Volume {get;private set;}="";
    public bool Reviewed {get;private set;}
    public string Source {get;}
    public IEnumerable<Entry> Roster=>Entries.Where(e=>e.Kind=="Wrestler" && (Hctp?e.Id.EndsWith("00",StringComparison.Ordinal):e.Id.EndsWith('0')) && e.Length>0);
    public Entry Find(string id)
    {
        if(stockLooks.TryGetValue(id,out var stock))return stock;
        if(index.TryGetValue(id,out var exact))return exact;
        var list=Entries.Where(e=>!e.MinistryLook && e.Id==id && e.Kind is "Wrestler" or "Belt" or "Accessory").ToArray();
        if(list.Length!=1)throw new InvalidDataException("Use an unambiguous archive/group/id key for "+id);
        return list[0];
    }
    static byte[] Read(string path,long offset,int count)
    {
        using var s=File.OpenRead(path);
        Require(count is >=0 and <=96*1024*1024 && offset>=0 && offset<=s.Length-count,"Out-of-bounds read");
        s.Position=offset;byte[] result=new byte[count];s.ReadExactly(result);return result;
    }
    void Disc()
    {
        var pvd=Read(Source,16*Sector,Sector);long size=new FileInfo(Source).Length;
        Require(pvd[0]==1 && Label(pvd,1,5)=="CD001" && U16(pvd,128)==Sector,"Expected a 2048-byte ISO 9660 image");
        Volume=Label(pvd,40,32);
        var visited=new HashSet<long>();var bounds=new List<(long Pos,long End)>();
        void Visit(byte[] data,int pos,string prefix,int depth){
            long offset=(long)I32(data,pos+2)*Sector;int n=I32(data,pos+10);
            Require(depth<=4 && n>=0 && offset>=0 && offset<=size-n,"ISO extent out of range");
            if((data[pos+25]&2)!=0){
                Require(n<=4194304 && visited.Add(offset),"Invalid ISO directory");
                byte[] d=Read(Source,offset,n);
                for(int p=0;p<n;){
                    int len=d[p];if(len==0){p+=Sector-p%Sector;continue;}
                    Require(len>=34 && p<=n-len && d[p+32]<=len-33,"Invalid ISO record");
                    if(d[p+33]>1){
                        string name=Label(d,p+33,d[p+32]).Split(';')[0];
                        Require(name.Length>0 && !name.Contains("..") && name.IndexOfAny(['/', '\\', ':'])<0,"Suspicious ISO path");
                        if((d[p+25]&2)==0 || name is "PAC" or "MOVIE" or "ADS" || prefix=="" && (name=="BGM" || Regex.IsMatch(name,@"^ED[0-9]?$")) || prefix=="ED/" && name.Length==2 || prefix=="ED1/" && name=="BGM" || prefix=="MOVIE/" && name.StartsWith("TT") || prefix=="ADS/" && name.StartsWith("BGM")) Visit(d,p,prefix+name+"/",depth+1);
                    }
                    p+=len;
                }
            }else if(Regex.IsMatch(prefix,@"^(?:ED1/)?BGM/BGM00[234]\.AFS/$") || Regex.IsMatch(prefix,@"^MOVIE/NMV00[012]\.AFS/$")){
                ReadAfs(offset,n,prefix.StartsWith("MOVIE/",StringComparison.Ordinal),prefix[^6]-'0');
            }else if(prefix.StartsWith("MOVIE/TT") || prefix.StartsWith("ADS/BGM")){
                media.Add(prefix.TrimEnd('/'),(offset,n));
            }else if(Regex.IsMatch(prefix,@"^(ED[0-9]?/([0-9]{2}/)?ED[0-9]{2}|PAC/EDIT)\.PAC/$")){
                if(n>=16384)editorPacks.Add(prefix[^9..^5],(offset,n));
            }else if(prefix=="SYSTEM.CNF/"){
                Require(n<8192,"Oversized SYSTEM.CNF");
                string cnf=Encoding.ASCII.GetString(Read(Source,offset,n));
                Hctp=cnf.Contains("SLUS_207.87") && cnf.Contains("NTSC");
                Pal=cnf.Contains("SLES_512.83") && cnf.Contains("PAL");
                Require(Hctp || Pal || cnf.Contains("SLUS_204.83") && cnf.Contains("NTSC"),"Unsupported boot ID or region");
                Boot=Hctp?"SLUS_207.87 • NTSC":Pal?"SLES_512.83 • PAL":"SLUS_204.83 • NTSC";
            }else if(prefix.StartsWith("PAC/") && prefix.EndsWith(".PAC/")){
                string arc=prefix[4..^5];
                if(arc is "CH" or "CH2" or "M" or "BG" or "MENU"){
                    archives.Add(arc,(Source,offset,n));bounds.Add((offset,offset+n));
                }else if(arc=="MOVES") moves=(Source,offset,n);
                else if(arc=="HALO")halo=(Source,offset,n);
            }
        }
        Visit(pvd,156,"",0);
        long end=0;
        foreach(var b in bounds.OrderBy(x=>x.Pos)){Require(b.Pos>=end,"Overlapping ISO archives");end=b.End;}
        Require(Boot.Contains("•") && archives.Count==5,"Incomplete or unsupported SYM disc");
    }
    public Catalog(string path,CancellationToken cancel=default)
    {
        Source=Path.GetFullPath(path);
        nearby=new(()=>StockRecords.Discover(Directory.Exists(Source)?Source:Path.GetDirectoryName(Source)!));
        if(Directory.Exists(Source)){
            var folder=Directory.Exists(Path.Combine(Source,"PAC"))?Path.Combine(Source,"PAC"):Source;
            foreach(string arc in new[]{"CH","CH2","M","BG","MENU"}){
                string file=Path.Combine(folder,arc+".PAC");
                if(File.Exists(file))archives.Add(arc,(file,0,checked((int)new FileInfo(file).Length)));
            }
            string movePath=Path.Combine(folder,"MOVES.PAC");
            if(File.Exists(movePath) && new FileInfo(movePath).Length is SymMoveTable.Size or SymMoveTable.PalSize or SymMoveTable.HctpSize)
                moves=(movePath,0,(int)new FileInfo(movePath).Length);
            var haloPath=Path.Combine(folder,"HALO.PAC");
            if(File.Exists(haloPath) && new FileInfo(haloPath).Length==SymMoveTable.HaloSize)
                halo=(haloPath,0,SymMoveTable.HaloSize);
            if(archives.Count==0){
                foreach(var f in Directory.EnumerateFiles(folder,"*.pac").Order(StringComparer.OrdinalIgnoreCase)){
                    if(Regex.IsMatch(Path.GetFileNameWithoutExtension(f),"^[0-9A-Fa-f]{4}$")) AddExport(f);
                }
            }
        }else if(Path.GetExtension(path).Equals(".iso",StringComparison.OrdinalIgnoreCase))Disc();
        else{
            string arc=Path.GetFileNameWithoutExtension(path).ToUpperInvariant();
            if(arc is "M" or "CH" or "CH2" or "BG" or "MENU")archives.Add(arc,(Source,0,checked((int)new FileInfo(Source).Length)));
            else AddExport(Source);
        }
        Require(archives.Count>0,"No supported SYM archives or numbered editor PACs");
        using var fingerprint=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int matched=0;
        foreach(string arc in archives.Keys.OrderBy(x=>x=="M"?0:1).ThenBy(x=>x,StringComparer.Ordinal)){
            cancel.ThrowIfCancellationRequested();
            var a=archives[arc];
            // Ultimate Edition V1 has an expanded CH2. Only accept it after checking the full archive fingerprint below.
            Require(a.Size is >0 and <=100663296 || (arc=="CH2" && a.Size==163569664),"Archive size outside SYM limits");
            using var file=File.OpenRead(a.Path);file.Position=a.Offset;
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buf=new byte[1<<20];
            for(int left=a.Size;left>0;){
                cancel.ThrowIfCancellationRequested();int length=Math.Min(left,buf.Length);
                file.ReadExactly(buf,0,length);digest.AppendData(buf,0,length);left-=length;
            }
            byte[] hash=digest.GetHashAndReset();
            fingerprint.AppendData(Encoding.UTF8.GetBytes(arc)); fingerprint.AppendData(hash);
            if(Convert.ToHexStringLower(hash)==(arc switch {
                "CH"=>"e089d18b8c7a9d316720c05d0f749736853d8522ed400207d8a434dd8d163398",
                "CH2"=>"f29ef84e30aef7397c40ec370d0521b74a944b98b140eec5f89cf152c5ff9104",
                "BG"=>"e3100948738c365f521a1982c9a14e7547f4668a8dfb7440da1bfb58b4ad8d6b",
                "M"=>"deb7a864992e891e3bb1153a3a62b2e500da90eb8030ef58ab943b5178938183",
                "MENU"=>"f950143354d939087d8a44d7167859173a342eaa9a48269b600a9682f325ac8e",
                _=>""}))matched++;

        }

        Build=Convert.ToHexStringLower(fingerprint.GetHashAndReset());
        UltimateFree=Build=="bfe4f2014ed258974e7b0bb419271407fd85599f3db1d41a01df5e24f16d1ff5";
        Require(UltimateFree || !archives.TryGetValue("CH2",out var ch2) || ch2.Size<=100663296,"Unknown expanded CH2 archive");
        Hctp=UltimateFree || Build=="729a0ede8dba6929e82989174a7a0f387c1e6e5b5d62d8342667a797a337cc34";
        Pal=Build=="030180b13b5950669d40e36815b3bc8bcb7092a752cee7bf18878c7a90a1527b";
        Reviewed=matched==5 || Hctp || Pal;
        foreach(var arc in archives.Keys.OrderBy(x=>x=="M"?0:1)){
            if(!arc.StartsWith("Export:") && !(Hctp && arc=="MENU"))Parse(arc,archives[arc]);
        }
        if(UltimateFree){
            // Keep the original legend profile independently selectable. The alias
            // uses the biker roster identity but retains 7210's own geometry and cues.
            var ministry=Find("7210") with {Key="Undertaker/Ministry/7210",MinistryLook=true,
                Name=Find("0340").Name,Variant="Ministry of Darkness · legend audio 169 / shared video 057"};
            index.Add(ministry.Key,ministry);
        }
        foreach(var e in Roster)if(e.ReplacementName is string label)Edits.Rename(e,label);
        if(!Reviewed && index.Keys.Any(k=>!k.StartsWith("Export:")) && matched!=archives.Count)
            throw new InvalidDataException("Unreviewed PAC build. Use a single exported nested PAC for inspection.");
        // Optional move names never change the five-archive fingerprint or indexed entries.
        if(Reviewed && moves is { } source && source.Size==(Hctp?SymMoveTable.HctpSize:Pal?SymMoveTable.PalSize:SymMoveTable.Size)){
            cancel.ThrowIfCancellationRequested();
            try{
                var archive=Read(source.Path,source.Offset,source.Size);
                if(Hctp){
                    byte[]? assignments=halo is {Size:SymMoveTable.HaloSize} h?
                        Read(h.Path,h.Offset+3258368,4096):null;
                    MoveTable=SymMoveTable.ParseHctp(archive,assignments);
                }else MoveTable=SymMoveTable.Parse(archive);
            }
            catch(IOException){ /* A missing optional catalog leaves the model usable. */ }
            catch(UnauthorizedAccessException){ /* No move names when the optional file cannot be opened. */ }
        }
    }
    void AddExport(string f){
        string id=Path.GetFileNameWithoutExtension(f);
        Require(Regex.IsMatch(id,@"^[a-zA-Z0-9_-]{1,60}$"),"Use a plain editor PAC file name");
        int length=checked((int)new FileInfo(f).Length);Require(length<=8388608,"Editor export exceeds size limit");
        var parts=Members(Read(f,0,length));string key="Export:"+id;
        archives.Add(key,(f,0,length));
        index.Add(key,new(key,key,"Export",id,0,length,id,"Export",parts.ContainsKey(200)?"Stage":"Unverified identity"));
    }
    void Parse(string arc,(string Path,long Offset,int Size) a){
        var b=Read(a.Path,a.Offset,16384);
        Require(b.AsSpan().StartsWith("DPAC"u8) && I32(b,12)==7,"Invalid SYM DPAC");
        int end=Sector+I32(b,4);
        Require(end>Sector && end<=b.Length && I32(b,8)==a.Size-b.Length-(arc=="BG" && !Pal && !Hctp?Sector:0),"Bad DPAC length");
        int last=16384;
        for(int p=Sector;p<end;){
            Require(p+8<=end,"Truncated group");
            string group=Label(b,p,4);int type=U16(b,p+4),block=U16(b,p+6);p+=8;
            bool num=(type&32768)!=0;int stop=p+4*(type&32767);
            Require(stop<=end && (num || (type&1)==0),"Truncated table");
            while(p<stop){
                string id=num?U16(b,p).ToString("X4"):Label(b,p,4);
                if(!num){block=U16(b,p+4);p+=4;}
                int bytes=U16(b,p+2)*256;int pos=b.Length+block*Sector;p+=4;
                block+=(bytes+2047)/2048;
                Require(pos>=last && pos<=a.Size-bytes,"Out-of-range or overlapping DPAC entries");
                last=pos+bytes;
                string key=$"{arc}/{group}/{id}",name=id,kind="Data",variant="";
                if(index.ContainsKey(key))key+="@"+pos.ToString("X");
                if(Hctp && group=="CHAR" && id=="ALL"){
                    var all=Read(a.Path,a.Offset+pos,bytes);
                    foreach(var (number,r) in Members(all)){
                        if(number>99)continue;
                        var rec=Expand(all[r]);
                        if(rec.Length<318)continue;
                        var title=Label(rec,278,40);
                        names[number.ToString("D2")]=title;
                        if(rec.Length>351)cues[number.ToString("D2")]=(rec[351],rec[350]);
                        string profileKey="M/CHAR/"+number.ToString("D4");
                        index.Add(profileKey,new(profileKey,arc,group,number.ToString("D4"),a.Offset+pos+r.Start.Value,r.End.Value-r.Start.Value,title,"Profile","HCTP"){Hctp=true});
                    }
                }else if(Hctp && group is "EMD" or "EMD2"){
                    name=names.GetValueOrDefault(id[..2],"Unassigned "+id[..2]);
                    kind=id.StartsWith("99")?"Data":id.EndsWith("0")?"Wrestler":"Accessory";
                    variant=kind=="Wrestler"?"HCTP attire "+id[2]:"HCTP layer "+id[3];
                    if(UltimateFree)variant=id switch{
                        "0340"=>"Undertaker · long-haired biker",
                        "0300"=>"Undertaker · bandana biker",
                        "8000"=>"Sting · black and white","8010"=>"Sting · Wolfpac",
                        "8020"=>"Sting · black and white shirt","8030"=>"Sting · red tights",
                        "8040"=>"Surfer Sting","8090"=>"Sting · alternate 90",_=>variant};
                    if(!UltimateFree && id=="6300")name="Unverified duplicate of The Rock";
                }else if(group=="CHAR" && bytes>=288){
                    name=Label(Read(a.Path,a.Offset+pos+248,40),0,40);
                    names[id]=name;kind="Profile";
                }else if(group is "EMD" or "EMD2"){
                    string profile="0"+id[..3];
                    name=names.GetValueOrDefault(profile,"Unidentified "+profile);
                    kind=bytes==0?"Empty":id[3]>='6'?"Accessory":"Wrestler";
                    variant=id switch{
                        "0322" or "0323"=>"Hollywood · black / nWo",
                        "0320" or "0321"=>"Hulkster · yellow bandana",
                        "0324" or "0325"=>"Hulkamania · red bandana",
                        "0326"=>"Red shirt / glasses / boa",
                        "0327" or "0328"=>"nWo shirt / glasses / boa",
                        _=>kind=="Accessory"?"Accessory candidate":"Outfit "+(1+(id[3]-'0')/2)};
                    if(id is "0029" or "0069" or "0219" or "0309" or "0659"){
                        kind="Wrestler";
                        variant=id switch {"0029"=>"White shirt and jeans","0069"=>"Black and gold",_=>"Referee shirt"};
                    }
                    if(id=="0990"){kind="Untextured";variant="Geometry only";name="Unassigned mesh";}
                    if(kind=="Wrestler" && id[3]!='9')variant+=(id[3]%2==0?"":" · lower detail");
                }else if(group=="STG"){kind=Hctp && id=="0054"?"Data":"Stage";
                    name=Stage.Label(id,Hctp,UltimateFree);}
                else if(group=="SOBJ"){
                    if(Hctp && TitleModels.PainName(id) is string hctpPlate){
                        name=hctpPlate;kind="Belt";variant=TitleModels.Flat(id)?"Flat prop":"Waist model";
                    }else if(!Hctp && TitleModels.Name(id,Fixes) is string plate){
                        name=plate;kind="Belt";variant=TitleModels.Flat(id)?"Flat prop":"Waist model";
                    }else if(!Hctp && id is "0167" or "0168"){
                        name=id=="0167"?"nWo strap":"Hulkster strap";kind="Prop";variant="Accessory belt";
                    }else if(!Hctp && int.TryParse(id,out int title) && title is >=172 and <=177){name=Titles[title-172];kind="Belt";}
                    else kind="Prop";
                }
                index.Add(key,new(key,arc,group,id,a.Offset+pos,bytes,name,kind,variant){Hctp=Hctp,Fixes=Fixes,Pal=Pal,BikerFirst=UltimateFree && id=="0340" && kind=="Wrestler"});
            }
        }
    }
    public byte[] Raw(Entry entry){
        Require(entry==Find(entry.Key) && entry.Length>0,"Empty or foreign entry");
        var a=archives[entry.Archive];
        return Read(a.Path,entry.Offset,entry.Length);
    }
    public byte[] Member(Entry entry,int member){
        var b=Raw(entry);return Expand(b[Members(b)[member]]);
    }
    public Asset Decode(Entry entry,int? member=null,bool baseTextures=false,bool looseBody=false){
        var data=Raw(entry);
        if(entry.Kind=="Untextured")return new(entry,0,SymMesh.Decode(data),[]);
        var parts=Members(data);
        int bank=entry.Group=="STG" && entry.Id=="0021"?0:parts.ContainsKey(200)?200:entry.Group=="SOBJ"||!parts.ContainsKey(2)?10:9;
        if(!parts.TryGetValue(bank,out Range range))throw new InvalidDataException("Texture bank missing");
        var textures=SymTexture.Decode(Expand(data[range]));
        int id=member??(bank==9?2:bank==10?0:parts.Keys.First(k=>k<200 && k!=bank));
        Require(parts.ContainsKey(id),"Missing mesh member");
        var mesh=Expand(data[parts[id]]);
        var scene=SymMesh.Decode(mesh,out var responses,UltimateFree && entry.Kind=="Wrestler"?entry.Id:null);
        // Bradshaw's alternate outfit references a mouth absent from its local table.
        // The two primary LODs both supply byte-identical copies.
        if(entry.Archive=="CH" && entry.Id is "0242" or "0243" &&
            scene.TextureNames.Contains("kuchi") && !textures.Any(t=>t.Name=="kuchi"))
            textures.Add(SymTexture.Decode(Member(Find("CH/EMD/0240"),9)).Single(t=>t.Name=="kuchi"));
        // Triple H 0029 (also PAL 0024 and 0025) references hhh13 but omits it from bank 9.
        // His 0022 and 0023 outfits carry byte-identical copies of that exact RTX3 map.
        if(!Hctp && (entry.Key=="CH/EMD/0029" || Pal && entry.Key is "CH/EMD/0024" or "CH/EMD/0025") && id==2 && scene.TextureNames.Contains("hhh13") &&
            !textures.Any(t=>string.Equals(t.Name,"hhh13",StringComparison.OrdinalIgnoreCase)))
            textures.Add(SymTexture.Decode(Member(Find("CH/EMD/0022"),9)).Single(t=>t.Name=="hhh13"));
        if((Pal || Hctp) && UseHdTitles && !baseTextures && entry.Kind=="Belt" && entry.Id!="0077"){
            for(int i=0;i<textures.Count;i++){
                var map=textures[i];
                var key=Hctp?PainTitles.Key(entry.Id,map.Width==2*map.Height):map.Name;
                if(TitleTextures.TryGetValue(key,out var hd))
                    textures[i]=TitleModels.SolidMaterial(hd with {Name=map.Name});
            }
        }
        Edits.Apply(entry,id,textures);
        if(!baseTextures && Reviewed && !Hctp && entry.Kind=="Accessory" && entry.Id is "0326" or "0327" or "0328")
            scene=SymMesh.BakeBoa(mesh,scene,textures);
        List<string> solid=[];
        if(entry.Kind=="Wrestler" || looseBody && entry.Kind=="Export"){
            foreach(int k in responses.Order()){
                string name=scene.TextureNames[k];
                var surface=textures.FirstOrDefault(t=>t.Name==name)??textures.FirstOrDefault(t=>string.Equals(t.Name,name,StringComparison.OrdinalIgnoreCase));
                if(surface!=null && SymTexture.ResolveBodyCoverage(surface))solid.Add(name);
            }
        }
        var asset=new Asset(entry,id,scene,textures){OpaqueCorrections=solid.ToArray()};
        if(stockLooks.ContainsKey(entry.Key) && !baseTextures)return StockClothes(asset);
        return UltimateFree && LongBikerHair && !entry.MinistryLook && entry.Kind=="Wrestler" && entry.Family=="03" && entry.Id!="0340" && member==null && !baseTextures
            ?BikerHair(asset):asset;
    }
}
