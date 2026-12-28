using System.Numerics;

namespace Forge.Core;

public sealed record Scene(string Name, Joint[] Joints, string[] TextureNames, Vertex[] Vertices, Triangle[] Triangles);
public sealed record Joint(string Name, int Parent, Matrix4x4 Bind, Matrix4x4 InverseBind);
public sealed record Vertex(Vector3 Position, Vector3 Normal, Vector2 UV, Vector4 Color, Influence[] Weights);
public sealed record Influence(int Bone, float Weight);
public sealed record Triangle(int A, int B, int C, int Material, int Group);
public sealed record Surface(string Name, int Width, int Height, byte[] Rgba);
