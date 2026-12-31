using System.Numerics;
using System.Text;
using static Forge.Core.Formats;

namespace Forge.Core;

public sealed record StagePreview(Asset Asset, int[] Included, int[] AlternateFrames,
    int[] Review, string[] MissingTextures);

/// <summary>Static surroundings in source coordinates. No collision or match activation.</summary>
public static class Stage
{
    public static string PainLabel(string id)=>Label(id,true,false);
    public static string Label(string id,bool hctp,bool ultimate){
        string? special=ultimate?id switch{
        "0001"=>"SmackDown! · classic",
        "0002"=>"New Japan Pro-Wrestling",
        "0003"=>"TNA Wrestling",
        "0005"=>"RAW is WAR",
        "0006"=>"NXT",
        "0007"=>"AEW Dynamite",
        "0008"=>"ECW One Night Stand",
        "0009"=>"WCW Monday Nitro",
        "0027"=>"King of the Ring",
        "0029"=>"WrestleMania · green logo",
            _=>null}:null;
        var name=special??(hctp?id switch{
        "0000"=>"SmackDown! · arena",
        "0001"=>"SmackDown! · alternate",
        "0004"=>"RAW",
        "0005"=>"RAW · alternate",
        "0008"=>"Velocity",
        "0009"=>"Sunday Night Heat",
        "0010"=>"SummerSlam",
        "0011"=>"Unforgiven",
        "0012"=>"No Mercy",
        "0013"=>"Survivor Series",
        "0014"=>"Armageddon",
        "0015"=>"Royal Rumble",
        "0016"=>"No Way Out",
        "0017"=>"WrestleMania XIX",
        "0018"=>"Backlash",
        "0019"=>"Judgment Day",
        "0020"=>"Backstage · training corridor",
        "0021"=>"Vengeance",
        "0022"=>"Rebellion",
        "0023"=>"Insurrextion",
        "0024"=>"Bad Blood",
        "0025"=>"Survivor Series · Chamber A",
        "0026"=>"Survivor Series · Chamber B",
        "0028"=>"SmackDown! · fist set",
        "0029"=>"SmackDown! · stadium",
        "0030"=>"Loading dock",
        "0031"=>"Parking lot",
        "0032"=>"Locker room",
        "0033"=>"Times Square",
        "0034"=>"Station · exterior",
        "0035"=>"London · double-decker bus",
        "0036"=>"London · plaza",
        "0039"=>"RAW · stadium",
        "0040"=>"General manager’s office",
        "0041"=>"Interview set",
        "0042"=>"SmackDown! · equipment cases",
        "0043"=>"Backstage · production room",
        "0044"=>"Interview backdrop A",
        "0045"=>"Interview backdrop B",
        "0046"=>"Interview backdrop C",
        "0047"=>"Training room",
        "0048"=>"Arena and parking lot A",
        "0049"=>"Arena and parking lot B",
        "0050"=>"Office · alternate A",
        "0051"=>"Office · alternate B",
        "0052"=>"Arena and backstage A",
        "0053"=>"Arena and backstage B",
        "0054"=>"Black placeholder",
            _=>"Unknown location"}:id switch{
        "0000"=>"SmackDown!",
        "0001"=>"RAW",
        "0002"=>"SmackDown! · American flag",
        "0003"=>"Vengeance · steel set",
        "0004"=>"SummerSlam",
        "0005"=>"Unforgiven",
        "0006"=>"No Mercy",
        "0007"=>"Survivor Series",
        "0008"=>"Fully Loaded",
        "0009"=>"Royal Rumble",
        "0010"=>"No Way Out",
        "0011"=>"WrestleMania X8",
        "0012"=>"Backlash",
        "0013"=>"Judgment Day",
        "0014"=>"King of the Ring",
        "0015"=>"Rebellion",
        "0016"=>"Insurrextion",
        "0017"=>"Vengeance · red set",
        "0019"=>"SmackDown! · alternate",
        "0020"=>"Arena concourse · souvenir stands",
        "0021"=>"Backstage corridor · shop",
        "0022"=>"Arena exterior · street",
        "0023"=>"Subway station",
        "0024"=>"WWF New York · exterior",
        "0025"=>"WWF New York · bar",
        "0026"=>"Parking garage · ambulance",
        "0027"=>"Loading bay",
        "0028"=>"Backstage · boiler corridor",
        "0029"=>"Boiler room",
        "0030"=>"nWo room",
        "0031"=>"SmackDown! · backstage area",
        "0032"=>"Hospitality suite",
        "0033"=>"Locker room",
        "0034"=>"Arena exterior · winter",
        "0035"=>"WWF New York · interior",
        "0036"=>"The World · exterior",
        "0037"=>"Interview set",
        "0038"=>"Arena exterior · alternate",
            _=>"Unknown location"});
        return (ultimate?"Ultimate":hctp?"HCTP":"SYM")+" • "+name+"  "+id;
    }
    public static bool EntranceView(Entry e)=>e.Kind=="Stage" && int.TryParse(e.Id,out var n) &&
        (e.Hctp?n is >=0 and <=19 or >=21 and <=29 or 39 or 42 or 48 or 49 or 52 or 53:n is >=0 and <=19 or 31);

    internal static Dictionary<int,HashSet<string>> Flags(byte[] source)
    {
        Require(source.Length <= 65536, "Oversized stage draw table");
        var result = new Dictionary<int, HashSet<string>>();
        foreach (var line in Encoding.ASCII.GetString(source).Split('\n'))
        {
            var fields = line.Split("//", 2)[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length > 1 && int.TryParse(fields[0], out int id))
                result[id] = new HashSet<string>(fields.Skip(1), StringComparer.Ordinal);
        }
        return result;
    }

    internal static bool Shadow(string key)=>key.StartsWith("shad",StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("kyashad",StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("enkage",StringComparison.OrdinalIgnoreCase) || key.StartsWith("sakage",StringComparison.OrdinalIgnoreCase);
    public static int Layer(Surface? map){
        if(map==null)return 0;
        if(Shadow(map.Name))return 1;
        var pixels=map.Rgba;
        for(int p=3;p<pixels.Length;p+=4)if(pixels[p]!=255)return 2;
        return 0;
    }
    public static Asset Assemble(Catalog catalog, Entry entry) => Review(catalog, entry).Asset;

    public static StagePreview Review(Catalog catalog, Entry entry)
    {
        Require(entry.Group == "STG" || entry.Kind == "Export", "Expected an STG entry");
        var data = catalog.Raw(entry);
        var members = Members(data);
        Require(members.Count <= 1024, "Stage member budget exceeded");
        int budget = 96 * 1024 * 1024;

        byte[] Read(int id)
        {
            var bytes = data[members[id]];
            if (bytes.AsSpan().StartsWith("BPE "u8))
                Require(bytes.Length >= 16 && I32(bytes, 12) <= budget, "Stage decompression budget exceeded");
            var expanded = Expand(bytes);
            budget -= expanded.Length;
            Require(budget >= 0, "Stage size budget exceeded");
            return expanded;
        }

        // STG 0021 puts the bank in member zero. On other stages zero can be a model.
        int bank = members.ContainsKey(200) ? 200 : 0;
        Require(members.ContainsKey(bank), "Missing stage texture bank");
        var textureBank = Read(bank);
        var textures = SymTexture.DecodeRaw(textureBank);
        var flags = members.ContainsKey(50001) ? Flags(Read(50001)) : [];
        var included = new List<int>();
        var review = new List<int>();
        var held = new HashSet<int>();
        var selected = new HashSet<int>();

        // Text schedules are alternating member ID and duration. Use only the first
        // frame in a sequence so overlapping crowd or lighting frames do not stack.
        foreach (int id in members.Keys.Where(i => i is >= 60010 and < 60100))
        {
            byte[] schedule = Read(id);
            Require(schedule.Length < 4096, "Stage schedule too long");
            string[] words = Encoding.ASCII.GetString(schedule).TrimEnd('\0')
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2 || words.Length % 2 != 0) continue;
            for (int i = 0; i < words.Length; i += 2)
            {
                if (!int.TryParse(words[i], out int key) || !members.ContainsKey(key) ||
                    !int.TryParse(words[i+1], out int time) || time <= 0) continue;
                if (i == 0) selected.Add(key);
                else held.Add(key);
            }
        }
        held.ExceptWith(selected);

        var vertices = new List<Vertex>();
        var triangles = new List<Triangle>();
        var slots = new Dictionary<string, int>(StringComparer.Ordinal);
        var translucent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var screenMaps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var joints = new List<Joint>();
        foreach (int id in members.Keys.Order())
        {
            if (id == bank || held.Contains(id)) continue;
            // Keep unattached local-space props, ring components and cage variants
            // available for individual review, outside the static surroundings.
            // Member 800 is the placed screen. 803 is an alternate pass on the
            // same mesh. The live video texture is only filled by the PS2 game.
            bool alternate=!catalog.Hctp && entry.Id=="0019" && id==15;
            bool screen=(id==800 || alternate) && EntranceView(entry);
            bool portal=id==801 && !catalog.Hctp && entry.Id is "0000" or "0002" or "0019";
            if (id >= 150 && !screen && !portal)
            {
                if (id is 150 or 151 or >= 800 and < 911 or >= 920 and <= 957) review.Add(id);
                continue;
            }
            byte[] bytes = Read(id);
            if (!bytes.AsSpan().StartsWith("YOBJ"u8)) { review.Add(id); continue; }
            if(catalog.Hctp && bytes.Length>=72 && I32(bytes,24)==0){review.Add(id);continue;}
            var part = catalog.UltimateFree && entry.Id is "0007" or "0008"
                ?SymMesh.Decode(bytes,out _,"stage"):SymMesh.Decode(bytes);
            if(screen){
                // Keep the disc geometry, including the two separate SmackDown
                // displays. Never layer another screen on an existing face.
                if(part.Vertices.Length==0 || part.Vertices.All(v=>v.Position.Z>-120)){review.Add(id);continue;}
                const string idle="forge_idle_screen";
                bool useIdle=false;
                var names=part.TextureNames.Select(key=>{
                    var map=textures.FirstOrDefault(t=>t.Name.Equals(key,StringComparison.OrdinalIgnoreCase));
                    if(map==null || key is "titan" or "den1" or "nntitan" or "ar_pos00" || map.Width<=16 ||
                       !Enumerable.Range(1,map.Width*map.Height-1).Any(i=>!map.Rgba.AsSpan(i*4,3).SequenceEqual(map.Rgba.AsSpan(0,3)))){
                        useIdle=true;return idle;
                    }
                    return key;
                }).ToArray();
                if(useIdle)textures.Add(new Surface(idle,2,2,[19,22,29,255,22,25,32,255,22,25,32,255,19,22,29,255]));
                part=part with{TextureNames=names,Vertices=part.Vertices.Select(v=>v with{
                    Normal=v.Normal.LengthSquared()<1e-8f?Vector3.UnitZ:v.Normal,Color=Vector4.One}).ToArray()};
            }
            var rules = flags.GetValueOrDefault(id);
            if (part.TextureNames.Any(IsRingOrCage) || rules?.Contains("e") == true || rules?.Contains("w") == true)
            {
                review.Add(id);
                continue;
            }
            int[] remap = new int[part.TextureNames.Length];
            for (int i = 0; i < remap.Length; ++i)
            {
                string key = part.TextureNames[i];
                if(screen)screenMaps.Add(key);
                slots.TryAdd(key, slots.Count);
                if (rules != null && (rules.Contains("s") || rules.Contains("k") || rules.Contains("a")))
                    translucent.Add(key);
                remap[i] = slots[key];
            }
            // The annotations in part 50001 specify a second copy mirrored
            // across YZ ("r") or rotated by 180 degrees about Y ("y").
            void Place(Vector3 scale)
            {
                Require(vertices.Count + part.Vertices.Length <= 500_000 &&
                        triangles.Count + part.Triangles.Length <= 500_000 &&
                        joints.Count + part.Joints.Length <= 16_384, "Static stage geometry budget exceeded");
                int vertexBase = vertices.Count, jointBase = joints.Count;
                Matrix4x4 basis = Matrix4x4.CreateScale(scale);
                bool mirror = scale.X * scale.Z < 0;
                foreach (var j in part.Joints)
                    joints.Add(new Joint($"{id}/{j.Name}", j.Parent < 0 ? -1 : jointBase + j.Parent,
                        basis * j.Bind * basis, basis * j.InverseBind * basis));
                foreach (var v in part.Vertices)
                    vertices.Add(v with {
                        Position = v.Position * scale, Normal = v.Normal * scale,
                        Weights = v.Weights.Select(w => new Influence(jointBase + w.Bone, w.Weight)).ToArray()
                    });
                foreach (var t in part.Triangles){
                    if(screen){
                        var pa=vertices[t.A+vertexBase].Position;
                        var pb=vertices[t.B+vertexBase].Position;
                        var pc=vertices[t.C+vertexBase].Position;
                        bool Same(Vector3 p)=>p==pa || p==pb || p==pc;
                        if(triangles.Any(x=>Same(vertices[x.A].Position) && Same(vertices[x.B].Position) && Same(vertices[x.C].Position)))continue;
                    }
                    triangles.Add(new Triangle(t.A + vertexBase, (mirror ? t.C : t.B) + vertexBase,
                        (mirror ? t.B : t.C) + vertexBase, remap[t.Material], screen?800:id));
                }
            }
            Place(Vector3.One);
            if (rules?.Contains("r") == true) Place(new Vector3(-1, 1, 1));
            if (rules?.Contains("y") == true) Place(new Vector3(-1, 1, -1));
            included.Add(id);
        }
        // The PS2 animates the tunnel opening. Close its rear with a recessed,
        // opaque curtain for the static arena so the grandstand cannot show through.
        if(!catalog.Hctp && entry.Id is "0000" or "0002" or "0019" && included.Contains(801) && included.Contains(21)){
            const string curtain="forge_tunnel";
            int mat=slots.Count;slots.Add(curtain,mat);
            textures.Add(new Surface(curtain,8,1,new byte[]{
                7,9,15,255,12,15,23,255,19,23,35,255,14,17,26,255,
                8,10,16,255,11,14,21,255,16,19,28,255,9,11,17,255}));
            var weights=vertices[0].Weights;
            int start=vertices.Count;
            foreach(var (y,radius) in new (float,float)[]{(12,40),(26,38),(39,32),(49,24),(55,12)}){
                foreach(int side in new[]{-1,1})
                    vertices.Add(new Vertex(new(side*radius,y,-338),Vector3.UnitZ,new(side*radius/9,0.5f),Vector4.One,weights));
                int j=vertices.Count-4;
                if(j<start)continue;
                triangles.Add(new Triangle(j,j+1,j+2,mat,804));
                triangles.Add(new Triangle(j+1,j+3,j+2,mat,804));
            }
        }
        Require(included.Count > 0, "No supported static stage geometry");
        string[] labels = slots.OrderBy(kv => kv.Value).Select(kv => kv.Key).ToArray();
        // A stage part with an explicit PS2 translucency flag uses the fourth
        // channel for coverage even when no palette entry reaches full alpha.
        foreach (var surface in textures)
        {
            // Stage cards can have very sparse opaque pixels. Keep their alpha
            // independently from the preview heuristic used for clothing.
            int clear = 0, opaque = 0;
            byte[] pixels = surface.Rgba;
            for (int p = 3; p < pixels.Length; p += 4)
            {
                if (pixels[p] == 0) ++clear;
                if (pixels[p] >= 120) ++opaque;
            }
            bool coverage = Shadow(surface.Name) || translucent.Contains(surface.Name) ||
                (clear * 100 >= pixels.Length / 4 && opaque > 0) ||
                surface.Name.Equals("Glass", StringComparison.OrdinalIgnoreCase);
            // The PS2 uses opacity for overlays on the same draw as the underlying set.
            // A draw flag alone must not make its solid floor or wall translucent.
            if(screenMaps.Contains(surface.Name) || surface.Name is "dwnmat" or "ground" or "roadue5" || surface.Name.StartsWith("kabe",StringComparison.OrdinalIgnoreCase))
                coverage=false;
            for (int p = 3; p < pixels.Length; p += 4)
                pixels[p] = coverage ? (byte)Math.Min(255, pixels[p]*2) : (byte)255;
        }
        var scene = new Scene($"Stage {entry.Id} | surroundings preview", joints.ToArray(),
            labels, vertices.ToArray(), triangles.ToArray());
        var available = textures.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new StagePreview(new Asset(entry, -1, scene, textures), included.ToArray(), held.Order().ToArray(),
            review.ToArray(), labels.Where(k => k.Length != 0 && !available.Contains(k)).ToArray());
    }

    private static bool IsRingOrCage(string key) =>
        key.StartsWith("n_mat", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("epron", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("rope", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("cage", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("cell", StringComparison.OrdinalIgnoreCase);
}
