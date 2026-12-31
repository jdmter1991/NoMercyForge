using System.Numerics;
using System.Text;
using System.Text.Json;
using static Forge.Core.Formats;

namespace Forge.Core;

public sealed record ArenaPackage(byte[] Picture, byte[] Metadata, byte[] Report){
    public byte[]? Stands{get;init;}
    public string Folder {get;init;}=ArenaInstall.Identity;
    public Dictionary<string,byte[]> Files(){
        var files=new Dictionary<string,byte[]>{{"arena.w13",Picture},{"arena.json",Metadata}};
        if(Stands!=null)files.Add(ArenaCrowd.FileName,Stands);
        return files;
    }
}

/// <summary>Experimental visual export using the measured SYM STG 0000 coordinate mapping.
/// No installation, collision overrides, replacement ring or donor assets.</summary>
public static class ArenaExport
{
    public static bool Supported(Entry e)=>Stage.EntranceView(e) && e.Length>0 && (e.Hctp || e.Id!="0031");
    static readonly int[] SmackEffects=[1,39,41,45,46,47,48,49,50,100,101,102];
    public static bool PreviewSurface(Entry e,int group,string name){
        if(e.Kind!="Stage")return true;
        if(!e.Hctp && e.Id=="0000")return !SmackEffects.Contains(group);
        return !Effect(name) && name!="ar_pos00";
    }
    static bool Effect(string name)=>name.StartsWith("pika",StringComparison.OrdinalIgnoreCase) ||
        name is "tekari" or "sta_moya" or "kemu01" or "urapika" or "titanp" or "hikari01" or "cross01" or "nakapi01";
    private const string StageHash = "9e97dfa207e094d0d10dab89ca176229db2fbe792e2b70237e6e729bce2cbdcf";

    // SYM model space (right handed Y-up after SymMesh) to AKI world.
    // Probe the ramp profile at member 13. Only the stage-side depth is
    // stretched to fit the stock Raw ramp. Leave the far set at a uniform scale.
    private static Vector3 Position(Vector3 p, out Vector3 derivative)
    {
        float x = Math.Abs(p.X), z = -p.Z;
        float dx = x <= 30 ? 280f / 30 : x <= 70 ? 250f / 40 : 7.5f;
        float ax = x <= 30 ? x*dx : x <= 70 ? 280+(x-30)*dx : 530+(x-70)*dx;
        float dz, az;
        if (z < -94) { dz = 7.5f; az = -690+(z+94)*dz; }
        else if (z < -30) { dz = 410f/64; az = -280+(z+30)*dz; }
        else if (z <= 30) { dz = 280f/30; az = z*dz; }
        else if (z <= 70) { dz = 250f/40; az = 280+(z-30)*dz; }
        else if (z <= 96.75f) { dz = 970f/26.75f; az = 530+(z-70)*dz; }
        else if (z <= 239) { dz = 800f/142.25f; az = 1500+(z-96.75f)*dz; }
        else { dz = 7.5f; az = 2300+(z-239)*dz; }
        float dy = z >= 96.75f && p.Y <= 12 ? 160f/12 : 7.5f;
        float ay = z >= 96.75f && p.Y > 12 ? 160+(p.Y-12)*dy : p.Y*dy;
        derivative = new Vector3(-dx, dy, -dz);
        return new Vector3(-MathF.CopySign(ax, p.X), ay, az);
    }

    // W13A v5 substitutes the active TitanTron only while the entrance feed is live.
    const int Movie=512, Still=1024;
    private static byte Byte(float value) => (byte)Math.Clamp(MathF.Round(value*255f), 0, 255);

    public static ArenaPackage Export(Catalog catalog, Entry entry,string? standsPath=null)
    {
        byte[]? stands=standsPath==null?null:ArenaCrowd.Read(standsPath);
        bool pain=catalog.Hctp;
        var hash=Sha(catalog.Raw(entry));
        bool original=!pain && entry.Key=="BG/STG/0000";
        Require(catalog.Reviewed && entry.Hctp==pain && Supported(entry) && (!original || hash==StageHash || catalog.Pal && hash=="bb8276b19adaa72aa546006455f43a4fe35cd09c99af3373e5ca419edce33236"),"Choose a supported ring arena. Other stages are available as GLB previews.");
        StagePreview review = Stage.Review(catalog, entry);
        Require(!original || review.MissingTextures.Length == 0, "Stage texture dependencies are missing");
        var scene = review.Asset.Scene;
        var flags = Stage.Flags(catalog.Member(entry, 50001));
        // Exclude the free-floating effects that depend on the PS2 camera or
        // motion controller. Keep the actual surroundings, ramp and first crowd frame.
        int[] omitted = pain ? scene.Triangles.Where(t=>scene.TextureNames[t.Material].Equals("ar_pos00",StringComparison.OrdinalIgnoreCase)).Select(t=>t.Group).Distinct().ToArray() : original?SmackEffects:[];
        Require(!pain || omitted.Length<=1,"Ambiguous HCTP ring reference.");
        bool Crowd(string name)=>pain?name.StartsWith("2d_",StringComparison.OrdinalIgnoreCase):name.Contains("skya",StringComparison.OrdinalIgnoreCase);
        bool Visible(string name)=>original || (name.Length>0 && !review.MissingTextures.Contains(name,StringComparer.OrdinalIgnoreCase)
            && !Effect(name));
        var layers=scene.TextureNames.Select(name=>Stage.Layer(review.Asset.Textures.FirstOrDefault(t=>t.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))).ToArray();
        var draws = scene.Triangles.Where(t => !omitted.Contains(t.Group) &&
            Visible(scene.TextureNames[t.Material]) && (stands==null || !Crowd(scene.TextureNames[t.Material])))
            .GroupBy(t => (t.Group, t.Material))
            .OrderBy(g=>layers[g.Key.Material]).ThenBy(g=>layers[g.Key.Material]==0?0:g.Average(t=>scene.Vertices[t.A].Position.Z)).ToArray();
        var movies=draws.Where(g=>g.Key.Group==800).ToArray();
        // PS2 video UVs sample a subrectangle of a shared framebuffer. Expand
        // that rectangle to the full native video. Use separate movie vertices
        // to leave any artwork on the idle screen unchanged.
        var screens=movies.SelectMany(g=>g).SelectMany(t=>new[]{t.A,t.B,t.C}).Distinct().ToArray();
        var video=new Dictionary<int,int>();
        var vertices=scene.Vertices.ToList();
        if(screens.Length>0){
            var lo=screens.Select(i=>scene.Vertices[i].UV).Aggregate(Vector2.Min);
            var hi=screens.Select(i=>scene.Vertices[i].UV).Aggregate(Vector2.Max);
            var span=hi-lo;
            foreach(int i in screens){
                var vertex=scene.Vertices[i];
                var uv=(vertex.UV-lo)/Vector2.Max(span,new Vector2(0.00001f));
                video.Add(i,vertices.Count);
                vertices.Add(vertex with{UV=uv,Color=Vector4.One});
            }
        }
        int[] slots = draws.Select(batch => batch.Key.Material).Distinct().Order().ToArray();
        int indexCount = (draws.Sum(batch => batch.Count())+movies.Sum(batch=>batch.Count())) * 3;
        var surfaces = review.Asset.Textures;
        using var stream = new MemoryStream();
        using var file = new BinaryWriter(stream, Encoding.ASCII, true);
        file.Write("W13A"u8);
        file.Write(5); file.Write(slots.Length); file.Write(vertices.Count);
        file.Write(indexCount); file.Write(draws.Length+movies.Length);
        foreach (int slot in slots)
        {
            string key = scene.TextureNames[slot];
            var surface = surfaces.FirstOrDefault(t => t.Name == key) ??
                surfaces.FirstOrDefault(t => t.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (surface is null || surface.Width is < 1 or > 1024 || surface.Height is < 1 or > 1024 ||
                surface.Rgba.Length != surface.Width * surface.Height * 4)
                throw new InvalidDataException($"Invalid W13A texture {key}");
            file.Write(surface.Width); file.Write(surface.Height); file.Write(surface.Rgba);
        }
        foreach (var vertex in vertices)
        {
            var p = Position(vertex.Position, out var gradient);
            var n = !original && vertex.Normal.LengthSquared()<1e-8f?Vector3.UnitY:Vector3.Normalize(vertex.Normal / gradient);
            file.Write(p.X); file.Write(p.Y); file.Write(p.Z);
            file.Write(vertex.UV.X); file.Write(vertex.UV.Y);
            for (int c = 0; c < 4; ++c) file.Write(Byte(vertex.Color[c]));
            file.Write(n.X); file.Write(n.Y); file.Write(n.Z);
        }
        foreach (var batch in draws)
            foreach (var t in batch)
            {
                file.Write(t.A); file.Write(t.B); file.Write(t.C);
            }
        foreach(var batch in movies)
            foreach(var t in batch){file.Write(video[t.A]);file.Write(video[t.B]);file.Write(video[t.C]);}
        int first = 0, crowd = 0;
        foreach (var batch in draws)
        {
            var key = scene.TextureNames[batch.Key.Material];
            bool isCrowd = Crowd(key);
            if (isCrowd) ++crowd;
            int bits = 0;
            if (flags.TryGetValue(batch.Key.Group, out var rules))
            {
                if (rules.Contains("a")) bits |= 1;
                if (rules.Contains("s") || rules.Contains("k")) bits |= 2;
                if (rules.Contains("z")) bits |= 4;
            }
            if(layers[batch.Key.Material]==0)bits &= ~3;
            else if((bits&1)==0)bits |= 2;
            int count = 3*batch.Count();
            file.Write(Array.IndexOf(slots, batch.Key.Material)); file.Write(first); file.Write(count);
            file.Write(batch.Key.Group==800?Still:bits); file.Write(isCrowd ? 1 : 0); file.Write(0xFFFFFF);
            first += count;
        }
        foreach(var batch in movies){
            int count=3*batch.Count();
            file.Write(uint.MaxValue);file.Write(first);file.Write(count);
            file.Write(Movie);file.Write(0);file.Write(0xFFFFFF);
            first+=count;
        }
        file.Write(0); file.Write(1f); // no camera-space lights, keep PS2 vertex colors
        var picture = stream.ToArray();
        Validate(picture);
        var options = new JsonSerializerOptions { WriteIndented = true };
        string label=entry.Name.Replace("•","-");
        var metadata = stands!=null?JsonSerializer.SerializeToUtf8Bytes(new {
            name=label, based_on=0, game_arena=true, picture="arena.w13", crowd="3d", stands=ArenaCrowd.FileName, no_crowd=false
        },options):JsonSerializer.SerializeToUtf8Bytes(new {
            name = label, based_on = 0, game_arena = true, picture = "arena.w13"
        }, options);
        var report = JsonSerializer.SerializeToUtf8Bytes(new {
            schema = 1, archive = entry.Key, sha256 = hash, review.MissingTextures, format = "W13A v5",
            status = "Experimental visual fit. Match collision, entrances, camera and occlusion require review.",
            crowdMode=stands==null?"Source static":"Native W13D", install = false, drawCalls = draws.Length, crowdDraws = crowd, textures = slots.Length, triangles = indexCount/3,
            coordinates = "SYM raw X left, Y down, Z toward stage. Target X negated, Y up, Z toward stage.",
            source = new { matHalfExtent = 30.1, apronHeight = 12, rampFootZ = 96.75, rampTopZ = 239, deckHeight = 12 },
            target = new { baseArena = 0, matHalfExtent = 280, matHeight = 90, post = 270, ropeCorner = 230,
                ropeHeights = new[] {140,175,210}, rampFootZ = 1500, rampTopZ = 2300, deckHeight = 160 },
            ring = "Retain the complete stock ring. No ring pieces or collision overrides emitted.",
            review.Included, review.AlternateFrames, review.Review, omittedEffects = omitted
        }, options);
        return new ArenaPackage(picture, metadata, report){Stands=stands,Folder=pain?(catalog.UltimateFree?"hctpu_stage":"hctp_2003_stage")+entry.Id:original?ArenaInstall.Identity:"sym_2002_stage"+entry.Id};
    }

    /// <summary>Checks the subset of W13A v5 emitted here. Permit paired native movie and idle surfaces, excluding ring pieces.</summary>
    public static void Validate(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, false);
        using var r = new BinaryReader(stream);
        int Count(int max)
        {
            int value = r.ReadInt32();
            Require(value > 0 && value <= max, "W13A count outside range");
            return value;
        }
        Require(r.ReadUInt32() == 0x41333157 && r.ReadInt32() == 5, "Expected W13A v5");
        int n = Count(1024), v = Count(500_000), indexes = Count(1_500_000), draws = Count(100_000);
        for (int i = 0; i < n; ++i)
        {
            int size = Count(1024)*Count(1024)*4;
            Require(stream.Position + size <= stream.Length, "Truncated W13A surface");
            stream.Position += size;
        }
        Require(stream.Length - stream.Position == 36L*v + 4L*indexes + 24L*draws + 8, "Unexpected W13A layout");
        for (int i = 0; i < v; ++i)
            for (int j = 0; j < 9; ++j)
            {
                if (j == 5) r.ReadUInt32();
                else Require(float.IsFinite(r.ReadSingle()), "Invalid W13A vertex");
            }
        for (int i = 0; i < indexes; ++i) Require(r.ReadUInt32() < v, "W13A point index");
        int offset = 0;
        var stills=new Queue<int>();
        for (int i = 0; i < draws; ++i)
        {
            uint texture=r.ReadUInt32();
            Require(r.ReadInt32() == offset, "W13A index start");
            int count = Count(indexes-offset);
            uint flags=r.ReadUInt32(),piece=r.ReadUInt32();
            Require(count%3==0 && piece<=1,"W13A draw or piece");
            if(flags==Movie)Require(texture==uint.MaxValue && piece==0 && stills.TryDequeue(out var matching) && matching==count,"Unpaired W13A movie");
            else{
                Require(texture<n && (flags<8 || flags==Still && piece==0),"W13A material or flags");
                if(flags==Still)stills.Enqueue(count);
            }
            r.ReadUInt32();
            offset += count;
        }
        Require(stills.Count==0 && offset == indexes && r.ReadInt32() == 0 && r.ReadSingle() == 1, "W13A draw coverage or lighting");
    }
}
