using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forge.Core;
using Microsoft.Win32;

namespace Forge.Gui;

internal static class TitleTextures
{
    // PCSX2 filenames from the optional SYM PAL pack. No images are embedded.
    static readonly (string Material,string Strap,string Plate,string Icon)[] maps=[
        ("n70","3eee4f08","bdc974cc","8bd3e97c"),
        ("n71","75dd1bc0","46a57f79","482349c2"),
        ("n72","a3c82da9","32bd87d5","a264ff07"),
        ("n73","6f138455","b7e6d3f9","33ecc9ad"),
        ("n75","8c58c07e","344bf4e2","3304284b"),
        ("n78","ccb4a9d3","d46065c4","6d8d14ed")
    ];
    public static string Pack=>Path.Combine(AppContext.BaseDirectory,"TexturePacks","SYM-Titles");
    public static void Load(Catalog c,string path){
        if(!c.Reviewed || !c.Pal)return;
        var files=Directory.GetFiles(path,"*.png");
        var textures=new Dictionary<string,Surface>();
        foreach(var (material,strap,plate,icon) in maps){
            void Read(string prefix,string name,int aspect,bool optional=false){
                var matching=files.Where(f=>Path.GetFileName(f).StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(optional && matching.Length==0)return;
                if(matching.Length!=1)throw new InvalidDataException($"Expected one PNG starting with {prefix} for {name}.");
                using var input=File.OpenRead(matching[0]);
                if(input.Length>16777216)throw new InvalidDataException("Title texture exceeds 16 MB.");
                var bitmap=new PngBitmapDecoder(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnDemand).Frames[0];
                int w=bitmap.PixelWidth,h=bitmap.PixelHeight;
                if(w!=h*aspect || w>2048 || h<128)throw new InvalidDataException("Invalid title map dimensions for "+name);
                var converted=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
                byte[] rgba=new byte[w*h*4];converted.CopyPixels(rgba,w*4,0);
                for(int i=0;i<rgba.Length;i+=4)(rgba[i],rgba[i+2])=(rgba[i+2],rgba[i]);
                textures[name]=new Surface(name,w,h,rgba);
            }
            Read(strap,material,2);Read(plate,material+"_2",1);Read(icon,material+"_icon",1,true);
        }
        c.TitleTextures=textures;
    }
}

public partial class MainWindow
{
    void HdChanged(object sender,RoutedEventArgs e){
        if(catalog is not {Pal:true} c)return;
        c.UseHdTitles=HdTitles.IsChecked==true;
        if(Kind.SelectedIndex==2)ListCards();
    }
    void PickTitleTextures(object sender,RoutedEventArgs e){
        if(catalog is not {Pal:true} c)return;
        var picker=new OpenFolderDialog{Title="Choose SYM title replacement PNG folder"};
        if(picker.ShowDialog(this)!=true)return;
        try{
            TitleTextures.Load(c,picker.FolderName);
            HdTitles.IsEnabled=true;HdTitles.IsChecked=true;HdChanged(sender,e);
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"HD title textures");}
    }
}
