using System.Security.Cryptography;
using static Forge.Core.Formats;
namespace Forge.Core;
public sealed partial class BacklashRom {
    // Preview 3 streams instrument 47 during its main menu. The HD
    // client's destination song ID 14 is not the source ROM song ID.
    // Decode the original local instrument without synthesizing or fetching music.
    internal byte[] Menu(){
        Require(Convert.ToHexString(SHA1.HashData(data))==Preview3,"Backlash menu audio requires the verified Preview 3 ROM. Disable the menu option for other versions.");
        const int ctl=0x35001b0,samples=0x3503cb0,instrument=47;
        int wave=ctl+D(data,ctl+D(data,ctl+44)+4*instrument);
        int begin=samples+D(data,wave),bytes=D(data,wave+4);
        int book=ctl+D(data,wave+16),loop=ctl+D(data,wave+12);
        int first=D(data,loop),end=D(data,loop+4);
        Require(D(data,book)==2 && first>=0 && end>first && end<=bytes/9*16,"Unexpected Backlash menu sample.");
        short[] pcm=new short[bytes/9*16];
        int pos=0;
        for(int i=begin;i<begin+bytes-8;i+=9){
            int shift=data[i]>>4,pred=data[i]&15;
            Require(pred<D(data,book+4),"Bad menu audio predictor.");
            int table=book+8+32*pred;
            int Coeff(int j)=>(short)U(data,table+2*j);
            for(int half=0;half<2;half++){
                int a=pos==0?0:pcm[pos-2],b=pos==0?0:pcm[pos-1];
                Span<int> residual=new int[8];
                for(int j=0;j<8;j++){
                    int code=(data[i+1+half*4+j/2]>>(j%2==0?4:0))&15;
                    residual[j]=(code>=8?code-16:code)<<shift;
                    long total=(long)Coeff(j)*a+(long)Coeff(8+j)*b+((long)residual[j]<<11);
                    for(int t=0;t<j;t++)total+=(long)Coeff(8+j-t-1)*residual[t];
                    pcm[pos++]=(short)Math.Clamp(total>>11,-32768,32767);
                }
            }
        }
        // The folder player loops whole WAVs. Preserve the lead-in, then
        // repeat the ROM's actual loop region within the file.
        // Measured 345294 decoded samples in 32 seconds of the Preview 3 menu.
        const int rate=10790;
        int count=end+(end-first)*Math.Max(0,(rate*180-end)/(end-first));
        using var buffer=new MemoryStream();
        using var w=new BinaryWriter(buffer);
        w.Write("RIFF"u8);w.Write(36+count*2);w.Write("WAVEfmt "u8);w.Write(16);w.Write((short)1);
        w.Write((short)1);w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);
        w.Write("data"u8);w.Write(count*2);
        for(int i=0;i<count;i++)w.Write(pcm[i<end?i:first+(i-first)%(end-first)]);
        return buffer.ToArray();
    }
}
