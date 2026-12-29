using System.Buffers.Binary;
using System.Numerics;
using static Forge.Core.Formats;

namespace Forge.Core;

// A Rev 1 animation has one 98-byte key for every even frame, including
// the interpolation endpoint for clips with an even duration. All 19
// rotations and all relative joint positions stay exactly as supplied.
// Adjust only the absolute pelvis translation, facing at file boundaries,
// and which stock frames play together in a paired grapple.
internal static class StockMotion
{
    const int Stride=98;
    internal static int Size(int frames)=>4+(frames/2+1)*Stride;
    internal static int Frames(ReadOnlySpan<byte> clip)=>BinaryPrimitives.ReadUInt16BigEndian(clip[2..]);
    static float Ease(int frame,int start,int finish)
    {
        float t=Math.Clamp((frame-start)/(float)(finish-start),0,1);
        return t*t*(3-2*t);
    }

    internal static Func<int,Vector3> Travel(params (int Frame,int X,int Y,int Z)[] points)
    {
        Require(points.Length>=2,"Missing motion endpoints.");
        for(int i=1;i<points.Length;i++)Require(points[i].Frame>points[i-1].Frame,"Invalid motion endpoints.");
        Vector3 Point(int i)=>new(points[i].X,points[i].Y,points[i].Z);
        return t=>{
            for(int i=1;i<points.Length;i++)
                if(t<=points[i].Frame)
                    return Vector3.Lerp(Point(i-1),Point(i),Ease(t,points[i-1].Frame,points[i].Frame));
            return Point(points.Length-1);
        };
    }

    // Only the second transition is applied when two sections share one file.
    // Repeated steps share an endpoint. A timed impact starts on its own key.
    internal static byte[] Join(ReadOnlySpan<byte> first,ReadOnlySpan<byte> second,bool shareEnd=false)
    {
        Require(first.Length>=4+Stride && second.Length>=4+Stride &&
            first.Length==Size(Frames(first)) && second.Length==Size(Frames(second)),
            "Invalid stock motion segment.");
        int skip=4+(shareEnd?Stride:0);
        int size=first.Length+second.Length-skip;
        int frames=2*((size-4)/Stride)-1;
        Require(frames<=255 && second.Length>skip,"Invalid joined animation length.");
        var result=new byte[size];
        second[..2].CopyTo(result);
        BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(2),(ushort)frames);
        first[4..].CopyTo(result.AsSpan(4));
        second[skip..].CopyTo(result.AsSpan(first.Length));
        return result;
    }

    // The absolute pivot uses three sign-and-magnitude fields.
    static uint Shift(uint input,int bit,int width,float delta)
    {
        int sign=1<<width;
        int magnitude=(int)(input>>bit)&(sign-1);
        int value=(((input>>bit)&sign)==0?magnitude:-magnitude)+(int)MathF.Round(delta);
        Require(value>-sign && value<sign,"Move placement exceeds the native coordinate range.");
        return (uint)(value<0?sign-value:value)<<bit;
    }

    internal static byte[] Select(ReadOnlySpan<byte> source,int[]? keys=null,
        Func<int,Vector3>? offset=null,int? turn=null,int? end=null)
    {
        Require(source.Length>=4 && Frames(source) is >0 and <=255 &&
            source.Length==Size(Frames(source)),"Invalid stock animation length.");
        Require(keys==null || keys.Length is >0 and <=128,"Invalid stock pose count.");
        Require((turn==null || (turn is >=-2048 and <=2044 && turn%4==0)) &&
            (end==null || end is >=0 and <64),"Invalid stock transition.");
        int frames=keys==null?Frames(source):keys.Length*2-1;
        var result=new byte[Size(frames)];
        int flags=BinaryPrimitives.ReadUInt16BigEndian(source);
        if(turn is int facing)flags=(flags&0xfc00)|((facing/4)&1023);
        if(end is int kind)flags=(flags&1023)|(kind<<10);
        BinaryPrimitives.WriteUInt16BigEndian(result,(ushort)flags);
        BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(2),(ushort)frames);
        for(int i=0;i<=frames/2;i++){
            int t=keys==null?2*i:keys[i];
            Require(t>=0 && t<=Frames(source) && t%2==0,"Invalid stock keyframe.");
            var key=result.AsSpan(4+Stride*i,Stride);
            source.Slice(4+Stride*(t/2),Stride).CopyTo(key);
            if(offset==null)continue;
            Require((key[0]&0xc0)==0x80,"Missing absolute root in stock motion.");
            var d=offset(t);
            Require(float.IsFinite(d.LengthSquared()) && d.LengthSquared()<4096f*4096f,"Invalid stock placement.");
            uint root=BinaryPrimitives.ReadUInt32BigEndian(key[4..]);
            BinaryPrimitives.WriteUInt32BigEndian(key[4..],
                Shift(root,0,10,d.X)|Shift(root,11,10,d.Y)|Shift(root,22,9,d.Z));
        }
        return result;
    }
}
