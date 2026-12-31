using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Forge.Core.Formats;
namespace Forge.Core;

public sealed partial class Catalog
{
    readonly Dictionary<string,(long Start,int Length)> editorPacks=new();
    readonly Dictionary<string,(long Start,int Length)> editorItems=new();
    internal Dictionary<int,byte[]> Editor(string group,string id){
        Require(Reviewed && group.Length==4 && group.StartsWith("ED",StringComparison.Ordinal),"Unsupported creation archive.");
        string key=group+"/"+id;
        if(!editorItems.ContainsKey(key)){
            string arc=char.IsDigit(group[2])?group:"EDIT";
            if(!editorPacks.TryGetValue(arc,out var pack))throw new InvalidDataException($"Missing {arc}.PAC");
            var b=Read(Source,pack.Start,16384);
            Require(b.AsSpan().StartsWith("DPAC"u8) && I32(b,12)==7 && I32(b,4) is >0 and <=14336,"Invalid creation directory.");
            int end=2048+I32(b,4);
            for(int p=2048;p<end;){
                Require(p+8<=end,"Invalid creation group.");
                var g=Label(b,p,4);int type=U16(b,p+4),block=U16(b,p+6);p+=8;
                bool numeric=(type&32768)!=0;int stop=p+4*(type&32767);
                Require(stop<=end && (numeric || type%2==0),"Invalid creation group size.");
                while(p<stop){
                    string code=numeric?U16(b,p).ToString("X4"):Label(b,p,4);
                    if(!numeric){block=U16(b,p+4);p+=4;}
                    int size=256*U16(b,p+2),pos=16384+2048*block;p+=4;
                    block+=(size+2047)/2048;
                    Require(pos<=pack.Length-size,"Invalid creation offset.");
                    if(size>0)editorItems[g+"/"+code]=(pack.Start+pos,size);
                }
            }
        }
        if(!editorItems.TryGetValue(key,out var item) || item.Length>8388608)throw new InvalidDataException("Unavailable creation part "+key);
        var data=Read(Source,item.Start,item.Length);
        return Members(data).ToDictionary(x=>x.Key,x=>data[x.Value]);
    }
}

public sealed record CustomFighter(int Slot,int SourceSlot,int Type,string Short,int Height,int Pounds,int Width,int Skin,
    string Face,string Hair,string Beard,string Shirt,string TopColor,string Shorts,string BottomColor,
    int[][] Moves,int[] Abilities,string Appearance,string PackedStats,string? Logo=null)
{
    public void Validate(ListPick row){
        Require(row.Key==$"CAW/{Slot:00}" && row.Disc is "SYM" or "OriginalSYM" or "Backlash" && row.Mode=="Add" && row.Looks==null &&
            Slot is >=1 and <=32 && SourceSlot is >=1 and <=32 && Type is >=1 and <=4 &&
            Height is >=0 and <=35 && Pounds is >=100 and <=599 && Width is >=75 and <=145 && Skin is >=45 and <=125 &&
            row.Name.Length<=20 && Short.Length is >=1 and <=10,"Invalid CAW profile.");
        Require(Moves is {Length:292} && Moves.All(x=>x is {Length:4} && x[0] is >=0 and <=17000 && x.Skip(1).All(y=>y is 0 or 1)) &&
            Abilities is {Length:55} && Abilities.All(x=>x is >=-32768 and <=32767),"Check CAW move slots and abilities.");
        Require(PackedStats is {Length:64} && PackedStats.All(char.IsAsciiHexDigit) && Shirt.Length==6 && Shorts.Length==6 && (Logo==null || Logo.Length==6),"Check CAW clothing or profile settings.");
        Require(TopColor.Length==6 && BottomColor.Length==6 && TopColor.All(char.IsAsciiHexDigit) && BottomColor.All(char.IsAsciiHexDigit),"Use six-digit RGB colours.");
    }
    public Asset Build(Catalog c,Catalog? pain=null){
        var model=c.Editor("EDMD","0000");
        var mesh=SymMesh.Decode(Expand(model[2]));
        var raw=Expand(model[9]);
        Require(raw.AsSpan().StartsWith("TIM2"u8) && U16(raw,36)==512 && U16(raw,38)==256 && raw.Length>=262208,"Unexpected SYM CAW base.");
        var pixels=new byte[512*256*4];
        for(int i=0;i<512*256;i++){
            int v=U16(raw,64+2*i);
            for(int k=0;k<3;k++)pixels[4*i+k]=(byte)(((v>>(k*5))&31)*255/31);
            pixels[4*i+3]=255;
        }
        void Layer(Dictionary<int,byte[]> pack,int member,int left,int top,string? color=null,int maxY=256){
            if(!pack.TryGetValue(member,out var m))return;
            var t=SymTexture.EditorLayer(Expand(m));
            var rgb=color==null?null:Convert.FromHexString(color);
            for(int y=0;y<t.Height && top+y<maxY;y++)for(int x=0;x<t.Width && left+x<512;x++){
                int a=(y*t.Width+x)*4,b=((top+y)*512+x+left)*4;
                int alpha=Math.Min(255,t.Rgba[a+3]*2);
                if(alpha==0)continue;
                double shade=.20+Math.Max(t.Rgba[a],Math.Max(t.Rgba[a+1],t.Rgba[a+2]))/154.0;
                for(int k=0;k<3;k++){
                    double src=rgb==null?t.Rgba[a+k]:Math.Min(255,rgb[k]*shade);
                    pixels[b+k]=(byte)((pixels[b+k]*(255-alpha)+src*alpha)/255);
                }
            }
        }
        var face=c.Editor("ED11",Face);
        Layer(face,2,160,0);Layer(face,4,352,128);Layer(face,8,480,244);Layer(face,14,448,236);
        if(Hair!="-")Layer(c.Editor("ED07",Hair),2,160,0);
        if(Beard!="-")Layer(c.Editor("ED09",Beard),2,160,0);
        if(Skin!=100)for(int i=0;i<pixels.Length;i+=4)for(int k=0;k<3;k++)
            pixels[i+k]=(byte)Math.Clamp(pixels[i+k]*Skin/100,0,255);
        var pants=c.Editor("ED"+Shorts[..2],Shorts[2..]);
        Layer(pants,1,0,0,BottomColor,SourceSlot==4 && Type==3?159:256);
        var shirt=c.Editor("ED"+Shirt[..2],Shirt[2..]);
        Layer(shirt,1,0,0,TopColor);
        Layer(shirt,6,160,128,TopColor,161);Layer(shirt,7,256,128,TopColor,161);
        Layer(c.Editor("ED08","0020"),2,160,0);
        if(Hair!="-")Layer(c.Editor("ED07",Hair),4,352,128);
        void Band(int x0,int x1,int y0,int y1,int r,int g,int b){
            for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
                int k=(y*512+x)*4;
                double f=.4+pixels[k]/300.0;
                pixels[k]=(byte)(r*f);pixels[k+1]=(byte)(g*f);pixels[k+2]=(byte)(b*f);
            }
        }
        if(SourceSlot is 1 or 4 && Type==1){
            Band(160,352,185,203,32,31,34);
            Band(160,352,231,247,25,24,27);
            if(c.Records?.ShirtPrint is { } print){
                for(int y=0;y<64;y++)for(int x=0;x<64;x++){
                    if(y is >=30 and <36)continue;
                    int v=print[y*64+x];
                    int r=(v>>11)*8,g=((v>>6)&31)*8,b=((v>>1)&31)*8;
                    if(g<74 && r<95)continue;
                    int k=((14+(y<30?y:y-10))*512+88+x)*4;
                    pixels[k]=(byte)r;pixels[k+1]=(byte)g;pixels[k+2]=(byte)b;
                }
            }
        }
        if(SourceSlot==1)Band(0,160,141,196,48,48,54);
        if(SourceSlot==2){
            for(int y=0;y<81;y++)for(int x=0;x<160;x++){
                if(Math.Abs(x-120)<10 || y<13 && Math.Abs(x-120)<18)continue;
                int k=(y*512+x)*4;
                if(pixels[k+1]<110)Band(x,x+1,y,y+1,36,37,42);
            }
            Band(160,352,128,165,36,37,42);
            Band(160,384,0,12,126,37,22);
        }
        if(SourceSlot==4 && Type==3){
            for(int y=87;y<159;y++)for(int x=0;x<160;x++){
                int k=(y*512+x)*4;
                for(int ch=0;ch<3;ch++)pixels[k+ch]=(byte)(pixels[k+ch]*(x%15<6?.54:1)*(y%15<6?.54:1)+(x%15==9||y%15==9?45:0));
            }
        }
        var shoes=c.Editor("ED81",SourceSlot==1?"0000":"0020");
        Layer(shoes,1,0,0,"17171B");
        Layer(shoes,17,416,192,"17171B");Layer(shoes,18,432,192,"17171B");

        if(Logo!=null){
            Require(pain!=null && pain.Hctp,"Choose the HCTP disc for this emblem.");
            Layer(pain!.Editor("ED"+Logo[..2],Logo[2..]),0,88,22);
        }
        var vertices=mesh.Vertices.Select(v=>{
            var p=v.Position;
            float w=Width/100f;
            float blend=Math.Clamp((7.5f-p.Y)/1.5f,0,1);
            float abdomen=Math.Clamp(1-Math.Abs(p.Y-1.6f)/3,0,1);
            if(SourceSlot is 2 or 3)w+=abdomen*(SourceSlot==2?.4f:.14f);
            p.X+=Math.Clamp(p.X,-2,2)*(w-1)*blend;
            p.Z*=1+(w-1)*blend;
            return v with{Position=p};
        }).ToArray();
        mesh=mesh with{Vertices=vertices};
        var entry=new Entry($"CAW/{Slot:00}","EDIT","EDMD","0000",0,raw.Length,Short,"Wrestler","Custom");
        return new(entry,2,mesh,[new Surface(mesh.TextureNames[0],512,256,pixels)]);
    }
    internal Package Export(ListPick row,Catalog c,Catalog? pain)=>
        SharedStyle.WithSignature(this,row.Name).ExportPrepared(row,c,pain);
    private Package ExportPrepared(ListPick row,Catalog c,Catalog? pain){
        Validate(row);
        var a=Build(c,pain);
        string id=$"backlash_{Slot:00}",donor="the_rock";
        float legs=Unm.Measure(a.Scene).PelvisToSole;
        float crown=a.Scene.Vertices.Max(v=>v.Position.Y)-a.Scene.Joints.First(j=>j.Name=="root").Bind.Translation.Y;
        var size=new BodySize(4096,0,Height,false,(60+Height)*2.34f/Math.Clamp((legs+crown)/legs,1.98f,2.1f),87*Unm.NativeScale(Height));
        var binary=size.Encode(a);Weighted.Read(binary,a.Source);
        var photo=Portraits.Render(a,512);
        var meta=JsonNode.Parse(Unm.Metadata(id,row.Name,Short,donor,["caw_0000.w13w"]))!.AsObject();
        var packed=c.Records?.Get(donor)??throw new InvalidDataException("A verified USA Rev 1 ROM is required for CAW CPU and ability records.");
        Convert.FromHexString(PackedStats).CopyTo(packed,184);
        CpuLogic.Read(packed);
        meta["moveset"]=Convert.ToHexString(SharedStyle.Entrance(row.Name,packed));
        meta["weight"]=Pounds-100;meta["height"]=Height;meta["group"]="Backlash CAWs";
        meta["source"]=new JsonObject{["game"]="Backlash CAWs",["code"]=Slot.ToString("00")};
        return new Package(id,donor,null,new(){
            ["wrestler.json"]=JsonSerializer.SerializeToUtf8Bytes(meta),
            ["caw_0000.w13w"]=binary,["photo.bin"]=Unm.Portrait(photo),["photo.png"]=Png.Encode(photo),
            ["moves.json"]=JsonSerializer.SerializeToUtf8Bytes(new{slots=Moves,abilities=Abilities})
        }){SourceCategory="Backlash CAWs"};
    }
}
