using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Forge.Core;

/// <summary>A generated two-joint quad with a blended run, a rigid run and one strip.</summary>
public static class GeometryTests
{
    private static void Put(byte[] bytes, int p, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(p), value);

    private static byte[] Quad()
    {
        const int joints = 824, labels = 984, model = 1000;
        var b = new byte[model + 32];
        void I(int p, int x) => Put(b, p, x);
        void Ptr(int p, int x) => I(p, x-8);
        void F(int p, float x) => I(p, BitConverter.SingleToInt32Bits(x));
        void Text(int p, string s) => Encoding.ASCII.GetBytes(s).CopyTo(b, p);
        Text(0, "YOBJ"); I(4, b.Length-8); I(12, b.Length-8);
        I(24, 1); I(28, 2); I(32, 1); Ptr(36, 72); Ptr(40, joints); Ptr(44, labels); Ptr(48, model);
        I(52, 1);
        I(72, 2); I(76, 1); Ptr(80, 136); Ptr(84, 424);
        Ptr(96, 200); Ptr(100, 376); I(104, 10); I(108, 3); I(112, 4);
        I(136, 2); I(140, 2); Ptr(144, 232); Ptr(148, 312); I(152, 1); I(156, 2);
        I(168, 2); I(172, 1); Ptr(176, 264); Ptr(180, 344); I(184, 2);
        I(228, 0x6c040000); I(308, 0x6c0400a0); I(388, 0x6c020280);
        F(392, .25f); F(396, .75f); F(408, .5f); F(412, .5f);
        I(620, 1); Ptr(624, 632); Ptr(628, 648);
        I(632, 3); I(636, 3); I(640, 4); Ptr(644, 680);
        I(660, 0x6c098000); I(664, 0x8004);
        for (int i = 0; i < 4; ++i)
        {
            F(232+i*16, i%2); F(236+i*16, -(i/2)); F(244+i*16, 1); F(320+i*16, -1);
            F(680+i*32, i%2); F(684+i*32, i/2); F(688+i*32, 1); I(692+i*32, i);
            for (int c = 0; c < 4; ++c) F(696+i*32+c*4, 1);
        }
        Text(joints, "base"); I(joints+48, -1);
        Text(joints+80, "tip"); F(joints+80+20, -1); I(joints+80+48, 0);
        Text(labels, "paint"); Text(model, "quad");
        return b;
    }

    public static void Run()
    {
        static void Check(bool success, string what)
        {
            if (!success) throw new InvalidOperationException("Geometry regression in " + what);
        }

        byte[] source = Quad();
        var scene = SymMesh.Decode(source);
        Check(scene.Name == "quad" && scene.Vertices.Length == 4 && scene.Triangles.Length == 2, "quad");
        Check(scene.Triangles[0] == new Triangle(0, 1, 2, 0, 0) &&
              scene.Triangles[1] == new Triangle(2, 1, 3, 0, 0), "strip winding");
        Check(scene.Vertices[2].Position == Vector3.UnitY && scene.Vertices[2].Normal == Vector3.UnitZ &&
              scene.Vertices[3].UV == Vector2.One && scene.Vertices[1].Color == Vector4.One, "attributes");
        Check(scene.Vertices[0].Weights.SequenceEqual(new[] { new Influence(0, .25f), new Influence(1, .75f) }) &&
              scene.Vertices[3].Weights.Single() == new Influence(1, 1), "palette bases");
        Check(scene.Joints[1].Bind.Translation == Vector3.UnitY, "joint orientation");
        foreach (var vertex in scene.Vertices)
        {
            Vector3 point = Vector3.Zero;
            foreach (var pair in vertex.Weights)
            {
                var joint = scene.Joints[pair.Bone];
                point += pair.Weight * Vector3.Transform(vertex.Position, joint.InverseBind * joint.Bind);
            }
            Check(Vector3.Distance(vertex.Position, point) < 1e-6f, "neutral bind reconstruction");
        }

        var merged = Quad();
        Put(merged, 156, 1);
        Check(SymMesh.Decode(merged).Vertices[0].Weights.Single() == new Influence(0, 1), "merge weights");
        foreach (var (position, bad) in new[] {
            (4, int.MaxValue), (36, 0), (40, 64), (80, 64), (84, 200), (152, 3),
            (228, 0), (232, 0x7fc00000), (388, 0), (396, 0), (644, 0), (692, 4), (872, 1) })
        {
            byte[] copy = Quad();
            Put(copy, position, bad);
            try { SymMesh.Decode(copy); }
            catch (InvalidDataException) { continue; }
            throw new InvalidOperationException($"YOBJ accepted corruption at {position}");
        }

        List<Surface> surfaces = [new Surface("paint", 1, 1, [80, 110, 150, 255])];
        // Two opaque materials share a pass. Duplicate strip vertices may be welded,
        // but coincident vertices with different skin or atlas coordinates must survive.
        string[] names = ["root","koshi","mune","kubi","atama","l_ninoude","r_ninoude",
            "l_kote","r_kote","l_te","r_te","l_momo","r_momo","l_sune","r_sune","l_ashi","r_ashi"];
        var joints = names.Select((name,i) => {
            Vector3 p = new(name.StartsWith("l_") ? 1 : 0, name == "atama" ? 1 : 0, 0);
            return new Joint(name, i == 0 ? -1 : 0, Matrix4x4.CreateTranslation(p), Matrix4x4.CreateTranslation(-p));
        }).ToArray();
        Vertex V(float x, float y, int bone) => new(new(x,y,0), Vector3.UnitZ, new(x,y+1), Vector4.One, [new(bone,1)]);
        var rig = new Scene("compact", joints, ["paint","trim"],
            [V(0,-1,15),V(1,-1,15),V(0,0,15),V(0,-1,15),V(1,-1,16)],
            [new(0,1,2,0,0),new(3,4,2,0,1),new(0,1,2,1,2)]);
        var model = Unm.Model(rig, [surfaces[0], surfaces[0] with { Name="trim" }]);
        using var data = new BinaryReader(new MemoryStream(model));
        data.BaseStream.Position = 12;
        for (int i=0;i<2;i++) data.ReadBytes(data.ReadInt32()*data.ReadInt32()*4);
        int bones = data.ReadInt32();
        for (int i=0;i<bones;i++) data.ReadBytes(data.ReadByte()+28);
        Check(data.ReadInt32()==7, "only exact duplicates welded");
        data.ReadBytes(7*50);
        Check(data.ReadInt32()==9, "preserved triangle count");
        var ix = Enumerable.Range(0,9).Select(_=>data.ReadInt32()).ToArray();
        Check(ix[0]==ix[3] && ix[1]!=ix[4] && ix[0]!=ix[6], "preserved skin and atlas seams");
        Check(data.ReadInt32()==1 && data.ReadUInt16()==0 && data.ReadInt32()==0 && data.ReadInt32()==9,
            "one contiguous opaque pass");
        byte[] glb = Glb.Export(scene, surfaces);
        Check(glb.SequenceEqual(Glb.Export(scene, surfaces)), "deterministic GLB");
        int Word(int i) => BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(i));
        Check(Word(0) == 0x46546c67 && Word(4) == 2 && Word(8) == glb.Length && Word(16) == 0x4e4f534a, "GLB header");
        using var doc = JsonDocument.Parse(glb.AsMemory(20, Word(12)));
        var root = doc.RootElement;
        int offset = 20 + Word(12);
        Check(Word(offset+4) == 0x004e4942 && Word(offset)+offset+8 == glb.Length, "binary chunk");
        Check(root.GetProperty("skins")[0].GetProperty("joints").GetArrayLength() == 2 &&
              root.GetProperty("images")[0].GetProperty("mimeType").GetString() == "image/png", "skin and PNG");
        foreach (var view in root.GetProperty("bufferViews").EnumerateArray())
        {
            int p = view.GetProperty("byteOffset").GetInt32(), len = view.GetProperty("byteLength").GetInt32();
            Check(p % 4 == 0 && p >= 0 && len > 0 && p + len <= Word(offset), "buffer views");
        }
    }
}
