using System.Numerics;

namespace Forge.Core;

/// <summary>Reviewed SYM object IDs. Names describe the visible plates, independent of No Mercy slots.</summary>
public static class TitleModels
{
    public static bool Flat(string id)=>id is "0070" or "0071" or "0072" or "0073" or "0075" or "0077" or "0078";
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
    public static string[] Defaults(Catalog c)=>c.Fixes?["0172","0176","0174","0177","0175"]:["0172","0176","0173","0174","0175"];
    public static string[] Resolve(Catalog c,string[]? choices){
        var ids=choices??Defaults(c);
        if(!c.Reviewed || c.Hctp || ids.Length!=5 || ids.Any(id=>Name(id,c.Fixes)==null))
            throw new InvalidDataException("Choose a reviewed SYM championship model for each title.");
        return [..ids];
    }
    public static Asset Read(Catalog c,string id)=>c.Decode(c.Find("BG/SOBJ/"+id));

    // Unrolled prop models lie in XZ. Bend the strap around the pelvis only
    // for the entrance fit. The raw model, material indices and UVs stay intact.
    public static Asset ForWaist(Asset belt){
        if(!Flat(belt.Source.Id) || belt.Source.Kind!="Belt" || belt.Source.Hctp)return belt;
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
