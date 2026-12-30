using System.Text.Json;

namespace Forge.Core;

/// <summary>A suggested base and a sparse moves.json for a new independent wrestler.</summary>
public sealed record MovePlan(string Donor, string? Moves, string Report, int Overrides);

/// <summary>Reviewed SYM profiles to No Mercy (USA Rev 1) menu choices. For additions only.</summary>
public static class NewMoves
{
    public static MovePlan Suggest(Entry e) => Suggest(e, null);

    public static MovePlan Suggest(Entry e, SymMoveProfile? profile)
    {
        var mapped=Map(e,profile);
        return SharedStyle.For(e)?.Apply(mapped)??mapped;
    }
    static MovePlan Map(Entry e, SymMoveProfile? profile)
    {
        if (e.Kind != "Wrestler" || e.Id.Length != 4)
            throw new ArgumentException("Select a wrestler to suggest moves.", nameof(e));
        if(e.ReplacementName=="Scott Hall"){
            int?[][] hall=Enumerable.Range(0,292).Select(_=>new int?[]{null,0,0,0}).ToArray();
            hall[70]=[1530,1,0,1];hall[72]=[1530,1,0,0];hall[30]=[920,0,0,0];
            return new("triple_h",JsonSerializer.Serialize(new{slots=hall}),
                "Scott Hall uses Insider Edge for the front SPECIAL and a Powerslam. The original slot's moves are omitted.",3);
        }
        if(e.ReplacementName=="Shane McMahon")return new("shane_mcmahon",null,"Inherits Shane McMahon's stock moves.",0);
        if(Package.IsHogan(e))return new(Unm.HoganBase,Unm.HoganMoves(),Unm.MoveReport(),Unm.HoganOverrideCount);
        if(e.Hctp)return PainMoves.Suggest(e,profile);
        string key = "0" + e.Id[..3];
        if (profile != null && (profile.Profile != key || profile.Name != e.Name))
            throw new ArgumentException("The move profile belongs to a different wrestler.", nameof(profile));

        // A null move leaves all three flags and the original selection to the base.
        // Keep ordinary and SPECIAL controls separate. No animation data, custom
        // move records, damage or AI changes are required.
        int?[][] slots = Enumerable.Range(0, 292).Select(_ => new int?[] { null, 0, 0, 0 }).ToArray();
        List<string> lines = [];
        int count = 0;
        void Set(string description, int move, params int[] positions)
        {
            foreach (int i in positions)
            {
                if (slots[i][0] != null) throw new InvalidOperationException("Duplicate move slot " + i);
                slots[i][0] = move;
                if (i is 70 or 72 or 81 or 83 or 262) slots[i][1] = 1;
                if(i is 70 or 81 or 94 or 128 or 155 or 156 or 157 or 158 or 188 or 192 or 196 or 198 or 209 or 211 or 262)
                    slots[i][3]=1;
                count++;
            }
            string role = slots[positions[0]][1] == 1 ? "SPECIAL, " : "";
            string location = positions.Length == 1 ? "slot" : "slots";
            lines.Add($"{description} ({move}, {role}{location} {string.Join(", ", positions)})");
        }
        void Front(string text, int move) => Set(text, move, 70, 72);
        void Rear(string text, int move) => Set(text, move, 81, 83);
        void Air(string text, int move) => Set(text, move, 262);
        void Legs(string text, int move) => Set(text, move, 157, 240);
        void Run(string text, int move) => Set(text, move, 192, 196);
        void Strike(string text, int move) => Set(text, move, 188);

        // M/CHAR 0x18 and 0x1a are the two SYM finisher fields. Where the
        // original move does not exist in No Mercy, list the substitution
        // explicitly. A regular strike is never promoted to a new finisher.
        string donor = Package.Candidate(e);
        switch (key)
        {
            case "0004":
                donor = "eddie_guerrero";
                Air("Five-Star Frog Splash → Frog Splash", 12470);
                Strike("RVD Spinning Back Kick → Spinning Back Kick", 6530);
                break;
            case "0008":
                donor = "the_rock";
                Front("Book End → Rockbottom", 1820);
                Strike("Booker T Special → Axe Kick only", 5610);
                break;
            case "0010":
                Set("Edgecution → Flowing DDT", 1470, 70);
                Set("Edgecution → DDT 02", 520, 72);
                Run("Edge Spear → Spear", 7270);
                break;
            case "0017":
                donor = "dean_malenko";
                Strike("Power Of The Punch → Haymaker Punch", 5930);
                Legs("Regal Stretch → STF", 11850);
                break;
            case "0018":
                donor = "chris_jericho";
                Front("Super Kick → Sweet Chin Music", 2080);
                Legs("Single Leg Crab", 11830);
                break;
            case "0019":
                donor = "steve_austin";
                Set("Diamond Cutter → 3/4 Turn Neck Breaker", 2180, 70);
                Set("Spiral Bomb", 1940, 72);
                break;
            case "0026":
                donor = "andre_the_giant";
                Set("Show Stopper → Huge Chokeslam", 1520, 70);
                Set("Final Cut → Falling Neck Breaker", 620, 72);
                break;
            case "0028":
                donor = "x_pac";
                Set("Buzzsaw Kick → Low Spinning Back Kick", 8600, 213);
                Set("Buzzsaw Kick → Low Spinning Back Kick", 9060, 214);
                Strike("Tajiri Spinning Kick → Jump Spinning Hook Kick", 6060);
                break;
            case "0030":
                donor = "dean_malenko";
                Legs("Figure-4 Leg Lock", 11760);
                Set("Big Back Chop → Multiple Chops", 3800, 108);
                break;
            case "0031":
                donor = "trish_stratus";
                Strike("Rico Spinning Kick → Back Spinning Heel Kick", 5670);
                Front("Woman's Special Slap → Stephanie Slap", 1950);
                break;
            case "0033":
                donor = "undertaker";
                Front("Jackknife → Jackknife Powerbomb", 1570);
                Strike("Big Boot", 5690);
                break;
            case "0034":
                donor = "x_pac";
                Strike("Rico Spinning Kick → Back Spinning Heel Kick", 5670);
                Run("Roundhouse Dropkick → Front Round Dropkick", 7060);
                break;
            case "0035":
                donor = "mr_ass";
                Front("Super Kick → Sweet Chin Music", 2080);
                Rear("Torture Rack", 3040);
                break;
            case "0040":
                donor = "taka_michinoku";
                Front("Hurri Chokeslam → Chokeslam", 460);
                Rear("Eye Of The Hurricane → Reverse DDT Drop", 7580);
                break;
            case "0041":
                donor = "lita";
                Air("Molly Go Round Pin → Senton Splash", 12400);
                Front("Double Wrist Suplex Pin → Chicken Wing Suplex Pin", 440);
                break;
            case "0042":
                donor = "trish_stratus";
                Set("Woman's Special Slap → Stephanie Slap", 1950, 70);
                Set("Diving Reverse DDT → Inverted DDT", 1540, 72);
                break;
            case "0043":
                donor = "crash";
                Set("Dudley Dog → 3/4 Turn Neck Breaker without springboard", 2180, 70);
                Set("Jumping Tornado DDT → Jump Swinging DDT", 1590, 72);
                Set("Jumping Tornado DDT → Tornado DDT", 4000, 118);
                break;
            case "0044":
                donor = "kurt_angle";
                Set("F-Five → Fireman Carry to Pancake without the full spin", 630, 70);
                Set("Double Powerbomb Pin → Triple Powerbomb Pin, one extra lift", 1200, 72);
                break;
            case "0045":
                donor = "edge";
                Run("Gore → Spear", 7270);
                break;
            case "0046":
                donor = "cactus_jack";
                Front("Raven Effect → Flowing DDT", 1470);
                break;
            case "0047":
                donor = "kurt_angle";
                Air("Kurt Diving Moonsault → Back Flip Splash", 12420);
                Rear("German Suplex Pin", 2850);
                break;
            case "0049":
                donor = "chyna";
                Front("Fisherman DDT", 650);
                Legs("Single Leg Crab", 11830);
                break;
            case "0050":
                donor = "jim_ross";
                Legs("Figure-4 Leg Lock", 11760);
                lines.Add("Flash Magic 10 has no reviewed match.");
                break;
            case "0053":
                donor = "vince_mcmahon";
                Front("Piledriver", 16480);
                Air("Diving Fist Drop → Elbow Drop", 12360);
                break;
            case "0054":
                donor = "linda_mcmahon";
                Strike("Low Blow → Chyna Low Blow", 5750);
                lines.Add("Shattered Dreams has no reviewed corner equivalent.");
                break;
            case "0057":
                donor = "jeff_hardy";
                Air("Shooting Star Press", 12500);
                Rear("Unprettier → Impaler", 7540);
                break;
            case "0061":
                donor = "edge";
                Set("Overdrive → Falling Neck Breaker", 620, 70);
                Set("Complete Shot → Downward Spiral", 1400, 72);
                break;
            case "0064":
                donor = "test";
                Set("DDT 2 → DDT 02", 520, 70);
                Set("Test Neckbreaker → Falling Neck Breaker", 620, 72);
                break;
            case "0066":
                donor = "val_venis";
                Rear("Curtain Call → Reverse DDT Drop", 7580);
                Strike("Shattered Dreams → Chyna Low Blow without the corner setup", 5750);
                break;
            case "0022" or "0090" or "0091" or "0092":
                return new("kane", null, "Ambiguous source identity. Choose a base manually. All 292 slots are inherited.", 0);

            // Separate editions of stock wrestlers inherit the same identity.
            // Only match source actions that have a reviewed native counterpart.
            case "0000":
                Front("Rock Bottom", 1820);
                Set("People's Elbow", 8170, 211, 212);
                break;
            case "0001": Front("Stone Cold Stunner", 1980); break;
            case "0002": Front("Pedigree", 1720); break;
            case "0003":
                Set("Last Ride", 1630, 70);
                Set("Undertaker Chokeslam → Huge Chokeslam", 1520, 72);
                break;
            case "0005":
                Front("Angle Slam → Olympic Slam", 1700);
                Legs("Angle Lock → Ankle Lock", 11740);
                break;
            case "0006":
                Set("Lionsault Pin → Springboard Lionsault", 12930, 278);
                Set("Walls Of Jericho", 16800, 157);
                break;
            case "0007":
                Set("Kane Chokeslam → Huge Chokeslam", 1520, 70);
                Set("Kane Powerbomb Pin → Super Powerbomb Pin", 2040, 72);
                break;
            case "0009":
                Air("Diving Headbutt → Benoit Diving Headbutt", 12450);
                Set("Crossface → Crippler Crossface", 16720, 156);
                break;
            case "0011":
                Rear("Unprettier → Impaler", 7540);
                Set("Reverse Tornado DDT → Tornado DDT", 4000, 118);
                break;
            case "0012":
                Front("Twist Of Fate", 2140);
                Air("Hardy Boyz Leg Drop → Guillotine Leg Drop", 12370);
                break;
            case "0013":
                Air("Swanton Bomb", 12510);
                Front("Twist Of Fate", 2140);
                break;
            case "0014": Air("Lita Diving Moonsault → Back Flip Splash", 12420); break;
            case "0015":
                Front("Bubba Cutter → 3/4 Turn Neck Breaker", 2180);
                Rear("Bubba Bomb → Full Nelson Driver", 7520);
                break;
            case "0016": Front("Piledriver", 16480); break;
            case "0020":
                Set("Woman's Special Slap → Stephanie Slap", 1950, 70);
                Set("Pedigree", 1720, 72);
                break;
            case "0021":
                Strike("Finishing Punch → Haymaker Punch", 5930);
                Front("Stunner → Mac Stunner", 1660);
                break;
            case "0023":
                Set("Dominator", 1370, 70);
                Set("Powerbomb Pin", 830, 72);
                break;
            case "0024":
                Front("Clothesline From Hell → Power Clothesline", 1760);
                Run("Clothesline From Hell", 6880);
                break;
            case "0025": Strike("Test Big Boot → Big Boot", 5690); break;
            case "0027": Set("Stratusfear → Frankensteiner", 3890, 118); break;
            case "0029":
                Set("BANZAI Drop → Rikishi Banzai Drop", 12760, 270);
                Front("Rikishi Driver", 1800);
                break;
            case "0036":
                Front("Fame Asser", 1420);
                Rear("One and Only → Full Nelson Face Drop", 7530);
                break;
            case "0037":
                Front("Baldo Bomb → Two Handed Chokeslam", 2150);
                Set("Spinning Rack Pancake → Rack Pancake", 2950, 77);
                break;
            case "0038":
                Set("Worm → Scotty Worm Chop", 8040, 209);
                Set("Lita Tornado DDT → Tornado DDT", 4000, 118);
                break;
            case "0039": Rear("Back Tazzmission → Tazzmission", 7640); break;
            case "0048": Front("X-Factor", 2170); break;
            case "0051": Set("Standing Crossface → Crippler Crossface on the mat", 16720, 156); break;
            case "0052": Set("Ultimate Slam & Splash → Big Splash only", 7800, 209); break;
            case "0055": Strike("Low Blow → Chyna Low Blow", 5750); break;
            case "0056":
                Air("Frog Splash Pin → Frog Splash", 12470);
                Set("El Paso → Texas Cloverleaf", 16790, 157);
                break;
            case "0058": Front("Snowplow", 1920); break;
            case "0059":
                Front("Bearhug", 320);
                Set("Big Splash Pin → Big Splash", 7800, 209);
                break;
            case "0060": Front("Woman's Special Slap → Stephanie Slap", 1950); break;
            case "0062":
                Air("Money Shot Pin → Body Splash", 12320);
                Legs("Reverse Leg Lock → Reverse Figure 4 Leg Lock", 11810);
                break;
            case "0063": Set("Falcon Arrow", 590, 72); break;
            case "0065":
                Front("Sweet Chin Music", 2080);
                Air("Diving Elbow Drop Pin → Elbow Drop", 12360);
                break;
            default:
                return new("kane", null, "Unknown profile. Choose a base manually. All 292 slots are inherited.", 0);
        }

        // Match ordinary moves only in their source categories. Resolve
        // collisions by priority, keeping every reviewed signature above.
        if (profile != null)
        {
            void Match(int category, string source, string native, int move, params int[] positions)
            {
                if (positions.Any(i => slots[i][0] != null)) return;
                var hit = Array.Find(profile.Moves, m => m.Category == category && m.Name == source);
                if (hit != null) Set(source == native ? source : $"{source} → {native}", move, positions);
            }
            Match(4, "European Uppercut", "European Uppercut", 110, 1);
            Match(4, "Elbow Strike", "Elbow Strike", 90, 1);
            Match(4, "Club To Neck 3", "Club to Neck", 60, 2);
            Match(4, "Club To Neck 2", "Club to Neck", 60, 2);
            Match(4, "Headlock And Punch 2", "Headlock and Punch", 180, 2);
            Match(4, "Snapmare 2", "Snapmare", 290, 3);
            Match(4, "Arm Drag 3", "Arm Drag", 10, 3);
            Match(4, "Scoop Slam 2", "Scoop Slam", 270, 4);
            Match(4, "Snap Suplex", "Snap Suplex", 16560, 5);
            Match(4, "Suplex 2", "Suplex", 16580, 5);
            Match(4, "Suplex 3", "Suplex", 16580, 5);
            Match(5, "Strong Bearhug", "Bearhug", 320, 25);
            Match(5, "Sidewalk Slam 2", "Sidewalk Slam", 1020, 25);
            Match(4, "Sidewalk Slam 2", "Sidewalk Slam", 1020, 25);
            Match(5, "DDT 2", "DDT 02", 520, 30);
            Match(4, "DDT 2", "DDT 02", 520, 30);
            Match(5, "Russian Leg Sweep 1", "Russian Leg Sweep", 16530, 30);
            Match(5, "Headlock Takedown", "Headlock Takedown", 16360, 30);
            Match(5, "Shoulder Breaker", "Shoulder Breaker", 16540, 35);
            Match(5, "Rib Breaker", "Rib Breaker", 16520, 35);
            Match(5, "Neckbreaker 3", "Neck Breaker", 16460, 35);
            Match(5, "Shoulder Thrusts", "Shoulder Thrusts", 16550, 35);
            Match(5, "Backslide Pin 1", "Backslide Pin", 330, 40);
            Match(5, "Small Package", "Small Package", 1030, 40);
            Match(5, "Suplex 2", "Suplex", 16580, 40);
            Match(5, "Suplex 3", "Suplex", 16580, 40);
            Match(6, "Snap Jab", "Jab", 4830, 172);
            Match(6, "Body Punch", "Body Punch", 4750, 172);
            Match(6, "Woman's Slap 1", "Woman's Slap", 4900, 172);
            Match(6, "Back Chop 1", "Chop", 4760, 173);
            Match(6, "Back Chop 2", "Chop", 4770, 173);
            Match(6, "Elbow Smash 1", "Elbow Strike", 4790, 173);
            Match(6, "Tajiri Low Kick", "Low Kick", 4960, 174);
            Match(6, "Toe Kick 1", "Front Kick", 4910, 174);
            Match(6, "Toe Kick 2", "Front Kick", 4920, 174);
            Match(6, "Middle Kick 1", "Middle Kick", 5050, 175);
            Match(6, "Middle Kick 2", "Middle Kick", 5060, 175);
            Match(6, "Austin Punches 1", "Austin Punch", 5600, 176);
            Match(6, "Dropkick 2", "Dropkick 02", 5810, 178);
            Match(6, "Front Dropkick 2", "Jumping Front Dropkick", 6010, 178);
            Match(6, "Dropkick To Knee 1", "Dropkick to Knee", 5820, 178);
            Match(6, "Clothesline 3", "Standing Clothesline", 6620, 179);
            Match(6, "Lesnar Clothesline 1", "Standing Clothesline", 6620, 188);
            Match(6, "Spinning Wheel Kick 3", "Spinning Wheel Kick", 6600, 186);
            Match(6, "Spinning Back Kick 2", "Spinning Back Kick 02", 6540, 190);
            Match(7, "Release German Suplex", "German Suplex", 2810, 77);
            Match(8, "Benoit German Suplex", "German Suplex", 2820, 78);
            Match(8, "German Suplex Pin", "German Suplex Pin", 2850, 78);
            Match(8, "Back Side Slam 3", "Back Side Slam", 2720, 79);
            Match(8, "Sleeper Hold 3", "Sleeper Hold", 2650, 80);
            Match(7, "Atomic Drop", "Atomic Drop", 2500, 73);
            Match(7, "Pendulum Backbreaker 2", "Pendulum Back Breaker", 2590, 74);
            Match(7, "Forearm Smash", "Forearm Smash", 2560, 75);
            Match(7, "School Boy Pin 2", "School Boy", 2600, 76);
            Match(7, "Backdrop 1", "Back Drop", 2520, 76);
            Match(8, "Diving Reverse DDT", "Reverse DDT", 2980, 77);
            Match(8, "Abdominal Stretch 2", "Abdominal Stretch", 2490, 77);
            Match(8, "Bulldog", "Bulldog", 2540, 79);
            Match(8, "School Boy Pin 2", "School Boy", 2600, 79);
            Match(9, "Camel Clutch 2", "Camel Clutch", 11670, 238);
            Match(9, "Mounted Punching 1", "Mounted Position Punching", 11600, 236);
            Match(9, "Mahistrol Cradle Pin", "Mahistrol Cradle", 11680, 238);
            Match(9, "Sleeper Hold 8", "Sleeper Hold", 11620, 236);
            Match(9, "Surfboard", "Surfboard Stretch", 11640, 236);
            Match(9, "Fury Punch 3", "Mounted Position Punching", 11600, 236);
            Match(10, "Figure-4 Leg Lock 1", "Figure 4 Leg Lock", 11760, 240);
            Match(10, "Single Leg Crab 1", "Single Leg Crab", 11830, 240);
            Match(10, "Boston Crab", "Boston Crab", 11750, 240);
            Match(10, "Side Leg Lock", "Side Leg Lock", 11820, 240);
            Match(10, "Leg Lock 4", "Leg Lock", 11800, 240);
            Match(10, "Leg Lock 3", "Leg Lock", 11800, 240);
            Match(13, "Rock Stomp", "Rock Stomp", 8020, 209);
            Match(13, "Austin Elbow Drop 1", "Austin Elbow Drop", 7780, 209);
            Match(13, "Leg Drop", "Leg Drop", 7980, 209);
            Match(13, "Flip Splash", "Flip Splash", 7900, 209);
            Match(13, "Knee Drop 2", "Knee Drop", 7960, 209);
            Match(13, "Elbow Drop 4", "Elbow Drop", 7860, 209);
            Match(13, "Angry Stomp", "Stomp", 8090, 210);
            Match(17, "RVD Shoulder Thrusts 2", "Shoulder Thrusts", 3820, 108);
            Match(17, "Shoulder Thrust", "Shoulder Thrusts", 3820, 108);
            Match(17, "Big Chop", "Big Chop", 3740, 113);
            Match(17, "Tornado DDT", "Tornado DDT", 4000, 118);
            Match(17, "Double Underhook Suplex", "Double Underhook Suplex", 3880, 118);
            Match(17, "Frankensteiner", "Frankensteiner", 3890, 118);
            Match(17, "Mudhole Stomping 2", "Mudhole Stomping", 3930, 118);
            Match(17, "Superplex 1", "Superplex", 3980, 123);
            Match(20, "Stink Face 2", "Stink Face", 4110, 128);
            Match(21, "Bronco Buster", "Bronco Buster", 4030, 128);
            Match(22, "Missile Dropkick", "Missile Dropkick", 12220, 256);
            Match(22, "Flying Clothesline", "Flying Clothesline", 12200, 256);
            Match(22, "Shoulder Block 5", "Shoulder Block", 12270, 256);
            Match(22, "Diving Cross Body Pin", "Flying Body Press", 12190, 256);
            Match(22, "Double Axe Handle 3", "Double Axe Handle", 12170, 256);
            Match(22, "Diving Moonsault Pin", "Back Flip Splash", 12420, 261);
            Match(22, "Diving Leg Drop", "Guillotine Leg Drop", 12370, 261);
            Match(22, "Diving Elbow Drop Pin 1", "Elbow Drop", 12360, 261);
            Match(23, "Baseball Slide", "Baseball Slide", 12540, 265);
            Match(24, "Lesnar Clothesline 2", "Clothesline R", 6910, 192, 196);
            Match(24, "Kurt Shoulder Block", "Shoulder Block", 7260, 192, 196);
            Match(24, "Kitchen Sink 1", "Kitchen Sink", 7070, 192, 196);
            Match(24, "Jumping Knee Attack 3", "Jumping Knee Attack", 7180, 192, 196);
            Match(24, "Diving Shoulder", "Diving Shoulder Block", 6970, 192, 196);
            Match(24, "Back Elbow Attack 3", "Back Elbow Smash", 6830, 192, 196);
            Match(24, "Flying Forearm Smash 2", "Diving Forearm Smash", 6960, 192, 196);
            Match(28, "Spear", "Spear", 7270, 192, 196);
            Match(29, "Spinning Wheel Kick 5", "Spinning Wheel Kick", 7290, 192, 196);
            Match(29, "Kurt Shoulder Block", "Shoulder Block", 7260, 192, 196);
            Match(29, "Kitchen Sink 1", "Kitchen Sink", 7070, 192, 196);
            Match(30, "Running Leg Drop", "Leg Drop", 8160, 211, 212);
            Match(30, "Flip Senton Attack", "Senton Splash", 8200, 211, 212);
            Match(34, "Kurt Belly To Belly", "Belly to Belly Suplex", 3170, 86);
            Match(34, "Whirl Back Breaker", "Tilt A Whirl Back Breaker", 3410, 86);
            Match(34, "Powerslam", "Powerslam", 3300, 88);
            Match(34, "Sleeper Hold 4", "Sleeper Hold", 3360, 90);
            Match(34, "Shoulder Back Toss 1", "Back Body Flip", 3140, 92);
            Match(34, "Shoulder Back Toss 2", "Back Body Flip", 3140, 92);
        }
        lines.Insert(0, $"{count} No Mercy slot choices for {e.Name}. The other {292-count} slots come from the selected base.");
        lines.Add("These are native approximations. The arrow shows the source move and its substitute. SPECIAL marks a flagged slot. Other matches keep regular controls.");
        return new(donor, JsonSerializer.Serialize(new { slots }), string.Join(Environment.NewLine, lines), count);
    }
}
