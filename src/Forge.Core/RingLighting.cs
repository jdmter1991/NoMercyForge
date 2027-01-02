using System.Numerics;
namespace Forge.Core;

internal static class RingLighting
{
    // Grade RGB only. A smooth warm-color mask avoids hard boundaries around
    // faces. Keep saturated gear and near-white lettering close to source.
    internal static byte[] Grade(byte[] source,int amount,int width=0,bool skinSheen=true){
        if(amount==0)return source;
        var dst=(byte[])source.Clone();
        static float Ramp(float v)=>Math.Clamp(v,0f,1f);
        float strength=amount*.01f;
        for(int i=0;i<dst.Length;i+=4){
            if(dst[i+3]==0)continue;
            int r=dst[i],g=dst[i+1],b=dst[i+2];
            float l=(54*r+183*g+19*b)/256f;
            float chroma=Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b));
            float warm=Ramp((r-b-5)/26f)*Ramp((r-g+4)/19f)*Ramp((g-b+9)/18f)*Ramp((125-chroma)/50f);
            float mid=Ramp((l-18)/90f)*Ramp((252-l)/45f);
            float factor=1-strength*mid*(.095f+.116f*warm)*(.48f+.52f*Ramp((175-chroma)/90f));
            dst[i]=(byte)(r*factor+.5f);dst[i+1]=(byte)(g*factor+.5f);dst[i+2]=(byte)(b*factor+.5f);
        }
        if(skinSheen && width>0 && source.Length/4%width==0)
            Highlight(source,dst,width,strength);
        return dst;
    }

    // Bake a soft, neutral glint over existing skin highlights. Only similar
    // opaque neighbors contribute to the baseline, avoiding dark UV borders.
    static void Highlight(byte[] src,byte[] dst,int width,float strength){
        int height=src.Length/4/width;
        int step=Math.Clamp(Math.Min(width,height)/48,1,12);
        static float Ramp(float v)=>Math.Clamp(v,0f,1f);
        static float Mask(int r,int g,int b)=>
            Ramp((r-g-3)/16f)*Ramp((g-b+3)/12f)*Ramp((128-r+b)/44f)*
            Ramp((r-g-.55f*(g-b)+6)/17f)*Ramp((g-35)/49f);
        static float Luma(int r,int g,int b)=>(54*r+183*g+19*b)/256f;
        for(int y=0;y<height;y++)for(int x=0;x<width;x++){
            int i=4*(y*width+x);
            if(src[i+3]!=255)continue;
            int r=src[i],g=src[i+1],b=src[i+2];
            float skin=Mask(r,g,b);
            if(skin<=0)continue;
            float l=Luma(r,g,b),sum=0,weight=0;
            for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++){
                int u=x+dx*step,v=y+dy*step;
                if((uint)u>=width || (uint)v>=height)continue;
                int j=4*(v*width+u);
                if(src[j+3]!=255)continue;
                int rr=src[j],gg=src[j+1],bb=src[j+2];
                float diff=l-Luma(rr,gg,bb);
                float w=Mask(rr,gg,bb)*Ramp((72-Math.Abs(diff))/32f);
                sum+=w*diff;weight+=w;
            }
            if(weight<2)continue;
            // Suppress isolated bright texels without blurring the actual artwork.
            float detail=0;
            if(x>0 && y>0 && x+1<width && y+1<height){
                float Delta(int j)=>Math.Clamp(l-Luma(src[j],src[j+1],src[j+2]),-9f,9f);
                detail=(Delta(i-4)+Delta(i+4)+Delta(i-width*4)+Delta(i+width*4))*.18f;
            }
            float peak=Ramp((sum/weight-Math.Max(0,detail)-2.5f)/23f);
            float light=strength*skin*peak*peak*(3-2*peak)*Ramp(weight/9f);
            for(int c=0;c<3;c++){
                int value=dst[i+c];
                dst[i+c]=(byte)(value+light*Math.Min(17f,(255-value)*.20f)+.5f);
            }
        }
    }

    // One-ring approximation of ambient occlusion. Edges pointing above the
    // tangent plane darken concavities. Equal positions across UV cuts share
    // the same smoothed normal, surroundings and final shade.
    internal static Dictionary<Vector3,uint> Shades(Scene scene,Dictionary<Vector3,Vector3> keys,int amount){
        var points=new Dictionary<Vector3,Point>();
        foreach(var v in scene.Vertices){
            var k=keys[v.Position];
            if(!points.TryGetValue(k,out var p))points[k]=p=new();
            p.Normal+=v.Normal;
        }
        void Edge(int i,int j){
            var a=keys[scene.Vertices[i].Position];var b=keys[scene.Vertices[j].Position];
            if(a==b)return;
            points[a].Near.Add(b);points[b].Near.Add(a);
        }
        foreach(var t in scene.Triangles){Edge(t.A,t.B);Edge(t.B,t.C);Edge(t.C,t.A);}
        foreach(var (pos,p) in points){
            if(p.Normal.LengthSquared()<1e-8f || p.Near.Count==0)continue;
            var n=Vector3.Normalize(p.Normal);
            float blocked=0;
            foreach(var q in p.Near)
                blocked+=Math.Max(0,Vector3.Dot(n,Vector3.Normalize(q-pos))-.04f);
            p.Occlusion=Math.Clamp(blocked*2.6f/p.Near.Count,0,1);
        }
        var result=new Dictionary<Vector3,uint>();
        foreach(var (pos,p) in points){
            float ao=(2*p.Occlusion+p.Near.Sum(q=>points[q].Occlusion))/(2+p.Near.Count);
            uint gray=(uint)MathF.Round(255*(1-amount*.0026f*ao));
            result[pos]=gray*0x01010100u|255u;
        }
        return result;
    }
    sealed class Point{
        public Vector3 Normal;
        public HashSet<Vector3> Near=new();
        public float Occlusion;
    }
}
