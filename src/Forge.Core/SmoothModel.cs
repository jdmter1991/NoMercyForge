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
        // SYM's collarbone and upper-arm roll joints have no direct stock
        // equivalents. The HD renderer can split swing from axial twist. Give
        // the deltoid a half-swing and a swing-only joint on each side so the
        // shoulder cap travels on an arc, without twisting the chest with it.
        static readonly int[] arms=[12,19];
        public object[] Helpers()=>Enumerable.Range(0,6).Select(i=>{
            int driver=arms[i%2];
            Vector3 p=rest[driver];
            return (object)new{id=20+i,@base=i>=4?22+i%2:3,driver,
                mode=i>=4?"twist":"swing",fraction=i is 2 or 3?1f:.5f,
                pivot=new[]{p.X,p.Y,p.Z},axis=new float[]{0,-1,0}};
        }).ToArray();

        static float Ramp(float a,float b,float x){
            float t=Math.Clamp((x-a)/(b-a),0,1);
            return t*t*(3-2*t);
        }
        public (Vector3 Point,Influence[] Weights) Skin(Vertex v){
            var original=v.Weights.GroupBy(Bone).Select(g=>new Influence(g.Key,g.Sum(w=>w.Weight))).ToArray();
            int side=v.Position.X>=0?0:1,arm=arms[side];
            float upper=original.Where(w=>w.Bone==arm).Sum(w=>w.Weight);
            float collar=v.Weights.Where(w=>mapped[w.Bone]==3 && scene.Joints[w.Bone].Name.EndsWith("_sakotsu",StringComparison.OrdinalIgnoreCase)).Sum(w=>w.Weight);
            var point=Point(v);
            if((upper>0||collar>0) && original.All(w=>w.Bone is 2 or 3 || w.Bone==arm)){
                // Scale the transition by this model's actual humerus length.
                // Keep the medial chest and armpit pinned. Bring forward the
                // clavicle over the outer shoulder using the source weights.
                int elbow=side==0?11:16;
                float length=Vector3.Distance(bind[arm],bind[elbow]);
                Vector3 p=v.Position-bind[arm];
                float along=Vector3.Dot(p,bind[elbow]-bind[arm])/(length*length);
                float above=p.Y/length;
                float cap=Ramp(-.24f,.10f,above);
                float follow=Math.Clamp(upper+.28f*collar*Ramp(-.32f,.16f,along)*cap,0,1);
                // Some PS2 shoulders jump from almost pure collar to pure
                // upper arm in a single short edge. Ease the transition on
                // the cap and narrow it inside the armpit. Only redistribute
                // the source arm/collar share, fading out before the elbow.
                float region=Ramp(-.42f,-.21f,above)*(1-Ramp(.4f,.60f,along));
                float amount=.80f*region*Math.Min(1,upper+collar);
                float start=.03f-.23f*Ramp(-.42f,.01f,above);
                float target=Ramp(start,.46f,along);
                follow+=amount*(target-follow);
                if(follow>0 && along<.62f){
                    // Apply the same adjustment to the bind position. A
                    // mismatch here pulls the underarm loose when reaching.
                    point+=(Vector3.Transform(p,rot[arm])-p)*(amount*(target-upper));
                    // Rotate a point about the shoulder before posing it.
                    // A straight average of the two T-pose positions shortens
                    // the outer arc, leaving a dent when the arm swings out.
                    var arc=rest[arm]+Vector3.Transform(p,Quaternion.Slerp(Quaternion.Identity,rot[arm],follow));
                    point=Vector3.Lerp(point,arc,cap);
                    float roll=Ramp(.02f,.615f,along);
                    float chest=Math.Max(0,1-2*follow);
                    float swing=Math.Max(0,2*follow-1);
                    float middle=1-chest-swing;
                    float spine=original.Where(w=>w.Bone==2).Sum(w=>w.Weight);
                    original=[new(2,spine*chest),new(3,(1-spine)*chest),new(20+side,middle),
                        new(22+side,swing*Math.Max(0,1-2*roll)),
                        new(24+side,swing*(1-Math.Abs(1-2*roll))),new(arm,swing*Math.Max(0,2*roll-1))];
                }
            }
            // The fourth HD bone byte is padding. Its first two weights
            // are explicit and the third is the remainder.
            var weights=original.Where(w=>w.Weight>=.001f).OrderByDescending(w=>w.Weight)
                .ThenBy(w=>w.Bone).Take(3).ToArray();
            float total=weights.Sum(w=>w.Weight);
            if(!float.IsFinite(total)||total<=0||!float.IsFinite(point.LengthSquared()))
                throw new InvalidDataException("Invalid Smooth Play vertex or bone weights.");
            for(int j=0;j<weights.Length;j++)weights[j]=new(weights[j].Bone,weights[j].Weight/total);
            return (point,weights);
        }
        public int Owner(Triangle t)=>Corners(t).SelectMany(i=>scene.Vertices[i].Weights).GroupBy(Bone)
            .OrderByDescending(g=>g.Sum(w=>w.Weight)).ThenBy(g=>g.Key).First().Key;
    }
    static int[] Corners(Triangle t)=>[t.A,t.B,t.C];
    static Asset Decode(byte[] source)=>Weighted.Read(source,new("","","","",0,source.Length,"rig","",""));

    // HCTP sometimes stores the two texture islands of one edge with
    // slightly different float coordinates. Find a shared *position* within
    // 0.005 model units (under a tenth of a native HD coordinate step).
    // Only the skin key is shared. Corners keep their UVs and index order.
    static Dictionary<Vector3,Vector3> SkinKeys(Scene scene)
    {
        const float epsilon=.005f;
        var grid=new Dictionary<(int,int,int),List<Vector3>>();
        var keys=new Dictionary<Vector3,Vector3>();
        foreach(var vertex in scene.Vertices){
            var v=vertex.Position;
            if(keys.ContainsKey(v))continue;
            if(!float.IsFinite(v.LengthSquared())||v.LengthSquared()>4096f*4096f)
                throw new InvalidDataException("Smooth Play position outside the rig.");
            int x=(int)MathF.Floor(v.X/epsilon),y=(int)MathF.Floor(v.Y/epsilon),z=(int)MathF.Floor(v.Z/epsilon);
            float best=epsilon*epsilon;
            Vector3 key=v;
            for(int i=x-1;i<=x+1;i++)for(int j=y-1;j<=y+1;j++)for(int k=z-1;k<=z+1;k++){
                if(!grid.TryGetValue((i,j,k),out var nearby))continue;
                foreach(var q in nearby){
                    float distance=Vector3.DistanceSquared(q,v);
                    if(distance<best){key=q;best=distance;}
                }
            }
            if(key==v){
                if(!grid.TryGetValue((x,y,z),out var list))grid[(x,y,z)]=list=[];
                list.Add(v);
            }
            keys.Add(v,key);
        }
        return keys;
    }

    // The client blends the body every frame but applies finger offsets only
    // when the pose changes. The two writers must never own the same vertex.
    // Use wrist-local coordinates reflected into the same space on both sides.
    static int Finger(Vector3 p,float length,out Vector3 closed)
    {
        closed=p;
        if(length<=0)return -1;
        float reach=-p.Y/length,z=p.Z/length,x=p.X/length;
        if(z>.245f && x<-.055f){
            float fold=Math.Clamp((reach-.30f)/.25f,0,1);
            if(fold<=0)return -1;
            closed+=new Vector3(.105f,.025f,-.31f)*length*fold;
            return 0;
        }
        int digit=z>.095f?1:z>-.08f?2:z>-.215f?3:4;
        float root=digit==4?.45f:.51f;
        float t=reach-root;
        if(t<=0)return -1;
        // Bend the knuckle first, then wrap the two outer segments
        // around the palm. Rotate thickness along with the finger.
        float span=digit==4?.34f:digit==2?.49f:.435f;
        // Turn the tips back toward the palm instead of driving them
        // straight into a shoulder. Scale clearance to the individual hand.
        const float initial=.84f,sweep=2.8f;
        float angle=initial+sweep*Math.Clamp(t/span,0,1);
        float radius=span/sweep;
        float mid=digit switch{1=>.059f,2=>.077f,3=>.045f,_=>.012f};
        float depth=x-mid;
        closed=length*new Vector3(mid+radius*(MathF.Cos(angle)-MathF.Cos(initial))+depth*MathF.Cos(angle),
            -root-radius*(MathF.Sin(angle)-MathF.Sin(initial))+depth*MathF.Sin(angle),z);
        return digit;
    }

    // Only the rigid palm and digits move. Fade to zero before the
    // weighted wrist ring. Both material passes use the same welded point.
    internal static float GripClearance(int hand,float reach,float length)
    {
        if(length<=0)return 0;
        float t=Math.Clamp((reach/length-.25f)/.32f,0,1);
        return (hand==9?1:-1)*Math.Min(1.9f,.09f*length)*t*t*(3-2*t);
    }

    static void WriteFinger(Block table,int index,int bone,Vector3 relative,float length)
    {
        float sign=bone==9?1:-1;
        relative.X*=sign;
        int digit=Finger(relative,length,out var closed);
        if(digit<0)return;
        Vector3 delta=16*(closed-relative);
        table.I(index);table.S(delta.X*sign);table.S(delta.Y);table.S(delta.Z);
        // SYM's model is already straight, so the open endpoint is neutral.
        table.S(0);table.S(0);table.S(0);table.U((uint)digit<<24);
    }

    public static Dictionary<string,byte[]> Encode(byte[] source,int slot,IReadOnlyDictionary<int,uint>? attachments=null,int lighting=65,bool skinSheen=true)
    {
        if(slot is <0 or >13) throw new ArgumentOutOfRangeException(nameof(slot));
        var input=Decode(source);
        var scene=input.Scene;
        if(scene.Vertices.Length>30000 || scene.Triangles.Length>40000)
            throw new InvalidDataException("This mesh exceeds the Smooth Play budget.");
        var rig=new Rig(scene);
        using var pack=new Block();using var vb=new Block();using var dl=new Block();using var bl=new Block();using var desc=new Block();using var ix=new Block();
        int[][] bones=Enumerable.Range(0,28).Select(_=>new int[6]).ToArray();
        // The native HD blender writes each posed point back as a signed short
        // relative to its draw bone. Rounding a shared edge in two different
        // frames of reference opened cracks between otherwise identical vertices.
        // Keep the body in pelvis space. The native blend table still
        // moves each point with its own 1-3 bones, including rigid limb points.
        const int surfaceBone=1;
        var keys=SkinKeys(scene);
        if(lighting is <0 or >100)throw new ArgumentOutOfRangeException(nameof(lighting));
        var shades=lighting==0?null:RingLighting.Shades(scene,keys,lighting);
        var skin=new Dictionary<Vector3,(Vector3 Point,Influence[] Weights)>();
        foreach(var v in scene.Vertices){
            var key=keys[v.Position];
            if(!skin.ContainsKey(key))skin.Add(key,rig.Skin(v));
        }
        using var hands=new Block();
        int right=0;
        var length=new float[20];
        foreach(var (point,w) in skin.Values)
            if(w.Length==1 && w[0].Bone is 9 or 17){
                int h=w[0].Bone;
                length[h]=Math.Max(length[h],rig.rest[h].Y-point.Y);
            }
        int DrawBone(Triangle triangle){
            foreach(int i in Corners(triangle)){
                var (x,w)=skin[keys[scene.Vertices[i].Position]];
                if(w.Length!=1 || w[0].Bone is not (9 or 17))continue;
                int h=w[0].Bone;
                if(length[h]>0 && rig.rest[h].Y-x.Y>.25f*length[h])return h;
            }
            return surfaceBone;
        }
        var passes=scene.Triangles.ToLookup(DrawBone);
        if(attachments!=null && attachments.Keys.Any(k=>!rig.order.Contains(k) || k==4))
            throw new InvalidDataException("Entrance accessory refers to a missing body part.");
        // Other bones can still own an independent entrance-only command.
        foreach(int k in (attachments?.Keys??[]).Concat(passes.Select(g=>g.Key)).Distinct().Order()){
            var row=bones[k];row[0]=dl.At;row[2]=vb.At;row[4]=bl.At;
            foreach(var mat in passes[k].GroupBy(t=>t.Material)){
                int start=vb.At,first=ix.At;
                var seen=new Dictionary<int,int>();
                foreach(int i in mat.SelectMany(Corners)){
                    if(!seen.TryGetValue(i,out int index)){
                        index=seen.Count;seen.Add(i,index);var v=scene.Vertices[i];
                        // UV seams must keep both texture coordinates, but exactly
                        // coincident points must deform identically across passes.
                        var key=keys[v.Position];
                        var (x,weights)=skin[key];
                        if(weights.Length>1||weights[0].Bone!=k){
                            bl.I((vb.At-row[2])/16);bl.F(x.X);bl.F(x.Y);bl.F(x.Z);
                            for(int q=0;q<4;q++)bl.WriteByte((byte)(q<weights.Length?weights[q].Bone:k));
                            bl.F(weights[0].Weight);bl.F(weights.Length>1?weights[1].Weight:0);
                        }
                        else if(k is 9 or 17 && length[k]>0){
                            // Classify and curl in the original wrist frame. Apply the
                            // same contact clearance to both endpoints afterwards.
                            var relative=x-rig.rest[k];
                            WriteFinger(hands,(vb.At-row[2])/16,k,relative,length[k]);
                            x.X+=GripClearance(k,-relative.Y,length[k]);
                        }
                        vb.S(x.X*16);vb.S(x.Y*16);vb.S(x.Z*16);vb.S(0);
                        vb.S(v.UV.X*32768);vb.S(v.UV.Y*32768);vb.U(shades?[key]??uint.MaxValue);
                    }
                    ix.I(index);
                }
                // Use all 15 positive ST bits even on a large PS2 atlas.
                // The HD tile is 64 x 32. Undo the 16x/32x precision boost
                // with the display list scale, then restore normal scaling.
                dl.Cmd(0xD9FFF9FF,1);dl.Cmd(0xD7000002,0x10000800);
                dl.Cmd(0xFD10003F,(uint)mat.Key*4096);dl.Cmd(0xF5102000,0x07000000);dl.Cmd(0xF3000000,0x077ff100);
                dl.Cmd(0xF5102000,0);dl.Cmd(0xF2000000,0x000fc07c);// Both cycles modulate RGB by vertex shade. Keep the texture alpha mux.
                if(lighting==0)dl.Cmd(0xFCFFFFFF,0xFFFCF279);
                else dl.Cmd(0xFC127E24,0xFFFFF3F9);
                dl.Cmd(0x64000034,(uint)desc.At);dl.Cmd(0xD7000002,0xffffffff);
                desc.I(start);desc.I(seen.Count);desc.I(first);desc.I((ix.At-first)/12);
            }
            if(k==9)right=hands.At/20;
            // The game selects the entrance stream only during a walkout. The match
            // stream has no geometry. In both cases the body stays in the HD pass.
            if(attachments!=null && attachments.TryGetValue(k,out var payload))
                dl.Cmd(0x64000102,payload);
            dl.Cmd(0xDF000000,0);row[1]=(dl.At-row[0])/8;row[3]=(vb.At-row[2])/16;row[5]=(bl.At-row[4])/28;
        }
        pack.Write(new byte[6*4096]);
        int Add(Block data){while(pack.At%16!=0)pack.WriteByte(0);int off=pack.At;pack.Write(data.ToArray());return off;}
        var joints=rig.order.Where(b=>b!=1&&b!=4).Select(b=>new object[]{b,b==5?3:rig.parents[b],rig.rest[b].X,rig.rest[b].Y,rig.rest[b].Z}).ToArray();
        var meta=new {vtx_off=Add(vb),vtx_bytes=vb.At,dl_off=Add(dl),dl_bytes=dl.At,bl_off=Add(bl),ha_off=Add(hands),hand_r_n=right,hand_l_n=hands.At/20-right,desc_off=Add(desc),desc_bytes=desc.At,idx_off=Add(ix),bones,joints,helpers=rig.Helpers()};
        using var pictures=new MemoryStream();using var writer=new BinaryWriter(pictures);
        writer.Write("NMT1"u8);writer.Write(6);
        for(int i=0;i<6;i++){
            Surface t=i<input.Textures.Count?input.Textures[i]:new Surface("blank",1,1,[255,255,255,255]);
            writer.Write(t.Width);writer.Write(t.Height);writer.Write(t.Rgba.Length);writer.Write(RingLighting.Grade(t.Rgba,lighting,t.Width,skinSheen));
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
