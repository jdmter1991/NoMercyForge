using System.Buffers.Binary;
using System.Numerics;

namespace Forge.Core;

/// <summary>Generated data only. No copyrighted source files are required.</summary>
public static class TextureTests
{
    static void Check(bool ok, string issue)
    {
        if (!ok) throw new Exception("Texture test failed: " + issue);
    }

    static void Reject(Action test, string issue)
    {
        try { test(); }
        catch (InvalidDataException) { return; }
        throw new Exception("Malformed image accepted: " + issue);
    }

    static void Set(byte[] bytes, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), value);

    static byte[] Bank(int mode)
    {
        int n = mode == 20 ? 1 : mode == 19 ? 2 : 8;
        int header = mode == 0 ? 56 : 64;
        int colors = mode == 20 ? 16 : mode == 19 ? 256 : 0;
        int length = header + n + 4 * colors;
        var b = new byte[48 + length];
        Set(b, 0, 1);
        Set(b, 4, 256);
        Set(b, 12, 16);
        "tile"u8.CopyTo(b.AsSpan(16));
        "txc\0"u8.CopyTo(b.AsSpan(32));
        Set(b, 36, length);
        Set(b, 40, 48);
        "RTX3"u8.CopyTo(b.AsSpan(48));
        Set(b, 52, length - 8);
        Set(b, 76, mode);
        Set(b, 80, 2 | (1 << 16));
        Set(b, 84, n);
        Set(b, 88, header - 8);
        if (mode == 0)
        {
            b[104] = 17;
            b[111] = 128;
            return b;
        }
        Set(b, 104, colors << 16);
        Set(b, 108, 56 + n);
        b[112] = mode == 20 ? (byte)0x91 : (byte)8;
        if (mode == 19) b[113] = 16;
        for (int i = 0; i < colors; i++)
        {
            b[112 + n + 4 * i] = (byte)i;
            b[115 + n + 4 * i] = 128;
        }
        return b;
    }

    static void TestTim2(int alignment)
    {
        int start = alignment == 1 ? 128 : 16;
        int header = alignment == 1 ? 128 : 48;
        int length = header + 128 * 128 + 1024;
        var b = new byte[start + length];
        "TIM2"u8.CopyTo(b);
        b[4] = 4;
        b[5] = (byte)alignment;
        b[6] = 1;
        Set(b, start, length);
        Set(b, start + 4, 1024);
        Set(b, start + 8, 128 * 128);
        Set(b, start + 12, (256 << 16) | header);
        Set(b, start + 16, 0x05030100);
        Set(b, start + 20, (128 << 16) | 128);
        b[start + header] = 8;
        int p = start + header + 128 * 128 + 16 * 4;
        b[p] = 202;
        b[p + 3] = 64;
        var surface = SymTexture.Portrait(b);
        Check(surface.Rgba[0] == 202 && surface.Rgba[3] == 128 && surface.Rgba[7] == 0, "TIM2 palette and alpha");
        Reject(() => SymTexture.Portrait(b[..^1]), "short TIM2 palette");
    }

    static void TestModel()
    {
        Vertex V(float x, float y, float z) => new(new Vector3(x, y, z), Vector3.UnitZ,
            new Vector2(.5f), Vector4.One, [new Influence(0, 1)]);
        // The front blue triangle must stay in front when the back red triangle is submitted later.
        var scene = new Scene("fixture", [new Joint("root", -1, Matrix4x4.Identity, Matrix4x4.Identity)],
            ["blue", "red"], [V(-1, -1, 1), V(1, -1, 1), V(0, 1, 1), V(-1, -1, -1), V(1, -1, -1), V(0, 1, -1)],
            [new Triangle(0, 1, 2, 0, 0), new Triangle(3, 4, 5, 1, 1)]);
        var source = new Entry("synthetic", "", "", "test", 0, 0, "Test", "Wrestler", "");
        var asset = new Asset(source, 0, scene,
            [new Surface("red", 1, 1, [255, 0, 0, 255]), new Surface("BLUE", 1, 1, [0, 0, 255, 255])]);
        byte[] image = Portraits.Render(asset, 64, false).Rgba;
        int i = 4 * (32 * 64 + 32);
        Check(image[i] == 0 && image[i + 2] >= 240 && image[i + 3] == 255, "depth and name resolution");
        Check(image.AsSpan().SequenceEqual(Portraits.Render(asset, 64, false).Rgba), "deterministic rasterizer");
        asset.Textures[1].Rgba[3] = 0;
        byte[] cutout = Portraits.Render(asset, 64, false).Rgba;
        Check(cutout[i] >= 240 && cutout[i + 2] == 0, "cutout coverage");
    }

    public static void Run()
    {
        var packed = SymTexture.DecodeRaw(Bank(20)).Single();
        Check(packed.Width == 2 && packed.Height == 1 && packed.Rgba[0] == 1 && packed.Rgba[4] == 9,
            "4-bit low nibble first");
        var indexed = SymTexture.DecodeRaw(Bank(19)).Single();
        Check(indexed.Rgba[0] == 16 && indexed.Rgba[4] == 8 && indexed.Rgba[3] == 128, "8-bit CLUT swap");
        var direct = SymTexture.DecodeRaw(Bank(0)).Single();
        Check(direct.Rgba[0] == 17 && direct.Rgba[7] == 128, "direct RGBA");
        // A low material byte on a closed lens must survive the target alpha test.
        var lens = Bank(0);
        "Glass"u8.CopyTo(lens.AsSpan(16));
        new byte[] { 3, 3, 3, 1, 25, 22, 20, 15 }.CopyTo(lens, 104);
        var glass = SymTexture.Decode(lens).Single();
        Check(glass.Rgba.AsSpan().SequenceEqual(new byte[] { 3, 3, 3, 255, 25, 22, 20, 255 }), "opaque lenses and original RGB");
        Check(SymTexture.DecodeRaw(lens).Single().Rgba[3] == 1, "raw lens data");
        foreach (var name in new[] { "MaeGami", "SC_HAIR", "KamiIta", "Botan", "Tome", "Diamon", "TokMoji", "cloth" })
        {
            var soft = Bank(0);
            System.Text.Encoding.ASCII.GetBytes(name).CopyTo(soft, 16);
            soft[107] = 2;
            var pixels = SymTexture.Decode(soft).Single().Rgba;
            Check(pixels[3] == (name == "cloth" ? 255 : 4) && pixels[7] == 255, "soft edge for " + name);
            soft[107] = 10;
            Check(SymTexture.Decode(soft).Single().Rgba[3] == 255, "solid variant for " + name);
        }
        foreach (int i in new[] { 0, 12, 36, 40, 52, 76, 80, 84, 88, 104, 108 })
        {
            var damaged = Bank(19);
            Set(damaged, i, int.MaxValue);
            Reject(() => SymTexture.Decode(damaged), $"oversized field {i}");
        }
        Reject(() => SymTexture.Decode(Bank(20)[..^1]), "truncated palette");
        var overlap = Bank(19);
        Set(overlap, 40, 32);
        Reject(() => SymTexture.Decode(overlap), "overlapping directory");
        TestTim2(0);
        TestTim2(1);
        TestModel();
    }
}
