# No Mercy Forge

A Windows x64 converter for reviewed PS2 builds of SmackDown! Shut Your Mouth and Here Comes the Pain and the Ultimate No Mercy PC port. The C# library, desktop app and CLI read local files. The portable tool includes the .NET runtime. It contains no game, ROM, game-derived graphics, videos or music.

## Windows x64 downloads

[Download Forge 0.6.15 for Windows x64](https://github.com/jdmter1991/NoMercyForge/releases/download/v0.6.15/NoMercyForge-0.6.15-win-x64.zip) · [SHA-256 checksum](https://github.com/jdmter1991/NoMercyForge/releases/download/v0.6.15/SHA256SUMS.txt) · [Release notes](https://github.com/jdmter1991/NoMercyForge/releases/tag/v0.6.15)

**[Entrance audio in 0.6.15](docs/How-to-use.md#entrance-audio-in-0615)** · Re-export Bubba Ray Dudley, Chris Jericho, Debra and Scotty 2 Hotty to apply the playback fix. Forge indexes their TitanTrons and keeps the original stereo themes. You can update just those four wrestlers.

**Upgrading** · Close Forge and the game. Extract the entire NoMercyForge folder. Keep your Lists and TexturePacks folders, including any private .forgepack file. [Follow the installation guide](docs/How-to-use.md#install-the-matched-versions) and re-export the affected wrestlers to apply changes.

**[Export saved lists](docs/How-to-use.md#export-saved-lists)** · Choose Vanilla replacements with custom additions for the former 2002 roster. Sting now walks in and Warrior sprints and slides, both empty-handed. Their individual moves and CPU choices are preserved. The HCTP logo placeholder stays off. The OVW choices export as Leviathan and The Prototype.

**[Three roster presets](docs/How-to-use.md#ultimate-no-mercy-presets)** · Choose Vanilla replacements, Vanilla replacements with custom additions, or Custom CAWs. The six personal recipes use your local ROMs. Slots 7–14 require the private texture pack. [Bonus Arenas](docs/How-to-use.md#bonus-arenas) are optional.

**Personal build** · This installation includes the [Project64 tab](docs/How-to-use.md#project64-and-wwf-backlash). Keep this build and your private packs for personal use. The standard GitHub ZIP does not include that tab.

**Ultimate No Mercy** · Use the HD engine for mixed PS2 rosters. Choose the initialized game folder, review your selection and export with the game closed. Launch Ultimate No Mercy directly once the export finishes.

**HD belts** · [Load HCTP HD belt textures](docs/How-to-use.md#optional-hd-title-textures) from your own extracted HD 2.1 pack.

| Download | Where it goes |
| --- | --- |
| [Ultimate No Mercy 0.88.1 base game files](https://github.com/shadynightinteractive/ultimate-no-mercy/releases/tag/v0.88.1) | Extract the complete UltimateNoMercy-0.88.1.zip. Supply your own ROM during setup. |
| [HD engine ZIP](https://github.com/jdmter1991/ultimate-no-mercy-hd-folders/releases/download/v0.88.1-hd.2/UNM-HD-0.88.1-hd.2-win-x64.zip) · [Release notes and checksum](https://github.com/jdmter1991/ultimate-no-mercy-hd-folders/releases/tag/v0.88.1-hd.2) | Replace only Ultimate No Mercy.exe in a copy of the initialized 0.88.1 folder. |
| [Latest released Forge ZIP](https://github.com/jdmter1991/NoMercyForge/releases/latest) · [Release notes and checksum](https://github.com/jdmter1991/NoMercyForge/releases/latest) | Extract the NoMercyForge folder separately. |

The HD download is an **executable upgrade** for 0.88.1. Keep the base package's DLLs and folders. Choose the Windows ZIP assets on GitHub. The automatic source archives do not include the programs.

[Step-by-step Windows guide](https://github.com/jdmter1991/NoMercyForge/blob/main/docs/How-to-use.md)

Choose **Ultimate No Mercy folder** for direct installation or **Forge export folder** for a copyable overlay beside the tool. Selected assets go under `wrestlers/Forge`, `arenas` and `texturepacks`. Repeat exports prioritize new selections and preserve other Forge wrestlers. Keep the game closed while updating files.

Open **Export wrestlers…**, check the desired rows and confirm. **Separate source-game category** keeps the original wrestlers. Turn it off to replace matched stock wrestlers.

**Upgrading a roster?** Re-export Chris Benoit in stock replacement mode to put his HD outfits on Superstars 1. See [Benoit and shared costumes](docs/How-to-use.md#replacing-benoit-and-shared-costumes) for requirements, Lawler, Debra and other alternate Types.

## Start here

1. Run Ultimate No Mercy 0.88.1 once with your own **WWF No Mercy (USA) (Rev 1)** ROM. Reach the main menu, quit and duplicate the complete game folder. Keep the original as a backup.
2. Extract the HD ZIP separately. From its `UNM-HD` folder, copy only `Ultimate No Mercy.exe` into the duplicate, replacing the executable there. For future game updates, wait for a matching HD version.
3. Extract Forge separately and run **NoMercyForge.exe**. Open your supported PS2 ISO, select **Ultimate No Mercy folder** and browse to the duplicate containing the HD executable. Keep the game closed during export.
4. **Export wrestlers…** opens the multi-select list with nothing checked. Filter by **New wrestlers** to add people such as Hollywood Hulk Hogan individually. Use **Stock replacements** or **Select all stock matches** to include upgrades. Selections persist across search and filters. Check **Selected only** before confirming. Replacements keep their original stats and moves unless you opt in to changes. New wrestlers inherit a suggested base and available move overrides. Each row shows all outfit slots and mapped media. Mapped theme music and TitanTrons are on by default for new upgrades and additions. Clear either checkbox to omit it, or use --no-theme and --no-video on the CLI.
5. Use **Export wrestler** for a single wrestler. Pick **This outfit only** to keep just the selected look. Every mapped outfit receives its own entrance gear. The full-detail body stays active for the whole match.
6. Open **Title belts** to preview or export championship textures.
7. Close Forge and run **Ultimate No Mercy.exe** directly. Enable **Full Entrances**, **Smooth Motion** and texture packs for title graphics. Check Superstar Select for your source category. You can play without Forge or the source ISO. To roll back, start the untouched original installation.

## Play after export

Open NoMercyForge.exe and click **Launch Game**. Leave the ISO field empty. Forge detects a game installed above its folder or asks for the initialized game directory. It remembers your selection. **Ultimate No Mercy folder** plays installed files. **Forge export folder** stages that export for the session, keeping installed files intact. If a native catalog is already installed, play it directly or use a clean game for a different portable roster.

## Game compatibility

Copy the contents of Export, including dot-prefixed files, into the game folder. Use a clean destination for the first export. When migrating from 0.4.0, move the old `wrestlers/Forge` outside the game first and re-export your selection. Keep a backup of earlier exports. Avoid merging two versions of the same collection.

## Native folder export

1. Select **Ultimate No Mercy folder** and browse to the initialized test installation containing the [HD folder engine](https://github.com/jdmter1991/ultimate-no-mercy-hd-folders/releases/tag/v0.88.1-hd.2). Use the same game version as the engine build.
2. Open your own ISO. Choose **Export wrestlers…**, check only the entries you want, and review the media and outfit columns. Leave the separate source-game category checked to keep the original roster. For an existing slot, turn that option off and choose its replacement.
3. Export titles and supported arenas separately to the same destination. The arena layout and title graphics use the existing game loaders. Turn on texture packs and full entrances in the game. A title picture replacement changes waist and menu art. It does not create an extra championship slot or guarantee a new 3D belt on every champion.
4. Close Forge. Start Ultimate No Mercy.exe normally. The V2 client reads the collection at startup, binds models when slots change and plays mapped media itself. Keep the initialized game and exported files. The source ISO is needed only for conversion.
5. For a copyable overlay, choose the intended installation first and switch to **Forge export folder**. Copy the contents of Export into the game while it is closed. The CLI can build this layout without the target executable using `forge.exe export-folder --native-folders --out C:\Mods --source game.iso --source-game --select 0322,0000`.

| Game path | Contents |
| --- | --- |
| `wrestlers/Forge/model_*` | Profiles, portraits, moves, CPU data, costume descriptors, mapped stereo themes and TitanTrons including mapped outfit variants |
| `wrestlers/Forge/_hd` | Indexed meshes, textures and optional complete entrance versions |
| `texturepacks/NoMercyForge_SYM_Titles` | Five replacement title designs for waist and menu graphics |
| `arenas/<name>` | Arena metadata, geometry and optional compatible stands |

The V2 format needs one indexed collection. Keep other indexed HD packs separate. Move older managed collections aside before changing engine formats. Existing stock exports require a fresh conversion to gain V2 support. Standard non-HD mods can remain installed. Save GLB, PAC editing and standalone previews are editing tools and do not install game mods.

### Compatibility

Forge detects the capability string in the selected executable. V2 stores all wrestler data under wrestlers. Legacy V1 uses its original external index. Unmodified 0.88.1 retains the stock path and its 14-outfit and 24-piece startup limits. Use **Launch Game** for the stock compatibility helper. The fork is independent of the upstream project.

Stock 0.88.1 can register 14 HD outfits and 24 entrance pieces at startup. Check the active count after export. Additional selected models stay under `wrestlers/Forge/_extra` and cannot be selected in that session. To prioritize a wrestler, export that wrestler again before launching. The helper cannot raise engine limits.
For stock or temporary portable sessions, Forge minimizes while you play. It loads the exported HD outfits at startup for stock 0.88.1 and handles exported entrance media automatically. Native clients play the exported catalog themselves. Keep the initialized game files and exported assets. Source discs are only needed for new conversions.

To test the two wrestlers together, create the parent folder and run the first export below. `--first-outfit 0320` makes the yellow-bandanna Hogan Type 1 and retains the other outfits. Leave it out to keep the default Hollywood order.

```powershell
New-Item -ItemType Directory -Force ./Mod | Out-Null
./forge.exe export-folder --source game.iso --out ./Mod --matches --select 0322,0000 --first-outfit 0320

./forge.exe export-folder --source game.iso --out ./Mod --titles
```

To export a mix of stock and new wrestlers, pass `--matches --select 0070,0322,0440` to `install` or `export-folder`. These primary source IDs select Kane, Hogan and Brock Lesnar on the reviewed NTSC SYM disc. Omitting `--select` keeps the CLI stock-only.

For a single stock replacement use `--entry 0070 --upgrade` instead of `--matches`. Theme music and TitanTrons default on when mapped.

## Moves and CPU

Open **Moves + CPU** beside the selected wrestler or in a row of **Export wrestlers…**. The settings apply to that wrestler’s outfits for the current source and action. Replacements keep stock moves and CPU settings by default. You can apply mapped moves, CPU tendencies or both. Additions start with a reviewed base and use native substitutes for matching disc moves. Some records have no reviewed match.

The tool looks for a verified WWF No Mercy (USA) (Rev 1) ROM beside the source or under the selected game’s `roms` folder. You can also choose it in the dialog or pass `--rom`. The reader recognizes `.z64`, `.n64` and `.v64`. A ROM enables the native CPU block and Hogan’s linked front special. It stays local. A finished export uses its own files at play time.

### Hollywood Hulk Hogan

1. Choose Hogan and keep **Use mapped No Mercy moves and taunts** checked. With a verified ROM the front special defaults to **Big Boot → Ear Cup → Running Leg Drop**. The other choice is **Strong Lariat**, also the fallback when the ROM is unavailable.
2. Fill the spirit meter and taunt to activate SPECIAL. Hold **A** to grapple, then press **C-Down** to Irish whip. Flick the analog stick as the opponent rebounds. On the default PC gamepad use **A**, **B**, then the **right stick**. If the catch connects, Hogan delivers the Big Boot, cups his ear and runs into the leg drop. The direct strong front SPECIAL still works. With suggested CPU settings, Hogan prefers the Irish whip SPECIAL. The CPU can also reverse a whip or go straight into the boot from a grapple. Move close and tap **L** to try a cover.
3. The boot deals 5 base damage and the drop deals 40, in the S range. The setup and ear cup deal zero. The game applies its own modifiers and updates stamina at the end of each attack. A standalone Leg Drop remains available during SPECIAL by pressing **B** at the downed opponent’s head.
4. Keep Hogan’s entire exported wrestler folder together. Forge selects the existing poses from your verified ROM and lines up both wrestlers for each stage. The timing and placement are fixed, so contact can vary by opponent. Export Hogan again for the new CPU choice. Re-export each wrestler to enable the stock client’s finger poses for fists, grabs and taunts.

**Suggested tendencies** estimates a native style from the source CPU profile, ratings and mapped moves. Change any field for a custom setup. The game still chooses actions, including counters, according to match state, difficulty and chance. [Move selection details](docs/NewMoves.md) cover the 13 fields, the CLI and the limits of the mapping.

## Disc profiles and PAC Editor

Use the reviewed NTSC SYM disc for the full workflow. PAL SYM (SLES_512.83, fingerprint prefix `030180b13b59`) supports models and mapped entrance pieces, including region-specific Rock, Undertaker and Dudley slots. NTSC HCTP (SLUS_207.87, `729a0ede8dba`) supports wrestler models, previews, portraits and outfit export. HCTP entrance gear is unmapped. US HCTP and Ultimate Edition V1 Free support ISO entrance music and video. PAL SYM entrance media and HCTP championship sync remain unavailable. HCTP additions match selected finishers and regular moves using HCTP’s separate move table. The first four full outfits fill the four slots.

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
| Hogan | `CH2/EMD2/0322` black nWo, `0320` yellow bandanna, `0324` red bandanna. Entrance layers are `0327` for Hollywood and `0326` for both red and yellow looks. The independent `sym_hollywood_hogan_2002` preset uses the Brisco and Patterson base (`jim_ross`) with its own front SPECIAL. |
| Height | Default sizing follows the No Mercy height code or body preset, including the native stance scale. New wrestlers get the nearest native setting from their nominal disc size. Optional SYM sizing in single export uses the disc multiplier and a pelvis adjustment. Foot contact and paired animations vary with pose. |
| Moves and media | New wrestlers use source-informed No Mercy moves and donor fallbacks. Original PS2 animation clips are not retargeted. Some moves are approximations. A reviewed local media mapping produces PCM WAV and silent MPEG-2 video. The game plays the theme separately. |
| Championships | Undisputed → World, Tag → Tag, Intercontinental → IC, European → European and Hardcore → Hardcore. The alternate World Heavyweight model remains a preview. Women's and Light Heavyweight stay original. |
| Stages | Only `BG/STG/0000` is enabled for installation. It adds selectable SYM scenery with a stock RAW ring, stock simulation and static crowd. Other stage fits, cage matches and every camera angle have not been verified. |

### Arena crowd

For [all supported arenas](docs/Arenas.md), **Auto** first checks the chosen game folder under `content/wwe13_arenas/raw_is_war_98_wwe13/stands.w13d`. It also checks WWE 13, WWE 12 and installed arena subfolders. With no valid file it keeps the source audience. Choose **3D** to supply a trusted W13D v3 file from another working arena. CLI arena commands accept `--stands PATH`. Direct install checks the game for stands. Restore the old arena before installing another version.

The experimental export keeps the PS2 set, removes the static spectator draws and packages a local copy of the stands for the native renderer. Forge checks the file envelope. A working crowd asset and the game's own crowd settings determine playback. Seating and ramp alignment need in-game verification. No crowd assets ship with Forge.

### Export names and textures

Enter an optional **Export name** for an individual wrestler or type below a source name in **Export wrestlers**. Blank keeps the default. Names use up to 20 printable ASCII characters. The last word supplies the match label (up to 10 characters). Changing the label preserves the source slot, folder ID, original match target, moves and media. Check the preview on modified discs. The recognized modified SYM build pre-fills Scott Hall for Molly Holly (041) and Shane McMahon for Randy Orton (061). Their original source IDs and media stay in place. These two additions default to Triple H and Shane McMahon as their respective move bases. Hall uses a 6′7″ height estimate. Kurt Angle starts with 0052 (hair), then 0050 and 0054 on that build.

Select the outfit and open **Textures…** below the viewer. Choose a texture and use **Export PNG** for a standalone RGBA image. **Use texture from ISO** copies only the same texture name on the same entry and model member from a reviewed disc of the same game. **Import PNG** accepts matching dimensions. Body opacity corrections remain active. Use **Restore original** to remove one change. Session edits reset when loading a source or closing Forge. Save PNGs to reuse them later.

Entrance layers have separate IDs. Selecting a layer texture for a wrestler enables **This outfit only**. Batch exports still use all outfits and omit the shared override on multi-slot wrestlers. For Hogan's red shirt choose slot 2 or 3 and the 0326 FusaW2 texture. Both SYM discs supply a white feather PNG. Forge combines the model material colors for each section of the boa during preview and conversion. When syncing titles on a customized wrestler, keep the same texture choices loaded.

### Entrance outfits

Each outfit uses an HD body on No Mercy’s own rig. Forge separates the extra triangles from the combined entrance mesh and assigns them to the matching head, torso or limb. The game draws those pieces during the walkout and selects empty accessory meshes during the match. The Rock’s trunks (0000) have no entrance gear. His two clothed outfits (0002 and 0004) wear shades during entrances. Hollywood Hogan (0322) gets 0327. Both red-and-yellow outfits (0320 and 0324) get 0326. Unknown pairs keep the ring outfit. Long robes use separate rigid sections and may show seams in extreme poses. Fingers retain a fixed pose.

### Championship details

The five menu and waist pairs are HD PNG overrides under `texturepacks/NoMercyForge_SYM_Titles`. Enable texture packs in the port. The original waist mesh mirrors one half of the design, including small lettering. For a champion with a single-outfit Forge roster export, syncing also fits the full SYM mesh in `entrance.w13w`. Multi-outfit champions retain the title artwork without a shared 3D belt. A multiple champion gets the first applicable slot in World, Tag, IC, European, Hardcore order. A sample fit in the dialog is labeled when the holder has no managed wrestler.

The sync reads active reigns from the portable career sidecar. It never writes a save. It does not update ownership while the game is running. An absent, empty or stale sidecar can leave the model out of date. The normal No Mercy belt renderer and title system remain in the game. Stock wrestlers without a converted model receive artwork only. Keep backups before changing game or port versions.

### Inspect, map and undo

Use **Face** to inspect a close-up. Drag to orbit, right-drag to pan, scroll to zoom and double-click to reset. Toggle **Entrance** on Hollywood to inspect his shades, shirt and boa, including individual layer materials. The viewer also offers joints, weights and wireframe. **Compare export** shows a decoded weighted bind pose. **Save GLB** creates a local inspection scene. **Save package** writes separate local packages or belt preview pictures outside the game.

**Roster mapping** opens the per-character comparison. Save or open a version 1 JSON project of the form `{ "Version": 1, "Build": "...", "Decisions": [...] }`. Action values are `Add`, `Upgrade` and `Skip`. Double-click a row to review the selected action in single export. The batch dialog independently checks the installed roster and uses its own selection. Swapped profiles on the modified disc require visual review, especially WSM, Jazz, Molly Holly and Michael Cole. Odd lower-detail variants and duplicate models do not consume additional outfit slots.

**Install history** covers earlier managed installs, arenas and titles.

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
.\forge.exe moves --source $source --entry 0322 --rom $rom
.\forge.exe export-folder --source $source --rom $rom --out ".\Ringside" --matches --select 0322,0000 --first-outfit 0320 --hogan-special boot-drop
.\forge.exe validate --source $source --all
.\forge.exe plan --source $source --game $game --matches
.\forge.exe install --source $source --game $game --matches
.\forge.exe titles --source $source --game $game --apply
.\forge.exe verify --game $game --titles
.\forge.exe titles --source $source --game $game --undo

.\scripts\Hogan.ps1 -Source $source -Game $game
```

The smoke script is read-only unless you pass `-Install`. For one wrestler, use `plan` then `install` with `--entry 0322` or `--entry 0070 --upgrade --no-theme --no-video`. Single CLI exports add by default. Use `--upgrade` explicitly to request a replacement. `--sym-size` selects SYM sizing. `--one-outfit` restricts a single CLI export. `--donor ID` overrides the suggested base for additions other than Hogan. The old verify and rollback commands still apply to earlier managed profiles. The arena ID is `sym_2002_stage00`.

`convert --source $source --entry 0322 --glb --out ".\inspect.glb"` exports a local scene. `extract --source $source --entry 0322 --member 2 --out ".\model.yobj"` extracts a decoded member. Other useful commands include `map` for the whole identity table and `titles` without flags for a title dry run. The CLI writes JSON. Exit codes are 0 for success, 2 for arguments, 3 for validation, 4 for I/O, 130 for cancellation and 1 for other failures.

Build from the repository root in PowerShell with a .NET 10 SDK and Windows x64 targeting support.

```powershell
dotnet run --project tests/Forge.Tests -c Release
.\build.ps1 -Destination .\publish -FFmpeg C:\tools\ffmpeg.exe
```

For a release ZIP use `./package.ps1 -Destination ./dist/windows -FFmpeg C:\tools\ffmpeg.exe -Archive` with a fresh destination. The build produces both executables in one self-contained directory. CI uses synthetic fixtures. Technical details are in [geometry](docs/Geometry.md), [surfaces](docs/Surfaces.md), [target integration](docs/Target.md) and [move matching](docs/NewMoves.md).

Keep any locally derived assets, saves, screenshots, paths and logs out of version control and distribution. The standalone runtime ships with its license and third-party notices.

## How the companion works

Forge sets WCW_MEDIA=0 for one game session. The helper reads mapped source media from `wrestlers/Forge/_media` and exits with the game.

The optional companion prepares the stereo WAVs and the full-screen video segment before launching. It reads only the client-generated log and entrance state CSV for that session. It uses a private temporary copy of the roster with silent fallback tracks for themes that opened successfully. Match sounds remain under game control. The companion closes and clears its temporary files on normal game exit. A forced shutdown may leave a `ForgePlay-*` directory in the Windows temporary folder. No service or background monitor is installed.

Source-quality playback depends on the walkout cues supplied by the tested client. The standard two-wrestler entrance sequence was tested using the first two entrants in Rumble. Team entrances, skips, special modes and older clients may differ. If media cues fail, use native playback. Exclusive fullscreen can block the video window.

When making a local portable build, pass the path to a compatible ffmpeg.exe or put it on PATH. The tool uses it for native TitanTron conversion and the companion's video decoding. Keep the supplied licenses with redistributed dependencies.
