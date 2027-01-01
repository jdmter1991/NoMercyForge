using System.Text.Json;
using System.Text.Json.Nodes;
using static Forge.Core.Formats;
namespace Forge.Core;

// A personal snapshot of the Backlash costume after the game resolved its part
// tables. No PS2 model, runtime mod or HD folder is involved in this path.
public sealed record BacklashModel(byte[] Model,int[][] Fields,byte[][] Parts,byte[] Photo,string BaseMoves,
    BacklashModel? Alternate=null,Dictionary<string,byte[]>? Hires=null,byte[]? AlternateLook=null,
    int[]? LiveBytes=null,Dictionary<int,byte[]>? EntranceParts=null,byte[]? PortraitRgba=null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    internal Dictionary<string,byte[]>? Movement {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    internal (BacklashModel Model,byte[] Look)[] MoreTypes {get;init;}=[];
    // Final ring portrait, rendered with the personal list's own texture set.
    public Surface? RingPortrait()=>PortraitRgba is {Length:256*256*4} rgba
        ?new Surface("Backlash ring portrait",256,256,rgba):null;
    internal void Validate(){
        Require(PortraitRgba==null || PortraitRgba.Length==256*256*4,"Invalid Backlash ring portrait.");
        Require(Model is {Length:0x270} && Model.AsSpan(0x268,4).IndexOfAnyExcept((byte)0)<0 &&
            Photo is {Length:2080} && BaseMoves is {Length:368} && BaseMoves.All(char.IsAsciiHexDigit),
            "Incomplete Backlash model, portrait or moves.");
        Require(Parts is {Length:<=160} && Parts.All(p=>p is {Length:>0 and <=65536}) &&
            Fields is {Length:<=160},"Invalid Backlash parts.");
        Require(MoreTypes.Length==0 || MoreTypes.Length==2 && Alternate!=null,"Invalid extra costumes.");
        foreach(var type in MoreTypes){
            Require(type.Look.Length==38 && type.Model.Alternate==null && type.Model.MoreTypes.Length==0,"Invalid extra costume.");
            type.Model.Validate();
        }
        if(Alternate!=null){
            Require(AlternateLook is {Length:38} && Alternate.Alternate==null && Alternate.Hires==null,"Invalid alternate costume.");
            Alternate.Validate();
        }
        if(Hires!=null)Require(Hires.Count<=256 && Hires.All(p=>p.Key.Length<=150 &&
            System.Text.RegularExpressions.Regex.IsMatch(p.Key,@"^(?:[A-Za-z0-9 _-]+#[A-Za-z0-9_#-]+|[a-f0-9]{32})\.png\z",System.Text.RegularExpressions.RegexOptions.IgnoreCase) &&
            p.Value is {Length:>24 and <=4194304} && p.Value.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})),
            "Invalid Backlash PNG pack.");
        Require(LiveBytes==null || LiveBytes.Length<=608 && LiveBytes.All(n=>n is >=8 and <0x260),"Invalid costume switch.");
        Require(EntranceParts==null || EntranceParts.Count<=64 && EntranceParts.All(x=>x.Key is >=0x1800 and <0x3000 && x.Value is {Length:>0 and <=65536}),"Invalid entrance parts.");
        var used=new HashSet<int>();
        foreach(var f in Fields){
            Require(f is {Length:2} && f[0] is >=8 and <=0x252 && f[0]%2==0 &&
                (f[0]<0xe0?f[0]%8<=4:f[0]>=0x24c || f[0]%4==0) &&
                f[1]>=0 && f[1]<Parts.Length && used.Add(f[0]) &&
                Model[f[0]]==0 && Model[f[0]+1]==0,"Invalid Backlash part reference.");
            if(f[0] is >=0xe0 and <0x218)Require(f[1]+1<Parts.Length,"Missing clothing texture.");
        }
    }
    // Byte 8 in the saved 38-field look is the stock +0x09 entrance selector.
    // The engine rebuilds the indicated parts when it clears that selector
    // at the bell. Never pin those bytes to a frozen entrance descriptor.
    int[] SwitchBytes(int[] selector,int slot){
        int entrance=selector[8];
        var keep=new SortedSet<int>(LiveBytes??[]){0x254};
        void Range(int start,int count)=>keep.UnionWith(Enumerable.Range(start,count));
        switch(entrance){
            case 0: break;
            case 1:
                Range(0x18c,2);keep.Add(0x257);break;
            case 12:
                if(selector[5]!=0){Range(0x12c,16);Range(0x14c,4);}
                Range(0x158,16);Range(0x178,4);Range(0x188,8);keep.Add(0x257);
                break;
            case 23:
            case 29:
                foreach(int offset in new[]{8,16,24,48,56,88,96,104,112,128,152,176,184,192})Range(offset,2);
                Range(0xd0,16);Range(0x150,64);Range(0x25c,4);
                if(entrance==23)keep.Add(0x257);
                break;
            default:
                Require(LiveBytes is {Length:>0},"This entrance outfit needs a resolved costume switch.");
                break;
        }
        // The long coat also installs a separate sunglasses overlay. For
        // Sting, pin the bare face layer from the ring descriptor instead.
        if(entrance==23 && slot==9)keep.ExceptWith(Enumerable.Range(0x18c,4));
        // Steiner keeps only the silver glasses attached to the same coat.
        // Leave the coat mesh and cloth fields pinned to his ring model.
        if(entrance==23 && slot==8)return [0x18c,0x18d,0x18e,0x18f,0x254,0x257];
        return keep.ToArray();
    }
    // Music ID 0 alone falls back to RAW in stock Arcade. A folder theme
    // takes priority without changing crowd, effects or other wrestlers.
    static byte[] SilentEntrance(){
        const int rate=8000, bytes=90*rate*2;
        var wave=new byte[44+bytes];
        using var w=new BinaryWriter(new MemoryStream(wave));
        w.Write("RIFF"u8);w.Write(36+bytes);w.Write("WAVEfmt "u8);w.Write(16);
        w.Write((short)1);w.Write((short)1);w.Write(rate);w.Write(rate*2);
        w.Write((short)2);w.Write((short)16);w.Write("data"u8);w.Write(bytes);
        return wave;
    }
    internal void Write(string dir,ListPick row,bool nativeNone=false){
        var c=SharedStyle.WithSignature(row.Caw!,row.Name);
        var id=$"backlash_{c.Slot:00}";
        var profile=JsonNode.Parse(Unm.Metadata(id,row.Name,c.Short,"the_rock",["unused.w13w"]))!.AsObject();
        profile.Remove("wwe13_models");
        profile["weight"]=c.Pounds-100;profile["height"]=c.Height;profile["group"]="Backlash CAWs";
        profile["source"]=new JsonObject{["game"]="Backlash CAWs",["ordinal"]=c.Slot,["code"]=c.Slot.ToString("00")};
        var moves=SharedStyle.Entrance(row.Name,Convert.FromHexString(BaseMoves+c.PackedStats));
        CpuLogic.Read(moves);
        profile["moveset"]=Convert.ToHexString(moves);
        Require(c.Appearance is {Length:76} && c.Appearance.All(char.IsAsciiHexDigit),"Missing variant selector.");
        var look=Convert.FromHexString(c.Appearance).Select(b=>(int)b).ToArray();
        var other=AlternateLook?.Select(b=>(int)b).ToArray()??look;
        var selectors=new[]{look,other}.Concat(MoreTypes.Select(t=>t.Look.Select(b=>(int)b).ToArray())).ToList();
        if(selectors.Count==2)selectors.AddRange([look,look]);
        {
            // The stock look is used only to switch entrance pieces. Extended
            // Backlash head indices are unsafe in the stock parts tables.
            foreach(var selector in selectors){
                // Type 2 is the closest standalone entrance accessory in Preview 6.
                // Rev 1 keeps the silver frame on the long-coat selector instead.
                if(c.Slot==8 && selector[8]==2)selector[8]=23;
                foreach(int i in new[]{12,13,14,15,16,17,33,35,36,37})selector[i]=0;
                // Use a safe, explicitly entrance-free base for a static model.
                // Its actual hair, face and clothing come from the descriptor.
                if(selector[8]==0 && Alternate==null && LiveBytes==null)Array.Clear(selector);
                selector[12]=1;selector[14]=2;
            }
            profile["looks"]=JsonSerializer.SerializeToNode(selectors);
        }
        void Put(string name,byte[] data)=>SmoothExport.Write(dir,name,data);
        if(EntranceParts!=null){
            profile["rom_files_dir"]="entrance";
            foreach(var pair in EntranceParts)Put($"entrance/{pair.Key:X4}.bin",pair.Value);
        }
        profile["music"]=0;
        if(!nativeNone)Put("theme.wav",SilentEntrance());
        if(Movement!=null)foreach(var pair in Movement)Put("moves/"+pair.Key,pair.Value);
        Put("wrestler.json",JsonSerializer.SerializeToUtf8Bytes(profile));
        Put("moves.json",JsonSerializer.SerializeToUtf8Bytes(new{slots=c.Moves,abilities=c.Abilities}));
        // The game uses a unique photo to associate a loaded body with its folder.
        if(RingPortrait() is { } icon){
            Put("photo.png",Png.Encode(icon));
            Put("photo.bin",Unm.Portrait(icon));
        }else Put("photo.bin",Photo);
        if(Hires!=null)foreach(var pair in Hires)Put("hires/"+pair.Key,pair.Value);
        var files=new List<string>();
        object Costume(BacklashModel data,string descriptor,int[] selector){
            var keep=data.SwitchBytes(selector,c.Slot);
            Put("model/"+descriptor,data.Model);
            var fields=data.Fields.Where(f=>!keep.Contains(f[0]) && !keep.Contains(f[0]+1)).Select(f=>new[]{f[0],files.Count+f[1]}).ToArray();
            foreach(var part in data.Parts){
                var path=$"p{files.Count}.bin";files.Add(path);Put("model/"+path,part);
            }
            return new{descriptor,fields,keep};
        }
        var first=Costume(this,"c0.bin",look);
        var second=Alternate==null?first:Costume(Alternate,"c1.bin",other);
        var costumes=new[]{first,second,first,first};
        for(int i=0;i<MoreTypes.Length;i++)costumes[i+2]=Costume(MoreTypes[i].Model,$"c{i+2}.bin",selectors[i+2]);
        Put("model/model.json",JsonSerializer.SerializeToUtf8Bytes(new{files,costumes}));
    }
}
