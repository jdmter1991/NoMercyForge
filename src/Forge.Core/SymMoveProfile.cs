using System.Globalization;
using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>One resolved selection. Offset is a byte offset in the source CHAR record.</summary>
public sealed record SymMove(int Offset, int Id, string Name, int Category);

/// <summary>Disc move names and IDs for a reviewed SYM wrestler, independent of any target move choice.</summary>
public sealed record SymMoveProfile(string Profile, string Name, SymMove First, SymMove Second, SymMove[] Moves)
{
    public string? CpuProfile {get;init;}
    public int[] Ratings {get;init;}=[];

    static SymMoveProfile? HctpProfile(Catalog c,Entry e,SymMoveTable table)
    {
        if(e.Id=="6300" || !int.TryParse(e.Family,out var number))return null;
        Require(c.Find(e.Key)==e,"Foreign HCTP wrestler selection");
        string key=number.ToString("D4",CultureInfo.InvariantCulture);
        var source=c.Entries.FirstOrDefault(x=>x.Key=="M/CHAR/"+key);
        if(source==null)return null;
        byte[] record=Expand(c.Raw(source));
        if(record.Length!=365 || Label(record,278,40)!=e.Name)return null;
        var list=new List<SymMove>();
        // The labels and IDs come from this disc's WAZA records. Its fields
        // are not in SYM menu order, so only 0x20 and 0x22 are finishers.
        for(int p=18;p<276;p+=2){
            int id=U16(record,p);
            if(id!=0 && table.Lookup(id,0) is { } hit)
                list.Add(new(p,id,hit.Name,p is 32 or 34?3:0));
        }
        var a=list.Find(x=>x.Offset==32);
        var b=list.Find(x=>x.Offset==34);
        return a==null || b==null?null:new(key,e.Name,a,b,list.ToArray()){
            CpuProfile=table.CpuProfile(number),Ratings=record[..5].Select(x=>(int)x).ToArray()
        };
    }

    public static SymMoveProfile? Read(Catalog c, Entry e)
    {
        if (!c.Reviewed || c.MoveTable is not { } table || e.Kind!="Wrestler" || e.Id.Length!=4 ||
            e.ReplacementName!=null)return null;
        if(c.Hctp)return HctpProfile(c,e,table);
        if (!int.TryParse(e.Id.AsSpan(0,3),NumberStyles.None,CultureInfo.InvariantCulture,out int n) ||
            n is >66 and (<90 or >92)) return null;
        Require(c.Find(e.Key)==e,"Foreign SYM wrestler selection");
        string profile = "0"+e.Id[..3];
        byte[] record = c.Raw(c.Find("M/CHAR/"+profile));
        Require(record.Length>320 && U16(record,246)==n && Label(record,248,40)==e.Name &&
                (n>66 || record[320]==n),"Inconsistent SYM move profile");

        var moves = new List<SymMove>();
        // Fixed categories are constrained by their source field. The three
        // variable fields may reference several menus, so match them by ID.
        for (int offset=0x0a;offset<=0xf2;offset+=2)
        {
            int category = offset switch
            {
                <=0x12=>1, <=0x16=>2, <=0x1a=>3, <=0x24=>4, <=0x36=>5,
                <=0x44=>6, <=0x4e=>7, <=0x58=>8, <=0x62=>9, <=0x6c=>10,
                0x6e=>-1, <=0x72=>11, <=0x76=>12, <=0x7c=>13, 0x7e=>16,
                <=0x88=>17, <=0x92=>18, <=0x96=>19, <=0x9a=>20, 0x9c=>21,
                <=0xa6=>22, 0xa8=>23, 0xaa=>24, 0xac=>25, 0xae=>26,
                <=0xb6=>28, <=0xba=>29, <=0xbe=>30, 0xc0=>-1, 0xc2=>32,
                0xc4=>33, <=0xca=>34, <=0xd4=>35, <=0xde=>36, 0xe0=>37,
                <=0xe8=>-1, <=0xec=>6, _=>0
            };
            if (category<0) continue;
            int id = U16(record,offset);
            if (table.Lookup(id,category) is { } hit)
                moves.Add(new SymMove(offset,id,hit.Name,hit.Category));
        }
        var first=moves.Find(x=>x.Offset==0x18);
        var second=moves.Find(x=>x.Offset==0x1a);
        return first==null || second==null ? null : new(profile,e.Name,first,second,moves.ToArray()){
            CpuProfile=table.CpuProfile(n),Ratings=record[..8].Select(x=>(int)x).ToArray()
        };
    }
}

internal sealed class SymMoveTable
{
    internal const int Size=487424,PalSize=485376,HctpSize=14786560,HaloSize=8947712;
    const string PalDigest="83e18d311fbedd154e71f12c5e0b529387df07a77f1a1cec982bd32bf808509b";
    const string HctpDigest="2b4b47d7f75d86955ecc002bd7ae8059f241292d36404701e2ef0a6bf73fe370";
    readonly Dictionary<int,string> cpu=[];
    internal string? CpuProfile(int number)=>cpu.GetValueOrDefault(number);
    internal static SymMoveTable? ParseHctp(byte[] archive,byte[]? assignments)
    {
        if(archive.Length!=HctpSize || Sha(archive)!=HctpDigest)return null;
        Require(Label(archive,0x810,4)=="WAZA","Unexpected HCTP menu archive.");
        int waza=0x4000+2048*U16(archive,0x814);
        int n=I32(archive,waza+4);
        Require(n==1861 && waza+16+n*64<=archive.Length,"Unexpected HCTP move count.");
        var result=new SymMoveTable();
        for(int i=0;i<n;i++){
            int p=waza+16+64*i;
            string name=Label(archive,p+16,32);
            if(name!="")result.ordinary.Add(U16(archive,p+56),(0,name));
        }
        // HALO.PAC COM/SSLI, one 32-byte assignment row per source profile.
        if(assignments?.Length==4096 && Sha(assignments)=="220b5c61b0b97ebfbda1de9ec01d47fd00cdbc746316e6608b7221c9beed2f1d"){
            for(int i=0;i<100;i++){
                string id=Label(assignments,i*32+5,4);
                if(id.StartsWith("SM",StringComparison.Ordinal) && int.TryParse(id.AsSpan(2),out _))
                    result.cpu[i]=id;
            }
        }
        return result;
    }
    const string Digest="f6e976d105ba5d6d9cae6091d392d0e1e2f4f8b5ce4fa61c40ecd4f615c6873c";
    readonly Dictionary<(int Category,int Id),string> names=[];
    readonly Dictionary<int,(int Category,string Name)> ordinary=[];

    internal (int Category,string Name)? Lookup(int id,int category)
    {
        if (category==0) return ordinary.TryGetValue(id,out var hit)?hit:null;
        return names.TryGetValue((category,id),out var name)?(category,name):null;
    }

    internal static SymMoveTable? Parse(byte[] archive)
    {
        if (archive.Length is not (Size or PalSize) || Sha(archive)!=(archive.Length==Size?Digest:PalDigest))return null;
        // The reviewed MOVE group has three named entries. CATE is second.
        Require(archive.AsSpan().StartsWith("DPAC"u8) && Label(archive,0x800,4)=="MOVE" &&
                Label(archive,0x810,4)=="CATE","Unexpected move archive");
        int start=0x4000+2048*U16(archive,0x814), length=256*U16(archive,0x816);
        Require(start<=archive.Length-length,"Move catalog outside archive");
        var data=archive[start..(start+length)];
        var categories=Members(data);
        Require(categories.Count==48,"Unexpected move category count");
        var result=new SymMoveTable();
        // COM4/ALL member 2000 is the per-wrestler assignment, not a
        // decision tree. A roster number cannot index the trees directly.
        Require(Label(archive,0x820,4)=="COM4" && Label(archive,0x828,4)=="ALL","Missing CPU profile table.");
        int offset=0x4000+2048*U16(archive,0x82c);
        var choices=archive[offset..(offset+256*U16(archive,0x82e))];
        var members=Members(choices);
        byte[] map=Expand(choices[members[2000]]);
        Require(I32(map,0)==100 && map.Length==804,"Unexpected COM4 profile count.");
        for(int i=0;i<100;i++){
            int tree=map[4+i*8];
            Require(members.ContainsKey(tree),"Missing SYM decision tree.");
            result.cpu[i]="COM4/"+tree.ToString(CultureInfo.InvariantCulture);
        }
        foreach(var (category,range) in categories.OrderBy(p=>p.Key))
        {
            byte[] menu=data[range];
            int count=I32(menu,0);
            Require(count is >=0 and <=1024 && menu.Length==4+42*count,"Bad move menu length");
            // First come the 40-byte records. The trailing 16-bit ordering
            // array is separate and must not be added to the record stride.
            for(int i=0;i<count;i++)
            {
                int pos=4+40*i;
                int id=U16(menu,pos);
                string name=Label(menu,pos+8,32);
                if (name.Length==0) continue;
                result.names[(category,id)]=name;
                if(category is >=4 and <=37)result.ordinary.TryAdd(id,(category,name));
            }
        }
        return result;
    }
}
