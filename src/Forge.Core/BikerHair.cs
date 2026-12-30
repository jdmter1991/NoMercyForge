using System.Numerics;
using static Forge.Core.Formats;

namespace Forge.Core;

public sealed partial class Catalog
{
    public bool LongBikerHair {get;set;}=true;

    // 0340 uses a different skeleton. Copy only its strands and their parent
    // chains. The other models keep their own scalp, face, neck and headgear.
    Asset BikerHair(Asset body)
    {
        var donor=Decode(Find("0340"));
        var source=donor.Scene;
        var target=body.Scene;
        int from=Array.FindIndex(source.Joints,j=>j.Name=="atama");
        int to=Array.FindIndex(target.Joints,j=>j.Name=="atama");
        Require(from>=0 && to>=0,"Missing biker head joint.");
        // The biker models have different head pivots. Align the eye geometry in bind space.
        static Vector3 Eyes(Scene scene){
            var bounds=scene.Triangles.Where(t=>scene.TextureNames[t.Material].Equals("Ut_Eye",StringComparison.OrdinalIgnoreCase))
                .SelectMany(t=>new[]{t.A,t.B,t.C}).Select(i=>scene.Vertices[i].Position).ToArray();
            Require(bounds.Length>0,"Missing biker eye landmarks.");
            return (bounds.Aggregate(Vector3.Min)+bounds.Aggregate(Vector3.Max))*.5f;
        }
        var shift=Eyes(target)-Eyes(source);
        Require(shift.Length()<.15f,"Biker head landmark mismatch.");
        var joints=target.Joints.ToList();
        var bones=new Dictionary<int,int>{{from,to}};
        int Bind(int index){
            if(bones.TryGetValue(index,out int prior))return prior;
            Require(index>=0 && index<source.Joints.Length,"Invalid hair chain.");
            var bone=source.Joints[index];
            Require(bone.Name.StartsWith("kami",StringComparison.Ordinal) && bone.Parent<index,"Unexpected hair parent.");
            int parent=Bind(bone.Parent);
            var bind=bone.Bind*Matrix4x4.CreateTranslation(shift);
            Require(Matrix4x4.Invert(bind,out var inverse),"Invalid hair bind.");
            bones[index]=joints.Count;
            joints.Add(new Joint(bone.Name,parent,bind,inverse));
            return bones[index];
        }
        var vertices=target.Vertices.ToList();
        var indices=new Dictionary<int,int>();
        int Copy(int i){
            if(indices.TryGetValue(i,out int prior))return prior;
            var v=source.Vertices[i];
            indices[i]=vertices.Count;
            var point=v.Position+shift;
            if(body.Source.Id=="0300"){
                // Tuck the roots under the bandana while leaving the ends full length.
                float tuck=Math.Clamp((point.Y-8.45f)/1.25f,0f,1f);
                point.X*=1f-.21f*tuck;
                point.Y-=.25f*tuck;
            }
            vertices.Add(v with{Position=point,Weights=v.Weights.Select(w=>w with{Bone=Bind(w.Bone)}).ToArray()});
            return indices[i];
        }
        var faces=target.Triangles.ToList();
        var textures=body.Textures.ToList();
        var names=target.TextureNames.ToList();
        int group=faces.Max(t=>t.Group)+1;
        foreach(string name in new[]{"UT_Hair1","UT_Hair2","UT_HeadTop"}){
            if(name=="UT_HeadTop" && body.Source.Id=="0300")continue;
            int mat=Array.IndexOf(source.TextureNames,name);
            Require(mat>=0,"Missing biker hair layer.");
            int added=names.Count;
            names.Add(name);
            textures.Add(donor.Textures.Single(t=>t.Name==name));
            foreach(var t in source.Triangles.Where(t=>t.Material==mat))
                faces.Add(new Triangle(Copy(t.A),Copy(t.B),Copy(t.C),added,group+t.Group));
        }
        return body with{Scene=new Scene(target.Name,joints.ToArray(),names.ToArray(),vertices.ToArray(),faces.ToArray()),Textures=textures};
    }
}
