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

    static void CheckHands(Scene scene, Surface a, Surface b)
    {
        Check(SmoothModel.GripClearance(9,4,20)==0 && SmoothModel.GripClearance(17,5,20)==0 &&
            SmoothModel.GripClearance(9,12,20)>1.7f && SmoothModel.GripClearance(9,30,30)<=1.9f &&
            SmoothModel.GripClearance(9,10,20)==-SmoothModel.GripClearance(17,10,20),"mirrored palm clearance and fixed wrist");
        var points=new List<Vertex>(scene.Vertices);
        var faces=new List<Triangle>(scene.Triangles);
        foreach(int sign in new[]{1,-1}){
            int hand=sign==1?7:13;
            int first=points.Count;
            foreach(var (reach,height,z) in new[]{(.56f,-.21f,.36f),(.95f,.06f,.18f),(1f,.07f,0f),(.93f,.04f,-.15f),(.8f,.01f,-.28f)})
                points.Add(new(new(sign*(3+reach),2+height,z),Vector3.UnitZ,Vector2.Zero,Vector4.One,[new(hand,1)]));
            points.Add(points[first] with{UV=Vector2.One});
            faces.Add(new(first,first+1,first+2,0,2));
            faces.Add(new(first+3,first+4,first+5,1,3));
        }
        var input=scene with{Vertices=points.ToArray(),Triangles=faces.ToArray()};
        var hd=SmoothModel.Encode(Unm.Model(input,[a,b],90),0);
        using var doc=JsonDocument.Parse(hd["hd.json"]);
        var m=doc.RootElement;
        var pack=hd["hd.bin"];
        int pos=m.GetProperty("ha_off").GetInt32();
        foreach(int bone in new[]{9,17}){
            var row=m.GetProperty("bones")[bone];
            int count=m.GetProperty(bone==9?"hand_r_n":"hand_l_n").GetInt32();
            Check(count==6 && row[3].GetInt32()==6 && row[5].GetInt32()==0,"independent hand pose stream");
            int mask=0;
            for(int i=0;i<count;i++){
                var record=pack.AsSpan(pos+20*i,20);
                Check(BinaryPrimitives.ReadInt32BigEndian(record)==i && record[16]<5 &&
                    record.Slice(4,6).IndexOfAnyExcept((byte)0)>=0 && record.Slice(10,6).IndexOfAnyExcept((byte)0)<0,
                    "hand point and closed/open offsets");
                mask|=1<<record[16];
            }
            Check(mask==31 && pack.AsSpan(pos+4,16).SequenceEqual(pack.AsSpan(pos+104,16)),"five digits and shared thumb seam");
            pos+=20*count;
        }
    }

    static void CheckShoulder(Scene scene,Surface a,Surface b)
    {
        // Distinct UV islands in two materials, with fractional disagreement
        // in the source coordinates and weight tables at a shared shoulder.
        var left=scene.Vertices[1] with{
            Position=new Vector3(1.16f,2.18f,0),Weights=[new(5,.72f),new(2,.28f)],UV=new(.25f,.2f)
        };
        var right=left with{Position=new(-1.16f,2.18f,0),Weights=[new(11,.72f),new(2,.28f)]};
        var seam=left with{Position=left.Position+new Vector3(.0001f,0,0),UV=new(.9f,.8f),Weights=[new(2,1)]};
        var part=scene with{Vertices=[scene.Vertices[0],left,right,seam],
            Triangles=[new(0,1,2,0,0),new(2,3,0,1,1)]};
        var hd=SmoothModel.Encode(Unm.Model(part,[a,b],90),0);
        using var doc=JsonDocument.Parse(hd["hd.json"]);
        var root=doc.RootElement;
        var helpers=root.GetProperty("helpers");
        Check(helpers.GetArrayLength()==6 && helpers[0].GetProperty("driver").GetInt32()==12 &&
            helpers[1].GetProperty("driver").GetInt32()==19 && helpers[5].GetProperty("base").GetInt32()==23,
            "swing and twist helpers");
        var bones=root.GetProperty("bones");
        Check(bones[1][3].GetInt32()==6 && bones.EnumerateArray().Count(x=>x[3].GetInt32()>0)==1,
            "single draw origin");
        var data=hd["hd.bin"];
        int vtx=root.GetProperty("vtx_off").GetInt32(),bl=root.GetProperty("bl_off").GetInt32();
        Check(data.AsSpan(vtx+16,6).SequenceEqual(data.AsSpan(vtx+64,6)) &&
            !data.AsSpan(vtx+24,4).SequenceEqual(data.AsSpan(vtx+72,4)),"coincident surface with distinct UVs");
        var weights=new Dictionary<int,byte[]>();bool leftUsed=false,rightUsed=false;
        for(int i=0;i<bones[1][5].GetInt32();i++){
            int p=bl+28*i;
            int idx=BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(p));
            weights.Add(idx,data.AsSpan(p+4,24).ToArray());
            float a0=BinaryPrimitives.ReadSingleBigEndian(data.AsSpan(p+20));
            float a1=BinaryPrimitives.ReadSingleBigEndian(data.AsSpan(p+24));
            Check(a0>0 && a1>=0 && a0+a1<=1.00001f,"finite shoulder weights");
            for(int j=0;j<3;j++){
                int bone=data[p+16+j];
                leftUsed|=bone is 20 or 22 or 24;rightUsed|=bone is 21 or 23 or 25;
            }
        }
        Check(leftUsed && rightUsed && weights[1].SequenceEqual(weights[4]),"identical deformation across UV seams");

        // Two nearby points along the front of the shoulder jump from
        // mostly clavicle to mostly upper arm in the source. Measure the
        // effective swing after packing, including the half-swing helper.
        int clavicle=scene.Joints.Length;
        var edge=scene with{
            Joints=[..scene.Joints,new("l_sakotsu",2,scene.Joints[2].Bind,scene.Joints[2].InverseBind)],
            Vertices=[scene.Vertices[0],
                left with{Position=new(1.07f,2.10f,-.35f),Weights=[new(5,.18f),new(clavicle,.82f)]},
                left with{Position=new(1.16f,2.10f,-.35f),Weights=[new(5,.91f),new(clavicle,.09f)]}],
            Triangles=[new(0,1,2,0,0),new(2,1,0,1,1)]};
        var smooth=SmoothModel.Encode(Unm.Model(edge,[a,b],90),0);
        using var eDoc=JsonDocument.Parse(smooth["hd.json"]);
        var eInfo=eDoc.RootElement;
        var eData=smooth["hd.bin"];
        var swing=new float[3];
        for(int i=0;i<eInfo.GetProperty("bones")[1][5].GetInt32();i++){
            int p=eInfo.GetProperty("bl_off").GetInt32()+28*i;
            int idx=BinaryPrimitives.ReadInt32BigEndian(eData.AsSpan(p));
            if(idx is not (1 or 2))continue;
            float w0=BinaryPrimitives.ReadSingleBigEndian(eData.AsSpan(p+20));
            float w1=BinaryPrimitives.ReadSingleBigEndian(eData.AsSpan(p+24));
            for(int j=0;j<3;j++){
                float amount=eData[p+16+j] switch{12 or 22 or 24=>1,20=>.5f,_=>0};
                swing[idx]+=amount*(j==0?w0:j==1?w1:1-w0-w1);
            }
        }
        Check(swing[1]>.2f && swing[2]<.85f && swing[2]-swing[1] is >.10f and <.34f,"gradual deltoid swing");
    }

    static void CheckMoves()
    {
        var stock=Enumerable.Range(0,216).Select(i=>(byte)(i*11+23)).ToArray();
        var logic=CpuLogic.FromValues(5,2,2,262,3,3,156,4,2,1,4,1,2);
        var packed=logic.Apply(stock,false);
        Check(CpuLogic.Read(packed)==logic && CpuLogic.Read(CpuLogic.Hogan.Apply(stock,true))==CpuLogic.Hogan,
            "native CPU round trip");
        for(int bit=0;bit<216*8;bit++){
            if(bit>=184*8+92 && bit<184*8+149)continue;
            Check(((packed[bit/8]^stock[bit/8])&(128>>(bit&7)))==0,"unrelated ability bit");
        }
        Reject(()=>CpuLogic.FromValues(6,0,1,70,1,0,0,2,1,1,1,1,0));
        Reject(()=>CpuLogic.FromValues(0,0,1,511,1,0,0,2,1,1,1,1,0));
        var cpu=CpuLogic.Read(CpuLogic.HoganWhip.Apply(stock,true));
        Check(cpu==CpuLogic.HoganWhip && cpu.FirstChoice==94 && cpu.LateGround==3 && cpu.SecondChoice==0,
            "CPU rebound preference with late pickups");
        Reject(()=>CpuLogic.Hogan.Apply(new byte[215],false));
        Check(HoganChain.Expand([0,0,0,6,3,65,66,0xee,0xf1],6).AsSpan().SequenceEqual("ABABAB"u8),
            "Rev 1 overlapping copy");
        Reject(()=>HoganChain.Expand([0,0,0,3,0,0xee],3));
        Reject(()=>HoganChain.Expand([0,0,0,4],5));
        Check(!HoganChain.IsFile("../moves/boot.bin") && !HoganChain.IsFile("moves/injected.bin") &&
            HoganChain.IsFile("moves/movex.json"),"move file scope");
        var linked=HoganChain.Link(new(Unm.HoganBase,Unm.HoganMoves(),Unm.MoveReport(),Unm.HoganOverrideCount));
        using var doc=JsonDocument.Parse(linked.Moves!);
        var slots=doc.RootElement.GetProperty("slots");
        var records=doc.RootElement.GetProperty("records");
        int Field(string slot,string offset)=>records.GetProperty(slot).GetProperty(offset).GetInt32();
        Check(slots[70][0].GetString()=="own:boot" && slots[72][0].GetString()=="own:boot" &&
            slots[94][0].GetInt32()==3510 && slots[94][1].GetInt32()==1 &&
            slots[65][0].GetString()=="own:turn" && slots[66][0].GetString()=="own:leg" &&
            slots[67][0].GetString()=="own:step" && slots[68][0].GetString()=="own:cup" &&
            Field("70","5")==65 && Field("72","5")==65 && Field("65","5")==67 &&
            Field("67","5")==68 && Field("68","5")==66 && Field("66","5")==0,
            "finite paired front SPECIAL chain");
        Check(Field("70","6")==5 && Field("72","6")==5 && Field("65","6")==0 &&
            Field("67","6")==0 && Field("68","6")==0 && Field("66","6")==40 &&
            Field("66","8")==-12 && Field("66","18")==5 && Field("66","19")==2 && Field("66","26")==1 &&
            slots[188][0].GetInt32()==5690 && slots[209][0].GetInt32()==7980 && slots[155][0].ValueKind==JsonValueKind.Null,
            "S damage and independent normal attacks");
    }

    static void CheckStockMotion()
    {
        static byte[] Clip(int frames,byte id){
            byte[] data=new byte[StockMotion.Size(frames)];
            BinaryPrimitives.WriteUInt16BigEndian(data,0x0400);
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(2),(ushort)frames);
            for(int t=0;t<=frames;t+=2){
                int pos=4+t/2*98;
                data[pos]=0x80;
                data[pos+1]=id;
                data.AsSpan(pos+8,90).Fill((byte)t);
            }
            return data;
        }
        byte[] sample=Clip(12,1);
        Check(StockMotion.Select(sample).AsSpan().SequenceEqual(sample),"even endpoint retained");
        var slice=StockMotion.Select(sample,[4,12],_=>new Vector3(-12,5,-2),turn:-224,end:38);
        Check(StockMotion.Frames(slice)==3 && slice.Length==200 &&
            BinaryPrimitives.ReadUInt16BigEndian(slice)==0x9bc8 &&
            BinaryPrimitives.ReadUInt32BigEndian(slice.AsSpan(8))==(0x40cu|(5u<<11)|(514u<<22)) &&
            slice.AsSpan(12,90).SequenceEqual(sample.AsSpan(208,90)) && slice[110]==12 &&
            sample[8]==0,"stock joint bytes, pivot and transition");
        Reject(()=>StockMotion.Select(sample,[13]));
        Reject(()=>StockMotion.Select(sample,[3]));
        Reject(()=>StockMotion.Select(sample,[],turn:-6));
        Reject(()=>StockMotion.Select(sample,turn:-6));
        Reject(()=>StockMotion.Select(sample[..^1]));
        Reject(()=>StockMotion.Select(sample,offset:_=>new(0,0,-512)));
        Reject(()=>StockMotion.Join(Clip(129,1),Clip(129,2)));
        Reject(()=>StockMotion.Travel((0,0,0,0),(0,1,1,1)));
        var input=new Dictionary<string,byte[]>{
            ["boot"]=Clip(45,1),["fall"]=Clip(56,2),["turn"]=Clip(12,3),["step"]=Clip(15,4),
            ["cup"]=Clip(99,5),["down"]=Clip(45,6),["run"]=Clip(26,9),["leg"]=Clip(61,7),["hit"]=Clip(19,8)};
        var desc=input.Keys.ToDictionary(k=>k,_=>new byte[36]);
        BinaryPrimitives.WriteUInt16BigEndian(input["hit"],0x53ff);
        desc["hit"][20]=1;
        desc["leg"][3]=23;desc["leg"][4]=25;desc["leg"][22]=24;
        var files=HoganChain.Assemble(input,desc);
        byte[] Part(string key)=>files["moves/"+key+".bin"];
        bool At(string key,int time,byte source,byte frame){
            int pos=4+time/2*98;
            return Part(key)[pos+1]==source && Part(key)[pos+8]==frame;
        }
        Check(files.Count==10 && files.Keys.All(HoganChain.IsFile) &&
            StockMotion.Frames(Part("step"))==57 && At("step",14,4,14) && At("step",16,4,2) &&
            StockMotion.Frames(Part("cup"))==79 && At("cup",14,5,14) && At("cup",16,5,50) &&
            At("cup",24,5,58) && At("cup",40,5,58) && At("cup",56,5,76) &&
            StockMotion.Frames(Part("rest"))==79 && At("rest",78,6,34),"one ear cup with downed opponent");
        Check(At("leg",8,9,8) && At("leg",10,7,0) && At("leg",34,7,24) && At("leg",70,7,60) &&
            At("hit",32,6,32) && At("hit",34,8,0) && At("hit",52,8,18) && At("hit",70,6,16) &&
            BinaryPrimitives.ReadUInt16BigEndian(Part("hit"))==0x9800,"contact and full recovery");
        using var index=JsonDocument.Parse(files[HoganChain.Index]);
        var moves=index.RootElement.GetProperty("moves");
        var cupEvents=Convert.FromHexString(moves.GetProperty("cup").GetProperty("records")[0].GetString()!);
        Check(cupEvents.AsSpan(28).SequenceEqual(new byte[]{1,0xb0,10,0xb5,60,0xb1,72,0xb0}) &&
            desc["cup"][31]==0,"ear cup opens before rise, holds through listen and resets before stride");
        var leg=moves.GetProperty("leg");
        var events=Convert.FromHexString(leg.GetProperty("records")[0].GetString()!);
        Check(events[3]==33 && events[4]==35 && events[22]==34 && desc["leg"][3]==23,"running strike timing");
        Check(leg.GetProperty("on").GetInt32()==8160 && leg.GetProperty("anims")[1].GetString()=="hit.bin" &&
            Convert.FromHexString(leg.GetProperty("records")[1].GetString()!)[20]==35 && desc["hit"][20]==1 &&
            moves.GetProperty("cup").GetProperty("anims")[1].GetString()=="rest.bin","paired reaction timing");
    }

    static void CheckLighting(){
        byte[] samples=[198,140,110,190,255,255,255,255,5,4,3,255,200,130,100,0];
        var lit=RingLighting.Grade(samples,65);
        var patch=Enumerable.Repeat(new byte[]{175,115,85,255},25).SelectMany(p=>p).ToArray();
        new byte[]{205,145,115,255,255,0,0,255,205,145,115,128}.CopyTo(patch,48);
        var matte=RingLighting.Grade(patch,65,5,false);
        var gloss=RingLighting.Grade(patch,65,5);
        Check(gloss[49]>matte[49] && gloss[49]<=matte[49]+11 && gloss.Take(48).SequenceEqual(matte.Take(48)) &&
            gloss.Skip(51).SequenceEqual(matte.Skip(51)),"skin peaks only, preserve flat tones, gear and alpha");
        Check(SavedRoster.Default().SkinSheen && !SavedRoster.Parse((SavedRoster.Default() with{SkinSheen=false}).Json()).SkinSheen,"sheen default and opt-out");
        Check(lit[0]<198 && lit[1]<140 && lit[2]<110 && lit.AsSpan(3).SequenceEqual(samples.AsSpan(3)),"adjust skin, preserve alpha and endpoints");
        Check(samples[0]==198 && RingLighting.Grade(samples,0).SequenceEqual(samples),"off and source intact");
        Vertex V(Vector3 p)=>new(p,Vector3.UnitY,Vector2.Zero,Vector4.One,[]);
        var verts=new[]{V(Vector3.Zero),V(Vector3.Zero),V(new(1,1,0)),V(new(0,1,1)),V(new(-1,1,0))};
        Scene test=new("fold",[],[],verts,[new(0,2,3,0,0),new(1,3,4,1,0)]);
        var keys=verts.Select(v=>v.Position).Distinct().ToDictionary(x=>x);
        var shades=RingLighting.Shades(test,keys,65);
        Check(shades.Count==4 && shades[Vector3.Zero]<shades[verts[2].Position] && shades.Values.All(v=>(v&255)==255),"common fold shade across split vertices");
    }

    public static void Run()
    {
        CheckStockMotion();
        var (scene,a,b)=Sample();
        CheckShoulder(scene,a,b);
        CheckHands(scene,a,b);
        CheckMoves();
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
        var raw=SmoothModel.Encode(data,3,lighting:0);
        var hd=SmoothModel.Encode(data,3);
        Check(SavedRoster.Default().Lighting==65 && SavedRoster.Parse((SavedRoster.Default() with{Lighting=0}).Json()).Lighting==0,"saved list lighting defaults and explicit off");
        Check(hd["hd.json"].SequenceEqual(raw["hd.json"]) && hd["hd.bin"].Length==raw["hd.bin"].Length,"lighting preserves rig and buffer sizes");
        Check(raw["hd.bin"].AsSpan().IndexOf(Convert.FromHexString("FCFFFFFFFFFCF279"))>=0 &&
              hd["hd.bin"].AsSpan().IndexOf(Convert.FromHexString("FC127E24FFFFF3F9"))>=0,"lighting combiner opt-out");

        CheckLighting();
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
            [3]=270,[25]=320,[30]=16250,[55]=790,[70]=2000,[72]=2000,[81]=2730,[83]=2730,[94]=3390,
            [188]=5690,[190]=6090,[192]=6880,[194]=7260,[196]=6880,[198]=6880,[205]=5690,
            [209]=7980,[211]=8160,[212]=8160,[213]=8670,[214]=9120,
            [224]=13020,[226]=9510,[227]=15180,[228]=9870,[229]=10740,[230]=15430,[235]=10000
        };
        Check(slots.GetArrayLength()==292 && Unm.HoganOverrideCount==129 &&
            slots.EnumerateArray().Count(r=>r[0].ValueKind!=JsonValueKind.Null)==129,"Hogan selection count");
        Check(Unm.HoganBase=="jim_ross","Brisco and Patterson shared record");
        Reject(()=>Unm.Metadata(Package.Hollywood,"Hogan","Hogan","kane",["hog.w13w"]));
        for (int i=0;i<292;i++)
        {
            var row = slots[i];
            Check(row.GetArrayLength()==4 && row[1].GetInt32()==(i is 70 or 72 or 81 or 83?1:0) &&
                row[2].GetInt32()==0 &&
                row[3].GetInt32()==(i is 3 or 30 or 55 or 70 or 188 or 192 or 196 or 198 or 205 or 209 or 211 or 227?1:0)
                && (!expected.TryGetValue(i,out int move) || row[0].GetInt32()==move),"move slot "+i);
        }
        Check(slots[0][0].ValueKind==JsonValueKind.Null && slots[279][0].ValueKind==JsonValueKind.Null,
            "Unchanged engine slots");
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
