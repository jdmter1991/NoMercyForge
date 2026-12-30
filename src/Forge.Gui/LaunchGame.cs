using Forge.Core;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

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
    async void LaunchGame(object sender,RoutedEventArgs e){
        if(busy)return;
        string path=FolderMode?installPath:GamePath.Text;
        if(!GameLaunch.Installed(path)){
            var picker=new OpenFolderDialog{Title="Choose the Ultimate No Mercy installation"};
            if(picker.ShowDialog(this)!=true)return;
            path=installPath=picker.FolderName;
            if(!FolderMode)GamePath.Text=path;
        }
        var overlay=FolderMode?GamePath.Text:null;
        RememberGame();
        await Work("Preparing Ultimate No Mercy…",async token=>{
            using var launch=await Task.Run(()=>new GameLaunch(path,overlay,token),token);
            token.ThrowIfCancellationRequested();
            if(launch.Independent){
                using var gameProcess=Process.Start(launch.Start)??throw new IOException("Unable to start Ultimate No Mercy.");
                vm.Status="Native game started. You can close Forge.";
                return;
            }
            var state=WindowState;
            try{
                Cancel.IsEnabled=false;
                vm.Status="Ultimate No Mercy is running";
                WindowState=WindowState.Minimized;
                if(launch.Media is SmoothPack pack){
                    using var player=new EntrancePlayer(pack,s=>Trace.WriteLine(s),Environment.GetEnvironmentVariable("WCW_OUTPUT")=="none");
                    var ready=await player.Prepare();
                    using var session=await Task.Run(()=>new CompanionSession(path,pack,ready,launch.Start));
                    await player.Watch(session);
                }else{
                    using var client=Process.Start(launch.Start)??throw new IOException("Unable to start Ultimate No Mercy.");
                    await client.WaitForExitAsync();
                    if(client.ExitCode!=0)throw new IOException($"Ultimate No Mercy exited with code {client.ExitCode}.");
                }
                vm.Status="Game closed. Ready to launch again.";
            }finally{WindowState=state;}
        });
    }
}
