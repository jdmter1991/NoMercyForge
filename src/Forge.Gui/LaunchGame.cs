using Forge.Core;
using System.Diagnostics;
using System.IO;

namespace Forge.Gui;

public partial class MainWindow
{
    static string LaunchSettings=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NoMercyForge","launch.txt");
    void RestoreGame(){
        var home=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        string? nearby=new[]{home,Path.GetDirectoryName(home)}.FirstOrDefault(GameLaunch.Installed);
        try{
            if(File.Exists(LaunchSettings)){
                string[] saved=File.ReadAllLines(LaunchSettings);
                if(saved.Length==3 && string.Equals(saved[0],home,StringComparison.OrdinalIgnoreCase) && GameLaunch.Installed(saved[1])){
                    nearby=saved[1];
                    if(saved[2]=="folder"){installPath=nearby;return;}
                }
            }
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Trace.WriteLine(ex);}
        OutputMode.SelectedIndex=0;
        if(nearby==null)return;
        GamePath.Text=nearby;
    }
    void RememberGame(){
        string path=FolderMode?installPath:GamePath.Text;
        if(!GameLaunch.Installed(path))return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(LaunchSettings)!);
            File.WriteAllLines(LaunchSettings,[Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),Path.GetFullPath(path),FolderMode?"folder":"game"]);
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Trace.WriteLine(ex);}
    }
}
