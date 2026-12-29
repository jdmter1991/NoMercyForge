namespace Forge.Core;

// Community-documented Championship mode branches, not a save reader.
// https://gamefaqs.gamespot.com/boards/914112-wwf-no-mercy/60178963
public sealed record Championship(string Name,string Cast,string Alternates)
{
    public static readonly Championship[] Paths=[
        new("WWF Championship",
            "andre_the_giant big_boss_man bradshaw cactus_jack chris_benoit chyna earl_hebner eddie_guerrero faarooq gerald_brisco howard_finkel kane kurt_angle linda_mcmahon mankind michael_cole mick_foley mr_ass pat_patterson road_dogg shane_mcmahon shawn_michaels stephanie_mcmahon steve_austin steven_richards taka_michinoku test the_rock vince_mcmahon x_pac",
            "albert british_bulldog buh_buh_ray_dudley bull_buchanan chris_jericho d_von_dudley dean_malenko essa_rios hardcore_holly ivory ken_shamrock lita rikishi steve_blackman tazz terri the_kat tori triple_h trish_stratus undertaker val_venis"),
        new("Intercontinental",
            "big_boss_man bradshaw buh_buh_ray_dudley bull_buchanan chris_benoit chris_jericho chyna crash d_von_dudley eddie_guerrero edge essa_rios faarooq godfather grand_master_sexay hardcore_holly ho howard_finkel jeff_hardy kane kurt_angle mae_young mankind mark_henry matt_hardy michael_cole mr_ass perry_saturn rikishi road_dogg scotty_too_hotty shane_mcmahon stephanie_mcmahon steven_richards tazz test the_rock triple_h val_venis vince_mcmahon viscera x_pac",
            "al_snow albert andre_the_giant steve_austin british_bulldog christian dean_malenko debra dlo_brown funaki ivory the_kat ken_shamrock lita pat_patterson shawn_michaels steve_austin taka_michinoku the_kat tori trish_stratus undertaker"),
        new("European",
            "big_boss_man bradshaw buh_buh_ray_dudley bull_buchanan chris_benoit chyna d_von_dudley edge faarooq grand_master_sexay hardcore_holly howard_finkel kane ken_shamrock kurt_angle michael_cole mr_ass rikishi road_dogg scotty_too_hotty shane_mcmahon steve_austin steven_richards tazz triple_h val_venis vince_mcmahon viscera x_pac",
            "albert british_bulldog chris_jericho christian crash dean_malenko dlo_brown eddie_guerrero gerald_brisco godfather jeff_hardy mae_young mankind mark_henry matt_hardy pat_patterson paul_bearer perry_saturn stephanie_mcmahon test the_rock"),
        new("Hardcore",
            "al_snow bradshaw cactus_jack faarooq howard_finkel michael_cole shawn_michaels tazz vince_mcmahon",
            "big_boss_man british_bulldog buh_buh_ray_dudley d_von_dudley jerry_lawler linda_mcmahon mankind mick_foley shane_mcmahon"),
        new("Light Heavyweight",
            "christian crash eddie_guerrero essa_rios grand_master_sexay howard_finkel jeff_hardy matt_hardy michael_cole taka_michinoku tazz triple_h x_pac",
            "chris_benoit dean_malenko hardcore_holly ken_shamrock kurt_angle lita scotty_too_hotty steve_blackman vince_mcmahon viscera"),
        new("Women's",
            "howard_finkel ivory lita mae_young michael_cole stephanie_mcmahon the_kat tori triple_h trish_stratus vince_mcmahon",
            "ho jacqueline pat_patterson shane_mcmahon terri x_pac"),
        new("Tag Team",
            "al_snow albert big_boss_man bradshaw british_bulldog buh_buh_ray_dudley bull_buchanan chris_benoit chris_jericho chyna crash d_von_dudley dean_malenko eddie_guerrero edge faarooq funaki gerald_brisco hardcore_holly howard_finkel jeff_hardy ken_shamrock kurt_angle matt_hardy michael_cole pat_patterson perry_saturn rikishi road_dogg scotty_too_hotty shane_mcmahon steve_blackman steven_richards taka_michinoku tazz test triple_h val_venis vince_mcmahon x_pac",
            "andre_the_giant christian dlo_brown essa_rios godfather grand_master_sexay kane linda_mcmahon mae_young mankind mark_henry mick_foley mr_ass paul_bearer shawn_michaels stephanie_mcmahon steve_austin the_rock viscera")
    ];
    public string[] Targets(bool alternates)=> (Cast+(alternates?" "+Alternates:""))
        .Split(' ',StringSplitOptions.RemoveEmptyEntries).Distinct().Order(StringComparer.Ordinal).ToArray();
}

public sealed record StoryPick(Catalog Disc, Upgrade Match)
{
    public string Label=>$"{(Disc.Hctp?"HCTP":Disc.Fixes?"SYM FIXES":"SYM")}   /   {Disc.Find(Match.Source).ReplacementName??Match.Name}   ·   {Match.Slots.Length} outfits   ·   {System.IO.Path.GetFileName(Disc.Source)}";
    public static ILookup<string,StoryPick> Index(IEnumerable<Catalog> discs)=>discs.Where(c=>c.Reviewed)
        .SelectMany(c=>Install.StockMatches(c).Where(m=>m.Status=="Ready" && m.Target!=null)
            .Select(m=>new StoryPick(c,m))).ToLookup(p=>p.Match.Target!);

    public static void Export(CopyExport output, IEnumerable<StoryPick> selection, CancellationToken token,
        IProgress<string>? progress=null,bool themes=true,bool videos=true){
        var picks=selection.ToArray();
        if(picks.Length==0 || picks.Select(p=>p.Match.Target).Distinct().Count()!=picks.Length)
            throw new InvalidDataException("Choose one model per stock wrestler.");
        foreach(var group in picks.GroupBy(p=>p.Disc)){
            var available=Install.StockMatches(group.Key);
            if(group.Any(p=>!available.Any(m=>m.Status=="Ready" && m.Target==p.Match.Target && m.Source==p.Match.Source)))
                throw new InvalidDataException("A story match changed. Reopen Championship stories.");
            output.AddMatches(group.Key,group.Select(p=>p.Match.Source).ToHashSet(),token,progress,themes,videos);
        }
    }
}
