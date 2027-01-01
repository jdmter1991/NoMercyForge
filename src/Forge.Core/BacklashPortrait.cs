using System.Numerics;
namespace Forge.Core;

public sealed partial class BacklashRom {
    // Render the assembled head and shirt in bind pose. Face and clothing
    // overlays share the UVs of their underlying mesh.
    Surface Portrait(CustomFighter c,Recipe recipe,byte[] model,byte[][] parts){
        byte[] BodyPart(int offset){
            int ix=Array.FindIndex(recipe.Fields,f=>f[0]==offset);
            return ix>=0?parts[recipe.Fields[ix][1]]:Part(U(model,offset));
        }
        int Ref(int offset){
            int ix=Array.FindIndex(recipe.Fields,f=>f[0]==offset);
            return ix<0?U(model,offset):recipe.PartIds[recipe.Fields[ix][1]];
        }
        bool Present(int offset)=>U(model,offset)!=0 || recipe.Fields.Any(f=>f[0]==offset);
        const int size=512;
        var depth=Enumerable.Repeat(float.NegativeInfinity,size*size).ToArray();
        byte[] image=new byte[size*size*4];
        var vertices=new Dictionary<int,Vector3[]>();
        var meshes=new Dictionary<int,byte[]>();
        foreach(int n in new[]{2,3,5,11,12,16,19,20,21,22,23,24,25,26,27}){
            int k=n*8;if(!Present(k)||!Present(k+2)||!Present(k+4))continue;
            var m=Part(Ref(k));meshes[n]=m;
            int count=m[1]&127;
            vertices[n]=Enumerable.Range(0,count).Select(i=>{
                float Axis(int j)=>((sbyte)m[8+i*8+j]+16*(sbyte)m[4+j])*((m[0]&127)+1);
                return new Vector3(Axis(0),Axis(1),Axis(2));
            }).ToArray();
        }
        var face=vertices[5];
        float top=vertices.Where(x=>x.Key is 5 or 20 or 21).SelectMany(x=>x.Value).Max(v=>v.Y);
        float span=Math.Max(1,top-face.Min(v=>v.Y))*1.75f;
        var center=new Vector3((face.Min(v=>v.X)+face.Max(v=>v.X))/2,top-span*.4375f,(face.Min(v=>v.Z)+face.Max(v=>v.Z))/2);
        foreach(var (n,points) in vertices){
            var m=meshes[n];int k=n*8;
            var tex=BodyPart(k+2);int w=tex[0]+1,h=tex[1]+1;
            var colors=new int[w*h];
            void Layer(byte[] t,byte[] p,int group=0,bool tint=false){
                if((t[0]+1)*(t[1]+1)!=colors.Length)return;
                byte[] rgb=Convert.FromHexString(c.TopColor);
                for(int i=0;i<colors.Length;i++){
                    int ix=t[2]==1?t[i+8]:(t[8+i/2]>>(i%2==0?4:0))&15;
                    if(group>0 && ix<16 && p.Length>=32*(group+1))ix+=group*16;
                    if(2*ix+1>=p.Length)continue;
                    int col=U(p,ix*2);
                    if(tint && p.Length==64 && ix<16 && U(p,32+ix*2) is int mask && mask>=256 && mask<=1281 && (mask&1)!=0){
                        int V(int j)=>Math.Min(31,(int)Math.Round(rgb[j]*mask/8704.0));
                        col=(V(0)<<11)|(V(1)<<6)|(V(2)<<1)|1;
                    }
                    if((col&1)!=0)colors[i]=col;
                }
            }
            Layer(tex,BodyPart(k+4),n<=24 && !(n==20 && (model[596]&2)!=0)?model[597]:0);
            // Preview 6 face paint uses a palette followed by a CI4 overlay.
            if(n==20 && Ref(560) is int paint && paint!=0)
                Layer(Part(paint+1),Part(paint));
            foreach(var (off,part) in new[]{(308,3),(300,2),(312,24),(304,23),(332,5),(316,12),(324,19),(536,5),(540,3),(544,24),(548,23),(552,20),(588,20),(592,20)}){
                if(part!=n || Ref(off)==0)continue;
                int id=Ref(off);
                if(off<536)Layer(Part(id+1),Part(id),0,model[off+2]!=0);
                else if(off<588 || Ref(off+2)!=0)Layer(BodyPart(off),off<588?Part(recipe.HairPalette):BodyPart(off+2));
            }
            var uv=new Vector2[points.Length];var light=new float[points.Length];
            for(int i=0;i<points.Length;i++){
                var v=Vector3.Transform(points[i]-center,Matrix4x4.CreateRotationY(-.20944f));
                float scale=size*600/(span*(600-v.Z));
                points[i]=new Vector3(size*.5f+v.X*scale,size*.5f-v.Y*scale,v.Z);
                int o=8+i*8;
                bool alt=m[0]>=128;
                uv[i]=(alt?new Vector2(U(m,o+4),U(m,o+6)):new Vector2(m[o+3]+(m[7]&240),m[o+4]+((m[7]&15)<<4)))+new Vector2(.25f);
                light[i]=alt?.8f:Math.Clamp(.66f+(-(sbyte)m[o+5]+(sbyte)m[o+6]+(sbyte)m[o+7])*.002f,.42f,1.08f);
            }
            for(int t=0;t<m[2];t++){
                int off=8+points.Length*8+t*3;
                int a=m[off]&127,b=m[off+1]&127,d=m[off+2]&127;
                if(Math.Max(a,Math.Max(b,d))>=points.Length)continue;
                Vector3 A=points[a],B=points[b],D0=points[d],u=B-A,v=D0-A;
                float det=u.X*v.Y-u.Y*v.X;if(Math.Abs(det)<.001f)continue;
                var lo=Vector3.Max(Vector3.Zero,Vector3.Min(A,Vector3.Min(B,D0)));
                var hi=Vector3.Min(new Vector3(size-1),Vector3.Max(A,Vector3.Max(B,D0)));
                for(int y=(int)lo.Y;y<=hi.Y;y++)for(int x=(int)lo.X;x<=hi.X;x++){
                    float dx=x+.5f-A.X,dy=y+.5f-A.Y;
                    float q=(dx*v.Y-dy*v.X)/det,r=(dy*u.X-dx*u.Y)/det,p=1-q-r;
                    if(p<0||q<0||r<0)continue;
                    float z=A.Z+q*u.Z+r*v.Z;int pos=y*size+x;
                    if(z<depth[pos])continue;
                    var st=uv[a]*p+uv[b]*q+uv[d]*r;
                    int Wrap(float value,int len,int mode){
                        int i=(int)MathF.Floor(value);
                        if(mode==2)return Math.Clamp(i,0,len-1);
                        i=(i%(2*len)+2*len)%(2*len);
                        return mode==1 && i>=len?2*len-1-i:i%len;
                    }
                    int color=colors[Wrap(st.Y,h,tex[5])*w+Wrap(st.X,w,tex[4])];if(color==0)continue;
                    depth[pos]=z;float lit=light[a]*p+light[b]*q+light[d]*r;
                    for(int j=0;j<3;j++)image[pos*4+j]=(byte)Math.Min(255,((color>>(11-j*5))&31)*lit*255/31);
                    image[pos*4+3]=255;
                }
            }
        }
        var rgba=new byte[256*256*4];
        for(int i=0;i<rgba.Length;i++){
            int p=(i/1024*2*size+i%1024/4*2)*4+i%4;
            rgba[i]=(byte)((image[p]+image[p+4]+image[p+size*4]+image[p+size*4+4])/4);
        }
        return new Surface("Backlash ring attire",256,256,rgba);
    }
}
