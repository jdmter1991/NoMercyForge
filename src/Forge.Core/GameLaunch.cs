using System.Diagnostics;
using static Forge.Core.Formats;

namespace Forge.Core;

// Build a session view of portable assets without changing the installed game.
public sealed class GameLaunch : IDisposable
{
    readonly DirectoryInfo? temp;
    public ProcessStartInfo Start {get;}
    public SmoothPack? Media {get;}
    public bool Independent {get;}
    public static bool Installed(string? path)=>!string.IsNullOrWhiteSpace(path) &&
        File.Exists(Path.Combine(path,"Ultimate No Mercy.exe")) && Directory.Exists(Path.Combine(path,"content"));

    public GameLaunch(string game,string? export,CancellationToken cancel=default){
        Require(Installed(game),"Choose an initialized Ultimate No Mercy folder.");
        game=Path.GetFullPath(game);
        Start=new ProcessStartInfo(Path.Combine(game,"Ultimate No Mercy.exe")){WorkingDirectory=game,UseShellExecute=false};
        bool portable=!string.IsNullOrWhiteSpace(export) && Directory.Exists(export);
        string root=portable?Path.GetFullPath(export!):game;
        string active=Path.Combine(root,"wrestlers","Forge");
        bool overlay=portable && Directory.Exists(active);
        if(!overlay)active=Path.Combine(game,"wrestlers","Forge");
        int protocol=CopyExport.Protocol(game);
        bool native=protocol>0;
        string index=Path.Combine(overlay?root:game,"wrestlers",".forge-library");
        if(overlay && protocol==1 && File.Exists(Path.Combine(game,"wrestlers",".forge-library")))
            throw new InvalidDataException("The native client prioritizes its installed catalog. Select Ultimate No Mercy folder to play it, or use a clean game for this portable export.");
        if(Directory.Exists(Path.Combine(active,"_hd"))){
            Require(protocol==2 && File.Exists(Path.Combine(active,"_hd","catalog.txt")),"This collection requires a compatible V2 engine and complete HD folder.");
        }else if(File.Exists(index)){
            Require(native,"This export requires a native V1 client. Choose the matching game.");
            string key=File.ReadAllText(index).Trim();
            Require(key.Length==24 && key.All(char.IsAsciiHexDigit),"Invalid native catalog index.");
            string hd=Path.Combine(overlay?root:game,".forge",key,"HD");
            Require(File.Exists(Path.Combine(hd,"catalog.txt")),"Missing native HD catalog. Include the .forge directory when copying exports.");
            if(overlay){
                Start.Environment["WCW_FORGE_LIBRARY"]=hd;
                Start.Environment["WCW_MEDIA"]="1";
                Start.Environment["WCW_MEDIA_MAXW"]="1920";
            }
        }else if(File.Exists(Path.Combine(active,"Roster.json"))){
            var pack=SmoothRoster.Open(active);
            Start.Environment["WCW_MEDIA"]="0";
            if(!native && pack.Entries.Any(e=>e.HasTheme || e.HasVideo))Media=pack;
        }else if(Directory.Exists(active) && File.Exists(Path.Combine(active,".forge-v1"))){
            Start.Environment["WCW_MEDIA"]="0";
        }
        Independent=native && !portable;
        if(!portable)return;
        try{
            foreach(var (folder,variable) in new[]{("wrestlers","WCW_WRESTLERS_DIR"),("arenas","WCW_ARENAS_DIR"),("texturepacks","WCW_TEXTURE_PACKS_DIR")}){
                string source=Path.Combine(root,folder);
                if(!Directory.Exists(source) || folder=="wrestlers" && !overlay)continue;
                temp??=Directory.CreateTempSubdirectory("ForgeGame-");
                var target=Path.Combine(temp.FullName,folder);
                Directory.CreateDirectory(target);
                string installed=Path.Combine(game,folder);
                if(Directory.Exists(installed))Copy(installed,target,cancel,source);
                Copy(source,target,cancel);
                Start.Environment[variable]=target;
            }
        }catch{Dispose();throw;}
    }

    static void Copy(string from,string to,CancellationToken cancel,string? skip=null){
        Require(!File.GetAttributes(from).HasFlag(FileAttributes.ReparsePoint),"Cannot stage a linked game directory.");
        foreach(string file in Directory.EnumerateFileSystemEntries(from)){
            cancel.ThrowIfCancellationRequested();
            string name=Path.GetFileName(file);
            if(name is "_extra" or "_media" || skip!=null && Path.Exists(Path.Combine(skip,name)))continue;
            var attr=File.GetAttributes(file);
            Require(!attr.HasFlag(FileAttributes.ReparsePoint),"Cannot stage linked file "+name);
            string dest=Path.Combine(to,name);
            if(attr.HasFlag(FileAttributes.Directory)){
                Directory.CreateDirectory(dest);
                Copy(file,dest,cancel);
            }else File.Copy(file,dest);
        }
    }
    public void Dispose(){
        if(temp!=null && Directory.Exists(temp.FullName) && temp.LinkTarget==null)temp.Delete(true);
    }
}
