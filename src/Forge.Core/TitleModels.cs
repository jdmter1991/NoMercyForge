using System.Numerics;

namespace Forge.Core;

/// <summary>Reviewed SYM object IDs. Names describe the visible plates, independent of No Mercy slots.</summary>
public static class TitleModels
{
    // The reviewed PAL strap and plate meshes define the entire silhouette.
    // Replacement PNG alpha is a material channel, not leather transparency.
    // Do not change the source image, icon overlays or the empty area of the exported canvas.
    public static Surface SolidMaterial(Surface original){
        byte[] rgba=(byte[])original.Rgba.Clone();
        for(int p=3;p<rgba.Length;p+=4)rgba[p]=255;
        return original with {Rgba=rgba};
    }
    public static string? PainName(string id)=>id switch{
        "2001" or "2010" or "2019"=>"WWE Championship",
        "2002" or "2011" or "2020"=>"Intercontinental",
        "2003" or "2021"=>"United States",
        "2012"=>"European",
        "2004" or "2013" or "2022"=>"Hardcore",
        "2005" or "2023"=>"Women's",
        "2014"=>"Women's · alternate",
        "2006" or "2015" or "2024"=>"WWE Tag Team",
        "2007" or "2016" or "2025"=>"Cruiserweight",
        "2008" or "2017" or "2026"=>"World Heavyweight",
        "2009" or "2027"=>"World Tag Team",
        _=>null
    };
    public static bool Flat(string id)=>id is "0070" or "0071" or "0072" or "0073" or "0075" or "0077" or "0078" || PainName(id)!=null && string.CompareOrdinal(id,"2019")<0;
    public static string? Name(string id,bool fixes)=>id switch{
        "0070" or "0172"=>fixes?"WWF Winged Eagle":"Undisputed",
        "0071" or "0173"=>fixes?"Big Gold":"Intercontinental",
        "0072" or "0174"=>fixes?"Intercontinental":"European",
        "0073" or "0175"=>"Hardcore",
        "0075" or "0176"=>"World Tag Team",
        "0077"=>"Big Gold · alternate",
        "0078" or "0177"=>fixes?"European":"Cruiserweight",
        _=>null
    };
    public static string[] Defaults(Catalog c)=>c.Hctp?["2019","2027","2020","2012","2022"]:c.Fixes?["0172","0176","0174","0177","0175"]:["0172","0176","0173","0174","0175"];
    public static string[] Resolve(Catalog c,string[]? choices){
        var ids=choices??Defaults(c);
        if(!c.Reviewed || ids.Length!=5 || ids.Any(id=>(c.Hctp?PainName(id):Name(id,c.Fixes))==null))
            throw new InvalidDataException("Choose a reviewed SYM championship model for each title.");
        return [..ids];
    }
    public static Asset Read(Catalog c,string id)=>c.Decode(c.Find("BG/SOBJ/"+id));

    // Unrolled prop models lie in XZ. Bend the strap around the pelvis only
    // for the entrance fit. The raw model, material indices and UVs stay intact.
    public static Asset ForWaist(Asset belt){
        if(!Flat(belt.Source.Id) || belt.Source.Kind!="Belt")return belt;
        var s=belt.Scene;
        var pts=s.Vertices.Select(v=>v.Position).ToArray();
        var lo=pts.Aggregate(Vector3.Min);var hi=pts.Aggregate(Vector3.Max);
        var center=(lo+hi)*.5f;
        float radius=(hi.X-lo.X)/MathF.Tau;
        var vertices=s.Vertices.Select(v=>{
            var p=v.Position-center;
            float a=p.X/radius,si=MathF.Sin(a),co=MathF.Cos(a);
            float r=radius+p.Y;
            var n=v.Normal;
            var normal=new Vector3(-n.Z,n.X*co+n.Y*si,n.X*si-n.Y*co);
            return v with {Position=new Vector3(-p.Z,r*si,-r*co*.83f),Normal=normal};
        }).ToArray();
        return belt with {Scene=s with {Vertices=vertices}};
    }
    public static (Surface WaistHD,Surface MenuHD) Pictures(Asset belt){
        if(!Flat(belt.Source.Id)){
            var art=BeltArt.Create(belt);
            return (art.WaistHD,art.MenuHD);
        }
        // Render the actual flat front including the five-material Big Gold prop.
        int resolution=belt.Textures.Any(t=>t.Height>128)?2048:1024;
        var front=Portraits.View(belt,resolution,false,transparent:true);
        int min=resolution,max=-1,top=resolution,bottom=-1;
        for(int y=0;y<resolution;y++)for(int x=0;x<resolution;x++){
            if(front.Rgba[4*(y*resolution+x)+3]==0)continue;
            min=Math.Min(min,x);max=Math.Max(max,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
        }
        if(max<=min || bottom<=top)throw new InvalidDataException("Empty title projection.");
        Surface Map(bool half){
            int width=half?resolution/4:resolution/2,height=resolution/8;
            byte[] data=new byte[width*height*4];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                float u=(half?x+width-resolution/256:x)/(resolution/2f-1);
                int sx=(int)MathF.Round(min+(max-min)*u);
                int sy=top+(int)MathF.Round((bottom-top)*y/(float)(height-1));
                front.Rgba.AsSpan(4*(sy*resolution+sx),4).CopyTo(data.AsSpan(4*(y*width+x)));
            }
            return new(half?"Title waist":"Title menu",width,height,data);
        }
        return (Map(true),Map(false));
    }
}
