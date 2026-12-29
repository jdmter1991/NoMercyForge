using System.Text.Json;
using System.Text.Json.Nodes;
using static Forge.Core.Formats;
namespace Forge.Core;

public sealed record Champion(string Slot,string Model,string Holder,int Costume);
public sealed record TitleResult(string Pack,Champion[] Holders,string[] Updates);
public sealed partial class Install
{
    // Five real equivalents. Never substitute a second world title for an unrelated slot.
    static readonly string[] Titles=["world","tag","ic","european","hardcore"];
    static readonly string[] TitleModels=["0172","0176","0174","0177","0175"];
    public Champion[] Champions(){
        string save=Path.Combine(root,"saves","wwf.nomercy.us.bin.career.json");
        Guard(save);
        if(!File.Exists(save))return [];
        Require(new FileInfo(save).Length<=67108864,"Unexpected career record length");
        using var doc=JsonDocument.Parse(File.ReadAllBytes(save));
        var db=doc.RootElement;
        Require(db.GetProperty("schema_version").GetInt32()==1,"Unrecognized career data");
        List<Champion> found=[];
        foreach(var title in db.GetProperty("titles").EnumerateArray()){
            int k=Array.IndexOf(Titles,title.GetProperty("id").GetString());
            if(k<0)continue;
            Require(title.GetProperty("stock_index").GetInt32()==k,"Inconsistent No Mercy title index");
            foreach(var r in title.GetProperty("reigns").EnumerateArray()){
                if(!r.TryGetProperty("active",out var a) || !a.GetBoolean())continue;
                void Wearer(string key){
                    if(!r.TryGetProperty(key+"_id",out var field) || string.IsNullOrEmpty(field.GetString()))return;
                    int costume=r.TryGetProperty(key+"_costume",out var slot)?slot.GetInt32():0;
                    found.Add(new(Titles[k],TitleModels[k],field.GetString()!,costume&3));
                }
                Wearer("holder");if(k==1)Wearer("partner");
                break;
            }
        }
        return found.OrderBy(h=>Array.IndexOf(Titles,h.Slot)).ToArray();
    }

    /// <summary>Refresh the entrance only, using the active reigns last saved by the game.
    /// No save data is written. One entrance is available for each folder.</summary>
    public TitleResult SyncTitles(Catalog c,bool remove=false,string[]? choices=null){
        Require(c.Reviewed && !c.Hctp,"Load the reviewed SYM source before syncing championships");
        var models=Forge.Core.TitleModels.Resolve(c,choices);
        var champions=remove?[]:Champions().Select(h=>h with {Model=models[Array.IndexOf(Titles,h.Slot)]}).ToArray();
        string status=remove?TitlePack.Undo(root):TitlePack.Apply(root,c,models);
        if(c.Pal)return new(status,champions,["PAL title art only. No managed entrance files changed."]);
        return new(status,champions,SyncEntrances(c,champions,remove));
    }

    private string[] SyncEntrances(Catalog c,Champion[] champions,bool remove=false){
        Require(c.Reviewed && !c.Hctp && !c.Pal,"Reviewed SYM source required");
        using var held=Lock();
        if(!remove)Require(Champions().Select(h=>(h.Slot,h.Holder,h.Costume)).SequenceEqual(champions.Select(h=>(h.Slot,h.Holder,h.Costume))),"Title holders changed. Refresh championships again.");
        var updates=new List<string>();
        var candidates=Rows();
        var txIds=Directory.GetDirectories(history).Select(d=>Path.GetFileName(d))
            .Where(id=>File.Exists(Path.Combine(history,id,"install.json"))).ToArray();
        foreach(var id in txIds){
            var tx=History(id)!;
            if(tx.State!="Active")continue;
            var holder=champions.FirstOrDefault(x=>x.Holder==id);
            if(tx.Title==null && holder==null)continue;
            if(tx.Files.Any(f=>f.Name.StartsWith("hcp_") || f.Name.StartsWith("pal_")))continue;
            if(tx.Title==holder){Verify(id);continue;}
            if(candidates.Count(r=>r.Claims(id))!=1)throw new InvalidDataException("Ambiguous championship folder "+id);
            Verify(id);
            string folder=Path.Combine(roster,tx.Relative);
            var file=tx.Files.Single(f=>f.Name=="wrestler.json");
            var meta=JsonNode.Parse(File.ReadAllBytes(Path.Combine(folder,file.Name)))!.AsObject();
            var models=meta["wwe13_models"]!.AsArray();
            if(!Package.UseEntranceOverride(models.Count)){
                // Never reintroduce a shared body when syncing a champion.
                if(meta.Remove("entrance_model"))
                    ChangeEntrance(tx,folder,JsonSerializer.SerializeToUtf8Bytes(meta,new JsonSerializerOptions{WriteIndented=true}),null,null);
                updates.Add(id+"   /   per-slot outfits, title artwork only");
                continue;
            }
            Entry Outfit(int slot){
                var name=models[slot<models.Count?slot:0]!.ToString();
                Require(tx.Files.Any(f=>f.Name==name) && name.StartsWith("sym_") && name.EndsWith(".w13w"),"Unmanaged costume file");
                return c.Find(name.Substring(4,4));
            }
            var entry=Outfit(holder?.Costume??0);
            var main=Outfit(0);
            var body=c.Decode(entry);
            var replace=file.Before!=null?id:null;
            var size=BodySize.Read(c,entry,replace);
            bool Matches(BodySize s)=>Sha(s.Encode(body))==tx.Files.Single(f=>f.Name=="sym_"+entry.Id+".w13w").After;
            if(!Matches(size)){
                size=BodySize.Read(c,entry,replace,true);
                Require(Matches(size),"Re-export "+id+" with a supported height before fitting a title");
            }
            // Earlier receipts used a shared entrance only on Hollywood.
            Asset? appearance=(tx.SharedEntrance??(main.Id=="0322"))?Package.Entrance(c,main):null;
            // A reloaded catalog may no longer contain the user's selected entrance pixels.
            if(tx.Files.SingleOrDefault(f=>f.Name=="entrance.w13w") is {} prior){
                var previous=tx.Title==null?appearance:BeltExport.Fit(c.Decode(c.Find("BG/SOBJ/"+tx.Title.Model)),appearance??body);
                Require(previous!=null && Sha(size.Encode(previous))==prior.After,"Restore the original export's texture choices before syncing "+id+".");
            }
            if(holder!=null)appearance=BeltExport.Fit(c.Decode(c.Find("BG/SOBJ/"+holder.Model)),appearance??body);
            byte[]? entrance=appearance==null?null:size.Encode(appearance);
            if(entrance!=null){
                Weighted.Read(entrance,entry);
                meta["entrance_model"]="entrance.w13w";
            }else meta.Remove("entrance_model");
            var bytes=JsonSerializer.SerializeToUtf8Bytes(meta,new JsonSerializerOptions{WriteIndented=true});
            ChangeEntrance(tx,folder,bytes,entrance,holder);
            updates.Add(id+"   /   "+(holder?.Slot??"restored normal entrance"));
        }
        foreach(var h in champions.Where(h=>!txIds.Contains(h.Holder) || History(h.Holder)?.State!="Active"))
            updates.Add(h.Holder+"   /   stock artwork only");
        return updates.ToArray();
    }

    // Only the two entrance-related files can change here. A pending receipt accepts
    // either endpoint on rollback if the process is interrupted between file moves.
    void ChangeEntrance(Transaction tx,string folder,byte[] meta,byte[]? entrance,Champion? title){
        const string model="entrance.w13w",json="wrestler.json";
        var oldModel=tx.Files.SingleOrDefault(x=>x.Name==model);
        var oldJson=tx.Files.Single(x=>x.Name==json);
        Require(Current(Path.Combine(folder,model))==oldModel?.After,"Unmanaged entrance model");
        Require(Directory.GetFiles(folder).Length==tx.Files.Length,"Custom files in "+tx.Identity+". Title change blocked.");
        var next=new Change(json,oldJson.Before,Sha(meta)){Previous=oldJson.After};
        var changes=tx.Files.Where(x=>x.Name!=model && x.Name!=json).ToList();
        if(entrance!=null)changes.Add(new Change(model,null,Sha(entrance)){Previous=oldModel?.After});
        else if(oldModel!=null)changes.Add(oldModel);
        changes.Add(next);
        string dir=Home(tx.Identity);
        string Stage(byte[] data){
            string temp=Path.Combine(dir,Guid.NewGuid().ToString("N"));
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){f.Write(data);f.Flush(true);}
            Require(Hash(temp)==Sha(data),"Title staging failed");
            return temp;
        }
        string tempJson=Stage(meta);
        string? tempModel=entrance==null?null:Stage(entrance);
        Record(tx with{Files=changes.ToArray(),State="Pending"});
        string dest=Path.Combine(folder,model);
        if(tempModel!=null){
            Require(Current(dest)==oldModel?.After,"Entrance changed while fitting title");
            File.Move(tempModel,dest,oldModel!=null);
        }
        string info=Path.Combine(folder,json);
        Require(Current(info)==oldJson.After,"Metadata changed while fitting title");
        File.Move(tempJson,info,true);
        if(tempModel==null && oldModel!=null){
            Require(Current(dest)==oldModel.After,"Entrance changed while removing title");
            File.Delete(dest);
            changes.Remove(oldModel);
        }
        Require(Current(info)==next.After && Current(dest)==(entrance==null?null:Sha(entrance)),"Title verification failed");
        Record(tx with{Files=changes.Select(x=>x with{Previous=null}).ToArray(),Title=title});
        Verify(tx.Identity);
    }
}
