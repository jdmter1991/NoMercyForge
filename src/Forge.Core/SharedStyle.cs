using System.Text.Json;

namespace Forge.Core;

// Reviewed native substitutions for the individual people behind stock Types.
// Keep the original host for every unmapped move and the underlying abilities.
internal sealed record SharedStyle(string Label,CpuLogic Logic,params (int Slot,int Move)[] Choices)
{
    internal static SharedStyle? Signature(string name)=>Package.SafeId(name) switch{
        "sting" or "surfer_sting" or "crow_sting"=>new("Reverse DDT, Scorpion Deathlock and corner splash",
            new(1,0,1,81,1,3,157,2,0,1,2,2,1),
            (70,1850),(72,1850),(81,7580),(83,2980),(113,3740),(129,8120),(157,16770),
            (196,6870),(202,7460),(224,12990),(225,16020),(226,13950),(227,10150),(228,14910),
            (229,10390),(230,10150),(231,11090),(232,11230),(235,9940)),
        "warrior" or "ultimate_warrior" or "the_ultimate_warrior"=>new("Military press, running clothesline and Big Splash",
            new(0,0,1,70,0,1,209,3,1,1,3,1,2),
            (70,790),(72,790),(81,2730),(83,2730),(113,3760),(129,8110),(196,6880),(202,7460),
            (209,7800),(211,8110),(224,12990),(225,16040),(226,13870),(227,14910),(228,9770),
            (229,9910),(230,14910),(231,11100),(232,11240),(235,15400)),
        _=>null
    };

    // The entrance scene queries the 184-byte Rev 1 move block directly.
    // Keep those choices in sync with slots 224–226 in moves.json.
    internal static byte[] Entrance(string name,byte[] record){
        if(Signature(name) is not {} style)return record;
        bool run=style.Choices.Single(x=>x.Slot==225).Move==16040;
        var result=record.ToArray();
        void Put(int pos,int width,int value){
            for(int bit=width-1;bit>=0;bit--,pos++){
                int mask=128>>(pos%8);
                result[pos/8]=(byte)((result[pos/8]&~mask)|(((value>>bit)&1)!=0?mask:0));
            }
        }
        Put(1071,12,1);             // No stage routine or prop
        Put(1083,9,run?3:1);        // RUN or Generic 01
        Put(1092,11,run?21:29);     // Shamrock or Taunt 001
        Put(212*8+3,1,run?0:1);    // Inverted ability 5: zero selects the slide
        return result;
    }

    internal static CustomFighter WithSignature(CustomFighter c,string name){
        if(Signature(name) is not {} style)return c;
        var moves=c.Moves.ToArray();
        foreach(var (slot,id) in style.Choices)moves[slot]=Choice(slot,id);
        var abilities=c.Abilities.ToArray();
        style.Logic.Values().CopyTo(abilities,42);
        abilities[5]=moves[225][0]==16040?1:0;
        byte[] record=new byte[216];
        Convert.FromHexString(c.PackedStats).CopyTo(record,184);
        return c with{Moves=moves,Abilities=abilities,
            PackedStats=Convert.ToHexString(style.Logic.Apply(record,false).AsSpan(184))};
    }

    private static int[] Choice(int slot,int id)=>
        [id,slot is 70 or 72 or 262?1:0,0,slot is 70 or 81 or 156 or 157 or 188 or 209 or 262?1:0];

    internal static SharedStyle? For(Entry e)=>Signature(e.ReplacementName??e.Name)??(Package.Candidate(e) switch{
        "jerry_lawler"=>new("Punches, Piledriver and diving elbow in place of the diving fist drop",
            new(3,0,0,70,3,2,262,1,1,1,1,2,0),
            (2,250),(4,270),(30,520),(70,16480),(72,16480),(90,3360),(113,3850),
            (172,4830),(174,4910),(179,6620),(188,5930),(262,12360)),
        "jim_ross"=>new("Power grapples, Powerslam and Big Splash for the slam and splash sequence",
            new(0,1,0,70,1,0,209,3,2,2,3,0,1),
            (4,270),(25,1020),(30,920),(70,920),(72,920),(172,4750),(179,6620),(209,7800)),
        "earl_hebner"=>new("Defensive counters, turnbuckle punches and a grounded Crossface for the standing version",
            new(1,1,1,0,1,1,156,3,2,2,4,0,2),
            (3,290),(30,520),(92,3140),(113,3850),(123,3810),(156,16720),(172,4900),(174,4960)),
        "michael_cole"=>new("Leg kicks and dropkicks set up the Figure Four",
            new(1,0,1,0,1,1,157,2,2,2,3,1,1),
            (3,10),(30,520),(157,11760),(174,4910),(178,5820),(190,6540),(240,11760)),
        "debra"=>new("Low Blow, slap, snapmare and small package. Slap substitutes for the second finisher",
            new(3,0,0,70,3,3,0,1,1,2,2,1,0),
            (1,90),(3,290),(30,16360),(40,1030),(70,1950),(72,1950),(172,4900),(175,5050),(188,5750)),
        "ivory"=>new("Driver and slap finishers, suplexes and dropkicks. Rikishi Driver substitutes for the Samoan Driver",
            new(1,1,1,70,3,3,0,3,1,1,1,2,1),
            (3,290),(5,16580),(30,520),(40,1030),(70,1800),(72,1950),(90,3360),(173,4790),(178,5810)),
        _=>null
    });

    internal MovePlan Apply(MovePlan source){
        var slots=source.Moves==null
            ?Enumerable.Range(0,292).Select(_=>new int?[]{null,0,0,0}).ToArray()
            :JsonSerializer.Deserialize<Dictionary<string,int?[][]>>(source.Moves)!["slots"];
        foreach(var (slot,id) in Choices)
            slots[slot]=Array.ConvertAll(Choice(slot,id),x=>(int?)x);
        var count=slots.Count(x=>x[0]!=null);
        return new(source.Donor,JsonSerializer.Serialize(new{slots}),
            $"{Label}. {count} native move choices. Other slots inherit the base.\n"+
            string.Join("\n",slots.Select((v,i)=>(v,i)).Where(x=>x.v[0]!=null).Select(x=>$"Slot {x.i} → {x.v[0]}")),count);
    }
}
