using System.Buffers.Binary;
using System.Text;

namespace Forge.Core;

/// <summary>Reads the RTX3 banks and the single-picture TIM2 portraits observed in SYM.</summary>
public static class SymTexture
{
    // One bank can cover an entire stage. Bound decoded storage before allocating each image.
    private const int PixelBudget = 32 * 1024 * 1024;

    private static int U16(ReadOnlySpan<byte> b, int pos) =>
        BinaryPrimitives.ReadUInt16LittleEndian(b[pos..]);

    private static int U32(ReadOnlySpan<byte> b, int pos)
    {
        uint value = BinaryPrimitives.ReadUInt32LittleEndian(b[pos..]);
        if (value > int.MaxValue) throw new InvalidDataException($"Invalid texture value at +0x{pos:X}.");
        return (int)value;
    }

    /// <summary>Produces straight RGBA preview textures. See DecodeRaw for the unmodified fourth channel.</summary>
    public static List<Surface> Decode(byte[] bank) => ReadBank(bank, false);

    /// <summary>Expands each native palette entry exactly, including its material-dependent fourth byte.</summary>
    public static List<Surface> DecodeRaw(byte[] bank) => ReadBank(bank, true);

    private static List<Surface> ReadBank(ReadOnlySpan<byte> bank, bool raw)
    {
        if (bank.Length < 16 || U32(bank, 4) != 0x100 || U32(bank, 12) != 16)
            throw new InvalidDataException("Expected a SYM RTX3 texture bank.");
        int count = U32(bank, 0);
        if (count is < 1 or > 4096 || count > (bank.Length - 16) / 32)
            throw new InvalidDataException("Invalid texture directory length.");
        var result = new List<Surface>(count);
        int next = 16 + 32 * count;
        int remaining = PixelBudget;
        for (int i = 0; i < count; ++i)
        {
            var entry = bank.Slice(16 + i * 32, 32);
            var nameBytes = entry[..16];
            int end = nameBytes.IndexOf((byte)0);
            if (end >= 0) nameBytes = nameBytes[..end];
            if (nameBytes.IsEmpty || nameBytes.IndexOfAnyExceptInRange((byte)32, (byte)126) >= 0 ||
                !entry.Slice(16, 4).SequenceEqual("txc\0"u8))
                throw new InvalidDataException($"Unknown texture record {i}.");
            // Names are opaque material keys. Never open a path from the bank.
            string name = Encoding.ASCII.GetString(nameBytes);
            int size = U32(entry, 20);
            int off = U32(entry, 24);
            if ((off != next && off != ((next + 15L) & ~15L)) || size < 64 || size > bank.Length - off)
                throw new InvalidDataException($"Invalid RTX3 range for {name}.");
            next = off + size;
            var image = bank.Slice(off, size);
            if (!image.StartsWith("RTX3"u8) || U32(image, 4) != size - 8)
                throw new InvalidDataException($"Invalid RTX3 header for {name}.");

            int mode = U32(image, 28);
            int width = U16(image, 32);
            int height = U16(image, 34);
            int pixels = Dimensions(width, height, remaining);
            remaining -= pixels;
            if (mode == 0)
            {
                // A few stage tiles are straight 32-bit pixels with no palette.
                if (U32(image, 40) != 48 || U32(image, 36) != pixels * 4 || size != 56 + pixels * 4)
                    throw new InvalidDataException($"Invalid direct RGBA image for {name}.");
                var data = image[56..].ToArray();
                if (!raw) AdjustAlpha(name, data, false);
                result.Add(new Surface(name, width, height, data));
                continue;
            }
            int colors = mode switch
            {
                19 => 256,
                20 when pixels % 2 == 0 => 16,
                _ => throw new InvalidDataException($"Unsupported pixel format {mode} for {name}.")
            };
            int bytes = colors == 16 ? pixels / 2 : pixels;
            if (U32(image, 40) != 56 || U32(image, 36) != bytes || U16(image, 58) != colors ||
                U32(image, 60) != 56 + bytes || size != 64 + bytes + colors * 4)
                throw new InvalidDataException($"Inconsistent RTX3 planes for {name}.");

            result.Add(Expand(name, width, height, image.Slice(64, bytes), image[(64 + bytes)..], raw, false));
        }
        return result;
    }

    /// <summary>Reads an unwrapped MENU portrait, including either observed header alignment.</summary>
    internal static Surface EditorLayer(byte[] data){
        if(data.Length<64 || !data.AsSpan().StartsWith("TIM2"u8) || data[4]!=4 || data[5]!=0 || U16(data,6)!=1)
            throw new InvalidDataException("Expected a single TIM2 editor layer.");
        int w=U16(data,36),h=U16(data,38),n=Dimensions(w,h,512*512);
        if(w>512 || h>256 || U32(data,20)!=1024 || U32(data,24)!=n || U16(data,28)!=48 || data[35]!=5 || data.Length<64+n+1024)
            throw new InvalidDataException("Unsupported CAW palette or size.");
        return Expand("CAW",w,h,data.AsSpan(64,n),data.AsSpan(64+n,1024),true,false);
    }

    public static Surface Portrait(byte[] tim2)
    {
        ReadOnlySpan<byte> source = tim2;
        if (source.Length < 16 || !source.StartsWith("TIM2"u8) || source[4] != 4 ||
            source[5] > 1 || U16(source, 6) != 1)
            throw new InvalidDataException("Expected a single-picture SYM TIM2 v4 portrait.");
        int start = source[5] == 0 ? 16 : 128;
        if (source.Length < start + 48) throw new InvalidDataException("Truncated TIM2 header.");
        var image = source[start..];
        int header = U16(image, 12);
        int width = U16(image, 20);
        int height = U16(image, 22);
        int pixels = Dimensions(width, height, PixelBudget);
        if (!((width == 128 && height == 128) || (width == 256 && height is 128 or 256)) || header != (start == 16 ? 48 : 128) ||
            U32(image, 4) != 1024 || U32(image, 8) != pixels || U16(image, 14) != 256 ||
            image[16] != 0 || image[17] != 1 || image[18] != 3 || image[19] != 5 ||
            U32(image, 0) != header + pixels + 1024 || image.Length < header + pixels + 1024)
            throw new InvalidDataException("Unsupported or damaged indexed SYM portrait.");
        return Expand("Portrait", width, height, image.Slice(header, pixels),
            image.Slice(header + pixels, 1024), false, true);
    }

    private static int Dimensions(int width, int height, int remaining)
    {
        if (width is < 1 or > 4096 || height is < 1 or > 4096 || width * height > remaining)
            throw new InvalidDataException("Texture dimensions exceed the decoder limits.");
        return width * height;
    }

    private static Surface Expand(string name, int width, int height, ReadOnlySpan<byte> indices,
        ReadOnlySpan<byte> palette, bool raw, bool portrait)
    {
        int count = width * height;
        var rgba = new byte[count * 4];
        bool packed = palette.Length == 64;
        for (int i = 0; i < count; ++i)
        {
            // Indexed 4-bit uses the low nibble first. In the 8-bit palette the
            // middle two runs of eight entries swap in each block of 32.
            int index;
            if (packed) index = (indices[i / 2] >> ((i & 1) * 4)) & 15;
            else
            {
                int b = indices[i];
                index = (b & 0xE7) | ((b & 8) << 1) | ((b & 16) >> 1);
            }
            int p = 4 * index;
            palette.Slice(p, 4).CopyTo(rgba.AsSpan(i * 4, 4));
        }
        if (!raw) AdjustAlpha(name, rgba, portrait);
        return new Surface(name, width, height, rgba);
    }

    // On the reviewed SYM bodies the extra material pass can use the fourth
    // component for highlights. Clear and solid samples alone are insufficient.
    // Keep masks, teeth, decals and the single-pass hair cards intact.
    static bool Hair(string name)=>name.Contains("hair",StringComparison.OrdinalIgnoreCase) ||
        name.Contains("kami",StringComparison.OrdinalIgnoreCase) || name.Contains("gami",StringComparison.OrdinalIgnoreCase);
    internal static bool ResolveBodyCoverage(Surface surface)
    {
        if (Hair(surface.Name) || surface.Name.Equals("Glass", StringComparison.OrdinalIgnoreCase) ||
            surface.Name.Equals("mc_bac",StringComparison.OrdinalIgnoreCase)) return false;
        int n = surface.Rgba.Length / 4, clear = 0, mid = 0;
        for (int i = 3; i < surface.Rgba.Length; i += 4)
        {
            if (surface.Rgba[i] == 0) ++clear;
            else if (surface.Rgba[i] < 255) ++mid;
        }
        // Some boots use large empty borders around the mapped pixels.
        if (mid * 4 <= n - clear) return false;
        for (int i = 3; i < surface.Rgba.Length; i += 4) surface.Rgba[i] = 255;
        return true;
    }

    // Only the reviewed strand, snap and jewelry masks qualify for a near-zero
    // threshold. The same byte is a material parameter on many opaque clothes.
    private static readonly HashSet<string> SoftMasks = new(StringComparer.OrdinalIgnoreCase)
        { "MaeGami", "sc_hair", "KamiIta", "Botan", "Tome", "Diamon", "TokMoji" };

    internal static void AdjustAlpha(string name, byte[] rgba, bool portrait)
    {
        bool hair=Hair(name);
        int threshold = hair || SoftMasks.Contains(name) ? 8 : 0;
        int count = rgba.Length / 4, clear = 0, full = 0;
        for (int i = 3; i < rgba.Length; i += 4)
        {
            if (rgba[i] <= threshold) ++clear;
            if (rgba[i] >= 120) ++full;
        }
        // Faces and fabric use the low fourth byte for material data. Inferring
        // coverage for cutouts is a preview heuristic until GS state is available.
        // The closed Glass meshes have no holes. Their darkest lens texels have
        // a fourth byte of 1, so forcing the cutout pass erases them in UNM.
        // Some modded models hide an unused hair plane with an entirely clear texture.
        // Narrow fringes can also have fewer than five percent fully opaque pixels.
        bool cutout = portrait || (hair && clear>0) || (clear * 100 >= count && full * 20 >= count);
        for (int i = 3; i < rgba.Length; i += 4)
            rgba[i] = cutout ? (byte)Math.Min(255, rgba[i] * 2) : (byte)255;
    }
}
