using System.Text.Json;

namespace Forge.Core;

public static partial class Unm
{
    // Menu list membership was checked against both USA Rev 1 layouts.
    // 192 and 196 cover the normal running strike under both run flags.
    // Leave the alternate strikes, corner attacks and unrelated donor choices intact.
    static readonly (int Slot, int Move)[] HoganSelections =
    [
        (30,16250), (94,3390),                     // Back Body Flip, Spinebuster
        (188,5690),                                // Big Boot
        (192,6880), (196,6880),                    // Clothesline from Hell, an Axe Bomber approximation
        (209,7980),                                // Standing Leg Drop
        (211,8160), (212,8160),                    // Running Leg Drop
        (213,8670), (214,9120)                     // Stomp 01 in each ground list
    ];

    /// <summary>For a separate Hogan only. Replacements retain the original moves.</summary>
    public static string? HoganMoves()
    {
        // A null move means "keep the donor's move and flags" in read_slots.
        int?[][] slots = Enumerable.Range(0, 292).Select(_ => new int?[] { null, 0, 0, 0 }).ToArray();
        foreach (var (slot,move) in HoganSelections) slots[slot][0] = move;

        // native_logic_rt redirects standing ground strikes 209/210 to this
        // extra entry at the head with SPECIAL. The running attacks stay regular.
        var finish = new Dictionary<string, int>
        {
            ["6"] = 40, ["7"] = 0, ["8"] = -15, ["18"] = 5, ["19"] = 2
        };
        return JsonSerializer.Serialize(new
        {
            slots,
            extra = new[] { new { move = 7980, use = "legdrop", special = true, record = finish } }
        });
    }

    /// <summary>Describe the native choices, controls and limits for the separate Hogan preset.</summary>
    public static string MoveReport() => string.Join(Environment.NewLine,
        "New Hogan only. Replacements keep their moves. Uses No Mercy animations.",
        "Leg Drop finisher (7980) — With SPECIAL active, stand at the downed opponent's head and press B. The port redirects slot 209 or 210.",
        "Axe Bomber approximation — Run toward a standing opponent and press B. Slots 192 and 196 use Clothesline from Hell (6880). The ROM has no named Axe Bomber.",
        "Regular attacks include Big Boot (188), Leg Drop (209), running Leg Drop (211 and 212) and Stomp (213 and 214).",
        "Back Body Flip (30) and Spinebuster (94) complete the 10 overrides. The other 282 slots come from the donor.");
}
