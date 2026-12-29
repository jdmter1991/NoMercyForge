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
        Donor.Text=donors.Length==0 || donors.Contains(preferred)?preferred:donors.Contains("kane")?"kane":donors.FirstOrDefault()??"";
        ThemeBox.IsChecked=ThemeBox.IsEnabled;
        VideoBox.IsChecked=VideoBox.IsEnabled;
    }
    void Advice(){
        if(asset==null || catalog==null)return;
        var item=asset.Source;
        bool upgrade=ActionBox.SelectedIndex==1,skip=ActionBox.SelectedIndex==2;
        var match=Match(item);
        DonorLine.Visibility=upgrade || skip?Visibility.Collapsed:Visibility.Visible;
        MoveButton.Visibility=upgrade || skip?Visibility.Collapsed:Visibility.Visible;
        MoveButton.Content="Moveset";
        FolderButton.IsEnabled=item.Kind=="Belt" || item.Kind=="Stage" && item.Id=="0000" || item.Kind=="Wrestler" && !upgrade && !skip && catalog.Reviewed;
        ExportButton.Content=item.Kind=="Belt"?"Preview No Mercy titles":FolderMode?"Create export folder":"Export to No Mercy";
        ExportButton.IsEnabled=catalog.Reviewed && (item.Kind=="Belt" || item.Kind=="Wrestler" && !skip && (!upgrade || match?.Status is "Ready" or "Installed") || item.Kind=="Stage" && item.Id=="0000");
        TargetLabel.Text=item.Kind!="Wrestler"?item.Kind.ToUpperInvariant():match?.Target!=null?"NO MERCY   /   "+match.Target.ToUpperInvariant().Replace('_',' '):"NEW WRESTLER   /   "+item.Name.ToUpperInvariant();
        vm.Advice=item.Kind=="Belt"?"Review the five championship matches and preview the fitted entrance belts.":item.Kind=="Stage" && item.Id=="0000"?"Add the SYM surroundings with the RAW ring and collision. 3D crowds require native stands data.":item.Kind!="Wrestler"?"Preview and local export only.":skip?match?.Reason??"No export selected.":upgrade?
            (match?.Status=="Installed"?"Already installed. Undo before changing options.":"Matched automatically. Keeps the original ID, stats and moves.") :
            item.ReplacementName!=null?"Modified model. The theme and TitanTron still come from the original profile.":
            item.Family is "091" or "092"?"This disc contains a single-color placeholder for this profile.":
            !catalog.Pal && !catalog.Hctp && item.Family is ("022" or "041" or "049" or "050" or "061")?"Check the preview. The model may differ from the profile on this modified disc.":
            "Uses the selected wrestler’s stats and moves as a base. Review the moveset before export.";
        var identity=upgrade?match?.Target:Package.NewId(item);
        if(item.Kind=="Wrestler" && !skip && identity!=null && active.Contains(identity)){
            TargetLabel.Text="INSTALLED    /    "+item.Name.ToUpperInvariant();
            vm.Advice="Installed. Verify files below or undo this export before changing its settings.";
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
        if(asset==null)return;
        var profile=SymMoveProfile.Read(catalog!,asset.Source);
        var plan=NewMoves.Suggest(asset.Source,profile);
        string originals=profile==null?"Source move labels unavailable":$"SYM finishers   /   {profile.First.Name} and {profile.Second.Name}";
        MessageBox.Show(this,$"{originals}\nSelected base: {Donor.Text}\nSuggested base: {plan.Donor}\n\n{plan.Report}",asset.Source.Name+"   /   No Mercy moves",MessageBoxButton.OK,MessageBoxImage.Information);
    }
    void Plan(object sender,RoutedEventArgs e){
        if(asset?.Source.Kind=="Belt"){Titles(sender,e);return;}
        PrepareExport();
    }
    async void PrepareExport()=>await Work("Preparing your No Mercy export…",async token=>{
        CheckSource();
        if(asset==null || catalog==null)throw new InvalidOperationException("Select a model first.");
        if(FolderMode){
            if(ChooseOutput() is not string parent)return;
            using var output=new CopyExport(parent);
            var entry=asset.Source;
            if(MessageBox.Show(this,$"Export {(catalog.Edits.Name(entry) is {Length:>0} label?label:entry.Name)} to {output.Destination}?\n\nNo game files will be changed.","Create export folder",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            if(entry.Kind=="Stage"){
                var stands=CrowdPath();
                await Task.Run(()=>output.Add(ArenaExport.Export(catalog,entry,stands)),token);
            }
            else{
                var pack=await Make(token);
                await Task.Run(()=>output.Add(pack),token);
            }
            vm.Status="Ready to copy   /   "+output.Commit(token);
            return;
        }
        if(game!=GamePath.Text || game.Length==0)throw new InvalidOperationException("Choose the Ultimate No Mercy folder and click Load.");
        var selected=asset.Source;
        string path=game;
        var i=new Install(path);
        ArenaPackage? arena=null;Package? wrestler=null;InstallPlan review;
        if(selected.Kind=="Stage"){
            var stands=CrowdPath();
            arena=await Task.Run(()=>ArenaExport.Export(catalog,selected,stands),token);
            review=new ArenaInstall(path).Plan(arena);
        }else{
            wrestler=await Make(token);
            review=await Task.Run(()=>i.Plan(wrestler),token);
        }
        token.ThrowIfCancellationRequested();
        string details=$"{review.Action}   {review.Identity}   /   {review.Bytes/1048576d:N1} MiB\n{review.Folder}\n\n"+string.Join("\n",review.Files);
        vm.Notes=details;
        if(review.Action=="Unchanged"){vm.Status="Already exported. File hashes verified. No changes needed.";return;}
        string summary=wrestler==null?"Selectable arena · stock ring":wrestler.Replace==null?
            $"{(OnlySelected.IsChecked==true?1:Attire.Items.Count)} outfit(s) · base {review.Donor} · {NewMoves.Suggest(selected,SymMoveProfile.Read(catalog,selected)).Overrides} native move overrides":
            $"{(OnlySelected.IsChecked==true?1:Attire.Items.Count)} outfit(s) · preserves existing stats and moves";
        if(wrestler!=null)summary+="\n"+SizeNote.Text;
        if(MessageBox.Show(this,$"{selected.Name}\n{summary}\n\n{details}\n\nExport to this No Mercy folder?",
           "Review No Mercy export",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes){
            vm.Status="Review closed. No files written.";return;
        }
        vm.Status="Exporting and verifying files…";
        var done=await Task.Run(()=>arena==null?i.Apply(wrestler!):new ArenaInstall(path).Apply(arena),token);
        await RefreshTarget();History.SelectedItem=done.Identity;
        vm.Status=$"Export complete   •   {done.Identity}   •   File hashes verified";
    });
    async void Batch(object sender,RoutedEventArgs e)=>await Work("Matching models with No Mercy…",async token=>{
        CheckSource();
        var c=catalog!;
        using var output=FolderMode && ChooseOutput() is string parent?new CopyExport(parent):null;
        if(FolderMode && output==null)return;
        var path=output?.Destination??GamePath.Text;
        var i=output==null?new Install(path):null;
        var list=await Task.Run(()=>i==null?Install.StockMatches(c):i.Matching(c),token);
        token.ThrowIfCancellationRequested();
        var dlg=new BatchReview(list,path,c,FolderMode){Owner=this};
        if(dlg.ShowDialog()!=true){vm.Status="Roster review closed. No files written.";return;}
        if(editing!=null)ExportName.Text=c.Edits.Name(editing);
        var picked=dlg.Selection();
        bool theme=dlg.Themes.IsChecked==true,video=dlg.Trons.IsChecked==true;
        var tracker=new Progress<string>(text=>{if(busy)vm.Status=text;});
        if(output!=null){
            await Task.Run(()=>output.AddMatches(c,picked,token,tracker,theme,video),token);
            vm.Status=$"{output.Count} wrestlers ready to copy   /   "+output.Commit(token);
            return;
        }
        try{
            var result=await Task.Run(()=>i!.ApplyMatches(c,picked,token,tracker,theme,video),token);
            vm.Notes=$"{result.Changed} wrestlers exported with {result.Outfits} outfit slots. {result.Unchanged} already installed.\n"+string.Join("   •   ",result.Rows.Where(r=>r.Status=="Exported").Select(r=>r.Name));
            vm.Status="Roster exported. Existing wrestlers keep their stats and moves.";
        }finally{await RefreshTarget();}
    });
    async void UndoBatch(object sender,RoutedEventArgs e)=>await Work("Checking the roster backup…",async token=>{
        var path=GamePath.Text;
        if(MessageBox.Show(this,"Undo all active roster batches, including new wrestlers?\n\n"+path+"\n\nWrestlers installed individually are kept.","Undo roster exports",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var restored=await Task.Run(()=>new Install(path).RestoreMatches(),token);
        await RefreshTarget();
        vm.Status=$"Restored {restored.Length} original wrestlers.";vm.Notes=string.Join("  •  ",restored);
    });
}
