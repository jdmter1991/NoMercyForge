using Forge.Core;
using System.IO;
using System.Windows;

namespace Forge.Gui;

public partial class MainWindow
{
    async void Stories(object sender,RoutedEventArgs e)=>await Work("Matching Championship casts across discs…",async token=>{
        CheckSource();
        var current=catalog!;
        if(!current.Reviewed)throw new InvalidOperationException("Load a reviewed SYM or HCTP disc first.");
        if(ChooseOutput() is not string parent)return;
        using var output=FolderMode?new CopyExport(parent):CopyExport.ForGame(parent);
        output.SkinSheen=GlossSkin.IsChecked==true;
        output.Lighting=RingLight.IsChecked==true?(int)Strength.Value:0;
        var discs=new List<Catalog>{current};
        var folder=Path.GetDirectoryName(current.Source)!;
        var files=Directory.EnumerateFiles(folder,"*.iso").Where(f=>
            new[]{"SYM 2024 FIXES.iso","WWE Smackdown Shut Your Mouth.iso","WWE Smackdown Here Comes The Pain.iso"}
            .Contains(Path.GetFileName(f),StringComparer.OrdinalIgnoreCase)).ToArray();
        while(true){
            foreach(var file in files){
                if(discs.Any(c=>string.Equals(c.Source,file,StringComparison.OrdinalIgnoreCase)))continue;
                vm.Status="Checking "+Path.GetFileName(file);
                try{
                    var disc=await Task.Run(()=>new Catalog(file,token),token);
                    if(!disc.Reviewed)throw new InvalidDataException("Unreviewed source");
                    discs.Add(disc);
                }catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){
                    MessageBox.Show(this,Path.GetFileName(file)+" skipped. "+ex.Message,"Championship stories");
                }
            }
            var index=await Task.Run(()=>StoryPick.Index(discs),token);
            var review=new StoryReview(discs,index,output.Destination){Owner=this};
            if(review.ShowDialog()!=true){vm.Status="Story review closed. No files written.";return;}
            if(review.Extra.Length>0){files=review.Extra;continue;}
            var picks=review.Selection;
            var themes=review.Themes.IsChecked==true;
            var videos=review.Trons.IsChecked==true;
            var gameTarget=!FolderMode;
            var progress=new Progress<string>(text=>{if(busy)vm.Status=text;});
            await Task.Run(()=>{
                if(gameTarget)foreach(var disc in picks.Select(p=>p.Disc).Distinct())disc.TryGameRom(parent);
                StoryPick.Export(output,picks,token,progress,themes,videos);
            },token);
            var dest=await Task.Run(()=>output.Commit(token,targetGame:installPath),token);
            await FinishLiveExport(dest,output.FirstRoster,token);
            vm.Status=$"{output.Count} story replacements   /   "+output.Summary;
            return;
        }
    });
}

public partial class StoryReview:Window
{
    sealed class Row(string id,bool alternate,StoryPick[] picks){
        public string Name=>System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id.Replace('_',' '));
        public string Role=>alternate?"Alternate":"Cast";
        public StoryPick[] Picks=>picks;
        public StoryPick? Pick{get;set;}=picks.FirstOrDefault();
        public bool Available=>picks.Length>0;
        public bool Selected{get;set;}
    }
    readonly List<Catalog> discs;
    readonly ILookup<string,StoryPick> index;
    Row[] rows=[];
    public string[] Extra{get;private set;}=[];
    public StoryPick[] Selection=>rows.Where(r=>r.Selected && r.Pick!=null).Select(r=>r.Pick!).ToArray();
    public StoryReview(List<Catalog> sources,ILookup<string,StoryPick> matches,string path){
        discs=sources;index=matches;
        Resources=Application.Current.MainWindow.Resources;
        InitializeComponent();
        Destination.Text=path;
        Sources.Text=string.Join("   •   ",sources.Select(c=>Path.GetFileName(c.Source)));
        Prefer.ItemsSource=sources.Select(c=>"Prefer "+Path.GetFileNameWithoutExtension(c.Source)).ToArray();
        Prefer.SelectedIndex=0;
        Story.ItemsSource=Championship.Paths;
        Story.SelectedIndex=0;
    }
    void Change(object s,RoutedEventArgs e){
        if(Story.SelectedItem is not Championship story)return;
        var main=story.Targets(false).ToHashSet();
        rows=story.Targets(Alternates.IsChecked==true).Select(id=>new Row(id,!main.Contains(id),index[id].ToArray())).OrderByDescending(r=>r.Available).ThenBy(r=>r.Role=="Alternate").ToArray();
        List.ItemsSource=rows;
        PreferDisc(s,e);
    }
    void PreferDisc(object s,RoutedEventArgs e){
        if(Prefer.SelectedIndex<0)return;
        foreach(var r in rows)r.Pick=r.Picks.FirstOrDefault(p=>p.Disc==discs[Prefer.SelectedIndex])??r.Picks.FirstOrDefault();
        Refresh();
    }
    void All(object s,RoutedEventArgs e){foreach(var r in rows)r.Selected=r.Available;Refresh();}
    void Clear(object s,RoutedEventArgs e){foreach(var r in rows)r.Selected=false;Refresh();}
    void Refresh(){List.Items.Refresh();Count();}
    void Update(object s,RoutedEventArgs e)=>Dispatcher.InvokeAsync(Count);
    void Count(){
        var picks=Selection;
        Summary.Text=$"{rows.Length} roles    /    {rows.Count(r=>r.Available)} matched    /    {picks.Length} selected    /    {picks.Sum(p=>p.Match.Slots.Length)} outfits";
        Confirm.IsEnabled=picks.Length>0;
    }
    void AddDisc(object s,RoutedEventArgs e){
        var picker=new Microsoft.Win32.OpenFileDialog{Filter="Disc images|*.iso",Multiselect=true};
        if(picker.ShowDialog(this)==true){Extra=picker.FileNames;DialogResult=true;}
    }
    void Accept(object s,RoutedEventArgs e){if(Selection.Length>0)DialogResult=true;}
}
