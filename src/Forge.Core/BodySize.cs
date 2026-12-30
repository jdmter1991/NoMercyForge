using System.Numerics;
using static Forge.Core.Formats;
namespace Forge.Core;

/// <summary>Source size and a native stance reference, in different units.</summary>
public sealed record BodySize(int SourceQ12,int NominalCm,int HeightCode,bool Stock,float BodyPelvis,float Anchor)
{
    public static BodySize Read(Catalog c,Entry e,string? replace=null,bool useSymSize=false){
        Require(c.Reviewed && e.Kind=="Wrestler","A reviewed wrestler is required for automatic sizing.");
        byte[] record=Expand(c.Raw(c.Find("M/CHAR/"+e.Family.PadLeft(4,'0'))));
        Require(record.Length>=288 && (e.Id=="6300" || Label(record,c.Hctp?278:248,40)==e.Name),"Height record does not match the selected wrestler");
        int q=(short)U16(record,c.Hctp?274:244);
        Require(q is >=3000 and <=5200,"Unsupported SYM body scale");
        // The integer 190 cm grid reproduces each Q12 multiplier on this disc.
        // This is a nominal model height, independent of hair or billed height.
        int cm=(190*q+2048)/4096;
        int code=replace==null?Math.Clamp((int)Math.Round(cm/2.54)-60,0,35):
            Unm.StockHeightCode(replace)??throw new InvalidDataException("Unknown stock height");
        // The 2002 Hogan addition uses 6 ft 6 in for all shared outfits.
        if(replace==null && !e.Hctp && e.Family=="032")code=18;
        if(replace==null && e.ReplacementName=="Scott Hall")code=19;
        if(replace==null && e.ReplacementName=="Shane McMahon")code=Unm.StockHeightCode("shane_mcmahon")!.Value;
        if(replace=="jim_ross" && Package.Candidate(e)=="jerry_lawler")code=37;
        if(replace==null && e.Hctp && e.Family=="19")code=13; // Steiner, 6 ft 1
        float anchor=87f*Unm.NativeScale(code);
        // Calibrate total standing height once per wrestler. Keep the same
        // skeletal scale across hairstyles, boots and separate entrance layers.
        float ratio=c.StandingRatios.GetOrAdd(e.Family,_=>{
        var primary=c.Decode(Package.Slots(c,e)[0]);
        float legs=Unm.Measure(primary.Scene).PelvisToSole;
        float crown=primary.Scene.Vertices.Max(v=>v.Position.Y)-primary.Scene.Joints.First(j=>j.Name=="root").Bind.Translation.Y;
        // Limit the effect of unusually high hair and accessories.
        return Math.Clamp((legs+crown)/legs,1.98f,2.1f);
        });
        float inches=code<36?60+code:cm/2.54f;
        float pelvis=inches*2.34f/ratio;
        return new(q,cm,code,replace!=null,useSymSize?89f*q/4096f:pelvis,anchor);
    }

    // W13W follows the live pelvis position and rotations. Preserve SYM proportions
    // with uniform scaling. The unanimated child removes the standing sole offset.
    public byte[] Encode(Asset body,float? manualPelvis=null){
        if(manualPelvis.HasValue)return Unm.Model(body.Scene,body.Textures,manualPelvis.Value);
        if(BodyPelvis==Anchor)return Unm.Model(body.Scene,body.Textures,Anchor);
        var scene=body.Scene;
        var source=Unm.Measure(scene,BodyPelvis);
        float shift=(BodyPelvis-Anchor)/source.Scale;
        var delta=new Vector3(0,shift,0);
        var translate=Matrix4x4.CreateTranslation(delta);
        var inverse=Matrix4x4.CreateTranslation(-delta);
        var root=new Joint("root",-1,Matrix4x4.Identity,Matrix4x4.Identity);
        Joint[] joints=[root,..scene.Joints.Select(j=>j with {
            Name=j.Name.Equals("root",StringComparison.OrdinalIgnoreCase)?"size_offset":j.Name,
            Parent=j.Parent+1,Bind=j.Bind*translate,InverseBind=inverse*j.InverseBind})];
        Vertex[] vertices=scene.Vertices.Select(v=>v with{
            Position=v.Position+delta,Weights=v.Weights.Select(w=>w with{Bone=w.Bone+1}).ToArray()}).ToArray();
        var adjusted=scene with{Joints=joints,Vertices=vertices};
        byte[] result=Unm.Model(adjusted,body.Textures,Anchor);
        Require(Math.Abs(BitConverter.ToSingle(result,8)-source.Scale)<0.0001f,"Native stance correction changed the selected body scale");
        return result;
    }
}
