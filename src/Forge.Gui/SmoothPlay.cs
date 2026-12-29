using Forge.Core;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Forge.Gui;

public partial class MainWindow
{
    static ProcessStartInfo CompanionStart(string game,SmoothPack pack){
        _=SmoothRoster.Game(game,pack.Wrestlers);
        var exe=Path.Combine(AppContext.BaseDirectory,"NoMercyForge.exe");
        var launch=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=AppContext.BaseDirectory};
        launch.ArgumentList.Add("--play");
        launch.ArgumentList.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(game)));
        launch.ArgumentList.Add(Path.TrimEndingDirectorySeparator(pack.Folder));
        return launch;
    }

    static void Shortcut(string destination,ProcessStartInfo play){
        if(!destination.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase) || File.Exists(destination))
            throw new IOException("Choose a new shortcut filename ending in .lnk.");
        var type=Type.GetTypeFromProgID("WScript.Shell")??throw new InvalidOperationException("Windows shortcuts are not available.");
        dynamic shell=Activator.CreateInstance(type)!;
        dynamic link=shell.CreateShortcut(destination);
        link.TargetPath=play.FileName;
        link.WorkingDirectory=play.WorkingDirectory;
        link.Arguments=string.Join(" ",play.ArgumentList.Select(a=>"\""+a+"\""));
        link.Description="Launch Ultimate No Mercy with this Smooth Play roster";
        link.Save();
        if(!File.Exists(destination))throw new IOException("Windows could not create the shortcut.");
    }

    async void SmoothPlay(object sender,RoutedEventArgs e)=>await Work("Opening Smooth Play…",token=>{
        string source=FolderMode?GamePath.Text:folderPath;
        string gameFolder=FolderMode?installPath:GamePath.Text;
        if(!string.IsNullOrEmpty(lastRoster) && Directory.Exists(lastRoster))source=Directory.GetParent(lastRoster)!.FullName;
        if(SmoothRoster.Folders(source).Length==0 && Directory.Exists(gameFolder))source=gameFolder;
        var dialog=new Window{Owner=this,Title="Smooth Play",Width=720,Height=636,MinWidth=595,MinHeight=540,
            Background=Background,Foreground=Foreground,WindowStartupLocation=WindowStartupLocation.CenterOwner,Resources=Resources};
        var layout=new DockPanel{Margin=new Thickness(25)};
        dialog.Content=layout;
        var top=new StackPanel();
        var bottom=new StackPanel();
        DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
        DockPanel.SetDock(bottom,Dock.Bottom);layout.Children.Add(bottom);
        var rows=new StackPanel();
        layout.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,12,0,9)});
        TextBlock Text(string text,double size,Brush ink)=>new(){Text=text,FontSize=size,Foreground=ink,TextWrapping=TextWrapping.Wrap};
        top.Children.Add(Text("Smooth Play",26,Brushes.Aquamarine));
        top.Children.Add(Text("In Ultimate No Mercy, turn on Smooth Motion and Full Entrances.",14,Brushes.LightSteelBlue));
        var list=new ComboBox{Margin=new Thickness(0,6,0,2),DisplayMemberPath="Title"};
        var status=Text("",13,Brushes.LightSteelBlue);
        var hq=new CheckBox{Content="Play source-quality entrance media with Forge",IsChecked=true,Margin=new Thickness(0,7,0,4)};
        var launch=new Button{Content="Launch game",Background=Brushes.Aquamarine,Foreground=Brushes.Black,Padding=new Thickness(22,10,22,10),IsDefault=true};
        var shortcut=new Button{Content="Create shortcut…",Margin=new Thickness(0,0,10,0)};
        void Refresh(){
            rows.Children.Clear();
            if(list.SelectedItem is SmoothPack pack){
                foreach(var who in pack.Entries){
                    var panel=new StackPanel{Margin=new Thickness(14,9,14,9)};
                    var line=new DockPanel();
                    var tags=Text(string.Join("   ",new[]{who.HasTheme?"Theme":"",who.HasVideo?"TitanTron":""}.Where(x=>x!="")),12,Brushes.Aquamarine);
                    DockPanel.SetDock(tags,Dock.Right);line.Children.Add(tags);
                    line.Children.Add(Text(who.Name,15,Brushes.White));
                    panel.Children.Add(line);
                    panel.Children.Add(Text(string.Join("     ",who.Outfits.Select((m,i)=>$"Type {i+1}   {m}"+(who.EntrancePieces[i]>0?"  + gear":""))),13,Brushes.LightSteelBlue));
                    rows.Children.Add(new Border{Background=(Brush)Resources["pane"],CornerRadius=new CornerRadius(5),Child=panel,Margin=new Thickness(0,0,0,6)});
                }
                hq.IsEnabled=pack.Entries.Any(w=>w.HasTheme || w.HasVideo);
            }
            bool valid=File.Exists(Path.Combine(gameFolder,"Ultimate No Mercy.exe")) && Directory.Exists(Path.Combine(gameFolder,"content"));
            launch.IsEnabled=valid && list.SelectedItem is SmoothPack;
            shortcut.IsEnabled=launch.IsEnabled && hq.IsEnabled && hq.IsChecked==true;
            status.Text=!valid?"Choose an initialized Ultimate No Mercy folder.":list.SelectedItem==null?"Choose an Export folder with Smooth Play rosters.":
                hq.IsEnabled && hq.IsChecked==true?"Forge loads stereo themes and videos before the game starts. Enable Full Screen TitanTrons and use windowed or borderless mode. The arena screen stays at game resolution.":
                "Game playback uses mono audio and 64 × 64 video. Full-screen clips can be missing or use the stock video. Enable Forge playback above for the disc version.";
        }
        void Load(){
            var packs=SmoothRoster.Folders(source).Select(SmoothRoster.Open).ToArray();
            list.ItemsSource=packs;
            if(packs.Length>0)list.SelectedIndex=Math.Max(0,Array.FindIndex(packs,p=>p.Folder==lastRoster));
            Refresh();
        }
        void Picker(string label,string current,Action<string> choose){
            var row=new DockPanel{Margin=new Thickness(0,10,0,0)};
            var path=new TextBox{Text=current,IsReadOnly=true,VerticalContentAlignment=VerticalAlignment.Center,ToolTip=current};
            var button=new Button{Content=label,Width=124,Margin=new Thickness(8,0,0,0)};
            DockPanel.SetDock(button,Dock.Right);row.Children.Add(button);row.Children.Add(path);top.Children.Add(row);
            button.Click+=(_,_)=>{
                var picker=new OpenFolderDialog{Title=label};
                if(Directory.Exists(path.Text))picker.InitialDirectory=path.Text;
                if(picker.ShowDialog(dialog)!=true)return;
                try{choose(picker.FolderName);path.Text=picker.FolderName;path.ToolTip=path.Text;}
                catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Smooth Play");}
            };
        }
        Picker("Game folder",gameFolder,v=>{gameFolder=v;installPath=v;Refresh();});
        Picker("Roster folder",source,v=>{source=v;lastRoster=null;Load();});
        top.Children.Add(list);
        list.SelectionChanged+=(_,_)=>Refresh();
        hq.Checked+=(_,_)=>Refresh();hq.Unchecked+=(_,_)=>Refresh();
        bottom.Children.Add(hq);bottom.Children.Add(status);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,17,0,0)};
        actions.Children.Add(shortcut);actions.Children.Add(launch);bottom.Children.Add(actions);
        shortcut.Click+=(_,_)=>{
            if(list.SelectedItem is not SmoothPack pack)return;
            var save=new SaveFileDialog{Title="Create a Smooth Play shortcut",Filter="Windows shortcut|*.lnk",FileName="Ultimate No Mercy - "+Path.GetFileName(pack.Folder)+".lnk"};
            if(save.ShowDialog(dialog)!=true)return;
            try{Shortcut(save.FileName,CompanionStart(gameFolder,pack));status.Text="Shortcut ready   /   "+save.FileName;}
            catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Create shortcut");}
        };
        launch.Click+=(_,_)=>{if(launch.IsEnabled)dialog.DialogResult=true;};
        Load();
        if(args.Length==4 && args[0]=="--capture-play"){
            dialog.ShowActivated=false;dialog.ShowInTaskbar=false;dialog.WindowStartupLocation=WindowStartupLocation.Manual;
            dialog.Left=dialog.Top=-10000;
            dialog.Show();dialog.UpdateLayout();Capture(dialog,args[3]);dialog.Close();
            return Task.CompletedTask;
        }
        if(dialog.ShowDialog()==true && list.SelectedItem is SmoothPack selected){
            lastRoster=selected.Folder;
            using var client=hq.IsEnabled && hq.IsChecked==true?Process.Start(CompanionStart(gameFolder,selected)):SmoothRoster.Launch(gameFolder,selected.Wrestlers);
            vm.Status="Smooth Play   /   "+selected.Title;
        }else vm.Status="Smooth Play closed.";
        return Task.CompletedTask;
    });
}
