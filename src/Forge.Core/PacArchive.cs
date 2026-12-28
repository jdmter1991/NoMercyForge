using System.Buffers.Binary;
using System.Text;
using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>Local PAC and DPAC member access. All edits produce a new archive.</summary>
public static class PacArchive
{
    const int Limit=128*1024*1024;
    sealed record Part(string Name,int Start,int Size,int Row,int Block);
    public static bool Supports(string path){
        using var s=File.OpenRead(path);
        Span<byte> tag=stackalloc byte[4];
        return s.Read(tag)==4 && (tag.SequenceEqual("PAC "u8)||tag.SequenceEqual("DPAC"u8));
    }
    static byte[] Load(string path){
        using var s=File.OpenRead(path);
        Require(s.Length is >0 and <=Limit,"Archive or member must be between 1 byte and 128 MiB.");
        var data=new byte[(int)s.Length];s.ReadExactly(data);return data;
    }
    static string Extension(ReadOnlySpan<byte> b)=>b.StartsWith("PAC "u8)?".pac":
        b.StartsWith("YOBJ"u8)?".yobj":b.StartsWith("BPE "u8)?".bpe":".dat";
    static List<Part> Index(byte[] b){
        List<Part> result=[];
        if(b.AsSpan().StartsWith("PAC "u8)){
            var entries=Members(b);
            Require(entries.Count==I32(b,4),"Duplicate member ID. Use the original editor to disambiguate.");
            for(int row=8;row<8+8*entries.Count;row+=8){
                int id=U16(b,row);
                var (start,size)=entries[id].GetOffsetAndLength(b.Length);
                result.Add(new(id.ToString("X4")+Extension(b.AsSpan(start,size)),start,size,row,-1));
            }
        }else{
            Require(b.Length>=16384 && b.AsSpan().StartsWith("DPAC"u8) && I32(b,12)==7 &&
                I32(b,4) is >0 and <=14336 && b.Length-16384-I32(b,8) is 0 or 2048,"Unsupported DPAC header.");
            int end=2048+I32(b,4),last=16384;
            for(int p=2048;p<end;){
                Require(p+8<=end,"Short DPAC group");
                string group=Label(b,p,4);
                int type=U16(b,p+4),block=U16(b,p+6),pointer=p+6;
                p+=8;
                bool numeric=(type&32768)!=0;
                int stop=p+4*(type&32767);
                Require(stop<=end && (numeric || type%2==0),"Invalid DPAC table");
                while(p<stop){
                    string id=numeric?U16(b,p).ToString("X4"):Label(b,p,4);
                    if(!numeric){p+=4;pointer=p;block=U16(b,p);}
                    int size=256*U16(b,p+2),start=16384+2048*block;
                    Require(start>=last && start<=b.Length-size,"Invalid DPAC extent");
                    result.Add(new(group+"\\"+id+Extension(b.AsSpan(start,size)),start,size,p,pointer));
                    last=start+size;block+=(size+2047)/2048;p+=4;
                }
            }
        }
        Require(result.Count>0 && result.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==result.Count,"Empty or ambiguous PAC index.");
        return result;
    }
    static void Write24(byte[] b,int at,int value){
        Require(value is >=0 and <=0xffffff,"PAC offset or length is too large.");
        b[at]=(byte)value;b[at+1]=(byte)(value>>8);b[at+2]=(byte)(value>>16);
    }
    static byte[] Replace(byte[] b,List<Part> entries,Part target,byte[] input){
        bool dpac=target.Block>=0;
        int Stored(int n)=>dpac?(n+255)/256*256:n;
        int Allocation(int n)=>dpac?(n+2047)/2048*2048:n;
        int old=Allocation(target.Size),size=Stored(input.Length),next=Allocation(size),delta=next-old;
        Require(b.Length+delta<=Limit && target.Start+old<=b.Length,"Archive limit or incomplete sector");
        var output=new byte[b.Length+delta];
        b.AsSpan(0,target.Start).CopyTo(output);
        input.CopyTo(output,target.Start);
        b.AsSpan(target.Start+old).CopyTo(output.AsSpan(target.Start+next));
        if(dpac){
            Require(size/256<=65535,"DPAC member exceeds its 16-bit size field");
            BinaryPrimitives.WriteInt32LittleEndian(output.AsSpan(8),I32(b,8)+delta);
            BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(target.Row+2),(ushort)(size/256));
        }else Write24(output,target.Row+5,size);
        foreach(var x in entries.Where(x=>x.Row>target.Row)){
            if(!dpac)Write24(output,x.Row+2,U24(b,x.Row+2)+delta);
            else if(x.Block!=target.Block){
                int block=U16(b,x.Block)+delta/2048;
                Require(block is >=0 and <=65535,"DPAC sector overflow");
                BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(x.Block),(ushort)block);
            }
        }
        var parsed=Index(output);
        Require(parsed.Count==entries.Count,"Rebuilt archive failed verification");
        for(int i=0;i<entries.Count;i++){
            var before=entries[i];var after=parsed[i];
            var expected=before==target?input.AsSpan():b.AsSpan(before.Start,before.Size);
            Require(after.Size==(before==target?size:before.Size) &&
                output.AsSpan(after.Start,expected.Length).SequenceEqual(expected),"Member verification failed");
        }
        return output;
    }
    public static byte[] Run(string archive,string? member=null,string? replacement=null,bool unpack=false){
        var b=Load(archive);
        var entries=Index(b);
        if(member==null)return Encoding.UTF8.GetBytes(string.Join("\r\n",entries.Select(x=>x.Name))+"\r\n");
        var target=entries.SingleOrDefault(x=>x.Name.Equals(member.Replace('/','\\'),StringComparison.OrdinalIgnoreCase))
            ??throw new InvalidDataException("Select an exact name from pac-list.");
        if(replacement!=null)return Replace(b,entries,target,Load(replacement));
        var raw=b.AsSpan(target.Start,target.Size).ToArray();
        if(unpack && raw.AsSpan().StartsWith("BPE "u8) && raw.Length>=16 && I32(raw,8)>=0 && I32(raw,8)<=raw.Length-16)
            return Expand(raw[..(16+I32(raw,8))]);
        return raw;
    }
}
