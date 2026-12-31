using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Numerics;
using Forge.Core;
using Point3 = System.Windows.Media.Media3D.Point3D;

namespace Forge.Gui;

static class Viewer
{
    internal static BitmapSource Pixels(Surface s){
        byte[] p=(byte[])s.Rgba.Clone();
        for(int i=0;i<p.Length;i+=4)(p[i],p[i+2])=(p[i+2],p[i]);
        var b=BitmapSource.Create(s.Width,s.Height,96,96,PixelFormats.Bgra32,null,p,s.Width*4);b.Freeze();return b;
    }
    static Point3 P(Vector3 p)=>new(p.X,p.Y,p.Z);
    static Vector3D N(Vector3 p)=>new(p.X,p.Y,p.Z);
    static void Line(MeshGeometry3D m,Vector3 a,Vector3 b,float width){
        if(Vector3.DistanceSquared(a,b)<1e-10)return;
        Vector3 u=Vector3.Normalize(a-b);
        Vector3 v=width*Vector3.Normalize(Vector3.Cross(u,Math.Abs(u.Z)>.9f?Vector3.UnitY:Vector3.UnitZ));
        var w=Vector3.Cross(v,u);
        foreach(var d in new[]{v,w}){
            int i=m.Positions.Count;
            m.Positions.Add(P(a-d));m.Positions.Add(P(a+d));m.Positions.Add(P(b+d));m.Positions.Add(P(b-d));
            foreach(int k in new[]{0,1,2,2,3,0})m.TriangleIndices.Add(i+k);
        }
    }
    static void Add(Model3DGroup group,MeshGeometry3D mesh,Brush brush,bool lit){
        if(mesh.Positions.Count==0)return;
        Material material=lit?new DiffuseMaterial(brush):new EmissiveMaterial(brush);
        group.Children.Add(new GeometryModel3D(mesh,material){BackMaterial=material});
    }
    public static void Draw(Viewport3D viewport,Asset asset,bool wire,bool bones,bool weights,int isolation,bool face){
        viewport.Children.Clear();
        var model=new Model3DGroup();
        model.Children.Add(new AmbientLight(Color.FromRgb(164,171,182)));
        model.Children.Add(new DirectionalLight(Colors.White,new(-.45,-.66,-1)));
        var s=asset.Scene;
        var min=s.Vertices.Select(v=>v.Position).Aggregate(Vector3.Min);
        var max=s.Vertices.Select(v=>v.Position).Aggregate(Vector3.Max);
        Vector3 center=(min+max)/2;
        float unit=2/(max-min).Length();
        bool stage=Stage.EntranceView(asset.Source);
        viewport.Tag=stage;
        if(stage){
            center=new Vector3(0,66,-290);
            unit=1f/265;
        }
        if(face && s.Joints.FirstOrDefault(j=>j.Name is "atama" or "Bip Head") is {} head){
            center=head.Bind.Translation+Vector3.UnitY*((max.Y-min.Y)*.03f);
            unit*=4f;
        }
        var turn=asset.Source.Kind=="Belt" && TitleModels.Flat(asset.Source.Id)?Matrix4x4.CreateRotationX(MathF.PI/2):asset.Source.Kind=="Belt"?Matrix4x4.CreateRotationY(MathF.PI)*Matrix4x4.CreateRotationZ(-MathF.PI/2):Matrix4x4.Identity;
        Vector3 Space(Vector3 p)=>Vector3.Transform((p-center)*unit,turn);
        var positions=s.Vertices.Select(v=>Space(v.Position)).ToArray();
        var edges=new MeshGeometry3D();
        var batches=s.Triangles.Where(t=>asset.Source.Kind!="Stage" || ArenaExport.PreviewSurface(asset.Source,t.Group,s.TextureNames[t.Material])).GroupBy(t=>t.Material);
        // WPF writes depth even through transparent pixels. Draw the background first.
        if(asset.Source.Kind=="Stage")
            batches=batches.OrderBy(g=>Stage.Layer(asset.Textures.FirstOrDefault(t=>t.Name.Equals(s.TextureNames[g.Key],StringComparison.OrdinalIgnoreCase))))
                .ThenBy(g=>g.Average(t=>positions[t.A].Z));
        foreach(var batch in batches){
            if(isolation>=0 && batch.Key!=isolation)continue;
            var mesh=new MeshGeometry3D();var lookup=new Dictionary<int,int>();
            foreach(var t in batch){
                if(wire){
                    Line(edges,positions[t.A],positions[t.B],.00075f);
                    Line(edges,positions[t.B],positions[t.C],.00075f);
                    Line(edges,positions[t.C],positions[t.A],.00075f);continue;
                }
                foreach(int i in new[]{t.A,t.B,t.C}){
                    if(!lookup.TryGetValue(i,out int v)){
                        v=mesh.Positions.Count;lookup[i]=v;
                        mesh.Positions.Add(P(positions[i]));
                        Vertex vertex=s.Vertices[i];
                        mesh.Normals.Add(N(Vector3.TransformNormal(vertex.Normal,turn)));
                        var uv=vertex.UV;
                        mesh.TextureCoordinates.Add(weights?new Point(vertex.Weights.Max(x=>x.Weight),.5):new Point(uv.X,uv.Y));
                    }
                    mesh.TriangleIndices.Add(v);
                }
            }
            string name=s.TextureNames.ElementAtOrDefault(batch.Key)??"";
            Surface? tex=asset.Textures.FirstOrDefault(t=>t.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
            if(asset.Source.Kind=="Stage" && tex==null)continue;
            Brush brush=weights?new LinearGradientBrush(Colors.DeepSkyBlue,Colors.OrangeRed,0):
                tex!=null?new ImageBrush(Pixels(tex)){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),TileMode=TileMode.Tile}:Brushes.LightGray;
            if(bones)brush=brush.Clone();
            if(bones)brush.Opacity=.3;
            Add(model,mesh,brush,true);
        }
        Add(model,edges,Brushes.Aquamarine,false);
        if(bones){
            var skeleton=new MeshGeometry3D();
            foreach(var joint in s.Joints)if(joint.Parent>=0)
                Line(skeleton,Space(joint.Bind.Translation),Space(s.Joints[joint.Parent].Bind.Translation),.006f);
            Add(model,skeleton,Brushes.Gold,false);
        }
        model.Freeze();viewport.Children.Add(new ModelVisual3D{Content=model});
    }
    public static void Camera(Viewport3D view,double yaw,double pitch,double zoom,System.Windows.Vector pan){
        double x=Math.Sin(yaw)*Math.Cos(pitch),y=Math.Sin(pitch),z=Math.Cos(yaw)*Math.Cos(pitch);
        double aspect=view.ActualWidth/Math.Max(1,view.ActualHeight);
        double width=2.06*Math.Max(.88,aspect)/zoom;
        Vector3D look=new(-x,-y,-z);
        Vector3D right=new(Math.Cos(yaw),0,-Math.Sin(yaw));
        Vector3D up=Vector3D.CrossProduct(right,look);
        var offset=(pan.Y*up-pan.X*right)*(width/Math.Max(1,view.ActualWidth));
        if(view.Tag is true){
            // Stand inside the bowl looking down the ramp. The outer wall is
            // behind the eye, unlike a whole-scene orthographic overview.
            double field=2*Math.Atan(.72*Math.Max(1,aspect/1.6)*1.18/zoom)*180/Math.PI;
            var eye=new Point3(x,y,z)+offset;
            view.Camera=new PerspectiveCamera(eye,look,up,Math.Clamp(field,6,145)){NearPlaneDistance=.025,FarPlaneDistance=14};
            return;
        }
        view.Camera=new OrthographicCamera(new Point3(6*x,6*y,6*z)+offset,look,up,width);
    }
}
