using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Forge.Core;

/// <summary>UNM folder export for the native weighted model renderer. See docs/Target.md.</summary>
public static partial class Unm
{
    static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidDataException(message);
    }

    public static string Metadata(string id, string name, string shortName, string donor, string[] models)
    {
        foreach (var key in new[] { id, donor })
            Check(Regex.IsMatch(key, @"\A[a-z][a-z0-9_]{0,62}\z"), "Invalid UNM identity.");
        Check(id!=Package.Hollywood || !donor.Equals("kane",StringComparison.OrdinalIgnoreCase),
            "Hogan cannot inherit from Kane. Choose jim_ross for the Brisco and Patterson base.");
        Check(id != donor, "A new wrestler cannot inherit from itself.");
        Check(models.Length is >= 1 and <= 4 && models.All(m =>
            Regex.IsMatch(m, @"\A[a-zA-Z0-9_-]+\.w13w\z")), "Expected one to four local W13W filenames.");
        Check(name.Length is > 0 and <= 20 && shortName.Length is > 0 and <= 10 &&
              (name + shortName).All(c => c is >= ' ' and <= '~'), "Use 1–20 ASCII characters for the name and 1–10 for the short name.");
        return JsonSerializer.Serialize(new
        {
            id, name, short_name = shortName, based_on = donor, @class = "wrestler",
            group = "Shut Your Mouth", source = new { game = "SmackDown! Shut Your Mouth" },
            keep_relations = false, nick = "", wwe13_models = models
        }, new JsonSerializerOptions { WriteIndented = true });
    }

    // Match the observed SYM hierarchy by joint name, including models with a separate mesh root.
    // The target resolves its slots by name. Preserve every extra joint, letting it follow its parent.
    static string BoneName(string name, int i)
    {
        name = name.ToLowerInvariant();
        string? stem = name switch
        {
            "root" => "Pelvis", "koshi" => "Spine", "mune" => "Spine1",
            "kubi" => "Neck", "atama" => "Head", _ => null
        };
        if (stem != null) return "Bip " + stem;
        if (name.StartsWith("l_", StringComparison.Ordinal) || name.StartsWith("r_", StringComparison.Ordinal))
        {
            string side = name[0] == 'l' ? "L" : "R";
            string part = name[2..];
            string? limb = part switch
            {
                "momo" => "Thigh", "sune" => "Calf", "ashi" => "Foot", "tsumasaki" => "Toe0",
                "ninoude" => "UpperArm", "kote" => "Forearm", "te" => "Hand",
                _ when Regex.IsMatch(part, @"\Ayubi[0-4][0-2]\z") => "Finger" + part[4..],
                _ => null
            };
            if (limb != null) return $"Bip {side} {limb}";
        }
        // Inherit chest for sakotsu and the actual limb for twist segments. Applying the Wii
        // clavicle's bind correction to SYM's horizontal shoulder would drop the elbow twice.
        return $"sym_{i}_{name}";
    }

    public sealed record Fit(float Scale, int Mapped, int Inherited, int Reduced, float MaxDroppedWeight,
        float MaxBindError, float PelvisToSole, string[] RuntimeNames);

    static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    static Influence[] Top3(Vertex v, int joints, out float lost)
    {
        Check(v.Weights.Length is > 0 and <= 16 && v.Weights.All(i => (uint)i.Bone < (uint)joints
            && float.IsFinite(i.Weight) && i.Weight is >= 0 and <= 1.001f), "Invalid vertex influences.");
        var ordered = v.Weights.Where(w => w.Weight > 0).GroupBy(w => w.Bone)
            .Select(g => new Influence(g.Key, g.Sum(w => w.Weight)))
            .OrderByDescending(w => w.Weight).ThenBy(w => w.Bone).ToArray();
        float kept = ordered.Take(3).Sum(w => w.Weight);
        Check(kept > 1e-6f, "Unweighted SYM vertex.");
        lost = ordered.Skip(3).Sum(w => w.Weight) / ordered.Sum(w => w.Weight);
        return ordered.Take(3).Select(w => new Influence(w.Bone, w.Weight / kept)).ToArray();
    }

    /// <summary>Fit from the model's lowest sole to a provisional standing pelvis.
    /// Use a measured game-space reference for a specific body if available.</summary>
    public static Fit Measure(Scene scene, float pelvisHeight = 91.7f)
    {
        Check(scene.Joints.Length is > 0 and <= 1024 && scene.Vertices.Length is > 0 and <= 1_000_000 &&
              scene.Triangles.Length is > 0 and <= 1_000_000 && pelvisHeight is >= 50 and <= 140,
              "Invalid weighted wrestler dimensions.");
        Joint[] joints = scene.Joints;
        string[] names = joints.Select((j,i) => BoneName(j.Name,i)).ToArray();
        foreach (var landmark in new[] { "Pelvis", "Spine", "Spine1", "Neck", "Head", "L UpperArm", "R UpperArm",
            "L Forearm", "R Forearm", "L Hand", "R Hand", "L Thigh", "R Thigh", "L Calf", "R Calf", "L Foot", "R Foot" })
            Check(names.Count(n => n == "Bip " + landmark) == 1, "Missing or ambiguous SYM joint " + landmark);
        Vector3 Pos(string name) => joints[Array.IndexOf(names, "Bip " + name)].Bind.Translation;
        Check(joints[Array.IndexOf(names, "Bip Pelvis")].Parent == -1 && Pos("L Hand").X > Pos("R Hand").X &&
              Pos("L Foot").X > Pos("R Foot").X && Pos("Head").Y > Pos("Pelvis").Y, "Unexpected SYM rig orientation.");
        for (int i = 0; i < joints.Length; ++i)
        {
            int p = joints[i].Parent;
            Check(p >= -1 && p < i && Finite(joints[i].Bind.Translation), "Invalid parent or bind.");
        }
        int reduced = 0;
        float maxLoss = 0, error = 0, lowest = float.PositiveInfinity;
        foreach (Vertex v in scene.Vertices)
        {
            Check(Finite(v.Position) && Finite(v.Normal) && v.Normal.LengthSquared() > 0.0001f, "Invalid SYM vertex.");
            var skin = Top3(v, joints.Length, out float loss);
            if (loss > 0) ++reduced;
            maxLoss = Math.Max(loss, maxLoss);
            Vector3 neutral = default;
            foreach (var weight in skin)
            {
                Joint j = joints[weight.Bone];
                neutral += weight.Weight * Vector3.Transform(Vector3.Transform(v.Position, j.InverseBind), j.Bind);
                if (names[weight.Bone] is "Bip L Foot" or "Bip R Foot" or "Bip L Toe0" or "Bip R Toe0")
                    lowest = Math.Min(lowest, v.Position.Y);
            }
            error = Math.Max(error, Vector3.Distance(v.Position, neutral));
        }
        float length = Pos("Pelvis").Y - lowest;
        Check(length is > 0.1f and < 1000 && error < 0.001f, "No weighted soles or neutral bind mismatch.");
        int mapped = names.Count(n => n.StartsWith("Bip ", StringComparison.Ordinal));
        return new(pelvisHeight / length, mapped, names.Length - mapped, reduced, maxLoss, error, length, names);
    }

    public static byte[] Model(Scene scene, List<Surface> textures) => Model(scene, textures, 91.7f);

    public static byte[] Model(Scene scene, List<Surface> textures, float pelvisHeight)
    {
        return WriteMesh(scene,textures,Measure(scene,pelvisHeight),false);
    }

    internal static byte[] RigidLayer(Scene scene,List<Surface> textures) =>
        WriteMesh(scene,textures,new Fit(1,1,0,0,0,0,0,["Bip Pelvis"]),true);

    static byte[] WriteMesh(Scene scene,List<Surface> textures,Fit fit,bool packed)
    {
        var pieces = Layout(scene, textures, packed);
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, Encoding.UTF8, true);
        writer.Write(0x57313357u);
        writer.Write(1u);
        writer.Write(fit.Scale);
        for (int slot = 0; slot < 2; ++slot) Atlas(writer, pieces.Where(p => p.Slot == slot).ToArray());

        void V3(Vector3 v) { writer.Write(v.X); writer.Write(v.Y); writer.Write(v.Z); }
        writer.Write(scene.Joints.Length);
        for (int i = 0; i < scene.Joints.Length; ++i)
        {
            byte[] name = Encoding.ASCII.GetBytes(fit.RuntimeNames[i]);
            Check(name.Length is > 0 and <= 255, "Oversized runtime bone name.");
            writer.Write((byte)name.Length);
            writer.Write(name);
            Joint joint = scene.Joints[i];
            writer.Write(joint.Parent);
            // The reader accumulates translations in its original bind basis, then rotates
            // X by 180 degrees and scales. Bake world-space deltas so no PS2 rotation is repeated.
            Vector3 delta = joint.Bind.Translation;
            if (joint.Parent >= 0) delta -= scene.Joints[joint.Parent].Bind.Translation;
            V3(new(delta.X, -delta.Y, -delta.Z));
            V3(Vector3.Zero);
        }

        // Compare final attributes, including atlas coordinates and the normalized skin.
        // PS2 strip boundaries can duplicate vertices even within a single material.
        var verts = new List<SkinVertex>();
        var unique = new Dictionary<(int Slot, SkinVertex Vertex), int>();
        var indices = new List<int>();
        var draws = new List<(int Slot,int First,int Count)>();
        foreach (var piece in pieces.OrderBy(p => p.Slot).ThenBy(p => p.Material))
        {
            int start = indices.Count;
            var shared = new Dictionary<int, int>();
            foreach (var vertex in piece.Corners)
            {
                if (!shared.TryGetValue(vertex, out int index))
                {
                    Vertex v = scene.Vertices[vertex];
                    var skin = Top3(v, scene.Joints.Length, out _);
                    var key = new SkinVertex(v.Position * fit.Scale, Vector3.Normalize(v.Normal),
                        piece.Map(v.UV), skin[0], skin.ElementAtOrDefault(1), skin.ElementAtOrDefault(2));
                    if (!unique.TryGetValue((piece.Slot, key), out index))
                    {
                        index = verts.Count;
                        unique.Add((piece.Slot, key), index);
                        verts.Add(key);
                    }
                    shared.Add(vertex, index);
                }
                indices.Add(index);
            }
            // Runtime state varies only by atlas slot. Preserve triangle order within each pass.
            if (draws.Count > 0 && draws[^1].Slot == piece.Slot)
            {
                int first = draws[^1].First;
                draws[^1] = (piece.Slot, first, indices.Count - first);
            }
            else draws.Add((piece.Slot, start, indices.Count - start));
        }
        writer.Write(verts.Count);
        foreach (var item in verts)
        {
            V3(item.Position);
            V3(item.Normal);
            writer.Write(item.Uv.X);
            writer.Write(item.Uv.Y);
            writer.Write((ushort)item.A.Bone);
            writer.Write((ushort)(item.B?.Bone ?? 0));
            writer.Write((ushort)(item.C?.Bone ?? 0));
            writer.Write(item.A.Weight);
            writer.Write(item.B?.Weight ?? 0f);
            writer.Write(item.C?.Weight ?? 0f);
        }
        writer.Write(indices.Count);
        foreach (var ix in indices) writer.Write(ix);
        writer.Write(draws.Count);
        foreach (var draw in draws)
        {
            writer.Write((byte)draw.Slot);
            writer.Write((byte)0); // two-sided, including hair and cloth cards
            writer.Write(draw.First);
            writer.Write(draw.Count);
        }
        return buffer.ToArray();
    }

    readonly record struct SkinVertex(Vector3 Position, Vector3 Normal, Vector2 Uv,
        Influence A, Influence? B, Influence? C);

    const int Padding = 4;
    sealed class Piece(int material, int[] corners, Surface src, int slot, int u, int v, int w, int h)
    {
        public readonly int Material = material, Slot = slot, Width = w + 2 * Padding, Height = h + 2 * Padding;
        public readonly int[] Corners = corners;
        public int X, Y, AtlasWidth, AtlasHeight;
        public Vector2 Map(Vector2 uv) => new((X + Padding + uv.X * src.Width - u) / AtlasWidth,
                                             (Y + Padding + uv.Y * src.Height - v) / AtlasHeight);
        public void Blit(byte[] pixels)
        {
            static int Mod(int a, int b) => ((a % b) + b) % b;
            for (int y = 0; y < Height; ++y)
            {
                int row = Mod(v + y - Padding, src.Height) * src.Width;
                int dest = (Y + y) * AtlasWidth + X;
                for (int x = 0; x < Width; ++x)
                {
                    int offset = row + Mod(u + x - Padding, src.Width);
                    src.Rgba.AsSpan(4 * offset, 4).CopyTo(pixels.AsSpan(4 * (dest + x), 4));
                }
            }
        }
    }

    static void SurfaceSize(Surface s) =>
        Check(s.Width is > 0 and <= 4096 && s.Height is > 0 and <= 4096 &&
            s.Rgba.Length == 4 * s.Width * s.Height, "Bad RGBA surface " + s.Name);

    static Piece[] Layout(Scene scene, List<Surface> textures,bool packed)
    {
        var result = new List<Piece>();
        foreach (var group in scene.Triangles.GroupBy(t => t.Material))
        {
            Check((uint)group.Key < (uint)scene.TextureNames.Length, "Invalid material index.");
            var name = scene.TextureNames[group.Key];
            var matches = textures.Where(t => t.Name == name).ToArray();
            if (matches.Length == 0) matches = textures.Where(t => string.Equals(t.Name,name,StringComparison.OrdinalIgnoreCase)).ToArray();
            Check(matches.Length == 1, "Missing or ambiguous texture " + name);
            Surface src = matches[0];
            SurfaceSize(src);
            int[] corners = group.SelectMany(t => new[] { t.A, t.B, t.C }).ToArray();
            Vector2 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
            foreach (var index in corners)
            {
                Check((uint)index < (uint)scene.Vertices.Length, "Index outside source mesh.");
                Vector2 uv = scene.Vertices[index].UV;
                Check(Math.Abs(uv.X) < 4096 && Math.Abs(uv.Y) < 4096, "Invalid material UV.");
                min = Vector2.Min(min, uv);
                max = Vector2.Max(max, uv);
            }
            // Repeat the actually used UV rectangle, not per-corner modulo. A narrow
            // SYM belt strip can repeat many times within a single triangle.
            int u = (int)MathF.Floor(min.X * src.Width), v = (int)MathF.Floor(min.Y * src.Height);
            int w = Math.Max(1, (int)MathF.Ceiling(max.X * src.Width) - u);
            int h = Math.Max(1, (int)MathF.Ceiling(max.Y * src.Height) - v);
            Check(w <= 4096 - 2*Padding && h <= 4096 - 2*Padding, "Material UV span exceeds 4K atlas.");
            // The empty border of a previously packed opaque atlas may contain zero alpha.
            int slot = packed ? group.Key : 0;
            if (!packed)
                for (int i = 3; i < src.Rgba.Length; i += 4)
                    if (src.Rgba[i] < 255) { slot = 1; break; }
            result.Add(new(group.Key, corners, src, slot, u, v, w, h));
        }
        return result.ToArray();
    }

    static void Atlas(BinaryWriter writer, Piece[] pieces)
    {
        if (pieces.Length == 0)
        {
            // The runtime requires a body page even for models made entirely of cutouts.
            if (writer.BaseStream.Position == 12) { writer.Write(1); writer.Write(1); writer.Write(0xffffffffu); }
            else { writer.Write(0); writer.Write(0); }
            return;
        }
        var sorted = pieces.OrderByDescending(p => p.Height).ThenByDescending(p => p.Width).ToArray();
        int width = 64;
        long area = pieces.Sum(p => (long)p.Width * p.Height);
        while (width < 4096 && (width * width < area || pieces.Any(p => p.Width > width))) width *= 2;
        for (;; width *= 2)
        {
            Check(width <= 4096, "Material atlas exceeds 4K.");
            int x = 0, y = 0, row = 0;
            foreach (var p in sorted)
            {
                if (x + p.Width > width) { x = 0; y += row; row = 0; }
                p.X = x; p.Y = y;
                row = Math.Max(row, p.Height);
                x += p.Width;
            }
            int height = y + row;
            if (height > 4096) continue;
            var pixels = new byte[width * height * 4];
            foreach (Piece p in pieces)
            {
                p.AtlasWidth = width; p.AtlasHeight = height;
                p.Blit(pixels);
            }
            writer.Write(width); writer.Write(height); writer.Write(pixels);
            break;
        }
    }
}
