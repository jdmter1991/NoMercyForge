using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Forge.Core.Formats;
using static Forge.Core.StockMotion;

namespace Forge.Core;

// The target accepts paired animations as wrestler-local own: references.
// Only the verified local ROM supplies poses and event records.
internal static class HoganChain
{
    internal const int TurnSlot=65,DropSlot=66,StepSlot=67,CupSlot=68;
    internal const string Index="moves/movex.json";
    internal const string Title="Big Boot → Leg Drop";
    static readonly (string Name,int File,int Frames)[] Parts=[
        ("boot",0x3ac5,45),("fall",0x3817,56),("turn",0x2e48,12),("step",0x2e67,15),
        ("cup",0x4341,99),("down",0x325f,45),("run",0x2e77,26),("leg",0x40ac,61),("hit",0x3266,19)];
    static readonly (string Actor,string Receiver)[] Pairs=[
        ("boot","fall"),("turn","down"),("step","down"),("cup","rest"),("leg","hit")];
    // Keep 0.2.4 rosters playable and their install receipts reversible.
    static readonly (string Actor,string Receiver)[] Legacy=[
        ("boot","fall"),("pivot","down"),("shift","down"),("step","down"),("leg","down")];
    static readonly HashSet<string> Allowed=Pairs.Concat(Legacy)
        .SelectMany(p=>new[]{"moves/"+p.Actor+".bin","moves/"+p.Receiver+".bin"})
        .Append(Index).ToHashSet(StringComparer.Ordinal);

    internal static bool IsFile(string name)=>Allowed.Contains(name);

    internal static void Verify(string root)
    {
        const string broken="Incomplete Hogan finisher. Re-export the roster.";
        string Part(string name){
            var file=new FileInfo(System.IO.Path.Combine(root,name));
            Require(file.Exists && file.Length>4 && (name!=Index || file.Length<65536),broken+" Missing or invalid "+name);
            return file.FullName;
        }
        Part("moves.json");
        JsonDocument index;
        try{index=JsonDocument.Parse(File.ReadAllBytes(Part(Index)));}
        catch(JsonException error){throw new InvalidDataException(broken,error);}
        using(index){
            var data=index.RootElement;
            Require(data.ValueKind==JsonValueKind.Object && data.TryGetProperty("moves",out _) &&
                data.GetProperty("moves").ValueKind==JsonValueKind.Object,broken);
            var moves=data.GetProperty("moves");
            var expected=moves.TryGetProperty("pivot",out _)?Legacy:Pairs;
            foreach(var (actor,receiver) in expected){
                Require(moves.TryGetProperty(actor,out var pair) && pair.ValueKind==JsonValueKind.Object &&
                    pair.TryGetProperty("anims",out var files) && files.ValueKind==JsonValueKind.Array &&
                    files.GetArrayLength()==2 && files[0].ValueKind==JsonValueKind.String &&
                    files[1].ValueKind==JsonValueKind.String && files[0].GetString()==actor+".bin" &&
                    files[1].GetString()==receiver+".bin",broken);
                Part("moves/"+actor+".bin");
                Part("moves/"+receiver+".bin");
            }
        }
    }

    // The animation descriptor table is LZSS with a 4 KB history buffer.
    // The size in its header is big endian and excludes the header itself.
    internal static byte[] Expand(ReadOnlySpan<byte> raw,int length)
    {
        Require(raw.Length>=4 && length>0 && length<=0x400000 &&
            BinaryPrimitives.ReadUInt32BigEndian(raw)==length,"Invalid animation table length.");
        byte[] history=new byte[4096],result=new byte[length];
        int i=4,j=0;
        while(j<length){
            Require(i<raw.Length,"Truncated animation flags.");
            int mask=raw[i++];
            for(int bit=1;bit<256 && j<length;bit<<=1){
                bool copy=(mask&bit)==0;
                Require(i+(copy?2:1)<=raw.Length,"Truncated animation table.");
                int pos=0,count=1;
                if(copy){
                    pos=raw[i]|((raw[i+1]&0xf0)<<4);
                    count=(raw[i+1]&15)+3;
                    i+=2;
                }
                for(int k=0;k<count && j<length;k++){
                    byte value=copy?history[(pos+k)&4095]:raw[i++];
                    result[j]=value;
                    history[(0xfee+j)&4095]=value;
                    j++;
                }
            }
        }
        return result;
    }

    // Only the normalized, hash-checked USA Rev 1 image reaches this reader.
    internal static Dictionary<string,byte[]> ReadParts(byte[] rom)
    {
        ReadOnlySpan<byte> FilePart(int id,bool compressed){
            int index=0x16c31d8+(id-1)*4;
            int word=BinaryPrimitives.ReadInt32BigEndian(rom.AsSpan(index));
            int start=word&~1,end=BinaryPrimitives.ReadInt32BigEndian(rom.AsSpan(index+4))&~1;
            Require((word&1)==(compressed?1:0) && start>=0 && end>start+4 && end<=rom.Length-0x1bd150,
                "Unexpected Rev 1 animation entry.");
            return rom.AsSpan(0x1bd150+start,end-start);
        }
        var records=Expand(FilePart(0x2bf,true),5787*36);
        var clips=new Dictionary<string,byte[]>();
        var desc=new Dictionary<string,byte[]>();
        foreach(var (name,file,frames) in Parts){
            var clip=FilePart(file,false);
            Require(Frames(clip)==frames && clip.Length==Size(frames),"Unexpected stock animation length.");
            clips.Add(name,clip.ToArray());
            desc[name]=records.AsSpan((file-0x2dd9)*36,36).ToArray();
        }
        return Assemble(clips,desc);
    }

    internal static Dictionary<string,byte[]> Assemble(IReadOnlyDictionary<string,byte[]> clips,
        IReadOnlyDictionary<string,byte[]> desc)
    {
        var files=new Dictionary<string,byte[]>();
        var events=new Dictionary<string,string>();
        void Add(string name,byte[] clip,byte[]? record=null){
            files.Add("moves/"+name+".bin",clip);
            events.Add(name,Convert.ToHexString(record??desc[name]));
        }
        static int[] Even(int first,int last)=>Enumerable.Range(first/2,(last-first)/2+1).Select(i=>2*i).ToArray();

        // Meet the standing target at boot extension. Ease the fall onto the mat.
        Add("boot",Select(clips["boot"],offset:Travel((0,0,0,0),(14,-10,0,41),(18,-10,0,41),(40,61,0,48))));
        Add("fall",Select(clips["fall"],offset:Travel((0,0,0,0),(14,-12,-6,-7),(18,-12,-6,-7),(36,-15,0,-24))));
        Add("turn",Select(clips["turn"],turn:-1232));
        // Keep the receiver paired while Hogan backs up for the run.
        var step=clips["step"];
        var approach=Join(
            Select(step,offset:Travel((0,0,0,0),(14,9,0,19))),
            Select(step,offset:Travel((0,9,0,88),(14,82,0,46))),shareEnd:true);
        var retreat=Join(
            Select(step,offset:Travel((0,82,0,115),(14,88,0,133))),
            Select(step,offset:Travel((0,88,0,202),(14,94,0,220)),turn:-224),shareEnd:true);
        var steps=Join(approach,retreat,shareEnd:true);
        Add("step",steps);
        int[] Idle(int frames)=>Even(0,frames-1).Select(i=>i%44).ToArray();
        Add("down",Select(clips["down"],Idle(Frames(steps))),desc["turn"]);

        // Use the ear cup from taunt 15180 once. Keep the receiver paired and
        // face up for exactly as long, with an event-free motion descriptor.
        // Match the hand positions on the sweep in and out. The short
        // repeated section is the listening pose, without the two arm circles.
        int[] cup=[..Even(0,14),..Even(50,66),64,62,60,58,60,62,64,66,68,50,14,..Even(76,98)];
        // Source frame 50 now plays at 16. Open on the way up, keep the
        // palm open through both listening keys and reset before the run.
        var listen=(byte[])desc["cup"].Clone();
        new byte[]{1,0xb0,10,0xb5,60,0xb1,72,0xb0}.CopyTo(listen,28);
        Add("cup",Select(clips["cup"],cup,Travel((0,0,0,0),(14,0,0,27),(84,0,0,27),(98,0,0,0))),listen);
        int[] wait=Enumerable.Range(0,cup.Length).Select(i=>2*i%44).ToArray();
        Add("rest",Select(clips["down"],wait),desc["turn"]);

        // Native running Leg Drop (8160) lands at frame 24. Prefix a stride
        // and shift the stock hit window and audio by the same duration.
        var run=Select(clips["run"],Even(0,8));
        const int lead=10,impact=lead+24;
        var drop=Select(clips["leg"],offset:Travel((0,0,0,-94),(18,0,0,-94),
            (24,0,-5,-94),(28,0,0,-82),(36,0,0,-55),(52,72,0,-55)));
        var strike=(byte[])desc["leg"].Clone();
        foreach(int i in new[]{3,4,20,22,24,26})if(strike[i]!=0)strike[i]+=lead;
        Add("leg",Join(run,drop),strike);
        var still=Select(clips["down"],Even(0,impact-2));
        var recoil=Join(still,clips["hit"]);
        var settle=Select(clips["down"],Even(0,16),turn:0,end:38);
        byte[] sound=(byte[])desc["hit"].Clone();
        sound[20]+=impact;
        Add("hit",Join(recoil,settle),sound);

        var moves=Pairs.ToDictionary(p=>p.Actor,p=>new{
            on=p.Actor=="leg"?8160:5690,anims=new[]{p.Actor+".bin",p.Receiver+".bin"},
            records=new[]{events[p.Actor],events[p.Receiver]}
        });
        files[Index]=JsonSerializer.SerializeToUtf8Bytes(new {moves});
        return files;
    }

    internal static MovePlan Link(MovePlan source)
    {
        var doc=JsonNode.Parse(source.Moves!)!.AsObject();
        var slots=doc["slots"]!.AsArray();
        // Reach (big-endian bytes 4 and 5) selects the next paired entry
        // after a grapple. 65 through 68 are unused in the Brisco layout. Using
        // 209 instead would invoke the solo SPECIAL ground-strike redirect.
        var records=new JsonObject();
        void Set(int slot,string pair,bool special,bool favorite,int next,int damage,int spirit,int head=0){
            Require(slot is 70 or 72 || slots[slot]![0]==null,"Occupied follow-up slot.");
            slots[slot]=new JsonArray("own:"+pair,special?1:0,0,favorite?1:0);
            records[slot.ToString(System.Globalization.CultureInfo.InvariantCulture)]=new JsonObject{
                ["4"]=next>>8,["5"]=next&255,["6"]=damage,["7"]=0,["8"]=spirit,
                ["11"]=2,["13"]=1,["14"]=1,["15"]=1,["18"]=head,["19"]=head>0?2:0,
                ["26"]=damage>0?1:0
            };
        }
        // The engine’s top damage grade begins at 36. Match Strong Lariat’s
        // 45 base points across both hits. The footwork deals no damage.
        // Keep the drop last. Another link would reset the recipient's
        // down time before the attacker gets a chance to cover.
        // Native Irish whip SPECIAL routes the catch to this wrestler’s front special.
        slots[94]=new JsonArray(3510,1,0,0);
        Set(70,"boot",true,true,TurnSlot,5,-3);
        Set(72,"boot",true,false,TurnSlot,5,-3);
        Set(TurnSlot,"turn",false,false,StepSlot,0,0);
        Set(StepSlot,"step",false,false,CupSlot,0,0);
        Set(CupSlot,"cup",false,false,DropSlot,0,0);
        Set(DropSlot,"leg",true,false,0,40,-12,5);
        doc["records"]=records;
        return source with{Moves=doc.ToJsonString(),Overrides=source.Overrides+4,Report=Unm.MoveReport(true)};
    }
}
