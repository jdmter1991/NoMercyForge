using Forge.Core;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Buffers.Binary;

namespace Forge.Gui;

// A separate, non-activating player for the full-screen video step. The ramp
// screen remains a texture drawn by the game. No changes to the game process.
internal sealed class EntrancePlayer:IDisposable
{
    CompanionSession session=null!;
    readonly SmoothPack pack;
    readonly Dictionary<string,MediaPlayer> songs=new();
    readonly WriteableBitmap surface=new(Width,Height,96,96,PixelFormats.Bgra32,null);
    readonly Action<string> log;
    readonly bool quietTest;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Dictionary<string,SmoothEntry> entries;
    MediaPlayer? song;
    CancellationTokenSource? video;
    Window? window;
    string? playing;
    int ordinal=-1;
    Task? videoTask;
    const int Luma=Width*Height,FrameSize=Luma*3/2;
    const int PreloadFrames=250; // The full-screen step is 225 frames on v0.88.1.
    readonly Dictionary<string,byte[][]> clips=new();
    readonly byte[] pixels=new byte[Luma*4];
    const int Width=352,Height=240;

    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Point {public int X,Y;}
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);

    public EntrancePlayer(SmoothPack pack,Action<string> log,bool quietTest){
        this.pack=pack;this.log=log;this.quietTest=quietTest;
        entries=pack.Entries.ToDictionary(e=>e.Id);
    }

    async Task PrepareAudio(SmoothEntry who){
        string path=pack.Media(who,"theme.wav");
        if(!File.Exists(path))return;
        using var stream=File.OpenRead(path);
        byte[] header=new byte[44];
        if(stream.ReadAtLeast(header,44,false)!=44 || !header.AsSpan(0,4).SequenceEqual("RIFF"u8) ||
            !header.AsSpan(8,8).SequenceEqual("WAVEfmt "u8) ||
            BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(20))!=0x20001 ||
            BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(32))!=0x100004)return;
        int rate=BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(24));
        if(rate is not (41000 or 44100 or 48000))return;
        var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var player=new MediaPlayer{Volume=quietTest?0:.65};
        player.MediaOpened+=(_,_)=>ready.TrySetResult(true);
        player.MediaFailed+=(_,e)=>{log("audio error "+e.ErrorException.Message);ready.TrySetResult(false);};
        player.MediaEnded+=(_,_)=>{if(player==song){player.Position=TimeSpan.Zero;player.Play();}};
        player.Open(new Uri(Path.GetFullPath(path)));
        if(await Task.WhenAny(ready.Task,Task.Delay(30000))==ready.Task && await ready.Task){
            songs.Add(who.Id,player);log($"ready {who.Id} PCM {rate} Hz stereo");
        }else player.Close();
    }

    // The full-screen phase needs about 7.5 seconds of the original stream.
    // Keep source YUV planes (about 30 MiB per clip) instead of RGB copies, and
    // release all decoder processes before launching the game.
    async Task PrepareVideo(){
        string decoder=Path.Combine(AppContext.BaseDirectory,File.Exists(Path.Combine(AppContext.BaseDirectory,"ForgeLive.v1"))?"Forge":"", "ffmpeg.exe");
        if(!File.Exists(decoder))return;
        foreach(var who in entries.Values.Where(e=>e.HasVideo)){
            string file=pack.Media(who,"titantron.mp4");
            if(!File.Exists(file))file=pack.Media(who,"titantron.m2v");
            if(!File.Exists(file))continue;
            try{
                byte[][] frames=await Task.Run(async ()=>{
                    var start=new ProcessStartInfo(decoder){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
                    foreach(string arg in new[]{"-nostdin","-loglevel","error","-threads","1","-f",Path.GetExtension(file)==".mp4"?"mov":"mpegvideo","-i",file,
                        "-an","-filter_threads","1","-vf","scale=352:240","-frames:v",PreloadFrames.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        "-pix_fmt","yuv420p","-f","rawvideo","pipe:1"})start.ArgumentList.Add(arg);
                    using var proc=Process.Start(start)??throw new IOException("Unable to start the TitanTron decoder.");
                    using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(60));
                    using var cancel=timeout.Token.Register(()=>{try{proc.Kill();}catch(InvalidOperationException){}});
                    var error=proc.StandardError.ReadToEndAsync();
                    var frames=new List<byte[]>(PreloadFrames);
                    while(frames.Count<PreloadFrames){
                        byte[] plane=new byte[FrameSize];
                        int n=await proc.StandardOutput.BaseStream.ReadAtLeastAsync(plane,FrameSize,false);
                        if(n==0)break;
                        if(n!=FrameSize)throw new IOException("Incomplete frame.");
                        frames.Add(plane);
                    }
                    await proc.WaitForExitAsync();
                    if(proc.ExitCode!=0 || frames.Count==0)throw new IOException("No video decoded. "+await error);
                    return frames.ToArray();
                });
                clips.Add(who.Id,frames);
                log($"ready {who.Id} {frames.Length} frames, 352x240 at 30000/1001 fps");
            }catch(Exception e)when(e is not OutOfMemoryException){log("native video fallback for "+who.Id+" "+e.Message);}
        }
    }

    public async Task<HashSet<string>> Prepare(){
        var decoder=PrepareVideo();
        var loading=entries.Values.Where(e=>e.HasTheme).Select(PrepareAudio).ToArray();
        await Task.WhenAll(loading);
        try{await decoder;}catch(Exception ex){log("native video fallback "+ex.Message);}
        if(clips.Count>0)Present(clips.Values.First()[0],false);
        return songs.Keys.ToHashSet();
    }

    public async Task Watch(CompanionSession started){
        session=started;
        while(!session.Client.HasExited){
            var cue=session.Poll();
            if(cue==null || cue.Id!=playing || cue.Number!=ordinal){
                Stop();
                if(cue!=null && entries.TryGetValue(cue.Id,out var who)){
                    playing=who.Id;ordinal=cue.Number;
                    log($"start {playing} entrance {ordinal+1}");
                    clock.Restart();
                    if(songs.TryGetValue(who.Id,out var player)){
                        song=player;song.Position=TimeSpan.Zero;song.Play();
                        log("source playback requested at "+clock.ElapsedMilliseconds+" ms");
                    }
                    if(cue.ShowVideo && clips.TryGetValue(who.Id,out var clip)){
                        video=new();
                        videoTask=Video(clip,video.Token);
                    }
                }
            }
            if(cue?.ShowVideo!=true && video!=null)StopVideo();
            await Task.Delay(25);
        }
        Stop();
        if(videoTask!=null)await videoTask;
    }

    void ShowPicture(WriteableBitmap bitmap){
        if(quietTest)return;
        var client=session.Client;
        client.Refresh();
        var game=client.MainWindowHandle;
        if(game==IntPtr.Zero || IsIconic(game) || GetForegroundWindow()!=game ||
           !GetClientRect(game,out var rect) || rect.Right<32 || rect.Bottom<32){
            window?.Hide();return;
        }
        var point=new Point();
        if(!ClientToScreen(game,ref point))return;
        if(window==null){
            window=new Window{
                Title="Forge • TitanTron",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                ShowActivated=false,ShowInTaskbar=false,Focusable=false,IsHitTestVisible=false,
                WindowStartupLocation=WindowStartupLocation.Manual,Background=Brushes.Black,
                Content=new Image{Source=bitmap,Stretch=Stretch.Fill}
            };
            var helper=new WindowInteropHelper(window){Owner=game};
            helper.EnsureHandle();
        }
        if(!window.IsVisible)window.Show();
        // Keep a 4:3 presentation in a wider window and leave focus and controls in UNM.
        int w=Math.Min(rect.Right,rect.Bottom*4/3),h=Math.Min(rect.Bottom,rect.Right*3/4);
        SetWindowPos(new WindowInteropHelper(window).Handle,IntPtr.Zero,point.X+(rect.Right-w)/2,
            point.Y+(rect.Bottom-h)/2,w,h,0x0010|0x0004);
    }

    // BT.601 limited-range 4:2:0, the native NTSC SYM image. No re-encoding.
    void Present(byte[] frame,bool show=true){
        static byte Byte(int value)=>(byte)Math.Clamp((value+128)>>8,0,255);
        for(int y=0;y<Height;y++){
            int chroma=(y>>1)*(Width/2);
            for(int x=0;x<Width;x++){
                int i=y*Width+x,uv=chroma+(x>>1);
                int l=298*(frame[i]-16),u=frame[Luma+uv]-128,v=frame[Luma+Luma/4+uv]-128;
                pixels[i*4]=Byte(l+516*u);
                pixels[i*4+1]=Byte(l-100*u-208*v);
                pixels[i*4+2]=Byte(l+409*v);
                pixels[i*4+3]=255;
            }
        }
        surface.WritePixels(new Int32Rect(0,0,Width,Height),pixels,Width*4,0);
        if(show)ShowPicture(surface);
    }

    async Task Video(byte[][] frames,CancellationToken cancel){
        int count=0,last=-1;
        var timer=Stopwatch.StartNew();
        try{
            while(!cancel.IsCancellationRequested){
                int next=(int)(timer.Elapsed.TotalMilliseconds*30/1001);
                if(next!=last){
                    Present(frames[next%frames.Length]);
                    if(count++==0)log("source video first frame "+timer.ElapsedMilliseconds+" ms");
                    last=next;
                }
                int wait=(int)((next+1)*(1001d/30)-timer.Elapsed.TotalMilliseconds);
                await Task.Delay(Math.Max(1,wait),cancel);
            }
        }catch(OperationCanceledException)when(cancel.IsCancellationRequested){}
        catch(Exception ex){if(!cancel.IsCancellationRequested)log("video error "+ex.Message);}
        finally{
            if(!cancel.IsCancellationRequested)CloseWindow();
            log($"video rendered {count} of {last+1} source frames");
        }
    }

    void CloseWindow(){
        window?.Close();window=null;
    }
    void StopVideo(){
        video?.Cancel();video?.Dispose();video=null;CloseWindow();
    }
    void Stop(){
        if(playing==null)return;
        StopVideo();
        log($"stop {playing} after {clock.ElapsedMilliseconds} ms, PCM position {song?.Position.TotalMilliseconds:F0} ms");
        playing=null;ordinal=-1;
        song?.Pause();song=null;
    }
    public void Dispose(){
        Stop();
        foreach(var player in songs.Values)player.Close();
    }

    public static void Run(Application app,string[] args){
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        app.Startup+=async (_,_)=>{
            bool test=Environment.GetEnvironmentVariable("WCW_OUTPUT")=="none";
            int exit=0;
            void Log(string text){
                if(test)Console.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff")+" "+text);
                else Trace.WriteLine(text);
            }
            try{
                if(args.Length!=3)throw new ArgumentException("Expected --play GAME ROSTER.");
                if(CopyExport.Native(args[1])){
                    using var client=Process.Start(new ProcessStartInfo(Path.Combine(args[1],"Ultimate No Mercy.exe")){WorkingDirectory=args[1],UseShellExecute=false});
                    app.Shutdown(client==null?1:0);
                    return;
                }
                var pack=SmoothRoster.Open(args[2]);
                Log("preparing "+pack.Title);
                using var player=new EntrancePlayer(pack,Log,test);
                var ready=await player.Prepare();
                using var session=await Task.Run(()=>new CompanionSession(args[1],pack,ready));
                Log("game started for "+pack.Title);
                await player.Watch(session);
                exit=session.Client.ExitCode;
                Log($"game exited {exit}");
            }catch(Exception e){
                exit=1;
                if(test)Log(e.ToString());else MessageBox.Show(e.Message,"No Mercy Forge");
            }finally{app.Shutdown(exit);}
        };
        app.Run();
    }
}
