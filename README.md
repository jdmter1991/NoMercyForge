# No Mercy Forge

A Windows x64 converter for reviewed PS2 builds of SmackDown! Shut Your Mouth and Here Comes the Pain and the Ultimate No Mercy PC port. The C# library, desktop app and CLI read local files. The portable tool includes the .NET runtime. It contains no game, ROM, game-derived graphics, videos or music.

## Start here

1. Extract the entire portable ZIP to a new folder. Keep the executable beside its DLLs. Use an initialized, separate portable copy of Ultimate No Mercy. Let it import your WWF No Mercy (USA) (Rev 1) ROM once and close it.
2. Run `NoMercyForge.exe`. Select a supported ISO and the folder containing `Ultimate No Mercy.exe`, `portable.txt`, and `wrestlers`. Click **Load** if you typed a path. You can also pass the two paths as arguments.
3. **Export wrestlers…** opens the multi-select list with nothing checked. Filter by **New wrestlers** to add people such as Hollywood Hulk Hogan individually. Use **Stock replacements** or **Select all stock matches** to include upgrades. Selections persist across search and filters. Check **Selected only** before confirming. Replacements keep their original stats and moves. New wrestlers inherit a suggested base and available move overrides. Each row shows all outfit slots and mapped media. Mapped theme music and TitanTrons are on by default for new upgrades and additions. Clear either checkbox to omit it, or use --no-theme and --no-video on the CLI. Restore an older managed export before reinstalling with media. Repeating the operation skips managed matches. Custom folders are protected.
4. **Export to No Mercy** on the right handles a single selection. A match defaults to replacement. For a new wrestler review the suggested base, **Moveset**, optional entrance media and height. The file review shows the exact destination. Choose Yes to apply. Switch outfit thumbnails freely. All distinct outfits export in a fixed order by default. The first is also the fallback when the game requests an unused slot.
5. Open **Title belts** for the five mapped championship previews. **Export and Sync 5 Titles** installs the stock texture replacements and fits a separate 3D entrance belt to each supported, currently recorded champion. Run this again after changing champions, importing a holder or playing for the first time if no active reign has been recorded. Close the game before syncing.
6. Start the game normally. Find additions on the Shut Your Mouth page. File verification checks bytes. Inspect entrances, attire changes and grapples in the game to assess the fit.

## Copy to another Ultimate No Mercy installation

Choose **Export to → Export folder** and browse to a parent directory. Load the source, then choose a wrestler, matching roster, arena or title textures. The tool creates **Export** in that directory. Folder mode uses the standard 64 built-in wrestler IDs and needs no installed game. The direct **Ultimate No Mercy** mode still verifies the selected installation and records undo history.

Close the game. Back up the files you plan to replace. Copy the **contents** of Export beside Ultimate No Mercy.exe in an initialized, compatible installation. Merge the folders and replace matching stock wrestler.json files. Avoid merging onto custom wrestlers or an existing managed installation. Manual copies create no undo records. Champion-specific entrance belts depend on the target save and require direct title sync.

- Stock upgrades go in `wrestlers/No Mercy/<id>`.
- Additions go in `wrestlers/Shut Your Mouth/<id>` or `wrestlers/Here Comes the Pain/<id>`.
- Arena and title data go in `arenas/sym_2002_stage00` and `texturepacks/NoMercyForge_SYM_Titles`.

The same parent can collect distinct exports. Choose another parent when replacing a previously exported item. The CLI supports the same layout.

```powershell
New-Item -ItemType Directory -Force ./Mod
./forge.exe export-folder --source game.iso --out ./Mod --matches
./forge.exe export-folder --source game.iso --out ./Mod --entry 0322
./forge.exe export-folder --source game.iso --out ./Mod --titles
```

To export a mix of stock and new wrestlers, pass `--matches --select 0070,0322,0440` to `install` or `export-folder`. These primary source IDs select Kane, Hogan and Brock Lesnar on the reviewed NTSC SYM disc. Omitting `--select` keeps the CLI stock-only.

For a single stock replacement use `--entry 0070 --upgrade` instead of `--matches`. Theme music and TitanTrons default on when mapped.

## Disc profiles and PAC Editor

Use the reviewed NTSC SYM disc for the full workflow. PAL SYM (SLES_512.83, fingerprint prefix `030180b13b59`) and NTSC HCTP (SLUS_207.87, `729a0ede8dba`) support wrestler models, previews, portraits and outfit export. Their media, entrance overlays and championship sync are unmapped. HCTP additions inherit donor moves. The first four full outfits fill the four slots. Use the CLI with --one-outfit for extra variants. Restore an existing upgrade before switching discs.

The default fit estimates standing height from the primary mesh and uses the No Mercy height code in inches for normal presets. The 2002 Hogan addition uses 6′6″ (code 18) across all outfits and entrances. Special body presets use source proportions. All outfits share the same scale correction. Stances, footwear, hair and camera perspective can change the visible height.

**PAC Editor** lists and filters nested PAC and 16 KiB-header DPAC archives directly. Extract raw members, expand BPE, or replace a member in a new archive. The original stays untouched. For a nested edit, extract the inner archive, edit that copy and insert the result into a new outer archive. Input and output are limited to 128 MiB. DPAC entries use 256-byte lengths and 2 KiB sectors. Replacement files must already use the correct format and compression. The tool verifies each member after rebuilding. Test the result locally before use.

```powershell
./forge.exe pac-list --source CH2.PAC --out members.txt
./forge.exe pac-extract --source CH2.PAC --target EMD2/0322.pac --out 0322.pac
./forge.exe pac-list --source 0322.pac --out parts.txt
./forge.exe pac-extract --source 0322.pac --target 0002.yobj --out body.yobj
./forge.exe pac-inject --source 0322.pac --target 0002.yobj --inject body.yobj --out edited.pac
```

Use the exact names returned by the listing. Add `--unpack` to pac-extract to expand BPE. Other archive formats can use a trusted, separately installed PAC Editor with `--editor PATH_TO_pac_CMD.exe` for raw listing and extraction (8 MiB output limit). Open compatible extracted nested PACs through Browse for inspection. Archive access alone does not establish mesh, texture, skeleton or export compatibility.

## What was checked

| Component | Support |
| --- | --- |
| Source build | SLUS_204.83 NTSC. The reviewed five-archive fingerprint begins `c929cc0bccf7`. The loader accepts an ISO, a matching extracted tree, or supported individual PACs for inspection. Different builds are blocked for game export. |
| Target | Portable No Mercy-only import with USA Rev 1. Reference [Ultimate No Mercy source revision](https://github.com/shadynightinteractive/ultimate-no-mercy/tree/1395b1f870ecca243295d6d087576158ff348bf1). The tested standalone binary's exact source revision is unknown. No engine patch is required. |
| Roster | 37 matching identities and 82 distinct outfit slots on the local import. 24 unmatched entries and 9 requiring review excluded from batch. Counts vary with the installed roster. Reviewed aliases include Billy Gunn/Mr. Ass and The Big Valbowski/Val Venis. |
| Hogan | `CH2/EMD2/0322` black nWo, `0320` yellow bandanna, `0324` red bandanna. Single-outfit entrance layers are `0327` for Hollywood and `0326` for both red and yellow looks. New folder `sym_hollywood_hogan_2002` inherits from Kane and uses a native move preset. |
| Height | Default sizing follows the No Mercy height code or body preset, including the native stance scale. New wrestlers get the nearest native setting from their nominal disc size. Optional SYM sizing in single export uses the disc multiplier and a pelvis adjustment. Foot contact and paired animations vary with pose. |
| Moves and media | New wrestlers use source-informed No Mercy moves and donor fallbacks. Original PS2 animation clips are not retargeted. Some moves are approximations. A reviewed local media mapping produces PCM WAV and silent MPEG-2 video. The game plays the theme separately. |
| Championships | Undisputed → World, Tag → Tag, Intercontinental → IC, European → European and Hardcore → Hardcore. The alternate World Heavyweight model remains a preview. Women's and Light Heavyweight stay original. |
| Stages | Only `BG/STG/0000` is enabled for installation. It adds selectable SYM scenery with a stock RAW ring, stock simulation and static crowd. Other stage fits, cage matches and every camera angle have not been verified. |

### Arena crowd

For SYM stage 0000, **Auto** looks in the chosen game folder under `content/wwe13_arenas/raw_is_war_98_wwe13/stands.w13d`. If absent, Forge keeps the SYM crowd. Choose **3D** to supply a trusted W13D v3 file from another working arena. CLI arena commands accept `--stands PATH` and default to static without it. Restore the old arena before installing another version.

The experimental export keeps the SYM set, removes the static spectator draws and packages a local copy of the stands for the native renderer. Forge checks the file envelope. A working crowd asset and the game's own crowd settings determine playback. Seating and ramp alignment need in-game verification. No crowd assets ship with Forge.

### Export names and textures

Enter an optional **Export name** for an individual wrestler or type below a source name in **Export wrestlers**. Blank keeps the default. Names use up to 20 printable ASCII characters. The last word supplies the match label (up to 10 characters). Changing the label preserves the source slot, folder ID, original match target, moves and media. Check the preview on modified discs. The recognized modified SYM build pre-fills Scott Hall for Molly Holly (041) and Shane McMahon for Randy Orton (061). Their original source IDs and media stay in place. These two additions default to Triple H and Shane McMahon as their respective move bases. Hall uses a 6′7″ height estimate. Kurt Angle starts with 0052 (hair), then 0050 and 0054 on that build.

Select the outfit and open **Textures…** below the viewer. Choose a texture and use **Export PNG** for a standalone RGBA image. **Use texture from ISO** copies only the same texture name on the same entry and model member from a reviewed disc of the same game. **Import PNG** accepts matching dimensions. Body opacity corrections remain active. Use **Restore original** to remove one change. Session edits reset when loading a source or closing Forge. Save PNGs to reuse them later.

Entrance layers have separate IDs. Selecting a layer texture for a wrestler enables **This outfit only**. Batch exports still use all outfits and omit the shared override on multi-slot wrestlers. For Hogan's red shirt choose slot 2 or 3 and the 0326 FusaW2 texture. Both SYM discs supply a white feather PNG. Forge combines the model material colors for each section of the boa during preview and conversion. When syncing titles on a customized wrestler, keep the same texture choices loaded.

### Entrance outfits

The standard game supports one entrance override per wrestler. Multi-outfit exports leave that field empty so each slot enters in its own ring gear. For extra entrance clothing, click a thumbnail and check **This outfit only** in the individual export panel (CLI `--one-outfit`). **Entrance** previews the selected outfit’s accessory layer. Batch export always includes all slots. Restore old managed exports in Install history before exporting again. For manual copies, use a fresh Export folder and replace the old metadata. The reviewed pairs cover The Rock, Steve Austin, Undertaker, Kurt Angle, both Dudleys, DDP, Trish Stratus, Ric Flair, Hollywood Hogan, Rico, Chuck, The Hurricane, X-Pac, Shawn Michaels and Goldust. Review the fitted entry with **Entrance**. Edge's jackets fail the joint check and Jeff Hardy's cap clips through his hair, so these layers remain available for inspection. Large robes can intersect moving legs. Re-export older models to receive new entrance layers.

### Championship details

The five menu and waist pairs are HD PNG overrides under `texturepacks/NoMercyForge_SYM_Titles`. Enable texture packs in the port. The original waist mesh mirrors one half of the design, including small lettering. For a champion with a single-outfit Forge roster export, syncing also fits the full SYM mesh in `entrance.w13w`. Multi-outfit champions retain the title artwork without a shared 3D belt. A multiple champion gets the first applicable slot in World, Tag, IC, European, Hardcore order. A sample fit in the dialog is labeled when the holder has no managed wrestler.

The sync reads active reigns from the portable career sidecar. It never writes a save. It does not update ownership while the game is running. An absent, empty or stale sidecar can leave the model out of date. The normal No Mercy belt renderer and title system remain in the game. Stock wrestlers without a converted model receive artwork only. Keep backups before changing game or port versions.

### Inspect, map and undo

Use **Face** to inspect a close-up. Drag to orbit, right-drag to pan, scroll to zoom and double-click to reset. Toggle **Entrance** on Hollywood to inspect his shades, shirt and boa, including individual layer materials. The viewer also offers joints, weights and wireframe. **Compare export** shows a decoded weighted bind pose. **Save GLB** creates a local inspection scene. **Save package** writes separate local packages or belt preview pictures outside the game.

**Roster mapping** opens the per-character comparison. Save or open a version 1 JSON project of the form `{ "Version": 1, "Build": "...", "Decisions": [...] }`. Action values are `Add`, `Upgrade` and `Skip`. Double-click a row to review the selected action in single export. The batch dialog independently checks the installed roster and uses its own selection. Swapped profiles on the modified disc require visual review, especially WSM, Jazz, Molly Holly and Michael Cole. Odd lower-detail variants and duplicate models do not consume additional outfit slots.

**Install history** verifies or undoes a single install. **Undo roster exports** restores stock files and removes additions from all active batches. Individually reinstalled versions have different transaction IDs and remain separate. Use **Restore No Mercy titles** to undo championship art and entrance changes while the source is available. Keep `.NoMercyForge` in the game folder for the journals and backups. If interrupted, restore the pending entry or batch first. On a conflict, preserve any user modifications elsewhere before restoring the recorded bytes. Close the game while making changes. Never delete a stock wrestler folder to remove a replacement.

## CLI and builds

Use PowerShell from the extracted portable folder. Replace the three placeholders with local paths. Quotes preserve spaces.

```powershell
$source = "path to reviewed SYM.iso"
$game = "path to initialized portable game"
$rom = "path to USA Rev 1.z64"
.\forge.exe validate --rom $rom
.\forge.exe scan --source $source
.\forge.exe inspect --source $source --entry 0322
.\forge.exe preview-report --source $source --entry 0322
.\forge.exe moves --source $source --entry 0322
.\forge.exe validate --source $source --all
.\forge.exe plan --source $source --game $game --matches
.\forge.exe install --source $source --game $game --matches
.\forge.exe titles --source $source --game $game --apply
.\forge.exe verify --game $game --titles
.\forge.exe titles --source $source --game $game --undo
.\forge.exe rollback --game $game --matches
.\scripts\Hogan.ps1 -Source $source -Game $game
```

The smoke script is read-only unless you pass `-Install`. For one wrestler, use `plan` then `install` with `--entry 0322` or `--entry 0070 --upgrade --no-theme --no-video`. Single CLI exports add by default. Use `--upgrade` explicitly to request a replacement. `--sym-size` selects SYM sizing. `--one-outfit` restricts a single CLI export. `--donor ID` overrides the suggested base. Use `verify --game $game --id ID` or `rollback --game $game --id ID`. The arena ID is `sym_2002_stage00`.

`convert --source $source --entry 0322 --glb --out ".\inspect.glb"` exports a local scene. `extract --source $source --entry 0322 --member 2 --out ".\model.yobj"` extracts a decoded member. Other useful commands include `map` for the whole identity table and `titles` without flags for a title dry run. The CLI writes JSON. Exit codes are 0 for success, 2 for arguments, 3 for validation, 4 for I/O, 130 for cancellation and 1 for other failures.

Build from the repository root in PowerShell with a .NET 10 SDK and Windows x64 targeting support.

```powershell
dotnet run --project tests/Forge.Tests -c Release
.\build.ps1 -Destination .\publish
```

The build produces both executables in one self-contained directory. CI uses synthetic fixtures. Technical details are in [geometry](docs/Geometry.md), [surfaces](docs/Surfaces.md), [target integration](docs/Target.md) and [move matching](docs/NewMoves.md).

Keep any locally derived assets, saves, screenshots, paths and logs out of version control and distribution. The standalone runtime ships with its license and third-party notices.
