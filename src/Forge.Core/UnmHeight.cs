namespace Forge.Core;

public static partial class Unm
{
    /// <summary>USA Rev 1 primary costume height code for a native stock folder.</summary>
    // Roster table at ROM 0x47D24, 4 pointers per ordinal. The primary record
    // starts at BE32(table + 16 * ordinal) - 0x80000000 + 0xC00. Height is byte 6.
    // Ordinal 14 is Benoit in this stock ROM even when the port reserves 0x201
    // for a Big Show add-on. Taka and Jim Ross have costume-specific variants.
    public static int? StockHeightCode(string id) => id.ToLowerInvariant() switch
    {
        "dean_malenko" or "eddie_guerrero" => 8,
        "scotty_too_hotty" or "tazz" => 9,
        "chris_benoit" or "christian" or "essa_rios" or "grand_master_sexay" or
            "perry_saturn" or "taka_michinoku" => 10,
        "chris_jericho" => 11,
        "al_snow" or "x_pac" => 12,
        "hardcore_holly" or "jeff_hardy" or "ken_shamrock" or "mark_henry" or
            "matt_hardy" or "rikishi" or "shawn_michaels" => 13,
        "cactus_jack" or "d_von_dudley" or "faarooq" or "kurt_angle" or "mankind" or
            "mick_foley" or "road_dogg" or "steve_austin" or "steve_blackman" or
            "val_venis" => 14,
        "british_bulldog" or "dlo_brown" or "steven_richards" => 15,
        "buh_buh_ray_dudley" or "edge" or "mr_ass" or "triple_h" => 16,
        "the_rock" => 17,
        "albert" or "big_boss_man" or "bradshaw" or "godfather" or "viscera" => 18,
        "undertaker" => 22,
        "bull_buchanan" or "kane" or "test" => 24,
        "andre_the_giant" => 35,
        "earl_hebner" or "ho" or "ivory" or "jim_ross" or "linda_mcmahon" or
            "lita" or "mae_young" or "stephanie_mcmahon" or "terri" or "the_kat" or
            "trish_stratus" => 36,
        "chyna" or "shane_mcmahon" or "tori" or "vince_mcmahon" => 37,
        "crash" => 39,
        _ => null
    };

    /// <summary>Convert a native roster height code to the game's model scale factor.</summary>
    // core_superstar_height, core_size_code_scale and wh_slot_model_scale in the
    // port. Codes 36-39 are body presets. Preserve the integer truncation step.
    // For the weighted route, use a nominal 87 * NativeScale(code) pelvis fit.
    // In the reviewed straight standing animations 0x2DDE and 0x2DE0, bone 1
    // has Y=97 before its -10 part offset (arcade_bones.cpp, ROM byte 0x48AD3).
    // skin_slot anchors to that live bone, then applies the file's own lengths.
    // Other stances and grapples change the root position and foot contact.
    public static float NativeScale(int code)
    {
        if ((uint)code>255) throw new ArgumentOutOfRangeException(nameof(code));
        int size = code switch
        {
            36 => 0, 37 => 106, 38 => 247, 39 => 56,
            _ => Math.Min(code,35)*255/36
        };
        return (float)(0.97 + (float)(size * (0.12/255.0)));
    }
}
