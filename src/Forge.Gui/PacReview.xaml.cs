using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Forge.Core;

namespace Forge.Gui;

public partial class MainWindow
{
    async void ImportPacs(object sender,RoutedEventArgs e){
        if(busy)return;
        var dialog=new PacReview(this,FolderMode,GamePath.Text,ChooseOutput);
        if(dialog.ShowDialog()!=true)return;
        vm.Status="PAC export saved   /   "+dialog.Saved;
        if(!FolderMode)await Work("Refreshing the roster…",_=>RefreshTarget());
    }
}

public partial class PacReview:Window
{
    sealed record Row(PacTarget Target,Package Package,string[] Files){
        public override string ToString()=>Target.name+"    ·    "+Files.Length+" outfit"+(Files.Length>1?"s":"");
    }
    readonly List<Row> rows=[];
    readonly Func<string?> choosePath;
    readonly bool folder;
    public string? Saved {get;private set;}
    public PacReview(MainWindow parent,bool folderMode,string destination,Func<string?> choose){
        Owner=parent;
        Resources=parent.Resources;
        this.folder=folderMode;
        choosePath=choose;
        InitializeComponent();
        Closing+=(_,ev)=>ev.Cancel=!Panel.IsEnabled;
        var index=PacImport.Index;
        TargetBox.ItemsSource=index.people;
        TargetBox.SelectedItem=index.people.First(t=>t.person=="andre_the_giant");
        Destination.Text=(folder?"Export folder":"HD game")+"    "+destination;
        SaveButton.Content=folder?"Export queue to folder":"Install queue in HD game";
    }
    void TargetChanged(object sender,SelectionChangedEventArgs e){
        if(TargetBox.SelectedItem is not PacTarget t)return;
        BaseLabel.Text=t.types=="New"?"New profile. Provisional size, moves and CPU from "+t.id+".":"Replaces "+t.name+" in the "+t.id+" slot. Inherits stock gameplay.";
        var sources=PacImport.Index.items.Where(m=>m.person==t.person).ToArray();
        Sources.ItemsSource=sources;Sources.SelectedIndex=sources.Length==0?-1:0;
        Link.IsEnabled=sources.Length!=0;
        if(sources.Length==0)Sources.ItemsSource=new[]{"Local PAC only"};
        Sources.SelectedIndex=0;
    }
    void Visit(object sender,RoutedEventArgs e){
        if(Sources.SelectedItem is not PacListing m)return;
        try{Process.Start(new ProcessStartInfo(m.url){UseShellExecute=true});}
        catch(Exception ex){Notice.Text=ex.Message;}
    }
    void RefreshRows(){
        Queue.ItemsSource=rows.ToArray();
        Queue.SelectedIndex=rows.Count-1;
        CountLabel.Text="EXPORT QUEUE   /   "+rows.Count;
        SaveButton.IsEnabled=rows.Count>0;
    }
    async void Add(object sender,RoutedEventArgs e){
        if(TargetBox.SelectedItem is not PacTarget t)return;
        var picker=new OpenFileDialog{Multiselect=true,Filter="Wrestler PAC (*.pac)|*.pac",Title="Choose up to four full-detail body PACs for "+t.name};
        if(picker.ShowDialog(this)!=true)return;
        await QueueFiles(t,picker.FileNames);
    }
    internal async Task QueueFiles(PacTarget t,string[] paths){
        Notice.Text="Checking and converting "+t.name+"…";
        Panel.IsEnabled=false;
        try{
            var package=await Task.Run(()=>PacImport.Build(t,paths));
            rows.RemoveAll(r=>r.Target==t);
            rows.Add(new(t,package,paths.Select(p=>Path.GetFileName(p)).ToArray()));
            RefreshRows();
            Notice.Text="Check the outfit order in the preview. Select all outfits together to replace a queued entry.";
        }catch(Exception ex){Notice.Text=ex.Message+"  The queue was not changed.";}
        finally{Panel.IsEnabled=true;}
    }
    void Remove(object sender,RoutedEventArgs e){
        if(Queue.SelectedItem is Row r){rows.Remove(r);RefreshRows();}
    }
    void ChooseRow(object sender,SelectionChangedEventArgs e){
        Preview.Children.Clear();Look.ItemsSource=null;
        if(Queue.SelectedItem is not Row row)return;
        TargetBox.SelectedItem=row.Target;
        Look.ItemsSource=row.Files.Select((s,i)=>$"{i+1}   {s}").ToArray();
        Look.SelectedIndex=0;
    }
    void Turn(object sender,RoutedPropertyChangedEventArgs<double> e)=>Camera();
    void ResizePreview(object sender,SizeChangedEventArgs e)=>Camera();
    void Camera(){if(Preview!=null && Rotation!=null)Viewer.Camera(Preview,Rotation.Value,0,1,default);}
    void ShowLook(object sender,SelectionChangedEventArgs e){
        if(Queue.SelectedItem is not Row row || Look.SelectedIndex<0)return;
        try{
            string id=Look.SelectedIndex.ToString("0000");
            var bytes=row.Package.Files["pac_"+id+".w13w"];
            var entry=new Entry("pac_"+id,"PAC","Export",id,0,bytes.Length,row.Target.name,"Wrestler","");
            Viewer.Draw(Preview,Weighted.Read(bytes,entry),false,false,false,-1,false);
            Rotation.Value=0;Camera();
        }catch(Exception ex){Notice.Text="Preview failed. "+ex.Message;}
    }
    async void Save(object sender,RoutedEventArgs e){
        if(rows.Count==0)return;
        var path=choosePath();
        if(path==null)return;
        if(MessageBox.Show(this,"Export to "+path+"?\n\n"+string.Join(", ",rows.Select(r=>r.Target.name))+"\n\nClose the game first. Matching profiles will lose any previous outfits, media and custom moves. Other profiles are retained.","Confirm PAC export",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        Panel.IsEnabled=false;Notice.Text="Writing the HD roster…";
        try{Saved=await Task.Run(()=>PacImport.Export(rows.Select(r=>r.Package),path,!folder));}
        catch(Exception ex){Notice.Text=ex.Message;}
        finally{Panel.IsEnabled=true;}
        if(Saved!=null)DialogResult=true;
    }
}
