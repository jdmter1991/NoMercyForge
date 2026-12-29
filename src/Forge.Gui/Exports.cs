using Forge.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Forge.Gui;
public partial class MainWindow
{
    static void Capture(Window win,string path){
        var frame=new RenderTargetBitmap((int)win.ActualWidth,(int)win.ActualHeight,96,96,PixelFormats.Pbgra32);
        frame.Render(win);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(frame));
        using var output=new FileStream(path,FileMode.CreateNew);
        png.Save(output);
    }
    void CheckSource(){
        if(catalog==null || !string.Equals(catalog.Source,Path.GetFullPath(SourcePath.Text),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Load the selected source first.");
    }
    async void OutfitThumbs(Catalog c,Card[] slots){
        foreach(var slot in slots){
            if(Attire.ItemsSource!=slots)return;
            try{slot.Thumb=await Task.Run(()=>Viewer.Pixels(Portraits.Render(c.Decode(slot.Entry),128,false)));}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
        }
    }
    Upgrade? Match(Entry item)=>item.Kind!="Wrestler"?null:mapping.FirstOrDefault(m=>m.Source.Split('/')[^1][..item.Family.Length]==item.Family);
    void AutoMap(Entry item){
        if(item.Kind=="Wrestler"){
            var match=Match(item);
            bool known=match?.Target!=null;
            bool canUpgrade=match?.Status is "Ready" or "Installed";
            UpgradeOption.IsEnabled=canUpgrade;
            ActionBox.SelectedIndex=known?(canUpgrade?1:2):0;
            if(manualAction!=null){
                ActionBox.SelectedIndex=manualAction switch{"Add"=>0,"Upgrade" when canUpgrade=>1,_=>2};
                manualAction=null;
            }
            SetDefaults(item);
        }
        Advice();
    }
    void SetDefaults(Entry item){
        var preferred=NewMoves.Suggest(item).Donor;
        bool hogan=Package.IsHogan(item);
        Donor.ItemsSource=hogan?new[]{Unm.HoganBase}:donors;
        Donor.IsEnabled=!hogan;
        Donor.Text=hogan || donors.Length==0 || donors.Contains(preferred)?preferred:donors.FirstOrDefault()??"";
        ThemeBox.IsChecked=ThemeBox.IsEnabled;
        VideoBox.IsChecked=VideoBox.IsEnabled;
    }
    void Advice(){
        if(asset==null || catalog==null)return;
        var item=asset.Source;
        bool upgrade=ActionBox.SelectedIndex==1,skip=ActionBox.SelectedIndex==2;
        var match=Match(item);
        DonorLine.Visibility=upgrade || skip?Visibility.Collapsed:Visibility.Visible;
        MoveButton.Visibility=skip?Visibility.Collapsed:Visibility.Visible;
        MoveButton.Content="Moves + CPU";
        var style=catalog.Edits.Style(item,upgrade);
        FolderButton.IsEnabled=item.Kind=="Belt" || ArenaExport.Supported(item) || item.Kind=="Wrestler" && !upgrade && !skip && catalog.Reviewed;
        ExportButton.Content=item.Kind=="Stage" && item.Hctp?"Export arena folder…":item.Kind=="Wrestler"?"Export Smooth Play":item.Kind=="Belt"?"Preview No Mercy titles":FolderMode?"Create export folder":"Export to No Mercy";
        ExportButton.IsEnabled=catalog.Reviewed && (item.Kind=="Belt" || item.Kind=="Wrestler" && !skip && (!upgrade || match?.Status is "Ready" or "Installed") || ArenaExport.Supported(item));
        TargetLabel.Text=item.Kind!="Wrestler"?item.Kind.ToUpperInvariant():match?.Target!=null?"NO MERCY   /   "+match.Target.ToUpperInvariant().Replace('_',' '):"NEW WRESTLER   /   "+item.Name.ToUpperInvariant();
        vm.Advice=item.Kind=="Belt"?"Choose Assign belts to preview this model on a champion or change any of the five titles.":ArenaExport.Supported(item) && item.Hctp?"Experimental HCTP arena. Export to an external folder, then copy into the game. Missing surfaces are omitted.":ArenaExport.Supported(item)?"Add the SYM surroundings with the RAW ring and collision. 3D crowds require native stands data.":item.Kind!="Wrestler"?"Preview and local export only.":skip?match?.Reason??"No export selected.":upgrade?
            (match?.Status=="Installed"?"Already installed. Undo before changing options.":style.SourceMoves || style.SourceLogic?"Keeps the original ID and applies your moves and CPU choices.":"Keeps the original ID, stats and moves. Open Moves + CPU to change the setup.") :
            Package.IsHogan(item)?(!style.SourceMoves?"Hogan will inherit the base moves.":
                style.BootLegDrop!=false && catalog.LogicRom!=null?"Front SPECIAL   •   Big Boot → Ear Cup → Running Leg Drop   /   S damage. All outfits.":
                style.BootLegDrop==false?"Front SPECIAL   •   Strong Lariat   /   S damage.":"Open Moves + CPU to select your ROM for Big Boot → Leg Drop. Strong Lariat is ready."):
            item.ReplacementName!=null?"Modified model. The theme and TitanTron still come from the original profile.":
            item.Family is "091" or "092"?"This disc contains a single-color placeholder for this profile.":
            !catalog.Pal && !catalog.Hctp && item.Family is ("022" or "041" or "049" or "050" or "061")?"Check the preview. The model may differ from the profile on this modified disc.":
            "Uses the selected wrestler’s stats and moves as a base. Review the moveset before export.";
        var identity=upgrade?match?.Target:Package.NewId(item);
        if(item.Kind=="Wrestler" && !skip && identity!=null && active.Contains(identity)){
            TargetLabel.Text="INSTALLED    /    "+item.Name.ToUpperInvariant();
            vm.Advice="Your previous installation stays in place. Smooth Play creates a separate roster.";
            History.SelectedItem=identity;
        }
        if(SizeOf(item) is {} fit){
            string height=fit.HeightCode>=36?"body preset "+fit.HeightCode:$"{(fit.HeightCode+60)/12}′ {(fit.HeightCode+60)%12}″";
            SizeNote.Text=HeightMode.SelectedIndex==1?$"Source model scale  ×{fit.SourceQ12/4096d:F3}   /   {fit.NominalCm} cm nominal":
                (fit.Stock?"Original No Mercy height":"No Mercy height")+"   /   "+height;
        }
        if(!catalog.Reviewed)vm.Advice="Inspection only. Load the reviewed disc for game export.";
    }
    void ChangedAction(object sender,SelectionChangedEventArgs e){
        if(Donor!=null && asset?.Source is Entry entry){SetDefaults(entry);Advice();RefreshViews();}
    }
    void Moves(object sender,RoutedEventArgs e){
        if(asset?.Source.Kind!="Wrestler" || catalog==null)return;
        try{
            CheckSource();
            var item=asset.Source;
            bool upgrade=ActionBox.SelectedIndex==1;
            var donor=upgrade?Package.Candidate(item):Donor.Text;
            var dlg=new MoveReview(catalog,item,donor,upgrade){Owner=this};
            dlg.ShowDialog();
            Advice();
        }catch(Exception ex){Error(ex);}
    }
    void Plan(object sender,RoutedEventArgs e){
        if(asset?.Source.Kind=="Belt"){Titles(sender,e);return;}
        PrepareExport();
    }
    async void PrepareExport()=>await Work("Preparing your No Mercy export…",async token=>{
        CheckSource();
        if(asset==null || catalog==null)throw new InvalidOperationException("Select a model first.");
        var entry=asset.Source;
        if(entry.Kind=="Stage" && entry.Hctp && !FolderMode){
            var pick=new Microsoft.Win32.OpenFolderDialog{Title="Choose a folder outside the game for the experimental arena"};
            if(pick.ShowDialog(this)!=true)return;
            using var overlay=new CopyExport(pick.FolderName);
            var stands=CrowdPath();
            await Task.Run(()=>overlay.Add(ArenaExport.Export(catalog,entry,stands)),token);
            vm.Status="Arena ready   /   "+overlay.Commit(token);
            return;
        }
        if(FolderMode || entry.Kind=="Wrestler"){
            if(ChooseOutput() is not string parent)return;
            using var output=FolderMode?new CopyExport(parent):CopyExport.ForGame(parent);
            string label=catalog.Edits.Name(entry) is {Length:>0} name?name:entry.Name;
            string detail=entry.Kind=="Wrestler"?"A new Smooth Play roster will keep all existing wrestlers and saves untouched.":"The game folder will stay untouched.";
            if(MessageBox.Show(this,$"Export {label} to {output.Destination}?\n\n{detail}","Review export",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            if(entry.Kind=="Stage"){
                var stands=CrowdPath();
                await Task.Run(()=>output.Add(ArenaExport.Export(catalog,entry,stands)),token);
            }else{
                if(!FolderMode)await Task.Run(()=>catalog.TryGameRom(parent),token);
                var pack=await Make(token);
                if(Integrated && FolderMode && entry.Kind=="Wrestler" && pack.Replace==null)pack=pack.AsSourceEntry(entry,catalog.Game);
                await Task.Run(()=>output.Add(pack,token),token);
            }
            string destination=output.Commit(token);
            await FinishLiveExport(destination,output.FirstRoster,token);
            vm.Status=output.FirstRoster!=null?"Smooth Play ready   /   "+output.FirstRoster:"Ready to copy   /   "+destination;
            return;
        }
        if(game!=GamePath.Text || game.Length==0)throw new InvalidOperationException("Choose the Ultimate No Mercy folder and click Load.");
        if(entry.Kind!="Stage")throw new InvalidOperationException("Select a supported arena or wrestler.");
        var install=new ArenaInstall(game);
        var crowd=CrowdPath();
        var arena=await Task.Run(()=>ArenaExport.Export(catalog,entry,crowd),token);
        var review=await Task.Run(()=>install.Plan(arena),token);
        token.ThrowIfCancellationRequested();
        string details=$"{review.Action}   {review.Identity}   /   {review.Bytes/1048576d:N1} MiB\n{review.Folder}\n\n"+string.Join("\n",review.Files);
        vm.Notes=details;
        if(review.Action=="Unchanged"){vm.Status="Already exported. File hashes verified. No changes needed.";return;}
        if(MessageBox.Show(this,$"{entry.Name}\nSelectable arena · stock ring\n\n{details}\n\nExport to this No Mercy folder?",
           "Review No Mercy export",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes){
            vm.Status="Review closed. No files written.";return;
        }
        vm.Status="Exporting and verifying files…";
        var done=await Task.Run(()=>install.Apply(arena),token);
        await RefreshTarget();History.SelectedItem=done.Identity;
        vm.Status=$"Export complete   •   {done.Identity}   •   File hashes verified";
    });
    async void Batch(object sender,RoutedEventArgs e)=>await Work("Matching models with No Mercy…",async token=>{
        CheckSource();
        var c=catalog!;
        if(ChooseOutput() is not string parent)return;
        using var output=FolderMode?new CopyExport(parent):CopyExport.ForGame(parent);
        if(!FolderMode)await Task.Run(()=>c.TryGameRom(parent),token);
        var list=await Task.Run(()=>Install.StockMatches(c),token);
        token.ThrowIfCancellationRequested();
        var dlg=new BatchReview(list,output.Destination,c,FolderMode){Owner=this};
        if(dlg.ShowDialog()!=true){vm.Status="Roster review closed. No files written.";return;}
        if(editing!=null)ExportName.Text=c.Edits.Name(editing);
        Advice();
        var picked=dlg.Selection();
        bool theme=dlg.Themes.IsChecked==true,video=dlg.Trons.IsChecked==true;
        var tracker=new Progress<string>(text=>{if(busy)vm.Status=text;});
        bool sourceGame=dlg.SourceGame;
        await Task.Run(()=>output.AddMatches(c,picked,token,tracker,theme,video,sourceGame:sourceGame),token);
        var dest=output.Commit(token);
        await FinishLiveExport(dest,output.FirstRoster,token);
        vm.Status=$"{output.Count} wrestlers ready   /   "+Path.Combine(dest,"Smooth Play");
    });
    async void UndoBatch(object sender,RoutedEventArgs e)=>await Work("Checking the roster backup…",async token=>{
        var path=GamePath.Text;
        if(MessageBox.Show(this,"Undo all active roster batches, including new wrestlers?\n\n"+path+"\n\nWrestlers installed individually are kept.","Undo roster exports",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var restored=await Task.Run(()=>new Install(path).RestoreMatches(),token);
        await RefreshTarget();
        vm.Status=$"Restored {restored.Length} original wrestlers.";vm.Notes=string.Join("  •  ",restored);
    });
}
