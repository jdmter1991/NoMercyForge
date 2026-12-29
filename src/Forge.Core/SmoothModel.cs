using System.Numerics;
using System.Buffers.Binary;
using System.Text.Json;
namespace Forge.Core;

internal static partial class SmoothModel
{
    sealed class Block : MemoryStream
    {
        public int At => checked((int)Length);
        public void U(uint n) { Span<byte> b=stackalloc byte[4]; BinaryPrimitives.WriteUInt32BigEndian(b,n); Write(b); }
        public void I(int n)=>U((uint)n);
        public void F(float x)=>I(BitConverter.SingleToInt32Bits(x));
        public void S(float x) { Span<byte> b=stackalloc byte[2]; BinaryPrimitives.WriteInt16BigEndian(b,checked((short)MathF.Round(x))); Write(b); }
        public void Cmd(uint a,uint b){U(a);U(b);}
    }
    // The full body and each removable garment share exactly the same bind conversion.
    sealed class Rig
    {
        readonly Scene scene;
        internal readonly Vector3[] rest=new Vector3[20];
        readonly Vector3[] bind=new Vector3[20];
        readonly Quaternion[] rot=Enumerable.Repeat(Quaternion.Identity,20).ToArray();
        readonly int[] mapped;
        internal readonly int[] parents=[0,0,1,2,3,4,7,1,6,11,0,12,3,14,1,13,19,16,0,3];
        internal readonly int[] order=[1,2,3,4,5,7,6,8,14,13,15,12,11,9,19,16,17];

        public Rig(Scene scene){
            this.scene=scene;
            string[] labels=["","Pelvis","Spine","Spine1","Neck","Head","L Calf","L Thigh","L Foot","L Hand","","L Forearm","L UpperArm","R Calf","R Thigh","R Foot","R Forearm","R Hand","","R UpperArm"];
            foreach(int b in order)bind[b]=scene.Joints.Single(j=>j.Name=="Bip "+labels[b]).Bind.Translation;
            foreach(int b in new[]{6,7,13,14,12,11,19,16}){
                int end=order.Single(i=>parents[i]==b);
                Vector3 axis=Vector3.Normalize(bind[end]-bind[b]);
                var cross=Vector3.Cross(axis,-Vector3.UnitY);
                rot[b]=cross.LengthSquared()<1e-8f?Quaternion.Identity:Quaternion.CreateFromAxisAngle(Vector3.Normalize(cross),MathF.Acos(Math.Clamp(-axis.Y,-1,1)));
            }
            rot[9]=rot[11];rot[17]=rot[16];
            foreach(int b in order.Skip(1)){
                int p=parents[b];rest[b]=rest[p]+Vector3.Transform(bind[b]-bind[p],rot[p]);
            }
            mapped=new int[scene.Joints.Length];
            for(int i=0;i<mapped.Length;i++){
                Joint j=scene.Joints[i];int b=Array.FindIndex(labels,s=>s.Length>0 && "Bip "+s==j.Name);
                mapped[i]=b>0?b:j.Parent<0?1:mapped[j.Parent];
            }
        }
        // Fifteen joints after the pelvis. Fold the short neck into the upper spine.
        public int Bone(Influence w)=>mapped[w.Bone]==4?3:mapped[w.Bone];
        public Vector3 Point(Vertex v){
            var x=Vector3.Zero;
            foreach(var w in v.Weights){int b=Bone(w);x+=w.Weight*(rest[b]+Vector3.Transform(v.Position-bind[b],rot[b]));}
            return x;
        }
        public Vector3 Normal(Vertex v){
            var n=Vector3.Zero;
            foreach(var w in v.Weights)n+=w.Weight*Vector3.Transform(v.Normal,rot[Bone(w)]);
            return n.LengthSquared()>1e-8f?Vector3.Normalize(n):v.Normal;
        }
        public int Owner(Triangle t)=>Corners(t).SelectMany(i=>scene.Vertices[i].Weights).GroupBy(Bone)
            .OrderByDescending(g=>g.Sum(w=>w.Weight)).ThenBy(g=>g.Key).First().Key;
    }
    static int[] Corners(Triangle t)=>[t.A,t.B,t.C];
    static Asset Decode(byte[] source)=>Weighted.Read(source,new("","","","",0,source.Length,"rig","",""));

    public static Dictionary<string,byte[]> Encode(byte[] source,int slot,IReadOnlyDictionary<int,uint>? attachments=null)
    {
        if(slot is <0 or >13) throw new ArgumentOutOfRangeException(nameof(slot));
        var input=Decode(source);
        var scene=input.Scene;
        if(scene.Vertices.Length>30000 || scene.Triangles.Length>40000)
            throw new InvalidDataException("This mesh exceeds the Smooth Play budget.");
        var rig=new Rig(scene);
        using var pack=new Block();using var vb=new Block();using var dl=new Block();using var bl=new Block();using var desc=new Block();using var ix=new Block();
        int[][] bones=Enumerable.Range(0,28).Select(_=>new int[6]).ToArray();
        foreach(var group in scene.Triangles.GroupBy(rig.Owner)){
            int k=group.Key;var row=bones[k];row[0]=dl.At;row[2]=vb.At;row[4]=bl.At;
            foreach(var mat in group.GroupBy(t=>t.Material)){
                int start=vb.At,first=ix.At;
                var seen=new Dictionary<int,int>();
                foreach(int i in mat.SelectMany(Corners)){
                    if(!seen.TryGetValue(i,out int index)){
                        index=seen.Count;seen.Add(i,index);var v=scene.Vertices[i];var x=rig.Point(v);
                        var weights=v.Weights.GroupBy(rig.Bone).Select(g=>new Influence(g.Key,g.Sum(w=>w.Weight))).ToArray();
                        if(weights.Length>1||weights[0].Bone!=k){
                            bl.I((vb.At-row[2])/16);bl.F(x.X);bl.F(x.Y);bl.F(x.Z);
                            for(int q=0;q<4;q++)bl.WriteByte((byte)(q<weights.Length?weights[q].Bone:k));
                            bl.F(weights[0].Weight);bl.F(weights.Length>1?weights[1].Weight:0);
                        }
                        vb.S(x.X*16);vb.S(x.Y*16);vb.S(x.Z*16);vb.S(0);
                        vb.S(v.UV.X*2048);vb.S(v.UV.Y*1024);vb.U(uint.MaxValue);
                    }
                    ix.I(index);
                }
                dl.Cmd(0xD9FFF9FF,1);dl.Cmd(0xD7000002,0xffffffff);
                dl.Cmd(0xFD10003F,(uint)mat.Key*4096);dl.Cmd(0xF5102000,0x07000000);dl.Cmd(0xF3000000,0x077ff100);
                dl.Cmd(0xF5102000,0);dl.Cmd(0xF2000000,0x000fc07c);dl.Cmd(0xFCFFFFFF,0xFFFCF279);
                dl.Cmd(0x64000034,(uint)desc.At);
                desc.I(start);desc.I(seen.Count);desc.I(first);desc.I((ix.At-first)/12);
            }
            // The game selects the entrance stream only during a walkout. The match
            // stream has no geometry. In both cases the body stays in the HD pass.
            if(attachments!=null && attachments.TryGetValue(k,out var payload))
                dl.Cmd(0x64000102,payload);
            dl.Cmd(0xDF000000,0);row[1]=(dl.At-row[0])/8;row[3]=(vb.At-row[2])/16;row[5]=(bl.At-row[4])/28;
        }
        if(attachments!=null && attachments.Keys.Any(k=>(uint)k>=bones.Length || bones[k][1]==0))
            throw new InvalidDataException("Entrance accessory refers to a missing body part.");
        pack.Write(new byte[6*4096]);
        int Add(Block data){while(pack.At%16!=0)pack.WriteByte(0);int off=pack.At;pack.Write(data.ToArray());return off;}
        var joints=rig.order.Where(b=>b!=1&&b!=4).Select(b=>new object[]{b,b==5?3:rig.parents[b],rig.rest[b].X,rig.rest[b].Y,rig.rest[b].Z}).ToArray();
        var meta=new {vtx_off=Add(vb),vtx_bytes=vb.At,dl_off=Add(dl),dl_bytes=dl.At,bl_off=Add(bl),ha_off=0,hand_r_n=0,hand_l_n=0,desc_off=Add(desc),desc_bytes=desc.At,idx_off=Add(ix),bones,joints};
        using var pictures=new MemoryStream();using var writer=new BinaryWriter(pictures);
        writer.Write("NMT1"u8);writer.Write(6);
        for(int i=0;i<6;i++){
            Surface t=i<input.Textures.Count?input.Textures[i]:new Surface("blank",1,1,[255,255,255,255]);
            writer.Write(t.Width);writer.Write(t.Height);writer.Write(t.Rgba.Length);writer.Write(t.Rgba);
        }
        var body=new byte[0x270];
        BinaryPrimitives.WriteUInt32BigEndian(body.AsSpan(0x264),0xE0000000u|((uint)slot<<24));
        BinaryPrimitives.WriteUInt32BigEndian(body.AsSpan(0x268),0x574D324Bu);
        // The HD pass replaces every carrier draw. Supply valid mesh slots and keep only
        // the game's hand picture pairs, required for its hand pose cache.
        byte[] part=[0,3,1,0,0,0,0,0, 0,0,0,0,0,0,0,127, 1,0,0,0,0,0,0,127, 0,1,0,0,0,0,0,127, 0,1,2,0];
        int[] keep=[74,75,76,77,82,83,84,85,138,139,140,141,146,147,148,149,596];
        var fields=Enumerable.Range(1,20).Select(i=>new[]{8*i,0}).ToArray();
        var costume=new{descriptor="smooth.bin",fields,keep};
        return new(){["hd.bin"]=pack.ToArray(),["hd.json"]=JsonSerializer.SerializeToUtf8Bytes(meta),["pictures.pak"]=pictures.ToArray(),
            ["model/part.bin"]=part,["model/smooth.bin"]=body,["model/model.json"]=JsonSerializer.SerializeToUtf8Bytes(new{files=new[]{"part.bin"},costumes=Enumerable.Repeat(costume,4)})};
    }
}
