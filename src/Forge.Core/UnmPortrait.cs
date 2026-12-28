using System.Buffers.Binary;
using System.Numerics;

namespace Forge.Core;

public static partial class Unm
{
    /// <summary>Area sample, cluster in 5-bit RGB, emit the 16-entry big-endian
    /// RGBA5551 palette and high-nibble-first CI4 image accepted by folder wrestlers.</summary>
    public static byte[] Portrait(Surface image)
    {
        SurfaceSize(image);
        byte[] file = new byte[2080];
        var pixels = new List<(int At, Vector3 Rgb)>();
        for (int y = 0; y < 64; ++y)
        for (int x = 0; x < 64; ++x)
        {
            float x0 = image.Width*x/64f, x1 = image.Width*(x+1)/64f;
            float y0 = image.Height*y/64f, y1 = image.Height*(y+1)/64f;
            float alpha = 0;
            Vector3 col = default;
            for (int iy = (int)y0; iy < y1; ++iy)
            for (int ix = (int)x0; ix < x1; ++ix)
            {
                int i = 4 * (iy * image.Width + ix);
                float factor = (Math.Min(ix+1, x1) - Math.Max(ix, x0)) *
                               (Math.Min(iy+1, y1) - Math.Max(iy, y0)) * image.Rgba[i+3];
                alpha += factor;
                col += new Vector3(image.Rgba[i],image.Rgba[i+1],image.Rgba[i+2]) * factor;
            }
            if (alpha >= 128 * (x1 - x0) * (y1 - y0))
                pixels.Add((y*64+x, col * (31f / (255 * alpha))));
        }
        Check(pixels.Count > 0, "Empty wrestler portrait.");
        var palette = new List<Vector3> { pixels[0].Rgb };
        var distance = Enumerable.Repeat(float.PositiveInfinity, pixels.Count).ToArray();
        // Farthest-first seeding keeps small high-contrast details.
        while (palette.Count < 15)
        {
            int best = 0;
            for (int i = 0; i < pixels.Count; ++i)
            {
                distance[i] = Math.Min(distance[i], Vector3.DistanceSquared(pixels[i].Rgb, palette[^1]));
                if (distance[i] > distance[best]) best = i;
            }
            if (distance[best] < 0.001f) break;
            palette.Add(pixels[best].Rgb);
        }
        for (int pass = 0; pass <= 10; ++pass)
        {
            var sums = new Vector3[palette.Count];
            int[] counts = new int[palette.Count];
            foreach (var (position, rgb) in pixels)
            {
                int best = 0;
                for (int k = 1; k < palette.Count; ++k)
                    if (Vector3.DistanceSquared(rgb,palette[k]) < Vector3.DistanceSquared(rgb,palette[best])) best = k;
                sums[best] += rgb;
                ++counts[best];
                if (pass == 10)
                    file[32 + position / 2] |= (byte)((best+1) << ((position & 1) == 0 ? 4 : 0));
            }
            if (pass == 10) break;
            for (int k = 0; k < palette.Count; ++k)
                if (counts[k] > 0) palette[k] = sums[k] / counts[k];
        }
        static int Channel(float f) => Math.Clamp((int)MathF.Round(f), 0, 31);
        for (int i = 0; i < palette.Count; ++i)
        {
            var c = palette[i];
            ushort entry = (ushort)((Channel(c.X)<<11) | (Channel(c.Y)<<6) | (Channel(c.Z)<<1) | 1);
            BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan((i+1)*2), entry);
        }
        return file;
    }
}
