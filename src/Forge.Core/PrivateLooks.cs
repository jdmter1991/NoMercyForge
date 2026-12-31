using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace Forge.Core;

public static class PrivateLooks {
    public static string FilePath=>Path.Combine(SavedRoster.Folder,"Backlash.forgepack");
    static bool Extra(ListPick x)=>x.Disc=="Backlash" && x.Caw?.Slot is >=7 and <=14;
    public static SavedRoster PublicList(SavedRoster list)=>list with {
        Items=list.Items.Select(x=>Extra(x) && x.Original?.Hires?.Count>0?x with{Original=null}:x).ToArray()
    };
    public static bool CanCreate(){
        var file=SavedRoster.CustomPath();
        return File.Exists(file) && Read(File.ReadAllText(file)).Items.Any(x=>Extra(x) && x.Original?.Hires?.Count>0);
    }
    static SavedRoster Read(string json){
        var list=JsonSerializer.Deserialize<SavedRoster>(json)??throw new InvalidDataException("Empty pack.");
        list.Validate();return list;
    }
    public static string? Installed(string game){
        if(string.IsNullOrWhiteSpace(game))return null;
        var folder=Path.Combine(game,"roms");
        if(!Directory.Exists(folder))return null;
        foreach(var file in Directory.EnumerateFiles(folder)){
            if(Path.GetExtension(file).ToLowerInvariant() is not (".z64" or ".n64" or ".v64"))continue;
            try{
                if(new FileInfo(file).Length is <0x2000000 or >0x8000000)continue;
                using var stream=File.OpenRead(file);
                byte[] head=new byte[64];stream.ReadExactly(head);
                int swap=head[0] switch{0x37=>1,0x40=>3,_=>0};
                for(int i=0;i<64;i++)if(i<(i^swap))(head[i],head[i^swap])=(head[i^swap],head[i]);
                if(!Encoding.ASCII.GetString(head,32,20).Contains("BACKLASH",StringComparison.OrdinalIgnoreCase))continue;
                var rom=new BacklashRom(file,game);
                if(rom.Supported)return file;
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException){}
        }
        return null;
    }
    static byte[] Key(string password,ReadOnlySpan<byte> salt)=>
        Rfc2898DeriveBytes.Pbkdf2(password,salt,600000,HashAlgorithmName.SHA256,32);
    static byte[] Seal(byte[] plain,string password){
        if(password.Length<10)throw new InvalidDataException("Choose at least 10 characters.");
        var data=new byte[48+plain.Length];
        "BFP1"u8.CopyTo(data);
        RandomNumberGenerator.Fill(data.AsSpan(4,28));
        var key=Key(password,data.AsSpan(4,16));
        try{
            using var aes=new AesGcm(key,16);
            aes.Encrypt(data.AsSpan(20,12),plain,data.AsSpan(48),data.AsSpan(32,16),data.AsSpan(0,20));
            return data;
        }finally{CryptographicOperations.ZeroMemory(key);}
    }
    static byte[] Open(byte[] data,string password){
        if(data.Length<49 || !data.AsSpan(0,4).SequenceEqual("BFP1"u8))throw new InvalidDataException("Invalid private pack.");
        var key=Key(password,data.AsSpan(4,16));
        try{
            using var aes=new AesGcm(key,16);
            var plain=new byte[data.Length-48];
            aes.Decrypt(data.AsSpan(20,12),data.AsSpan(48),data.AsSpan(32,16),plain,data.AsSpan(0,20));
            return plain;
        }catch(CryptographicException){throw new InvalidDataException("Incorrect password or damaged private pack.");}
        finally{CryptographicOperations.ZeroMemory(key);}
    }
    public static SavedRoster Unlock(string game,string password,bool create){
        if(Installed(game)==null)throw new InvalidDataException("Install Preview 6 or 3 inside the game's roms folder.");
        if(create){
            var original=File.ReadAllText(SavedRoster.CustomPath());
            var list=Read(original);
            var stripped=PublicList(list);
            var extra=new SavedRoster(1,false,list.Items.Where(x=>Extra(x) && x.Original?.Hires?.Count>0).ToArray());
            extra.Validate();stripped.Validate();
            var plain=JsonSerializer.SerializeToUtf8Bytes(extra);
            try{
                var tmp=FilePath+"."+Guid.NewGuid().ToString("N");
                try{
                    File.WriteAllBytes(tmp,Seal(plain,password));
                    var check=Open(File.ReadAllBytes(tmp),password);
                    try{if(!check.AsSpan().SequenceEqual(plain))throw new InvalidDataException("Pack verification failed.");}
                    finally{CryptographicOperations.ZeroMemory(check);}
                    if(original!=File.ReadAllText(SavedRoster.CustomPath()))throw new IOException("List changed. Try again.");
                    File.Move(tmp,FilePath);
                    try{stripped.Save(SavedRoster.CustomFile);}
                    catch{File.Delete(FilePath);throw;}
                }finally{File.Delete(tmp);}
            }finally{CryptographicOperations.ZeroMemory(plain);}
            return extra;
        }
        return DecryptPack(password);
    }
    internal static SavedRoster UnlockProject64(string rom,string password){
        if(!Project64Export.IsSix(rom))throw new InvalidDataException("Choose the verified Preview 6 ROM.");
        return DecryptPack(password);
    }
    static SavedRoster DecryptPack(string password){
        var bytes=Open(File.ReadAllBytes(FilePath),password);
        try{return Read(Encoding.UTF8.GetString(bytes));}
        finally{CryptographicOperations.ZeroMemory(bytes);}
    }
    public static SavedRoster Apply(SavedRoster list,SavedRoster unlocked,string game){
        if(Installed(game)==null)throw new InvalidDataException("Backlash ROM removed. Unlock again after reinstalling it.");
        return list with {Unlocked=true,Items=list.Items.Select(x=>Extra(x) && unlocked.Items.FirstOrDefault(p=>p.Caw?.Slot==x.Caw!.Slot)?.Original is {} model?x with{Original=model}:x).ToArray()};
    }
}
