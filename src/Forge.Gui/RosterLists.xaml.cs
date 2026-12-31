using Forge.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Forge.Gui;

public partial class MainWindow
{
    void BonusStatus(Entry item){
        try{
            var picks=SavedRoster.Bonus().Arenas??[];
            string disc=SavedRoster.Disc(catalog!);
            bool added=picks.Any(a=>a.Disc==disc && a.Key==item.Key);
            BonusToggle.Content=(added?"Remove from":"Add to")+" Bonus Arenas  ("+picks.Length+")";
            BonusToggle.IsEnabled=true;
        }catch(Exception e){BonusToggle.IsEnabled=false;BonusToggle.Content="Bonus list unavailable";BonusToggle.ToolTip=e.Message;}
    }
    void ToggleBonus(object sender,RoutedEventArgs e){
        if(busy || catalog==null || asset?.Source is not {} item || !ArenaExport.Supported(item))return;
        try{
            var list=SavedRoster.Bonus();
            string disc=SavedRoster.Disc(catalog);
            var picks=(list.Arenas??[]).ToList();
            if(picks.RemoveAll(a=>a.Disc==disc && a.Key==item.Key)==0)picks.Add(new(disc,item.Key,item.Name));
            (list with{Arenas=picks.ToArray()}).Save(SavedRoster.BonusFile);
            BonusStatus(item);
            vm.Status=$"Saved {picks.Count} bonus arenas   /   "+SavedRoster.BonusFile;
        }catch(Exception ex){Error(ex);}
    }
    async void OpenLists(object sender,RoutedEventArgs e){
        if(busy)return;
        try{
            if(ChooseOutput() is not string destination)return;
            var dlg=new RosterLists(catalog,destination,FolderMode,installPath){Owner=this};
            dlg.ShowDialog();
            if(dlg.Summary!=null){
                if(!FolderMode)await Work("Refreshing the roster…",_=>RefreshTarget());
                vm.Status="List export complete";vm.Notes=dlg.Summary;
            }
        }catch(Exception ex){Error(ex);}
    }
}

public partial class RosterLists:Window
{
    public sealed class Line(ListPick pick,bool selected){
        public ListPick Pick{get;}=pick;
        public System.Windows.Media.Imaging.BitmapSource? Icon{get;}=pick.Original?.RingPortrait() is { } icon?Viewer.Pixels(icon):null;
        public bool Selected{get;set;}=selected;
        public string Details=>Pick.Original!=null?$"Slot {Pick.Caw!.Slot:00} · {Pick.Caw.Pounds} lb · {(Pick.Original.Hires?.Count>0?"Project64 textures":"Backlash")}":Pick.Caw is { } f?$"CAW {f.Slot:00} · {60+f.Height} in · {f.Pounds} lb":Pick.Looks!=null?string.Join(" · ",Pick.Looks)+(Pick.Red?"   /   Wine red / dark gold":""):
            (Pick.Disc,Pick.Name) switch{
                ("Ultimate","Undertaker")=>"0340 · 0300 · 7210"+(SavedRoster.BikerMedia(Pick)?" / SYM Fixes biker media":""),
                ("Ultimate","Mick Foley" or "Cactus Jack" or "Mankind") when Pick.Mode=="Replace"=>"No Mercy Types 1–4",
                ("Ultimate","Sting")=>"8000 · 8020 · 8040",_=>"All default looks"};
    }
    ArenaPick[] arenas=[];
    readonly List<Line> lines=[];
    readonly Dictionary<string,TextBox> fields;
    readonly string destination,target;
    readonly bool gameMode;
    CancellationTokenSource? active;
    public string? Summary{get;private set;}
    public Dictionary<string,string> Paths()=>fields.ToDictionary(p=>p.Key,p=>p.Value.Text.Trim());
    public RosterLists(Catalog? c,string destination,bool folder,string target=""){
        InitializeComponent();
        this.destination=destination;this.target=target;gameMode=!folder;
        Closing+=(_,e)=>{if(active!=null){e.Cancel=true;RequestStop();}};
        MaxHeight=SystemParameters.WorkArea.Height;
        fields=new(){{"SYM",Sym},{"Ultimate",Ultimate},{"HCTP",Hctp},{"OriginalSYM",OriginalSym}};
        Destination.Text=(folder?"Export folder   /   ":"Game   /   ")+destination;
        var romFile=Path.Combine(SavedRoster.Folder,"backlash.local");
        string remembered=File.Exists(romFile)?File.ReadAllText(romFile).Trim():"";
        BacklashPath.Text=File.Exists(remembered)?remembered:BacklashRom.Locate(gameMode?destination:target)??"";
        Reload();
        if(Environment.GetCommandLineArgs().Any(arg=>arg is "--backlash-list" or "--custom-list")){
            Files.SelectedIndex=4;ShowList(SavedRoster.BacklashOnly());
        }else if(Files.Items.Contains(SavedRoster.BonusFile)){
            Files.SelectedItem=SavedRoster.BonusFile;
            ShowList(SavedRoster.Bonus());
        }else ShowList(SavedRoster.Replacements());
        if(c!=null && File.Exists(c.Source)){
            try{fields[SavedRoster.Disc(c)].Text=c.Source;}catch(InvalidDataException){}
        }
        Closed+=(_,_)=>lifetime.Cancel();
        Files.SelectionChanged+=PresetChanged;
        Loaded+=(_,_)=>{
            if(Environment.GetCommandLineArgs().Contains("--review-lists"))Files.SelectedIndex=4;
            else if(Environment.GetCommandLineArgs().Contains("--private-list")){
                Files.SelectedIndex=4;
                if(LooksButton.Visibility==Visibility.Visible)ToggleLooks(this,new RoutedEventArgs());
            }else ScanTask=Discover();
        };
    }
    static string HistoryFile=>Path.Combine(SavedRoster.Folder,"sources.local");
    readonly Dictionary<string,(long Timestamp,long Size,Catalog Source)> verified=new(StringComparer.OrdinalIgnoreCase);
    readonly CancellationTokenSource lifetime=new();
    public Task ScanTask{get;private set;}=Task.CompletedTask;
    static IEnumerable<string> NearbyImages(string folder){
        try{return Directory.GetFiles(folder,"*.iso",SearchOption.TopDirectoryOnly);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){return [];}
    }
    void Remember(){
        try{
            var paths=Paths().Values.Where(File.Exists);
            File.WriteAllLines(HistoryFile,paths);
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){ScanState.Text="Paths could not be saved. "+ex.Message;}
    }
    async Task Discover(string? chosen=null){
        if(chosen==null && lines.Count>0 && lines.All(x=>x.Pick.Disc=="Backlash") && arenas.Length==0 && Belts.IsChecked!=true){
            ScanState.Text=lines.Any(x=>x.Pick.Caw?.Slot>=7)?"Custom CAWs   /   Unlock the private pack to export with Project64 textures.":"Backlash   /   Ready without discs   •   Includes saved models and available Project64 textures";
            return;
        }
        Go.IsEnabled=SourceTools.IsEnabled=false;
        ScanState.Text="Checking disc images…";
        try{
            var remembered=File.Exists(HistoryFile)?File.ReadAllLines(HistoryFile):[];
            var prior=Paths();
            var roots=prior.Values.Concat(remembered).Where(File.Exists).Select(p=>Path.GetDirectoryName(Path.GetFullPath(p))!)
                .Prepend(AppContext.BaseDirectory).Append(Path.Combine(AppContext.BaseDirectory,"ISOs"))
                .Append(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,".."))).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var found=new Dictionary<string,string>();
            var token=lifetime.Token;
            var files=await Task.Run(()=>prior.Values.Concat(remembered).Prepend(chosen??"").Concat(roots.SelectMany(NearbyImages))
                .Where(f=>f.EndsWith(".iso",StringComparison.OrdinalIgnoreCase) && File.Exists(f))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),token);
            foreach(string path in files){
                token.ThrowIfCancellationRequested();
                ScanState.Text="Scanning   /   "+Path.GetFileName(path);
                try{
                    var info=new FileInfo(path);
                    if(!verified.TryGetValue(path,out var hit) || hit.Timestamp!=info.LastWriteTimeUtc.Ticks || hit.Size!=info.Length){
                        var source=await Task.Run(()=>new Catalog(path,token),token);
                        hit=(info.LastWriteTimeUtc.Ticks,info.Length,source);
                        verified[path]=hit;
                    }
                    found.TryAdd(SavedRoster.Disc(hit.Source),path);
                }catch(Exception ex) when(ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException){continue;}
                if(found.Count==fields.Count)break;
            }
            token.ThrowIfCancellationRequested();
            foreach(var pair in fields)pair.Value.Text=found.GetValueOrDefault(pair.Key,"");
            var need=lines.Where(x=>x.Selected).Select(x=>x.Pick.Disc).Where(x=>x!="Backlash").ToList();
            if(lines.Any(x=>x.Selected && SavedRoster.BikerMedia(x.Pick)))need.Add("SYM");
            if(lines.Any(x=>x.Selected && x.Pick.Caw?.Logo!=null))need.Add("HCTP");
            need.AddRange(arenas.Select(a=>a.Disc));
            if(Belts.IsChecked==true)need.Add(BeltDisc.SelectedIndex==1?"OriginalSYM":"SYM");
            if(HdWorld.IsChecked==true)need.Add("OriginalSYM");
            var missing=need.Except(found.Keys).ToArray();
            ScanState.Text=chosen!=null && !found.Values.Contains(chosen,StringComparer.OrdinalIgnoreCase)?"Unrecognized image. Choose a reviewed disc.":
                $"{found.Count} verified disc images   /   "+(missing.Length==0?"Required sources found":"Missing "+string.Join(", ",missing));
            if(found.Count>0)Remember();
        }catch(OperationCanceledException){}
        catch(Exception ex){ScanState.Text=ex.Message;}
        finally{Go.IsEnabled=SourceTools.IsEnabled=true;}
    }
    void PickBacklash(object sender,RoutedEventArgs e){
        var picker=new OpenFileDialog{Filter="Backlash ROM|*.z64;*.v64;*.n64"};
        if(picker.ShowDialog(this)!=true)return;
        BacklashPath.Text=picker.FileName;
        try{File.WriteAllText(Path.Combine(SavedRoster.Folder,"backlash.local"),picker.FileName);}
        catch(Exception ex){Warn(ex);}
    }
    void Browse(object sender,RoutedEventArgs e){
        var picker=new OpenFileDialog{Filter="PS2 disc image|*.iso"};
        if(picker.ShowDialog(this)==true)ScanTask=Discover(picker.FileName);
    }

    void Reload(string? select=null){
        Directory.CreateDirectory(SavedRoster.Folder);
        SavedRoster.CustomPath();
        Files.Items.Clear();
        foreach(var label in new[]{"Vanilla replacements","Vanilla replacements with custom additions","WWF Backlash replacements","WWF Backlash replacements with custom additions","Custom CAWs"})Files.Items.Add(label);
        foreach(var path in Directory.GetFiles(SavedRoster.Folder,"*.json").Order())if(!Path.GetFileName(path).Equals(CompleteFile,StringComparison.OrdinalIgnoreCase))Files.Items.Add(Path.GetFileName(path));
        Files.SelectedIndex=0;if(select!=null)Files.SelectedItem=select;
    }
    void UpdateCount()=>CountLabel.Text=$"{lines.Count(x=>x.Selected)} of {lines.Count} wrestlers  •  {arenas.Length} arenas";
    void Refresh(){Rows.ItemsSource=null;Rows.ItemsSource=lines;UpdateCount();}
    void ShowList(SavedRoster list){
        arenas=list.Arenas??[];
        lines.Clear();lines.AddRange(list.Items.Select(x=>new Line(x,true)));
        LockLooks();
        BacklashMenu.IsChecked=list.BacklashMusic;
        BacklashMenu.Visibility=Files.SelectedIndex==1 || list.BacklashMusic || list.Items.Any(SavedRoster.BikerMedia)?Visibility.Visible:Visibility.Collapsed;
        HdWorld.IsChecked=list.HdUndisputed;Goodfather.IsChecked=list.GoodfatherFirst==true;BeltDisc.SelectedIndex=list.TitleDisc=="OriginalSYM"?1:0;Belts.IsChecked=list.Titles;Refresh();
    }
    void Toggle(object sender,RoutedEventArgs e)=>UpdateCount();
    void Clear(object sender,RoutedEventArgs e){arenas=[];foreach(var line in lines)line.Selected=false;HdWorld.IsChecked=false;Goodfather.IsChecked=false;Belts.IsChecked=false;Refresh();}
    void ReviewBonus(object sender,RoutedEventArgs e){
        if(arenas.Length==0){MessageBox.Show(this,"Choose an arena in the source library and click Add to Bonus Arenas.","Bonus Arenas");return;}
        var rows=arenas.Select(a=>new CheckBox{Content=a.Disc+"   /   "+a.Name,IsChecked=true,Margin=new Thickness(10,3,10,3)}).ToArray();
        var panel=new StackPanel();
        foreach(var row in rows)panel.Children.Add(row);
        var apply=new Button{Content="Keep checked arenas",Margin=new Thickness(10),HorizontalAlignment=HorizontalAlignment.Right};
        var dock=new DockPanel();DockPanel.SetDock(apply,Dock.Bottom);dock.Children.Add(apply);dock.Children.Add(new ScrollViewer{Content=panel});
        var win=new Window{Owner=this,Title="Bonus Arenas   /   Current selection",Width=600,Height=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=dock};
        apply.Click+=(_,_)=>win.DialogResult=true;
        if(win.ShowDialog()==true){arenas=arenas.Where((_,i)=>rows[i].IsChecked==true).ToArray();UpdateCount();}
    }
    void SelectAllRows(object sender,RoutedEventArgs e){foreach(var line in lines)line.Selected=true;Refresh();}
    void Warn(Exception ex)=>MessageBox.Show(this,ex.Message,"Export saved lists",MessageBoxButton.OK,MessageBoxImage.Warning);
    const string CompleteFile=SavedRoster.CustomFile;
    static SavedRoster BacklashList()=>File.Exists(SavedRoster.CustomPath())?SavedRoster.Parse(File.ReadAllText(SavedRoster.CustomPath())):BacklashRom.Bundled;
    void PresetChanged(object sender,SelectionChangedEventArgs e){
        if(Files.SelectedIndex>=0 && active==null)LoadList(sender,e);
    }
    void LoadList(object sender,RoutedEventArgs e){
        try{ShowList(Files.SelectedIndex==0?SavedRoster.Replacements():Files.SelectedIndex==1?SavedRoster.Preset2002():Files.SelectedIndex is 2 or 3?SavedRoster.BacklashReplacements(Files.SelectedIndex==3):Files.SelectedIndex==4?SavedRoster.BacklashOnly():SavedRoster.Parse(File.ReadAllText(Path.Combine(SavedRoster.Folder,(string)Files.SelectedItem))));ScanTask=Discover();}
        catch(Exception ex){Files.SelectedIndex=-1;Warn(ex);}
    }
    SavedRoster Selection(){
        var result=new SavedRoster(1,Belts.IsChecked==true,lines.Where(x=>x.Selected).Select(x=>x.Pick).ToArray(),Goodfather.IsChecked==true,BeltDisc.SelectedIndex==1?"OriginalSYM":"SYM",Belts.IsChecked==true && HdWorld.IsChecked==true,arenas,BacklashMenu.IsChecked==true);
        result.Validate();return result;
    }
    void Save(object sender,RoutedEventArgs e){
        try{
            var list=Selection();
            var dialog=new SaveFileDialog{InitialDirectory=SavedRoster.Folder,DefaultExt=".json",Filter="Forge list|*.json",FileName="My roster.json",OverwritePrompt=true};
            if(dialog.ShowDialog(this)!=true)return;
            if(!string.Equals(Path.GetDirectoryName(dialog.FileName),SavedRoster.Folder,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Save inside "+SavedRoster.Folder);
            var file=Path.GetFileName(dialog.FileName);
            if(file.Equals(CompleteFile,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("This filename is reserved for personal recipes.");

            list.Save(file);
            Files.SelectionChanged-=PresetChanged;
            try{Reload(file);ShowList(list);}finally{Files.SelectionChanged+=PresetChanged;}
        }catch(Exception ex){Warn(ex);}
    }
    async void ScanDiscs(object sender,RoutedEventArgs e){
        try{
            IsEnabled=false;CountLabel.Text="Reading disc rosters…";
            var paths=Paths().Where(x=>x.Value.Length>0).ToArray();
            if(paths.Length==0)throw new InvalidDataException("Choose a disc first.");
            var offers=await Task.Run(()=>paths.SelectMany(path=>{
                var c=verified.TryGetValue(path.Value,out var cached)?cached.Source:new Catalog(path.Value);
                if(SavedRoster.Disc(c)!=path.Key)throw new InvalidDataException("Check the disc selected for "+path.Key);
                return SavedRoster.ListOffers(c).Where(r=>r.Status is "Ready" or "Add")
                    .Select(r=>new ListPick(path.Key,r.Source,r.Name,r.Target!=null?"Replace":"Add"));
            }).ToArray());
            if(!IsLoaded)return;
            foreach(var pick in offers)if(!lines.Any(x=>x.Pick.Disc==pick.Disc && x.Pick.Key==pick.Key))lines.Add(new Line(pick,false));
        }catch(Exception ex){Warn(ex);}finally{IsEnabled=true;Refresh();}
    }
    void RequestStop(){
        active?.Cancel();StopJob.IsEnabled=false;Activity.Text="Stopping safely…";
    }
    void CancelExport(object sender,RoutedEventArgs e)=>RequestStop();
    void BackToList(object sender,RoutedEventArgs e){
        Running.Visibility=Visibility.Collapsed;
        Actions.Visibility=SourceTools.Visibility=Rows.Visibility=Visibility.Visible;
    }
    void CloseLists(object sender,RoutedEventArgs e)=>Close();
    async void Confirm(object sender,RoutedEventArgs e){
        try{
            var list=Selection();
            if(list.RequiresPrivatePack && privateLooks==null){
                if(LooksButton.Visibility!=Visibility.Visible)throw new InvalidDataException("Custom CAWs requires the private pack and an installed Backlash ROM.");
                ToggleLooks(sender,e);if(privateLooks==null)return;
            }
            if((list.BacklashMusic || list.Items.Any(i=>i.Disc=="Backlash" && i.Original==null)) && !File.Exists(BacklashPath.Text.Trim()))throw new InvalidDataException("Choose your Backlash ROM before exporting.");
            foreach(var path in Paths())if(list.Needs(path.Key) && !File.Exists(path.Value))throw new InvalidDataException("Choose the "+path.Key+" disc.");
            if(MessageBox.Show(this,$"Export {list.Items.Length} wrestlers and {list.Arenas?.Length??0} arenas"+(list.Titles?" and SYM titles":"")+"? Matching Forge entries will be replaced.\n\n"+Destination.Text,"Export saved list",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            if(privateLooks!=null){
                list=PrivateLooks.Apply(list,privateLooks,InstalledGame);
                LockLooks();
            }
            var paths=Paths();
            paths["Backlash"]=BacklashPath.Text.Trim();
            var hdMaps=list.HdUndisputed?TitleTextures.UndisputedMaps():null;
            if(list.Items.Any(i=>i.Original==null)||list.Titles||list.Arenas is {Length:>0})Remember();
            active=new CancellationTokenSource();var token=active.Token;
            Actions.Visibility=SourceTools.Visibility=Rows.Visibility=Back.Visibility=Done.Visibility=Visibility.Collapsed;
            Running.Visibility=StopJob.Visibility=Visibility.Visible;StopJob.IsEnabled=true;
            Meter.Maximum=list.Items.Length+1;Meter.Value=0;Meter.IsIndeterminate=false;
            Activity.Text="Checking sources…";Journal.Clear();
            void Write(string line){Journal.AppendText(line+Environment.NewLine);Journal.ScrollToEnd();}
            Write(Destination.Text);Write($"{list.Items.Length} selected   /   Championship belts {(list.Titles?"on":"off")}");
            var progress=new Progress<string>(message=>{
                if(active==null)return;
                Write(message);
                if(!token.IsCancellationRequested)Activity.Text=message;
                if(message.StartsWith("Ready   "))Meter.Value++;
                if(message.StartsWith("Verifying"))Meter.IsIndeterminate=true;
            });
            try{
                Summary=await Task.Run(()=>list.Export(paths,destination,gameMode,target,token,progress,hdMaps:hdMaps),token);
                Meter.Value=Meter.Maximum;
                Activity.Text=$"Export complete   /   {list.Items.Length} wrestlers and {list.Arenas?.Length??0} arenas"+(list.Titles?" and five championships":"");
                Write(Activity.Text);Write(Summary);
            }catch(OperationCanceledException){Activity.Text="Export cancelled";Write(Activity.Text);}
            catch(Exception ex){Activity.Text="Export stopped";Write(ex.Message);}
            finally{
                active.Dispose();active=null;Meter.IsIndeterminate=false;
                StopJob.Visibility=Visibility.Collapsed;Back.Visibility=Done.Visibility=Visibility.Visible;
            }
        }catch(Exception ex){Warn(ex);}
    }
}
