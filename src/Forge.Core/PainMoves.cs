using System.Text.Json;

namespace Forge.Core;

// HCTP has its own field layout and move names. Never interpret its character
// number as a SYM wrestler, even when the first few roster positions coincide.
internal static class PainMoves
{
    static string Base(Entry e)
    {
        string id=Package.Candidate(e);
        if(Unm.StockHeightCode(id)!=null)return id;
        return e.Family switch{
            "04" or "23" or "57"=>"jeff_hardy",
            "08" or "47"=>"bradshaw",
            "17" or "19" or "44"=>"kurt_angle",
            "18" or "28" or "30"=>"dean_malenko",
            "26" or "33" or "35" or "64"=>"andre_the_giant",
            "31" or "38" or "41" or "42" or "48"=>"trish_stratus",
            "36"=>"mr_ass","37"=>"eddie_guerrero","39"=>"the_rock",
            "40" or "43"=>"x_pac","45"=>"shawn_michaels",
            "60" or "66"=>"test","61"=>"edge",
            _=>"triple_h"
        };
    }

    public static MovePlan Suggest(Entry e,SymMoveProfile? profile)
    {
        if(profile!=null && (profile.Name!=e.Name || profile.Profile!="00"+e.Family))
            throw new ArgumentException("The HCTP record belongs to a different wrestler.");
        string donor=Base(e);
        if(profile==null)return new(donor,null,"Uses this No Mercy base when no reviewed HCTP move record is available.",0);
        int?[][] slots=Enumerable.Range(0,292).Select(_=>new int?[]{null,0,0,0}).ToArray();
        List<string> report=[];
        void Set(string source,string choice,int id,params int[] positions){
            var open=positions.Where(i=>slots[i][0]==null).ToArray();
            if(open.Length==0)return;
            foreach(int i in open){
                slots[i][0]=id;
                if(i is 70 or 72 or 81 or 83 or 262)slots[i][1]=1;
                if(i is 70 or 81 or 155 or 156 or 157 or 188 or 192 or 196 or 198 or 211 or 262)slots[i][3]=1;
            }
            report.Add($"{source} → {choice} ({id}, slots {string.Join(", ",open)})");
        }
        foreach(var m in new[]{profile.First,profile.Second}.DistinctBy(m=>m.Id)){
            void Front(string choice,int id){
                if(slots[70][0]==null)Set(m.Name,choice,id,70);
                else Set(m.Name,choice,id,72);
            }
            void Air(string choice,int id)=>Set(m.Name,choice,id,262);
            void Legs(string choice,int id)=>Set(m.Name,choice,id,157,240);
            string label=m.Name;
            bool Is(string name)=>label.StartsWith(name,StringComparison.OrdinalIgnoreCase);
            if(Is("The People's Elbow"))Set(label,"People's Elbow",8170,211,212);
            else if(Is("The Rock Bottom")||Is("Book End"))Front("Rockbottom",1820);
            else if(Is("Stone Cold Stunner"))Front("Stone Cold Stunner",1980);
            else if(Is("Pedigree"))Front("Pedigree",1720);
            else if(Is("The Last Ride"))Front("Last Ride",1630);
            else if(Is("Chokeslam")||Is("Show Stopper"))Front("Huge Chokeslam",1520);
            else if(Is("Five-Star Frog")||Is("Frog Splash"))Air("Frog Splash",12470);
            else if(Is("Angle Lock"))Legs("Ankle Lock",11740);
            else if(Is("Angle Slam"))Front("Olympic Slam",1700);
            else if(Is("Lionsault"))Set(label,"Springboard Lionsault",12930,278);
            else if(Is("The Walls Of Jericho"))Set(label,"Walls Of Jericho",16800,157);
            else if(Is("Crossface"))Set(label,"Crippler Crossface",16720,156);
            else if(Is("Diving Headbutt"))Air("Diving Headbutt",12450);
            else if(Is("Edgecution"))Front("Flowing DDT",1470);
            else if(Is("Unprettier"))Set(label,"Impaler",7540,81,83);
            else if(Is("Twist Of Fate")||Is("Extreme Twist"))Front("Twist Of Fate",2140);
            else if(Is("Swanton Bomb"))Air("Swanton Bomb",12510);
            else if(Is("Lita Diving"))Air("Back Flip Splash",12420);
            else if(Is("Bubba Cutter")||Is("Dudley Dog")||Is("RKO"))Front("3/4 Turn Neck Breaker",2180);
            else if(Is("Single Leg Crab"))Legs("Single Leg Crab",11830);
            else if(Is("Super Kick")||Is("Sweet Chin Music"))Front("Sweet Chin Music",2080);
            else if(Is("The Regal Stretch")||Is("STF"))Legs("STF",11850);
            else if(Is("Steiner Recliner")||Is("Camel Clutch"))Set(label,"Camel Clutch",11670,156,238);
            else if(Is("DDT"))Front("DDT 01",510);
            else if(Is("Big Boot"))Set(label,"Big Boot",5690,188,205);
            else if(Is("Clothesline From Hell"))Set(label,"Clothesline from Hell",6880,192,196,198);
            else if(Is("Powerbomb 16"))Front("Powerbomb Pin with Slide",1740);
            else if(Is("Powerbomb")||Is("Spinning Out Powerbomb"))Front("Powerbomb Pin 02",840);
            else if(Is("Rikishi Driver"))Front("Rikishi Driver",1800);
            else if(Is("Figure-4 Leg Lock"))Legs("Figure 4 Leg Lock",11760);
            else if(Is("Fame Asser"))Front("Fame Asser",1420);
            else if(Is("Brainbuster DDT"))Front("Brainbuster DDT",1280);
            else if(Is("F-U"))Front("Death Valley Driver",540);
            else if(Is("F-5"))Front("Fireman Carry to Pancake",630);
            else if(Is("Eye Of The Hurricane")||Is("Curtain Call"))Set(label,"Reverse DDT Drop",7580,81,83);
            else if(Is("Jackhammer"))Front("Jack Hammer",1560);
            else if(Is("Spear"))Set(label,"Spear",7270,192,196,198);
            else if(Is("Piledriver"))Front("Piledriver 01",16480);
            else if(Is("Diving Fist Drop"))Air("Elbow Drop",12360);
            else if(Is("Shooting Star Press"))Air("Shooting Star Press",12500);
            else if(Is("Overdrive")||Is("Final Cut"))Front("Falling Neck Breaker",620);
            else if(Is("The Money Shot"))Air("Body Splash",12320);
            else if(Is("Back Tazzmission"))Set(label,"Tazzmission",7640,81,83);
            else if(Is("Jackknife"))Front("Jackknife Powerbomb",1570);
            else report.Add(label+" · no reviewed substitution");
        }
        // Only fill regular slots when that selection was actually on the disc.
        foreach(var m in profile.Moves.Where(m=>m.Offset>=36)){
            if(m.Name.StartsWith("Spear ",StringComparison.Ordinal))Set(m.Name,"Spear",7270,192,196);
            if(m.Name.StartsWith("Powerslam ",StringComparison.Ordinal))Set(m.Name,"Powerslam",920,30);
            if(m.Name.StartsWith("Big Boot ",StringComparison.Ordinal))Set(m.Name,"Big Boot",5690,188);
            if(m.Name.StartsWith("Belly To Belly ",StringComparison.OrdinalIgnoreCase))Set(m.Name,"Belly to Belly Suplex",380,35);
            if(m.Name.StartsWith("Running Shoulder Attack",StringComparison.Ordinal))Set(m.Name,"Shoulder Block",7260,194);
        }
        if(slots[70][0] is int normal)slots[72][0]??=normal;
        if(slots[72][0]!=null)slots[72][1]=1;
        int count=slots.Count(row=>row[0]!=null);
        report.Insert(0,$"{count} No Mercy slot choices. Unmapped moves keep the {donor} base.");
        return new(donor,count==0?null:JsonSerializer.Serialize(new{slots}),string.Join(Environment.NewLine,report),count);
    }
}
