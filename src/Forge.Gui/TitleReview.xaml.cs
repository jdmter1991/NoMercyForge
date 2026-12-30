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
        var ids=TitleModels.Defaults(c);
        return ids.Select((id,i)=>{
            var belt=c.Decode(c.Find("BG/SOBJ/"+id));
            var art=Viewer.Pixels(TitleModels.Pictures(belt).MenuHD);
            var held=recorded.Where(x=>x.Slot==new[]{"world","tag","ic","european","hardcore"}[i]).ToArray();
            string Display(string id)=>id==Package.Hollywood?"Hollywood Hulk Hogan":c.Roster.FirstOrDefault(e=>Package.Candidate(e)==id)?.Name??id.Replace('_',' ');
            var label=held.Length==0?"No holder recorded":string.Join(" + ",held.Select(r=>Display(r.Holder)));
            var live=held.FirstOrDefault();
            var who=live==null?null:c.Roster.FirstOrDefault(e=>Package.Candidate(e)==live.Holder || Package.NewId(e)==live.Holder);
            if(live?.Holder==Package.Hollywood)who=c.Find(c.Hctp?"0000":"0322");
            bool managed=who!=null && live!=null && game?.History(live.Holder)?.State=="Active";
            if(who!=null && live!=null){
                var slots=Package.Slots(c,who);
                who=slots[live.Costume<slots.Length?live.Costume:0];
            }
            who??=selected?.Kind=="Wrestler"?selected:c.Find(c.Hctp?"0000":"0322");
            var caption=managed?"Saved champion    /    "+who.Name:"Sample fit    /    "+who.Name+"    •    No managed holder selected";
            return new Row(labels[i],id+"   "+belt.Source.Name,label,art,belt,who,caption);
        }).ToArray();
    }
    internal TitleReview(Catalog c,string path,Row[] options,string? belt,bool copy=false){
        source=c;
        Resources=Application.Current.MainWindow.Resources;
        InitializeComponent();
        Destination.Text=path;DiscTitle.Text=c.Game.ToUpperInvariant()+"     /     ULTIMATE NO MERCY";
        if(copy){
            ExportTitles.Content="Export 5 title textures";
            RestoreTitles.Visibility=Visibility.Collapsed;
            TitleInfo.Text="Copy the texture pack into Ultimate No Mercy. Champion entrance models depend on the destination save and require a separate live sync.";
        }
        if(c.Pal || c.Hctp){
            ExportTitles.Content="Export 5 title textures";
            TitleInfo.Text=(c.Pal?"PAL disc":"HCTP")+" • Menu and waist textures only. The 3D fitting is a preview. Saved champions and entrance files stay unchanged.";
        }
        HdPack.Visibility=c.Pal || c.Hctp?Visibility.Visible:Visibility.Collapsed;
        HdPack.IsEnabled=c.TitleTextures.Count>0;
        PackIcon.Visibility=c.Pal && c.TitleTextures.Count>0?Visibility.Visible:Visibility.Collapsed;
        HdPack.IsChecked=c.UseHdTitles;
        rows=options;
        models=c.Entries.Where(x=>x.Kind=="Belt" && x.Length>0).OrderBy(x=>x.Id).ToArray();
        ModelChoice.ItemsSource=models.Select(x=>$"{x.Id}   /   {x.Name}   ·   {x.Variant}").ToArray();
        Belts.ItemsSource=options;
        Belts.SelectedIndex=Math.Max(0,Array.FindIndex(options,x=>x.Belt.Source.Id==belt));
    }
    async void Choose(object s,SelectionChangedEventArgs e){
        if(switching || Belts.SelectedItem is not Row row)return;
        switching=true;
        ModelChoice.SelectedIndex=Array.FindIndex(models,m=>m.Id==row.Belt.Source.Id);
        switching=false;
        Viewer.Draw(Orbit,row.Belt,false,false,false,-1,false);
        yaw=pitch=0;zoom=DefaultZoom();View(s,e);
        int n=++revision;
        SelectedTitle.Text=row.Title;MenuArt.Source=row.Picture;Wearer.Text=row.Caption+(source.UseHdTitles?"   •   "+TitleTextures.Status(source,row.Belt.Source.Id):"");
        Preview.Source=null;views=null;Loading.Text="Fitting belt…";View(s,e);
        try{
            var output=await Task.Run(()=>BeltExport.Previews(row.Belt,Package.Entrance(source,row.Wearer)??source.Decode(row.Wearer),400));
            if(n!=revision)return;
            views=output;Loading.Text="";View(s,e);
        }catch(Exception ex){if(n==revision)Loading.Text=ex.Message;}
    }
    readonly Row[] rows;
    readonly Entry[] models;
    bool switching;
    double yaw,pitch,zoom=1.1;
    Point last;
    public string[] Choices=>rows.Select(r=>r.Belt.Source.Id).ToArray();
    void ToggleHd(object sender,RoutedEventArgs e){
        int i=Belts.SelectedIndex;
        source.UseHdTitles=HdPack.IsChecked==true;
        try{
            var updates=rows.Select(r=>{
                var b=source.Decode(r.Belt.Source);
                return r with {Belt=b,Picture=Viewer.Pixels(TitleModels.Pictures(b).MenuHD)};
            }).ToArray();
            updates.CopyTo(rows,0);
            switching=true;Belts.Items.Refresh();Belts.SelectedIndex=i;switching=false;
            Choose(sender,new SelectionChangedEventArgs(System.Windows.Controls.Primitives.Selector.SelectionChangedEvent,Array.Empty<object>(),Array.Empty<object>()));
        }catch(Exception ex){
            source.UseHdTitles=!source.UseHdTitles;HdPack.IsChecked=source.UseHdTitles;switching=false;
            MessageBox.Show(this,ex.Message,"HD title textures");
        }
    }
    void Reassign(object sender,SelectionChangedEventArgs e){
        int i=Belts.SelectedIndex,j=ModelChoice.SelectedIndex;
        if(switching || i<0 || j<0 || rows[i].Belt.Source.Id==models[j].Id)return;
        try{
            var belt=source.Decode(models[j]);
            var picture=Viewer.Pixels(TitleModels.Pictures(belt).MenuHD);
            rows[i]=rows[i] with{Belt=belt,Picture=picture,Origin=belt.Source.Id+"   "+belt.Source.Name};
            switching=true;
            Belts.Items.Refresh();
            Belts.SelectedIndex=i;
            switching=false;
            Choose(sender,e);
        }catch(Exception ex){
            switching=true;
            ModelChoice.SelectedIndex=Array.FindIndex(models,m=>m.Id==rows[i].Belt.Source.Id);
            switching=false;
            MessageBox.Show(this,ex.Message,"Cannot assign model");
        }
    }
    double DefaultZoom()=>Belts.SelectedItem is Row r && TitleModels.Flat(r.Belt.Source.Id)?1.94:1.38;
    void ResetView(object s,RoutedEventArgs e){
        yaw=pitch=0;zoom=DefaultZoom();Angle.SelectedIndex=0;Camera();
    }
    void Camera()=>Viewer.Camera(Orbit,yaw,pitch,zoom,default);
    void StartDrag(object s,System.Windows.Input.MouseButtonEventArgs e){
        last=e.GetPosition(DragArea);DragArea.CaptureMouse();
    }
    void Drag(object s,System.Windows.Input.MouseEventArgs e){
        if(!DragArea.IsMouseCaptured)return;
        Point p=e.GetPosition(DragArea);
        yaw-=(p.X-last.X)*.012;pitch=Math.Clamp(pitch+(p.Y-last.Y)*.012,-1.56,1.56);
        last=p;Camera();
    }
    void StopDrag(object s,System.Windows.Input.MouseButtonEventArgs e)=>DragArea.ReleaseMouseCapture();
    void Wheel(object s,System.Windows.Input.MouseWheelEventArgs e){
        zoom=Math.Clamp(zoom*Math.Pow(1.15,e.Delta/120.0),.35,12);Camera();e.Handled=true;
    }
    void View(object s,SelectionChangedEventArgs e){
        if(DragArea==null || Angle.SelectedIndex<0)return;
        bool orbit=Angle.SelectedIndex==0;
        DragArea.Visibility=orbit?Visibility.Visible:Visibility.Collapsed;
        Preview.Visibility=Loading.Visibility=orbit?Visibility.Collapsed:Visibility.Visible;
        if(Angle.SelectedIndex==7 && Belts.SelectedItem is Row row){
            var name=row.Belt.Textures.FirstOrDefault(t=>t.Width==2*t.Height)?.Name;
            bool available=row.Belt.Source.Id!="0077" && source.TitleTextures.ContainsKey(name+"_icon");
            Preview.Source=available?Viewer.Pixels(source.TitleTextures[name+"_icon"]):null;
            Loading.Text=available?"":"No matching HD icon for this model.";
            return;
        }
        if(views!=null)Loading.Text="";
        if(!orbit && views!=null)Preview.Source=Viewer.Pixels(views[new[]{"waist","waist-side","front","back","side","hand"}[Angle.SelectedIndex-1]]);
        if(orbit)Dispatcher.InvokeAsync(Camera);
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
        if(!c.Reviewed)throw new InvalidOperationException("Load a reviewed SYM or HCTP disc to export titles.");
        var selected=asset?.Source;
        using var output=FolderMode && ChooseOutput() is string parent?new CopyExport(parent):null;
        if(FolderMode && output==null)return;
        var options=await Task.Run(()=>TitleReview.Prepare(c,output==null?path:null,selected),token);
        var modal=new TitleReview(c,output?.Destination??path,options,selected?.Kind=="Belt"?selected.Id:null,FolderMode){Owner=this};
        bool? confirmed=modal.ShowDialog();
        if(HdTitles.IsChecked!=c.UseHdTitles){HdTitles.IsChecked=c.UseHdTitles;HdChanged(s,e);}
        if(confirmed!=true)return;
        var choices=modal.Choices;
        if(output!=null){
            await Task.Run(()=>output.AddTitles(c,choices),token);
            var destination=output.Commit(token);
            await FinishLiveExport(destination,null,token);
            vm.Status="Title textures ready   /   "+destination;
            return;
        }
        bool remove=modal.Remove;
        vm.Status=remove?"Restoring No Mercy titles…":"Updating title art and champion entrances…";
        var result=await Task.Run(()=>new Install(path).SyncTitles(c,remove,choices),token);
        vm.Notes=result.Pack+"\n"+string.Join("   •   ",result.Updates);
        vm.Status=result.Pack;
        await RefreshTarget();
    });
}
