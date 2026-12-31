using System.Diagnostics;
using System.Text.Json;
using static Forge.Core.Formats;

namespace Forge.Core;

/// <summary>One add-only, isolated folder arena. A same-volume directory rename is
/// the commit point. Restoration archives the directory outside arena discovery.</summary>
public sealed class ArenaInstall
{
    public const string Identity = "sym_2002_stage00";
    private const string Picture = "arena.w13", Metadata = "arena.json";
    private readonly string root, arenas, active, history, home, journal;
    private sealed record Receipt(string State, string PictureHash, string MetadataHash, string Archive, string? StandsHash=null);

    public ArenaInstall(string root)
    {
        this.root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        arenas = Path.Combine(this.root, "arenas");
        active = Path.Combine(arenas, Identity);
        history = Path.Combine(this.root, ".NoMercyForge");
        home = Path.Combine(history, "arenas", Identity);
        journal = Path.Combine(home, "receipt.json");
        Require(Directory.Exists(arenas) && File.Exists(Path.Combine(this.root, "portable.txt")) &&
            File.Exists(Path.Combine(this.root, "Ultimate No Mercy.exe")), "Choose an initialized portable target");
        CheckPaths();
    }

    private static void NoLink(string path)
    {
        var node = new FileInfo(path);
        Require(node.LinkTarget == null && (!(node.Exists || Directory.Exists(path)) ||
            !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)), "Linked arena paths are unsupported");
    }

    private void CheckPaths()
    {
        foreach (var p in new[] {root, arenas, active, history, Path.Combine(history, "arenas"),
                 home, journal, Path.Combine(history, "session.lock")})
            NoLink(p);
    }

    private FileStream Lock()
    {
        foreach (var p in Process.GetProcessesByName("Ultimate No Mercy"))
            using (p) Require(p.HasExited, "Close Ultimate No Mercy before changing arena files");
        CheckPaths();
        Directory.CreateDirectory(home);
        return new FileStream(Path.Combine(history, "session.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
    }

    private Receipt? Load()
    {
        CheckPaths();
        if (!File.Exists(journal)) return null;
        Require(new FileInfo(journal).Length <= 4096, "Invalid arena receipt");
        return JsonSerializer.Deserialize<Receipt>(File.ReadAllBytes(journal))
            ?? throw new InvalidDataException("Missing arena receipt data");
    }

    private void Record(Receipt receipt)
    {
        string temp = Path.Combine(home, Guid.NewGuid().ToString("N") + ".json");
        using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
        {
            JsonSerializer.Serialize(file, receipt);
            file.Flush(true);
        }
        File.Move(temp, journal, true);
    }

    private static void CheckOwned(string path, Receipt receipt)
    {
        NoLink(path);
        Require(Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Take(4).Count() == (receipt.StandsHash==null?2:3),
            "Arena folder missing or changed. Preserving all later edits.");
        var files=new List<(string,string)>{(Picture, receipt.PictureHash), (Metadata, receipt.MetadataHash)};
        if(receipt.StandsHash!=null)files.Add((ArenaCrowd.FileName,receipt.StandsHash));
        foreach (var pair in files)
        {
            string file = Path.Combine(path, pair.Item1);
            NoLink(file);
            Require(File.Exists(file) && new FileInfo(file).Length <= (pair.Item1==ArenaCrowd.FileName?ArenaCrowd.Limit:32*1024*1024) &&
                    Sha(File.ReadAllBytes(file)) == pair.Item2,
                    "Arena file missing or changed. Preserving all later edits.");
        }
    }

    private InstallPlan Result(string action, long size = 0) =>
        new(Identity, active, action, "game_arena 0", size == 0 ? [] : [Picture, Metadata], size);

    public InstallPlan Plan(ArenaPackage package)
    {
        ArenaExport.Validate(package.Picture);
        // Pin both W13A layouts and the corresponding metadata. Crowd data is supplied locally.
        if(package.Stands!=null){
            ArenaCrowd.Validate(package.Stands);
            Require((Sha(package.Picture) is "816f38ce0d03a92d7bb97eca7c1a81b625fd85ece4cfc235649e655f2f16e819" or
                "54715edc3b23a215345f6a39d113352d4d04a5813db15c41d8db5d03be064967") &&
                Sha(package.Metadata)=="b6bb36d243d1a5c9f7830e41232a87006ecf36a7070b385589592e2b5e7de543","Unknown 3D crowd arena layout.");
        }else Require((Sha(package.Picture) is "8f96bd7d54443424beef2d7d9f8b6ce571acd3850937f96abd04cebf0617ac79" or
            "6434e972625ee6bace9a624098d0e0be8de8ae649a0f7a6b12715f1a996f7969") &&
            Sha(package.Metadata) == "3d9acd5e988272507f55f2abe3d241a240a0330f99158e121e3ac8ee9680efbf",
            "This arena differs from the tested fit. Use preview export only.");
        var receipt = Load();
        if (Directory.Exists(active))
        {
            Verify();
            Require(receipt!.PictureHash == Sha(package.Picture) && receipt.MetadataHash == Sha(package.Metadata) &&
                    receipt.StandsHash==(package.Stands==null?null:Sha(package.Stands)),
                "Another arena version is active");
            return Result("Unchanged");
        }
        Require(!File.Exists(active), "Arena path is occupied");
        Require(receipt == null || receipt.State is "Restored" or "Pending" or "Retiring",
            "Installed arena folder is missing. Check for a rename before adding another copy.");
        // Changing the sorted position of an existing custom arena can change its
        // numerical selection. This profile was tested as the sole custom folder.
        Require(!Directory.EnumerateDirectories(arenas).Any(dir =>
            !Path.GetFileName(dir).StartsWith('_') && File.Exists(Path.Combine(dir, Metadata))),
            "Existing custom arenas require a selection-order review. Use a separate portable target.");
        return new(Identity,active,"Add","game_arena 0",package.Files().Keys.ToArray(),package.Files().Values.Sum(x=>x.LongLength));
    }

    public InstallPlan Verify()
    {
        var receipt = Load();
        if (receipt == null || receipt.State is not ("Active" or "Pending" or "Retiring"))
            throw new InvalidDataException("No owned arena at this target");
        CheckOwned(active, receipt);
        return Result("Verified");
    }

    public InstallPlan Apply(ArenaPackage package)
    {
        using var held = Lock();
        var plan = Plan(package);
        if (plan.Action == "Unchanged") return plan;
        Require(new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace > plan.Bytes + 1_048_576,
            "Insufficient free space for arena staging");
        string staged = Path.Combine(home, Guid.NewGuid().ToString("N"));
        var receipt = new Receipt("Pending", Sha(package.Picture), Sha(package.Metadata), "",package.Stands==null?null:Sha(package.Stands));
        Directory.CreateDirectory(staged);
        foreach (var (name,data) in package.Files())
        {
            using var file = new FileStream(Path.Combine(staged, name), FileMode.CreateNew, FileAccess.Write);
            file.Write(data);
            file.Flush(true);
        }
        CheckOwned(staged, receipt);
        Record(receipt);
        CheckPaths();
        Directory.Move(staged, active);
        // If interrupted here, Pending + an exact owned folder is recoverable
        // via Verify/Rollback. Pending without the folder can be retried.
        Record(receipt with { State = "Active" });
        return plan;
    }

    public InstallPlan Rollback()
    {
        using var held = Lock();
        var receipt = Load() ?? throw new InvalidDataException("No arena installation recorded");
        if (!Directory.Exists(active) && receipt.State is "Pending" or "Retiring" or "Restored")
        {
            Record(receipt with { State = "Restored" });
            return Result("Unchanged");
        }
        Verify();
        string archive = "restored-" + Guid.NewGuid().ToString("N");
        Record(receipt with { State = "Retiring", Archive = archive });
        CheckOwned(active, receipt);
        Directory.Move(active, Path.Combine(home, archive));
        Record(receipt with { State = "Restored", Archive = archive });
        return Result("Restored");
    }
}
