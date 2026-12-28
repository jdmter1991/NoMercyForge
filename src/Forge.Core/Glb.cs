using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Forge.Core;

/// <summary>Local GLB 2.0 inspection export, with embedded PNGs and a native-source skin.</summary>
public static class Glb
{
    // System.Numerics stores the transpose of glTF's column-vector transform.
    // Writing its rows in sequence gives glTF's column-major representation.
    private static float[] Matrix(Matrix4x4 m) =>
    [
        m.M11,m.M12,m.M13,m.M14, m.M21,m.M22,m.M23,m.M24,
        m.M31,m.M32,m.M33,m.M34, m.M41,m.M42,m.M43,m.M44
    ];

    public static byte[] Export(Scene scene, List<Surface> textures)
    {
        if (scene.Vertices.Length == 0 || scene.Triangles.Length == 0 || scene.Joints.Length is < 1 or > 65535)
            throw new InvalidDataException("A skinned scene with triangles is required.");

        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, Encoding.UTF8, true);
        var views = new List<object>();
        var accessors = new List<object>();
        int View(Action write, int? target = null)
        {
            long start = buffer.Position;
            write();
            views.Add(new { buffer = 0, byteOffset = start, byteLength = buffer.Position - start, target });
            while (buffer.Position % 4 != 0) writer.Write((byte)0);
            return views.Count - 1;
        }
        int Accessor(int view, int componentType, int count, string type, float[]? min = null, float[]? max = null)
        {
            accessors.Add(new { bufferView = view, componentType, count, type, min, max });
            return accessors.Count - 1;
        }
        void V3(Vector3 v) { writer.Write(v.X); writer.Write(v.Y); writer.Write(v.Z); }
        int Attribute(string type, Action<Vertex> write, int format = 5126, float[]? min = null, float[]? max = null)
        {
            int view = View(() => { foreach (var vertex in scene.Vertices) write(vertex); }, 34962);
            return Accessor(view, format, scene.Vertices.Length, type, min, max);
        }

        Vector3 lo = new(float.PositiveInfinity), hi = new(float.NegativeInfinity);
        foreach (var vertex in scene.Vertices)
        {
            lo = Vector3.Min(lo, vertex.Position);
            hi = Vector3.Max(hi, vertex.Position);
            if (vertex.Weights.Length is < 1 or > 4 ||
                vertex.Weights.Any(w => (uint)w.Bone >= scene.Joints.Length || !float.IsFinite(w.Weight) || w.Weight < 0) ||
                Math.Abs(vertex.Weights.Sum(w => w.Weight) - 1f) > 1e-4f)
                throw new InvalidDataException("Invalid skin influences in GLB export.");
        }

        var attributes = new
        {
            POSITION = Attribute("VEC3", v => V3(v.Position), min: [lo.X,lo.Y,lo.Z], max: [hi.X,hi.Y,hi.Z]),
            NORMAL = Attribute("VEC3", v => V3(Vector3.Normalize(v.Normal))),
            TEXCOORD_0 = Attribute("VEC2", v => { writer.Write(v.UV.X); writer.Write(v.UV.Y); }),
            COLOR_0 = Attribute("VEC4", v => {
                var c = Vector4.Clamp(v.Color, Vector4.Zero, Vector4.One);
                for (int i = 0; i < 4; ++i) writer.Write(c[i]);
            }),
            JOINTS_0 = Attribute("VEC4", v => {
                for (int i = 0; i < 4; ++i) writer.Write((ushort)(i < v.Weights.Length ? v.Weights[i].Bone : 0));
            }, 5123),
            WEIGHTS_0 = Attribute("VEC4", v => {
                for (int i = 0; i < 4; ++i) writer.Write(i < v.Weights.Length ? v.Weights[i].Weight : 0f);
            })
        };
        int inverseBindMatrices = Accessor(View(() =>
        {
            foreach (var joint in scene.Joints)
                foreach (float f in Matrix(joint.InverseBind)) writer.Write(f);
        }), 5126, scene.Joints.Length, "MAT4");

        var primitives = new List<object>();
        foreach (var batch in scene.Triangles.GroupBy(t => (t.Group, t.Material)))
        {
            int material = batch.Key.Material;
            if ((uint)material >= scene.TextureNames.Length) throw new InvalidDataException("Invalid material slot.");
            int view = View(() => {
                foreach (var t in batch)
                {
                    if ((uint)t.A >= scene.Vertices.Length || (uint)t.B >= scene.Vertices.Length ||
                        (uint)t.C >= scene.Vertices.Length) throw new InvalidDataException("Invalid triangle.");
                    writer.Write(t.A); writer.Write(t.B); writer.Write(t.C);
                }
            }, 34963);
            int indices = Accessor(view, 5125, checked(batch.Count()*3), "SCALAR");
            primitives.Add(new { attributes, indices, material, mode = 4, extras = new { sourceGroup = batch.Key.Group } });
        }

        var images = new List<object>();
        var gltfTextures = new List<object>();
        var materials = new List<object>();
        var slots = new Dictionary<Surface, (int Image, string Alpha)>();
        bool useSlots = textures.Count == scene.TextureNames.Length &&
            textures.Select(t => t.Name).SequenceEqual(scene.TextureNames, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < scene.TextureNames.Length; ++i)
        {
            string key = scene.TextureNames[i];
            Surface? surface = useSlots ? textures[i] :
                textures.FirstOrDefault(t => t.Name == key) ??
                textures.FirstOrDefault(t => string.Equals(t.Name, key, StringComparison.OrdinalIgnoreCase));
            object? baseColorTexture = null;
            string alphaMode = "OPAQUE";
            if (surface != null)
            {
                if (!slots.TryGetValue(surface, out var item))
                {
                    if (surface.Width <= 0 || surface.Height <= 0 ||
                        (long)surface.Width*surface.Height*4 != surface.Rgba.Length)
                        throw new InvalidDataException("Invalid surface size.");
                    for (int p = 3; p < surface.Rgba.Length; p += 4)
                    {
                        byte a = surface.Rgba[p];
                        if (a == 0) alphaMode = "MASK";
                        else if (a != 255) { alphaMode = "BLEND"; break; }
                    }
                    item = (images.Count, alphaMode);
                    int bufferView = View(() => writer.Write(Png.Encode(surface)));
                    images.Add(new { name = surface.Name, bufferView, mimeType = "image/png" });
                    gltfTextures.Add(new { source = item.Image });
                    slots.Add(surface, item);
                }
                baseColorTexture = new { index = item.Image };
                alphaMode = item.Alpha;
            }
            materials.Add(new {
                name = key, doubleSided = true, alphaMode,
                pbrMetallicRoughness = new { baseColorTexture, metallicFactor = 0f, roughnessFactor = 1f }
            });
        }

        var children = Enumerable.Range(0, scene.Joints.Length).ToLookup(i => scene.Joints[i].Parent, i => i + 2);
        var nodes = new List<object> {
            new { name = scene.Name, mesh = 0, skin = 0 },
            new { name = "SYM skeleton", children = children[-1].ToArray() }
        };
        for (int i = 0; i < scene.Joints.Length; ++i)
        {
            Joint joint = scene.Joints[i];
            if (joint.Parent < -1 || joint.Parent >= i) throw new InvalidDataException("Invalid joint hierarchy.");
            Matrix4x4 local = joint.Parent < 0 ? joint.Bind : joint.Bind * scene.Joints[joint.Parent].InverseBind;
            nodes.Add(new { name = joint.Name, matrix = Matrix(local), children = children.Contains(i) ? children[i].ToArray() : null });
        }

        var document = new {
            asset = new { version = "2.0", generator = "NoMercyForge" },
            scene = 0, scenes = new[] { new { nodes = new[] { 0, 1 } } }, nodes,
            skins = new[] { new { inverseBindMatrices, skeleton = 1, joints = Enumerable.Range(2, scene.Joints.Length).ToArray() } },
            meshes = new[] { new { name = scene.Name, primitives } },
            materials, images = images.Count == 0 ? null : images,
            textures = gltfTextures.Count == 0 ? null : gltfTextures,
            buffers = new[] { new { byteLength = buffer.Length } }, bufferViews = views, accessors
        };
        var json = JsonSerializer.SerializeToUtf8Bytes(document,
            new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
        int padded = (json.Length+3) & ~3;
        int total = checked(28 + padded + (int)buffer.Length);
        using var output = new MemoryStream(total);
        using var file = new BinaryWriter(output);
        file.Write(0x46546c67); file.Write(2); file.Write(total);
        file.Write(padded); file.Write(0x4e4f534a); file.Write(json);
        for (int i = json.Length; i < padded; ++i) file.Write((byte)32);
        file.Write((int)buffer.Length); file.Write(0x004e4942);
        buffer.WriteTo(output);
        return output.ToArray();
    }
}
