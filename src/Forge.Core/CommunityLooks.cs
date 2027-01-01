using System.Text.Json;
using static Forge.Core.Formats;
namespace Forge.Core;

public sealed partial class BacklashRom {
    // The local pack holds only user-supplied colour-indexed artwork. Meshes,
    // UVs, native movement and the file headers always come from Preview 6.
    Dictionary<int,Dictionary<int,byte[]>>? localGear;
    Dictionary<int,byte[]>? Gear(int key){
        if(key is not (7 or 11 or 12 or 13 or 14 or 15 or 16 or 17))return null;
        if(localGear==null){
            string path=Path.Combine(SavedRoster.Folder,"CommunityLooks.json");
            if(!File.Exists(path))return null;
            Require(new FileInfo(path).Length<=2*1024*1024,"Oversized community texture set.");
            var pack=JsonSerializer.Deserialize<Dictionary<int,Dictionary<int,byte[]>>>(File.ReadAllBytes(path));
            Require(pack!=null && pack.All(e=>e.Key is 7 or 11 or 12 or 13 or 14 or 15 or 16 or 17 &&
                e.Value!=null && e.Value.All(p=>p.Key is >=1 and <=24 && p.Key is not (4 or 21) &&
                p.Value!=null && p.Value.Length==(p.Key is 9 or 10 or 17 or 18 ? 512 : 2048)+512)),
                "Invalid community texture set.");
            localGear=pack!;
        }
        return localGear.GetValueOrDefault(key);
    }
    static bool UseLayer(int key,int offset){
        // Keep the jeans and boots for street clothes, and the blond
        // front hair for The Prototype. Entrance selectors remain live.
        if(key is 15 or 17 && (offset<300 || offset is >=460 and <480))return true;
        if(key==14 && (offset is 536 or 552 or 588 or 590))return true;
        return offset is >=344 and <400;
    }
    static (Recipe,byte[][]) ApplyGear(int key,Recipe r,byte[] model,byte[][] parts,Dictionary<int,byte[]> gear){
        var fields=r.Fields.Where(f=>f[0]<224 || UseLayer(key,f[0])).Select(f=>f.ToArray()).ToArray();
        for(int i=224;i<596;i+=4)if(!UseLayer(key,i))Array.Clear(model,i,4);
        var files=parts.ToList();
        foreach(var (n,asset) in gear){
            var texture=fields.Single(f=>f[0]==8*n+2);
            var palette=fields.Single(f=>f[0]==8*n+4);
            var t=parts[texture[1]].ToArray();
            Require(t.Length==asset.Length-512+8 && t[2]==1,"Unexpected body texture layout.");
            asset.AsSpan(512).CopyTo(t.AsSpan(8));
            // Different limbs can share a ROM file but have different tattoos.
            texture[1]=files.Count;files.Add(t);
            palette[1]=files.Count;files.Add(asset[..512]);
        }
        return (r with{Fields=fields},files.ToArray());
    }
}
