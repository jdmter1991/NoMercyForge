using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;

namespace Forge.Core;

/// <summary>In-memory codec checks. Uses no game, disc, local files or external programs.</summary>
public static class UnmTests
{
    static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidDataException("UNM self-test failed at " + detail);
    }

    static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("UNM self-test accepted invalid input.");
    }

    static (Scene Scene,Surface A,Surface B) Sample()
    {
        static Joint J(string name, int parent, float x, float y)
            => new(name, parent, Matrix4x4.CreateTranslation(x, y, 0), Matrix4x4.CreateTranslation(-x, -y, 0));
        Joint[] joints = [
            J("root",-1,0,0), J("koshi",0,0,1), J("mune",1,0,2), J("kubi",2,0,3), J("atama",3,0,4),
            J("l_ninoude",2,1,2), J("l_kote",5,2,2), J("l_te",6,3,2),
            J("l_momo",0,1,0), J("l_sune",8,1,-2), J("l_ashi",9,1,-4),
            J("r_ninoude",2,-1,2), J("r_kote",11,-2,2), J("r_te",12,-3,2),
            J("r_momo",0,-1,0), J("r_sune",14,-1,-2), J("r_ashi",15,-1,-4), J("hair",4,0,5)
        ];
        Vertex[] vertices = [
            new(new(1,-5,0),Vector3.UnitZ,new(-1,0),Vector4.One,[new(10,1)]),
            new(new(2,2,0),Vector3.UnitZ,new(2,0),Vector4.One,[new(5,.2f),new(5,.2f),new(6,.3f),new(7,.2f),new(2,.1f)]),
            new(new(-3,2,0),Vector3.UnitZ,new(0,1),Vector4.One,[new(13,1)])
        ];
        var scene = new Scene("rig", joints, ["a", "b"], vertices, [new(0,1,2,0,0), new(2,1,0,1,1)]);
        Surface a = new("a",2,1,[255,0,0,255,0,255,0,255]);
        Surface b = new("b",2,1,[255,0,0,255,0,0,0,0]);
        return (scene,a,b);
    }

    public static (byte[] Body,byte[] Entrance) SampleOutfit(){
        var (scene,a,b)=Sample();
        var coat=scene with{Triangles=[..scene.Triangles,new Triangle(1,2,0,1,2)]};
        return (Unm.Model(scene,[a,b],90),Unm.Model(coat,[a,b],90));
    }

    public static void Run()
    {
        var (scene,a,b)=Sample();
        var joints=scene.Joints;
        var vertices=scene.Vertices;
        var fit = Unm.Measure(scene,90);
        Check(fit.Scale == 18 && fit.Mapped == 17 && fit.Inherited == 1 && fit.Reduced == 1 &&
              Math.Abs(fit.MaxDroppedWeight-.1f)<1e-5f && fit.MaxBindError < 1e-5f, "bind and weights");
        var data = Unm.Model(scene,[a,b],90);
        var read = Weighted.Read(data,new("","","","",0,data.Length,"rig","",""));
        var wav=new byte[44+4*480];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(20),0x20001);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24),48000);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(32),0x100004);
        var native=new Dictionary<string,byte[]>();
        NativeMedia.Theme(wav,native,default);
        var meta=native["theme.meta"];
        Check(meta.Length==216 && native["theme.bin"].Length==54 && native["theme.bin"].All(b=>b==0) &&
            BinaryPrimitives.ReadInt32BigEndian(meta.AsSpan(4))==54 &&
            BinaryPrimitives.ReadInt32BigEndian(meta.AsSpan(164))==96 && meta[209]==1,"native theme framing and loop");
        Reject(()=>NativeMedia.Theme(new byte[64],native,default));
        var hd=SmoothModel.Encode(data,3);
        using var info=JsonDocument.Parse(hd["hd.json"]);
        var hdRoot=info.RootElement;
        Check(hdRoot.GetProperty("joints").GetArrayLength()==15 &&
            hdRoot.GetProperty("bones").GetArrayLength()==28,"HD skeleton dimensions");
        var carrier=hd["model/smooth.bin"];
        Check(carrier.Length==0x270 && BinaryPrimitives.ReadUInt32BigEndian(carrier.AsSpan(0x264))==0xe3000000 &&
            BinaryPrimitives.ReadUInt32BigEndian(carrier.AsSpan(0x268))==0x574d324b,"HD slot");
        Check(hd["pictures.pak"].AsSpan(0,4).SequenceEqual("NMT1"u8),"HD texture pack");
        int desc=hdRoot.GetProperty("desc_off").GetInt32();
        Check(hdRoot.GetProperty("desc_bytes").GetInt32()==32 &&
            BinaryPrimitives.ReadInt32BigEndian(hd["hd.bin"].AsSpan(desc+12))==1 &&
            BinaryPrimitives.ReadInt32BigEndian(hd["hd.bin"].AsSpan(desc+28))==1,"HD passes retain all triangles");
        using var carrierJson=JsonDocument.Parse(hd["model/model.json"]);
        var hdSlots=carrierJson.RootElement.GetProperty("costumes");
        Check(hdSlots.GetArrayLength()==4 && hdSlots[0].GetProperty("fields").GetArrayLength()==20 &&
            hdSlots[0].GetProperty("keep").GetArrayLength()==17,"HD carrier hand references");
        var outfit=SampleOutfit();
        var layers=SmoothModel.Layers(outfit.Body,outfit.Entrance);
        Check(layers.Length==1 && layers[0].Faces==1 &&
            Weighted.Read(layers[0].Mesh,read.Source).Scene.Triangles.Single().Material==1,"only the entrance accessory survives");
        Check(SmoothModel.Layers(outfit.Body,null).Length==0,"unmapped outfit stays bare");
        Reject(()=>SmoothModel.Layers(outfit.Entrance,outfit.Body));
        var withLayer=SmoothModel.Encode(data,3,new Dictionary<int,uint>{{layers[0].Bone,0x1f010010}});
        var command=Convert.FromHexString("640001021F010010");
        Check(withLayer["hd.bin"].AsSpan().IndexOf(command)>=0 && hd["hd.bin"].AsSpan().IndexOf(command)<0,"per-outfit HD attachment");
        var result = read.Scene;
        Check(read.Textures.Count==2 && result.Vertices.Length==6 && result.Triangles.Length==2 &&
              result.Triangles[1].Material==1, "material split");
        Check(result.Joints[7].Name=="Bip L Hand" && result.Joints[13].Name=="Bip R Hand" &&
              result.Joints[7].Bind.Translation==new Vector3(54,36,0) &&
              result.Joints[17].Parent==4, "target joint mapping");
        var blended = result.Vertices.First(v=>v.Weights.Length==3);
        Check(blended.Weights[0].Bone==5 && Math.Abs(blended.Weights[0].Weight-4f/9)<1e-5f, "top three");
        Reject(()=>Unm.Model(scene,[a],90));
        Reject(()=>Unm.Measure(scene with { Joints = [..joints, joints[0]] }));
        Reject(()=>Weighted.Read([..data,0],read.Source));

        var ci = Unm.Portrait(b);
        Check(ci.Length==2080 && ci[0]==0 && ci[1]==0 && ci[2]==0xf8 && ci[3]==1 &&
              ci[32]==0x11 && ci[48]==0, "portrait palette and alpha");
        Reject(()=>Unm.Portrait(new("empty",1,1,[0,0,0,0])));
        Reject(()=>Unm.Metadata("a","One","One","b",["../a.w13w"]));
        using var moves = JsonDocument.Parse(Unm.HoganMoves()!);
        var slots = moves.RootElement.GetProperty("slots");
        Dictionary<int,int> expected = new()
        {
            [30]=16250, [94]=3390, [188]=5690, [192]=6880, [196]=6880,
            [209]=7980, [211]=8160, [212]=8160, [213]=8670, [214]=9120
        };
        Check(slots.GetArrayLength()==292, "move slot count");
        for (int i=0;i<292;i++)
        {
            var row = slots[i];
            Check(row.GetArrayLength()==4 && row.EnumerateArray().Skip(1).All(f=>f.GetInt32()==0) &&
                  (expected.TryGetValue(i,out int move) ? row[0].GetInt32()==move :
                   row[0].ValueKind==JsonValueKind.Null), "move slot " + i);
        }
        var finish = moves.RootElement.GetProperty("extra").EnumerateArray().Single();
        var record = finish.GetProperty("record");
        Check(finish.GetProperty("move").GetInt32()==7980 && finish.GetProperty("special").GetBoolean() &&
              finish.GetProperty("use").GetString()=="legdrop" && record.GetProperty("6").GetInt32()==40 &&
              record.GetProperty("7").GetInt32()==0 && record.GetProperty("8").GetInt32()==-15 &&
              record.GetProperty("18").GetInt32()==5 && record.GetProperty("19").GetInt32()==2, "SPECIAL Leg Drop");
        Check(Unm.MoveReport().Contains("Axe Bomber approximation"), "native move disclosure");

        // Test the IPU container and remux framing only. The payload is synthetic padding.
        byte[] ipu = new byte[16+1240+8];
        "ipum"u8.CopyTo(ipu);
        BinaryPrimitives.WriteInt32LittleEndian(ipu.AsSpan(4),ipu.Length-8);
        BinaryPrimitives.WriteUInt16LittleEndian(ipu.AsSpan(8),352);
        ipu[10]=240; ipu[12]=1; ipu[17]=0x43;
        ipu[^6]=1; ipu[^5]=0xb0; ipu[^2]=1; ipu[^1]=0xb1;
        foreach (byte flag in new byte[] { 0,0x60,0x80 })
        {
            ipu[16]=flag;
            var video = TitanTron.Convert(ipu);
            Check(BinaryPrimitives.ReadUInt32BigEndian(video)==0x1b3 &&
                  BinaryPrimitives.ReadUInt32BigEndian(video.AsSpan(video.Length-4))==0x1b7, "video framing");
        }
        Reject(()=>TitanTron.Convert(ipu[..^1]));
        ipu[16]=0xff;
        Reject(()=>TitanTron.Convert(ipu));
    }
}
