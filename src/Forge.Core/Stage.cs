using System.Numerics;
using System.Text;
using static Forge.Core.Formats;

namespace Forge.Core;

public sealed record StagePreview(Asset Asset, int[] Included, int[] AlternateFrames,
    int[] Review, string[] MissingTextures);

/// <summary>Static surroundings in source coordinates. No collision or match activation.</summary>
public static class Stage
{
    public static string PainLabel(string id)=>"HCTP • "+(id switch{
        "0000" or "0001" or "0008" or "0029"=>"SmackDown!",
        "0004" or "0005" or "0039"=>"RAW",
        "0010"=>"SummerSlam",
        "0015"=>"Royal Rumble",
        "0016"=>"No Way Out",
        "0017"=>"WrestleMania",
        "0018"=>"Backlash",
        "0019"=>"Judgment Day",
        "0024"=>"Bad Blood",
        "0031"=>"Parking area",
        "0033"=>"Street",
        "0034"=>"Station",
        "0040" or "0050" or "0051"=>"Office",
        "0041"=>"Interview area",
        "0054"=>"Black placeholder",
        _=>"Stage"
    })+"  "+id;

    internal static Dictionary<int,HashSet<string>> Flags(byte[] source)
    {
        Require(source.Length <= 65536, "Oversized stage draw table");
        var result = new Dictionary<int, HashSet<string>>();
        foreach (var line in Encoding.ASCII.GetString(source).Split('\n'))
        {
            var fields = line.Split("//", 2)[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length > 1 && int.TryParse(fields[0], out int id))
                result[id] = new HashSet<string>(fields.Skip(1), StringComparer.Ordinal);
        }
        return result;
    }

    public static Asset Assemble(Catalog catalog, Entry entry) => Review(catalog, entry).Asset;

    public static StagePreview Review(Catalog catalog, Entry entry)
    {
        Require(entry.Group == "STG" || entry.Kind == "Export", "Expected an STG entry");
        var data = catalog.Raw(entry);
        var members = Members(data);
        Require(members.Count <= 1024, "Stage member budget exceeded");
        int budget = 96 * 1024 * 1024;

        byte[] Read(int id)
        {
            var bytes = data[members[id]];
            if (bytes.AsSpan().StartsWith("BPE "u8))
                Require(bytes.Length >= 16 && I32(bytes, 12) <= budget, "Stage decompression budget exceeded");
            var expanded = Expand(bytes);
            budget -= expanded.Length;
            Require(budget >= 0, "Stage size budget exceeded");
            return expanded;
        }

        // STG 0021 puts the bank in member zero. On other stages zero can be a model.
        int bank = members.ContainsKey(200) ? 200 : 0;
        Require(members.ContainsKey(bank), "Missing stage texture bank");
        var textureBank = Read(bank);
        var textures = SymTexture.DecodeRaw(textureBank);
        var flags = members.ContainsKey(50001) ? Flags(Read(50001)) : [];
        var included = new List<int>();
        var review = new List<int>();
        var held = new HashSet<int>();
        var selected = new HashSet<int>();

        // Text schedules are alternating member ID and duration. Use only the first
        // frame in a sequence so overlapping crowd or lighting frames do not stack.
        foreach (int id in members.Keys.Where(i => i is >= 60010 and < 60100))
        {
            byte[] schedule = Read(id);
            Require(schedule.Length < 4096, "Stage schedule too long");
            string[] words = Encoding.ASCII.GetString(schedule).TrimEnd('\0')
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2 || words.Length % 2 != 0) continue;
            for (int i = 0; i < words.Length; i += 2)
            {
                if (!int.TryParse(words[i], out int key) || !members.ContainsKey(key) ||
                    !int.TryParse(words[i+1], out int time) || time <= 0) continue;
                if (i == 0) selected.Add(key);
                else held.Add(key);
            }
        }
        held.ExceptWith(selected);

        var vertices = new List<Vertex>();
        var triangles = new List<Triangle>();
        var slots = new Dictionary<string, int>(StringComparer.Ordinal);
        var translucent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var joints = new List<Joint>();
        foreach (int id in members.Keys.Order())
        {
            if (id == bank || held.Contains(id)) continue;
            // Keep unattached local-space props, ring components and cage variants
            // available for individual review, outside the static surroundings.
            if (id >= 150)
            {
                if (id is 150 or 151 or >= 800 and < 911 or >= 920 and <= 957) review.Add(id);
                continue;
            }
            byte[] bytes = Read(id);
            if (!bytes.AsSpan().StartsWith("YOBJ"u8)) { review.Add(id); continue; }
            if(catalog.Hctp && bytes.Length>=72 && I32(bytes,24)==0){review.Add(id);continue;}
            var part = SymMesh.Decode(bytes);
            var rules = flags.GetValueOrDefault(id);
            if (part.TextureNames.Any(IsRingOrCage) || rules?.Contains("e") == true || rules?.Contains("w") == true)
            {
                review.Add(id);
                continue;
            }
            int[] remap = new int[part.TextureNames.Length];
            for (int i = 0; i < remap.Length; ++i)
            {
                string key = part.TextureNames[i];
                slots.TryAdd(key, slots.Count);
                if (rules != null && (rules.Contains("s") || rules.Contains("k") || rules.Contains("a")))
                    translucent.Add(key);
                remap[i] = slots[key];
            }
            // The annotations in part 50001 specify a second copy mirrored
            // across YZ ("r") or rotated by 180 degrees about Y ("y").
            void Place(Vector3 scale)
            {
                Require(vertices.Count + part.Vertices.Length <= 500_000 &&
                        triangles.Count + part.Triangles.Length <= 500_000 &&
                        joints.Count + part.Joints.Length <= 16_384, "Static stage geometry budget exceeded");
                int vertexBase = vertices.Count, jointBase = joints.Count;
                Matrix4x4 basis = Matrix4x4.CreateScale(scale);
                bool mirror = scale.X * scale.Z < 0;
                foreach (var j in part.Joints)
                    joints.Add(new Joint($"{id}/{j.Name}", j.Parent < 0 ? -1 : jointBase + j.Parent,
                        basis * j.Bind * basis, basis * j.InverseBind * basis));
                foreach (var v in part.Vertices)
                    vertices.Add(v with {
                        Position = v.Position * scale, Normal = v.Normal * scale,
                        Weights = v.Weights.Select(w => new Influence(jointBase + w.Bone, w.Weight)).ToArray()
                    });
                foreach (var t in part.Triangles)
                    triangles.Add(new Triangle(t.A + vertexBase, (mirror ? t.C : t.B) + vertexBase,
                        (mirror ? t.B : t.C) + vertexBase, remap[t.Material], id));
            }
            Place(Vector3.One);
            if (rules?.Contains("r") == true) Place(new Vector3(-1, 1, 1));
            if (rules?.Contains("y") == true) Place(new Vector3(-1, 1, -1));
            included.Add(id);
        }
        Require(included.Count > 0, "No supported static stage geometry");
        string[] labels = slots.OrderBy(kv => kv.Value).Select(kv => kv.Key).ToArray();
        // A stage part with an explicit PS2 translucency flag uses the fourth
        // channel for coverage even when no palette entry reaches full alpha.
        foreach (var surface in textures)
        {
            // Stage cards can have very sparse opaque pixels. Keep their alpha
            // independently from the preview heuristic used for clothing.
            int clear = 0, opaque = 0;
            byte[] pixels = surface.Rgba;
            for (int p = 3; p < pixels.Length; p += 4)
            {
                if (pixels[p] == 0) ++clear;
                if (pixels[p] >= 120) ++opaque;
            }
            bool coverage = translucent.Contains(surface.Name) ||
                (clear * 100 >= pixels.Length / 4 && opaque > 0) ||
                surface.Name.Equals("Glass", StringComparison.OrdinalIgnoreCase);
            for (int p = 3; p < pixels.Length; p += 4)
                pixels[p] = coverage ? (byte)Math.Min(255, pixels[p]*2) : (byte)255;
        }
        var scene = new Scene($"Stage {entry.Id} | surroundings preview", joints.ToArray(),
            labels, vertices.ToArray(), triangles.ToArray());
        var available = textures.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new StagePreview(new Asset(entry, -1, scene, textures), included.ToArray(), held.Order().ToArray(),
            review.ToArray(), labels.Where(k => k.Length != 0 && !available.Contains(k)).ToArray());
    }

    private static bool IsRingOrCage(string key) =>
        key.StartsWith("n_mat", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("epron", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("rope", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("cage", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("cell", StringComparison.OrdinalIgnoreCase);
}
