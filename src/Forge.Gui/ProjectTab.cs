using Forge.Core;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Forge.Gui;
public partial class MainWindow {
    static string ProjectHint=>Path.Combine(SavedRoster.Folder,"project64.local");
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
        ProjectSource.Text=Project64Export.Find(root,true);
        ProjectTarget.Text=Project64Export.Find(root,false);
        TexturePath.Text=Project64Export.Textures(root);
        ProjectInfo.Text=File.Exists(ProjectTarget.Text) && new FileInfo(ProjectTarget.Text).Length>=99200?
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
        try{if(ProjectRoot.Text=="")PickProject(sender,e);else ProjectFolder(ProjectRoot.Text);}
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
    }
    void ProjectBrowse(object sender,RoutedEventArgs e){
        var tag=(string)((Button)sender).Tag;
        var picker=new OpenFileDialog{InitialDirectory=ProjectRoot.Text,Filter=tag=="rom"?"Preview 6|*.z64":"Project64 FlashRAM|*.fla"};
        if(picker.ShowDialog(this)!=true)return;
        if(tag=="rom" && ProjectRoot.Text.Length==0 && Project64Export.Detect(Path.GetDirectoryName(picker.FileName)) is string dir)ProjectFolder(dir);
        (tag=="rom"?ProjectRom:tag=="source"?ProjectSource:ProjectTarget).Text=picker.FileName;
    }
    void StartProject(object sender,RoutedEventArgs e){
        try{
            if(!Project64Export.IsSix(ProjectRom.Text)||!File.Exists(Path.Combine(ProjectRoot.Text,"Project64.exe")))throw new InvalidDataException("Select Project64 and Preview 6.");
            if(Process.GetProcessesByName("Project64").Length!=0)throw new IOException("Project64 is already running.");
            Process.Start(new ProcessStartInfo(Path.Combine(ProjectRoot.Text,"Project64.exe")){WorkingDirectory=ProjectRoot.Text,ArgumentList={ProjectRom.Text}});
        }catch(Exception ex){ProjectInfo.Text=ex.Message;}
    }
    async void ExportProject(object sender,RoutedEventArgs e){
        if(MessageBox.Show(this,"Replace Preview 6 CAW slots 1–14 and install their private textures? A backup will be created first.\n\n"+ProjectTarget.Text,"Project64 export",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var root=ProjectRoot.Text;var rom=ProjectRom.Text;var source=ProjectSource.Text;var target=ProjectTarget.Text;var pass=ProjectPassword.Password;
        ProjectPassword.Clear();ProjectTab.IsEnabled=false;ProjectInfo.Text="Checking save records and texture pack…";
        try{ProjectInfo.Text=await Task.Run(()=>Project64Export.Install(root,rom,source,target,pass));}
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
        finally{ProjectTab.IsEnabled=true;}
    }
}
