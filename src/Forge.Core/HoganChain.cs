using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Forge.Core.Formats;

namespace Forge.Core;

// An own: pair in Ultimate's move loader is two files. No Mercy's two stock
// attacks are solo files, so give each its own matching stock receiver.
// The animation bytes and their 0x2BF records are copied without edits.
internal static class HoganChain
{
    internal const int TurnSlot=65,DropSlot=66,ShiftSlot=67,StepSlot=68;
    internal const string Index="moves/movex.json";
    internal const string Title="Big Boot → Leg Drop";
    static readonly (string Name,int File,int Frames)[] Parts=[
        ("boot",0x3ac5,45),("fall",0x3817,56),("pivot",0x3a26,25),
        ("shift",0x3964,31),("step",0x2e67,15),
        ("down",0x325f,45),("leg",0x4091,45)];
    internal static bool IsFile(string name)=>name==Index || Parts.Any(p=>name=="moves/"+p.Name+".bin");

    internal static void Verify(string root)
    {
        foreach(string name in Parts.Select(p=>"moves/"+p.Name+".bin").Append(Index).Append("moves.json")){
            var file=new FileInfo(Path.Combine(root,name));
            Require(file.Exists && file.Length>4,"Incomplete Hogan finisher. Re-export the roster to restore "+name+".");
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
        var files=new Dictionary<string,byte[]>();
        var desc=new Dictionary<string,string>();
        foreach(var (name,file,frames) in Parts){
            var clip=FilePart(file,false);
            Require(BinaryPrimitives.ReadUInt16BigEndian(clip[2..])==frames,"Unexpected stock animation length.");
            files.Add("moves/"+name+".bin",clip.ToArray());
            desc[name]=Convert.ToHexString(records.AsSpan((file-0x2dd9)*36,36));
        }
        object Pair(int on,string actor,string other)=>new {
            on,anims=new[]{actor+".bin",other+".bin"},records=new[]{desc[actor],desc[other]}
        };
        files[Index]=JsonSerializer.SerializeToUtf8Bytes(new {moves=new {
            boot=Pair(5690,"boot","fall"),pivot=Pair(5690,"pivot","down"),
            shift=Pair(5690,"shift","down"),step=Pair(5690,"step","down"),leg=Pair(7980,"leg","down")
        }});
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
        // Keep the receiver face up. The turn, weight shift and backstep
        // put the receiver's neck under the right knee at frame 30 of 7980.
        // A single quarter turn leaves the extended leg beside the torso.
        Set(70,"boot",true,true,TurnSlot,5,-3);
        Set(72,"boot",true,false,TurnSlot,5,-3);
        Set(TurnSlot,"pivot",false,false,ShiftSlot,0,0);
        Set(ShiftSlot,"shift",false,false,StepSlot,0,0);
        Set(StepSlot,"step",false,false,DropSlot,0,0);
        Set(DropSlot,"leg",true,false,0,40,-12,5);
        doc["records"]=records;
        return source with{Moves=doc.ToJsonString(),Overrides=source.Overrides+4,Report=Unm.MoveReport(true)};
    }
}
