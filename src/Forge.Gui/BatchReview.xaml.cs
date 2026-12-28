using Forge.Core;
using System.Windows;

namespace Forge.Gui;

public partial class BatchReview:Window
{
    sealed class Row(Upgrade item)
    {
        public Upgrade Value{get;}=item;
        public bool Ready=>Value.Status=="Ready";
        public bool Selected{get;set;}=item.Status=="Ready";
        public string Look=>string.Join("  ",Value.Slots);
        public string Color=>Ready?"#77EAD0":Value.Status=="Installed"?"#B4CBE8":"#FFBD52";
    }
    readonly Row[] rows;

    public BatchReview(Upgrade[] entries,string path,Catalog c,bool copy=false){
        Resources=Application.Current.MainWindow.Resources;
        InitializeComponent();
        Destination.Text=path;
        if(copy){
            Confirm.Content="Create export folder";
            UndoInfo.Text="Copy the contents into a stock game. Back up before replacing files.";
        }
        Profile.Text=c.Game.ToUpperInvariant()+"     /     ULTIMATE NO MERCY";
        var readyBodies=entries.Where(r=>r.Status=="Ready").Select(r=>c.Find(r.Source)).ToArray();
        Themes.IsChecked=Themes.IsEnabled=readyBodies.Any(e=>Theme.Track(c,e)!=null);
        Trons.IsChecked=Trons.IsEnabled=readyBodies.Any(e=>Package.Video(c,e)!=null);
        Availability.Text=Themes.IsEnabled || Trons.IsEnabled?"Include mapped media for new upgrades only.":"No mapped media for new upgrades.";
        rows=entries.Select(x=>new Row(x)).ToArray();
        int ready=rows.Count(x=>x.Ready),installed=rows.Count(x=>x.Value.Status=="Installed");
        Totals.Text=$"{ready} ready    /    {installed} installed    /    {rows.Length-ready-installed} excluded";
        Refresh();
    }
    void Refresh(){
        List.ItemsSource=rows.Where(r=>r.Ready || r.Value.Status=="Installed" || ShowOther.IsChecked==true).ToArray();
        Blank.Visibility=List.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
        Count();
    }
    void Count(){
        int n=rows.Count(x=>x.Selected);
        Selected.Text=$"{n} wrestlers selected   /   {rows.Where(x=>x.Selected).Sum(x=>x.Value.Slots.Length)} outfit slots";
        Confirm.IsEnabled=n>0;
    }
    void Filter(object s,RoutedEventArgs e){if(rows!=null)Refresh();}
    void Update(object s,RoutedEventArgs e)=>Count();
    void All(object s,RoutedEventArgs e){foreach(var r in rows)r.Selected=r.Ready;Refresh();}
    void None(object s,RoutedEventArgs e){foreach(var r in rows)r.Selected=false;Refresh();}
    void Accept(object s,RoutedEventArgs e){if(Selection().Count>0)DialogResult=true;}
    public HashSet<string> Selection()=>rows.Where(x=>x.Ready && x.Selected).Select(r=>r.Value.Source).ToHashSet();
}
