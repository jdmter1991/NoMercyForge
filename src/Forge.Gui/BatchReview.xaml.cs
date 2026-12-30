using Forge.Core;
using System.Windows;
using System.Windows.Controls;

namespace Forge.Gui;

public partial class BatchReview:Window
{
    sealed class Row(Upgrade item,Catalog c,ExportedRoster existing)
    {
        public Upgrade Value{get;}=item;
        public string Custom{get;set;}=c.Edits.Name(c.Find(item.Source));
        public bool Independent{get;set;}
        public bool Ready=>Independent || Value.Status is "Ready" or "Add";
        public bool Add=>Independent || Value.Status=="Add";
        public bool Selected{get;set;}
        public string Look=>string.Join("  ",Value.Slots);
        public bool Existing{get;}=existing.Contains(c.Find(item.Source));
        public string Action=>Existing?"Exported":Independent && Value.Status=="Review"?"Check ID":Add?"Add new":Ready?"Replace":Value.Status;
        public string Target=>Add?"Base · "+(Value.Target??NewMoves.Suggest(c.Find(Value.Source)).Donor):Value.Target!=null?SharedSlots.Label(Package.Candidate(c.Find(Value.Source))):"—";
        public string Setup{
            get{
                if(!Ready)return "Unavailable";
                var e=c.Find(Value.Source);
                var style=c.Edits.Style(e,!Add);
                if(Package.IsHogan(e) && style.SourceMoves && style.BootLegDrop!=false && c.LogicRom!=null)return "Moves + CPU  ·  S combo";
                if(style.Custom!=null || Add!=style.SourceMoves || Add!=style.SourceLogic)return "Moves + CPU  ·  Edited";
                return "Moves + CPU";
            }
        }
        public bool Music{get;}=Theme.Track(c,c.Find(item.Source))!=null;
        public bool Video{get;}=Package.Video(c,c.Find(item.Source))!=null;
        public string Details=>(Existing?"Already exported  ·  ":"")+Media;
        string Media=>!Ready?Value.Reason:(Music,Video) switch{
            (true,true)=>c.Hctp && Package.Video(c,c.Find(Value.Source)) is 54 or 57?"Theme + shared video":"Theme + TitanTron",(true,false)=>"Theme only",(false,true)=>"TitanTron only",_=>"No mapped media"};
        public string Color=>Existing?"#AFC2D9":Add?"#FFBD52":Ready?"#77EAD0":"#AFC2D9";
    }
    readonly Row[] rows;
    readonly Catalog source;

    public BatchReview(Upgrade[] entries,string path,Catalog c,bool copy=false){
        source=c;
        Resources=Application.Current.MainWindow.Resources;
        InitializeComponent();
        Destination.Text=path;
        Confirm.Content="Export wrestlers";
        UndoInfo.Text=copy?"Copy the contents of Export into Ultimate No Mercy.":"Updates wrestlers/Forge. Stock folders are preserved.";
        Profile.Text=c.Game.ToUpperInvariant()+"     /     ULTIMATE NO MERCY";
        var existing=ExportedRoster.Read(path);
        rows=entries.Select(x=>new Row(x,c,existing)).OrderByDescending(x=>x.Ready).ThenBy(x=>x.Value.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
        Themes.IsChecked=Themes.IsEnabled=rows.Any(x=>x.Music);
        Trons.IsChecked=Trons.IsEnabled=rows.Any(x=>x.Video);
        Totals.Text=$"{rows.Count(x=>x.Add)} new   /   {rows.Count(x=>x.Value.Status=="Ready")} stock";
        SelectAll.IsEnabled=rows.Any(x=>x.Value.Status=="Ready");
        Separate.IsChecked=true;
        ChangeMode(this,new RoutedEventArgs());
        if(copy && MainWindow.Integrated){
            UndoInfo.Text="Check only the wrestlers you want. Ultimate No Mercy loads your export folder on startup.";
        }
        if(rows.Any(r=>r.Existing))UndoInfo.Text=$"{rows.Count(r=>r.Existing)} already exported. Bulk selection skips them. Check individually to include them.";
        Refresh();
    }
    public bool SourceGame=>Separate.IsChecked==true;
    readonly HashSet<string> previous=[];
    void ChangeMode(object sender,RoutedEventArgs args){
        bool separate=SourceGame;
        if(separate)previous.Clear();
        foreach(var r in rows){
            if(separate && r.Selected)previous.Add(r.Value.Source);
            r.Independent=separate;
            r.Selected=previous.Contains(r.Value.Source);
        }
        Query.Clear();
        Category.SelectedIndex=0;
        Replacements.Visibility=Unavailable.Visibility=separate?Visibility.Collapsed:Visibility.Visible;
        SelectAll.Content=separate?"Select missing models":"Select missing matches";
        SelectAll.ToolTip="Skip identities in the destination roster, including earlier exports from other discs.";
        SelectAll.IsEnabled=rows.Any(r=>separate || r.Value.Status=="Ready");
        Totals.Text=separate?$"{rows.Length} source entries":$"{rows.Count(x=>x.Add)} new   /   {rows.Count(x=>x.Value.Status=="Ready")} stock";
        Confirm.Content=separate?"Export source group":"Export wrestlers";
        Profile.Text=source.Game.ToUpperInvariant()+(separate?"     /     SEPARATE CATEGORY":"     /     ULTIMATE NO MERCY");
        Refresh();
    }
    void Refresh(){
        string term=Query.Text.Trim();
        var shown=rows.Where(r=>Category.SelectedIndex switch{
            1=>r.Add,2=>r.Value.Status=="Ready",3=>r.Selected,4=>!r.Ready,_=>r.Ready
        }).Where(r=>r.Value.Name.Contains(term,StringComparison.OrdinalIgnoreCase) ||
            r.Custom.Contains(term,StringComparison.OrdinalIgnoreCase) || r.Value.Source.Contains(term,StringComparison.OrdinalIgnoreCase) ||
            r.Look.Contains(term,StringComparison.OrdinalIgnoreCase)).ToArray();
        List.ItemsSource=shown;
        Scroller.ScrollToTop();
        Blank.Visibility=shown.Length==0?Visibility.Visible:Visibility.Collapsed;
        Count();
    }
    void Count(){
        var chosen=rows.Where(r=>r.Selected).ToArray();
        int n=chosen.Length,added=chosen.Count(x=>x.Add);
        Selected.Text=$"{added} new   /   {n-added} replacements   /   {chosen.Sum(r=>r.Value.Slots.Length)} outfits";
        if(SourceGame)Selected.Text=$"{n} separate   /   {chosen.Sum(r=>r.Value.Slots.Length)} outfits   /   {chosen.Count(r=>r.Value.Status=="Review")} IDs to check";
        Availability.Text=$"{(Themes.IsChecked==true?chosen.Count(r=>r.Music):0)} themes   /   {(Trons.IsChecked==true?chosen.Count(r=>r.Video):0)} videos selected";
        Confirm.IsEnabled=n>0;
    }
    void Filter(object s,RoutedEventArgs e){if(rows!=null)Refresh();}
    void Update(object s,RoutedEventArgs e){if(Category.SelectedIndex==3)Refresh();else Count();}
    void All(object s,RoutedEventArgs e){
        foreach(var r in rows.Where(r=>!r.Existing && (SourceGame || r.Value.Status=="Ready")))r.Selected=true;
        Refresh();
    }
    void None(object s,RoutedEventArgs e){foreach(var r in rows)r.Selected=false;Refresh();}
    void Moves(object s,RoutedEventArgs e){
        if(s is not Button {DataContext:Row row} || !row.Ready)return;
        try{
            var entry=source.Find(row.Value.Source);
            string donor=row.Value.Target??NewMoves.Suggest(entry).Donor;
            new MoveReview(source,entry,donor,!row.Add){Owner=this}.ShowDialog();
            List.Items.Refresh();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Moves and CPU",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    void Accept(object s,RoutedEventArgs e){if(Selection().Count==0)return;
        try{
            var chosen=rows.Where(r=>r.Selected && r.Ready).ToArray();
            var check=new ExportEdits();
            foreach(var r in chosen)check.Rename(source.Find(r.Value.Source),r.Custom);
            foreach(var r in chosen)source.Edits.Rename(source.Find(r.Value.Source),r.Custom);
            DialogResult=true;
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Export name");}}
    public HashSet<string> Selection()=>rows.Where(x=>x.Ready && x.Selected).Select(r=>r.Value.Source).ToHashSet();
}
