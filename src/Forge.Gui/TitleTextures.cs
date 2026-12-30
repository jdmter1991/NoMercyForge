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
    static string SymPack=>Path.Combine(AppContext.BaseDirectory,"TexturePacks","SYM-Titles");
    public static string Pack(Catalog c)=>c.Hctp?Path.Combine(AppContext.BaseDirectory,"TexturePacks","HCTP-Titles"):SymPack;
    static IReadOnlyDictionary<string,Surface>? loadedSym;
    public static IReadOnlyDictionary<string,Surface> UndisputedMaps(){
        if(loadedSym is {} current)return current;
        if(!Directory.Exists(SymPack))throw new InvalidDataException("Load the SYM HD pack in Title belts or install it in "+SymPack);
        return ReadSym(SymPack,true);
    }
    // HCTP HD 2.1, matched against SLUS-20787 palettes. Prefer PNG when both are supplied.
    static readonly (string Model,bool Strap,string FileName)[] pain=[
        ("2001",true,"adfd1d385381abc7-157bd21dd7c4a239-00005e13.dds"),
        ("2001",false,"659b39c5cf838d4c-55fa97bb74f4f405-00005dd3.png"),
        ("2002",false,"46a57f79b0cf136a-ce9c6f9297153b11-00005dd3.png"),
        ("2003",true,"981923e0cd3cf121-114a5917642c101f-00005e13.dds"),
        ("2003",false,"1f2c036259c89647-287d9e46233c2ce6-00005dd3.png"),
        ("2004",true,"6f138455f0aef128-9b4c735a49fde1ff-00005e13.png"),
        ("2004",false,"b7e6d3f9d9d38805-7ceb36a8b5c6aa1f-00005dd3.png"),
        ("2005",true,"591deb839f49c03d-aaf01db80843d266-00005e13.png"),
        ("2005",false,"35b3927112643f75-3c10f7e8d321c833-00005dd3.png"),
        ("2006",true,"b4cf5aacf1b23ee9-4b98baa2dc913436-00005e13.png"),
        ("2006",false,"321ee1d8e21dccfa-cf9fc41ca50c2f8d-00005dd3.png"),
        ("2007",true,"cae31e7941dddaea-c812e859e98ab23f-00005e13.png"),
        ("2007",false,"2f4fa3d07a40888e-31a93870cbe8f58a-00005dd3.png"),
        ("2008",true,"97faac61d8725eb2-b618d164fdd29641-00005e13.png"),
        ("2008",false,"2f80e3e4821f2c2d-bd8ed5ae88059240-00005dd3.png"),
        ("2009",true,"b51419e8be6d4123-31f9a351918c501e-00005e13.png"),
        ("2009",false,"d695e04582874be6-48d70666535497c4-00005dd3.png")
    ];

    static Surface Png(string file,string name,int aspect,int maxWidth){
        using var input=File.OpenRead(file);
        if(input.Length>16777216)throw new InvalidDataException("Title texture exceeds 16 MB.");
        var bitmap=new PngBitmapDecoder(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnDemand).Frames[0];
        int w=bitmap.PixelWidth,h=bitmap.PixelHeight;
        if(w>maxWidth || h>maxWidth || w!=h*aspect || h<128)throw new InvalidDataException("Invalid title map dimensions for "+name);
        var converted=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
        byte[] rgba=new byte[w*h*4];converted.CopyPixels(rgba,w*4,0);
        for(int i=0;i<rgba.Length;i+=4)(rgba[i],rgba[i+2])=(rgba[i+2],rgba[i]);
        return new Surface(name,w,h,rgba);
    }

    static void LoadPain(Catalog c,string path){
        foreach(var sub in new[]{"WWE HERE COMES THE PAIN 2.1","SLUS-20787","replacements"}){
            var nested=Path.Combine(path,sub);
            if(Directory.Exists(nested))path=nested;
        }
        var textures=new Dictionary<string,Surface>();
        foreach(var (id,strap,file) in pain){
            var key=PainTitles.Key(id,strap);
            var f=Path.Combine(path,file);
            if(!File.Exists(f))throw new InvalidDataException($"Missing {file}. Select the SLUS-20787 replacements folder from HCTP HD 2.1.");
            if(file.EndsWith(".dds",StringComparison.OrdinalIgnoreCase)){
                if(new FileInfo(f).Length>16777216)throw new InvalidDataException("Title texture exceeds 16 MB.");
                textures.Add(key,PainTitles.DecodeDds(key,File.ReadAllBytes(f),strap));
            }else textures.Add(key,Png(f,key,strap?2:1,2160));
        }
        c.TitleTextures=textures;
    }
    public static string Status(Catalog c,string id){
        if(!c.UseHdTitles)return "";
        if(!c.Hctp)return id=="0077"?"Original Big Gold artwork":"HD pack";
        if(!c.TitleTextures.ContainsKey(PainTitles.Key(id,false)))return "Original disc artwork";
        return c.TitleTextures.ContainsKey(PainTitles.Key(id,true))?"HD strap and plate":"HD plate · original strap";
    }
    public static void Load(Catalog c,string path){
        if(c.Reviewed && c.Hctp){LoadPain(c,path);return;}
        if(!c.Reviewed || !c.Pal)return;
        var pack=ReadSym(path,false);
        c.TitleTextures=loadedSym=pack;
    }
    static IReadOnlyDictionary<string,Surface> ReadSym(string path,bool worldOnly){
        var files=Directory.GetFiles(path,"*.png");
        var textures=new Dictionary<string,Surface>();
        foreach(var (material,strap,plate,icon) in maps){
            void Read(string prefix,string name,int aspect,bool optional=false){
                var matching=files.Where(f=>Path.GetFileName(f).StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(optional && matching.Length==0)return;
                if(matching.Length!=1)throw new InvalidDataException($"Expected one PNG starting with {prefix} for {name}.");
                textures[name]=Png(matching[0],name,aspect,2048);
            }
            Read(strap,material,2);Read(plate,material+"_2",1);if(worldOnly)break;
            Read(icon,material+"_icon",1,true);
        }
        return textures;
    }
}

public partial class MainWindow
{
    void HdChanged(object sender,RoutedEventArgs e){
        if(catalog is not {} c || !(c.Pal || c.Hctp))return;
        c.UseHdTitles=HdTitles.IsChecked==true;
        if(Kind.SelectedIndex==2){
            int selected=Library.SelectedIndex;
            ListCards();
            if(selected>0 && selected<Library.Items.Count){
                Library.SelectedIndex=selected;
                Library.ScrollIntoView(Library.SelectedItem);
            }
        }
    }
    void PickTitleTextures(object sender,RoutedEventArgs e){
        if(catalog is not {} c || !(c.Pal || c.Hctp))return;
        var picker=new OpenFolderDialog{Title=c.Hctp?"Choose HCTP HD 2.1 replacements folder":"Choose SYM title replacement PNG folder"};
        if(picker.ShowDialog(this)!=true)return;
        try{
            TitleTextures.Load(c,picker.FolderName);
            HdTitles.IsEnabled=c.TitleTextures.Count>0;HdTitles.IsChecked=HdTitles.IsEnabled;HdChanged(sender,e);
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"HD title textures");}
    }
}
