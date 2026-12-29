using System.Numerics;

namespace Forge.Core;

/// <summary>Bind-pose measurements and illustration only. The stock game cannot load these meshes as titles.</summary>
public static class BeltExport
{
    public sealed record Placement(Vector3 Waist, float Width, float Depth, float Scale, int Joint);
    private static Vector3 Upright(Vector3 v) => new(v.Y, v.X, -v.Z);

    private static int JointIndex(Scene scene, string name)
    {
        int i = Array.FindIndex(scene.Joints, j => string.Equals(name, j.Name, StringComparison.OrdinalIgnoreCase));
        if (i < 0) throw new InvalidDataException($"Missing {name} attachment.");
        return i;
    }

    public static Placement Measure(Asset belt, Asset wearer)
    {
        if (belt.Source.Kind != "Belt" || wearer.Source.Kind != "Wrestler")
            throw new InvalidDataException("A verified SYM championship and a wrestler are required.");
        var body = wearer.Scene;
        int pelvis = JointIndex(body, "koshi");
        int chest = JointIndex(body, "mune");
        var a = body.Joints[pelvis].Bind.Translation;
        var b = body.Joints[chest].Bind.Translation;
        // The waistline lies below the SYM hip pivot in the reviewed upright binds.
        float y = a.Y - .08f * (b.Y - a.Y);
        var band = body.Vertices.Select(v => v.Position)
            .Where(p => MathF.Abs(p.Y - y) < MathF.Abs(b.Y - a.Y) * .43f).ToArray();
        if (band.Length == 0) throw new InvalidDataException("No waist surface at the selected height.");
        float x0 = band.Min(p => p.X), x1 = band.Max(p => p.X);
        float z0 = band.Min(p => p.Z), z1 = band.Max(p => p.Z);
        float width = x1 - x0, depth = z1 - z0;
        var points = belt.Scene.Vertices.Select(v => Upright(v.Position)).ToArray();
        float bw = points.Max(p => p.X) - points.Min(p => p.X);
        float bd = points.Max(p => p.Z) - points.Min(p => p.Z);
        if (MathF.Min(MathF.Min(width, depth), MathF.Min(bw, bd)) < .01f)
            throw new InvalidDataException("Invalid body or belt dimensions.");
        // This is a closed SYM loop. Use one uniform scale to retain the original plate proportions.
        float scale = MathF.Max(1.09f * width / bw, 1.16f * depth / bd);
        return new Placement(new((x0 + x1) / 2, y, (z0 + z1) / 2), width, depth, scale, pelvis);
    }

    public static Asset Fit(Asset belt, Asset wearer, bool hand = false, Vector3 offset = default)
    {
        belt = TitleModels.ForWaist(belt);
        var fit = Measure(belt, wearer);
        var body = wearer.Scene;
        var prop = belt.Scene;
        int bone = hand ? JointIndex(body, "r_te") : fit.Joint;
        var points = prop.Vertices.Select(v => Upright(v.Position)).ToArray();
        var lo = points.Aggregate(Vector3.Min);
        var hi = points.Aggregate(Vector3.Max);
        var pivot = (lo + hi) / 2;
        Vector3 target = fit.Waist + offset;
        if (hand)
        {
            target = body.Joints[bone].Bind.Translation + offset;
            pivot.Y = hi.Y;
            pivot.Z = hi.Z;
        }
        var vertices = prop.Vertices.Select((v,i) => v with {
            Position = (points[i] - pivot) * fit.Scale + target,
            Normal = Upright(v.Normal),
            Weights = [new Influence(bone, 1)]
        }).ToArray();
        int at = body.Vertices.Length, group = body.Triangles.Max(t => t.Group) + 1;
        string Prefix(string s) => "belt_" + s;
        var added = prop.Triangles.Select(t => new Triangle(t.A + at, t.B + at, t.C + at,
            t.Material + body.TextureNames.Length, t.Group + group));
        var result = body with {
            Name = body.Name + " + " + belt.Source.Name,
            Vertices = [..body.Vertices, ..vertices],
            Triangles = [..body.Triangles, ..added],
            TextureNames = [..body.TextureNames, ..prop.TextureNames.Select(Prefix)]
        };
        return wearer with {
            Scene = result, Textures = [..wearer.Textures, ..belt.Textures.Select(t => t with { Name = Prefix(t.Name) })]
        };
    }

    public static Dictionary<string, Surface> Previews(Asset belt, Asset wearer, int size = 256)
    {
        var fit = Measure(TitleModels.ForWaist(belt), wearer);
        var waist = Fit(belt, wearer);
        var held = Fit(belt, wearer, true);
        var wrist = wearer.Scene.Joints[JointIndex(wearer.Scene, "r_te")].Bind.Translation;
        var center = wrist - Vector3.UnitY * fit.Width * .4f;
        float span = fit.Width * 1.88f;
        return new()
        {
            ["front"] = Portraits.View(belt, size, false),
            ["back"] = Portraits.View(belt, size, false, MathF.PI),
            ["side"] = Portraits.View(belt, size, false, MathF.PI / 2),
            ["waist"] = Portraits.View(waist, size, false, 0, fit.Waist, span),
            ["waist-side"] = Portraits.View(waist, size, false, 1.19f, fit.Waist, span),
            ["hand"] = Portraits.View(held, size, false, 0, center, span)
        };
    }

    /// <summary>Flat 128x32 CI4 menu art only. This does not register a title or replace a waist model.</summary>
    public static byte[] Icon(Asset belt)
    {
        if (belt.Source.Kind != "Belt") throw new InvalidDataException("Expected a SYM championship.");
        var shot = Portraits.View(belt, 32, false, transparent: true);
        byte[] canvas = new byte[128 * 32 * 4];
        for (int y = 0; y < 32; y++)
            shot.Rgba.AsSpan(y * 128, 128).CopyTo(canvas.AsSpan((y * 128 + 48) * 4));
        // A 128x32 plane has the same row-major pixel count as a 64x64 thumbnail.
        // Reuse only the palette quantizer and CI4 packer at 1:1, with no resampling.
        byte[] pixels = Unm.Portrait(new Surface("Belt icon", 64, 64, canvas));
        byte[] output = new byte[16 + pixels.Length];
        "TEX\0"u8.CopyTo(output);
        output[5] = 128;
        output[7] = 32;
        output[8] = 4;
        output[9] = 2;
        output[11] = 16;
        pixels.CopyTo(output, 16);
        return output;
    }
}
