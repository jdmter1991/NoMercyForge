using System.Text.Json;
using static Forge.Core.Formats;
namespace Forge.Core;

public sealed record Upgrade(string Source,string Name,string? Target,string[] Slots,string Status,string Reason);
public sealed record RosterExport(string Build,int Changed,int Outfits,int Unchanged,Upgrade[] Rows);

public sealed partial class Install
{
    sealed record BatchLog(string Build,string State,List<string> Ids)
    {
        public Dictionary<string,Guid>? Tokens {get;init;}
        // This item may have been logged immediately before its install receipt was created.
        public string? Prepared {get;init;}
    }
    string LogName=>Path.Combine(history,"matches.json");
    BatchLog? LoadBatch(){
        Guard(LogName);
        if(!File.Exists(LogName))return null;
        Require(new FileInfo(LogName).Length<65536,"Invalid roster log");
        var receipt=JsonSerializer.Deserialize<BatchLog>(File.ReadAllText(LogName))??throw new InvalidDataException("Invalid roster log");
        if(receipt.Ids==null)throw new InvalidDataException("Invalid roster log");
        Require(receipt.State is "Active" or "Pending" or "Restoring" or "Restored" &&
            receipt.Ids.Count==receipt.Ids.Distinct().Count(),"Invalid roster log");
        if(receipt.Tokens is {} tokens)
            Require(tokens.Count==receipt.Ids.Count && receipt.Ids.All(id=>tokens.TryGetValue(id,out var t) && t!=Guid.Empty)
                && tokens.Values.Distinct().Count()==tokens.Count,"Invalid roster receipts");
        foreach(var id in receipt.Ids)Key(id);
        return receipt;
    }
    void SaveBatch(BatchLog log){
        string temp=Path.Combine(history,$"matches-{Guid.NewGuid():N}.tmp");
        using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){JsonSerializer.Serialize(file,log);file.Flush(true);}
        File.Move(temp,LogName,true);
    }
    // An ID can be rolled back and installed again independently of its old batch.
    // Only the original transaction belongs to this batch, even for identical files.
    IEnumerable<Transaction> Members(BatchLog batch){
        foreach(var id in batch.Ids){
            var tx=History(id);
            if(tx==null){
                // Crash between roster-log and individual receipt writes. No change was
                // started if this member still has its unique untouched stock folder.
                if(batch.Prepared==id && batch.State is "Pending" or "Restoring"){
                    var rows=Rows().Where(r=>r.Claims(id)).ToArray();
                    if(rows.Length==1 && Untouched(rows[0],id))continue;
                }
                throw new InvalidDataException("Missing installation history for "+id);
            }
            if(tx.State=="Restored")continue;
            if(batch.Tokens==null){
                if(tx.Token!=Guid.Empty)continue; // a newer, independent installation
                throw new InvalidDataException("Legacy roster log cannot identify this installation. Review and restore "+id+" individually.");
            }
            if(tx.Token!=batch.Tokens[id])continue;
            Require(tx.Files.Any(f=>f.Name=="wrestler.json" && f.Before!=null),"This is not a recorded stock upgrade");
            yield return tx;
        }
    }
    public Upgrade[] Matching(Catalog c){
        Require(c.Reviewed,"The complete reviewed source is required");
        var rows=Rows();
        var result=new List<Upgrade>();
        foreach(var m in Map(c,rows)){
            var slots=m.Outfits.Select(o=>c.Find(o).Id).ToArray();
            Upgrade Outcome(string status,string reason)=>new(m.Key,m.Name,m.Target,slots,status,reason);
            if(m.Target==null){result.Add(Outcome(m.Recommendation=="Review"?"Review":"Skip",m.Reason));continue;}
            string id=m.Target;
            try{
                var row=rows.Single(x=>x.Claims(id));
                if(History(id) is {State:not "Restored"} own){
                    if(own.State=="Active" && own.Relative==Path.GetRelativePath(roster,row.Folder) &&
                        own.Files.Any(f=>f.Name=="wrestler.json" && f.Before!=null)){
                        Verify(id);
                        var models=own.Files.Where(f=>f.Name.StartsWith(c.ModelPrefix,StringComparison.Ordinal)).Select(f=>f.Name).ToHashSet();
                        result.Add(models.SetEquals(slots.Select(slot=>c.ModelPrefix+slot+".w13w"))
                            ?Outcome("Installed","Already managed by Forge")
                            :Outcome("Review","A different selection of outfits is installed. Restore that upgrade before changing it."));
                    }else result.Add(Outcome("Protected","Inspect the existing install record"));
                    continue;
                }
                if(m.Recommendation!="Upgrade" || !Untouched(row,id)){result.Add(Outcome("Protected",m.Reason));continue;}
                string note=m.Name switch{
                    "Billy"=>"Billy Gunn / Mr. Ass · different era",
                    "The Big Valbowski"=>"Val Venis · different era",
                    _=>Package.SafeId(m.Name)==id?"Matching name and stock ID":"Reviewed alias"
                };
                result.Add(Outcome("Ready",note));
            }catch(Exception ex) when(ex is IOException or InvalidDataException or InvalidOperationException){
                result.Add(Outcome("Protected",ex.Message));
            }
        }
        foreach(var conflict in result.Where(x=>x.Status=="Ready").GroupBy(x=>x.Target).Where(g=>g.Count()>1).ToList())
            foreach(var r in conflict)result[result.IndexOf(r)]=r with{Status="Review",Reason="Two source identities share this target"};
        return result.OrderBy(x=>x.Status=="Ready"?0:x.Status=="Installed"?1:2).ThenBy(x=>x.Name,StringComparer.Ordinal).ToArray();
    }
    public RosterExport ApplyMatches(Catalog c,IReadOnlySet<string>? selected=null,CancellationToken cancel=default,IProgress<string>? progress=null,bool theme=true,bool video=true){
        using var held=Lock();
        var previous=LoadBatch();
        if(previous is {State:"Pending" or "Restoring"})throw new InvalidDataException("Restore the interrupted roster export first");
        var rows=Matching(c);
        var chosen=rows.Where(x=>x.Status=="Ready" && (selected==null || selected.Contains(x.Source))).ToArray();
        if(selected!=null)Require(chosen.Length==selected.Count,"Roster changed after review. Reopen Export All Matching Wrestlers.");
        int existing=rows.Count(x=>x.Status=="Installed");
        if(chosen.Length==0)return new(c.Build,0,0,existing,rows);
        Require(new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace>chosen.Sum(r=>r.Slots.Length)*8388608L,"Insufficient space for the matching roster");
        var active=previous is {State:"Active"}?Members(previous).ToArray():[];
        Require(active.All(t=>t.State=="Active"),"Finish restoring the earlier roster export first");
        var tokens=active.ToDictionary(t=>t.Identity,t=>t.Token);
        var batch=new BatchLog(c.Build,"Pending",tokens.Keys.ToList()){Tokens=tokens};
        SaveBatch(batch);
        int changed=0,looks=0;
        try{
            foreach(var row in chosen){
                cancel.ThrowIfCancellationRequested();
                progress?.Report($"Exporting {row.Name}   •   {changed+1} of {chosen.Length}");
                var p=Package.Create(c,c.Find(row.Source),replace:row.Target,theme:theme,video:video,cancel:cancel);
                Require(p.Replace==row.Target && p.Files.Keys.Count(n=>n.StartsWith(c.ModelPrefix))==row.Slots.Length,"Outfit count mismatch");
                Require(Plan(p).Action=="Upgrade","Target changed during roster conversion");
                var token=Guid.NewGuid();
                tokens.Add(p.Identity,token);
                batch.Ids.Add(p.Identity);
                batch=batch with{Prepared=p.Identity};
                SaveBatch(batch);
                Activate(p,token);changed++;looks+=row.Slots.Length;
                rows[Array.IndexOf(rows,row)]=row with{Status="Exported"};
            }
            SaveBatch(batch with{State="Active",Prepared=null});
            return new(c.Build,changed,looks,existing,rows);
        }catch{
            // Include the in-flight member if its own rollback did not finish. A
            // failed recovery leaves the pending batch available for a retry.
            foreach(var tx in Members(batch).Where(t=>!active.Any(old=>old.Token==t.Token)).Reverse())
                Restore(tx);
            SaveBatch(previous??new(c.Build,"Restored",[]){Tokens=[]});
            throw;
        }
    }
    public string[] RestoreMatches(){
        using var held=Lock();
        var batch=LoadBatch()??throw new InvalidDataException("No matching roster export has been made.");
        if(batch.State=="Restored")return [];
        var entries=Members(batch).Reverse().ToArray();
        foreach(var item in entries){
            if(item.State=="Active")Verify(item.Identity);
            CheckRestore(item);
        }
        SaveBatch(batch with{State="Restoring"});
        foreach(var item in entries)Restore(item);
        SaveBatch(batch with{State="Restored"});
        return entries.Select(t=>t.Identity).ToArray();
    }
}
