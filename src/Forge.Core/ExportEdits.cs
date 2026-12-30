using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using static Forge.Core.Formats;

namespace Forge.Core;

// Session edits belong to one open source. Neither the disc nor the original banks are written.
public sealed class ExportEdits
{
    readonly ConcurrentDictionary<string,string> names=new();
    readonly ConcurrentDictionary<(string Family,bool Replace),PlayStyle> styles=new();
    public bool UseSourceOnMatches {get;set;}
    public bool InheritCpu {get;set;}
    public bool? BootLegDrop {get;set;}
    public PlayStyle Style(Entry e,bool replace){
        bool use=!replace || UseSourceOnMatches || SharedStyle.For(e)!=null;
        return styles.GetValueOrDefault((e.Family,replace),new PlayStyle(use,use && !InheritCpu,null,BootLegDrop));
    }
    public void SetStyle(Entry e,bool replace,PlayStyle? style){
        Require(e.Kind=="Wrestler","Select a wrestler to edit moves and CPU settings.");
        style?.Custom?.Validate();
        if(style==null)styles.TryRemove((e.Family,replace),out _);
        else styles[(e.Family,replace)]=style;
    }
    readonly ConcurrentDictionary<(string Key,int Member,string Name),Surface> maps=new();
    public string Name(Entry e)=>names.GetValueOrDefault(e.Family,"");
    public void Rename(Entry e,string value){
        Require(e.Kind=="Wrestler","Select a wrestler to rename.");
        value=value.Trim();
        Require(value.Length<=20 && value.All(ch=>ch is >= ' ' and <= '~'),"Use up to 20 printable ASCII characters for the export name.");
        if(value.Length==0)names.TryRemove(e.Family,out _);
        else names[e.Family]=value;
    }
    internal void ApplyName(Entry e,JsonObject json){
        string name=Name(e).ToUpperInvariant();
        if(name.Length==0)return;
        json["name"]=name;
        var last=name.Split(' ')[^1];
        json["short_name"]=last[..Math.Min(last.Length,10)];
    }
    static (string,int,string) Key(Asset a,Surface t)=>(a.Source.Key,a.Member,t.Name);
    public bool Changed(Asset a,Surface t)=>maps.ContainsKey(Key(a,t));
    public void Restore(Asset a,Surface t)=>maps.TryRemove(Key(a,t),out _);
    public void Replace(Asset a,Surface t,Surface donor){
        Require(a.Textures.Count(x=>x.Name==t.Name)==1 && a.Textures.Contains(t),"Select a unique target texture.");
        Require(t.Width==donor.Width && t.Height==donor.Height && donor.Rgba.Length==checked(t.Width*t.Height*4),"Choose a texture with matching pixel dimensions.");
        maps[Key(a,t)]=donor with{Name=t.Name,Rgba=donor.Rgba.ToArray()};
    }
    internal void Apply(Entry e,int member,List<Surface> textures){
        for(int i=0;i<textures.Count;i++)
            if(maps.TryGetValue((e.Key,member,textures[i].Name),out var t))
                textures[i]=t with{Rgba=t.Rgba.ToArray()};
    }
}
