using System.Text.Json;
using System.Text.RegularExpressions;

namespace Forge.Core;

// Match identities across games without merging the different people who share
// one stock No Mercy selection box. Only a deliberate checkbox can replace a hit.
public sealed class ExportedRoster
{
    readonly HashSet<string> people=new(StringComparer.OrdinalIgnoreCase);
    static string Canonical(string name)=>Package.SafeId(name) switch{
        "the_undertaker"=>"undertaker","d_von_dudley" or "d_von"=>"d_von_dudley",
        "bubba_ray_dudley"=>"buh_buh_ray_dudley","the_big_valbowski"=>"val_venis",
        "billy" or "billy_gunn"=>"mr_ass","scotty_2_hotty"=>"scotty_too_hotty",
        "hollywood_hulk_hogan" or "hollywood_hogan" or "hulk_hogan"=>"hulk_hogan",
        var value=>value
    };
    public ExportedRoster(IEnumerable<SmoothEntry> entries){
        foreach(var x in entries){
            if(string.IsNullOrEmpty(x.Id))continue;
            string key=Regex.Replace(x.Id,@"^(?:forge_type_|mod_|(?:sym|hctpu?)_[0-9]{2,3}_)","");
            if(key==x.Id)key=Regex.Replace(key,@"^(?:hcp|sym)_(.+)_200[23]$","$1");
            people.Add(Canonical(key));
            if(!string.IsNullOrEmpty(x.Name))people.Add(Canonical(x.Name));
        }
    }
    public bool Contains(Entry e)=>people.Contains(Canonical(Package.Candidate(e))) ||
        people.Contains(Canonical(e.ReplacementName??e.Name));
    public static ExportedRoster Read(string destination){
        string folder=Path.Combine(destination,"wrestlers","Forge");
        if(!File.Exists(Path.Combine(folder,"Roster.json")))return new([]);
        var entries=new List<SmoothEntry>();
        foreach(string root in SmoothRoster.Folders(folder)){
            var file=new FileInfo(Path.Combine(root,"Roster.json"));
            if(file.Length>8*1024*1024 || file.LinkTarget!=null)throw new InvalidDataException("Invalid destination roster.");
            entries.AddRange(JsonSerializer.Deserialize<SmoothEntry[]>(File.ReadAllBytes(file.FullName))
                ??throw new InvalidDataException("Empty destination roster."));
        }
        return new(entries);
    }
}
