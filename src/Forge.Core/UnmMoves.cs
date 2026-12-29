using System.Text.Json;

namespace Forge.Core;

public static partial class Unm
{
    // Brisco and Patterson share Jim Ross's stock roster entry (0x0904).
    public const string HoganBase="jim_ross";

    // Native slot numbers, not PS2 animation IDs. Set all of the base's active
    // grapples and attacks instead of carrying over the announcer's defaults.
    // 45..60 and 287 belong to the conventional (non-shoot) grapple layout.
    static readonly (int Slot, int Move)[] HoganSelections =
    [
        (1,180),(2,250),(3,270),(4,210),                 // headlock punch, overhand, scoop, knee
        (5,16360),(10,16520),(15,16230),(20,16490),     // headlock, ribs, arm wrench, piledriver
        (25,320),(30,16250),(35,16570),(40,16530),      // bearhug, Back Body Flip, stall suplex, sweep
        (45,1100),(50,16540),(55,790),(60,920),         // clothesline, breaker, military press, powerslam
        (70,2000),(72,2000),                             // front SPECIAL, Strong Lariat
        (73,2500),(74,2590),(75,2530),(76,2550),         // atomic drop, pendulum, rake, falling backdrop
        (77,2680),(78,2690),(79,2540),(80,2600),
        (81,2730),(83,2730),                             // rear SPECIAL, Big Clothesline
        (84,3070),(85,3090),                             // reversal elbows and groin kick
        (86,3160),(88,3300),(90,3360),(92,3190),(94,3390), // Irish whips
        (96,16630),(104,3590),(105,3660),
        (108,3820),(113,3850),(118,3760),(123,3810),    // shoulder thrusts, ten punches, flurry, clotheslines
        (128,3980),(129,3980),                           // superplex
        (130,4180),(132,4180),(134,4180),(136,4180),(138,4190),(139,4190),
        (141,4230),(142,4250),(145,4280),(146,4290),(148,4320),(149,4350),(150,4380),(152,4420),
        (163,4580),(164,4620),(165,4650),(168,4700),
        (172,4800),(173,4890),(174,4910),(175,4950),    // punches and front kicks
        (176,6200),(177,5740),(178,6200),(179,4890),
        (180,5330),(181,5380),(183,5440),(184,5490),(185,5580),
        (186,6200),(188,5690),(190,6090),                // punch, Big Boot, Inoki-style enzuigiri
        (192,6880),(194,7260),(196,6880),(198,6880),   // running lariat and shoulder block
        (200,7260),(202,7050),(204,7260),(205,5690),    // corner / rebound
        (207,7730),(208,7770),
        (209,7980),(210,7850),(211,8160),(212,8160),    // standing and running drops
        (213,8670),(214,9120),(215,8230),(216,8230),    // stomps
        (217,9210),(218,4460),(219,4480),(222,4510),(223,4530),
        // The numbered lists are local to each menu. 032 in the ring
        // is not the same ID as 032 in the post-walk celebration list.
        (224,13020),(225,16020),(226,9510),              // Brisco ear cup, generic walk, 032
        (227,15180),(228,9870),(229,10740),(230,15430), // 032 ear, 082 point, 169 short flex, 057 SPECIAL
        (231,11190),(232,11290),(233,11350),(234,11440),(235,10000),
        (236,11520),(238,11670),(240,11790),(242,11870),(244,12030),(246,12050),
        (256,12170),(257,12170),(261,12360),(262,12370),(263,12200),(264,12360),
        (265,12540),(266,12540),(271,12780),(287,16480)
    ];

    public static int HoganOverrideCount=>HoganSelections.Length;

    /// <summary>For a separate Hogan only. Replacements retain the original moves.</summary>
    public static string? HoganMoves()
    {
        // A null move means "keep the donor's move and flags" in read_slots.
        int?[][] slots = Enumerable.Range(0, 292).Select(_ => new int?[] { null, 0, 0, 0 }).ToArray();
        foreach (var (slot,move) in HoganSelections)
        {
            slots[slot][0]=move;
            if(slot is 70 or 72 or 81 or 83) slots[slot][1]=1;
            // Native match unpacking carries flag 3 into bit 15, used by CPU logic.
            if(slot is 3 or 30 or 55 or 70 or 188 or 192 or 196 or 198 or 205 or 209 or 211 or 227)
                slots[slot][3]=1;
        }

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

    public static string MoveReport(bool chain=false) => string.Join(Environment.NewLine,
        $"Hogan has {HoganOverrideCount} No Mercy move and taunt selections. Brisco and Patterson share the Jim Ross roster entry.",
        "With SPECIAL active, stand at the head of a downed opponent and press B for the Leg Drop. Running Leg Drops remain regular attacks.",
        chain?"Front SPECIAL • Big Boot → Leg Drop   S damage (5 + 40). Irish whip SPECIAL also triggers the boot, ear cup and running leg drop.":
            "Front SPECIAL • Strong Lariat. A verified USA Rev 1 ROM enables Big Boot → Leg Drop.",
        "Rear SPECIAL • Big Clothesline.",
        "Axe Bomber approximation — run and press B for Clothesline from Hell. His alternate running attack is a shoulder block.",
        "Big Boot and Jump Round Dropkick 02 are strong strikes. The latter is the closest match here to his Japanese enzuigiri.",
        "Brisco entrance, ear cup (032), pointing (082), quick flex (169), SPECIAL pose (057) and victory flex (095).",
        "Other moves include scoop slam, bearhug, military press, delayed suplex, powerslam and the ten-punch corner attack.");
}
