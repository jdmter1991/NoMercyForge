using Forge.Core;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace Forge.Gui;

public partial class MainWindow
{
    static string IntegratedGame=>Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    static string ToolFolder=>Path.Combine(IntegratedGame,"Forge");
    internal static bool Integrated=>File.Exists(Path.Combine(IntegratedGame,"ForgeLive.v1")) && Directory.Exists(ToolFolder);
    static string RootFile=>Path.Combine(ToolFolder,"LiveExport.txt");
    static string ExportRoot=>File.Exists(RootFile)?File.ReadAllText(RootFile).Trim():Path.Combine(ToolFolder,"Export");

    // The client is already running. Prepare only exported data, signal readiness
    // and remain in the background for this client process's lifetime.
    // Inspect the client's declared protocol without running an unknown executable.
    static bool NativeClient(string path){
        ReadOnlySpan<byte> native="UNM_NATIVE_ROSTER_V1"u8;
        ReadOnlySpan<byte> companion="started background companion"u8;
        using var file=File.OpenRead(path);
        byte[] buffer=new byte[131072];
        int carry=0;
        bool compatible=false;
        while(true){
            int n=file.Read(buffer,carry,buffer.Length-carry);
            if(n==0)break;
            var data=buffer.AsSpan(0,n+carry);
            if(data.IndexOf(native)>=0)return true;
            compatible|=data.IndexOf(companion)>=0;
            carry=Math.Min(data.Length,companion.Length-1);
            data[^carry..].CopyTo(buffer);
        }
        if(!compatible)throw new InvalidOperationException("This client does not advertise integrated roster support. Install a compatible Ultimate No Mercy build to use Play game.");
        return false;
    }
    static int Session(int pid){
        if(!Integrated)return 2;
        var reply=Path.Combine(ToolFolder,"ready-"+pid+".txt");
        void Signal(string body){
            File.WriteAllText(reply+".tmp",body);
            File.Move(reply+".tmp",reply,true);
        }
        try{
            using var client=Process.GetProcessById(pid);
            var expected=Path.Combine(IntegratedGame,"Ultimate No Mercy.exe");
            if(!string.Equals(client.MainModule?.FileName,expected,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The client and Forge must be installed together.");
            if(NativeClient(expected))return 0;
            string root=Path.GetFullPath(ExportRoot);
            string hd=LivePlay.Activate(root);
            Signal(root+"\n"+hd+"\n");
            client.WaitForExit();
            return 0;
        }catch(Exception ex){
            File.WriteAllText(Path.Combine(ToolFolder,"session-error.txt"),ex.ToString());
            Signal("ERROR\n");return 1;
        }
    }

    async Task FinishLiveExport(string destination,string? first,CancellationToken cancel){
        lastRoster=first;
        if(!Integrated || !FolderMode)return;
        if(first!=null){
            vm.Status="Updating in-game categories…";
            await Task.Run(()=>LivePlay.Activate(destination,cancel),cancel);
        }
        File.WriteAllText(RootFile,Path.GetFullPath(destination));
    }

    void LaunchLive(object sender,RoutedEventArgs e){
        if(busy)return;
        if(!Integrated){ChooseLineup(sender,e);return;}
        try{
            var native=NativeClient(Path.Combine(IntegratedGame,"Ultimate No Mercy.exe"));
            if(native && File.Exists(Path.Combine(IntegratedGame,"wrestlers",".forge-library"))){
                vm.Status="Using the native roster in the game folder.";
            }
            using var client=Process.Start(new ProcessStartInfo(Path.Combine(IntegratedGame,"Ultimate No Mercy.exe")){
                WorkingDirectory=IntegratedGame,UseShellExecute=false});
            if(client!=null)Close();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Forge Live");}
    }
}
