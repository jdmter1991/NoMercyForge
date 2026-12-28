using System.Globalization;
using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>One resolved selection. Offset is a byte offset in the source CHAR record.</summary>
public sealed record SymMove(int Offset, int Id, string Name, int Category);

/// <summary>Disc move names and IDs for a reviewed SYM wrestler, independent of any target move choice.</summary>
public sealed record SymMoveProfile(string Profile, string Name, SymMove First, SymMove Second, SymMove[] Moves)
{
    public static SymMoveProfile? Read(Catalog c, Entry e)
    {
        if (!c.Reviewed || c.MoveTable is not { } table || e.Kind!="Wrestler" || e.Id.Length!=4 ||
            !int.TryParse(e.Id.AsSpan(0,3),NumberStyles.None,CultureInfo.InvariantCulture,out int n) ||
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
        return first==null || second==null ? null : new(profile,e.Name,first,second,moves.ToArray());
    }
}

internal sealed class SymMoveTable
{
    internal const int Size=487424;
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
        if (archive.Length!=Size || Sha(archive)!=Digest) return null;
        // The reviewed MOVE group has three named entries. CATE is second.
        Require(archive.AsSpan().StartsWith("DPAC"u8) && Label(archive,0x800,4)=="MOVE" &&
                Label(archive,0x810,4)=="CATE","Unexpected move archive");
        int start=0x4000+2048*U16(archive,0x814), length=256*U16(archive,0x816);
        Require(start<=archive.Length-length,"Move catalog outside archive");
        var data=archive[start..(start+length)];
        var categories=Members(data);
        Require(categories.Count==48,"Unexpected move category count");
        var result=new SymMoveTable();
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
