using Forge.Core;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Forge.Gui;
public partial class MainWindow {
    static string ProjectHint=>Path.Combine(SavedRoster.Folder,"project64.local");
    string? PackPassword(bool create){
        var input=new PasswordBox{Margin=new Thickness(0,12,0,12),Padding=new Thickness(8)};
        var ok=new Button{Content=create?"Create pack":"Unlock",IsDefault=true,Padding=new Thickness(12,7,12,7)};
        var pane=new StackPanel{Margin=new Thickness(20)};
        pane.Children.Add(new TextBlock{Text=create?"Choose a password (10+ characters)":"Enter the selected pack’s password",Foreground=System.Windows.Media.Brushes.White});
        pane.Children.Add(input);pane.Children.Add(ok);
        var dialog=new Window{Title="Project64 texture pack",Owner=this,Width=360,SizeToContent=SizeToContent.Height,
            Background=System.Windows.Media.Brushes.MidnightBlue,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ResizeMode=ResizeMode.NoResize,Content=pane};
        dialog.Loaded+=(_,_)=>input.Focus();
        ok.Click+=(_,_)=>dialog.DialogResult=true;
        try{return dialog.ShowDialog()==true?input.Password:null;}
        finally{input.Clear();}
    }
    void ProjectSelected(object sender,RoutedEventArgs e){
        if(!IsLoaded || e.OriginalSource!=sender || !ProjectTab.IsSelected || ProjectRoot.Text.Length!=0)return;
        try{
            var root=Project64Export.Detect(File.Exists(ProjectHint)?File.ReadAllText(ProjectHint).Trim():null);
            if(root==null)PickProject(sender,e);else ProjectFolder(root);
        }catch(Exception ex){ProjectInfo.Text=ex.Message;}
    }
    void ProjectFolder(string root){
        if(!File.Exists(Path.Combine(root,"Project64.exe")))throw new InvalidDataException("Choose the folder containing Project64.exe.");
        ProjectRoot.Text=root;
        ProjectRom.Text=Project64Export.Rom(root)??"";
        ProjectPack.Text=Project64Export.PackPath;
        ProjectTarget.Text=Project64Export.Find(root);
        TexturePath.Text=Project64Export.Textures(root);
        ProjectInfo.Text=ProjectTarget.Text==""?"Multiple saves found. Browse to the one you want.":
          !File.Exists(ProjectTarget.Text)?"Start Preview 6 once, wait for the menu, close it and refresh. Private packs with a starter can also create a save.":
          new FileInfo(ProjectTarget.Text).Length>=99200?
          "Close Project64 before export. Load the game normally afterwards, without a save state.":
          "Start Preview 6, wait for the main menu, close Project64 and click Refresh.";
    }
    void PickProject(object sender,RoutedEventArgs e){
        var picker=new OpenFolderDialog{Title="Choose the Project64 installation"};
        if(picker.ShowDialog(this)!=true)return;
        try{ProjectFolder(picker.FolderName);Directory.CreateDirectory(SavedRoster.Folder);File.WriteAllText(ProjectHint,ProjectRoot.Text);}
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
    }
    void RefreshProject(object sender,RoutedEventArgs e){
        try{
            if(ProjectRoot.Text=="")PickProject(sender,e);
            else{
                var rom=ProjectRom.Text;
                ProjectFolder(ProjectRoot.Text);
                if(File.Exists(rom))ProjectRom.Text=rom;
            }
        }
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
    }
    void ProjectBrowse(object sender,RoutedEventArgs e){
        var tag=(string)((Button)sender).Tag;
        var picker=new OpenFileDialog{InitialDirectory=ProjectRoot.Text,Filter=tag=="rom"?"Preview 6|*.z64":"Project64 FlashRAM|*.fla"};
        if(picker.ShowDialog(this)!=true)return;
        if(tag=="rom" && ProjectRoot.Text.Length==0 && Project64Export.Detect(Path.GetDirectoryName(picker.FileName)) is string dir)ProjectFolder(dir);
        (tag=="rom"?ProjectRom:ProjectTarget).Text=picker.FileName;
    }
    async void StartProject(object sender,RoutedEventArgs e){
        try{
            if(!Project64Export.IsSix(ProjectRom.Text)||!File.Exists(Path.Combine(ProjectRoot.Text,"Project64.exe")))throw new InvalidDataException("Select Project64 and Preview 6.");
            if(Process.GetProcessesByName("Project64").Length!=0)throw new IOException("Project64 is already running.");
            var root=ProjectRoot.Text;
            using var client=Process.Start(new ProcessStartInfo(Path.Combine(root,"Project64.exe")){WorkingDirectory=root,ArgumentList={ProjectRom.Text}});
            if(client==null)throw new IOException("Unable to start Project64.");
            ProjectInfo.Text="Wait for the main menu, then close Project64. Forge will check for the save.";
            await client.WaitForExitAsync();
            if(IsLoaded && root==ProjectRoot.Text)RefreshProject(sender,e);
        }catch(Exception ex){ProjectInfo.Text=ex.Message;}
    }
    async void CaptureProject(object sender,RoutedEventArgs e){
        if(MessageBox.Show(this,"Create a portable private pack from slots 1â€“14 and the installed Forge textures? Use the populated Preview 6 save on the original PC.\n\n"+ProjectTarget.Text,"Create Preview 6 pack",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var root=ProjectRoot.Text;var rom=ProjectRom.Text;var target=ProjectTarget.Text;var pass=PackPassword(true);if(pass==null)return;
        var starter=new OpenFileDialog{Title="Optional clean Preview 6 starter with no progress (Cancel to omit automatic save creation)",Filter="Preview 6 FlashRAM|*.fla"};
        string? empty=starter.ShowDialog(this)==true?starter.FileName:null;
        ProjectTab.IsEnabled=false;ProjectInfo.Text="Capturing Preview 6 slots and texturesâ€¦";
        try{ProjectInfo.Text=await Task.Run(()=>Project64Export.Capture(root,rom,target,pass,empty));}
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
        finally{ProjectTab.IsEnabled=true;}
    }
    async void ExportNativeProject(object sender,RoutedEventArgs e){
        var root=ProjectRoot.Text;var rom=ProjectRom.Text;var target=ProjectTarget.Text;
        if(!File.Exists(target)){
            ProjectInfo.Text="Select a Preview 6 save or click Start Preview 6, wait for the menu, close it and refresh.";
            return;
        }
        if(MessageBox.Show(this,"Back up this save and replace CAW slots 1–14 with the native designs? This turns off GLideN64 replacement textures for Preview 6 and keeps the texture files.\n\n"+target,
            "Preview 6 native CAWs",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        ProjectTab.IsEnabled=false;
        try{ProjectInfo.Text=await Task.Run(()=>Project64Export.InstallNative(root,rom,target));}
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
        finally{ProjectTab.IsEnabled=true;}
    }
    async void ExportProject(object sender,RoutedEventArgs e){
        var root=ProjectRoot.Text;var rom=ProjectRom.Text;var target=ProjectTarget.Text;
        if(string.IsNullOrWhiteSpace(target)){
            ProjectInfo.Text="Select the Project64 installation and browse to a save if more than one exists.";
            return;
        }
        var picker=new OpenFileDialog{Title="Select the encrypted Preview 6 CAW and texture pack",
            Filter="Forge packs|*.forgepack",InitialDirectory=Path.GetDirectoryName(ProjectPack.Text),
            FileName=Path.GetFileName(ProjectPack.Text)};
        if(picker.ShowDialog(this)!=true)return;
        var pack=ProjectPack.Text=picker.FileName;
        var pass=PackPassword(false);if(pass==null)return;
        var create=!File.Exists(target);
        var prompt=create?"Create a new Preview 6 save with 14 CAWs and install their private textures?":
            "Update slots 1â€“14 in the existing Preview 6 save and install their private textures? Other progress is kept. Changed files are backed up.";
        if(MessageBox.Show(this,prompt+"\n\n"+target,"Project64 export",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        ProjectTab.IsEnabled=false;ProjectInfo.Text="Checking save records and texture packâ€¦";
        try{ProjectInfo.Text=await Task.Run(()=>Project64Export.Install(root,rom,target,pass,create,pack));}
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
        finally{ProjectTab.IsEnabled=true;}
    }
}
