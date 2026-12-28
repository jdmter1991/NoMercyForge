using System.Numerics;

namespace Forge.Core;

public static partial class Unm
{
    /// <summary>Combine a matching SYM entrance layer and body without changing the in-ring scene.</summary>
    public static Asset WithAccessories(Asset body, Asset outfit)
    {
        var main = body.Scene;
        var layer = outfit.Scene;
        Check(body.Source.Kind == "Wrestler" && outfit.Source.Kind == "Accessory" &&
              body.Source.Id.Length == 4 && outfit.Source.Id.Length == 4 &&
              body.Source.Id[..3] == outfit.Source.Id[..3] && body.Source.Archive == outfit.Source.Archive,
              "Select an accessory from the same SYM wrestler and archive.");
        var joints = main.Joints.ToList();
        var remap = new Dictionary<int, int>();
        // Secondary chains can share names without sharing parents. For example, the
        // shirt's kami00 is a chest boa while the body has head hair named kami00.
        int Rebind(int index)
        {
            if (remap.TryGetValue(index, out int prior)) return prior;
            Check((uint)index < (uint)layer.Joints.Length, "Invalid accessory skin.");
            var part = layer.Joints[index];
            string runtime = BoneName(part.Name,index);
            int dest;
            if (runtime.StartsWith("Bip ", StringComparison.Ordinal))
            {
                dest = Array.FindIndex(main.Joints, j => string.Equals(j.Name,part.Name,StringComparison.OrdinalIgnoreCase));
                Check(dest >= 0 && Vector3.Distance(main.Joints[dest].Bind.Translation,part.Bind.Translation) < 0.005f,
                      "Accessory landmark mismatch at " + part.Name);
            }
            else
            {
                Check(part.Parent >= 0 && part.Parent < index, "Accessory has no shared parent.");
                int parent = Rebind(part.Parent);
                dest = joints.Count;
                Check(dest < 1024, "Too many accessory joints.");
                joints.Add(part with { Name = $"layer_{index}_{part.Name}", Parent = parent });
            }
            remap.Add(index,dest);
            return dest;
        }

        Vertex[] added = layer.Vertices.Select(v => v with {
            Weights = v.Weights.Select(w => w with { Bone = Rebind(w.Bone) }).ToArray()
        }).ToArray();
        int offset = main.Vertices.Length;
        int groupOffset = main.Triangles.Max(t => t.Group)+1;
        Triangle[] faces = layer.Triangles.Select(t => new Triangle(t.A+offset, t.B+offset, t.C+offset,
            t.Material+main.TextureNames.Length,t.Group+groupOffset)).ToArray();
        string Key(string name) => "layer_" + name;
        var combined = new Scene(main.Name + "+" + outfit.Source.Id, joints.ToArray(),
            [..main.TextureNames, ..layer.TextureNames.Select(Key)], [..main.Vertices, ..added], [..main.Triangles, ..faces]);
        return body with { Scene = combined, Textures = [..body.Textures, ..outfit.Textures.Select(t => t with { Name = Key(t.Name) })] };
    }
}
