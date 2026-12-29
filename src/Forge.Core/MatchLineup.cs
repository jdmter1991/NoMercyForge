using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Forge.Core.Formats;

namespace Forge.Core;

public sealed record LineupPick(SmoothPack Pack,SmoothEntry Entry,int? Outfit=null)
{
    public int[] Types=>Outfit is int i?[i]:Enumerable.Range(0,Entry.Outfits.Length).ToArray();
    public int Gear=>Types.Sum(i=>Entry.EntrancePieces[i]);
}

public static class MatchLineup
{
    public static IEnumerable<LineupPick> Library(string path){
        foreach(var folder in SmoothRoster.Folders(path)){
            var pack=SmoothRoster.Open(folder);
            foreach(var entry in pack.Entries)
                if(entry.SourceGame!=null)yield return new(pack,entry);
        }
    }

    public static string? Problem(IReadOnlyList<LineupPick> picks){
        if(picks.Count==0)return "Choose at least one wrestler.";
        if(picks.Any(p=>p.Outfit is int i && (i<0 || i>=p.Entry.Outfits.Length)))return "Choose an available outfit.";
        if(picks.DistinctBy(p=>p.Entry.Id,StringComparer.OrdinalIgnoreCase).Count()!=picks.Count)
            return "Choose one export per wrestler ID.";
        if(picks.Sum(p=>p.Types.Length)>14 || picks.Sum(p=>p.Gear)>SmoothWardrobe.Capacity)
            return "Choose a single outfit for some wrestlers or remove a selection.";
        return null;
    }

    // Only the descriptor and entrance commands depend on the pack's startup order.
    static void Rebind(string src,string dest,int oldBase,int newBase,int count){
        byte[] data=File.ReadAllBytes(Path.Combine(src,"hd.bin"));
        using var meta=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(src,"hd.json")));
        int start=meta.RootElement.GetProperty("dl_off").GetInt32(),size=meta.RootElement.GetProperty("dl_bytes").GetInt32();
        Require(start>=0 && size>=0 && size%8==0 && start<=data.Length-size,"Invalid display list.");
        var seen=new HashSet<int>();
        for(int i=start;i<start+size;i+=8){
            if(BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(i))!=0x64000102)continue;
            var payload=data.AsSpan(i+4,4);
            uint original=BinaryPrimitives.ReadUInt32BigEndian(payload);
            int old=(int)(original>>4)&255;
            Require(old>oldBase && old<=oldBase+count && seen.Add(old) && original==SmoothWardrobe.Payload(old),"Invalid entrance layer.");
            BinaryPrimitives.WriteUInt32BigEndian(payload,SmoothWardrobe.Payload(newBase+old-oldBase));
        }
        Require(seen.Count==count,"Missing entrance layer.");
        SmoothExport.Write(dest,"hd.bin",data);
    }

    public static SmoothPack Build(string destination,IReadOnlyList<LineupPick> picks,CancellationToken cancel=default){
        if(Problem(picks) is string issue)throw new InvalidDataException(issue);
        Require(!Directory.Exists(destination),"Choose a new lineup folder.");
        string root=Path.Combine(destination,"wrestlers");
        List<SmoothEntry> entries=[];
        List<string> hidden=[];
        int slot=0,gear=0;
        foreach(var pick in picks){
            cancel.ThrowIfCancellationRequested();
            var pack=SmoothRoster.Open(pick.Pack.Folder);
            var e=pack.Entries.Single(x=>x.Id==pick.Entry.Id);
            Require(e.SourceGame!=null && e.Outfits.SequenceEqual(pick.Entry.Outfits) &&
                e.EntrancePieces.SequenceEqual(pick.Entry.EntrancePieces),"Source changed. Reload the library.");
            var types=pick.Types;
            entries.Add(e with{FirstSlot=slot,Outfits=types.Select(t=>e.Outfits[t]).ToArray(),
                EntrancePieces=types.Select(t=>e.EntrancePieces[t]).ToArray()});
            string Model(string path,int n)=>Path.Combine(path,"Forge",$"model_{n:D2}");
            string main=Model(pack.Wrestlers,e.FirstSlot),target=Model(root,slot);
            void Copy(string from,string to,string name){
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(to,name))!);
                File.Copy(Path.Combine(from,name),Path.Combine(to,name));
            }
            foreach(string name in new[]{"wrestler.json","model/part.bin","moves.json","theme.bin","theme.meta","video.bin"})
                if(File.Exists(Path.Combine(main,name)))Copy(main,target,name);
            string moves=Path.Combine(main,"moves");
            if(Directory.Exists(moves))
                foreach(string file in Directory.EnumerateFiles(moves)){
                    string name="moves/"+Path.GetFileName(file);
                    if(HoganChain.IsFile(name))Copy(main,target,name);
                }
            foreach(string name in new[]{"theme.wav","titantron.m2v"})
                if(File.Exists(pack.Media(e,name)))Copy(Path.Combine(pack.Folder,"Media",e.Id),Path.Combine(destination,"Media",e.Id),name);
            var model=JsonNode.Parse(File.ReadAllBytes(Path.Combine(main,"model/model.json")))!.AsObject();
            var costumes=new JsonArray();
            int firstGear=pack.Entries.TakeWhile(x=>x.Id!=e.Id).Sum(x=>x.EntrancePieces.Sum());
            foreach(int type in types){
                cancel.ThrowIfCancellationRequested();
                int original=e.FirstSlot+type,offset=firstGear+e.EntrancePieces.Take(type).Sum();
                string src=Model(pack.Wrestlers,original),dest=Model(root,slot);
                foreach(string name in new[]{"hd.json","pictures.pak","photo.bin"})Copy(src,dest,name);
                Rebind(src,dest,offset,gear,e.EntrancePieces[type]);
                for(int j=1;j<=e.EntrancePieces[type];j++){
                    string before=Path.Combine(pack.Wrestlers,"Wardrobe",$"forge_layer_{offset+j:D2}");
                    string id=$"forge_layer_{++gear:D2}";
                    hidden.Add(id);
                    foreach(string name in new[]{"off.w13w","gear.w13w"})Copy(before,Path.Combine(root,"Wardrobe",id),name);
                    Profile(before,Path.Combine(root,"Wardrobe",id),id);
                }
                if(dest!=target){
                    string id=$"forge_costume_{slot:D2}";
                    hidden.Add(id);
                    Profile(src,dest,id);
                }
                var bytes=File.ReadAllBytes(Path.Combine(main,$"model/c{type}.bin"));
                Require(bytes.Length==0x270 && bytes[0x264]==0xe0+original,"Invalid outfit descriptor.");
                bytes[0x264]=(byte)(0xe0+slot++);
                string descriptor=$"c{costumes.Count}.bin";
                SmoothExport.Write(target,"model/"+descriptor,bytes);
                var costume=model["costumes"]![type]!.DeepClone();
                costume["descriptor"]=descriptor;
                costumes.Add(costume);
            }
            while(costumes.Count<4)costumes.Add(costumes[0]!.DeepClone());
            model["costumes"]=costumes;
            SmoothExport.Write(target,"model/model.json",JsonSerializer.SerializeToUtf8Bytes(model));
        }
        foreach(string id in Install.StockIds)
            SmoothExport.Write(Path.Combine(root,"No Mercy",id),"wrestler.json",JsonSerializer.SerializeToUtf8Bytes(new{id,builtin=id}));
        SmoothExport.Write(root,"families.json",JsonSerializer.SerializeToUtf8Bytes(new{hidden=hidden.Select(wrestler=>new{wrestler})}));
        SmoothExport.Write(destination,"Roster.json",JsonSerializer.SerializeToUtf8Bytes(entries));
        return SmoothRoster.Open(destination);
    }
    static void Profile(string from,string to,string id){
        var profile=JsonNode.Parse(File.ReadAllBytes(Path.Combine(from,"wrestler.json")))!;
        profile["id"]=id;
        SmoothExport.Write(to,"wrestler.json",JsonSerializer.SerializeToUtf8Bytes(profile));
    }
}
