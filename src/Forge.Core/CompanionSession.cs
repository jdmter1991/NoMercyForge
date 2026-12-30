using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using static Forge.Core.Formats;

namespace Forge.Core;

// Read only the client-generated diagnostics from this launch. In the entrance
// sequence the active walker uses slot zero. Wrestlers already in the ring are
// moved to other slots, and the same slot numbers recur in menus and matches.
public sealed record EntranceCue(string Id,int Number,bool ShowVideo);
public sealed class EntranceEvents
{
    static readonly Regex Costume=new(@"^\[wrestlers\] numbers: ([a-z0-9_]{1,63}) costume [0-3] slot 0:",RegexOptions.CultureInvariant);
    bool entrance;
    int number=-1,phase=-1;
    string? next,active;
    long queued;
    public void Log(string line,long ms){
        if(line.StartsWith("[entrance] begin:",StringComparison.Ordinal)){
            Reset();entrance=true;
        }else if(line.StartsWith("[entrance] end:",StringComparison.Ordinal)){
            Reset();
        }else if(entrance && Costume.Match(line) is { Success:true } m){
            next=m.Groups[1].Value;
            queued=ms;
        }
    }
    void Reset(){
        number=phase=-1;
        active=next=null;
        entrance=false;
    }
    public void State(string line){
        if(line.Length==0 || !char.IsAsciiDigit(line[0]))return;
        var fields=line.Split(',',11);
        if(fields.Length<11 || !int.TryParse(fields[9],out int step))return;
        if(fields[5]!="0" || fields[6]!="42" || step is <2 or >25){
            number=phase=-1;active=null;
            if(step>=26 || fields[5]!="0")Reset();
            return;
        }
        int index=(step-2)/6;
        if(number!=index){active=null;number=index;}
        phase=(step-2)%6;
    }
    public EntranceCue? Poll(long ms){
        if(!entrance || number<0 || phase<2)return null;
        if(active==null && next!=null && ms-queued<2000){
            active=next;next=null;
        }
        return active==null?null:new(active,number,phase==2);
    }
}

public sealed class CompanionSession : IDisposable
{
    // One session per process. Do not write to an installed profile or change the
    // volume of the game, the Windows output device or any other application.
    readonly string temp;
    readonly string log,state;
    readonly Tail gameLog=new(),telemetry=new();
    readonly EntranceEvents events=new();
    readonly Stopwatch clock=Stopwatch.StartNew();
    public SmoothPack Pack{get;}
    public Process Client{get;}
    public string Folder=>temp;
    public CompanionSession(string game,SmoothPack pack,IReadOnlySet<string> readyThemes,ProcessStartInfo? launch=null){
        Pack=pack;
        var start=launch??SmoothRoster.Game(game,pack.Wrestlers);
        temp=Directory.CreateTempSubdirectory("ForgePlay-").FullName;
        log=Path.Combine(temp,"client.log");state=Path.Combine(temp,"entrance.csv");
        try{
            // The stock player mixes its mono track over a second player. Substitute
            // silence only in a private copy, retaining native TitanTrons on the ramp.
            if(readyThemes.Count>0){
                var roster=Path.Combine(temp,"wrestlers");
                var silent=pack.Entries.Where(e=>e.HasTheme && readyThemes.Contains(e.Id))
                    .Select(e=>Path.Combine("Forge",$"model_{e.FirstSlot:D2}","theme.bin"))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                CopyModels(start.Environment["WCW_WRESTLERS_DIR"]??pack.Wrestlers,roster,silent);
                start.Environment["WCW_WRESTLERS_DIR"]=roster;
            }
            start.Environment["WCW_LOG_FILE"]=log;
            start.Environment["WCW_QA_STATE"]=state;
            Client=Process.Start(start)??throw new InvalidOperationException("Could not start Ultimate No Mercy.");
        }catch{Cleanup();throw;}
    }

    static void CopyModels(string source,string dest,HashSet<string> muted){
        var options=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false,MaxRecursionDepth=5};
        Require(new DirectoryInfo(source).LinkTarget==null,"The roster folder must be a regular directory.");
        foreach(string file in Directory.EnumerateFiles(source,"*",options)){
            string ext=Path.GetExtension(file).ToLowerInvariant();
            if(ext is not (".json" or ".bin" or ".meta" or ".pak" or ".w13w"))continue;
            string relative=Path.GetRelativePath(source,file);
            string target=Path.Combine(dest,relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if(muted.Contains(relative)){
                long size=new FileInfo(file).Length;
                Require(size is >0 and <16_777_216 && size%9==0,"Invalid native theme.");
                using var silent=new FileStream(target,FileMode.CreateNew);
                silent.SetLength(size);
            }else File.Copy(file,target);
        }
    }

    public EntranceCue? Poll(){
        long ms=clock.ElapsedMilliseconds;
        gameLog.Read(log,l=>events.Log(l,ms));
        telemetry.Read(state,events.State);
        return events.Poll(ms);
    }

    sealed class Tail:IDisposable
    {
        StreamReader? reader;
        readonly char[] chars=new char[8192];
        readonly StringBuilder line=new();
        public void Read(string file,Action<string> receive){
            if(reader==null){
                if(!File.Exists(file))return;
                try{reader=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),Encoding.UTF8);}
                catch(IOException){return;}
            }
            int n;
            while((n=reader.Read(chars,0,chars.Length))>0){
                for(int i=0;i<n;i++){
                    char ch=chars[i];
                    if(ch=='\n'){receive(line.ToString());line.Clear();}
                    else if(ch!='\r' && line.Length<8192)line.Append(ch);
                }
            }
        }
        public void Dispose()=>reader?.Dispose();
    }
    void Cleanup(){
        gameLog.Dispose();telemetry.Dispose();
        try{
            var d=new DirectoryInfo(temp);
            if(d.Exists && d.LinkTarget==null && d.Name.StartsWith("ForgePlay-",StringComparison.Ordinal) &&
               Path.TrimEndingDirectorySeparator(d.Parent!.FullName)==Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())))d.Delete(true);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public void Dispose(){
        if(Client.HasExited)Cleanup();
        else {gameLog.Dispose();telemetry.Dispose();}
        Client.Dispose();
    }
}
