# No Mercy Forge for Windows

Forge writes active models to `wrestlers/Forge`, title art to `texturepacks/NoMercyForge_SYM_Titles` and stages to `arenas`. Only selected assets are exported. The numbered `Smooth Play` folders retain every exported outfit and any mapped source media. Stock 0.88.1 registers up to 14 HD outfits and 24 entrance pieces at startup. New selections take priority, followed by earlier exports that fit. Re-exporting the same ID uses its latest version.

[Download the Windows build](https://github.com/jdmter1991/NoMercyForge/releases/tag/v0.4.0) · [Source-game categories](#4-export-a-separate-category-for-a-whole-game) · [Play](#5-start-a-match) · [Troubleshooting](#9-troubleshooting)

## 1. Prepare your files

1. Download **NoMercyForge-0.4.0-win-x64.zip** under release assets. Extract the whole ZIP to a new folder. Keep the two executables, DLLs and FFmpeg together.
2. Run your own portable Ultimate No Mercy build once. Complete its normal ROM setup and reach the main menu. Close the game.
3. Locate your **WWF No Mercy (USA) (Rev 1)** ROM. Forge can read the original .z64, .v64 or .n64. For automatic detection, keep it beside the ISO or in the game's roms folder. You can also use **Choose ROM…** under **Moves + CPU**. The ROM supplies move data and CPU settings.
4. Choose your source ISO. Use **SYM 2024 FIXES** or reviewed NTSC Shut Your Mouth for mapped entrances, themes and TitanTrons. Reviewed PAL SYM supports models and mapped entrance pieces. Reviewed NTSC Here Comes the Pain supports models and up to four full outfits. HCTP entrance gear and media are unmapped. Opening an archive in PAC Editor does not establish that its game supports roster conversion.
5. Choose a writable output directory with room for models and media. A portable example is `D:\ForgeExports\SYM`. The app and release do not include game files.

## 2. Load a source and pick a destination

1. Start **NoMercyForge.exe**. The smaller **forge.exe** is the command-line tool.
2. Under **Source**, choose **Browse** and open your ISO. If you type or paste a path, click **Load**.
3. Under **Export to**, choose one destination.

   | Choice | What to select | Where the first roster goes |
   | --- | --- | --- |
   | Forge export folder | Automatic, beside NoMercyForge.exe | `Export/wrestlers/Forge` |
   | Ultimate No Mercy folder | Browse to the initialized game | `wrestlers/Forge` inside the game |

4. Check the destination and preview a wrestler. If the source is unrecognized, check the disc version before exporting.
5. Choose **Export wrestlers…** at the top. The destination picker may appear before the roster review. Check the destination shown in the dialog.

## 3. Try Hogan against The Rock

1. For a small mixed roster, turn **Separate source-game category** off. Use the search field to find Hogan. Check his row. Clear the search, find The Rock and check his row.
2. Choose **Selected only**. You should see Hogan as a new entry and The Rock as a stock replacement. A replacement applies within this numbered roster. To keep both versions of The Rock available in one match, follow section 4 instead.
3. Review the outfit IDs. A checked wrestler includes their available outfits. The entry uses one selection box and the game's Type choices. SYM FIXES defaults to Kurt Angle with hair at 0052. Hogan's 0322 is Hollywood, 0320 has the yellow bandanna and 0324 the red bandanna.
4. Use **Export name** to correct a modified disc's label if needed. The limit is 20 printable ASCII characters. The last word supplies the abbreviated name, up to 10 characters. A name edit does not change move or media assignments.
5. On Hogan's row choose **Moves + CPU**. Verify the ROM, enable **Use mapped No Mercy moves and taunts**, choose **Big Boot → Ear Cup → Running Leg Drop**, select **Suggested tendencies** and click **Apply to all outfits**. Strong Lariat is available as an alternative. The CPU may also use a direct grapple or reverse a whip.
6. Keep **Theme music** and **TitanTron** checked for available tracks. A row marked **No mapped media** has no automatic disc mapping.
7. Click **Export wrestlers** and wait for the completion message. Check the active count before launching.

## 4. Export a separate category for a whole game

1. Load a single disc and open **Export wrestlers…**.
2. **Separate source-game category** is on by default. No rows are selected until you choose them. The stock No Mercy roster remains available. A matching wrestler can inherit from a stock base without replacing it.
3. Review rows marked **Check ID**. These can be duplicate, alternate, placeholder or unverified profiles. Preview the source model, rename it or uncheck it. For example, HCTP 6300 has an uncertain identity and defaults to **UNVERIFIED 6300**. Counts refer to entries, not necessarily different people.
4. To choose only a few wrestlers, click **Clear all**, search for each name and check its row. **Select all models** selects the entire source list, including entries outside the search. Use **Selected only** to review. Switching the category option off restores the prior mixed selection.
5. Choose media and move settings. Click **Export source group**. Forge assigns game-specific IDs and labels the in-game group **SHUT YOUR MOUTH** or **HCTP 2003**. Each source family gets its own entry with outfits kept together.
6. Leave the numbered folders together. They are storage for the library. You can pick across every folder without searching for a roster number.
7. Repeat with another disc to add the selected wrestlers to the same library.
8. In Ultimate No Mercy, turn off **F2 → Game Settings → Merge Same Wrestlers** and restart the game if matching identities share a box. A custom select_pages.json must allow unlisted entries to be appended or explicitly include the source game. Forge leaves your existing select pages and settings alone.

### Pick across games in Smooth Play

1. Open **Play / Lineup…** and choose **Game folder…**. Select the initialized folder containing Ultimate No Mercy.exe.
2. Use **+ Add export** for each source-game export. Select its parent, Export folder or Smooth Play folder to include every numbered roster. A single Roster folder limits the import to that folder. Existing 0.2.8 source-group exports work. Mixed and replacement exports use **Numbered rosters & shortcuts…**.
3. Choose **Shut Your Mouth** or **Here Comes the Pain**. Search and check the wrestlers you want. Switch games to add opponents. **Selected only** shows your picks across games. **Clear picks** resets the lineup. **Clear library** forgets the folders without deleting exports. Forge remembers folders between launches. If the same ID occurs twice, the last imported version wins.
4. Keep **All outfits** or pick a specific Type. A single chosen outfit becomes Type 1 in the client. Check the counters below the list. The client can register 14 full outfits and 24 entrance pieces at startup. Choose individual outfits to fit a larger match.
5. Turn on Smooth Motion and Full Entrances in the game. Keep **Source-quality entrance media** checked in Forge when available. Choose **Launch lineup**. Forge creates a temporary roster using your selections and the original No Mercy roster. Each imported wrestler stays under the source game's category. Choose your participants in Superstar Select.
6. Exit the client to change the lineup. The full catalog is available in Forge before launch. The stock client registers HD slots only at startup. Forge removes the session copy after exit.

For command-line use, run `forge lineup --source "SYM export" --source "HCTP export"` to list IDs. Add `--pick sym_032_hollywood_hulk_hogan,hctp_39_john_cena:1 --out "New match"` to save a standalone lineup with all Hogan outfits and Cena's first Type. Start it with `forge smooth-play --source "New match" --game "B:\Ultimate No Mercy" --companion`. Choose a new output directory each time.

## 5. Start a match from a numbered roster

1. In Ultimate No Mercy, enable **Smooth Motion** and **Full Entrances**. For full-screen video, also enable **Full Screen TitanTrons** and choose windowed or borderless mode. Close the client before switching rosters.
2. Click **Play / Lineup… → Numbered rosters & shortcuts…** in Forge. Use **Game folder** to choose the client. Use **Roster folder** to choose the export parent, Smooth Play folder or one numbered roster.
3. Select a roster from the dropdown. Check its wrestler names, Type numbers and gear annotations.
4. Leave **Play source-quality entrance media with Forge** on if available. Forge handles the stereo theme and full-screen video. The arena screen uses the game's native resolution. Click **Launch game**. **Create shortcut…** is available when source media is enabled and present.
5. Select the wrestlers and change Type to inspect the outfits. For a source category, browse the added pages at the end of Superstar Select. For a replacement, choose the original stock slot.
6. To perform Hogan's finisher, activate SPECIAL. Hold A to grapple and press C-Down to whip. Flick the analog stick as the opponent rebounds. On the default PC pad use A, B and the right stick. The catch depends on timing. The direct front SPECIAL is also available.
7. Re-export older models to receive the new hand poses. The 0.2.8 combo opens Hogan's palm as his arm rises. Finger clearance is estimated from hand geometry. Unusual body sizes or holds can still intersect.

### Copy to another portable installation

Close the game. Copy the contents of Forge's `Export` directory into the game directory. When updating an earlier overlay, move its old `wrestlers/Forge` folder aside first to avoid leftover outfits. Keep other mods and built-in folders intact. Avoid overwriting existing numbered rosters. Direct export automatically replaces an unchanged Forge collection and refuses to replace edited files.

For the installed collection, run `wrestlers/Forge/Play.cmd` inside the game. This sets WCW_MEDIA=0 for one launch so all HD outfits load in order. Double-clicking the stock EXE can load models on demand and mix up outfit indices. Use **Play / Lineup…** in Forge for a different selection or source-quality media. Forge minimizes during play. Exit the game to change the selection.

## 6. Change an outfit or texture

1. Select the wrestler in the main window. Pick a look under **Outfit slots**. Use **This outfit only** for a single-look export. The batch dialog includes all mapped looks.
2. Choose **Textures…** on the source model. Select the texture and use **Export PNG…** to inspect it.
3. To combine compatible disc versions, open the destination ISO first. Select the exact model containing the texture, such as SYM 0326 for the red and yellow Hogan entrance. Click **Use texture from ISO…** and select the donor disc. Forge looks for the same model ID and texture name. Alternatively, use **Import PNG…** with matching dimensions.
4. Review the preview. Use **Restore original** if necessary, then **Done**. Export before loading another source. Edits belong to the current session. Check an entrance and a match separately.

## 7. Other tools

- **Assign belts** opens the belt preview and export workflow. Championship textures and title synchronization are separate from a wrestler roster. Verify the selected installation before applying title changes.
- For a supported arena, choose its stage entry and review the crowd setting. **Auto** uses stock stands when available. Choose **3D** to supply a compatible stands.w13d. Export and copy the arena folder with its relative paths intact.
- **PAC Editor** opens supported archives. Select a member, extract it, or rebuild a new archive with a compatible replacement. Keep the original file. Nested archives must be edited from the inside out.

## 8. Command-line equivalents

Open PowerShell in the extracted tool folder. Change the paths below to your own. The first export keeps both Rocks and places yellow-bandanna Hogan first. The second exports the whole game category with mapped media enabled.

```powershell
$disc = 'D:\Discs\SYM 2024 FIXES.iso'
$rom = 'D:\Discs\WWF No Mercy (USA) (Rev 1).z64'
$out = 'D:\ForgeExports\SYM'
New-Item -ItemType Directory -Force -Path $out | Out-Null
.\forge.exe plan --source $disc --source-game
.\forge.exe export-folder --source $disc --rom $rom --out $out --source-game --select 0322,0000 --first-outfit 0320
.\forge.exe export-folder --source $disc --rom $rom --out $out --source-game
```

Use **--matches** instead of **--source-game** for the mixed workflow. With no selection, --matches exports only stock matches. Add **--no-theme --no-video** to run a models-only test. For a game-folder export use **install --game** with the game directory in place of **export-folder --out**. See [the README](../README.md) for additional commands.

## 9. Troubleshooting

| Symptom | Check |
| --- | --- |
| The stock version disappeared | Re-export with Separate source-game category checked. Confirm Merge Same Wrestlers is off. |
| A wrestler is missing | Add the whole Smooth Play folder and check Selected only. Check the current roster in Smooth Play and any custom page filters. |
| No combo or CPU fields | Use Choose ROM… to select USA Rev 1 and verify the move profile. |
| Missing entrance clothing | Check the Type's gear annotation. Only mapped entrance pieces appear. The Rock's default SYM attire intentionally has no shades. |
| Video looks low resolution | Launch with source-quality media enabled. Native video is 64 × 64. The in-arena screen stays native. |
| Export failed | Read the entry ID and message. Check the source profile, available space, destination permissions and supported donor. Retry a small selection in a new folder. |

For a bug report include the Forge version, client build, disc profile, model ID, outfit Type and the exact message. Keep disc images, ROMs and personal game data out of reports.

## Championship story replacements

1. Open a reviewed Shut Your Mouth or Here Comes the Pain ISO. For direct export select **Ultimate No Mercy folder** and browse to its initialized folder.
2. In **No Mercy export**, choose **Championship stories…**. Forge also checks sibling files named `SYM 2024 FIXES.iso`, `WWE Smackdown Shut Your Mouth.iso` and `WWE Smackdown Here Comes The Pain.iso`. Use **+ Add ISO** for other locations before choosing roles.
3. Pick one championship. **Include alternates** expands the list to possible substitutes. Changing paths or adding discs resets the selection. These are [community-documented branches](https://gamefaqs.gamespot.com/boards/914112-wwf-no-mercy/60178963), independent of your save. Random opponents, shared attires and custom stories may differ. No script is changed.
4. Choose a preferred disc. Other discs fill missing matches. Check individual roles or **Select matched** and review each source dropdown. Unmatched roles stay original. The FIXES disc uses Shane McMahon for the Orton slot. The original slot's media can differ on modified discs.
5. Keep themes and TitanTrons enabled if wanted. **Export replacements** writes every outfit to the corresponding stock ID in numbered Smooth Play rosters. It does not create separate wrestlers.
6. On the official game use **Play / Lineup… → Numbered rosters & shortcuts…** and launch the desired roster. Enable Smooth Motion and Full Entrances. Only the launched roster is active. If you need specific opponents together, export just those roles within the 14-outfit and 24-entrance-piece limits. Restart with another lineup to switch.

## Assign and preview championship models

1. Load a reviewed SYM disc. Choose **Championship belts** in the model browser to see the seven flat props and six waist meshes. Drag to rotate and use the wheel to zoom. The nWo and Hulkster straps are accessories under **Props**.
2. Click **Assign belts** under No Mercy export. Select one of the five No Mercy championship slots on the left. The slot determines where the art goes.
3. Pick **Assign source model**. Every reviewed title mesh on the loaded disc is available, even when absent from the default five assignments. Check **0077** for the alternate Big Gold prop. On FIXES, **0071** is another Big Gold prop and **0173** is a Big Gold waist mesh. On original PAL, **0173** is Intercontinental and **0177** is Cruiserweight.
4. Drag the 3D model, scroll to zoom, or use **Reset view**. Switch to waist or hand views for a sample fit. Flat props are curved for fitting. The model browser shows the original mesh. Choosing a model updates the menu art preview. Changing slots retains your picks in the dialog.
5. Use **Cancel** to leave the game untouched. Export writes the five selected pairs of menu and waist textures. A game install with another active Forge title pack requires restoring that pack before changing assignments. Enable texture packs in the client. The stock game controls waist geometry and title history. The Women's and Light Heavyweight slots stay unchanged.
6. PAL disc exports are texture-only. The FIXES game-folder sync can also fit a 3D entrance belt on supported managed single-outfit champions. The static preview does not guarantee fit in motion.

### Optional HD title textures

For the reviewed PAL original, put the matching PCSX2 PNGs in `TexturePacks/SYM-Titles` beside the portable editor, or use **Load PNGs…** in No Mercy export. The editor detects this pack when you open the disc. Use **HD title textures** to compare against disc art in the browser or Assign belts. The selector affects all matching models on that disc. FIXES and Big Gold retain their own textures. Six optional padded icons are available in the preview dropdown. The stock game uses the rendered strap and plate for its full-width menu picture.

The public build includes the loader. Supply your own pack. The plate and strap pairs must use their PCSX2 filenames. The 8-character filename prefixes in `src/Forge.Gui/TitleTextures.cs` identify the supported set.

## Here Comes the Pain titles and stages

Load the reviewed HCTP disc and choose **Championship belts**. The browser lists 26 models across the flat and waist variants. In **Assign belts**, select a destination and pick any model, including European (2012) and the alternate Women's belt (2014). These numbers are archive IDs. The five-title export uses stock menu and waist textures. Source variants such as Women's can be previewed and assigned to those five slots. The actual Women's and Light Heavyweight destination slots remain unchanged.

Choose **Arenas** for 47 static scenes including backstage rooms and alternate event sets. Use the GLB export for inspection. Missing material references may leave plain surfaces. The browser excludes the single black placeholder. Source IDs distinguish scene variants.

For a ring layout such as SmackDown! 0000 or RAW 0004, choose **Export arena folder…** with either destination. Look under `arenas/hctp_2003_stageNNNN`. The 28 experimental arena overlays use stock No Mercy ring and collision data. Some source materials and moving effects are omitted. Match geometry, lighting, entrances, camera alignment and stands need in-game review. The other 19 scenes are for preview and GLB only.
