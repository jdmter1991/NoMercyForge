using Forge.Core;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Forge.Gui;

public partial class MainWindow
{
    sealed record LibrarySettings(string Game,string[] Roots);
    static string LibraryFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NoMercyForge","library.json");

    bool libraryOpened;
    void ChooseLineup(object sender,RoutedEventArgs ev){
        bool capture=args.Length>=4 && args[0]=="--capture-library";
        var settings=new LibrarySettings(installPath,[]);
        if(!capture && File.Exists(LibraryFile)){
            try{settings=JsonSerializer.Deserialize<LibrarySettings>(File.ReadAllBytes(LibraryFile))??settings;}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"Saved game library");}
        }
        string game=!FolderMode?GamePath.Text:string.IsNullOrEmpty(installPath)?settings.Game:installPath;
        var roots=new List<string>();
        var all=new List<LineupPick>();
        var selected=new Dictionary<string,LineupPick>();
        var window=new Window{Owner=this,Title="Smooth Play   /   Game library",Width=920,Height=740,
            MinHeight=620,MinWidth=810,Resources=Resources,Background=Background,Foreground=Foreground,
            WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var layout=new DockPanel{Margin=new Thickness(22)};
        window.Content=layout;
        var top=new StackPanel();
        var bottom=new StackPanel();
        DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
        DockPanel.SetDock(bottom,Dock.Bottom);layout.Children.Add(bottom);
        var rows=new StackPanel();
        var scroll=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,8,0,8)};
        layout.Children.Add(scroll);
        TextBlock Text(string text,double size=14)=>new(){Text=text,Foreground=Brushes.LightSteelBlue,FontSize=size,TextWrapping=TextWrapping.Wrap};
        StackPanel Bar(StackPanel panel){
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,7,0,5)};
            panel.Children.Add(row);return row;
        }
        Button ButtonIn(StackPanel bar,string label){
            var button=new Button{Content=label,Margin=new Thickness(0,0,8,0)};
            bar.Children.Add(button);return button;
        }
        var heading=Text("Smooth Play    /    Pick your wrestlers",24);
        heading.Foreground=Brushes.Aquamarine;top.Children.Add(heading);
        top.Children.Add(Text("Mix games before launch. The original No Mercy roster stays available. Quit the client to change your lineup."));
        var tools=Bar(top);
        var add=ButtonIn(tools,"+ Add export");
        var reset=ButtonIn(tools,"Clear library");
        var choose=ButtonIn(tools,"Game folder…");
        var numbered=ButtonIn(tools,"Numbered rosters & shortcuts…");
        var path=Text("",12);path.TextWrapping=TextWrapping.NoWrap;path.TextTrimming=TextTrimming.CharacterEllipsis;top.Children.Add(path);
        var filters=Bar(top);
        var category=new ComboBox{Width=280,Margin=new Thickness(0,0,10,0)};
        filters.Children.Add(category);
        filters.Children.Add(Text("Search  "));
        var search=new TextBox{Width=190,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)};
        filters.Children.Add(search);
        var only=new CheckBox{Content="Selected only",VerticalAlignment=VerticalAlignment.Center};
        filters.Children.Add(only);
        var summary=Text("",15);summary.Foreground=Brushes.Aquamarine;bottom.Children.Add(summary);
        var status=Text("",13);bottom.Children.Add(status);
        var actions=Bar(bottom);
        var play=ButtonIn(actions,"Launch lineup");
        play.Background=Brushes.Aquamarine;play.Foreground=Brushes.Black;
        var clear=ButtonIn(actions,"Clear picks");
        var hq=new CheckBox{Content="Source-quality entrance media",IsChecked=true,VerticalAlignment=VerticalAlignment.Center};
        actions.Children.Add(hq);
        void Update(){
            var picks=selected.Values.ToArray();
            summary.Text=$"{picks.Length} picked    /    {picks.Sum(p=>p.Types.Length)} of 14 outfits    /    {picks.Sum(p=>p.Gear)} of 24 entrance pieces";
            summary.ToolTip=string.Join("\n",picks.Select(p=>p.Entry.Name+" • "+(p.Entry.SourceGame??"No Mercy")));
            path.Text=string.Join("     •     ",all.GroupBy(p=>(p.Entry.SourceGame??"No Mercy")).Select(g=>g.Key+"  "+g.Count()))+"       /       Client    "+game;
            path.ToolTip=game;
            add.ToolTip=string.Join("\n",roots);
            var issue=all.Count==0?"Add an export containing wrestlers.":
                !File.Exists(Path.Combine(game,"Ultimate No Mercy.exe")) || !Directory.Exists(Path.Combine(game,"content"))?
                "Choose the initialized Ultimate No Mercy game folder.":MatchLineup.Problem(picks);
            play.IsEnabled=issue==null;
            status.Text=issue??"Choose your picks in the game’s source categories. A single outfit appears as Type 1.";
            hq.IsEnabled=picks.Any(p=>p.Entry.HasTheme || p.Entry.HasVideo);
        }
        void Render(){
            rows.Children.Clear();scroll.ScrollToTop();
            foreach(var p in all.Where(p=>only.IsChecked==true?selected.ContainsKey(p.Entry.Id):(p.Entry.SourceGame??"No Mercy")==category.SelectedItem as string)
                .Where(p=>(p.Entry.Name+" "+p.Entry.Id).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).OrderBy(p=>p.Entry.Name)){
                var e=p.Entry;
                var row=new DockPanel{Margin=new Thickness(12,7,12,7)};
                var outfit=new ComboBox{Width=200};
                outfit.Items.Add("All outfits   ("+e.Outfits.Length+")");
                for(int i=0;i<e.Outfits.Length;i++)outfit.Items.Add($"Type {i+1}   /   {e.Outfits[i]}"+(e.EntrancePieces[i]>0?" + gear":""));
                var pick=new CheckBox{Content=e.Name,FontSize=15,VerticalAlignment=VerticalAlignment.Center,ToolTip=e.Id+"\n"+p.Pack.Folder};
                pick.IsChecked=selected.TryGetValue(e.Id,out var prior);
                outfit.SelectedIndex=(prior?.Outfit??-1)+1;
                void Changed(){
                    if(pick.IsChecked==true)selected[e.Id]=p with{Outfit=outfit.SelectedIndex==0?null:outfit.SelectedIndex-1};
                    else selected.Remove(e.Id);
                    Update();
                }
                outfit.SelectionChanged+=(_,_)=>{pick.IsChecked=true;Changed();};
                pick.Checked+=(_,_)=>Changed();
                pick.Unchecked+=(_,_)=>{Changed();if(only.IsChecked==true)Render();};
                DockPanel.SetDock(outfit,Dock.Right);row.Children.Add(outfit);
                var info=Text((e.SourceGame??"No Mercy")+(e.HasTheme?"   •   Theme":"")+(e.HasVideo?"   •   Video":""),12);
                info.Width=265;DockPanel.SetDock(info,Dock.Right);row.Children.Add(info);
                row.Children.Add(pick);
                rows.Children.Add(new Border{Background=(Brush)Resources["pane"],Child=row,CornerRadius=new CornerRadius(5),Margin=new Thickness(0,0,4,4)});
            }
            Update();
        }
        void Add(string root,bool interactive){
            try{
                var items=MatchLineup.Library(root).ToArray();
                if(items.Length==0){if(interactive)MessageBox.Show(window,"Choose a Forge export or game folder containing wrestlers.");return;}
                roots.RemoveAll(s=>string.Equals(s,root,StringComparison.OrdinalIgnoreCase));roots.Add(root);
                var ids=items.Select(p=>p.Entry.Id).ToHashSet();
                all.RemoveAll(p=>ids.Contains(p.Entry.Id));
                foreach(var id in ids)selected.Remove(id);
                all.AddRange(items.Reverse().DistinctBy(p=>p.Entry.Id));
            }catch(Exception ex){if(capture)throw;MessageBox.Show(this,ex.Message,"Cannot load "+root);}
        }
        void Groups(){
            category.ItemsSource=all.Select(p=>(p.Entry.SourceGame??"No Mercy")).Distinct().OrderDescending().ToArray();
            category.SelectedIndex=category.Items.Count>0?0:-1;
            only.IsChecked=false;search.Clear();Render();
        }
        add.Click+=(_,_)=>{
            var dlg=new OpenFolderDialog{Title="Add a source-game export • Latest export wins for duplicate IDs"};
            if(dlg.ShowDialog(window)==true){Add(dlg.FolderName,true);Groups();}
        };
        reset.Click+=(_,_)=>{roots.Clear();all.Clear();selected.Clear();Groups();};
        choose.Click+=(_,_)=>{
            var dlg=new OpenFolderDialog{Title="Ultimate No Mercy folder"};
            if(dlg.ShowDialog(window)==true){game=installPath=dlg.FolderName;Update();}
        };
        clear.Click+=(_,_)=>{selected.Clear();only.IsChecked=false;Render();};
        category.SelectionChanged+=(_,_)=>{only.IsChecked=false;search.Clear();Render();};
        search.TextChanged+=(_,_)=>Render();
        only.Checked+=(_,_)=>{search.Clear();Render();};only.Unchecked+=(_,_)=>Render();
        bool legacy=false;
        numbered.Click+=(_,_)=>{legacy=true;window.Close();};
        play.Click+=(_,_)=>window.DialogResult=true;
        if(capture || args.Length>=3 && args[0]=="--library" && !libraryOpened){
            libraryOpened=true;game=installPath=args[1];
            foreach(string root in args.Skip(capture?3:2))Add(root,false);
        }else{
            foreach(var root in settings.Roots??[])if(Directory.Exists(root))Add(root,false);
            string source=lastRoster!=null?Directory.GetParent(lastRoster)!.FullName:GamePath.Text;
            if(Directory.Exists(source) && !roots.Contains(source,StringComparer.OrdinalIgnoreCase))Add(source,false);
        }
        if(!capture && lastRoster!=null){
            foreach(var pick in all.Where(p=>p.Pack.Folder==lastRoster))
                selected[pick.Entry.Id]=pick;
        }
        Groups();
        if(capture){
            window.ShowActivated=false;window.ShowInTaskbar=false;window.WindowStartupLocation=WindowStartupLocation.Manual;
            window.Left=window.Top=-10000;window.Show();window.UpdateLayout();Capture(window,args[2]);window.Close();return;
        }
        bool run=window.ShowDialog()==true;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(LibraryFile)!);
            File.WriteAllBytes(LibraryFile,JsonSerializer.SerializeToUtf8Bytes(new LibrarySettings(game,roots.ToArray())));
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Could not save library");}
        if(legacy){installPath=game;SmoothPlay(sender,ev);return;}
        if(!run)return;
        var picks=selected.Values.ToArray();
        bool media=hq.IsEnabled && hq.IsChecked==true;
        _=RunLineup(game,picks,media);
    }

    async Task RunLineup(string game,LineupPick[] picks,bool media){
        await Work("Preparing selected outfits…",async token=>{
            var temp=Directory.CreateTempSubdirectory("ForgeLineup-");
            try{
                var pack=await Task.Run(()=>MatchLineup.Build(Path.Combine(temp.FullName,"Match"),picks,token),token);
                using var process=media?Process.Start(CompanionStart(game,pack)):SmoothRoster.Launch(game,pack.Wrestlers);
                if(process==null)throw new IOException("Cannot start Smooth Play.");
                vm.Status="Smooth Play is running. Exit the game to change the lineup.";
                Cancel.IsEnabled=false;
                WindowState=WindowState.Minimized;
                try{await process.WaitForExitAsync();}
                finally{WindowState=WindowState.Normal;}
                vm.Status="Match session ended. Choose Smooth Play for another lineup.";
            }finally{temp.Delete(true);}
        });
    }
}
