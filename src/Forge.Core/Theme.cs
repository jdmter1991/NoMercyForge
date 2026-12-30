using System.Buffers.Binary;
using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>Source-only PS2 ADS conversion. The output is a stereo PCM folder theme.</summary>
public static class Theme
{
    /// <summary>Resolve the reviewed singles entrance setting, including shared team tracks.
    /// Track 42 is the show's generic fallback, not an individual wrestler theme.</summary>
    public static int? Track(Catalog c, Entry e)
    {
        if (c.Hctp) return c.EntranceCue(e,false);
        if (!c.Reviewed || c.Pal || e.Kind is not ("Wrestler" or "Accessory") ||
            e.Id.Length != 4 || !int.TryParse(e.Id[..3], out int profile) || profile > 66)
            return null;
        byte[] record = c.Raw(c.Find("M/CHAR/0" + e.Id[..3]));
        Require(record.Length > 320 && record[320] == profile, "Inconsistent entrance profile");
        // The music selector reads the current value at +0x13F. +0x13B differs for three profiles.
        int track = record[319];
        return track is >= 43 and <= 119 ? track : null;
    }

    public static string PathFor(int track)
    {
        Require((uint)track < 128, "Track outside the supplied ADS range");
        return FormattableString.Invariant($"ADS/BGM{track / 30}/BGM{track:000}.ADS");
    }

    public static byte[] Read(Catalog c, int track) => c.Hctp ? c.EntranceStream(track,false,default) : Wav(c.Media(PathFor(track)));

    /// <summary>Decode one pass over the ADS stream. Keep the original sample rate,
    /// channel order, and duration. Folder playback controls repeats.</summary>
    public static byte[] Wav(byte[] ads, CancellationToken cancel = default)
    {
        Require(ads.Length is >= 72 and <= 33554432 && ads.AsSpan().StartsWith("SShd"u8)
            && I32(ads, 4) == 24 && I32(ads, 8) == 0x10 && I32(ads, 16) == 2
            && ads.AsSpan(32, 4).SequenceEqual("SSbd"u8), "Expected stereo SYM ADPCM ADS");
        int rate = I32(ads, 12), block = I32(ads, 20), bytes = I32(ads, 36);
        Require(rate is 41000 or 44100 or 48000 && block is 16 or 32 &&
            bytes == ads.Length - 40 && bytes % (block * 2) == 0, "Invalid ADS length, rate or interleave");

        int pcmBytes = checked(bytes / 16 * 28 * 2);
        var wav = new byte[44 + pcmBytes];
        "RIFF"u8.CopyTo(wav);
        "WAVEfmt "u8.CopyTo(wav.AsSpan(8));
        "data"u8.CopyTo(wav.AsSpan(36));
        void Word(int p, int x) => BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(p), x);
        Word(4, pcmBytes + 36);
        Word(16, 16);
        Word(20, 1 | (2 << 16)); // PCM, 2 channels
        Word(24, rate);
        Word(28, rate * 4);
        Word(32, 4 | (16 << 16)); // 4 bytes per sample pair, 16 bits per channel
        Word(40, pcmBytes);

        ReadOnlySpan<int> coef1 = [0, 60, 115, 98, 122];
        ReadOnlySpan<int> coef2 = [0, 0, -52, -55, -60];
        for (int channel = 0; channel < 2; channel++)
        {
            int a = 0, b = 0, dst = 44 + 2 * channel;
            for (int pos = 40 + block * channel; pos < ads.Length; pos += 2 * block)
            {
                if ((dst & 0x1ffff) < 256) cancel.ThrowIfCancellationRequested();
                for (int f = pos; f < pos + block; f += 16)
                {
                    int shift = ads[f] & 15, filter = ads[f] >> 4, flags = ads[f + 1];
                    Require(filter < 5 && shift <= 12 && flags <= 7, "Invalid ADS frame");
                    for (int j = 0; j < 28; j++, dst += 4)
                    {
                        int packed = ads[f + 2 + j / 2];
                        int nibble = (packed >> (4 * (j & 1))) & 15;
                        int delta = ((nibble ^ 8) - 8) << (12 - shift);
                        // Flag 7 pads the terminal block, often with 0x77 bytes.
                        int sample = flags == 7 ? 0 : delta + (a * coef1[filter] + b * coef2[filter]) / 64;
                        b = a;
                        a = sample;
                        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(dst),
                            (short)Math.Clamp(sample, short.MinValue, short.MaxValue));
                    }
                }
            }
        }
        return wav;
    }
}
