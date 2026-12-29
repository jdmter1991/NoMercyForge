using System.Numerics;
using System.Text.Json;
using static Forge.Core.Formats;

namespace Forge.Core;

internal static partial class SmoothModel
{
    internal sealed record Layer(int Bone,byte[] Mesh,int Faces);

    // WithAccessories appends the garment after the body. The W13W writer sorts material
    // passes, so peel each pass separately and check the matching body before exporting.
    internal static Layer[] Layers(byte[] ring,byte[]? entrance)
    {
        if(entrance==null)return [];
        var body=Decode(ring).Scene;
        var asset=Decode(entrance);
        var scene=asset.Scene;
        var rig=new Rig(scene);
        List<Triangle> extra=[];
        for(int slot=0;slot<=1;slot++){
            var orig=body.Triangles.Where(t=>t.Material==slot).ToArray();
            var full=scene.Triangles.Where(t=>t.Material==slot).ToArray();
            Require(full.Length>=orig.Length,"Incomplete entrance mesh.");
            for(int i=0;i<orig.Length;i++){
                var a=orig[i];var b=full[i];
                bool Same(int j,int k)=>Vector3.DistanceSquared(body.Vertices[j].Position,scene.Vertices[k].Position)<0.0001f;
                Require(Same(a.A,b.A)&&Same(a.B,b.B)&&Same(a.C,b.C),"Entrance and ring outfits do not match.");
            }
            extra.AddRange(full.Skip(orig.Length));
        }
        Require(extra.Count is >0 and <=40000,"No usable entrance geometry.");
        // Flat feather cards must keep their original width. Expand only connected
        // clothing that wraps the torso, leaving a little room for the flexing spine.
        var linked=ConnectedFaces(scene,extra);
        var parts=body.Triangles.Select(new Rig(body).Owner).ToHashSet();
        int Anchor(Triangle t){
            int owner=rig.Owner(t);
            int bone=owner switch{
                5=>5,9=>11,17=>16,11 or 12 or 16 or 19=>owner,
                6 or 7 or 8 or 13 or 14 or 15=>1,_=>3
            };
            return parts.Contains(bone)?bone:parts.Contains(3)?3:parts.Order().First();
        }
        List<Layer> result=[];
        foreach(var group in extra.GroupBy(Anchor).OrderBy(g=>g.Key)){
            var vertices=new List<Vertex>();
            var cache=new Dictionary<int,int>();
            int Add(int i){
                if(cache.TryGetValue(i,out int index))return index;
                var v=scene.Vertices[i];
                var pos=rig.Point(v);
                if(group.Key==3 && linked.Contains(i)){
                    pos.X*=1.05f+MathF.Max(0,54-pos.Y)*.0016f;
                    pos.Z*=1.14f+MathF.Max(0,48-pos.Y)*.005f;
                }
                // Coordinates are already in the current HD bone space. The native
                // matrix carries 1/16 and the neutral accessory pose flips X and Y.
                index=vertices.Count;
                vertices.Add(v with { Position=pos*new Vector3(-16,-16,16),
                    Normal=rig.Normal(v)*new Vector3(-1,-1,1),Weights=[new Influence(0,1)] });
                cache[i]=index;
                return index;
            }
            var faces=group.Select(t=>new Triangle(Add(t.A),Add(t.B),Add(t.C),t.Material,t.Group)).ToArray();
            var joint=new Joint("Bip Pelvis",-1,Matrix4x4.Identity,Matrix4x4.Identity);
            var piece=new Scene("Entrance",[joint],scene.TextureNames,vertices.ToArray(),faces);
            result.Add(new(group.Key,Unm.RigidLayer(piece,asset.Textures),faces.Length));
        }
        return result.ToArray();
    }

    static HashSet<int> ConnectedFaces(Scene scene,List<Triangle> faces){
        int[] root=Enumerable.Range(0,faces.Count).ToArray();
        int Find(int i){
            while(root[i]!=i){root[i]=root[root[i]];i=root[i];}
            return i;
        }
        var seen=new Dictionary<Vector3,int>();
        for(int i=0;i<faces.Count;i++)foreach(int j in Corners(faces[i])){
            var key=Vector3.Round(scene.Vertices[j].Position*100);
            if(seen.TryGetValue(key,out int k))root[Find(k)]=Find(i);
            else seen[key]=i;
        }
        var cloth=new HashSet<int>();
        foreach(var cluster in Enumerable.Range(0,faces.Count).GroupBy(Find)){
            if(cluster.Count()<24)continue;
            var ids=cluster.SelectMany(i=>Corners(faces[i])).Distinct().ToArray();
            var pos=ids.Select(i=>scene.Vertices[i].Position).ToArray();
            if(pos.Min(p=>p.X)<-10 && pos.Max(p=>p.X)>10 && pos.Min(p=>p.Z)<-5 &&
               pos.Max(p=>p.Z)>5 && pos.Max(p=>p.Y)-pos.Min(p=>p.Y)>20)
                cloth.UnionWith(ids);
        }
        return cloth;
    }
}

internal sealed class SmoothWardrobe
{
    // Actor poses occupy the first eight of the client's 32 channels. The others
    // stay in the neutral bind pose. Keep each independent piece on its own channel.
    internal const int Capacity=24;
    internal static uint Payload(int registration)=>(uint)(((32-registration)<<24)|(1<<16)|(registration<<4));
    internal int Count{get;private set;}
    static readonly byte[] Empty=Convert.FromHexString("57333157010000000000803F"+new string('0',64));

    public Dictionary<int,uint> Register(string root,List<string> hidden,SmoothModel.Layer[] pieces){
        Require(Count+pieces.Length<=Capacity,"Too many entrance attachments for this roster.");
        Dictionary<int,uint> payloads=[];
        foreach(var layer in pieces){
            int registration=++Count;
            string id=$"forge_layer_{registration:D2}";
            string dir=Path.Combine(root,"Wardrobe",id);
            // Profiles sort in registration order. Only these hidden profiles use the
            // common model renderer. They consume no HD slots or additional body draws.
            var profile=new{id,name="LAYER",short_name="LAYER",based_on="the_rock",@class="wrestler",
                wwe13_models=new[]{"off.w13w"},entrance_model="gear.w13w"};
            SmoothExport.Write(dir,"wrestler.json",JsonSerializer.SerializeToUtf8Bytes(profile));
            SmoothExport.Write(dir,"gear.w13w",layer.Mesh);
            SmoothExport.Write(dir,"off.w13w",Empty);
            hidden.Add(id);

            payloads.Add(layer.Bone,Payload(registration));
        }
        return payloads;
    }
}
