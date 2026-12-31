namespace Forge.Core;

// Family 18 on the reviewed Ultimate disc combines three stock No Mercy identities.
// Keep the original archive keys and media family intact for manual outfit selection.
public sealed partial class Catalog
{
    readonly Dictionary<string,Entry> stockLooks=new();
    internal Entry ProfileSource(Entry e)=>stockLooks.TryGetValue(e.Key,out var look) && e==look?Find("CH/EMD/"+e.Id):e;
    internal Entry[] StockLooks(string target){
        if(!UltimateFree)return [];
        (string name,string[] ids)=target switch{
            "mick_foley"=>("Mick Foley",new[]{"1800","1800","1800","1800"}),
            "cactus_jack"=>("Cactus Jack",new[]{"1800","1800","1800","1800"}),
            "mankind"=>("Mankind",new[]{"1810","1810","1810","1810"}),
            _=>("",Array.Empty<string>())
        };
        return ids.Select((id,i)=>{
            string key=$"Stock/{target}/{i+1}";
            if(!stockLooks.TryGetValue(key,out var look)){
                var body=Find("CH/EMD/"+id);
                Formats.Require(body.Name=="Mick Foley" && body.Kind=="Wrestler" && body.Length>0,"Unexpected Ultimate Foley model.");
                stockLooks[key]=look=body with{Key=key,Name=name,Variant=$"No Mercy Type {i+1}"};
            }
            return look;
        }).ToArray();
    }
    internal static Asset StockClothes(Asset a){
        int type=a.Source.Key[^1]-'0';
        bool mick=a.Source.Name=="Mick Foley",masked=a.Source.Name=="Mankind";
        bool referee=type==3 && (mick||masked);
        bool jeans=(mick&&type==3)||(masked&&type==4);
        // Match the Rev 1 upper/lower part and palette choices. Paint the PS2 UVs
        // at their native resolution so no N64 texture files are needed.
        foreach(var t in a.Textures){
            var n=t.Name;
            bool torso=n=="rhyno_body",shoulder=n=="rhyno_kata",arm=n=="rhyno_arm";
            bool lower=n is "rhyno_reg" or "rhyno_reg1" or "rhyno_waist" or "rhyno_foot";
            if(!torso&&!shoulder&&!lower&&!arm)continue;
            if(masked && !referee && !lower)continue;
            if(!mick&&!masked && type==2 && !lower)continue;
            var p=t.Rgba;
            for(int y=0;y<t.Height;y++)for(int x=0;x<t.Width;x++){
                int k=(y*t.Width+x)*4;
                if(p[k+3]==0)continue;
                int v=(p[k]+p[k+1]+p[k+2])/3;
                double u=(x+.5)/t.Width,h=(y+.5)/t.Height;
                void Paint(double r,double g,double b,double light=1){
                    byte C(double c)=>(byte)Math.Clamp(c*light,0,255);
                    p[k]=C(r);p[k+1]=C(g);p[k+2]=C(b);
                }
                if(lower){
                    if(masked && n=="rhyno_waist" && v>88){
                        if(referee && x%12<6)Paint(22,22,25);
                        continue;
                    }
                    if(n=="rhyno_foot" || !masked && (n=="rhyno_reg" && h>.74 || n=="rhyno_reg1" && h>.73)){
                        Paint(14,13,12,.55+v/115.0);continue;
                    }
                    if(!mick&&!masked){
                        if(v<100)Paint(30,37,29,.37+v/58.0);
                        continue;
                    }
                    double shade=masked?Math.Clamp(v/34.0,.4,1.7):.55+Math.Min(v,48)/75.0;
                    if(jeans)Paint(47,65,112,shade);
                    else if(masked && type==2)Paint(78,49,32,shade);
                    else Paint(25,24,28,shade);
                    continue;
                }
                if(arm && (masked?h<.27:h<.48))continue;
                double d=Math.Abs(u-.5);
                double l=masked?.35+.65*v/200.0:arm?.65+v/420.0:.68+Math.Min(v,42)/95.0;
                if(referee){
                    bool dark=((x+4)/8)%2==0;
                    if(torso && d<.014)dark=true;
                    if(dark)Paint(22,23,27,l);else Paint(216,218,220,l);
                    continue;
                }
                if(torso && d<.078+.026*h && !(mick && type==4)){
                    if(mick)Paint(23,21,19,.78+Math.Min(v,60)/130.0);
                    continue;
                }
                int X=x%20,Y=y%20;
                double weave=(X<10?.47:1)*(Y<10?.47:1);
                double line=X==4||Y==4?37:X==14||Y==14?18:0;
                double f=l*weave*(.93+.07*((x+y)%2));
                if(mick && type==1)Paint(48*f+line,113*f+line,104*f+line);
                else if(!mick && type==3)Paint(192*f+line,188*f+line,186*f+line);
                else if(!mick && type==4)Paint(29*f+line,121*f+line,58*f+line);
                else Paint(155*f+line,33*f+line,26*f+line);
            }
        }
        return a;
    }
}
