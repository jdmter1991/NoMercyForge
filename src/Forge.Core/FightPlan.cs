using System.Text.Json;
using System.Text.Json.Serialization;
using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>Session choices keyed by source family, shared by every outfit.</summary>
public sealed record PlayStyle(bool SourceMoves,bool SourceLogic,CpuLogic? Custom=null,bool? BootLegDrop=null);
public sealed record FightPlan(string Base,string? SourceCpu,CpuLogic? Stock,CpuLogic? Suggested,
    PlayStyle Options,bool CanWriteLogic,string Summary,MovePlan Moves)
{
    public bool ChainActive {get;init;}
    [JsonIgnore] internal byte[]? Packed {get;init;}

    public static FightPlan Review(Catalog c,Entry e,string donor,bool replace,PlayStyle? preview=null)
    {
        var source=SymMoveProfile.Read(c,e);
        var moves=NewMoves.Suggest(e,source);
        var options=preview??c.Edits.Style(e,replace);
        var row=c.Records?.Get(donor);
        CpuLogic? stock=row==null?null:CpuLogic.Read(row);
        bool hogan=Package.IsHogan(e);
        bool chain=hogan && options.SourceMoves && options.BootLegDrop!=false && c.Records!=null;
        if(chain)moves=HoganChain.Link(moves);
        int route=options.SourceMoves?Signature(e,moves):0;
        var suggested=chain?CpuLogic.HoganWhip:
            hogan && options.SourceMoves?CpuLogic.Hogan:
            stock==null?null:Estimate(e,source,stock,route);
        var personal=options.SourceMoves?SharedStyle.For(e):null;
        if(personal!=null)suggested=personal.Logic;
        bool write=options.SourceLogic && row!=null;
        var logic=options.Custom??suggested;
        string why=!options.SourceLogic?"Keeps the base CPU settings.":
            !write?c.LogicRom==null?"Select your USA Rev 1 ROM for CPU settings. Moves still work without it.":
                "This custom base has no matching Rev 1 record. Its CPU settings are inherited.":
            options.Custom!=null?"Your CPU choices apply to all outfits.":
            personal!=null?"Individual native tendencies. "+personal.Label+".":
            chain?"Frequent taunts and aggressive strikes. Hogan favors the Irish whip SPECIAL and picks up grounded opponents late in the match.":
            hogan && options.SourceMoves?"Power style, frequent taunts and a preference for the Leg Drop at the head.":
            e.ReplacementName!=null?"Uses the corrected wrestler’s base and reviewed moves. The original slot's behavior is ignored.":
            source==null?"Inherits the selected base, with a preferred move when mapped.":
            "Estimates No Mercy tendencies from the source profile, ratings and mapped moves.";
        byte[]? packed=write && logic!=null?logic.Apply(row!,hogan):null;
        string name=e.ReplacementName??e.Name;
        if(options.SourceMoves && row!=null && SharedStyle.Signature(name)!=null)
            packed=SharedStyle.Entrance(name,packed??row);
        return new(donor,source?.CpuProfile,stock,suggested,options,row!=null,why,moves){
            ChainActive=chain,Packed=packed
        };
    }

    // Only propose routes with a move actually present in this mapping.
    static int Signature(Entry e,MovePlan plan)
    {
        if(plan.Moves==null)return 0;
        using var doc=JsonDocument.Parse(plan.Moves);
        var slots=doc.RootElement.GetProperty("slots");
        int[] preferred=e.Hctp?e.Family switch{
            "19"=>[156],"04" or "13" or "56" or "57"=>[262],"05"=>[157],"47"=>[70],"00"=>[211],_=>[]
        }:e.Family switch{
            "000"=>[211],"004" or "013" or "056" or "057"=>[262],
            "005" or "006" or "017" or "018" or "030"=>[157],"009"=>[156],
            "024"=>[198,70],"032"=>[209],_=>[]
        };
        foreach(int slot in preferred.Concat([70,81,156,157,155,158,262,198,209,211]))
            if(slots[slot][0].ValueKind==JsonValueKind.Number)return slot;
        return 0;
    }

    static CpuLogic Estimate(Entry e,SymMoveProfile? profile,CpuLogic donor,int route)
    {
        var result=donor;
        if(profile!=null && profile.Ratings.Length>=4){
            // Source decision trees aren't interchangeable with AKI byte fields.
            // These are reviewed tendencies for the profile assignments, with
            // attack ratings as a fallback for shared or generic profiles.
            int[] a=profile.Ratings;
            int style=profile.CpuProfile switch{
                "COM4/3" or "COM4/10" or "COM4/15" or "SM02" or "SM09"=>3,
                "COM4/4" or "COM4/7" or "COM4/8" or "COM4/16" or "COM4/33" or "SM06" or "SM07" or "SM16"=>1,
                "COM4/6" or "COM4/12" or "COM4/36" or "SM05"=>2,
                "COM4/9" or "COM4/13" or "COM4/17" or "COM4/20" or "COM4/29" or "SM08" or "SM23" or "SM25"=>0,
                _ when e.Hctp=>a[0]>=18?0:a[2]>=18?2:a[3]>=18?1:donor.Style,
                _=>a[0]>=3 && a[0]>=a[2] && a[0]>=a[3]?0:
                    a[1]>=3 && a[1]>a[0] && route==262?2:a[2]>=a[3] && a[2]>=3?1:
                    a[3]>=3 && a[3]>=a[0]?3:donor.Style
            };
            // These characters share generic source profiles despite very
            // different finishers. Keep the specific finisher as the tie-break.
            if(e.Hctp && e.Family is "39" or "60")style=0;
            if(route is 261 or 262)style=2;
            if(route is >=155 and <=158)style=1;
            result=style switch{
                0=>donor with{Style=0,EarlyStanding=0,EarlyGround=1,LateStanding=3,LateGround=3,AttackMix=3},
                1=>donor with{Style=1,EarlyStanding=1,EarlyGround=1,LateStanding=1,LateGround=1,AttackMix=3},
                2=>donor with{Style=2,EarlyStanding=2,EarlyGround=2,LateStanding=2,LateGround=2,AttackMix=2,Outside=4},
                3=>donor with{Style=3,EarlyStanding=0,EarlyGround=0,LateStanding=0,LateGround=3,AttackMix=1,Aggression=1},
                _=>donor
            };
        }
        if(e.ReplacementName=="Scott Hall")
            result=donor with{Style=0,EarlyStanding=0,AttackMix=2,Taunts=0};
        if(route==0)return result;
        bool ground=route is >=155 and <=158 or 211 or 261 or 262;
        return result with{
            FirstChoice=ground?0:route,SecondChoice=ground?route:0,
            LateGround=route switch{209 or 211=>0,>=155 and <=158=>1,261 or 262=>2,_=>3}
        };
    }
}
