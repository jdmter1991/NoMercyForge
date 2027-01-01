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
        ProjectTarget.Text=Project64Export.Find(root);
        ProjectInfo.Text=ProjectTarget.Text==""?"Multiple saves found. Browse to the one you want.":
          !File.Exists(ProjectTarget.Text)?"Start Preview 6 once, wait for the menu, close it and refresh.":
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
    async void ExportNativeProject(object sender,RoutedEventArgs e){
        var root=ProjectRoot.Text;var rom=ProjectRom.Text;var target=ProjectTarget.Text;
        if(!File.Exists(target)){
            ProjectInfo.Text="Select a Preview 6 save or click Start Preview 6, wait for the menu, close it and refresh.";
            return;
        }
        bool keep=EnableProjectTextures.IsChecked!=true;
        var textureInfo=keep?"Existing GLideN64 texture settings will stay unchanged.":"Forge will enable installed GLideN64 custom textures for Preview 6 and back up changed settings.";
        if(MessageBox.Show(this,"Back up this save and replace CAW slots 1–14 with the native designs? "+textureInfo+"\n\n"+target,
            "Preview 6 native CAWs",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        ProjectTab.IsEnabled=false;
        try{ProjectInfo.Text=await Task.Run(()=>Project64Export.InstallNative(root,rom,target,keep));}
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
        finally{ProjectTab.IsEnabled=true;}
    }
}
