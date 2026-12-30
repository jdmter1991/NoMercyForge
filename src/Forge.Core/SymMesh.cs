using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Forge.Core;

/// <summary>Little-endian SYM YOBJ draw packets. Coordinates are right handed,
/// Y up and Z toward the wrestler's front. Texture origin is the upper left.</summary>
public static class SymMesh
{
    public static Scene Decode(byte[] yobj) => new Reader(yobj).Read();

    // A second material pass can use the fourth channel for surface response.
    // Carry that evidence to the texture resolver instead of inferring coverage from the bank alone.
    internal static Scene Decode(byte[] yobj, out HashSet<int> responses, string? ultimateLook=null)
    {
        var reader = new Reader(yobj,ultimateLook);
        var scene = reader.Read();
        responses = reader.SecondPass;
        return scene;
    }

    // All pointers in the file are relative to the byte following the chunk size.
    // Each group has a 208-byte material record. FusaW2 is one neutral
    // cutout with two different material colors, not two palettes.
    internal static Scene BakeBoa(byte[] data,Scene scene,List<Surface> maps){
        int slot=Array.IndexOf(scene.TextureNames,"FusaW2");
        if(slot<0)return scene;
        var source=maps.Single(t=>t.Name=="FusaW2");
        var names=scene.TextureNames.ToList();
        var byColor=new Dictionary<Vector3,int>();
        var byGroup=new Dictionary<int,int>();
        int I(int pos)=>BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(pos));
        foreach(int group in scene.Triangles.Where(t=>t.Material==slot).Select(t=>t.Group).Distinct()){
            int header=72+group*64;
            for(int j=0;j<I(header+4);j++){
                int m=8+I(header+12)+208*j;
                if(I(m+40)!=slot)continue;
                Vector3 Read(int p)=>new(BitConverter.ToSingle(data,p),BitConverter.ToSingle(data,p+4),BitConverter.ToSingle(data,p+8));
                // Approximate neutral PS2 lighting using both source terms.
                var rgb=Vector3.Clamp(Read(m)+Read(m+16)*0.67f,Vector3.Zero,Vector3.One);
                if(!byColor.TryGetValue(rgb,out int index)){
                    index=byColor.Count==0?slot:names.Count;
                    string name=index==slot?source.Name:source.Name+"_"+index;
                    var pixels=source.Rgba.ToArray();
                    for(int i=0;i<pixels.Length;i+=4)
                        for(int k=0;k<3;k++)pixels[i+k]=(byte)MathF.Round(pixels[i+k]*rgb[k]);
                    var painted=source with{Name=name,Rgba=pixels};
                    if(index==slot)maps[maps.IndexOf(source)]=painted;
                    else{maps.Add(painted);names.Add(name);}
                    byColor.Add(rgb,index);
                }
                if(byGroup.TryGetValue(group,out var old) && old!=index)throw new InvalidDataException("Mixed feather colors in one group.");
                byGroup[group]=index;
            }
        }
        return scene with{TextureNames=names.ToArray(),Triangles=scene.Triangles.Select(t=>t.Material==slot?t with{Material=byGroup[t.Group]}:t).ToArray()};
    }

    private sealed class Reader(byte[] data,string? ultimateLook=null)
    {
        internal readonly HashSet<int> SecondPass = [];
        private int limit = data.Length;
        private readonly List<Vertex> vertices = [];
        private bool hasStaticBorder;
        private readonly List<Triangle> triangles = [];
        private static readonly Matrix4x4 Axis = Matrix4x4.CreateScale(1, -1, -1);
        private static void Check(bool valid, string field)
        {
            if (!valid) throw new InvalidDataException($"Unsupported or malformed SYM YOBJ {field}.");
        }

        private int Range(int offset, int length)
        {
            Check(offset >= 0 && length >= 0 && offset <= limit - length, "range");
            return offset;
        }

        private int I(int offset) =>
            BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(Range(offset, 4), 4));
        private int Pointer(int offset)
        {
            int value = I(offset);
            Check(value >= 64 && value <= limit - 8, "pointer");
            return value + 8;
        }

        private int Count(int offset, int max, int min = 1)
        {
            int value = I(offset);
            if(value<min || value>max)Check(false, $"count {value} at {offset}, expected {min}..{max}");
            return value;
        }

        private float F(int offset)
        {
            float value = BitConverter.Int32BitsToSingle(I(offset));
            Check(float.IsFinite(value) && Math.Abs(value) <= 1e5f, "float");
            return value;
        }

        private Vector3 V(int offset) => new(F(offset), F(offset+4), F(offset+8));
        private Vector4 V4(int offset) => new(V(offset), F(offset+12));
        private static Vector3 Orient(Vector3 p) => new(p.X, -p.Y, -p.Z);

        private string Label(int offset)
        {
            ReadOnlySpan<byte> raw = data.AsSpan(Range(offset, 16), 16);
            int end = raw.IndexOf((byte)0);
            return Encoding.ASCII.GetString(end < 0 ? raw : raw[..end]);
        }

        internal Scene Read()
        {
            Check(data.Length >= 72 && data.AsSpan(0, 4).SequenceEqual("YOBJ"u8), "signature");
            int size = I(4);
            Check(size >= 64 && size <= data.Length - 8 && size <= 16_777_216 && I(12) == size, "length");
            limit = size + 8; // never follow offsets into trailing POF0 or another member
            int groups = Count(24, 256);
            int jointCount = Count(28, 1024);
            int textureCount = Count(32, 1024, 0);
            int groupBase = Pointer(36), jointBase = Pointer(40), model = Pointer(48);
            int textureBase = textureCount > 0 ? Pointer(44) : model;
            Check(textureCount > 0 || I(44) == 0, "empty texture table");
            Check(groupBase == 72 && jointBase + jointCount*80 == textureBase &&
                  textureBase + textureCount*16 == model, "table spans");
            Range(model, 32);
            var joints = ReadJoints(jointBase, jointCount);
            // Untextured props carry material 0 and no texture-name table.
            string[] labels = textureCount > 0 ? new string[textureCount] : [""];
            for (int i = 0; i < textureCount; ++i) labels[i] = Label(textureBase + 16*i);
            int next = groupBase + 64*groups;
            for (int i = 0; i < groups; ++i)
                next = Group(groupBase + 64*i, i, next, jointCount, labels.Length);
            Check(next == jointBase && triangles.Count > 0, "group end");
            RepairZeroNormals();
            if (hasStaticBorder)
                joints = [.. joints, new Joint("fixed_border", -1, Matrix4x4.Identity, Matrix4x4.Identity)];
            return new Scene(Label(model), joints, labels, vertices.ToArray(), triangles.ToArray());
        }

        private void RepairZeroNormals()
        {
            // Certain turnbuckle cards carry zero normals and both face directions.
            // Use the first nondegenerate incident face, since a sum would cancel.
            if (!vertices.Any(v => v.Normal == Vector3.Zero)) return;
            foreach (var t in triangles)
            {
                var a = vertices[t.A];
                var b = vertices[t.B];
                var c = vertices[t.C];
                Vector3 n = Vector3.Cross(b.Position-a.Position, c.Position-a.Position);
                if (n.LengthSquared() < 1e-20f) continue;
                n = Vector3.Normalize(n);
                if (a.Normal == Vector3.Zero) vertices[t.A] = a with { Normal = n };
                if (b.Normal == Vector3.Zero) vertices[t.B] = b with { Normal = n };
                if (c.Normal == Vector3.Zero) vertices[t.C] = c with { Normal = n };
            }
            Check(vertices.All(v => v.Normal != Vector3.Zero), "degenerate normals");
        }

        private Joint[] ReadJoints(int start, int count)
        {
            var result = new Joint[count];
            for (int i = 0; i < count; ++i)
            {
                int p = start + i*80;
                int parent = I(p+48);
                Check(parent >= -1 && parent < i, "joint parent");
                Vector3 t = V(p+16), r = V(p+32);
                // System.Numerics uses row vectors. Conjugate the local transforms
                // to change basis, then concatenate the parent's model-space bind.
                Matrix4x4 local = Matrix4x4.CreateRotationX(r.X) * Matrix4x4.CreateRotationY(r.Y)
                    * Matrix4x4.CreateRotationZ(r.Z) * Matrix4x4.CreateTranslation(t);
                Matrix4x4 bind = Axis * local * Axis;
                if (parent >= 0) bind *= result[parent].Bind;
                Check(Matrix4x4.Invert(bind, out var inverse), "joint bind");
                result[i] = new Joint(Label(p), parent, bind, inverse);
            }
            return result;
        }

        private int Group(int p, int group, int expected, int jointCount, int textureCount)
        {
            int runs = Count(p, 160), materials = Count(p+4, 256);
            int table = Pointer(p+8), material = Pointer(p+12);
            int positions = Pointer(p+24), weights = Pointer(p+28);
            int vertexQuads = Count(p+32, 322), weightQuads = Count(p+36, 320, 0), count = Count(p+40, 160);
            Check(table == expected && table + runs*32 == positions &&
                  vertexQuads == 2*count+2 && positions + 16*(vertexQuads+1) == weights &&
                  weights + 16*weightQuads == material, "geometry spans");
            int pos = positions+32, normals = pos+16*(count+1);
            Check(I(pos-4) == (0x6c000000 | count<<16) &&
                  I(normals-4) == (0x6c0000a0 | count<<16), "position or normal packet");
            var source = new Vertex[count];
            int index = 0, remaining = 0;
            for (int run = 0; run < runs; ++run)
            {
                int row = table + 32*run;
                int length = Count(row, count-index), slots = Count(row+4, 4);
                Check(Pointer(row+8) == pos+16*index && Pointer(row+12) == normals+16*index, "palette spans");
                var palette = new int[slots];
                // Palette IDs are one-based, whereas joint parent indices and
                // strip references are zero-based. Joint spheres confirm this.
                for (int s = 0; s < slots; ++s)
                {
                    int id = Count(row+16+s*4, jointCount, slots == 1 ? 0 : 1);
                    // The mat perimeter and apron frame use a rigid zero slot.
                    // Give them a fixed identity joint, separate from animated cloth.
                    if (id == 0) hasStaticBorder = true;
                    palette[s] = id == 0 ? jointCount : id - 1;
                }
                if (slots == 1) Check(remaining == 0, "weight packet across a rigid run");

                for (int j = 0; j < length; ++j, ++index)
                {
                    Influence[] skin;
                    if (slots == 1) skin = [new(palette[0], 1f)];
                    // Ultimate Austin 0110 omits the final weight in group 2. Group 8,
                    // vertex 49 has the exact same position and palette (52,38).
                    else if (ultimateLook=="0110" && group==2 && index==159 && weights==material &&
                             remaining==0 && palette is [51,37])
                        skin=[new(51,.8f),new(37,.2f)];
                    // Brock's alternate models repeat this seam in groups 2 and 4.
                    else if (ultimateLook is ("4410" or "4440") && group==13 && index==159 &&
                             remaining==0 && weights==material && palette is [18,12,5])
                        skin=[new(18,2f/53),new(12,1f/53),new(5,50f/53)];
                    else
                    {
                        if (remaining == 0)
                        {
                            Check(weights < material, "missing weights");
                            int packet = I(weights+12);
                            remaining = (packet>>16)&255;
                            Check((packet >> 24) == 0x6c && (packet & 65535) == 640+index &&
                                  remaining > 0 && remaining <= count-index &&
                                  weights+16*(remaining+1) <= material, "weight packet");
                            weights += 16;
                        }
                        skin = Blend(weights, palette);
                        weights += 16;
                        --remaining;
                    }
                    int v = pos+16*index, n = normals+16*index;
                    Vector3 normal = Orient(V(n));
                    // Mod exporters sometimes write 1 in the unused fourth normal component.
                    if (ultimateLook=="7540" && normal.LengthSquared() is >0.0001f and <0.95f)
                        normal=Vector3.Normalize(normal);
                    Check(F(v+12)==1 && (F(n+12)==0 || ultimateLook!=null && F(n+12)==1) &&
                          (normal==Vector3.Zero || Math.Abs(normal.LengthSquared()-1)<.05f), "vector");
                    source[index] = new Vertex(Orient(V(v)), normal, default, default, skin);
                }
            }
            Check(index == count && weights == material && remaining == 0, "palette end");
            int next = material + 208*materials;
            // Keep a vertex split when UV or color changes, sharing the same skin.
            var cache = new Dictionary<(int, Vector2, Vector4), int>();
            for (int i = 0; i < materials; ++i)
            {
                int mat = material + 208*i;
                int tex = Count(mat+40, textureCount-1, 0);
                if (I(mat+80)==1 && I(mat+92)==unchecked((int)0xffff0000)) SecondPass.Add(tex);
                int strips = Count(mat+196, 4096), start = Pointer(mat+200);
                Check(start == next && Pointer(mat+204) == start + 16*strips, "strip table");
                next += 16*strips;
                for (int s = 0; s < strips; ++s)
                {
                    int strip = start + 16*s;
                    int corners = Count(strip+8, 127, 3), first = Pointer(strip+12);
                    Check(I(strip) == 3 && I(strip+4) == 3 && first == next+32 &&
                          I(first-20) == (0x6c008000 | (2*corners+1)<<16) &&
                          (I(first-16) & 0x7fff) == corners, "strip packet");
                    int prev2 = -1, prev = -1;
                    for (int j = 0; j < corners; ++j)
                    {
                        int c = first + 32*j;
                        int local = Count(c+12, source.Length-1, 0);
                        var uv = new Vector2(F(c), F(c+4));
                        var color = V4(c+16);
                        if (!cache.TryGetValue((local, uv, color), out int current))
                        {
                            current = vertices.Count;
                            vertices.Add(source[local] with { UV = uv, Color = color });
                            cache.Add((local, uv, color), current);
                        }
                        if (j >= 2)
                        {
                            bool odd = (j & 1) != 0;
                            triangles.Add(new Triangle(odd ? prev : prev2, odd ? prev2 : prev, current, tex, group));
                        }
                        prev2 = prev;
                        prev = current;
                    }
                    next = first + corners*32;
                }
                next += 16; // end marker after the material's last strip
            }
            return next;
        }

        private Influence[] Blend(int offset, int[] palette)
        {
            Vector4 raw = V4(offset);
            var used = new List<Influence>(4);
            float total = 0;
            for (int s = 0; s < 4; ++s)
            {
                float w = raw[s];
                if (w == 0) continue;
                Check(w > 0 && w <= 1.001f && s < palette.Length, "skin weight");
                total += w;
                int bone = palette[s];
                int existing = used.FindIndex(pair => pair.Bone == bone);
                if (existing < 0) used.Add(new(bone, w));
                else used[existing] = new(bone, used[existing].Weight+w);
            }
            // Some four-way source weights sum to less than one.
            Check(total is >= .5f and <= 1.01f, "weight total");
            return used.Select(pair => new Influence(pair.Bone, pair.Weight / total)).ToArray();
        }
    }
}
