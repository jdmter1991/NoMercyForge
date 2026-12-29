using System.Buffers.Binary;
using System.Numerics;
using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>Stock title surfaces. The waist mesh mirrors one center-to-tip half.
/// The menu uses the complete strap and the unmirrored center artwork.</summary>
public sealed record BeltArt(Surface WaistHD, Surface MenuHD, Surface Waist, Surface Menu,
    byte[] Palette, byte[] Texture, byte[] Icon)
{
    public static BeltArt Create(Asset belt)
    {
        Require(belt.Source.Kind == "Belt", "Select a SYM title.");
        var scene = belt.Scene;
        Surface Map(int width)
        {
            var options = belt.Textures.Where(t => t.Width == t.Height*(width/128) && t.Height>=128 &&
                t.Rgba.Length == t.Width * t.Height * 4).ToArray();
            Require(options.Length == 1, "Missing or ambiguous SYM belt map.");
            return options[0];
        }
        // 0172 reverses the order used by the remaining five models.
        var plate = Map(128);
        var strap = Map(256);
        int index = Array.FindIndex(scene.TextureNames,
            name => name.Equals(plate.Name, StringComparison.OrdinalIgnoreCase));
        Require(index >= 0, "The belt mesh has no center plate.");
        var outline = scene.Triangles.Where(t => t.Material == index).Select(t => (
            scene.Vertices[t.A].UV, scene.Vertices[t.B].UV, scene.Vertices[t.C].UV)).ToArray();
        Require(outline.Length is > 0 and <= 256, "Unexpected center plate topology.");
        bool InPlate(float u, float v)
        {
            static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
            var p = new Vector2(u, v);
            foreach (var (a,b,c) in outline)
            {
                float ab = Cross(b-a,p-a), bc = Cross(c-b,p-b), ca = Cross(a-c,p-c);
                if ((ab >= 0 && bc >= 0 && ca >= 0) || (ab <= 0 && bc <= 0 && ca <= 0)) return true;
            }
            return false;
        }

        Surface Flatten(bool half)
        {
            // Use 4x the stock resolution for texture packs. The native waist
            // model's center seam begins at U=1, side plates near U=18..37.
            // Keep the side artwork upright and preserve the original rivets.
            int factor=plate.Width>128?4:1;
            int width = (half ? 256 : 512)*factor;
            byte[] data = new byte[width * 128 * factor * 4];
            float radius = half ? 68 : 59, height = half ? 63 : 55;
            float sideEnd = half ? 196 : 185;
            for (int y = 0; y < 128*factor; y++)
            for (int x = 0; x < width; x++)
            {
                float dx = (x + .5f)/factor - (half ? 4 : 256), dy = (y + .5f)/factor - 64;
                float r = Math.Abs(dx), h = Math.Abs(dy);
                float u = .5f + dx / (radius*2), v = .5f + dy / (height*2);
                Surface source;
                if (r <= radius && h <= height && InPlate(u,v))
                {
                    source = plate;
                }
                else
                {
                    source = strap;
                    // Upper-right UV island is the wearer's left side. The
                    // lower-right one runs the other way across the buckle.
                    float t = (r - radius) / (sideEnd - radius);
                    float band = half ? 33 : 29;
                    if (r <= sideEnd)
                    {
                        if (h > band + 4 * Math.Clamp(1 - t * 7, 0, 1)) continue;
                        u = .5f + .5f * (dx > 0 ? Math.Clamp(t,0,1) : 1 - Math.Clamp(t,0,1));
                        v = (dx > 0 ? .25f : .75f) + .23f * Math.Clamp(dy / band,-1,1);
                    }
                    else
                    {
                        // The two snap rows occupy different UV rectangles.
                        // Taper the ends to the outline of the native strap.
                        float span = half ? 29 : 22;
                        if (h > span + (band - span) * Math.Clamp(1 - (r - sideEnd) / 12, 0, 1)) continue;
                        if (!half && MathF.Pow(Math.Max(0, r-238) / 17, 2) +
                            MathF.Pow(Math.Max(0, h-5) / 17, 2) > 1) continue;
                        float length = half ? 56 : 70;
                        u = (4 + 92 * Math.Clamp((r-sideEnd)/length,0,1)) / 256;
                        v = ((dx > 0 ? 21 : 65) + 20 * Math.Clamp(dy / span,-1,1)) / 128;
                    }
                }
                int sx = Math.Clamp((int)(source.Width * u),0,source.Width-1);
                int sy = Math.Clamp((int)(source.Height * v),0,source.Height-1);
                source.Rgba.AsSpan(4 * (sy * source.Width + sx),4).CopyTo(data.AsSpan(4 * (y * width + x)));
            }
            return new(half ? "Title waist" : "Title menu",width,128*factor,data);
        }

        Surface waistHD = Flatten(true), menuHD = Flatten(false);
        Surface waist = NativeSize(waistHD), menu = NativeSize(menuHD);
        byte[] palette = new byte[512], texture = new byte[2056], icon = new byte[2096];
        // All seven USA Rev 1 stock textures have this CI8 image header.
        Convert.FromHexString("3F1F010002020605").CopyTo(texture, 0);
        EncodeCi8(waist, palette, texture);
        Convert.FromHexString("54455800008000200402001000000000").CopyTo(icon, 0);
        // Same 4096 pixels and row-major order as the wrestler CI4 encoder.
        Unm.Portrait(new Surface(menu.Name,64,64,menu.Rgba)).CopyTo(icon, 16);
        return new(waistHD, menuHD, waist, menu, palette, texture, icon);
    }

    private static Surface NativeSize(Surface src)
    {
        int step=src.Height/32;
        int width = src.Width / step;
        var dst = new byte[width * 32 * 4];
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < width; x++)
        {
            int r = 0, g = 0, b = 0, a = 0;
            for (int dy = 0; dy < step; dy++)
            for (int dx = 0; dx < step; dx++)
            {
                int i = 4 * ((step*y+dy) * src.Width + step*x+dx);
                int weight = src.Rgba[i+3];
                r += weight * src.Rgba[i];
                g += weight * src.Rgba[i+1];
                b += weight * src.Rgba[i+2];
                a += weight;
            }
            if (a == 0) continue;
            int at = 4 * (y*width+x);
            dst[at] = (byte)((r + a/2)/a);
            dst[at+1] = (byte)((g + a/2)/a);
            dst[at+2] = (byte)((b + a/2)/a);
            dst[at+3] = (byte)((a + step*step/2)/(step*step));
        }
        return new(src.Name,width,32,dst);
    }

    // Farthest-first selection in the native 5-bit color space. Reserve zero
    // for transparency and keep the high-contrast studs in the leather.
    private static void EncodeCi8(Surface src, byte[] palette, byte[] image)
    {
        var pixels = new List<(int At, Vector3 Rgb)>();
        for (int i = 0; i < src.Width * src.Height; i++)
        {
            if (src.Rgba[i*4+3] < 128) continue;
            pixels.Add((i, new(src.Rgba[i*4] >> 3, src.Rgba[i*4+1] >> 3, src.Rgba[i*4+2] >> 3)));
        }
        Require(pixels.Count > 0, "Empty SYM belt art.");
        var distance = Enumerable.Repeat(float.PositiveInfinity,pixels.Count).ToArray();
        int seed = 0;
        for (int index = 1; index < 256; index++)
        {
            var c = pixels[seed].Rgb;
            ushort color = (ushort)(((int)c.X << 11) | ((int)c.Y << 6) | ((int)c.Z << 1) | 1);
            BinaryPrimitives.WriteUInt16BigEndian(palette.AsSpan(index*2),color);
            seed = 0;
            for (int i = 0; i < pixels.Count; i++)
            {
                float d = Vector3.DistanceSquared(pixels[i].Rgb,c);
                if (d < distance[i])
                {
                    distance[i] = d;
                    image[8+pixels[i].At] = (byte)index;
                }
                if (distance[i] > distance[seed]) seed = i;
            }
            if (distance[seed] == 0) break;
        }
    }
}
