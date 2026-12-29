using Forge.Core;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace Forge.Gui;

public partial class TitleReview:Window
{
    internal sealed record Row(string Title,string Origin,string Holder,BitmapSource Picture,Asset Belt,Entry Wearer,string Caption);
    int revision;
    Dictionary<string,Surface>? views;
    readonly Catalog source;
    public bool Remove{get;private set;}
    internal static Row[] Prepare(Catalog c,string? path,Entry? selected){
        var game=path==null?null:new Install(path);
        var recorded=game?.Champions()??[];
        var labels=new[]{"WWF Championship","WWF Tag Team","Intercontinental","European","Hardcore"};
        var ids=new[]{"0172","0176","0174","0177","0175"};
        return ids.Select((id,i)=>{
            var belt=c.Decode(c.Find("BG/SOBJ/"+id));
            var art=Viewer.Pixels(BeltArt.Create(belt).MenuHD);
            var held=recorded.Where(x=>x.Model==id).ToArray();
            string Display(string id)=>id==Package.Hollywood?"Hollywood Hulk Hogan":c.Roster.FirstOrDefault(e=>Package.Candidate(e)==id)?.Name??id.Replace('_',' ');
            var label=held.Length==0?"No holder recorded":string.Join(" + ",held.Select(r=>Display(r.Holder)));
            var live=held.FirstOrDefault();
            var who=live==null?null:c.Roster.FirstOrDefault(e=>Package.Candidate(e)==live.Holder || Package.NewId(e)==live.Holder);
            if(live?.Holder==Package.Hollywood)who=c.Find("0322");
            bool managed=who!=null && live!=null && game?.History(live.Holder)?.State=="Active";
            if(who!=null && live!=null){
                var slots=Package.Slots(c,who);
                who=slots[live.Costume<slots.Length?live.Costume:0];
            }
            who??=selected?.Kind=="Wrestler"?selected:c.Find("0322");
            var caption=managed?"Saved champion    /    "+who.Name:"Sample fit    /    "+who.Name+"    •    No managed holder selected";
            return new Row(labels[i],id+"   "+belt.Source.Name,label,art,belt,who,caption);
        }).ToArray();
    }
    internal TitleReview(Catalog c,string path,Row[] options,string? belt,bool copy=false){
        source=c;
        Resources=Application.Current.MainWindow.Resources;
        InitializeComponent();
        Destination.Text=path;
        if(copy){
            ExportTitles.Content="Export 5 title textures";
            RestoreTitles.Visibility=Visibility.Collapsed;
            TitleInfo.Text="Copy the texture pack into Ultimate No Mercy. Champion entrance models depend on the destination save and require a separate live sync.";
        }
        Belts.ItemsSource=options;
        Belts.SelectedIndex=Math.Max(0,Array.FindIndex(options,x=>x.Belt.Source.Id==belt));
    }
    async void Choose(object s,SelectionChangedEventArgs e){
        if(Belts.SelectedItem is not Row row)return;
        int n=++revision;
        SelectedTitle.Text=row.Title;MenuArt.Source=row.Picture;Wearer.Text=row.Caption;
        Preview.Source=null;views=null;Loading.Text="Fitting belt…";
        try{
            var output=await Task.Run(()=>BeltExport.Previews(row.Belt,Package.Entrance(source,row.Wearer)??source.Decode(row.Wearer),400));
            if(n!=revision)return;
            views=output;Loading.Text="";View(s,e);
        }catch(Exception ex){if(n==revision)Loading.Text=ex.Message;}
    }
    void View(object s,SelectionChangedEventArgs e){
        if(views!=null && Angle.SelectedIndex>=0)Preview.Source=Viewer.Pixels(views[new[]{"waist","waist-side","front","back","side","hand"}[Angle.SelectedIndex]]);
    }
    void Apply(object s,RoutedEventArgs e)=>DialogResult=true;
    void Undo(object s,RoutedEventArgs e){
        if(MessageBox.Show(this,"Restore all five original title pictures and remove the Forge entrance belts?","Restore titles",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
            Remove=true;DialogResult=true;
        }
    }
}

public partial class MainWindow
{
    async void Titles(object s,RoutedEventArgs e)=>await Work("Preparing championship previews…",async token=>{
        CheckSource();
        var c=catalog!;string path=GamePath.Text;
        if(!c.Reviewed)throw new InvalidOperationException("Load the complete SYM source to export titles.");
        var selected=asset?.Source;
        using var output=FolderMode && ChooseOutput() is string parent?new CopyExport(parent):null;
        if(FolderMode && output==null)return;
        var options=await Task.Run(()=>TitleReview.Prepare(c,output==null?path:null,selected),token);
        var modal=new TitleReview(c,output?.Destination??path,options,selected?.Kind=="Belt"?selected.Id:null,FolderMode){Owner=this};
        if(modal.ShowDialog()!=true)return;
        if(output!=null){
            await Task.Run(()=>output.AddTitles(c),token);
            var destination=output.Commit(token);
            await FinishLiveExport(destination,null,token);
            vm.Status="Title textures ready   /   "+destination;
            return;
        }
        bool remove=modal.Remove;
        vm.Status=remove?"Restoring No Mercy titles…":"Updating title art and champion entrances…";
        var result=await Task.Run(()=>new Install(path).SyncTitles(c,remove),token);
        vm.Notes=result.Pack+"\n"+string.Join("   •   ",result.Updates);
        vm.Status=result.Pack;
        await RefreshTarget();
    });
}
