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
        Require(id>=1 && id<=Count && (version==Preview6 || Source.Value.Hashes.ContainsKey(id)),"Unknown Backlash part "+id);
        int off=table+4*(id-1),start=D(data,off),end=D(data,off+4)&~1;
        Require(start>=0 && end>start && end<=data.Length-origin && end-start<=131072,"Bad Backlash part range "+id);
        var raw=data.AsSpan(origin+(start&~1),end-(start&~1));
        byte[] part;
        if((start&1)!=0){
            Require(raw.Length>=4 && D(data,origin+(start&~1)) is >0 and <=65536,"Invalid packed Backlash part.");
            part=HoganChain.Expand(raw,D(data,origin+(start&~1)));
        }else part=raw.ToArray();
        Require(version==Preview6 || string.Equals(Convert.ToHexString(SHA256.HashData(part)),Source.Value.Hashes[id],StringComparison.OrdinalIgnoreCase),
            $"Backlash part {id} differs from Preview 3. Use a matching ROM.");
        return cache[id]=part;
    }
    StockRecords? stock;
    public BacklashModel Resolve(ListPick row){
        var c=row.Caw!;
        var result=ResolveType(c, c.Slot);
        if(c.Slot==7){
            // Extra recipe keys describe costumes, never extra roster slots.
            byte[] Look(int i)=>NativeSelection.Get(7).Types[i].Skip(32).Take(38).Select(x=>checked((byte)x)).ToArray();
            result=result with{Alternate=ResolveType(c,15),AlternateLook=Look(1),
                MoreTypes=[(ResolveType(c,16),Look(2)),(ResolveType(c,17),Look(3))]};
            result.Validate();
        }
        return result;
    }
    BacklashModel ResolveType(CustomFighter c,int recipeKey){
        var r=Source.Value.Recipes[recipeKey];
        byte[] model=new byte[624];
        foreach(var layer in r.Body.Concat(r.Layers))
            for(int j=1;j<layer.Length;j++)BinaryPrimitives.WriteUInt16BigEndian(model.AsSpan(layer[0]+2*(j-1)),checked((ushort)layer[j]));
        foreach(var pair in r.Flags)model[pair[0]]=checked((byte)pair[1]);
        Dictionary<string,byte[]>? movement=null;
        if(c.Slot>=7){
            Require(version==Preview6,"Choose Preview 6 for the native wrestler designs.");
            var choice=NativeSelection.Get(c.Slot);
            movement=ReadMovement(choice.Style);
        }
        var parts=r.PartIds.Select(Part).ToArray();
        stock??=StockRecords.Discover(Path.Combine(game,"roms"))??throw new InvalidDataException("Choose the initialized game with its USA Rev 1 ROM for CAW base moves.");
        var moves=stock.Get("the_rock")!;
        // Work on copies so the decoded ROM parts remain reusable by other CAWs.
        if(recipeKey==8){
            int index=r.Fields.Single(f=>f[0]==592)[1];
            Require(r.PartIds[index]==8063 && parts[index].Length==1032,"Unexpected Steiner beard layout.");
            var beard=parts[index]=parts[index].ToArray();
            int blond=r.Fields.Single(f=>f[0]==594)[1];
            Require(r.PartIds[blond]==8064 && parts[blond].Length>=32,"Unexpected Steiner beard palette.");
            var tint=parts[blond]=parts[blond].ToArray();
            // The hair uses swatch 2 for most strands, but the beard
            // puts its broadest areas at 3. Match those dominant tones.
            var hair=Part(r.HairPalette);
            Require(hair.Length>=10,"Unexpected Steiner hair palette.");
            ReadOnlySpan<int> swatches=[1, 3, 2, 2];
            for(int i=0;i<swatches.Length;i++)
                hair.AsSpan(2*swatches[i],2).CopyTo(tint.AsSpan(i*2));
            // CI4, 32 pixels wide. Start below the lip, widen over the
            // chin, then taper at the seam. Keep the blond sides intact.
            ReadOnlySpan<byte> center = [6, 8, 9, 9, 10, 10, 9, 10, 10, 10, 9, 7];
            ReadOnlySpan<byte> edge =   [0, 0, 5, 6, 7, 8, 9, 9, 8, 7, 5, 0];
            for(int row=0;row<center.Length;row++){
                int pos=8+16*(51+row)+7;
                int inner=center[row], outer=edge[row];
                beard[pos]=(byte)((outer==0 ? beard[pos]&0xf0 : outer<<4)|inner);
                beard[pos+1]=(byte)((inner<<4)|(outer==0 ? beard[pos+1]&0x0f : outer));
            }
        }
        // Preview 6 black is selector 7. Rev 1 uses the identical palette
        // at selector 5 and treats selector 7 as red for the side hair.
        if(c.Slot>=7 && model[598]==7)model[598]=5;
        if(recipeKey==9){
            foreach(int index in r.Fields.Where(f=>f[0] is >=408 and <=424).Select(f=>f[1]).Distinct()){
                Require(r.PartIds[index] is 7849 or 7851,"Unexpected glove part.");
                var glove=parts[index]=parts[index].ToArray();
                for(int i=0;i<16;i++){
                    int col=U(glove,2*i);
                    if((col&1)==0)continue;
                    int v=(col>>11)/2;
                    BinaryPrimitives.WriteUInt16BigEndian(glove.AsSpan(i*2),(ushort)((v<<11)|(v<<6)|((v+1)<<1)|1));
                }
                glove.AsSpan(32).Clear();
            }
            // Preview 6 long tights have a brown untinted base. Resolve the
            // black swatch for every panel, preserving alpha and shading.
            foreach(int index in r.Fields.Where(f=>f[0] is 224 or 228 or 256 or 260 or 276 or 280).Select(f=>f[1]).Distinct()){
                Require(r.PartIds[index] is 6272 or 6274 or 6276,"Unexpected Sting tights.");
                var palette=parts[index]=parts[index].ToArray();
                for(int i=0;i<8;i++){
                    int v=7-i;
                    BinaryPrimitives.WriteUInt16BigEndian(palette.AsSpan(i*2),(ushort)((v<<11)|(v<<6)|((v+1)<<1)|1));
                }
                // Disable recolouring for this private copy of the palette.
                for(int i=32;i<palette.Length;i++)palette[i]=0;
            }
        }
        var gear=Gear(recipeKey);
        if(gear!=null)(r,parts)=ApplyGear(recipeKey,r,model,parts,gear);
        var icon=Portrait(c,r,model,parts);
        var result=new BacklashModel(model,r.Fields,parts,Unm.Portrait(icon),Convert.ToHexString(moves,0,184),
            LiveBytes:r.Live.Length==0?null:r.Live,PortraitRgba:icon.Rgba){Movement=movement};
        result.Validate();return result;
    }
}
