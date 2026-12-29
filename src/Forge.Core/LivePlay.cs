using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;

namespace Forge.Core;

// Numbered export folders are immutable. Index their manifests and timestamps so fresh
// exports become visible on the next launch without touching the previous working set.
public static class LivePlay
{
    public static SmoothPack Prepare(IEnumerable<string> roots,string cache,CancellationToken token=default){
        var files=roots.SelectMany(SmoothRoster.Folders).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(files.Length==0)throw new InvalidDataException("Choose the folder containing your Forge exports.");
        var ids=new Dictionary<string,LineupPick>(StringComparer.OrdinalIgnoreCase);
        var key=new StringBuilder("ForgeLive-v1");
        foreach(var path in files){
            token.ThrowIfCancellationRequested();
            var pack=SmoothRoster.Open(path);
            key.AppendLine(path);
            foreach(var item in new DirectoryInfo(path).EnumerateFiles("*",SearchOption.AllDirectories).OrderBy(f=>f.FullName,StringComparer.Ordinal)){
                key.Append(item.FullName).Append('|').Append(item.Length).Append('|').AppendLine(item.LastWriteTimeUtc.Ticks.ToString());
            }
            foreach(var entry in pack.Entries)ids[entry.Id]=new(pack,entry);
        }
        var hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key.ToString())))[..24];
        var folder=Path.Combine(cache,hash);
        string manifest=Path.Combine(folder,"Roster.json");
        if(File.Exists(manifest) && File.Exists(Path.Combine(folder,"HD","catalog.txt")))
            return new(folder,JsonSerializer.Deserialize<SmoothEntry[]>(File.ReadAllBytes(manifest))!);
        Directory.CreateDirectory(cache);
        var stage=Path.Combine(cache,".preparing-"+Guid.NewGuid().ToString("N"));
        try{
            var pack=MatchLineup.Build(stage,ids.Values.ToArray(),token,true);
            Directory.Move(stage,folder);
            return pack with{Folder=folder};
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }

    public static string Activate(string export,CancellationToken cancel=default){
        if(SmoothRoster.Folders(export).Length==0)return "";
        var cache=Path.Combine(export,".forge");
        Directory.CreateDirectory(cache);
        using var locked=new FileStream(Path.Combine(cache,"catalog.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var pack=Prepare([export],cache,cancel);
        string current=Path.Combine(export,"wrestlers");
        string key=Path.GetFileName(pack.Folder);
        const string marker=".forge-library";
        if(Directory.Exists(current)){
            if(new DirectoryInfo(current).LinkTarget!=null || !File.Exists(Path.Combine(current,marker)))
                throw new IOException("Choose a separate export folder. This wrestlers folder is not managed by Forge.");
            string old=File.ReadAllText(Path.Combine(current,marker));
            if(old==key)return Path.Combine(pack.Folder,"HD");
            if(old.Length!=24 || !old.All(char.IsAsciiHexDigit))throw new InvalidDataException("Invalid library marker.");
            var backup=Path.Combine(cache,old,"wrestlers");
            if(!Directory.Exists(Path.GetDirectoryName(backup)) || Directory.Exists(backup))
                throw new IOException("The previous export cache has moved. Choose a new export folder.");
            File.WriteAllText(Path.Combine(pack.Wrestlers,marker),key);
            Directory.Move(current,backup);
            try{Directory.Move(pack.Wrestlers,current);}
            catch{Directory.Move(backup,current);throw;}
        }else{
            File.WriteAllText(Path.Combine(pack.Wrestlers,marker),key);
            Directory.Move(pack.Wrestlers,current);
        }
        return Path.Combine(pack.Folder,"HD");
    }
}
