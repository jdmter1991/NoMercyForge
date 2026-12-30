using System.Buffers.Binary;
using System.Text;
using static Forge.Core.Formats;
namespace Forge.Core;

public static class ArenaCrowd
{
    public const string FileName="stands.w13d";
    public const int Limit=256*1024*1024;
    public static string? Stock(string? root){
        if(string.IsNullOrWhiteSpace(root))return null;
        var path=Path.Combine(root,"content","wwe13_arenas","raw_is_war_98_wwe13",FileName);
        // Prefer the same RAW shell as the engine, then installed arena donors.
        IEnumerable<string> Candidates(){
            yield return path;
            foreach(string sub in new[]{"content/wwe13_arenas","content/wwe12_arenas","arenas"}){
                string parent=Path.Combine(root,sub);
                if(!Directory.Exists(parent) || new DirectoryInfo(parent).LinkTarget!=null)continue;
                foreach(var dir in Directory.EnumerateDirectories(parent).Order(StringComparer.OrdinalIgnoreCase))
                    if(new DirectoryInfo(dir).LinkTarget==null && !Path.GetFileName(dir).StartsWith('_'))yield return Path.Combine(dir,FileName);
            }
        }
        try{
            foreach(var file in Candidates().Distinct(StringComparer.OrdinalIgnoreCase)){
                try{
                    if(!File.Exists(file) || new FileInfo(file).LinkTarget!=null)continue;
                    Read(file);return file;
                }catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException){}
            }
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        return null;
    }
    public static byte[] Read(string path){
        using var stream=File.OpenRead(path);
        Require(stream.Length is >8 and <=Limit,"Invalid stands file size.");
        var data=new byte[(int)stream.Length];
        stream.ReadExactly(data);
        Validate(data);
        return data;
    }
    // Envelope checks only. Seat, motion and body playback remain native.
    public static void Validate(byte[] data){
        int Word(int i)=>BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(i));
        Require(data.Length is >8 and <=Limit && data.AsSpan(0,4).SequenceEqual("W13D"u8) && Word(4)==3,"Select a W13D version 3 stands file.");
        HashSet<string> required=["HEAD","KONS","QUAD","FORM","PLAY","EXCT","CAMR","LITE","BODY","PICS","MOTB"];
        HashSet<string> seen=[];
        for(int p=8;p<data.Length;){
            Require(data.Length-p>=8,"Truncated crowd chunk.");
            string tag=Encoding.ASCII.GetString(data,p,4);
            int size=Word(p+4);p+=8;
            Require(size>0 && size<=data.Length-p && seen.Count<64 && seen.Add(tag),"Invalid crowd chunk.");
            if(tag=="BODY")Require(size>=4 && Word(p)==6,"Expected six crowd bodies.");
            if(tag=="LITE")Require(size>=28,"Missing crowd lighting.");
            if(tag=="HEAD")Require(size>=8 && BitConverter.ToSingle(data,p) is >0 and <100000,"Invalid crowd scale.");
            required.Remove(tag);p+=size;
        }
        Require(required.Count==0,"Missing crowd data: "+string.Join(", ",required));
    }
}
