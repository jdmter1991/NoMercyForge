using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using static Forge.Core.Formats;
namespace Forge.Core;

// The resource contains editor selections and part IDs only. All meshes,
// palettes, textures, portraits and base moves are resolved locally.
public sealed partial class BacklashRom {
    sealed record Recipe(int[][] Body,int[][] Layers,int[][] Flags,int[][] Fields,int[] PartIds,int[] Live,int HairPalette);
    sealed record Book(SavedRoster Roster,Dictionary<int,Recipe> Recipes,Dictionary<int,string> Hashes);
    static readonly Lazy<Book> Source=new(()=>{
        using var s=typeof(BacklashRom).Assembly.GetManifestResourceStream("Forge.BacklashRecipes.json")!;
        return JsonSerializer.Deserialize<Book>(s)!;
    });
    public static SavedRoster Complete=>Source.Value.Roster;
    public static SavedRoster Bundled=>Complete with {Items=Complete.PersonalSlots()};
    readonly byte[] data;
    readonly Dictionary<int,byte[]> cache=new();
    readonly int table,origin;
    readonly string game;
    const int Count=32763;
    const string Preview6="C38CEE63440F5A114BDAB4E3760B79F7E770E145";
    readonly string version;
    internal bool Supported=>version is Preview6 or Preview3;
    const string Preview3="23D887D4E7EF7B684BB4DAB9283F92550B02A711";
    static int U(byte[] b,int at)=>BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(at));
    static int D(byte[] b,int at)=>BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(at));
    public static string? Locate(string? game){
        foreach(var root in new[]{game==null?null:Path.Combine(game,"roms"),Path.Combine(AppContext.BaseDirectory,"roms"),AppContext.BaseDirectory}){
            if(root==null || !Directory.Exists(root))continue;
            var choices=Directory.EnumerateFiles(root).Where(p=>Path.GetFileName(p).Contains("backlash",StringComparison.OrdinalIgnoreCase) && Path.GetExtension(p).ToLowerInvariant() is ".z64" or ".n64" or ".v64").ToArray();
            if(choices.Length==1)return choices[0];
            foreach(var file in choices){
                using var stream=File.OpenRead(file);
                if(stream.Length==79251451 && Convert.ToHexString(SHA1.HashData(stream))==Preview6)return file;
            }
        }
        return null;
    }
    public BacklashRom(string? path,string? target){
        game=target??"";
        if(string.IsNullOrWhiteSpace(path))path=Locate(target);
        Require(File.Exists(path),"Choose your WWF Backlash ROM for the personal CAWs or menu music.");
        Require(new FileInfo(path!).Length is >=0x2000000 and <=0x8000000,"Unexpected Backlash ROM size.");
        data=File.ReadAllBytes(path!);
        int swap=data[0] switch{0x37=>1,0x40=>3,_=>0};
        Require((swap==0 && data.Length==79251451) || data.Length%4==0,"Truncated Backlash ROM.");
        if(swap!=0)for(int i=0;i<data.Length;i++)if(i<(i^swap))(data[i],data[i^swap])=(data[i^swap],data[i]);
        Require(U(data,0)==0x8037 && Encoding.ASCII.GetString(data,32,20).Contains("BACKLASH",StringComparison.OrdinalIgnoreCase),"Select an unzipped WWF Backlash ROM, not the base game.");
        version=Convert.ToHexString(SHA1.HashData(data));
        Require(data.Length%4==0 || version==Preview6,"Truncated Backlash ROM.");
        table=version==Preview6?0x348a0fa:0x324583a;
        origin=version==Preview6?0x34d220:0x25c220;
        if(!ValidTable()){
            // A relocated table must still identify the same first files.
            table=data.AsSpan().IndexOf(new byte[]{0,0,0,1,0,0,15,175,0,0,24,65,0,0,24,108});
            Require(ValidTable(),"Unsupported Backlash file layout. Choose Preview 6 or 3.");
        }
    }
    bool ValidTable()=>table>=0 && table+4*(Count+1)<=data.Length && D(data,table)==1 && D(data,table+4)>1 && D(data,table+4)<0x10000;
    byte[] Part(int id){
        if(cache.TryGetValue(id,out var found))return found;
        Require(id>=1 && id<=Count && Source.Value.Hashes.ContainsKey(id),"Unknown Backlash part "+id);
        int off=table+4*(id-1),start=D(data,off),end=D(data,off+4)&~1;
        Require(start>=0 && end>start && end<=data.Length-origin && end-start<=131072,"Bad Backlash part range "+id);
        var raw=data.AsSpan(origin+(start&~1),end-(start&~1));
        byte[] part;
        if((start&1)!=0){
            Require(raw.Length>=4 && D(data,origin+(start&~1)) is >0 and <=65536,"Invalid packed Backlash part.");
            part=HoganChain.Expand(raw,D(data,origin+(start&~1)));
        }else part=raw.ToArray();
        Require((version==Preview6 && id is >=8595 and <=8606) || string.Equals(Convert.ToHexString(SHA256.HashData(part)),Source.Value.Hashes[id],StringComparison.OrdinalIgnoreCase),
            $"Backlash part {id} differs from Preview 3. Use a matching ROM.");
        return cache[id]=part;
    }
    StockRecords? stock;
    public BacklashModel Resolve(ListPick row){
        var c=row.Caw!;
        var r=Source.Value.Recipes[c.Slot];
        byte[] model=new byte[624];
        foreach(var layer in r.Body.Concat(r.Layers))
            for(int j=1;j<layer.Length;j++)BinaryPrimitives.WriteUInt16BigEndian(model.AsSpan(layer[0]+2*(j-1)),checked((ushort)layer[j]));
        foreach(var pair in r.Flags)model[pair[0]]=checked((byte)pair[1]);
        var parts=r.PartIds.Select(Part).ToArray();
        stock??=StockRecords.Discover(Path.Combine(game,"roms"))??throw new InvalidDataException("Choose the initialized game with its USA Rev 1 ROM for CAW base moves.");
        var moves=stock.Get("the_rock")!;
        var icon=Portrait(c,r,model);
        var result=new BacklashModel(model,r.Fields,parts,Unm.Portrait(icon),Convert.ToHexString(moves,0,184),
            LiveBytes:r.Live.Length==0?null:r.Live,PortraitRgba:icon.Rgba);
        result.Validate();return result;
    }
}
