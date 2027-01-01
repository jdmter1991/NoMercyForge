using System.Text.Json;
using static Forge.Core.Formats;
namespace Forge.Core;

internal static class PreviewSixArt {
    // Composited CI8 keys captured with the bundled Preview 6 Type records.
    // Always include the palette. Multiple Types can share a texture CRC.
    static readonly (string Key,int Recipe,int Part)[] Panels=[
        ("DBF4B274#2#1#38BAE045",7,12),
        ("6BCEC80E#2#1#6B453379",7,11),
        ("05A55064#2#1#189A3DE5",7,8),
        ("2E765364#2#1#6BD15EA6",7,24),
        ("2DB024B4#2#1#38BAE045",7,23),
        ("D427F91C#2#1#6A5E9301",7,1),
        ("FCE64070#2#1#EAFB212A",7,5),
        ("3161291D#2#1#D6C0649F",7,6),
        ("B6EB4B45#2#1#D33330AE",7,7),
        ("891C89E1#2#1#6BD15EA6",7,3),
        ("E1ACBAAD#2#1#504FF8D6",7,2),
        ("D429313B#2#1#FFDD194A",7,20),
        ("5063809C#2#1#BC07287A",7,24),
        ("BFAE8833#2#1#AC00ACEA",7,12),
        ("F104A12F#2#1#AC00ACEA",7,23),
        ("11F19B32#2#1#88AFCAF5",7,5),
        ("D3A892F6#2#1#BC07287A",7,3),
        ("DA0E779E#2#1#AC00ACEA",7,2),
        ("C959B049#2#1#6EE37A2E",7,20),
        ("7CBA1BFB#2#1#030EC452",15,24),
        ("D6DB9B94#2#1#4CC8B239",15,23),
        ("1CFAD21F#2#1#21E25B7D",15,5),
        ("A39E7F20#2#1#030EC452",15,3),
        ("40B6FD03#2#1#4CC8B239",15,2),
        ("6BCEC80E#2#1#08F54147",16,11),
        ("05A55064#2#1#2EE43344",16,8),
        ("2E765364#2#1#A94B9AE1",16,24),
        ("2DB024B4#2#1#F9A49FFF",16,23),
        ("D427F91C#2#1#938ECFFB",16,1),
        ("FCE64070#2#1#C421846D",16,5),
        ("3161291D#2#1#C91EAF7B",16,6),
        ("B6EB4B45#2#1#57C30D88",16,7),
        ("891C89E1#2#1#A94B9AE1",16,3),
        ("E1ACBAAD#2#1#8FBA3511",16,2),
        ("D429313B#2#1#F72773C0",16,20),
        ("7CBA1BFB#2#1#185EFF39",17,24),
        ("D6DB9B94#2#1#5E27DB00",17,23),
        ("1CFAD21F#2#1#1BC3CECD",17,5),
        ("A39E7F20#2#1#185EFF39",17,3),
        ("40B6FD03#2#1#5E27DB00",17,2),
        ("A0737ED7#2#1#964E6890",11,6),
        ("82A5738D#2#1#8216F746",11,12),
        ("3F22AFE8#2#1#AA128EC0",11,24),
        ("088AB086#2#1#77E1C3A8",11,7),
        ("33FD0B5C#2#1#464B47C1",11,1),
        ("13996268#2#1#FA5EB9AF",11,11),
        ("8CB2297F#2#1#AA128EC0",11,23),
        ("786C4D2B#2#1#464B47C1",11,22),
        ("19E27DCF#2#1#E7266C20",11,5),
        ("F0545B3D#2#1#AA128EC0",11,3),
        ("7E177BC5#2#1#AA128EC0",11,2),
        ("00AF4324#2#1#D09443BE",11,20),
        ("CE630C24#2#1#C0C124D1",12,11),
        ("71668C4F#2#1#D8962217",12,12),
        ("872A4FEB#2#1#D2D3ACB9",12,8),
        ("3EECC0E0#2#1#38BAE045",12,24),
        ("1035BA7F#2#1#ACD19B60",12,6),
        ("19E27DCF#2#1#858F2A5D",12,5),
        ("54EE1549#2#1#E571A36B",12,1),
        ("65F112B5#2#1#97C8CEB5",12,7),
        ("3D5119B8#2#1#D8962217",12,19),
        ("2814F00C#2#1#504FF8D6",12,3),
        ("502872E5#2#1#C0C124D1",12,16),
        ("B82CCDEB#2#1#9A5A1C90",12,20),
        // Preview 6 palette selector (Type byte 72) must stay distinct
        // for these tattoo panels. The Prototype uses 1 and Leviathan 3.
        ("636ED5D2#2#1#B49E3D69",13,23),
        ("12D67C62#2#1#B49E3D69",13,2),
        ("13770F52#2#1#DC532129",13,12),
        ("809A34E6#2#1#798E6EC3",13,11),
        ("690C7FE6#2#1#6954D5D5",13,8),
        ("1E7C82AD#2#1#AC89B30D",13,5),
        ("CA83B1AC#2#1#AC28B343",13,6),
        ("746852E0#2#1#504FF8D6",13,3),
        ("BB9D2A7E#2#1#BDEFA128",13,19),
        ("4DF7FC2E#2#1#74618164",13,20),
        ("1BAB0280#2#1#393EE74E",14,8),
        ("BCB24228#2#1#2876ED23",14,11),
        ("476A4650#2#1#5715FD26",14,11),
        ("3BF5CB16#2#1#5E9FF7BD",14,6),
        ("B6EB4B45#2#1#533FB8D5",14,7),
        ("D427F91C#2#1#01FC79BC",14,1),
        ("A68057C0#2#1#E38905EE",14,20),
    ];
    static readonly (string Key,int Slot,int Width,int Height)[] Native=[
        ("FEA46B19#2#1#2F8D2A56",8,32,64),("02F7FE0B#2#1#A155C4FD",8,32,64),
        ("D427F91C#2#1#A1E26BD3",9,64,32),("88EFEE08#2#1#D3B1B422",9,32,64),
        ("309D9835#2#1#12E4703A",9,32,64),("5CDACB61#2#1#6517C105",9,32,16),
        ("70FED498#2#1#B73A69FF",9,32,64),("308879CE#2#1#5AF919EE",9,64,32),
        ("816A9F9A#2#1#33C0CDFB",9,32,64),("596F5B92#2#1#5AF919EE",9,64,32),
        ("49CF24CF#2#1#61800A6B",9,32,64)
    ];
    // Identifiers only, captured from the Preview 6 stock editor with all
    // external art disabled. A GLideN64 key applies to every wrestler.
    static readonly Lazy<HashSet<string>> Stock=new(()=>{
        using var stream=typeof(PreviewSixArt).Assembly.GetManifestResourceStream("Forge.PreviewSixStock.txt")!;
        using var reader=new StreamReader(stream);
        return new HashSet<string>(reader.ReadToEnd().Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries),StringComparer.OrdinalIgnoreCase);
    });
    internal static bool Protected(string path){
        var name=Path.GetFileName(path);
        string prefix=Project64Export.Title+"#",suffix="_ciByRGBA.png";
        return name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) && name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)
            && name.Length==prefix.Length+21+suffix.Length && Stock.Value.Contains(name[prefix.Length..^suffix.Length]);
    }
    internal static bool Owned(string file){
        return System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(file),
            @"^(WWF Backlash P6#[0-9A-F]{8}#2#[01]#[0-9A-F]{8}_ciByRGBA|4621464C124C290CD8C1C00ABC4871E5|C6EE3A5DCA6504661CCBD17335D0FBC8)\.png$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }
    static T Read<T>(string file) where T:class {
        Require(new FileInfo(file).Length<=2097152,"Oversized local artwork file.");
        return JsonSerializer.Deserialize<T>(File.ReadAllBytes(file))??throw new InvalidDataException("Invalid local artwork.");
    }
    // Both rear halves share one mirrored UV region. Keep the gold side
    // stripes and shade the lettering area from the adjacent black fabric.
    internal static void OrtonTrunks(byte[] rgba){
        for(int x=48;x<64;x++)
            for(int y=3;y<=12;y++)
                for(int channel=0;channel<3;channel++){
                    int p=4*x+channel;
                    rgba[p+256*y]=(byte)((rgba[p+256*2]*(13-y)+rgba[p+256*13]*(y-2))/11);
                }
    }
    internal static Dictionary<string,byte[]> Build(string folder,string? source=null,string? rom=null){
        var result=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        var path=Path.Combine(source??SavedRoster.Folder,"CommunityLooks.json");
        if(!File.Exists(path))return result;
        var art=Read<Dictionary<int,Dictionary<int,byte[]>>>(path);
        void Add(string key,int slot,int width,int height,byte[] rgba){
            var file=Path.Combine(folder,slot.ToString("00"),Project64Export.Title+"#"+key+"_ciByRGBA.png");
            result.Add(file,Png.Encode(new Surface("Preview 6",width,height,rgba)));
        }
        foreach(var (key,s,n) in Panels){
            if(!art.TryGetValue(s,out var parts)||!parts.TryGetValue(n,out var bytes)||bytes?.Length!=2560)
                throw new InvalidDataException($"Missing Preview 6 artwork for recipe {s}, panel {n}.");
            int width=n is 1 or 2 or 3 or 8 or 15 or 22 or 23 or 24 ? 64:32;
            var rgba=new byte[8192];
            for(int i=0;i<2048;i++){
                int p=bytes[512+i]*2,c=(bytes[p]<<8)|bytes[p+1];
                for(int j=0;j<3;j++)rgba[i*4+j]=(byte)((c>>(11-5*j)&31)*255/31);
                rgba[i*4+3]=(byte)((c&1)*255);
            }
            if(s==12 && n==1) OrtonTrunks(rgba);
            Add(key,s>=15?7:s,width,2048/width,rgba);
        }
        if(rom!=null)new BacklashRom(rom,null).BareTorso(Add);
        var local=Path.Combine(source??SavedRoster.Folder,"P6NativePanels.json");
        if(!File.Exists(local))return result;
        var native=Read<Dictionary<string,byte[]>>(local);
        foreach(var (key,slot,w,h) in Native){
            if(!native.TryGetValue(key,out var pixels)||pixels?.Length!=w*h*4)throw new InvalidDataException("Invalid Preview 6 calibration.");
            if(slot==8){
                // Narrow under the lip, widen over the chin and taper at the seam.
                int[] half=[1,1,1,2,2,2,2,2,2,2,1,1];
                for(int y=51;y<63;y++)for(int x=16-half[y-51];x<16+half[y-51];x++){
                    int p=4*(w*y+x);
                    byte v=(byte)(pixels[p]/11+(x is 14 or 17?14:0));
                    pixels[p]=pixels[p+1]=pixels[p+2]=v;
                }
            }else if(key==Native[^1].Key){
                // The entrance coat selects a separate face with eyewear.
                Add("FADED02C#2#1#648ABD47",slot,w,h,pixels);
                continue;
            }else{
                for(int i=0;i<pixels.Length;i+=4){
                    int red=pixels[i],green=pixels[i+1],blue=pixels[i+2];
                    if(Array.FindIndex(Native,x=>x.Key==key)>=6 && red<=blue+6)continue;
                    if(key==Native[3].Key && i/128>42)continue;
                    if(key==Native[4].Key && i/128<29)continue;
                    byte v=(byte)Math.Min(52,(red+green+blue)/5);
                    pixels[i]=pixels[i+1]=v;pixels[i+2]=(byte)(v+2);
                }
            }
            Add(key,slot,w,h,pixels);
        }
        return result;
    }
}
public sealed partial class BacklashRom {
    // Use the bare body from the same recipe as the HD renderer. The native
    // Preview 6 selector adds a separate chest-hair layer to this preset.
    internal void BareTorso(Action<string,int,int,int,byte[]> add){
        var r=Source.Value.Recipes[8];
        byte[] At(int offset)=>Part(r.PartIds[r.Fields.Single(x=>x[0]==offset)[1]]);
        int group=r.Flags.Single(f=>f[0]==597)[1];
        foreach(var (panel,key) in new[]{
            (23,"8F7F90EE#2#1#504FF8D6"),(12,"1D080D0A#2#1#504FF8D6"),
            (3,"83E50957#2#1#504FF8D6"),(24,"1589A41D#2#1#504FF8D6"),(2,"7C3E689A#2#1#504FF8D6")
        }){
            var tex=At(panel*8+2);var pal=At(panel*8+4);
            var dst=new byte[8192];
            for(int i=0;i<2048;i++){
                int ix=tex[2]==1?tex[i+8]:(tex[8+i/2]>>(i%2==0?4:0))&15;
                if(ix<16 && pal.Length>=32*(group+1))ix+=group*16;
                int c=U(pal,ix*2);
                for(int j=0;j<3;j++)dst[i*4+j]=(byte)((c>>(11-5*j)&31)*255/31);
                dst[i*4+3]=(byte)((c&1)*255);
            }
            add(key,8,tex[0]+1,tex[1]+1,dst);
        }
    }
}
