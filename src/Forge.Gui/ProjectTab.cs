using Forge.Core;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Forge.Gui;
public partial class MainWindow {
    private readonly List<(ComboBox Body,ComboBox Arms)> projectSizes=new();
    private static string SizeFile=>Path.Combine(SavedRoster.Folder,"Preview6-sizes.local.json");
    void LoadProjectSizes(object sender,RoutedEventArgs e){
        if(projectSizes.Count!=0)return;
        string[] names=["Niksan","Terzo","Ancho Ico","Ico Muskula","Racho Paveto","Tosho","Hollywood Hogan","Scott Steiner","Sting","Warrior","Brock Lesnar","Randy Orton","Leviathan","The Prototype"];
        var choices=Project64Export.Defaults();
        try{
            if(File.Exists(SizeFile)){
                var saved=System.Text.Json.JsonSerializer.Deserialize<Project64Export.Proportions[]>(File.ReadAllBytes(SizeFile));
                if(saved?.Length==choices.Length && saved.All(x=>x is {Body:>=0 and <=5,Arms:>=1 and <=4}))choices=saved;
            }
        }catch(Exception ex){ProjectInfo.Text="Using default sizes. "+ex.Message;}
        for(int i=0;i<choices.Length;i++){
            var row=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,2,0,2)};
            row.Children.Add(new TextBlock{Text=$"{i+1:00}   {names[i]}",Foreground=System.Windows.Media.Brushes.White,VerticalAlignment=VerticalAlignment.Center});
            ComboBox Make(string label,string[] options,int selected){
                var box=new ComboBox{ItemsSource=options,SelectedIndex=selected,Margin=new Thickness(4,1,4,1),MinWidth=90,ToolTip=names[i]+" • "+label};
                System.Windows.Automation.AutomationProperties.SetName(box,names[i]+" "+label);
                row.Children.Add(box);
                return box;
            }
            var body=Make("Body",["Skinny","Medium","Thick","Fat 1","Fat 2","Fat 3"],choices[i].Body);
            var arms=Make("Arms",["Skinny","Medium","Thick 1","Thick 2"],choices[i].Arms-1);
            projectSizes.Add((body,arms));SizeRows.Children.Add(row);
        }
    }
    void ResetProjectSizes(object sender,RoutedEventArgs e){
        var choices=Project64Export.Defaults();
        for(int i=0;i<projectSizes.Count;i++){
            projectSizes[i].Body.SelectedIndex=choices[i].Body;
            projectSizes[i].Arms.SelectedIndex=choices[i].Arms-1;
        }
    }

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
        UpdateSaveHint();
    }
    void UpdateSaveHint(){
        var target=ProjectTarget.Text;
        ProjectInfo.Text=target==""?"Multiple saves found. Browse to the one you want.":
          File.Exists(target) && new FileInfo(target).Length<99200?"Incomplete save. Browse to an initialized Preview 6 save.":
          string.Empty;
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
        if(tag!="rom")UpdateSaveHint();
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
        if(string.IsNullOrWhiteSpace(target)){
            ProjectInfo.Text="Select the Preview 6 save to update.";
            return;
        }
        bool create=!File.Exists(target);
        var action=create?"Initialize Preview 6 in Project64 if needed, then export CAW slots 1–14?":"Back up this save and replace CAW slots 1–14?";
        LoadProjectSizes(sender,e);
        var sizes=projectSizes.Select(p=>new Project64Export.Proportions(p.Body.SelectedIndex,p.Arms.SelectedIndex+1)).ToArray();
        bool keep=EnableProjectTextures.IsChecked!=true;
        var textureInfo=keep?"Existing GLideN64 texture settings will stay unchanged.":File.Exists(Path.Combine(SavedRoster.Folder,"CommunityLooks.json")) ? "Install community artwork, back up old Forge textures in slots 7–14 and enable GLideN64." : "CommunityLooks.json is missing. Existing textures will remain in place.";
        if(MessageBox.Show(this,"Back up this save and replace CAW slots 1–14 with the Preview 6 designs? "+textureInfo+"\n\n"+target,
            "Preview 6 native CAWs",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        ProjectTab.IsEnabled=false;
        ProjectInfo.Text=create?"Preparing the Preview 6 save…":"Exporting CAWs…";
        try{
            ProjectInfo.Text=await Task.Run(()=>Project64Export.InstallNative(root,rom,target,keep,sizes));
            try{Directory.CreateDirectory(SavedRoster.Folder);File.WriteAllBytes(SizeFile,System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(sizes));}catch(Exception io){ProjectInfo.Text+=" Could not save preferences. "+io.Message;}
            if(create)ProjectTarget.Text=Project64Export.Find(root);
        }
        catch(Exception ex){ProjectInfo.Text=ex.Message;}
        finally{ProjectTab.IsEnabled=true;}
    }
}
