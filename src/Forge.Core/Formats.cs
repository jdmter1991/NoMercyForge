using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Security.Cryptography;

namespace Forge.Core;

public static class Formats
{
    internal static int U16(byte[] b,int at) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at));
    internal static int U24(byte[] b,int at) => U16(b,at) | b[at+2]<<16;
    internal static int I32(byte[] b,int at) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at));
    internal static string Label(byte[] b,int at,int len) => Encoding.ASCII.GetString(b,at,len).Split('\0')[0].Trim();
    internal static void Require(bool ok,string reason) { if(!ok) throw new InvalidDataException(reason); }
    public static string Sha(byte[] data)=>Convert.ToHexStringLower(SHA256.HashData(data));
    public static byte[] Expand(byte[] b)
    {
        if(!b.AsSpan().StartsWith("BPE "u8)) return b;
        Require(b.Length>=16 && I32(b,4)==256 && I32(b,8)==b.Length-16,"Invalid BPE header");
        int length=I32(b,12);
        Require(length is >0 and <=33554432,"Invalid BPE output length");
        byte[] raw=new byte[length],left=new byte[256],right=new byte[256],stack=new byte[256];
        int i=16,p=0;
        int Next(){Require(i<b.Length,"Truncated BPE dictionary or block");return b[i++];}
        while(i<b.Length)
        {
            for(int j=0;j<256;j++)left[j]=(byte)j;
            int k=0;
            while(k<256)
            {
                int run=Next();
                if(run>127){k+=run-127;run=0;}
                if(k==256)break;
                Require(k+run<256,"BPE dictionary overrun");
                for(;run>=0;run--,k++){
                    left[k]=(byte)Next();
                    if(left[k]!=k)right[k]=(byte)Next();
                }
            }
            int codes=Next() | Next()<<8;
            Require(codes>0 && codes<=b.Length-i,"Invalid BPE code count");
            while(codes-->0)
            {
                int top=1;stack[0]=(byte)Next();
                while(top>0){
                    int x=stack[--top];
                    if(left[x]==x){ Require(p<length,"BPE output overrun");raw[p++]=(byte)x; }
                    else { Require(top<255,"Cyclic BPE pair");stack[top++]=right[x];stack[top++]=left[x]; }
                }
            }
        }
        Require(p==length,"Truncated BPE output");
        return raw;
    }
    public static Dictionary<int,Range> Members(byte[] b)
    {
        Require(b.Length>=8 && b.AsSpan().StartsWith("PAC "u8),"Expected a nested PAC");
        int n=I32(b,4); Require(n is >0 and <=65535 && 8+n*8<=b.Length,"Invalid nested PAC count");
        var result=new Dictionary<int,Range>();
        int start=8+8*n,last=start;
        for(int p=8;p<start;p+=8){
            int id=U16(b,p),a=start+U24(b,p+2),end=a+U24(b,p+5);
            Require(a>=last && end<=b.Length,"Overlapping or out-of-range PAC member");
            if(!result.TryAdd(id,a..end))
                Require(b.AsSpan(result[id]).SequenceEqual(b.AsSpan(a..end)),"Conflicting duplicate PAC member");
            last=end;
        }
        return result;
    }
    const string Rev1Hash="91CEE3D096F4A76644D8B35B9AEAD6448909ABD1";
    public static string CheckRom(string path){
        ReadRom(path);
        return Rev1Hash;
    }
    internal static byte[] ReadRom(string path)
    {
        Require(new FileInfo(path).Length==33554432,"Expected a 32 MiB raw ROM");
        byte[] data=File.ReadAllBytes(path);
        int stride=BinaryPrimitives.ReadUInt32BigEndian(data) switch {
            0x80371240=>1,0x37804012=>2,0x40123780=>4,_=>throw new InvalidDataException("Unknown N64 byte order")};
        if(stride>1)for(int i=0;i<data.Length;i+=stride) Array.Reverse(data,i,stride);
        string hash=Convert.ToHexString(SHA1.HashData(data));
        Require(hash==Rev1Hash,"Not USA Rev 1. Normalized SHA-1 "+hash);
        return data;
    }
}

public static class Png
{
    public static byte[] Encode(Surface image)
    {
        using var ms=new MemoryStream();
        ms.Write([137,80,78,71,13,10,26,10]);
        void Word(uint v){Span<byte> buf=stackalloc byte[4];BinaryPrimitives.WriteUInt32BigEndian(buf,v);ms.Write(buf);}
        void Chunk(string type,byte[] buf){
            Word((uint)buf.Length);uint crc=uint.MaxValue;
            foreach(var bytes in new[]{Encoding.ASCII.GetBytes(type),buf}){
                ms.Write(bytes);
                foreach(byte x in bytes){crc^=x;for(int j=0;j<8;j++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0);}
            }
            Word(~crc);
        }
        byte[] header=new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header,image.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4),image.Height);
        header[8]=8;header[9]=6;Chunk("IHDR",header);
        using var data=new MemoryStream();
        using(var z=new ZLibStream(data,CompressionLevel.Fastest,true))
            for(int y=0;y<image.Height;y++){z.WriteByte(0);z.Write(image.Rgba,y*image.Width*4,image.Width*4);}
        Chunk("IDAT",data.ToArray());Chunk("IEND",[]);
        return ms.ToArray();
    }
}
