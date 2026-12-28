using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using Forge.Core;

namespace Forge.Gui;

public partial class MainWindow:Window
{
    readonly Workspace vm=new();
    readonly string[] args;
    Catalog? catalog;
    Asset? asset,target,entrance;

    string? manualAction;
    string[] donors=[];
    HashSet<string> active=[];
    Upgrade[] mapping=[];
    int version;
    bool busy;
    CancellationTokenSource job=new(),thumbs=new();
    double yaw=.12,pitch=.04,zoom=1.18;
    Point? drag;
    string game="";
    static readonly string[] kinds=["Wrestler","Accessory","Belt","Stage","Prop","Export"];
    [STAThread] public static void Main(string[] args){
        var app=new Application();
        app.DispatcherUnhandledException+=(_,e)=>{MessageBox.Show(e.Exception.Message,"No Mercy Forge");e.Handled=true;};
        app.Run(new MainWindow(args));
    }
    public MainWindow(string[] args){
        this.args=args;InitializeComponent();DataContext=vm;
        Views.SizeChanged+=(_,_)=>Cameras();

        GamePath.TextChanged+=(_,_)=>{game="";mapping=[];active.Clear();History.ItemsSource=null;BatchLabel.Text="LOAD DESTINATION";Advice();};
        SourcePath.TextChanged+=(_,_)=>{ExportButton.IsEnabled=false;BatchLabel.Text="LOAD SOURCE";};
        Closing+=(_,ev)=>{if(busy){job.Cancel();ev.Cancel=true;vm.Status="Finishing the current operation safely…";}else thumbs.Cancel();};
        Loaded+=async (_,_)=>{
            if(args.Length<1)return;
            SourcePath.Text=args[0];if(args.Length>1)GamePath.Text=args[1];
            await LoadCatalog();
        };
    }
    void Error(Exception e){
        vm.Status=e is OperationCanceledException?"Cancelled":"Action stopped";
        vm.Notes=e.Message;
        if(args.Length==4 && args[2].StartsWith("--capture")){Console.Error.WriteLine(e);Application.Current.Shutdown(1);}
    }
    async Task Work(string label,Func<CancellationToken,Task> run){
        if(busy)return;
        Body.IsEnabled=Paths.IsEnabled=BatchButton.IsEnabled=false;busy=true;job=new();Progress.IsIndeterminate=true;Cancel.IsEnabled=true;vm.Status=label;
        try{await run(job.Token);if(vm.Status==label)vm.Status="Ready";}
        catch(Exception ex){Error(ex);}
        finally{Body.IsEnabled=Paths.IsEnabled=BatchButton.IsEnabled=true;Progress.IsIndeterminate=false;Cancel.IsEnabled=false;busy=false;}
    }
    void Stop(object sender,RoutedEventArgs e){job.Cancel();thumbs.Cancel();}
    async void PickSource(object sender,RoutedEventArgs e){
        var picker=new OpenFileDialog{Filter="Shut Your Mouth|*.iso;*.pac|All files|*.*"};
        if(picker.ShowDialog()!=true)return;
        SourcePath.Text=picker.FileName;await LoadCatalog();
    }
    void PickGame(object sender,RoutedEventArgs e){
        var picker=new OpenFolderDialog{Title="Portable Ultimate No Mercy folder"};
        if(picker.ShowDialog()!=true)return;
        GamePath.Text=picker.FolderName;
        try{RefreshTarget();}catch(Exception ex){Error(ex);}
    }
    void RefreshTarget(){
        game=GamePath.Text;mapping=[];donors=[];active.Clear();History.ItemsSource=null;
        if(!string.IsNullOrWhiteSpace(game)){
            var install=new Install(game);
            donors=install.Donors();
            if(catalog?.Reviewed==true)mapping=install.Matching(catalog);
            string h=Path.Combine(game,".NoMercyForge");
            if(Directory.Exists(h)){
                var ids=Directory.GetDirectories(h).Select(x=>Path.GetFileName(x)).Where(id=>File.Exists(Path.Combine(h,id,"install.json"))).ToArray();
                foreach(var id in ids)if(install.History(id)?.State=="Active")active.Add(id);
                if(File.Exists(Path.Combine(h,"arenas",ArenaInstall.Identity,"receipt.json")))ids=[..ids,ArenaInstall.Identity];
                History.ItemsSource=ids;History.SelectedIndex=ids.Length-1;
            }
        }
        Donor.ItemsSource=donors;
        BatchLabel.Text=mapping.Length==0?"NO MERCY ROSTER":$"{mapping.Count(r=>r.Status=="Ready")} ready   /   {mapping.Count(r=>r.Status=="Installed")} installed";
        if(asset!=null)AutoMap(asset.Source);
    }
    async void Scan(object sender,RoutedEventArgs e)=>await LoadCatalog();
    async Task LoadCatalog(){
        await Work("Indexing the source and checking the build…",async token=>{
            thumbs.Cancel();version++;asset=null;ExportButton.IsEnabled=false;catalog=null;
            var source=SourcePath.Text;
            var opened=await Task.Run(()=>new Catalog(source,token),token);
            catalog=opened;

            vm.Build=opened.Boot+"   /   "+opened.Build[..12].ToUpperInvariant();
            vm.Status=opened.Reviewed?"Reviewed SYM archive set   •   "+opened.Entries.Count+" records":"Partial source   •   Inspection only";
            if(opened.Entries.First().Kind=="Export")Kind.SelectedIndex=5;
            else if(!opened.Entries.Any(e=>e.Kind=="Wrestler") && opened.Entries.Any(e=>e.Kind=="Stage"))Kind.SelectedIndex=3;
            Search.Text="";
            try{RefreshTarget();}catch(Exception ex){Error(ex);}
            ListCards();
        });
    }
    void Filter(object sender,RoutedEventArgs e){if(catalog!=null && Library!=null)ListCards();}
    void ListCards(){
        if(catalog==null || Kind.SelectedIndex<0)return;
        version++;asset=null;ExportButton.IsEnabled=false;OutfitTools.Visibility=WrestlerTools.Visibility=Visibility.Collapsed;vm.Advice="";target=null;SourceView.Children.Clear();Right.Children.Clear();
        var c=catalog;string query=Search.Text.Trim(),kind=kinds[Kind.SelectedIndex];
        var entries=c.Entries.Where(x=>x.Kind==kind && x.Length>0 && (query.Length==0 || (x.Key+" "+x.Name+" "+x.Variant).Contains(query,StringComparison.OrdinalIgnoreCase)));
        if(kind=="Wrestler")entries=entries.GroupBy(e=>e.Id[..3]).Select(g=>g.FirstOrDefault(e=>e.Id=="0322")??g.First()).OrderByDescending(e=>e.Id=="0322").ThenBy(e=>e.Name);
        vm.Items=entries.Select(x=>new Card(x)).ToArray();
        vm.Count=vm.Items.Length+" results";
        if(vm.Items.Length>0){Library.SelectedIndex=0;Library.ScrollIntoView(vm.Items[0]);}
        else{Empty.Text="No matching entries";vm.Title="Model preview";vm.Stats="";vm.Caption="";Attire.ItemsSource=null;}
        thumbs.Cancel();thumbs=new();
        if(kind is "Wrestler" or "Belt" or "Accessory")LoadThumbs(c,vm.Items,thumbs.Token);
    }
    async void LoadThumbs(Catalog c,Card[] items,CancellationToken cancel){
        foreach(var card in items){
            if(cancel.IsCancellationRequested)return;
            try{
                card.Thumb=await Task.Run(()=>Viewer.Pixels(Portraits.Render(c.Decode(card.Entry),80,card.Entry.Kind=="Wrestler")),cancel);
            }catch(OperationCanceledException){return;}catch(InvalidDataException){}catch(Exception ex){card.Thumb=null;System.Diagnostics.Debug.WriteLine(ex);}
        }
    }
    void Choose(object sender,SelectionChangedEventArgs e){
        if(catalog==null || Library.SelectedItem is not Card card)return;
        var item=card.Entry;

        var c=catalog;
        var options=item.Kind=="Wrestler" && c.Reviewed?Package.Slots(c,item):[item];
        var slots=options.Select((entry,i)=>new Card(entry){Number="Slot "+(i+1)}).ToArray();
        Attire.ItemsSource=slots;Attire.SelectedItem=slots.FirstOrDefault(x=>x.Entry.Id==item.Id)??slots[0];
        SlotSummary.Text=slots.Length+" OUTFIT SLOT"+(slots.Length==1?"":"S");
        SlotNote.Text="Preview any slot. Export includes them all.";
        if(item.Kind=="Wrestler")OutfitThumbs(c,slots);
    }
    async void Outfit(object sender,SelectionChangedEventArgs e){
        if(Attire.SelectedItem is not Card card || catalog==null)return;
        var item=card.Entry;bool same=asset?.Source.Id[..3]==item.Id[..3] && asset.Source.Kind==item.Kind;
        int n=++version;
        ExportButton.IsEnabled=false;Empty.Text="Decoding…";
        SourceView.Children.Clear();Right.Children.Clear();
        asset=null;target=null;vm.Title=item.Name;vm.Caption=item.Key+"   /   "+item.Variant;vm.Stats="";
        var c=catalog;
        try{
            var result=await Task.Run(()=>{
                var a=item.Kind=="Stage" || item.Kind=="Export" && item.Variant=="Stage"?Stage.Assemble(c,item):c.Decode(item);
                Asset? b=null;string note="";
                if(item.Kind=="Wrestler"){
                    try{
                        b=Weighted.Read(Unm.Model(a.Scene,a.Textures),item);
                        var f=Unm.Measure(a.Scene);
                        note=$"W13W round trip   •   {b.Scene.Vertices.Length:N0} vertices   •   {f.Mapped} mapped joints   •   {f.Inherited} inherited\nNeutral error {f.MaxBindError:G3}   •   maximum discarded influence {f.MaxDroppedWeight:P2}";
                    }catch(Exception ex){note="Export blocked. "+ex.Message;}
                }else note=item.Kind switch{
                    "Belt"=>"Use Title belts to replace corresponding No Mercy championships. Save package creates local previews.",
                    "Stage"=>"Surroundings only. No Mercy supplies the playable ring. Stage 0000 can be added as a selectable W13A arena.",
                    _=>"Source inspection only. No standalone wrestler install."};
                return (a,b,note,music:Theme.Track(c,item),video:Package.Video(c,item));
            });
            if(n!=version)return;
            asset=result.a;target=result.b;entrance=null;
            Entrance.IsChecked=false;
            Entrance.Visibility=item.Id=="0322" && c.Reviewed?Visibility.Visible:Visibility.Collapsed;
            if(item.Id=="0322" && c.Reviewed){
                var combined=await Task.Run(()=>Unm.WithAccessories(result.a,c.Decode(c.Find("0327"))));
                if(n!=version)return;
                entrance=combined;
            }
            if(asset.Source.Kind=="Wrestler"){
                vm.Media="Audio "+(result.music?.ToString("000")??"unmapped")+"   /   Video "+(result.video?.ToString("000")??"unmapped");
                if(item.Id.StartsWith("032"))vm.Media+="\nShared nWo entrance for all outfits.";
            }else vm.Media="Model inspection";
            ThemeBox.IsEnabled=result.music!=null;VideoBox.IsEnabled=result.video!=null;
            WrestlerTools.Visibility=OutfitTools.Visibility=item.Kind=="Wrestler"?Visibility.Visible:Visibility.Collapsed;
            Material.ItemsSource=new[]{"All materials"}.Concat(asset.Scene.TextureNames).ToArray();Material.SelectedIndex=0;
            vm.Stats=$"{asset.Scene.Triangles.Length:N0} triangles   /   {asset.Scene.Joints.Length} joints   /   {asset.Textures.Count} textures";
            vm.Notes=result.note+(asset.OpaqueCorrections.Length>0?"\nOpaque body materials restored   •   "+string.Join(", ",asset.OpaqueCorrections):"");
            Empty.Text="";Compare.IsEnabled=target!=null;
            if(!same)AutoMap(item);
            Advice();RefreshViews();
            if(args.Length==4 && args[2].StartsWith("--capture")){
                await Task.Delay(1500);
                if(n!=version)return;
                if(args[2]=="--capture-titles"){
                    var dlg=new TitleReview(c,game,TitleReview.Prepare(c,game,item),null){Owner=this};
                    dlg.Show();await Task.Delay(1500);Capture(dlg,args[3]);dlg.Close();
                }else if(args[2]=="--capture-batch"){
                    var dlg=new BatchReview(mapping,game){Owner=this};
                    dlg.Show();await Task.Delay(500);Capture(dlg,args[3]);dlg.Close();
                }else Capture(this,args[3]);
                Close();
            }
        }catch(Exception ex){if(n==version){Empty.Text="Preview unavailable";Error(ex);}}
    }
    void ChangeMaterial(object sender,SelectionChangedEventArgs e){if(Material.SelectedIndex>=0)RefreshViews();}
    void Redraw(object sender,RoutedEventArgs e)=>RefreshViews();
    BodySize? SizeOf(Entry item)=>item.Kind=="Wrestler" && catalog?.Reviewed==true?
        BodySize.Read(catalog,item,ActionBox.SelectedIndex==1?Package.Candidate(item):null,HeightMode.SelectedIndex==1):null;
    void ChangeHeight(object s,SelectionChangedEventArgs e){
        if(asset!=null){Advice();RefreshViews();}
    }
    void RefreshViews(){
        if(asset==null)return;
        bool split=Compare.IsChecked==true && target!=null;
        RightWidth.Width=split?new GridLength(1,GridUnitType.Star):new GridLength(0);
        var pose=Entrance.IsChecked==true && entrance!=null?entrance:asset;
        Viewer.Draw(SourceView,pose,Wire.IsChecked==true,Skeleton.IsChecked==true,Weights.IsChecked==true,Material.SelectedIndex-1);
        Right.Children.Clear();
        if(split)Viewer.Draw(Right,Weighted.Read(SizeOf(pose.Source)?.Encode(pose)??Unm.Model(pose.Scene,pose.Textures),pose.Source),Wire.IsChecked==true,Skeleton.IsChecked==true,Weights.IsChecked==true,-1);
        Cameras();
    }
    void Cameras(){if(SourceView!=null && Right!=null){Viewer.Camera(SourceView,yaw,pitch,zoom);Viewer.Camera(Right,yaw,pitch,zoom);}}
    void Zoom(object s,MouseWheelEventArgs e){zoom=Math.Clamp(zoom*Math.Pow(1.13,e.Delta/120.0),.3,14);Cameras();}
    void BeginOrbit(object s,MouseButtonEventArgs e){
        if(e.ClickCount==2){yaw=pitch=0;zoom=1;Cameras();return;}
        drag=e.GetPosition(Views);Views.CaptureMouse();
    }
    void Orbit(object s,MouseEventArgs e){
        if(drag is not Point prev)return;var pos=e.GetPosition(Views);
        yaw-=(pos.X-prev.X)*.012;pitch=Math.Clamp(pitch+(pos.Y-prev.Y)*.01,-1.47,1.47);drag=pos;Cameras();
    }
    void EndOrbit(object s,MouseButtonEventArgs e){drag=null;Views.ReleaseMouseCapture();}
    Task<Package> Make(CancellationToken token){
        var a=asset??throw new InvalidOperationException("Choose a model");var c=catalog!;
        if(ActionBox.SelectedIndex==2)throw new InvalidOperationException("Skipped by selection");
        string? replace=ActionBox.SelectedIndex==1?Package.Candidate(a.Source):null;
        var donor=replace??Donor.Text;
        bool useSymSize=HeightMode.SelectedIndex==1;
        bool outfits=true,music=ThemeBox.IsEnabled && ThemeBox.IsChecked==true,video=VideoBox.IsEnabled && VideoBox.IsChecked==true;
        return Task.Run(()=>Package.Create(c,a.Source,donor,replace,outfits,null,music,video,token,null,useSymSize),token);
    }
    async void Verify(object sender,RoutedEventArgs e)=>await HistoryAction(false);
    async void Restore(object sender,RoutedEventArgs e)=>await HistoryAction(true);
    Task HistoryAction(bool restore)=>Work("Checking the install record…",async token=>{
        if(History.SelectedItem is not string id)throw new InvalidOperationException("No installation selected.");
        if(restore && MessageBox.Show(this,"Undo the Forge export for "+id+"?","Restore original files",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        if(id==ArenaInstall.Identity){
            var service=new ArenaInstall(GamePath.Text);
            var result=await Task.Run(()=>restore?service.Rollback():service.Verify(),token);
            vm.Notes=result.Action+"   /   "+result.Folder;RefreshTarget();return;
        }
        var i=new Install(GamePath.Text);var record=await Task.Run(()=>restore?i.Rollback(id):i.Verify(id),token);
        vm.Notes=record.Identity+"   /   "+record.State+"\n"+string.Join("   ",record.Files.Select(f=>f.Name));
        vm.Status="Verified recorded file hashes";RefreshTarget();
    });
    async void ExportGlb(object sender,RoutedEventArgs e){
        if(asset is not Asset a)return;
        if(Entrance.IsChecked==true && entrance!=null)a=entrance;

        var dlg=new SaveFileDialog{FileName="SYM_"+a.Source.Id+".glb",Filter="GLB scene|*.glb"};
        if(dlg.ShowDialog()!=true)return;
        await Work("Writing inspection scene…",async token=>{
            var bytes=await Task.Run(()=>Glb.Export(a.Scene,a.Textures),token);
            await File.WriteAllBytesAsync(dlg.FileName,bytes,token);vm.Status=dlg.FileName;
        });
    }
    async void Export(object sender,RoutedEventArgs e){
        if(asset is not Asset a || catalog is not Catalog c)return;
        CheckSource();
        var dlg=new OpenFolderDialog{Title="Private export folder outside the game"};
        if(dlg.ShowDialog()!=true)return;
        string folder=dlg.FolderName;
        await Work("Exporting local files…",async token=>{
            for(var d=new DirectoryInfo(folder);d!=null;d=d.Parent)
                if(File.Exists(Path.Combine(d.FullName,"Ultimate No Mercy.exe")))throw new InvalidOperationException("Use Export to No Mercy to install inside a game.");
            if(a.Source.Kind=="Stage"){
                var pack=await Task.Run(()=>ArenaExport.Export(c,a.Source),token);
                var dir=Path.Combine(folder,"SYM 2002 Stage 00");Directory.CreateDirectory(dir);
                Save(dir,"arena.w13",pack.Picture);Save(dir,"arena.json",pack.Metadata);Save(dir,"fit.json",pack.Report);
            }else if(a.Source.Kind=="Belt"){
                var frames=await Task.Run(()=>BeltExport.Previews(a,c.Decode(c.Find("0322")),512),token);
                foreach(var (label,img) in frames)Save(folder,a.Source.Id+"-"+label+".png",Png.Encode(img));
            }else{
                var pack=await Make(token);
                if(pack.Replace!=null)throw new InvalidOperationException("Use Export to No Mercy for an in-place upgrade or choose Add separate wrestler.");
                await Task.Run(()=>pack.Export(Path.Combine(folder,"wrestlers","Shut Your Mouth",pack.Identity)),token);
            }
            vm.Status="Exported to "+folder;
        });
    }
    static void Save(string dir,string name,byte[] content){using var stream=new FileStream(Path.Combine(dir,name),FileMode.CreateNew);stream.Write(content);}
    void Mapping(object sender,RoutedEventArgs e){
        if(catalog==null)return;
        try{
            var game=new Install(GamePath.Text);
            var choices=game.Map(catalog).Select(r=>new Decision(r.Key,r.Name,r.Target,r.Outfits.Length,r.Recommendation,r.Reason)).ToArray();
            var dlg=new SaveFileDialog{FileName="SYM-"+catalog.Build[..12]+".json",Filter="Roster decisions|*.json"};
            var table=new DataGrid{ItemsSource=choices,CanUserAddRows=false,CanUserDeleteRows=false,AutoGenerateColumns=true,Margin=new Thickness(10)};
            table.AutoGeneratingColumn+=(_,a)=>a.Column.IsReadOnly=a.PropertyName!="Action";
            var panel=new DockPanel();var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(10)};
            DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);panel.Children.Add(table);
            var win=new Window{Owner=this,Title="Roster comparison   /   Edit Action or double-click to review",Width=1080,Height=650,Content=panel,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            void Button(string name,Action action){var b=new Button{Content=name,Padding=new Thickness(15,8,15,8),Margin=new Thickness(4)};b.Click+=(_,_)=>{try{table.CommitEdit();action();}catch(Exception ex){MessageBox.Show(ex.Message);}};actions.Children.Add(b);}
            Button("Save decisions",()=>{if(dlg.ShowDialog()==true)File.WriteAllText(dlg.FileName,JsonSerializer.Serialize(new Project(1,catalog.Build,choices),new JsonSerializerOptions{WriteIndented=true}));});
            Button("Open decisions",()=>{
                var pick=new OpenFileDialog{Filter="Roster decisions|*.json"};if(pick.ShowDialog()!=true)return;
                var p=JsonSerializer.Deserialize<Project>(File.ReadAllText(pick.FileName))!;
                if(p.Version!=1 || p.Build!=catalog.Build)throw new InvalidDataException("This project belongs to a different build");
                foreach(var r in choices)r.Action=p.Decisions.FirstOrDefault(x=>x.Key==r.Key)?.Action??"Skip";table.Items.Refresh();
            });
            table.MouseDoubleClick+=(_,_)=>{
                if(table.SelectedItem is not Decision d)return;
                Kind.SelectedIndex=0;manualAction=d.Action;Search.Text=d.Key;ListCards();win.Close();
            };
            win.ShowDialog();
        }catch(Exception ex){Error(ex);}
    }
}
public sealed record Project(int Version,string Build,Decision[] Decisions);
public sealed class Decision(string key,string name,string? target,int outfits,string action,string reason)
{
    public string Key{get;}=key;public string Name{get;}=name;public string? Target{get;}=target;public int Outfits{get;}=outfits;
    public string Action{get;set;}=action;public string Reason{get;}=reason;
}
