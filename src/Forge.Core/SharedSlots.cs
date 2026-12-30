using System.Text.Json;
namespace Forge.Core;

// Stock Types are one-based in families.json. A family retains the first
// listed wrestler's selection box even when that first Type is hidden.
public static class SharedSlots
{
    static readonly Dictionary<string,string[]> Hosts=new(){
        ["jim_ross"]=["jim_ross","jerry_lawler","pat_patterson","gerald_brisco"],
        ["earl_hebner"]=["earl_hebner","howard_finkel","paul_bearer","michael_cole"],
        ["terri"]=["terri","debra","terri","debra"],
        ["ivory"]=["ivory","jacqueline","ivory","jacqueline"],
        ["mae_young"]=["mae_young","fabulous_moolah","mae_young","fabulous_moolah"],
        ["taka_michinoku"]=["taka_michinoku","funaki","taka_michinoku","funaki"],
        ["godfather"]=["godfather","the_goodfather","godfather","the_goodfather"]
    };
    public static string? Host(string person)=>Hosts.FirstOrDefault(x=>x.Value.Contains(person)).Key;
    public static bool HasStyle(Entry entry)=>SharedStyle.For(entry)!=null;
    public static string Label(string person){
        if(Host(person) is not string host)return person;
        return host+" · Type "+string.Join("/",Enumerable.Range(1,4).Where(i=>Hosts[host][i-1]==person));
    }
    internal static string Member(string person)=>"forge_type_"+person;
    // The client uses the first visible member for page lookup. Keep the
    // vanilla ID immediately after it so removing Forge restores the box.
    internal static string PageLayout(string original,IEnumerable<string> members){
        var ids=members.ToHashSet();
        var tree=System.Text.Json.Nodes.JsonNode.Parse(original)!;
        bool changed=false;
        foreach(var page in tree["pages"]!.AsArray()){
            if(page?["wrestlers"] is not System.Text.Json.Nodes.JsonArray rows)continue;
            for(int i=rows.Count-1;i>=0;i--){
                if(rows[i] is not System.Text.Json.Nodes.JsonValue row || !row.TryGetValue<string>(out var name))continue;
                var entry=name==BenoitSelection.Id?BenoitSelection.Box:Hosts.ContainsKey(name)?Member(name):null;
                if(entry==null || !ids.Contains(entry) || rows.Any(x=>x?.ToString()==entry))continue;
                rows.Insert(i,entry);
                changed=true;
            }
        }
        return changed?tree.ToJsonString(new JsonSerializerOptions{WriteIndented=true}):original;
    }
    internal const string MinistrySuffix="_forge_ministry";
    public static byte[] Families(IEnumerable<SmoothEntry> roster,IEnumerable<string> hidden,bool goodfatherFirst=false){
        var rows=roster.ToDictionary(x=>x.Id);
        var hide=hidden.Select(wrestler=>(object)new{wrestler}).ToList();
        var families=new List<object>();
        foreach(var (host,types) in Hosts){
            if(!types.Any(p=>rows.ContainsKey(Member(p))))continue;
            if(rows.ContainsKey(host))throw new InvalidDataException($"Re-export {host} with its shared Types before adding another member.");
            var variants=new List<object>();
            for(int i=0;i<4;i++){
                string person=types[i];
                if(!rows.TryGetValue(Member(person),out var hd)){
                    variants.Add(new{wrestler=host,variant=i+1});
                    continue;
                }
                // The hidden first entry anchors the family to the vanilla box.
                if(i==0)variants.Add(new{wrestler=host,variant=1});
                hide.Add(new{wrestler=host,variant=i+1});
                int n=types.Take(i).Count(x=>x==person);
                variants.Add(new{wrestler=hd.Id,variant=n+1});
            }
            foreach(string person in types.Distinct())
                if(rows.TryGetValue(Member(person),out var hd))
                    for(int n=types.Count(x=>x==person)+1;n<=hd.Outfits.Length;n++)
                        variants.Add(new{wrestler=hd.Id,variant=n});
            families.Add(new{id="forge_"+host,unlisted="off",variants});
        }
        if(goodfatherFirst && !rows.ContainsKey("godfather") && !Hosts["godfather"].Any(x=>rows.ContainsKey(Member(x))))
            families.Add(new{id="forge_rtc_goodfather",unlisted="off",variants=new[]{2,1,4,3}.Select(variant=>new{wrestler="godfather",variant})});
        bool linkedStock=false;
        foreach(var dark in rows.Values.Where(x=>x.Id.EndsWith(MinistrySuffix,StringComparison.Ordinal))){
            string parent=dark.Id[..^MinistrySuffix.Length];
            if(!rows.TryGetValue(parent,out var biker))continue;
            var variants=new List<object>();
            for(int i=1;i<=biker.Outfits.Length;i++)variants.Add(new{wrestler=parent,variant=i});
            int after=biker.Outfits.TakeWhile(id=>id is "0340" or "0300").Count();
            variants.Insert(Math.Max(1,after),new{wrestler=dark.Id,variant=1});
            if(parent=="undertaker"){
                linkedStock=true;
                for(int i=1;i<=4;i++)variants.Add(new{wrestler="undertaker_1999",variant=i});
            }
            families.Add(new{id=parent,unlisted="off",variants});
        }
        if(families.Count==0)return JsonSerializer.SerializeToUtf8Bytes(new{hidden=hide});
        // Supplying a family list disables the engine's implicit default pairs.
        foreach(var (id,other) in new[]{("undertaker","undertaker_1999"),("big_show","the_giant")})
            if(!linkedStock || id!="undertaker")families.Add(new{id,variants=new[]{id,other}.SelectMany(wrestler=>Enumerable.Range(1,4).Select(variant=>new{wrestler,variant}))});
        return JsonSerializer.SerializeToUtf8Bytes(new{families,hidden=hide});
    }
}
