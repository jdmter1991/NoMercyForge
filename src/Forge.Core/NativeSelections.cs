using System.Text.Json;
using System.Buffers.Binary;
using static Forge.Core.Formats;
namespace Forge.Core;

// These are editor selections for user-created characters. Each Type has
// 82 bytes. The move bank is the Preview 6 custom editor format (320+32).
internal sealed record NativeSelection(int[][] Types,string Profile,int Style,int[] Logic) {
    static readonly Lazy<NativeSelection[]> Data=new(()=>{
        using var s=typeof(NativeSelection).Assembly.GetManifestResourceStream("Forge.NativeSelections.json")!;
        var rows=JsonSerializer.Deserialize<NativeSelection[]>(s)!;
        Require(rows.Length==14 && rows.All(x=>x.Types.Length==4 && x.Types.All(t=>t.Length==82 && t.All(n=>n>=0 && n<=255))
            && x.Profile.Length==704 && x.Logic.Length==13 && x.Style is >=0 and <23),"Invalid Preview 6 selections.");
        return rows;
    });
    public static NativeSelection Get(int slot)=>Data.Value[slot-1];
    internal static ListPick Prepare(ListPick row){
        if(row.Caw is not {Slot:>=1 and <=14} c)return row;
        var native=Get(c.Slot);
        var stats=c.Abilities.ToArray();
        native.Logic.CopyTo(stats,42);
        if(c.Slot<=6){
            // Preserve personal finishers and appearance. Differentiate two
            // original pairs with identical moves using a strike and grapple.
            var choices=c.Moves.ToArray();
            if(c.Slot is 5 or 6){
                choices[1]=[c.Slot==5?120:250,0,0,0];
                choices[71]=[c.Slot==5?2140:1950,0,0,0];
            }
            var packed=new byte[216];
            Convert.FromHexString(c.PackedStats).CopyTo(packed,184);
            var revised=CpuLogic.FromValues(native.Logic).Apply(packed,false);
            return row with{Caw=c with{Moves=choices,Abilities=stats,PackedStats=Convert.ToHexString(revised.AsSpan(184))}};
        }
        var appearance=Convert.FromHexString(c.Appearance);
        for(int i=0;i<38;i++)appearance[i]=(byte)native.Types[0][32+i];
        return row with{Original=null,Caw=c with{Moves=BacklashRom.Complete.Items.Single(x=>x.Caw!.Slot==c.Slot).Caw!.Moves,Abilities=stats,Appearance=Convert.ToHexString(appearance),
            PackedStats=native.Profile.Substring(640).ToUpperInvariant()}};
    }
}

public sealed partial class BacklashRom {
    byte[]? movementRecords;
    Dictionary<string,byte[]> ReadMovement(int style){
        var files=new Dictionary<string,byte[]>();
        int tableStart=table+(0x2bf-1)*4;
        int from=origin+(D(data,tableStart)&~1);
        int to=origin+(D(data,tableStart+4)&~1);
        movementRecords??=HoganChain.Expand(data.AsSpan(from,to-from),D(data,from));
        object Section(int first,int count){
            var names=new string[count];var headers=new string[count];
            for(int k=0;k<count;k++){
                int file=U(data,0x20b310+style*16+2*(first+k));
                int pos=table+(file-1)*4;
                int a=origin+(D(data,pos)&~1),b=origin+(D(data,pos+4)&~1);
                Require(b>=a+102 && b<=data.Length && U(data,a+2)>0 && 4+98*((U(data,a+2)+1)/2)<=b-a,"Incomplete movement file.");
                names[k]=$"motion_{file:x4}.bin";
                files[names[k]]=data[a..b];
                headers[k]=Convert.ToHexString(movementRecords,(file-0x2dd9)*36,36);
            }
            return new{anims=names,records=headers};
        }
        files["movex.json"]=JsonSerializer.SerializeToUtf8Bytes(new{stance=Section(0,1),walk=Section(1,6)});
        return files;
    }

}
