using System.Text.Json;

namespace Forge.Core;

// Reviewed native substitutions for the individual people behind stock Types.
// Keep the original host for every unmapped move and the underlying abilities.
internal sealed record SharedStyle(string Label,CpuLogic Logic,params (int Slot,int Move)[] Choices)
{
    internal static SharedStyle? For(Entry e)=>Package.Candidate(e) switch{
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
    };

    internal MovePlan Apply(MovePlan source){
        var slots=source.Moves==null
            ?Enumerable.Range(0,292).Select(_=>new int?[]{null,0,0,0}).ToArray()
            :JsonSerializer.Deserialize<Dictionary<string,int?[][]>>(source.Moves)!["slots"];
        foreach(var (slot,id) in Choices)
            slots[slot]=[id,slot is 70 or 72 or 262?1:0,0,slot is 70 or 156 or 157 or 188 or 209 or 262?1:0];
        var count=slots.Count(x=>x[0]!=null);
        return new(source.Donor,JsonSerializer.Serialize(new{slots}),
            $"{Label}. {count} native move choices. Other slots inherit the base.\n"+
            string.Join("\n",slots.Select((v,i)=>(v,i)).Where(x=>x.v[0]!=null).Select(x=>$"Slot {x.i} → {x.v[0]}")),count);
    }
}
