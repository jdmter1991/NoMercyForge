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
    string matchNotes="";
    string[] donors=[];
    HashSet<string> active=[];
    Upgrade[] mapping=[];
    int version;
    bool busy;
    CancellationTokenSource job=new(),thumbs=new();
    double yaw=.12,pitch=.04,zoom=1.18;
    Point? drag;
    Vector pan;
    string game="";
    static readonly string[] kinds=["Wrestler","Accessory","Belt","Stage","Prop","Export"];
    [STAThread] public static void Main(string[] args){
        if(args.Length==2 && args[0]=="--session" && int.TryParse(args[1],out var pid)){Environment.ExitCode=Session(pid);return;}
#pragma warning disable WPF0001 // WPF marks setting ThemeMode in code as experimental.
        var app=new Application { ThemeMode=ThemeMode.Dark };
#pragma warning restore WPF0001
        app.DispatcherUnhandledException+=(_,e)=>{MessageBox.Show(e.Exception.Message,"No Mercy Forge");e.Handled=true;};

        if(args.Length>0 && args[0]=="--play"){EntrancePlayer.Run(app,args);return;}
        if(args.Length==4 && args[0]=="--make-shortcut"){
            try{Shortcut(args[3],CompanionStart(args[1],SmoothRoster.Open(args[2])));}
            catch(Exception e){Console.Error.WriteLine(e.Message);Environment.ExitCode=1;}
            return;
        }
        app.Run(new MainWindow(args));
    }
    public MainWindow(string[] args){
        this.args=args;InitializeComponent();DataContext=vm;
        if(args.Length>=4 && args[0] is "--capture-play" or "--capture-library"){
            ShowActivated=false;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;Left=Top=-10000;
        }
        // Splitting the view changes both child aspect ratios without resizing
        // the parent. Keep both cameras at the same scale on the first frame.
        SourceView.SizeChanged+=(_,_)=>Cameras();
        Right.SizeChanged+=(_,_)=>Cameras();

        OutputMode.SelectionChanged+=SwitchOutput;
        if(Integrated){Directory.CreateDirectory(ExportRoot);folderPath=ExportRoot;}else{
            folderPath=Path.Combine(AppContext.BaseDirectory,"Export");
        }
        OutputMode.SelectedIndex=1;
        GamePath.TextChanged+=(_,_)=>{CrowdStatus();if(FolderMode)return;game="";mapping=[];active.Clear();History.ItemsSource=null;BatchLabel.Text="LOAD DESTINATION";Advice();};
        SourcePath.TextChanged+=(_,_)=>{ExportButton.IsEnabled=false;BatchLabel.Text="LOAD SOURCE";};
        Closed+=(_,_)=>RememberGame();
        Closing+=(_,ev)=>{if(busy){job.Cancel();ev.Cancel=true;vm.Status="Finishing the current operation safely…";}else thumbs.Cancel();};
        Loaded+=async (_,_)=>{
            if(args.Length<1){RestoreGame();return;}
            if(args.Length==2 && (args[0]=="--private-list" || args[0]=="--review-lists") && File.Exists(Path.Combine(args[1],"Ultimate No Mercy.exe"))){
                OutputMode.SelectedIndex=0;
                GamePath.Text=args[1];
                var lists=new RosterLists(null,args[1],false){Owner=this};
                lists.ShowDialog();return;
            }
            if(args[0]=="--backlash-list"){
                OutputMode.SelectedIndex=1;
                GamePath.Text=Path.Combine(AppContext.BaseDirectory,"Export");
                OpenLists(this,new RoutedEventArgs());return;
            }

            if(args.Length>1 && File.Exists(Path.Combine(args[1],"Ultimate No Mercy.exe")))OutputMode.SelectedIndex=0;
            SourcePath.Text=args[0];if(args.Length>1)GamePath.Text=args[1];
            await LoadCatalog();
            if(args.Length==3 && args[2] is "--saved-lists" or "--custom-list" or "--backlash-list" && catalog!=null){
                OpenLists(this,new RoutedEventArgs());
                return;
            }
            if(args.Contains("--arenas") && catalog!=null)Kind.SelectedIndex=3;
            if(args.Length==4 && args[2]=="--search" && catalog!=null)Search.Text=args[3];
            if(args.Length==4 && args[2].StartsWith("--capture-stage-") && catalog!=null){
                Kind.SelectedIndex=3;Search.Text="BG/STG/"+args[2][16..];
            }
            if(args.Length==4 && args[2]=="--capture-lists" && catalog!=null){
                var lists=new RosterLists(catalog,GamePath.Text,FolderMode){Owner=this,ShowActivated=false};
                lists.Show();await lists.ScanTask;await Task.Delay(750);Capture(lists,args[3]);lists.Close();Close();return;
            }
            if(args.Contains("--belts") && catalog?.Reviewed==true){
                Kind.SelectedIndex=2;
                Titles(this,new RoutedEventArgs());
            }
        };
    }
    void Error(Exception e){
        vm.Status=e is OperationCanceledException?"Cancelled":"Action stopped";
        vm.Notes=e.Message;
        if(args.Length==4 && args[2]!="--capture-lists" && args[2].StartsWith("--capture")){Console.Error.WriteLine(e);Application.Current.Shutdown(1);}
    }
    async Task Work(string label,Func<CancellationToken,Task> run){
        if(busy)return;
        ListsButton.IsEnabled=Body.IsEnabled=Paths.IsEnabled=LaunchButton.IsEnabled=BatchButton.IsEnabled=false;busy=true;job=new();Progress.IsIndeterminate=true;Cancel.IsEnabled=true;vm.Status=label;
        try{await run(job.Token);if(vm.Status==label)vm.Status="Ready";}
        catch(Exception ex){Error(ex);}
        finally{ListsButton.IsEnabled=Body.IsEnabled=Paths.IsEnabled=LaunchButton.IsEnabled=BatchButton.IsEnabled=true;Progress.IsIndeterminate=false;Cancel.IsEnabled=false;busy=false;}
    }
    void Stop(object sender,RoutedEventArgs e){job.Cancel();thumbs.Cancel();}
    async void BrowsePac(object sender,RoutedEventArgs e){
        var archive=new OpenFileDialog{Title="Open an archive",Filter="PAC archives|*.pac|All files|*.*"};
        if(archive.ShowDialog(this)!=true)return;
        await Work("Reading archive…",async token=>{
            string path=archive.FileName;
            string? editor=null;
            byte[] data;
            try{data=await Task.Run(()=>PacArchive.Run(path),token);}
            catch(InvalidDataException ex){
                if(MessageBox.Show(this,ex.Message+"\nTry a trusted local copy of PAC Editor for listing and extraction?",
                    "Other archive format",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                var picker=new OpenFileDialog{Title="Select a trusted PAC Editor executable to run",Filter="PAC Editor|pac_CMD.exe"};
                if(picker.ShowDialog(this)!=true)return;
                editor=picker.FileName;
                data=await Task.Run(()=>PacEditor.Run(editor,path,null,token),token);
            }
            var names=System.Text.Encoding.UTF8.GetString(data).Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries);
            var members=new ListBox{ItemsSource=names,SelectedIndex=0,FontFamily=new FontFamily("Consolas")};
            var panel=new DockPanel{Margin=new Thickness(16)};
            var actions=new WrapPanel{Margin=new Thickness(0,12,0,0)};
            var extract=new Button{Content="Extract",IsDefault=true};
            var expand=new Button{Content="Extract + unpack BPE",Margin=new Thickness(8,0,8,0),IsEnabled=editor==null};
            var replace=new Button{Content="Replace in new copy",IsEnabled=editor==null};
            actions.Children.Add(extract);actions.Children.Add(expand);actions.Children.Add(replace);
            var search=new TextBox{ToolTip="Filter by member name or ID",Margin=new Thickness(0,6,0,10)};
            search.TextChanged+=(_,_)=>{
                members.ItemsSource=names.Where(x=>x.Contains(search.Text,StringComparison.OrdinalIgnoreCase)).ToArray();
                members.SelectedIndex=0;
            };
            var title=new TextBlock{Text=$"{names.Length:N0} members    /    Filter by name or ID",Foreground=Brushes.White};
            DockPanel.SetDock(title,Dock.Top);DockPanel.SetDock(search,Dock.Top);DockPanel.SetDock(actions,Dock.Bottom);
            panel.Children.Add(title);panel.Children.Add(search);panel.Children.Add(actions);panel.Children.Add(members);
            var dlg=new Window{Owner=this,Title="PAC Editor   /   "+Path.GetFileName(path),Content=panel,Width=690,Height=640,
                Background=Background,Resources=Resources,MinWidth=560,MinHeight=300,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            Button? action=null;
            foreach(var button in new[]{extract,expand,replace})
                button.Click+=(_,_)=>{if(members.SelectedItem!=null){action=button;dlg.DialogResult=true;}};
            if(dlg.ShowDialog()!=true || members.SelectedItem is not string member)return;
            string? replacement=null;
            if(action==replace){
                var input=new OpenFileDialog{Title="Choose replacement bytes for "+member+" (preserve the member format)"};
                if(input.ShowDialog(this)!=true)return;
                replacement=input.FileName;
            }
            var dest=new SaveFileDialog{Title="Save a new file",FileName=action==replace?Path.GetFileNameWithoutExtension(path)+"-edited.pac":
                action==expand?Path.GetFileNameWithoutExtension(member)+".bin":Path.GetFileName(member)};
            if(dest.ShowDialog(this)!=true)return;
            byte[] bytes=await Task.Run(()=>editor==null?PacArchive.Run(path,member,replacement,action==expand):PacEditor.Run(editor,path,member,token),token);
            token.ThrowIfCancellationRequested();
            using var file=new FileStream(dest.FileName,FileMode.CreateNew);
            file.Write(bytes);
            vm.Status="Saved "+dest.FileName;
        });
    }
    async void PickSource(object sender,RoutedEventArgs e){
        var picker=new OpenFileDialog{Filter="SmackDown|*.iso;*.pac|All files|*.*"};
        if(picker.ShowDialog()!=true)return;
        SourcePath.Text=picker.FileName;await LoadCatalog();
    }
    bool FolderMode=>OutputMode.SelectedIndex>=1;
    string? lastRoster;
    bool previousFolderMode;
    string installPath="",folderPath="";
    async void SwitchOutput(object sender,SelectionChangedEventArgs e){
        if(previousFolderMode)folderPath=GamePath.Text;else installPath=GamePath.Text;
        previousFolderMode=FolderMode;
        lastRoster=null;
        CopyHint.Text="Launch Game uses this export directly. You can also copy its contents into Ultimate No Mercy.";
        GamePath.Text=FolderMode?folderPath:installPath;
        GamePath.IsReadOnly=FolderMode;
        BrowseDestination.IsEnabled=!FolderMode;
        GamePath.ToolTip=FolderMode?"Export beside NoMercyForge.exe":"Ultimate No Mercy portable folder";
        PathLabel.Text=FolderMode?"EXPORT FOLDER":"GAME FOLDER";
        HistoryTools.Visibility=FolderMode?Visibility.Collapsed:Visibility.Visible;
        CopyHint.Visibility=FolderMode?Visibility.Visible:Visibility.Collapsed;
        FolderButton.Visibility=Visibility.Collapsed;
        if(!FolderMode && string.IsNullOrWhiteSpace(GamePath.Text)){mapping=[];if(asset!=null)AutoMap(asset.Source);return;}
        await Work("Preparing export options…",_=>RefreshTarget());
    }
    string? ChooseOutput(){
        if(FolderMode && GamePath.Text==Path.Combine(AppContext.BaseDirectory,"Export"))return AppContext.BaseDirectory;
        if(string.IsNullOrWhiteSpace(GamePath.Text)){
            var picker=new OpenFolderDialog{Title=FolderMode?"Choose a parent folder for Export":"Choose an initialized Ultimate No Mercy folder"};
            if(picker.ShowDialog(this)!=true)return null;
            GamePath.Text=picker.FolderName;
        }
        return GamePath.Text;
    }
    async void PickGame(object sender,RoutedEventArgs e){
        var picker=new OpenFolderDialog{Title=FolderMode?"Choose a parent folder for Export":"Portable Ultimate No Mercy folder"};
        if(picker.ShowDialog()!=true)return;
        GamePath.Text=picker.FolderName;
        await Work("Checking the No Mercy roster…",_=>RefreshTarget());
    }
    async Task RefreshTarget(){
        string path=GamePath.Text;
        game="";mapping=[];donors=[];active.Clear();History.ItemsSource=null;
        if(FolderMode){
            if(catalog?.Reviewed==true)mapping=Install.StockMatches(catalog);
            donors=Install.StockIds;
        }else if(!string.IsNullOrWhiteSpace(path)){
            var c=catalog;
            var result=await Task.Run(()=>{
                var install=new Install(path);
                c?.TryGameRom(path);
                var bases=Install.StockIds;
                Upgrade[] matches=c?.Reviewed==true?Install.StockMatches(c):[];
                string h=Path.Combine(path,".NoMercyForge");
                string[] ids=[];
                HashSet<string> current=[];
                if(Directory.Exists(h)){
                    ids=Directory.GetDirectories(h).Select(x=>Path.GetFileName(x)).Where(id=>File.Exists(Path.Combine(h,id,"install.json"))).ToArray();
                    foreach(var id in ids)if(install.History(id)?.State=="Active")current.Add(id);
                    if(File.Exists(Path.Combine(h,"arenas",ArenaInstall.Identity,"receipt.json")))ids=[..ids,ArenaInstall.Identity];
                }
                return (bases,matches,ids,current);
            });
            if(path!=GamePath.Text || catalog!=c)return;
            game=path;donors=result.bases;mapping=result.matches;active=result.current;
            History.ItemsSource=result.ids;History.SelectedIndex=result.ids.Length-1;
        }
        Donor.ItemsSource=donors;
        BatchLabel.Text=mapping.Length==0?"NO MERCY ROSTER":$"{mapping.Count(r=>r.Status=="Ready")} stock   /   {mapping.Count(r=>r.Status=="Add")} new";
        if(asset!=null)AutoMap(asset.Source);
    }
    async void Scan(object sender,RoutedEventArgs e)=>await LoadCatalog();
    async Task LoadCatalog(){
        await Work("Indexing the source and checking the build…",async token=>{
            thumbs.Cancel();version++;asset=null;ExportButton.IsEnabled=false;catalog=null;
            var source=SourcePath.Text;
            var opened=await Task.Run(()=>new Catalog(source,token),token);
            catalog=opened;
            TitlePackFolder.Content=opened.Hctp?"Load pack…":"Load PNGs…";
            TitleTextureTools.Visibility=opened.Pal || opened.Hctp?Visibility.Visible:Visibility.Collapsed;
            HdTitles.IsChecked=false;
            var pack=TitleTextures.Pack(opened);
            if((opened.Pal || opened.Hctp) && Directory.Exists(pack)){
                try{await Task.Run(()=>TitleTextures.Load(opened,pack),token);}
                catch(Exception ex) when(ex is IOException or InvalidDataException or NotSupportedException or UnauthorizedAccessException){
                    MessageBox.Show(this,ex.Message,"Optional HD pack skipped");
                }
            }
            HdTitles.IsEnabled=opened.TitleTextures.Count>0;
            if(args.Contains("--hd-titles") && HdTitles.IsEnabled){opened.UseHdTitles=true;HdTitles.IsChecked=true;}
            GameLabel.Text=opened.Reviewed?opened.Game.ToUpperInvariant():"PAC INSPECTION";
            TitleButton.IsEnabled=opened.Reviewed;

            vm.Build=opened.Boot+"   /   "+opened.Build[..12].ToUpperInvariant();
            vm.Status=opened.Reviewed?"Reviewed archive set   •   "+opened.Entries.Count+" records":"Partial source   •   Inspection only";
            if(Kind.SelectedIndex==3 && opened.Entries.Any(e=>e.Kind=="Stage"))Kind.SelectedIndex=3;
            else if(opened.Entries.Any(e=>e.Kind=="Wrestler"))Kind.SelectedIndex=0;
            else if(opened.Entries.First().Kind=="Export")Kind.SelectedIndex=5;
            else if(!opened.Entries.Any(e=>e.Kind=="Wrestler") && opened.Entries.Any(e=>e.Kind=="Stage"))Kind.SelectedIndex=3;
            Search.Text="";
            try{await RefreshTarget();}catch(Exception ex){Error(ex);}
            ListCards();
        });
    }
    void Filter(object sender,RoutedEventArgs e){if(catalog!=null && Library!=null)ListCards();}
    void ListCards(){
        if(catalog==null || Kind.SelectedIndex<0)return;
        version++;asset=null;ExportButton.IsEnabled=false;ArenaTools.Visibility=OutfitTools.Visibility=WrestlerTools.Visibility=Visibility.Collapsed;vm.Advice="";target=null;SourceView.Children.Clear();Right.Children.Clear();
        var c=catalog;string query=Search.Text.Trim(),kind=kinds[Kind.SelectedIndex];
        var entries=c.Entries.Where(x=>x.Kind==kind && x.Length>0 && (query.Length==0 || (x.Key+" "+x.Name+" "+x.Variant+" "+x.ReplacementName+" "+c.Edits.Name(x)).Contains(query,StringComparison.OrdinalIgnoreCase)));
        if(kind=="Wrestler")entries=entries.GroupBy(e=>e.Family).Select(g=>g.FirstOrDefault(e=>e.PreferredOutfit)??g.First()).OrderByDescending(e=>e.Id=="0322").ThenBy(e=>e.Name);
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
        editing=item.Kind=="Wrestler"?item:null;
        ExportName.Text=editing==null?"":c.Edits.Name(item);
        var options=item.Kind=="Wrestler" && c.Reviewed?Package.Slots(c,item):[item];
        bool pick=c.UltimateFree && item.Kind=="Wrestler";
        var slots=(pick?c.AvailableLooks(item):options).Select((entry,i)=>new Card(entry){
            Number=pick?"Look "+(i+1):"Slot "+(i+1),Picked=options.Contains(entry),
            PickVisibility=pick?Visibility.Visible:Visibility.Collapsed}).ToArray();
        Attire.ItemsSource=slots;Attire.SelectedItem=slots.FirstOrDefault(x=>x.Entry.Id==item.Id)??slots[0];
        SlotSummary.Text=slots.Length+" OUTFIT SLOT"+(slots.Length==1?"":"S");
        OnlySelected.IsChecked=false;
        OnlySelected.Visibility=slots.Length>1?Visibility.Visible:Visibility.Collapsed;
        SlotNote.Text="Each outfit includes its mapped entrance accessories. Unmapped outfits use their ring gear.";
        LongHairBox.Visibility=pick && item.Family=="03"?Visibility.Visible:Visibility.Collapsed;
        LongHairBox.IsChecked=c.LongBikerHair;
        if(pick){
            SlotSummary.Text=options.Length+" / 4 SELECTED";
            SlotNote.Text=item.Family=="03"?"0340 biker · 0300 bandana · 7210 Ministry with legend audio.":"Check 1–4 looks for export. Uncheck one to swap it. This outfit only uses the preview for a single export.";
        }
        if(item.Kind=="Wrestler")OutfitThumbs(c,slots);
    }
    void ToggleBikerHair(object sender,RoutedEventArgs args){
        if(catalog?.UltimateFree!=true || Attire.ItemsSource is not Card[] cards)return;
        catalog.LongBikerHair=LongHairBox.IsChecked==true;
        int index=Attire.SelectedIndex;
        Attire.SelectedIndex=-1;
        Attire.SelectedIndex=index;
        OutfitThumbs(catalog,cards);
    }
    void PickUltimateLook(object sender,RoutedEventArgs e){
        if(sender is not CheckBox {DataContext:Card card} box || catalog?.UltimateFree!=true || Attire.ItemsSource is not Card[] cards)return;
        var chosen=cards.Where(x=>x==card?box.IsChecked==true:x.Picked).Select(x=>x.Entry).ToArray();
        if(chosen.Length is <1 or >4){
            box.SetCurrentValue(CheckBox.IsCheckedProperty,(bool?)card.Picked);
            SlotNote.Text=chosen.Length==0?"Keep at least one look selected.":"Four slots are full. Uncheck one before choosing another.";
            return;
        }
        catalog.PickLooks(card.Entry,chosen);
        card.Picked=box.IsChecked==true;
        SlotSummary.Text=chosen.Length+" / 4 SELECTED";
        SlotNote.Text="Export order   "+string.Join("   ",chosen.Select(x=>x.Id));
    }
    async void Outfit(object sender,SelectionChangedEventArgs e){
        if(Attire.SelectedItem is not Card card || catalog==null)return;
        var item=card.Entry;bool same=asset?.Source.Family==item.Family && asset.Source.Kind==item.Kind;
        int n=++version;
        ExportButton.IsEnabled=false;Empty.Text="Decoding…";
        SourceView.Children.Clear();Right.Children.Clear();
        asset=null;target=null;vm.Title=item.ReplacementName??item.Name;vm.Caption=(item.ReplacementName==null?"":"Profile "+item.Name+"   /   ")+item.Key+"   /   "+item.Variant;vm.Stats="";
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
                    "Belt" when c.Hctp && c.UseHdTitles=>TitleTextures.Status(c,item.Id)+" • Use Title belts to assign and export this model.",
                    "Belt"=>"Use Title belts to replace corresponding No Mercy championships. Save package creates local previews.",
                    "Stage" when c.Hctp=>ArenaExport.Supported(item)?"Experimental W13A export via Export folder. Stock ring and collision. Unresolved textures and unsupported effects are omitted.":"Stage preview and GLB only. No supported ring layout.",
                    "Stage"=>"Static surroundings preview. Ring arenas export with No Mercy collision. Backstage locations are preview only.",
                    _=>"Source inspection only. No standalone wrestler install."};
                return (a,b,note,music:Theme.Track(c,item),video:Package.Video(c,item));
            });
            if(n!=version)return;
            asset=result.a;target=result.b;entrance=null;
            if(item.Kind=="Stage" || SourceView.Tag is true){
                yaw=item.Kind=="Stage"?0:.12;pitch=item.Kind=="Stage"?0:.04;zoom=1.18;pan=default;
            }
            Entrance.IsChecked=false;
            Face.Visibility=item.Kind=="Wrestler"?Visibility.Visible:Visibility.Collapsed;
            if(item.Kind!="Wrestler" && Face.IsChecked==true){Face.IsChecked=false;pan=default;zoom=1.18;}
            Entrance.Visibility=Visibility.Collapsed;
            if(item.Kind=="Wrestler" && c.Reviewed){
                var combined=await Task.Run(()=>Package.Entrance(c,item));
                if(n!=version)return;
                entrance=combined;
                if(entrance!=null)Entrance.Visibility=Visibility.Visible;
            }
            if(asset.Source.Kind=="Wrestler"){
                vm.Media="Audio "+(result.music?.ToString("000")??"unmapped")+"   /   Video "+(result.video?.ToString("000")??"unmapped");
                if(c.PlaceholderVideo(item))vm.Media=vm.Media.Replace("Video unmapped","Video off (disc placeholder)");
                else if(c.Hctp && result.video is 54)vm.Media+=" (shared)";
                if(entrance!=null)vm.Media+="\nSelected entrance   /   "+Package.EntranceLayer(entrance.Source);
            }else vm.Media="Model inspection";
            ThemeBox.IsEnabled=result.music!=null;VideoBox.IsEnabled=result.video!=null;
            ArenaTools.Visibility=ArenaExport.Supported(item)?Visibility.Visible:Visibility.Collapsed;
            if(ArenaTools.Visibility==Visibility.Visible)BonusStatus(item);
            CrowdStatus();
            WrestlerTools.Visibility=OutfitTools.Visibility=item.Kind=="Wrestler"?Visibility.Visible:Visibility.Collapsed;
            SelectMaterials(asset);
            vm.Notes=matchNotes=result.note+(asset.OpaqueCorrections.Length>0?"\nOpaque body materials restored   •   "+string.Join(", ",asset.OpaqueCorrections):"");
            Empty.Text="";Compare.IsEnabled=target!=null;
            if(!same)AutoMap(item);
            Advice();RefreshViews();
            if(args.Length==4 && args[2]!="--capture-lists" && args[2].StartsWith("--capture")){
                int slot=args[2] switch{"--capture-textures" or "--capture-entrance2"=>1,"--capture-entrance3"=>2,_=>0};
                if(slot<Attire.Items.Count && Attire.SelectedIndex!=slot){Attire.SelectedIndex=slot;return;}
                if(args[2].StartsWith("--capture-entrance")){
                    OnlySelected.IsChecked=true;
                    Entrance.IsChecked=true;Face.IsChecked=true;Compare.IsChecked=true;
                    ChangeEntrance(this,new RoutedEventArgs());
                }
                await Task.Delay(1500);
                if(n!=version)return;
                if(args[2]=="--capture-moves"){
                    var dlg=new MoveReview(c,item,NewMoves.Suggest(item).Donor,false){Owner=this,ShowActivated=false};
                    dlg.Show();await Task.Delay(500);Capture(dlg,args[3]);dlg.Close();
                }else if(args[2]=="--capture-textures"){
                    var dlg=new TexturePicker(c,asset){Owner=this};
                    dlg.Show();await Task.Delay(500);Capture(dlg,args[3]);dlg.Close();
                }else if(args[2] is "--capture-belt-hd" or "--capture-belt-flat"){
                    c.UseHdTitles=args[2]=="--capture-belt-hd";
                    var dlg=new TitleReview(c,game,TitleReview.Prepare(c,game,item),null){Owner=this};
                    dlg.Show();await Task.Delay(500);
                    if(!c.UseHdTitles)dlg.ModelChoice.SelectedIndex=5;
                    await Task.Delay(1500);Capture(dlg,args[3]);dlg.Close();
                }else if(args[2]=="--capture-titles"){
                    var dlg=new TitleReview(c,game,TitleReview.Prepare(c,game,item),null){Owner=this};
                    dlg.Show();await Task.Delay(1500);Capture(dlg,args[3]);dlg.Close();
                }else if(args[2]=="--capture-batch"){
                    var dlg=new BatchReview(mapping,game,c){Owner=this};
                    dlg.Show();await Task.Delay(500);Capture(dlg,args[3]);dlg.Close();
                }else Capture(this,args[3]);
                Close();
            }
        }catch(Exception ex){if(n==version){Empty.Text="Preview unavailable";Error(ex);}}
    }
    void SelectMaterials(Asset model){
        Material.ItemsSource=new[]{"All materials"}.Concat(model.Scene.TextureNames).ToArray();
        Material.SelectedIndex=0;
        vm.Stats=$"{model.Scene.Triangles.Length:N0} triangles   /   {model.Scene.Joints.Length} joints   /   {model.Textures.Count} textures";
    }
    void ChangeEntrance(object sender,RoutedEventArgs e){
        if(asset==null)return;
        var pose=Entrance.IsChecked==true && entrance!=null?entrance:asset;
        SelectMaterials(pose);
        if(pose==entrance){
            var fit=Unm.Measure(pose.Scene);
            var exported=SizeOf(pose.Source)!.Encode(pose);
            var model=Weighted.Read(exported,pose.Source);
            vm.Notes=$"Selected entrance   •   {pose.Source.Id} + {Package.EntranceLayer(pose.Source)}   •   {model.Scene.Vertices.Length:N0} exported vertices\n{fit.Mapped} mapped joints   •   {fit.Inherited} inherited   •   maximum discarded influence {fit.MaxDroppedWeight:P2}";
        }else vm.Notes=matchNotes;
        RefreshViews();
    }
    void FocusFace(object sender,RoutedEventArgs e){
        pan=default;zoom=1.18;RefreshViews();
    }
    string? customStands;
    string? CrowdPath()=>CrowdMode.SelectedIndex switch{
        1=>customStands??throw new InvalidDataException("Choose a W13D crowd file first."),
        2=>null,
        _=>ArenaCrowd.Stock(FolderMode?installPath:GamePath.Text)
    };
    void CrowdStatus(){
        if(CrowdInfo==null || ArenaTools.Visibility!=Visibility.Visible)return;
        PickStands.Visibility=CrowdMode.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
        CrowdInfo.Text=CrowdMode.SelectedIndex==1 && customStands==null?"Choose a trusted W13D v3 file from a working arena.":
            CrowdPath() is string p?"3D crowd · experimental fit\n"+p:
            CrowdMode.SelectedIndex==2?"Uses the original static audience.":"No compatible stands found. Export keeps the original audience.";
    }
    void CrowdChoice(object s,SelectionChangedEventArgs e)=>CrowdStatus();
    void ChooseStands(object s,RoutedEventArgs e){
        var picker=new OpenFileDialog{Title="Choose a native 3D crowd",Filter="Ultimate No Mercy stands|*.w13d"};
        if(picker.ShowDialog(this)==true){customStands=picker.FileName;CrowdStatus();}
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
        Viewer.Draw(SourceView,pose,Wire.IsChecked==true,Skeleton.IsChecked==true,Weights.IsChecked==true,Material.SelectedIndex-1,Face.IsChecked==true);
        Right.Children.Clear();
        if(split)Viewer.Draw(Right,Weighted.Read(SizeOf(pose.Source)?.Encode(pose)??Unm.Model(pose.Scene,pose.Textures),pose.Source),Wire.IsChecked==true,Skeleton.IsChecked==true,Weights.IsChecked==true,-1,Face.IsChecked==true);
        Cameras();
    }
    void Cameras(){if(SourceView!=null && Right!=null){Viewer.Camera(SourceView,yaw,pitch,zoom,pan);Viewer.Camera(Right,yaw,pitch,zoom,pan);}}
    void Zoom(object s,MouseWheelEventArgs e){zoom=Math.Clamp(zoom*Math.Pow(1.13,e.Delta/120.0),.3,14);Cameras();}
    void BeginOrbit(object s,MouseButtonEventArgs e){
        if(e.ClickCount==2){yaw=pitch=0;pan=default;zoom=1.18;Face.IsChecked=false;RefreshViews();return;}
        drag=e.GetPosition(Views);Views.CaptureMouse();
    }
    void Orbit(object s,MouseEventArgs e){
        if(drag is not Point prev)return;var pos=e.GetPosition(Views);
        if(e.RightButton==MouseButtonState.Pressed)pan+=pos-prev;
        else{yaw-=(pos.X-prev.X)*.012;pitch=Math.Clamp(pitch+(pos.Y-prev.Y)*.01,-1.47,1.47);}
        drag=pos;Cameras();
    }
    void EndOrbit(object s,MouseButtonEventArgs e){drag=null;Views.ReleaseMouseCapture();}
    Task<Package> Make(CancellationToken token){
        var a=asset??throw new InvalidOperationException("Choose a model");var c=catalog!;
        if(ActionBox.SelectedIndex==2)throw new InvalidOperationException("Skipped by selection");
        string? replace=ActionBox.SelectedIndex==1?Package.Candidate(a.Source):null;
        var donor=replace??Donor.Text;
        bool useSymSize=HeightMode.SelectedIndex==1;
        bool outfits=OnlySelected.IsChecked!=true,music=ThemeBox.IsEnabled && ThemeBox.IsChecked==true,video=VideoBox.IsEnabled && VideoBox.IsChecked==true;
        const bool folder=true;
        return Task.Run(()=>Package.Create(c,a.Source,donor,replace,outfits,null,music,video,token,null,useSymSize,folder),token);
    }
    async void Verify(object sender,RoutedEventArgs e)=>await HistoryAction(false);
    async void Restore(object sender,RoutedEventArgs e)=>await HistoryAction(true);
    Task HistoryAction(bool restore)=>Work("Checking the install record…",async token=>{
        if(History.SelectedItem is not string id)throw new InvalidOperationException("No installation selected.");
        if(restore && MessageBox.Show(this,"Undo the Forge export for "+id+"?","Restore original files",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        if(id==ArenaInstall.Identity){
            var service=new ArenaInstall(GamePath.Text);
            var result=await Task.Run(()=>restore?service.Rollback():service.Verify(),token);
            vm.Notes=result.Action+"   /   "+result.Folder;await RefreshTarget();return;
        }
        var i=new Install(GamePath.Text);var record=await Task.Run(()=>restore?i.Rollback(id):i.Verify(id),token);
        vm.Notes=record.Identity+"   /   "+record.State+"\n"+string.Join("   ",record.Files.Select(f=>f.Name));
        vm.Status="Verified recorded file hashes";await RefreshTarget();
    });
    async void ExportGlb(object sender,RoutedEventArgs e){
        if(asset is not Asset a)return;
        if(Entrance.IsChecked==true && entrance!=null)a=entrance;

        var dlg=new SaveFileDialog{FileName=catalog!.ModelPrefix+a.Source.Id+".glb",Filter="GLB scene|*.glb"};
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
                var stands=CrowdPath();
                var pack=await Task.Run(()=>ArenaExport.Export(c,a.Source,stands),token);
                var dir=Path.Combine(folder,pack.Folder);Directory.CreateDirectory(dir);
                foreach(var file in pack.Files())Save(dir,file.Key,file.Value);
                Save(dir,"fit.json",pack.Report);
            }else if(a.Source.Kind=="Belt"){
                var frames=await Task.Run(()=>BeltExport.Previews(a,c.Decode(c.Find(c.Hctp?"0000":"0322")),512),token);
                foreach(var (label,img) in frames)Save(folder,a.Source.Id+"-"+label+".png",Png.Encode(img));
            }else{
                var pack=await Make(token);
                using var output=new CopyExport(folder);
                await Task.Run(()=>output.Add(pack,token),token);
                output.Commit(token);
                lastRoster=output.FirstRoster;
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
