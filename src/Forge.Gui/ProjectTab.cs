using Forge.Core;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Forge.Gui;
public partial class MainWindow {
    static string ProjectHint=>Path.Combine(SavedRoster.Folder,"project64.local");
    void RelockProject(object sender,RoutedEventArgs e)=>WorkspaceTabs.SelectedIndex=0;
    void UnlockProject(object sender,RoutedEventArgs e){
        var input=new PasswordBox{Margin=new Thickness(0,12,0,12),Padding=new Thickness(8)};
        var ok=new Button{Content="Unlock",IsDefault=true,Padding=new Thickness(12,7,12,7)};
        var pane=new StackPanel{Margin=new Thickness(20)};
        pane.Children.Add(new TextBlock{Text="Enter the private pack password",Foreground=System.Windows.Media.Brushes.White});
        pane.Children.Add(input);pane.Children.Add(ok);
        var dialog=new Window{Title="Private tools",Owner=this,Width=360,SizeToContent=SizeToContent.Height,
            Background=System.Windows.Media.Brushes.MidnightBlue,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ResizeMode=ResizeMode.NoResize,Content=pane};
        dialog.Loaded+=(_,_)=>input.Focus();
        ok.Click+=(_,_)=>{
            try{
                Project64Export.CheckPassword(input.Password);
                ProjectPassword.Password=input.Password;
                dialog.DialogResult=true;
            }catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Private tools");input.Focus();}
            finally{input.Clear();}
        };
        if(dialog.ShowDialog()!=true){input.Clear();return;}
        ProjectTab.Visibility=Visibility.Visible;
        WorkspaceTabs.SelectedItem=ProjectTab;
    }
    void ProjectSelected(object sender,RoutedEventArgs e){
        if(IsLoaded && e.OriginalSource==sender && !ProjectTab.IsSelected){
            ProjectPassword.Clear();ProjectTab.Visibility=Visibility.Collapsed;return;
        }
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
          !File.Exists(ProjectTarget.Text)?"Missing save. Export will create it from the portable starter. Keep Project64 closed.":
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
        if(MessageBox.Show(this,"Create a portable private pack from slots 1–14 and the installed Forge textures? Use the populated Preview 6 save on the original PC.\n\n"+ProjectTarget.Text,"Create Preview 6 pack",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var root=ProjectRoot.Text;var rom=ProjectRom.Text;var target=ProjectTarget.Text;var pass=ProjectPassword.Password;
        var starter=new OpenFileDialog{Title="Optional clean Preview 6 starter with no progress (Cancel to omit automatic save creation)",Filter="Preview 6 FlashRAM|*.fla"};
        string? empty=starter.ShowDialog(this)==true?starter.FileName:null;
        ProjectTab.IsEnabled=false;ProjectInfo.Text="Capturing Preview 6 slots and textures…";
        try{ProjectInfo.Text=await Task.Run(()=>Project64Export.Capture(root,rom,target,pass,empty));}
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
        finally{ProjectTab.IsEnabled=true;}
    }
    async void ExportProject(object sender,RoutedEventArgs e){
        var root=ProjectRoot.Text;var rom=ProjectRom.Text;var target=ProjectTarget.Text;
        if(string.IsNullOrWhiteSpace(target)){
            ProjectInfo.Text="Select the Project64 installation and browse to a save if more than one exists.";
            return;
        }
        var create=!File.Exists(target);
        var prompt=create?"Create a new Preview 6 save with 14 CAWs and install their private textures?":
            "Update slots 1–14 in the existing Preview 6 save and install their private textures? Other progress is kept. Changed files are backed up.";
        if(MessageBox.Show(this,prompt+"\n\n"+target,"Project64 export",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var pass=ProjectPassword.Password;
        ProjectTab.IsEnabled=false;ProjectInfo.Text="Checking save records and texture pack…";
        try{ProjectInfo.Text=await Task.Run(()=>Project64Export.Install(root,rom,target,pass,create));}
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
        finally{ProjectTab.IsEnabled=true;}
    }
}
