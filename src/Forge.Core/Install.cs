using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static Forge.Core.Formats;

[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Forge.Tests")]
namespace Forge.Core;

public record TargetRow(string Id,string Folder,bool Stock)
{
    internal string[] OtherClaims {get;init;}=[];
    internal string? MetadataHash {get;init;}
    internal bool Claims(string id)=>Id==id || OtherClaims.Contains(id);
}
public record MatchRow(string Key,string Name,string[] Outfits,string? Target,string Recommendation,string Reason);
public record InstallPlan(string Identity,string Folder,string Action,string Donor,string[] Files,long Bytes);
public record Change(string Name,string? Before,string After){ public string? Previous{get;init;} }
public record Transaction(string Identity,string Relative,string State,Change[] Files)
{
    // Empty only on receipts made before the roster feature.
    public Guid Token {get;init;}
    public bool BatchAddition {get;init;}
    public Champion? Title {get;init;}
    public bool? SharedEntrance{get;init;}
}

public sealed partial class Install
{
    readonly string root,roster,history;
    // Fingerprint of the stock "about" field on all 64 built-in folders from this target build.
    const string DefaultAboutSha="cb7648684d8b828e1ac69b98899270cb4f177eb75b202ae2e59e385f71301c79";
    readonly string stockAboutSha;
    public Install(string root):this(root,DefaultAboutSha){}
    internal Install(string root,string stockAboutSha)
    {
        this.stockAboutSha=stockAboutSha;
        this.root=Path.GetFullPath(root);
        roster=Path.Combine(this.root,"wrestlers");
        history=Path.Combine(this.root,".NoMercyForge");
        Require(Directory.Exists(roster) && File.Exists(Path.Combine(this.root,"portable.txt")) &&
            File.Exists(Path.Combine(this.root,"Ultimate No Mercy.exe")),"Choose the portable Ultimate No Mercy folder after first import");
        Guard(roster);Guard(history);
    }
    void Guard(string path){
        string full=Path.GetFullPath(path);
        Require(full.StartsWith(Path.TrimEndingDirectorySeparator(root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Path escapes game");
        while(!full.Equals(Path.TrimEndingDirectorySeparator(root),StringComparison.OrdinalIgnoreCase)){
            var node=new FileInfo(full);
            Require((!node.Exists && !Directory.Exists(full) || !node.Attributes.HasFlag(FileAttributes.ReparsePoint)) && node.LinkTarget==null,"Refusing linked path");
            full=Path.GetDirectoryName(full)!;
        }
    }
    FileStream Lock(){
        foreach(var p in Process.GetProcessesByName("Ultimate No Mercy"))using(p){if(!p.HasExited && string.Equals(p.MainModule?.FileName,Path.Combine(root,"Ultimate No Mercy.exe"),StringComparison.OrdinalIgnoreCase))throw new IOException("Close Ultimate No Mercy before installing or restoring.");}
        Directory.CreateDirectory(history);
        string file=Path.Combine(history,"session.lock");Guard(file);
        return new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    }
    static string Key(string id){
        Require(Regex.IsMatch(id,@"\A[a-z][a-z0-9_]{0,62}\z"),"Invalid identity");return id;
    }
    string Home(string id){
        var dir=Path.Combine(history,Key(id));Guard(dir);return dir;
    }
    string Journal(string id){string p=Path.Combine(Home(id),"install.json");Guard(p);return p;}
    public Transaction? History(string id){
        string path=Journal(id);
        if(!File.Exists(path))return null;
        Require(new FileInfo(path).Length<65536,"Invalid history");
        var tx=JsonSerializer.Deserialize<Transaction>(File.ReadAllText(path))??throw new InvalidDataException("Invalid installation history");
        Require(tx.State is "Active" or "Pending" or "Restoring" or "Restored" && tx.Files is {Length:>0} &&
            tx.Files.Count(f=>f.Name=="wrestler.json")==1 && tx.Files.Select(f=>f.Name).Distinct().Count()==tx.Files.Length,
            "Incomplete installation history");
        Require(tx.Identity==id && !Path.IsPathRooted(tx.Relative) && tx.Relative.Split('/','\\').All(p=>p is not "." and not ".." and not "" && p.IndexOfAny(Path.GetInvalidFileNameChars())<0),"Invalid transaction path");
        foreach(var item in tx.Files)Require(HoganChain.IsFile(item.Name) || Regex.IsMatch(item.Name,@"\A(wrestler\.json|photo\.bin|moves\.json|theme\.wav|titantron\.mp4|titantron\.m2v|(?:sym|hcp|pal)_\d{4}\.w13w|entrance\.w13w)\z"),"Invalid history filename");
        Guard(Path.Combine(roster,tx.Relative));
        return tx;
    }
    void Record(Transaction tx){
        string file=Journal(tx.Identity),temp=file+"."+Guid.NewGuid().ToString("N");
        using(var s=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){JsonSerializer.Serialize(s,tx);s.Flush(true);}
        File.Move(temp,file,true);
    }
    // Frozen IDs from the reviewed stock_roster.json. An arbitrary "builtin" string
    // in some other game's folder must never authorize a stock replacement.
    static readonly HashSet<string> Builtins=new(StringComparer.Ordinal){
        "al_snow","albert","andre_the_giant","big_boss_man","bradshaw","british_bulldog",
        "buh_buh_ray_dudley","bull_buchanan","cactus_jack","chris_benoit","chris_jericho",
        "christian","chyna","crash","d_von_dudley","dean_malenko","dlo_brown","earl_hebner",
        "eddie_guerrero","edge","essa_rios","faarooq","godfather","grand_master_sexay",
        "hardcore_holly","ho","ivory","jeff_hardy","jim_ross","kane","ken_shamrock",
        "kurt_angle","linda_mcmahon","lita","mae_young","mankind","mark_henry","matt_hardy",
        "mick_foley","mr_ass","perry_saturn","rikishi","road_dogg","scotty_too_hotty",
        "shane_mcmahon","shawn_michaels","stephanie_mcmahon","steve_austin","steve_blackman",
        "steven_richards","taka_michinoku","tazz","terri","test","the_kat","the_rock",
        "tori","triple_h","trish_stratus","undertaker","val_venis","vince_mcmahon","viscera","x_pac"
    };
    bool StockMetadata(JsonObject j,string id)=>
        Builtins.Contains(id) && j.Count==4 && j["id"]?.ToString()==id && j["builtin"]?.ToString()==id &&
        j["source"] is JsonObject {Count:2} src && src["game"]?.ToString()=="WWF No Mercy" &&
        src["made_by"]?.ToString()=="the game's first start: a built-in Superstar's own folder" &&
        j["about"] is JsonValue about && about.TryGetValue<string>(out string? text) &&
        Sha(Encoding.UTF8.GetBytes(text))==stockAboutSha;

    static string CleanId(string id){
        string key=Regex.Replace(id.ToLowerInvariant(),@"[^a-z0-9~\u0080-\uffff]+","_").Trim('_');
        return key.Length==0?"wrestler":key;
    }
    TargetRow Owner(string file){
        Guard(file);
        Require(new FileInfo(file).Length<=2097152,"Unexpected metadata size");
        string folder=Path.GetDirectoryName(file)!;
        byte[] bytes=File.ReadAllBytes(file);
        JsonObject j;
        try{
            j=JsonNode.Parse(bytes) as JsonObject??throw new InvalidDataException("Expected wrestler metadata in "+file);
        }catch(JsonException ex){throw new InvalidDataException("Invalid wrestler metadata in "+file,ex);}
        // A custom replacement can occupy both its own string ID and a built-in slot.
        // Count every claim when testing uniqueness, even if the primary IDs differ.
        string? explicitId=j["id"]?.ToString();
        if(string.IsNullOrEmpty(explicitId) || Regex.IsMatch(explicitId,@"^(?:0[xX][0-9a-fA-F]+|[0-9]+)$"))
            explicitId=Path.GetFileName(folder);
        var ids=new[]{j["replaces"]?.ToString(),j["builtin"]?.ToString(),j["string_id"]?.ToString(),explicitId}
            .OfType<string>().Where(x=>x.Length!=0).Select(CleanId).Distinct().ToArray();
        return new(ids[0],folder,StockMetadata(j,ids[0])){OtherClaims=ids[1..],MetadataHash=Sha(bytes)};
    }
    public List<TargetRow> Rows(){
        var rows=new List<TargetRow>();
        var options=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false};
        foreach(string file in Directory.EnumerateFiles(roster,"wrestler.json",options)){
            string folder=Path.GetDirectoryName(file)!;
            if(Path.GetRelativePath(roster,folder).Split(Path.DirectorySeparatorChar).Any(p=>p.StartsWith('_') || p.StartsWith('.')))continue;
            rows.Add(Owner(file));
        }
        return rows;
    }
    static bool Untouched(TargetRow row,string id)=>row.Id==id && row.Stock && Directory.GetFileSystemEntries(row.Folder).Length==1;
    bool IsDonor(TargetRow row,string id){
        if(row.Id!=id || !Builtins.Contains(id))return false;
        if(row.Stock)return true;
        var tx=History(id);
        return tx is {State:"Active"} && tx.Relative==Path.GetRelativePath(roster,row.Folder) &&
            tx.Files.Any(f=>f.Name=="wrestler.json" && f.Before!=null && f.After==row.MetadataHash);
    }
    public string[] Donors(){
        var rows=Rows();
        return rows.Where(r=>IsDonor(r,r.Id) && rows.Count(o=>o.Claims(r.Id))==1)
            .Select(r=>r.Id).Order(StringComparer.Ordinal).ToArray();
    }
    public IEnumerable<MatchRow> Map(Catalog c)=>Map(c,Rows());
    public static string[] StockIds=>["al_snow","albert","andre_the_giant","big_boss_man","bradshaw","british_bulldog","buh_buh_ray_dudley","bull_buchanan","cactus_jack","chris_benoit","chris_jericho","christian","chyna","crash","d_von_dudley","dean_malenko","dlo_brown","earl_hebner","eddie_guerrero","edge","essa_rios","faarooq","godfather","grand_master_sexay","hardcore_holly","ho","ivory","jeff_hardy","jim_ross","kane","ken_shamrock","kurt_angle","linda_mcmahon","lita","mae_young","mankind","mark_henry","matt_hardy","mick_foley","mr_ass","perry_saturn","rikishi","road_dogg","scotty_too_hotty","shane_mcmahon","shawn_michaels","stephanie_mcmahon","steve_austin","steve_blackman","steven_richards","taka_michinoku","tazz","terri","test","the_kat","the_rock","tori","triple_h","trish_stratus","undertaker","val_venis","vince_mcmahon","viscera","x_pac"];
    public static Upgrade[] StockMatches(Catalog c){
        Require(c.Reviewed,"Load a reviewed source for folder export.");
        var matches=Map(c,[],true).ToArray();
        return matches.Select(m=>{
            var slots=m.Outfits.Select(o=>c.Find(o).Id).ToArray();
            if(m.Target==null && m.Recommendation=="Add" && SharedSlots.Host(Package.Candidate(c.Find(m.Key))) is string host)
                return new Upgrade(m.Key,m.Name,host,slots,"Ready",SharedSlots.Label(Package.Candidate(c.Find(m.Key))));
            if(m.Target==null){
                var entry=c.Find(m.Key);
                return m.Recommendation=="Add" && matches.Count(x=>Package.NewId(c.Find(x.Key))==Package.NewId(entry))==1
                    ?new Upgrade(m.Key,m.Name,null,slots,"Add","New wrestler")
                    :new Upgrade(m.Key,m.Name,null,slots,"Review",m.Reason);
            }
            bool unique=matches.Count(r=>r.Target==m.Target)==1;
            return new Upgrade(m.Key,c.Find(m.Key).ReplacementName??m.Name,m.Target,slots,unique?"Ready":"Review",unique?"Stock No Mercy folder":"Ambiguous identity");
        }).OrderBy(x=>x.Status=="Ready"?0:1).ThenBy(x=>x.Name,StringComparer.Ordinal).ToArray();
    }
    static IEnumerable<MatchRow> Map(Catalog c,List<TargetRow> rows,bool stockOnly=false){
        foreach(var group in c.Roster.GroupBy(e=>e.Family)){
            Entry e=group.Key=="032"?c.Find("0322"):group.First();
            var options=Package.Slots(c,e).Select(i=>i.Key).ToArray();
            string target=Package.Candidate(e);
            int owners=stockOnly?(Unm.StockHeightCode(target)!=null?1:0):rows.Count(r=>r.Claims(target));
            string? mismatch=c.Hctp?(group.Key is "63" or "90" or "91" or "92" or "94" or "95" or "96"?"Review duplicate or non-roster model":null):group.Key switch{
                "022"=>"WSM shares its model and textures with the Randy Orton profile.",
                "041" when !c.Fixes && !c.Pal=>"The Molly Holly profile contains a different nWo body.",
                "049"=>"The Jazz profile shares a model and textures with Debra.",
                "050"=>"Review the Michael Cole model before adding this profile.",
                "091" or "092"=>"Single-color placeholder body on this disc.",
                _=>null
            };
            bool repeatedRegal=!c.Hctp && !c.Pal && group.Key=="017" && group.All(x=>x.Id=="0170");
            bool ambiguous=mismatch!=null || (group.Count()!=1 && !repeatedRegal) || owners>1 || (e.Name.Length<4 && e.Name!="DDP") || !c.Hctp && e.Id.StartsWith("09") || e.Name.StartsWith("Unidentified");
            bool clean=owners==1 && (stockOnly || Untouched(rows.Single(r=>r.Claims(target)),target));
            string why=mismatch??(owners>1?"Multiple folders claim this ID":ambiguous?"Duplicate or unverified identity":owners==0?"No active matching folder":
                !clean?"Existing custom identity or files":target==Package.SafeId(e.Name)?"Same normalized name. Review persona and outfit.":"Alias. Review before changing.");
            yield return new(e.Key,e.Name,options,owners==1 && !ambiguous?target:null,
                ambiguous?"Review":owners==0?"Add":clean?"Upgrade":"Review",why);
        }
    }
    static string Hash(string file){
        using var s=File.OpenRead(file);return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(s));
    }
    string? Current(string file){Guard(file);return File.Exists(file)?Hash(file):null;}
    public InstallPlan Plan(Package p){
        Key(p.Identity);Key(p.Donor);
        var tx=History(p.Identity);
        if(tx!=null && tx.State!="Restored"){
            Require(tx.State=="Active","Interrupted install. Roll back before proceeding.");
            Verify(p.Identity);
            Require(tx.Files.All(x=>p.Files.TryGetValue(x.Name,out var bytes) && Sha(bytes)==x.After) && p.Files.Count==tx.Files.Length,"Different version installed. Roll back first.");
            return new(p.Identity,Path.Combine(roster,tx.Relative),"Unchanged",p.Donor,[],0);
        }
        var rows=Rows();
        var donors=rows.Where(r=>r.Claims(p.Donor)).ToArray();
        Require(donors.Length==1 && IsDonor(donors[0],p.Donor),"Donor must be one installed built-in wrestler");
        var same=rows.Where(r=>r.Claims(p.Identity)).ToArray();
        string folder;
        if(p.Replace==null){
            Require(same.Length==0,"Identity is already present outside Forge");
            Require(rows.Count<7*255,"Conservative roster capacity reached");
            folder=Path.Combine(roster,p.Identity.StartsWith("hcp_")?"Here Comes the Pain":"Shut Your Mouth",p.Identity);
            Require(!Directory.Exists(folder),"Existing folder is not managed by Forge");
        }else{
            Require(p.Replace==p.Donor && p.Identity==p.Replace && same.Length==1 && same[0].Stock,"Upgrade requires one stock folder and unchanged donor");
            folder=same[0].Folder;
            Require(Untouched(same[0],p.Identity),"This wrestler has custom files or changes. Upgrade blocked to preserve them.");
        }
        Guard(folder);
        return new(p.Identity,folder,p.Replace==null?"Add":"Upgrade",p.Donor,p.Files.Keys.ToArray(),p.Files.Values.Sum(d=>(long)d.Length));
    }
    public InstallPlan Apply(Package p){
        using var held=Lock();
        return Activate(p);
    }
    InstallPlan Activate(Package p,Guid? token=null){
        var plan=Plan(p);if(plan.Action=="Unchanged")return plan;
        Require(new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace>plan.Bytes*2+1048576,"Insufficient free space");
        string dir=Home(p.Identity);Directory.CreateDirectory(dir);
        Require(p.Files.ContainsKey("wrestler.json"),"Missing wrestler metadata");
        var tx=new Transaction(p.Identity,Path.GetRelativePath(roster,plan.Folder),"Pending",
            p.Files.OrderBy(f=>f.Key=="wrestler.json").Select(f=>new Change(f.Key,Current(Path.Combine(plan.Folder,f.Key)),Sha(f.Value))).ToArray())
            {Token=token??Guid.NewGuid(),BatchAddition=token.HasValue && p.Replace==null,SharedEntrance=p.Files.ContainsKey("entrance.w13w")};
        foreach(var item in tx.Files){
            Require(HoganChain.IsFile(item.Name) || Regex.IsMatch(item.Name,@"\A(wrestler\.json|photo\.bin|moves\.json|theme\.wav|titantron\.mp4|titantron\.m2v|(?:sym|hcp|pal)_\d{4}\.w13w|entrance\.w13w)\z"),"Invalid filename");
            string path=Path.Combine(plan.Folder,item.Name);
            if(item.Before!=null){
                Require(p.Replace!=null && item.Name=="wrestler.json","Unmanaged file collision");
                string backup=Path.Combine(dir,item.Before+".bak");Guard(backup);
                if(!File.Exists(backup))File.Copy(path,backup);
                Require(Hash(backup)==item.Before,"Backup validation failed");
            }
        }
        string temp=Path.Combine(dir,Guid.NewGuid().ToString("N"));p.Export(temp);
        foreach(var item in tx.Files)Require(Hash(Path.Combine(temp,item.Name))==item.After,"Staging check failed");
        if(p.Replace!=null){
            var current=Owner(Path.Combine(plan.Folder,"wrestler.json"));
            Require(Untouched(current,p.Identity) && current.MetadataHash==tx.Files.Single(f=>f.Name=="wrestler.json").Before,
                "Stock folder changed during staging");
        }
        Record(tx);
        try{
            Directory.CreateDirectory(plan.Folder);
            if(tx.Files.Any(x=>HoganChain.IsFile(x.Name))){
                string moves=Path.Combine(plan.Folder,"moves");
                Guard(moves);Directory.CreateDirectory(moves);
            }
            foreach(var item in tx.Files){
                string dest=Path.Combine(plan.Folder,item.Name);
                Require(Current(dest)==item.Before,"Concurrent edit detected");
                File.Move(Path.Combine(temp,item.Name),dest,item.Before!=null);
            }
            Verify(p.Identity);Record(tx with{State="Active"});
            if(Directory.Exists(Path.Combine(temp,"moves")))Directory.Delete(Path.Combine(temp,"moves"));
            Directory.Delete(temp);return plan;
        }catch{Restore(tx);throw;}
    }
    public Transaction Verify(string id){
        var tx=History(id)??throw new InvalidDataException("No installation record for this identity");
        foreach(var f in tx.Files)Require(Current(Path.Combine(roster,tx.Relative,f.Name))==(tx.State=="Restored"?f.Before:f.After),"Missing, renamed or edited file "+f.Name);
        return tx;
    }
    public Transaction Rollback(string id){
        using var held=Lock();var tx=History(id)??throw new InvalidDataException("Nothing to restore");
        return tx.State=="Restored"?Verify(id):Restore(tx);
    }
    static bool Owned(Transaction tx,Change f,string? hash)=>hash==f.After ||
        (tx.State is "Pending" or "Restoring" && f.Name is "wrestler.json" or "entrance.w13w" && hash!=null && hash==f.Previous);
    void CheckRestore(Transaction tx){
        string dir=Home(tx.Identity),folder=Path.Combine(roster,tx.Relative);
        foreach(var f in tx.Files){
            string? hash=Current(Path.Combine(folder,f.Name));
            Require(Owned(tx,f,hash) || hash==f.Before,"Later edit preserved. Resolve conflict in "+f.Name);
            if(f.Before!=null){
                Require(Regex.IsMatch(f.Before,"^[0-9a-f]{64}$") && Current(Path.Combine(dir,f.Before+".bak"))==f.Before,"Original backup unavailable");
            }
        }
    }
    Transaction Restore(Transaction tx){
        CheckRestore(tx);
        string dir=Home(tx.Identity),folder=Path.Combine(roster,tx.Relative);
        Record(tx with{State="Restoring"});
        foreach(var f in tx.Files.Reverse()){
            string dest=Path.Combine(folder,f.Name);
            if(Current(dest)==f.Before)continue;
            Require(Owned(tx,f,Current(dest)),"Concurrent edit detected");
            if(f.Before==null)File.Delete(dest);
            else{
                string temp=Path.Combine(dir,Guid.NewGuid().ToString("N"));
                File.Copy(Path.Combine(dir,f.Before+".bak"),temp);File.Move(temp,dest,true);
            }
        }
        if(tx.Files.Any(x=>HoganChain.IsFile(x.Name)) && tx.Files.All(f=>f.Before==null)){
            string moves=Path.Combine(folder,"moves");Guard(moves);
            if(Directory.Exists(moves) && !Directory.EnumerateFileSystemEntries(moves).Any())Directory.Delete(moves);
        }
        if(tx.Files.All(f=>f.Before==null) && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
        Record(tx with{State="Restored"});return Verify(tx.Identity);
    }
}
