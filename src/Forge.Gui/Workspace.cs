using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;
using Forge.Core;
namespace Forge.Gui;

public abstract class Notify : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Set<T>(ref T field,T value,[CallerMemberName]string key=""){field=value;PropertyChanged?.Invoke(this,new(key));}
}
public sealed class Card(Entry entry) : Notify
{
    public Entry Entry=>entry;
    public System.Windows.Visibility PickVisibility{get;init;}=System.Windows.Visibility.Collapsed;
    bool picked;
    public bool Picked{get=>picked;set=>Set(ref picked,value);}
    public string Number{get;init;}="";
    public string Display=>entry.ReplacementName??entry.Name;
    public string Detail=>entry.Id+"    "+(entry.ReplacementName!=null?entry.Name:entry.Id=="0322"?"Hollywood":entry.Kind);
    BitmapSource? thumb;
    public BitmapSource? Thumb{get=>thumb;set=>Set(ref thumb,value);}
}
public sealed class Workspace:Notify
{
    string title="Model preview",caption="Select a source and your portable game folder",stats="",notes="Use a copy of the game for testing. Review each change before installing.",build="SYM   /   PS2",count="",status="Ready",advice="",media="";
    Card[] items=[];
    public Card[] Items{get=>items;set=>Set(ref items,value);}
    public string Title{get=>title;set=>Set(ref title,value);}
    public string Caption{get=>caption;set=>Set(ref caption,value);}
    public string Notes{get=>notes;set=>Set(ref notes,value);}
    public string Stats{get=>stats;set=>Set(ref stats,value);}
    public string Status{get=>status;set=>Set(ref status,value);}
    public string Count{get=>count;set=>Set(ref count,value);}
    public string Build{get=>build;set=>Set(ref build,value);}
    public string Media{get=>media;set=>Set(ref media,value);}
    public string Advice{get=>advice;set=>Set(ref advice,value);}
}
