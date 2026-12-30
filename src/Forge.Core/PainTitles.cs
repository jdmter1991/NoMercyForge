using System.Buffers.Binary;

namespace Forge.Core;

/// <summary>HCTP reuses material names for different plates. Match the disc model first.</summary>
public static class PainTitles
{
    public static string Art(string id)=>id switch{
        "2010" or "2019"=>"2001",
        "2011" or "2020"=>"2002",
        "2021"=>"2003",
        "2013" or "2022"=>"2004",
        "2023"=>"2005",
        "2015" or "2024"=>"2006",
        "2016" or "2025"=>"2007",
        "2017" or "2026"=>"2008",
        "2027"=>"2009",
        _=>id
    };
    public static string Key(string id,bool strap)=>Art(id)+(strap?"_s":"_p");

    // PCSX2 DXT5 stores the material channel separately. Decode mip zero's
    // BC3 color blocks without premultiplication, even under zero alpha.
    public static Surface DecodeDds(string name,ReadOnlySpan<byte> file,bool strap){
        if(file.Length<128 || !file[..4].SequenceEqual("DDS "u8) ||
            BinaryPrimitives.ReadInt32LittleEndian(file[4..])!=124 ||
            !file.Slice(84,4).SequenceEqual("DXT5"u8))
            throw new InvalidDataException("Expected a DXT5 title map for "+name);
        int h=BinaryPrimitives.ReadInt32LittleEndian(file[12..]);
        int w=BinaryPrimitives.ReadInt32LittleEndian(file[16..]);
        if(h is <128 or >2048 || w!=h*(strap?2:1) || w>2048 || h%4!=0 || file.Length<128+w*h)
            throw new InvalidDataException("Invalid or truncated title map for "+name);
        var pixels=new byte[w*h*4];
        Span<byte> colors=stackalloc byte[16];
        colors.Fill(255);
        static void Unpack(ushort v,Span<byte> rgb){
            int r=v>>11,g=(v>>5)&63,b=v&31;
            rgb[0]=(byte)((r<<3)|(r>>2));
            rgb[1]=(byte)((g<<2)|(g>>4));
            rgb[2]=(byte)((b<<3)|(b>>2));
        }
        int p=136;
        for(int y=0;y<h;y+=4)
        for(int x=0;x<w;x+=4,p+=16){
            Unpack(BinaryPrimitives.ReadUInt16LittleEndian(file[p..]),colors);
            Unpack(BinaryPrimitives.ReadUInt16LittleEndian(file[(p+2)..]),colors[4..]);
            for(int i=0;i<3;i++){
                colors[8+i]=(byte)((2*colors[i]+colors[4+i])/3);
                colors[12+i]=(byte)((colors[i]+2*colors[4+i])/3);
            }
            uint bits=BinaryPrimitives.ReadUInt32LittleEndian(file[(p+4)..]);
            for(int j=0;j<16;j++,bits>>=2)
                colors.Slice((int)(bits&3)*4,4).CopyTo(pixels.AsSpan(4*((y+j/4)*w+x+j%4),4));
        }
        return new(name,w,h,pixels);
    }
}
