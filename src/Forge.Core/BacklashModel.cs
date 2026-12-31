using System.Text.Json;
using System.Text.Json.Nodes;
using static Forge.Core.Formats;
namespace Forge.Core;

// A personal snapshot of the Backlash costume after the game resolved its part
// tables. No PS2 model, runtime mod or HD folder is involved in this path.
public sealed record BacklashModel(byte[] Model,int[][] Fields,byte[][] Parts,byte[] Photo,string BaseMoves,
    BacklashModel? Alternate=null,Dictionary<string,byte[]>? Hires=null,byte[]? AlternateLook=null,
    int[]? LiveBytes=null,Dictionary<int,byte[]>? EntranceParts=null)
{
    internal void Validate(){
        Require(Model is {Length:0x270} && Model.AsSpan(0x268,4).IndexOfAnyExcept((byte)0)<0 &&
            Photo is {Length:2080} && BaseMoves is {Length:368} && BaseMoves.All(char.IsAsciiHexDigit),
            "Incomplete Backlash model, portrait or moves.");
        Require(Parts is {Length:<=160} && Parts.All(p=>p is {Length:>0 and <=65536}) &&
            Fields is {Length:<=160},"Invalid Backlash parts.");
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
    internal void Write(string dir,ListPick row){
        var c=row.Caw!;
        var id=$"backlash_{c.Slot:00}";
        var profile=JsonNode.Parse(Unm.Metadata(id,row.Name,c.Short,"the_rock",["unused.w13w"]))!.AsObject();
        profile.Remove("wwe13_models");
        profile["weight"]=c.Pounds-100;profile["height"]=c.Height;profile["group"]="Backlash CAWs";
        profile["source"]=new JsonObject{["game"]="Backlash CAWs",["ordinal"]=c.Slot,["code"]=c.Slot.ToString("00")};
        var moves=BaseMoves+c.PackedStats;
        CpuLogic.Read(Convert.FromHexString(moves));
        profile["moveset"]=moves.ToUpperInvariant();
        if(Alternate!=null || LiveBytes!=null){
            var look=Convert.FromHexString(c.Appearance).Select(b=>(int)b).ToArray();
            Require(look.Length==38,"Missing variant selector.");
            var other=AlternateLook?.Select(b=>(int)b).ToArray()??look;
            // The stock look is used only to switch entrance pieces. Extended
            // Backlash head indices are unsafe in the stock parts tables.
            foreach(var selector in new[]{look,other}){
                foreach(int i in new[]{12,13,14,15,16,17,33,35,36,37})selector[i]=0;
                selector[12]=1;selector[14]=2;
            }
            profile["looks"]=JsonSerializer.SerializeToNode(new[]{look,other,look,look});
        }
        void Put(string name,byte[] data)=>SmoothExport.Write(dir,name,data);
        if(EntranceParts!=null){
            profile["rom_files_dir"]="entrance";
            foreach(var pair in EntranceParts)Put($"entrance/{pair.Key:X4}.bin",pair.Value);
        }
        Put("wrestler.json",JsonSerializer.SerializeToUtf8Bytes(profile));
        Put("moves.json",JsonSerializer.SerializeToUtf8Bytes(new{slots=c.Moves,abilities=c.Abilities}));
        // The game uses a unique photo to associate a loaded body with its folder.
        Put("photo.bin",Photo);
        if(Hires!=null)foreach(var pair in Hires)Put("hires/"+pair.Key,pair.Value);
        var files=new List<string>();
        object Costume(BacklashModel data,string descriptor){
            Put("model/"+descriptor,data.Model);
            var fields=data.Fields.Select(f=>new[]{f[0],files.Count+f[1]}).ToArray();
            foreach(var part in data.Parts){
                var path=$"p{files.Count}.bin";files.Add(path);Put("model/"+path,part);
            }
            return new{descriptor,fields,keep=new[]{0x254}.Concat(data.LiveBytes??[]).Distinct().ToArray()};
        }
        var first=Costume(this,"c0.bin");
        var second=Alternate==null?first:Costume(Alternate,"c1.bin");
        Put("model/model.json",JsonSerializer.SerializeToUtf8Bytes(new{files,costumes=new[]{first,second,first,first}}));
    }
}
