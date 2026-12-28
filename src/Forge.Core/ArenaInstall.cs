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
    private sealed record Receipt(string State, string PictureHash, string MetadataHash, string Archive);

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
        Require(Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Take(3).Count() == 2,
            "Arena folder missing or changed. Preserving all later edits.");
        foreach (var pair in new[] {(Picture, receipt.PictureHash), (Metadata, receipt.MetadataHash)})
        {
            string file = Path.Combine(path, pair.Item1);
            NoLink(file);
            Require(File.Exists(file) && new FileInfo(file).Length <= 32*1024*1024 &&
                    Sha(File.ReadAllBytes(file)) == pair.Item2,
                    "Arena file missing or changed. Preserving all later edits.");
        }
    }

    private InstallPlan Result(string action, long size = 0) =>
        new(Identity, active, action, "game_arena 0", size == 0 ? [] : [Picture, Metadata], size);

    public InstallPlan Plan(ArenaPackage package)
    {
        ArenaExport.Validate(package.Picture);
        // Accept only the two exact artifacts exercised in the isolated match.
        Require(Sha(package.Picture) == "9c9a52e37eaad5b8c9682ef8e91ca22e362dd91310eb331e46a77ce8915eb657" &&
            Sha(package.Metadata) == "b4123ff58cb7c89758012587e5d214a51383ce88717900d211a5ffc6e109ca24",
            "This arena differs from the tested fit. Use preview export only.");
        var receipt = Load();
        if (Directory.Exists(active))
        {
            Verify();
            Require(receipt!.PictureHash == Sha(package.Picture) && receipt.MetadataHash == Sha(package.Metadata),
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
        return Result("Add", package.Picture.LongLength + package.Metadata.LongLength);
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
        var receipt = new Receipt("Pending", Sha(package.Picture), Sha(package.Metadata), "");
        Directory.CreateDirectory(staged);
        foreach (var pair in new[] {(Picture, package.Picture), (Metadata, package.Metadata)})
        {
            using var file = new FileStream(Path.Combine(staged, pair.Item1), FileMode.CreateNew, FileAccess.Write);
            file.Write(pair.Item2);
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
