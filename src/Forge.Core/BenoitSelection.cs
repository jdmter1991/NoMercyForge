using System.Text.Json;
using System.Text.Json.Nodes;

namespace Forge.Core;

// In the base 0.88.1 roster file_id_native maps 0x205 to 0x201,
// but folder_id_of_native still looks up the exact unmodified ID.
// Keep the replacement for stock references, and bind a selectable
// profile to its existing catalog indices. No second HD pack.
internal static class BenoitSelection
{
    internal const string Id="chris_benoit", Box="forge_benoit_box";

    internal static bool BaseGame(string game){
        var info=Path.Combine(game,"content","firstrun.json");
        if(!File.Exists(info) || Directory.Exists(Path.Combine(game,"wrestlers","No Mercy","big_show")))return false;
        using var doc=JsonDocument.Parse(File.ReadAllBytes(info));
        var root=doc.RootElement;
        return root.TryGetProperty("state",out var state) && state.GetString()=="done"
            && root.TryGetProperty("extras_bits",out var bits) && bits.TryGetInt32(out int i) && i==0
            && root.TryGetProperty("extras_in",out var extras) && extras.ValueKind==JsonValueKind.False;
    }

    internal static void Bind(string active,SmoothEntry row,string targetGame){
        var source=Path.Combine(active,$"model_{row.FirstSlot:D2}");
        var profile=JsonNode.Parse(File.ReadAllBytes(Path.Combine(source,"wrestler.json")))!.AsObject();
        if((string?)profile["replaces"]!=Id || (string?)profile["id"]!=Id)
            throw new InvalidDataException("Expected a Benoit replacement profile.");
        var dest=Path.Combine(active,Box);
        Directory.CreateDirectory(dest);
        foreach(var file in Directory.EnumerateFiles(source,"*",SearchOption.AllDirectories)){
            var relative=Path.GetRelativePath(source,file);
            if(relative=="wrestler.json")continue;
            var target=Path.Combine(dest,relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file,target);
        }
        profile.Remove("replaces");
        profile["id"]=Box;
        profile["name"]??="CHRIS BENOIT";
        profile["short_name"]??="BENOIT";
        // With Big Show disabled the engine has no stats in the 0x205 donor.
        // Match the Rev 1 ordinal 14 record (weight stores pounds over 100).
        profile["height"]??=Unm.StockHeightCode(Id)!.Value;
        profile["weight"]??=120;
        profile["music"]??=47;
        profile["video"]??=39;
        if(profile["moveset"]==null && StockRecords.Discover(Path.Combine(targetGame,"roms"))?.Get(Id) is byte[] stock)
            profile["moveset"]=Convert.ToHexString(stock);
        File.WriteAllBytes(Path.Combine(dest,"wrestler.json"),JsonSerializer.SerializeToUtf8Bytes(profile));
        var familyPath=Path.Combine(active,"families.json");
        var data=JsonNode.Parse(File.ReadAllBytes(familyPath))!;
        var hidden=data["hidden"]!.AsArray();
        // 0x201 is vanilla Benoit only with the optional Big Show pack absent.
        foreach(var key in new[]{"big_show",Id})hidden.Add(new JsonObject{["wrestler"]=key});
        File.WriteAllBytes(familyPath,JsonSerializer.SerializeToUtf8Bytes(data));
    }
}
