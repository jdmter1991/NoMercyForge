using System.Buffers.Binary;

namespace Forge.Core;

/// <summary>Remux the 352x240 SYM TitanTron IPU stream without recompressing video.
/// No audio is embedded. The target's media player handles theme audio separately.</summary>
public static class TitanTron
{
    static ReadOnlySpan<byte> EndFrame => [0, 0, 1, 0xb0];
    static ReadOnlySpan<byte> EndFile => [0, 0, 1, 0xb1];

    static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidDataException("SYM TitanTron: " + message);
    }

    /// <summary>Convert the original IPU intra pictures into a local MPEG video elementary stream.</summary>
    public static byte[] Convert(byte[] ipu) => Convert(ipu, CancellationToken.None);

    public static byte[] Convert(byte[] ipu, CancellationToken cancellationToken)
    {
        ReadOnlySpan<byte> source = ipu;
        Check(source.Length is >= 28 and <= 96*1024*1024 && source.StartsWith("ipum"u8) &&
            BinaryPrimitives.ReadInt32LittleEndian(source[4..]) == source.Length - 8 &&
            source.EndsWith(EndFile), "invalid IPU file or truncated data.");
        int w = BinaryPrimitives.ReadUInt16LittleEndian(source[8..]);
        int h = BinaryPrimitives.ReadUInt16LittleEndian(source[10..]);
        int count = BinaryPrimitives.ReadInt32LittleEndian(source[12..]);
        Check(w == 352 && h == 240 && count is > 0 and <= 9000, "unsupported video dimensions or duration.");
        source = source[16..^4];
        bool mpeg1 = source[0] == 0x80;

        using var output = new MemoryStream(ipu.Length + count * 64);
        var header = new Header(output);
        for (int i = 0; i < count; ++i)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int end = source.IndexOf(EndFrame);
            Check(end is >= 1239 and <= 1048576, "missing or invalid picture " + i);
            var picture = source[..end];
            source = source[(end+4)..];
            byte flags = picture[0];
            Check(flags is 0 or 0x60 or 0x80 && mpeg1 == (flags == 0x80), "mixed or unknown coding flags.");
            Check((picture[1] & 0xC0) == 0x40 && (picture[1] & 0x3E) != 0, "expected initial intra quantizer.");

            if (i % 30 == 0)
            {
                // NTSC 30000/1001 fps. Use 4:3 display aspect for this 352x240 raster.
                header.Start(0xb3);
                header.Bits(w,12); header.Bits(h,12); header.Bits(mpeg1 ? 12 : 2,4); header.Bits(4,4);
                header.Bits(0x3ffff,18); header.Bits(1,1); header.Bits(112,10); header.Bits(0,3);
                if (!mpeg1)
                {
                    header.Start(0xb5);
                    header.Bits(1,4); header.Bits(0x48,8); header.Bits(1,1); header.Bits(1,2);
                    header.Bits(0,16); header.Bits(1,1); header.Bits(0,16);
                }
                // Independent I-pictures, closed GOP with non-drop time code.
                header.Start(0xb8);
                header.Bits(0,6); header.Bits(i/1800,6); header.Bits(1,1);
                header.Bits(i/30%60,6); header.Bits(0,6); header.Bits(1,1); header.Bits(0,1);
            }
            header.Start(0);
            header.Bits(i%30,10); header.Bits(1,3); header.Bits(0xffff,16); header.Bits(0,1);
            if (!mpeg1)
            {
                header.Start(0xb5);
                header.Bits(8,4); header.Bits(0xffff,16); header.Bits(0,2); header.Bits(3,2);
                header.Bits(0,1); header.Bits(1,1); header.Bits(0,1);
                header.Bits((flags >> 5) & 3,2); // non-linear quantizer and alternate intra VLC
                header.Bits(0,2); header.Bits(1,1); header.Bits(1,1); header.Bits(0,1);
            }
            header.Start(1);
            // The IPU packet has an explicit initial quantizer but omits slice syntax.
            // Prefix 00001 (q), 0 (extra_bit_slice), 1 (first macroblock increment).
            // Preserve every compressed coefficient and macroblock, including DC prediction.
            var encoded = picture[1..];
            int pos = (int)output.Position;
            output.SetLength(pos + encoded.Length + 1);
            var dest = output.GetBuffer().AsSpan(pos, encoded.Length+1);
            dest[0] = (byte)(10 | encoded[0] >> 7);
            for (int k = 1; k < encoded.Length; ++k)
                dest[k] = (byte)((encoded[k-1] << 1) | (encoded[k] >> 7));
            dest[^1] = (byte)(encoded[^1] << 1);
            output.Position = output.Length;
        }
        Check(source.IsEmpty, "trailing bytes or frame-count mismatch.");
        header.Start(0xb7);
        return output.ToArray();
    }

    sealed class Header(Stream target)
    {
        int value, used;

        internal void Bits(int v,int n)
        {
            for (int bit = n-1; bit >= 0; --bit)
            {
                value = (value << 1) | ((v >> bit) & 1);
                if (++used != 8) continue;
                target.WriteByte((byte)value);
                used = value = 0;
            }
        }

        internal void Start(byte code)
        {
            if (used > 0) Bits(0, 8-used);
            target.Write([0,0,1,code]);
        }
    }
}
