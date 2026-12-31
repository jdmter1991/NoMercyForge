using System.Buffers.Binary;
using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>The native CPU fields in a USA Rev 1 packed ability record.</summary>
public sealed record CpuLogic(int Style,int EarlyStanding,int EarlyGround,int FirstChoice,
    int LateStanding,int LateGround,int SecondChoice,int AttackMix,int VsStrikes,
    int VsGrapples,int Aggression,int Outside,int Taunts)
{
    internal static readonly int[] Widths=[4,3,3,9,4,4,9,4,3,3,4,4,3];
    public int[] Values()=>[Style,EarlyStanding,EarlyGround,FirstChoice,LateStanding,LateGround,
        SecondChoice,AttackMix,VsStrikes,VsGrapples,Aggression,Outside,Taunts];

    public static CpuLogic FromValues(params int[] v)
    {
        Require(v.Length==13,"Expected thirteen CPU choices.");
        var result=new CpuLogic(v[0],v[1],v[2],v[3],v[4],v[5],v[6],v[7],v[8],v[9],v[10],v[11],v[12]);
        result.Validate();
        return result;
    }

    internal void Validate()
    {
        int[] limits=[5,2,2,511,3,3,511,4,2,2,4,4,2];
        static bool ValidChoice(int x)=>x is 0 or 70 or 81 or 94 or 104 or 128 or 138 or 155 or 156 or 157 or 158
            or 198 or 209 or 210 or 211 or 212 or 213 or 214 or 215 or 216 or 230 or 236 or 261 or 262;
        Require(Values().Zip(limits).All(p=>p.First>=0 && p.First<=p.Second) &&
            ValidChoice(FirstChoice) && ValidChoice(SecondChoice),"Unsupported No Mercy CPU choice.");
    }

    // CPU setup checks the first nonzero preference. 209 selects the ground
    // strike plan. The native legdrop extra handles SPECIAL at the head.
    public static CpuLogic Hogan {get;}=new(0,0,1,209,1,0,0,2,1,1,1,1,0);

    // Single-minded CPU plan. Prefer the rebound special, then let the
    // stock AI choose whether to whip, counter a whip or grapple directly.
    public static CpuLogic HoganWhip {get;}=new(4,0,0,94,0,3,0,0,1,1,0,0,0);

    internal static CpuLogic Read(ReadOnlySpan<byte> moveset)
    {
        Require(moveset.Length==216,"Expected a 216-byte moveset.");
        int pos=184*8+92;
        int[] fields=new int[Widths.Length];
        for(int i=0;i<Widths.Length;i++)
            for(int j=0;j<Widths[i];j++,pos++)
                fields[i]=fields[i]*2+((moveset[pos/8]>>(7-pos%8))&1);
        return FromValues(fields);
    }

    internal byte[] Apply(ReadOnlySpan<byte> donor,bool hogan)
    {
        Validate();
        Require(donor.Length==216,"Expected a 216-byte moveset.");
        byte[] result=donor.ToArray();
        void Pack(int offset,int[] widths,int[] values)
        {
            int pos=184*8+offset;
            for(int i=0;i<widths.Length;i++){
                Require((uint)values[i]<1u<<widths[i],"Ability value does not fit.");
                for(int bit=widths[i]-1;bit>=0;bit--,pos++){
                    int mask=1<<(7-pos%8);
                    result[pos/8]=(byte)((result[pos/8]&~mask)|((values[i]>>bit&1)!=0?mask:0));
                }
            }
        }
        if(hogan){
            // A heavyweight's movement, recovery and strike/grapple ratings.
            // Keep the base's conventional layout, equipment and ability flags.
            Pack(0,[3,4,3,4,4,3,3,3],[1,0,2,4,2,1,3,3]);
            Pack(38,[4,4,4,4,4,4,4,4,4,4],[3,4,4,5,1,3,4,3,3,2]);
            Pack(78,[3,5,3,3],[2,7,1,0]);
        }
        // Exactly 57 bits, including the two 9-bit move words. The adjacent
        // manager and ally fields begin at bit 149 and must not be overwritten.
        Pack(92,Widths,Values());
        Require(Read(result)==this,"CPU logic did not round-trip.");
        return result;
    }
}

// Read only from a normalized, hash-verified user ROM. Keep the 64 small
// stock records in memory, never save a roster dump or copy the ROM.
internal sealed class StockRecords
{
    static readonly string[] Ids=(
        "the_rock steve_austin undertaker kane steven_richards mankind cactus_jack mick_foley "+
        "shawn_michaels triple_h x_pac mr_ass road_dogg chris_benoit dean_malenko perry_saturn "+
        "eddie_guerrero chris_jericho kurt_angle tazz test godfather dlo_brown val_venis "+
        "ken_shamrock rikishi grand_master_sexay scotty_too_hotty edge christian matt_hardy jeff_hardy "+
        "faarooq bradshaw d_von_dudley buh_buh_ray_dudley hardcore_holly crash big_boss_man albert "+
        "al_snow steve_blackman british_bulldog mark_henry viscera andre_the_giant bull_buchanan essa_rios "+
        "taka_michinoku chyna stephanie_mcmahon tori terri trish_stratus lita ivory "+
        "linda_mcmahon the_kat mae_young ho vince_mcmahon shane_mcmahon earl_hebner jim_ross").Split(' ');
    readonly Dictionary<string,byte[]> rows=new(StringComparer.OrdinalIgnoreCase);
    public string PathUsed {get;}
    internal IReadOnlyDictionary<string,byte[]> ChainFiles {get;}
    public byte[]? Get(string name)=>rows.TryGetValue(name,out var r)?(byte[])r.Clone():null;

    internal ushort[] ShirtPrint {get;}=new ushort[4096];
    void ReadPrint(byte[] rom){
        for(int half=0;half<2;half++){
            int p=0x16c31d8+(0x2195+half*2-1)*4;
            int Offset(int k)=>0x1bd150+(BinaryPrimitives.ReadInt32BigEndian(rom.AsSpan(p+4*k))&~1);
            var tex=HoganChain.Expand(rom.AsSpan(Offset(1),Offset(2)-Offset(1)),1032);
            for(int i=0;i<2048;i++){
                int index=(tex[8+i/2]>>(4*(i%2)))&15;
                ShirtPrint[half*2048+i]=BinaryPrimitives.ReadUInt16BigEndian(rom.AsSpan(Offset(0)+index*2));
            }
        }
    }
    public StockRecords(string path)
    {
        PathUsed=Path.GetFullPath(path);
        byte[] rom=ReadRom(PathUsed);
        ChainFiles=HoganChain.ReadParts(rom);
        ReadPrint(rom);
        int U16At(int p)=>BinaryPrimitives.ReadUInt16BigEndian(rom.AsSpan(p));
        uint U32At(int p)=>BinaryPrimitives.ReadUInt32BigEndian(rom.AsSpan(p));
        ReadOnlySpan<byte> FilePart(int id,int size)
        {
            int index=0x16c31d8+(id-1)*4;
            int start=checked((int)U32At(index));
            int end=checked((int)(U32At(index+4)&~1u));
            Require(id>0 && (start&1)==0 && end-start==size && end<=rom.Length-0x1bd150,
                "Unexpected Rev 1 roster record.");
            return rom.AsSpan(0x1bd150+start,size);
        }
        for(int i=0;i<Ids.Length;i++){
            int profile=checked((int)(U32At(0x47d24+16*(i+1))-0x80000000u)+0xc00);
            byte[] data=new byte[216];
            FilePart(U16At(profile+10),184).CopyTo(data);
            FilePart(U16At(profile+12),32).CopyTo(data.AsSpan(184));
            CpuLogic.Read(data);
            rows.Add(Ids[i],data);
        }
    }

    public static StockRecords? Discover(string folder)
    {
        try{
            if(!Directory.Exists(folder))return null;
            foreach(string path in Directory.EnumerateFiles(folder)
                .Where(x=>Path.GetExtension(x).ToLowerInvariant() is ".z64" or ".n64" or ".v64")
                .OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
                try{return new(path);}
                catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){}
            }
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        return null;
    }
}
