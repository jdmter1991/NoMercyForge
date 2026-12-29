using Forge.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Forge.Gui;

public partial class MainWindow
{
    Entry? editing;
    void EditName(object sender,TextChangedEventArgs e){
        if(editing==null || catalog==null)return;
        try{catalog.Edits.Rename(editing,ExportName.Text);}
        catch(InvalidDataException ex){ExportName.Text=catalog.Edits.Name(editing);vm.Status=ex.Message;}
    }
    void Textures(object sender,RoutedEventArgs e){
        if(catalog==null || asset==null)return;
        try{
            CheckSource();
            if(asset.Source.Kind is not ("Wrestler" or "Accessory"))throw new InvalidDataException("Choose a wrestler or an entrance layer.");
            var dlg=new TexturePicker(catalog,asset){Owner=this};
            dlg.ShowDialog();
            if(!dlg.Modified)return;
            asset=catalog.Decode(asset.Source,asset.Member);
            entrance=Package.Entrance(catalog,asset.Source);
            if(dlg.EntranceChanged && entrance!=null){
                OnlySelected.IsChecked=true;
                Entrance.IsChecked=true;
            }
            if(Attire.SelectedItem is Card card)card.Thumb=Viewer.Pixels(Portraits.Render(asset,128,false));
            ChangeEntrance(this,new RoutedEventArgs());
            vm.Status="Texture selection updated for this source session.";
        }catch(Exception ex){Error(ex);}
    }
}

public partial class TexturePicker:Window
{
    sealed record Row(Asset Model,Surface Map,string Label,string Name,BitmapSource Thumb);
    readonly Catalog source;
    readonly Entry entry;
    public bool Modified{get;private set;}
    public bool EntranceChanged{get;private set;}
    Row Current=>Maps.SelectedItem as Row??throw new InvalidDataException("Pick a texture.");
    public TexturePicker(Catalog c,Asset a){
        source=c;entry=a.Source;
        Resources=Application.Current.MainWindow.Resources;
        InitializeComponent();
        Heading.Text="Textures   /   "+entry.Name;
        Loaded+=(_,_)=>{if(Maps.SelectedItem!=null)Maps.ScrollIntoView(Maps.SelectedItem);};
        Reload();
        if(a.Source.Id is "0320" or "0324" or "0322")
            if(Maps.Items.OfType<Row>().FirstOrDefault(r=>r.Map.Name=="FusaW2") is {} boa)Maps.SelectedItem=boa;
    }
    void Done(object sender,RoutedEventArgs e)=>Close();
    void Reload(){
        int index=Math.Max(0,Maps.SelectedIndex);
        var rows=new List<Row>();
        void Add(Entry e){
            var model=source.Decode(e,baseTextures:true);
            foreach(var t in model.Textures){
                string part=e.Kind=="Accessory"?"Entrance":"Outfit";
                string label=part+"  "+e.Id+(source.Edits.Changed(model,t)?"   •   Edited":"");
                rows.Add(new(model,t,label,t.Name+(t.Name=="FusaW2"?"  ·  Boa":""),Viewer.Pixels(t)));
            }
        }
        Add(entry);
        if(source.Reviewed && !source.Pal && !source.Hctp && Package.EntranceLayer(entry) is string id)Add(source.Find(id));
        Maps.ItemsSource=rows;
        Actions.IsEnabled=rows.Count>0;
        if(rows.Count>0)Maps.SelectedIndex=Math.Min(index,rows.Count-1);
        else Note.Text="No texture bank available.";
    }
    void ShowMap(object sender,SelectionChangedEventArgs e){
        if(Maps.SelectedItem is not Row r)return;
        Picture.Source=r.Thumb;
        Details.Text=$"{r.Map.Name}    /    {r.Map.Width} × {r.Map.Height}    /    RGBA";
        Reset.IsEnabled=source.Edits.Changed(r.Model,r.Map);
        Note.Text=r.Map.Name=="FusaW2"?"Neutral feather image. Forge applies the model’s two material colors at preview and export. Use a single outfit.":r.Model.Source.Kind=="Accessory"?"Entrance layers require a single outfit export. Shared layers affect every outfit that uses their ID.":"Use another ISO for the same texture, or import a PNG of the same size.";
    }
    void Save(object sender,RoutedEventArgs e){
        try{
            var r=Current;
            var pick=new SaveFileDialog{FileName=r.Model.Source.Id+"-"+Package.SafeId(r.Map.Name)+".png",Filter="PNG image|*.png",DefaultExt=".png"};
            if(pick.ShowDialog(this)!=true)return;
            File.WriteAllBytes(pick.FileName,Png.Encode(r.Map));
            Note.Text="Saved "+pick.FileName;
        }catch(Exception ex){Note.Text=ex.Message;}
    }
    void Set(Row r,Surface? donor,string message){
        bool same=donor!=null && donor.Rgba.AsSpan().SequenceEqual(r.Map.Rgba);
        if(donor==null)source.Edits.Restore(r.Model,r.Map);
        else source.Edits.Replace(r.Model,r.Map,donor);
        Modified=true;
        EntranceChanged|=r.Model.Source.Kind=="Accessory";
        Reload();
        Note.Text=message+(same?"  The pixels are identical.":"");
    }
    void Restore(object sender,RoutedEventArgs e)=>Set(Current,null,"Restored from the loaded source.");
    async void Disc(object sender,RoutedEventArgs e){
        var pick=new OpenFileDialog{Title="Choose the donor disc",Filter="PS2 disc|*.iso"};
        if(pick.ShowDialog(this)!=true)return;
        var r=Current;string path=pick.FileName;
        IsEnabled=false;Note.Text="Reading donor disc…";
        try{
            var donor=await Task.Run(()=>{
                var c=new Catalog(path);
                if(!c.Reviewed || c.Hctp!=source.Hctp)throw new InvalidDataException("Use a reviewed disc of the same game, or transfer by PNG.");
                var a=c.Decode(c.Find(r.Model.Source.Key),r.Model.Member,true);
                var matches=a.Textures.Where(t=>t.Name==r.Map.Name).ToArray();
                if(matches.Length!=1)throw new InvalidDataException("No unique matching texture on this disc. Use PNG import.");
                return matches[0];
            });
            if(IsVisible)Set(r,donor,"Loaded "+r.Map.Name+" from "+Path.GetFileName(path)+".");
        }catch(Exception ex){Note.Text=ex.Message;}
        finally{IsEnabled=true;}
    }
    void Import(object sender,RoutedEventArgs e){
        var pick=new OpenFileDialog{Filter="PNG image|*.png"};
        if(pick.ShowDialog(this)!=true)return;
        try{
            var r=Current;
            using var stream=File.OpenRead(pick.FileName);
            var image=new PngBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.None).Frames[0];
            if(image.PixelWidth!=r.Map.Width || image.PixelHeight!=r.Map.Height)throw new InvalidDataException("Use the dimensions shown under the preview.");
            var pixels=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
            var bytes=new byte[r.Map.Rgba.Length];
            pixels.CopyPixels(bytes,r.Map.Width*4,0);
            for(int i=0;i<bytes.Length;i+=4)(bytes[i],bytes[i+2])=(bytes[i+2],bytes[i]);
            Set(r,r.Map with{Rgba=bytes},"Imported "+Path.GetFileName(pick.FileName));
        }catch(Exception ex){Note.Text=ex.Message;}
    }
}
