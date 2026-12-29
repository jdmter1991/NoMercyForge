using System.Numerics;

namespace Forge.Core;

/// <summary>Local CPU thumbnail of the supplied mesh at bind pose. No game rendering is involved.</summary>
public static class Portraits
{
    private static readonly Vector3 Key = Vector3.Normalize(new(-.48f, .52f, .74f));
    private static readonly Vector3 Rim = Vector3.Normalize(new(.88f, .40f, -.3f));

    public static Surface Render(Asset asset, int size = 128, bool head = true) => View(asset, size, head);

    internal static Surface View(Asset asset, int size, bool head, float yaw = 0,
        Vector3? focus = null, float span = 0, bool transparent = false)
    {
        if (size < 16 || size > (transparent && asset.Source.Kind=="Belt"?2048:1024)) throw new ArgumentOutOfRangeException(nameof(size));
        var scene = asset.Scene;
        if (scene.Vertices.Length == 0) throw new InvalidDataException("Empty portrait mesh.");
        var materials = scene.TextureNames.Select(n => asset.Textures.FirstOrDefault(
            t => string.Equals(t.Name, n, StringComparison.OrdinalIgnoreCase))).ToArray();

        head &= asset.Source.Kind != "Belt";
        int ss = size <= 192 ? 3 : size <= 512 ? 2 : 1;
        int n = size * ss;
        var pixels = new Vector3[n * n];
        var depth = new float[pixels.Length];
        Array.Fill(depth, float.NegativeInfinity);
        Array.Fill(pixels, new Vector3(15, 29, 52));

        // In the six reviewed belt models the plate faces -Z and its top points along +X.
        var view = asset.Source.Kind=="Belt" && TitleModels.Flat(asset.Source.Id) && !asset.Source.Hctp ? Matrix4x4.CreateRotationX(MathF.PI/2) : asset.Source.Kind == "Belt"
            ? Matrix4x4.CreateRotationY(MathF.PI) * Matrix4x4.CreateRotationZ(-MathF.PI / 2)
            : Matrix4x4.CreateRotationY(head ? -.16f : 0f);
        view *= Matrix4x4.CreateRotationY(yaw);
        var position = new Vector3[scene.Vertices.Length];
        var shade = new Vector3[position.Length];
        Vector3 lo = new(float.PositiveInfinity), hi = new(float.NegativeInfinity);
        for (int i = 0; i < position.Length; i++)
        {
            var v = scene.Vertices[i];
            var p = position[i] = Vector3.Transform(v.Position, view);
            lo = Vector3.Min(lo, p);
            hi = Vector3.Max(hi, p);
            var normal = Vector3.TransformNormal(v.Normal, view);
            float light = .76f + .45f * MathF.Max(0, Vector3.Dot(normal, Key));
            float edge = MathF.Max(0, Vector3.Dot(normal, Rim));
            shade[i] = new Vector3(light) + new Vector3(.18f, .26f, .37f) * edge * edge;
        }
        if (head)
        {
            // Keep tall headwear and vertical hair from pushing the face below the frame.
            var skull = scene.Joints.FirstOrDefault(j => j.Name.Equals("atama", StringComparison.OrdinalIgnoreCase));
            if (skull != null && skull.Bind.Translation.Y > (hi.Y + lo.Y) * .5f)
                hi.Y = MathF.Min(hi.Y, skull.Bind.Translation.Y + .125f * (hi.Y - lo.Y));
        }
        float extent = span > 0 ? span : head ? .195f * (hi.Y - lo.Y) : 1.08f * MathF.Max(hi.X - lo.X, hi.Y - lo.Y);
        if (!float.IsFinite(extent) || extent <= 1e-5f) throw new InvalidDataException("Degenerate portrait bounds.");
        float scale = n / extent;
        float center = (hi.X + lo.X) * .5f;
        float top = head ? hi.Y + extent * .046f : (hi.Y + lo.Y + extent) * .5f;
        if (focus is Vector3 anchor)
        {
            var point = Vector3.Transform(anchor, view);
            center = point.X;
            top = point.Y + extent * .5f;
        }
        for (int i = 0; i < position.Length; i++)
        {
            var p = position[i];
            position[i] = new((p.X - center) * scale + n * .5f, (top - p.Y) * scale, p.Z);
        }

        long budget = Math.Max(20_000_000L, (long)n * n * 180);
        foreach (var t in scene.Triangles)
        {
            var a = position[t.A];
            var b = position[t.B];
            var c = position[t.C];
            int x0 = (int)Math.Clamp(MathF.Floor(MathF.Min(a.X, MathF.Min(b.X, c.X))), 0, n);
            int x1 = (int)Math.Clamp(MathF.Ceiling(MathF.Max(a.X, MathF.Max(b.X, c.X))), 0, n);
            int y0 = (int)Math.Clamp(MathF.Floor(MathF.Min(a.Y, MathF.Min(b.Y, c.Y))), 0, n);
            int y1 = (int)Math.Clamp(MathF.Ceiling(MathF.Max(a.Y, MathF.Max(b.Y, c.Y))), 0, n);
            if (x1 <= x0 || y1 <= y0) continue;
            var ab = b - a;
            var ac = c - a;
            float det = ab.X * ac.Y - ab.Y * ac.X;
            if (MathF.Abs(det) < 1e-7f) continue;
            budget -= (x1 - x0) * (y1 - y0);
            if (budget < 0) throw new InvalidDataException("Excessive portrait overlap.");
            var tex = materials[t.Material];
            var va = scene.Vertices[t.A];
            var vb = scene.Vertices[t.B];
            var vc = scene.Vertices[t.C];
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                float dx = x + .5f - a.X;
                float dy = y + .5f - a.Y;
                float u = (dx * ac.Y - dy * ac.X) / det;
                float v = (ab.X * dy - ab.Y * dx) / det;
                float w = 1 - u - v;
                if (u < 0 || v < 0 || w < 0) continue;
                float z = w * a.Z + u * b.Z + v * c.Z;
                int dst = y * n + x;
                if (z <= depth[dst]) continue;
                var rgba = tex == null ? new Vector4(150, 155, 160, 255)
                    : Sample(tex, va.UV * w + vb.UV * u + vc.UV * v);
                if (rgba.W < 100) continue;
                var lighting = shade[t.A] * w + shade[t.B] * u + shade[t.C] * v;
                pixels[dst] = lighting * new Vector3(rgba.X, rgba.Y, rgba.Z);
                depth[dst] = z;
            }
        }

        var bytes = new byte[size * size * 4];
        int offset = 0;
        for (int y = 0; y < n; y += ss)
        for (int x = 0; x < n; x += ss)
        {
            Vector3 sum = default;
            for (int row = 0; row < ss; row++)
            for (int col = 0; col < ss; col++)
                sum += pixels[(y + row) * n + x + col];
            sum = Vector3.Clamp(sum / (ss * ss) + new Vector3(.5f), Vector3.Zero, new Vector3(255));
            bytes[offset++] = (byte)sum.X;
            bytes[offset++] = (byte)sum.Y;
            bytes[offset++] = (byte)sum.Z;
            bytes[offset++] = transparent && float.IsNegativeInfinity(depth[(y + ss / 2) * n + x + ss / 2])
                ? (byte)0 : (byte)255;
        }
        return new Surface("Portrait", size, size, bytes);
    }

    private static Vector4 Sample(Surface surface, Vector2 uv)
    {
        int width = surface.Width, height = surface.Height;
        float x = (uv.X - MathF.Floor(uv.X)) * width - .5f;
        float y = (uv.Y - MathF.Floor(uv.Y)) * height - .5f;
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float u = x - x0, v = y - y0;
        if (x0 < 0) x0 += width;
        if (y0 < 0) y0 += height;
        int x1 = (x0 + 1) % width, y1 = (y0 + 1) % height;
        Vector4 At(int i, int j)
        {
            int p = (j * width + i) * 4;
            var b = surface.Rgba;
            return new Vector4(b[p], b[p + 1], b[p + 2], b[p + 3]);
        }
        return Vector4.Lerp(Vector4.Lerp(At(x0, y0), At(x1, y0), u),
            Vector4.Lerp(At(x0, y1), At(x1, y1), u), v);
    }
}
