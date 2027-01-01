# No Mercy Forge for Windows

Choose **Ultimate No Mercy folder** for direct installation or **Forge export folder** for a copyable overlay beside the tool. Selected assets go under `wrestlers/Forge`, `arenas` and `texturepacks`. Repeat exports prioritize new selections and preserve other Forge wrestlers. Keep the game closed while updating files.

[Download the Windows build](https://github.com/jdmter1991/NoMercyForge/releases/latest) · [Source-game categories](#4-export-a-separate-category-for-a-whole-game) · [Play](#5-start-a-match) · [Troubleshooting](#9-troubleshooting)

## 1. Prepare your files

### Windows x64 downloads

| Download | Where it goes |
| --- | --- |
| [Ultimate No Mercy 0.88.1 base game files](https://github.com/shadynightinteractive/ultimate-no-mercy/releases/tag/v0.88.1) | Extract the complete UltimateNoMercy-0.88.1.zip. Supply your own ROM during setup. |
| [HD engine ZIP](https://github.com/jdmter1991/ultimate-no-mercy-hd-folders/releases/download/v0.88.1-hd.2/UNM-HD-0.88.1-hd.2-win-x64.zip) · [Release notes and checksum](https://github.com/jdmter1991/ultimate-no-mercy-hd-folders/releases/tag/v0.88.1-hd.2) | Replace only Ultimate No Mercy.exe in a copy of the initialized 0.88.1 folder. |
| [Latest released Forge ZIP](https://github.com/jdmter1991/NoMercyForge/releases/latest) · [Release notes and checksum](https://github.com/jdmter1991/NoMercyForge/releases/latest) | Extract the NoMercyForge folder separately. |

The HD download is an **executable upgrade** for 0.88.1. Keep the base package's DLLs and folders. Choose the Windows ZIP assets on GitHub. The automatic source archives do not include the programs.

### Install the matched versions

1. Run Ultimate No Mercy 0.88.1 once with your own **WWF No Mercy (USA) (Rev 1)** ROM. Reach the main menu, quit and duplicate the complete game folder. Keep the original as a backup.
2. Extract the HD ZIP separately. From its `UNM-HD` folder, copy only `Ultimate No Mercy.exe` into the duplicate, replacing the executable there. For future game updates, wait for a matching HD version.
3. Extract Forge separately and run **NoMercyForge.exe**. Open your supported PS2 ISO, select **Ultimate No Mercy folder** and browse to the duplicate containing the HD executable. Keep the game closed during export.

### Prepare the export

1. Locate your **WWF No Mercy (USA) (Rev 1)** ROM. Forge can read the original .z64, .v64 or .n64. For automatic detection, keep it beside the ISO or in the game's roms folder. You can also use **Choose ROM…** under **Moves + CPU**. The ROM supplies move data and CPU settings.
2. Choose your source ISO. Use **SYM 2024 FIXES** or reviewed NTSC Shut Your Mouth for mapped entrances, themes and TitanTrons. Reviewed PAL SYM supports models and mapped entrance pieces. Reviewed NTSC Here Comes the Pain supports models and up to four full outfits. HCTP entrance gear and media are unmapped. Opening an archive in PAC Editor does not establish that its game supports roster conversion.
3. Choose a writable output directory with room for models and media. A portable example is `D:\ForgeExports\SYM`. The app and release do not include game files.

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

### HCTP Ultimate Edition V1 Free

Open the patched USA ISO with the regular source picker. This build recognizes the V1 Final Update archive set. Keep the original ISO separate. Other patch revisions need their own verification.

- Search for Sting (8000), André (search Andre, 8200), Ultimate Warrior (7700) or Road Dogg (4100).
- Click a thumbnail to preview it. Check one to four looks per wrestler. Uncheck a look to make space for a fifth option. Checks last until the source is reloaded. **This outfit only** uses the preview for a single export.
- Open **Export wrestlers** and select the wrestlers you want. Keep the separate game category enabled for HCTP ULTIMATE. Turn it off to use the stock replacements offered by Forge.
- Verify modded outfits visually. Profile names can cover multiple personas. Forge uses the music and video cues stored in the disc profile. Arena support is experimental.

### Mix wrestlers from several discs

1. Open a supported SYM disc, choose a game installation or an export folder, then open **Export wrestlers**. Turn off **Separate source-game category** for stock replacements.
2. Select the wrestlers you want. Export, then open the next ISO and keep the same destination.
3. In **Export wrestlers**, select **Select missing matches**. Forge reads the destination's roster and skips earlier exports, including alternate people in shared slots. Check an existing row manually to include it again. With separate categories enabled, **Select missing models** also skips existing people. A new destination starts a fresh list.
4. For Ultimate Edition, the default Sting slots are 8000 (black and white), 8020 (black and white shirt), then 8040 (Surfer). Undertaker defaults to long-haired biker 0340, bandana biker 0300 with long hair, then Ministry 7210. They share a selection box. The third Type uses the legend profile's audio cue 169 with no video when clip 057 is the stock logo. Check other biker looks to include them. **Use 0340 long hair on other biker outfits** starts enabled and can be switched off before export. The separate Undertaker legend is unaffected.
5. The original US HCTP and Ultimate Edition V1 Free ISOs support entrance audio and video. Leave both boxes checked for the available media. Forge reads the assigned ADX and Sofdec files from the ISO and exports stereo PCM and original MPEG video. Silent audio placeholders are omitted. Forge skips the stock logo and missing-video cards. Sting and Ultimate Warrior in Ultimate V1 Free use the logo at 057, so both export with their own themes and no TitanTron. A genuine replacement at the same cue still exports. Some profiles share video 054 or use stock music. The ISO does not include emulator-only overrides. Extracted PAC folders alone do not include the ISO media archives.
6. Start the HD engine normally after installing the export. You can move the finished game installation without taking the source ISOs.

## 3. Try Hogan against The Rock

1. For a small mixed roster, turn **Separate source-game category** off. Use the search field to find Hogan. Check his row. Clear the search, find The Rock and check his row.
2. Choose **Selected only** and verify that Hogan is a new entry and The Rock replaces his stock slot.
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
6. Check the export summary for the active wrestler count.
7. Repeat with another disc to add the selected wrestlers to the same library.
8. In Ultimate No Mercy, turn off **F2 → Game Settings → Merge Same Wrestlers** and restart the game if matching identities share a box. A custom select_pages.json must allow unlisted entries to be appended or explicitly include the source game. Forge leaves your existing select pages and settings alone.

### Engine detection

### Replacing Benoit and shared costumes

**Upgrading to 0.6.3**
Re-export the affected wrestlers to update existing collections. Use your Rev 1 ROM and check **Moves + CPU** before exporting. Jerry Lawler, Jim Ross, Ivory, Debra, Earl Hebner and Michael Cole now have separate suggested moves and CPU tendencies. Forge uses native substitutions for moves that lack an exact match and keeps the base moves in unmapped slots. Lawler uses his own Type's height preset. Re-export Goldberg and Scott Steiner from HCTP to apply their corrected sizes.

With the HD engine installed, choose **Ultimate No Mercy folder**, open **Export wrestlers…**, turn off **Separate source-game category**, select **Chris Benoit** and export. Restart the game and check **WWF No Mercy → Superstars 1**. On a base 0.88.1 installation, Forge routes the visible box to the HD outfits while retaining the engine's original replacement record. Existing users can re-export Benoit over their Forge collection. The other wrestlers remain installed.

This correction uses the base Rev 1 roster with no optional packs and the default or Forge-managed page layout. It needs an initialized game folder. Custom page layouts are preserved. If adding a pack that enables Big Show, re-export against that installation before playing so the original slot can serve Big Show again. Keep a backup of your game folder before changing packs. For portable exports, select the matching game first and include the generated select_pages.json when copying the collection.

Replacements inherit the original No Mercy slot's moves and CPU profile by default, including shared Types and the Ministry Undertaker alternate. To change combat settings, opt in under **Moves + CPU**. New additions retain their individual presets.

For shared slots, check the Type number in the export list. Select the desired wrestlers together. Jim Ross and Jerry Lawler share a box with Pat Patterson and Gerald Brisco. Ivory keeps Jacqueline available, and Debra uses Terri's alternate Types. Michael Cole from HCTP uses Earl Hebner's fourth Type. Unmatched members keep their stock looks. If upgrading a 0.6.0 collection, select the shared slot's main wrestler along with the alternate members you want to replace.

## Native folder export

After exporting, follow these steps to verify your installation. Close Forge and run **Ultimate No Mercy.exe** directly. Enable **Full Entrances**, **Smooth Motion** and texture packs for title graphics. Check Superstar Select for your source category. You can play without Forge or the source ISO. To roll back, start the untouched original installation.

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

Forge detects the capability string in the selected executable. V2 stores all wrestler data under wrestlers. Legacy V1 uses its original external index. Unmodified 0.88.1 retains the stock path and its 14-outfit and 24-piece startup limits. Use the HD engine for expanded roster and media support. The fork is independent of the upstream project.

Stock 0.88.1 can register 14 HD outfits and 24 entrance pieces at startup. Check the active count after export. Additional selected models stay under `wrestlers/Forge/_extra` and cannot be selected in that session. To prioritize a wrestler, export that wrestler again before launching. The helper cannot raise engine limits.

## 5. Start a match

1. For **Ultimate No Mercy folder**, the export is already installed. For **Forge export folder**, copy its contents into the game directory first.
2. Start **Ultimate No Mercy.exe** directly. The HD engine loads the exported roster and entrance media. You can close Forge and disconnect the source discs.
3. Enable Smooth Motion and Full Entrances in the game.
4. Open Exhibition and choose a match.
5. Select the wrestlers and change Type to inspect the outfits. For a source category, browse the added pages at the end of Superstar Select. For a replacement, choose the original stock slot.
6. To perform Hogan's finisher, activate SPECIAL. Hold A to grapple and press C-Down to whip. Flick the analog stick as the opponent rebounds. On the default PC pad use A, B and the right stick. The catch depends on timing. The direct front SPECIAL is also available.
7. Re-export older models to receive the new hand poses. The 0.2.8 combo opens Hogan's palm as his arm rises. Finger clearance is estimated from hand geometry. Unusual body sizes or holds can still intersect.

### Copy to another portable installation

Copy the contents of Export, including dot-prefixed files, into the game folder. Use a clean destination for the first export. When migrating from 0.4.0, move the old `wrestlers/Forge` outside the game first and re-export your selection. Keep a backup of earlier exports. Avoid merging two versions of the same collection.

## 6. Change an outfit or texture

1. Select the wrestler in the main window. Pick a look under **Outfit slots**. Use **This outfit only** for a single-look export. The batch dialog includes all mapped looks.
2. Choose **Textures…** on the source model. Select the texture and use **Export PNG…** to inspect it.
3. To combine compatible disc versions, open the destination ISO first. Select the exact model containing the texture, such as SYM 0326 for the red and yellow Hogan entrance. Click **Use texture from ISO…** and select the donor disc. Forge looks for the same model ID and texture name. Alternatively, use **Import PNG…** with matching dimensions.
4. Review the preview. Use **Restore original** if necessary, then **Done**. Export before loading another source. Edits belong to the current session. Check an entrance and a match separately.

## Bonus Arenas

1. Open a supported ISO and choose **Arenas** in the source library. Select a ring layout and review the stage preview. Backstage locations are preview-only.
2. Click **Add to Bonus Arenas** on a preview. This saves the pick immediately to `Lists/2002 + Bonus Arenas.json` beside Forge. It starts with the built-in 2002 roster and titles. Click again to remove the pick. Opening another ISO keeps the arena view and the other picks.
3. Open **Export saved lists**. The bonus list opens automatically when present. Use **Bonus arenas** to review your selection. Changes inside the dialog apply to the current export. Use **Save as…** to keep a custom selection.
4. Close the game before exporting. Use **Export selected** when ready. The saved-list exporter recognizes each disc separately and writes selected ring layouts under `arenas/forge_*`. It adds **Bonus Arenas** to `arenas/groups.json` and keeps existing groups. Repeated exports merge new picks. Removing a pick from the list does not uninstall previous exports. Back up the destination group file before copying a portable export over another installation.
5. Launch the HD engine directly and check the arena selector. These layouts use stock ring collision. Forge uses compatible stands when found and static crowds otherwise. Play testing is still needed for each layout.

### Stage screens

The arena preview shows idle screens. When an entrance feed is available, the HD engine can use the exported movie surfaces. File checks found paired movie and idle surfaces in 92 of 103 ring layouts across four disc images. The remaining 11 retain the original set, including Ultimate Edition WCW Monday Nitro, AEW Dynamite, ECW One Night Stand and four combined arena layouts on each HCTP disc. In-game video playback and alignment still need testing.

## Export saved lists

The built-in list has no arenas. To open the review dialog directly with a source and destination, run the following command from the Forge folder. It only opens the dialog. Export begins after you select **Export selected** and confirm.

```powershell
.\NoMercyForge.exe "D:\Discs\SYM 2024 FIXES.iso" "B:\No Mercy HD\Ultimate No Mercy" --saved-lists
```

1. Extract the Windows ZIP into a writable folder. Start Ultimate No Mercy HD folders v2 with your USA Rev 1 ROM. Wait for the main menu and close the game so the original roster exists before any replacements are installed.
2. In Forge choose **Ultimate No Mercy folder** and point it at that initialized installation. For a portable overlay choose an export folder instead. Use the same HD engine when you install the overlay.
3. Choose **Export saved lists…** and select **Vanilla replacements with custom additions** (formerly 2002). Expect 58 PS2 selections plus six personal CAWs with the bundled recipes. Uncheck slots 1–6 for a PS2-only export. Leave them checked to build them from your local ROMs. An existing `Lists/Backlash Custom.json` supplies your own slots instead. **Add CAWs** adds missing personal slots to another list. **Reload** resets the selection. Original PAL SYM is an optional fourth source for custom lists. Use **Find more wrestlers** to add its rows, or select Original SYM in the championship dropdown. The built-in selection uses SYM Fixes for belts. Opening the dialog or loading a list scans the current disc folder, remembered disc locations, the Forge folder, its ISOs subfolder and its parent. Forge checks ISO contents and fills matching paths automatically. Use **Browse…** once for other locations. Paths stay local in `Lists/sources.local`. Only discs used by your selection are required.
4. Review the rows and the championship checkbox. The built-in list replaces 39 stock identities from SYM Fixes, adds seven more replacements from Ultimate and uses original HCTP only for Steven Richards. Shared identities such as Lawler and Cole keep their own Types. SYM's Big Valbowski fills Val Venis.
5. The 11 additions include SYM Hogan, Nash and Lesnar, plus Ultimate Hall, Steiner, Sting, Warrior, Goldberg, Orton, Batista and Cena. Both presets replace No Mercy's Undertaker with the HCTP Ultimate version in his original box. This groups long-haired biker 0340, bandana 0300 and Ministry 7210. Both biker outfits use SYM 2024 FIXES music and TitanTron. Select both SYM Fixes and HCTP Ultimate even for a saved list containing only this replacement. Ministry retains its own legend audio. Forge skips the stock logo. The export can therefore contain 59 internal profiles for 58 selections.

**Vanilla replacements** skips all 11 additions and keeps the five titles selectable. The three Foley entries use Ultimate Edition family 18 with clothing adapted to the four No Mercy Types on each stock wrestler. Mick uses teal plaid, red plaid, referee stripes with blue pants and red plaid with black pants. These are approximations using the PS2 meshes. Custom lists with explicit outfits keep those choices.
6. The early-career picks are Orton 6140, **Leviathan** (Batista 6040) and **The Prototype** (Cena 3940 with blond hair and matching portrait). The list gives Lesnar 0440 wine trunks and dark-gold knee pads. Nash 0330 and Hall 7600 start in nWo gear. Regular single-model exports keep the original textures.
7. For a custom list, uncheck any rows you want to skip or choose **Clear**. **Find more wrestlers** adds unchecked options from the chosen discs. Choose only one source per replacement. **Save as…** writes JSON under `Lists` next to the executable. Pick a file to restore it. Lists contain choices, not ISO paths or assets. Supply only the discs required by the checked rows. A saved subset updates those entries and preserves other Forge entries.
8. The Goodfather checkbox puts original Type 2 first and retains all four stock looks. The reviewed PS2 outfits for Ivory and Steven Richards use their later gear. Click **Export selected** and confirm the destination. Follow the active source, outfit IDs, media availability and verification in this window. Cancel during conversion to discard staged changes. The roster commits before title installation. If titles fail, the verified roster stays installed. Available themes and videos export automatically. Keep the game closed until export finishes. The SYM title pack supplies waist and menu pictures for World, Tag, Intercontinental, European and Hardcore. The original holders and championship rules remain in place. If using a folder, copy the contents of Export into the initialized game. Start the engine directly. The ISOs are only required for conversion.
### Entrance audio in 0.6.15

Forge creates an indexed TitanTron for four SYM entrances. The HD player can seek to the next picture when playback falls behind, which helps keep the music playing. The video frames are copied without re-encoding and the original stereo WAV stays separate. This change requires no engine update.

**Update an existing HD installation**

1. Close the game. Extract the complete 0.6.15 ZIP into a writable folder and keep the included `ffmpeg.exe` beside Forge. Preserve your existing `Lists` and `TexturePacks` folders.
2. Select your initialized **Ultimate No Mercy folder**, open **Export saved lists** and choose **Vanilla replacements**. Confirm that Forge found **SYM 2024 FIXES.iso**.
3. To update only the affected entrances, click **Clear** and check **Bubba Ray Dudley**, **Chris Jericho**, **Debra** and **Scotty 2 Hotty**. Leave championships and bonus arenas unchecked. A normal full export including those rows also applies the fix.
4. Click **Export selected** and confirm the same destination. Wait for verification to finish. Forge keeps unrelated roster entries. Updating the app alone leaves old exports unchanged.
5. Start Ultimate No Mercy directly and enable full entrances. Try Bubba Ray Dudley against Chris Jericho, then Debra against Scotty 2 Hotty. Listen through both walks and check the stage screen.

For these rows with both media options enabled, the active HD model folder contains `theme.wav` and `titantron.mp4`. Other rows may still use `titantron.m2v`. The MP4 contains video only. Keep the WAV next to it. If indexing fails, restore the bundled FFmpeg from the release ZIP and repeat the export.

**Updating Sting and Ultimate Warrior**

Close the game. Load **Vanilla replacements with custom additions**, confirm the HCTP Ultimate ISO and check Sting and Ultimate Warrior. Keep the full selection for a complete refresh. To update just these two, deselect other rows, championship export and menu music. Click **Export selected** and restart the game with full entrances enabled. Select their HCTP Ultimate entries. Previously installed files do not change just by updating Forge.

Sting walks to the ring, steps through the ropes and poses. Warrior runs, slides in and uses a Shamrock taunt in place of a custom rope shake. Both enter empty-handed. Their individual signatures and CPU priorities remain active. Forge skips the verified logo and missing-video placeholders while retaining their themes.

**HD Undisputed Championship** starts off. To replace just the WWF Championship waist and menu images, enable championship export and this option, supply original PAL SYM, and Forge automatically uses the SYM HD textures loaded in the belt viewer. For automatic detection on a fresh start, place your replacement PNGs in `TexturePacks/SYM-Titles` beside Forge. Use one file beginning with `3eee4f08` and one with `bdc974cc`. The other four titles keep their selected source. The download includes no game art. For a saved list with `HdUndisputed` enabled, supply `--original-sym` and use `--sym-hd` for a custom PNG directory.

For the same built-in list from PowerShell, run

```powershell
.\forge.exe export-list --game "B:\Games\Ultimate No Mercy" --sym "D:\Discs\SYM 2024 FIXES.iso" --ultimate "D:\Discs\HCTP Ultimate.iso" --hctp "D:\Discs\HCTP.iso" --backlash "D:\ROMs\WWF BACKLASH PREVIEW 6 (USA).z64"
```

The default export includes available personal CAWs automatically. For other lists use `--add-caws` with `export-list` to append personal slots 1–6 from your local list or the bundled recipes. Existing CAW slots are preserved. All Backlash Custom entrances are silent, including the six personal slots added to mixed rosters. Forge sets Music to None (0). Direct export to an HD engine advertising `UNM_HD_MUSIC_NONE_V1` needs no audio file. Stock, older HD clients and portable exports include a silent `theme.wav` because stock substitutes RAW for slot 0. Re-export older lists to apply this change. Forge renames the former Backlash Complete list when opening saved lists if the new filename is free.

Supply `--original-sym "D:\Discs\SYM.iso"` for lists using original SYM. Append `--list ".\Lists\My roster.json"` for a saved selection or replace `--game` with `--out` for an overlay.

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
| A wrestler is missing | Check the active count, the source-game category and the game's custom page filters. |
| No combo or CPU fields | Use Choose ROM… to select USA Rev 1 and verify the move profile. |
| Missing entrance clothing | Check the Type's gear annotation. Only mapped entrance pieces appear. The Rock's default SYM attire intentionally has no shades. |
| Video looks low resolution | Verify that you installed the HD engine and exported the full-quality entrance media. Stock video is 64 × 64. |
| Export failed | Read the entry ID and message. Check the source profile, available space, destination permissions and supported donor. Retry a small selection in a new folder. |

For a bug report include the Forge version, client build, disc profile, model ID, outfit Type and the exact message. Keep disc images, ROMs and personal game data out of reports.

## Championship story replacements

1. Open a reviewed Shut Your Mouth or Here Comes the Pain ISO. For direct export select **Ultimate No Mercy folder** and browse to its initialized folder.
2. In **No Mercy export**, choose **Championship stories…**. Forge also checks sibling files named `SYM 2024 FIXES.iso`, `WWE Smackdown Shut Your Mouth.iso` and `WWE Smackdown Here Comes The Pain.iso`. Use **+ Add ISO** for other locations before choosing roles.
3. Pick one championship. **Include alternates** expands the list to possible substitutes. Changing paths or adding discs resets the selection. These are [community-documented branches](https://gamefaqs.gamespot.com/boards/914112-wwf-no-mercy/60178963), independent of your save. Random opponents, shared attires and custom stories may differ. No script is changed.
4. Choose a preferred disc. Other discs fill missing matches. Check individual roles or **Select matched** and review each source dropdown. Unmatched roles stay original. The FIXES disc uses Shane McMahon for the Orton slot. The original slot's media can differ on modified discs.
5. Keep themes and TitanTrons enabled if wanted. **Export replacements** writes the selected wrestlers with their stock IDs.
6. Follow section 5 to start the game.

## Assign and preview championship models

1. Load a reviewed SYM disc. Choose **Championship belts** in the model browser to see the seven flat props and six waist meshes. Drag to rotate and use the wheel to zoom. The nWo and Hulkster straps are accessories under **Props**.
2. Click **Assign belts** under No Mercy export. Select one of the five No Mercy championship slots on the left. The slot determines where the art goes.
3. Pick **Assign source model**. Every reviewed title mesh on the loaded disc is available, even when absent from the default five assignments. Check **0077** for the alternate Big Gold prop. On FIXES, **0071** is another Big Gold prop and **0173** is a Big Gold waist mesh. On original PAL, **0173** is Intercontinental and **0177** is Cruiserweight.
4. Drag the 3D model, scroll to zoom, or use **Reset view**. Switch to waist or hand views for a sample fit. Flat props are curved for fitting. The model browser shows the original mesh. Choosing a model updates the menu art preview. Changing slots retains your picks in the dialog.
5. Use **Cancel** to leave the game untouched. Export writes the five selected pairs of menu and waist textures. A game install with another active Forge title pack requires restoring that pack before changing assignments. Enable texture packs in the client. The stock game controls waist geometry and title history. The Women's and Light Heavyweight slots stay unchanged.
6. PAL disc exports are texture-only. The FIXES game-folder sync can also fit a 3D entrance belt on supported managed single-outfit champions. The static preview does not guarantee fit in motion.

### Optional HD title textures

#### Here Comes the Pain HD 2.1 (SLUS-20787)

The ZIP includes the texture loader. Supply your own HCTP HD 2.1 pack and original supported HCTP disc. The title loader does not read a .7z directly.

1. Extract the HD archive. Find `WWE HERE COMES THE PAIN 2.1/SLUS-20787/replacements`. Keep the original filenames and extensions, including both PNG and DDS files.
2. Open the reviewed HCTP ISO in **NoMercyForge.exe**. In the export panel choose **Load pack…** and select that **replacements** folder. For automatic detection on future launches, put the folder or just the 17 files below in `TexturePacks/HCTP-Titles` beside **NoMercyForge.exe** and reopen the disc. Use the separate SYM folder for SYM.
3. Enable **HD title textures**. Open **Title belts**, choose each destination slot and assign a source model. Check the preview label for HD coverage. Turning the option off restores disc art for the next export.
4. Export to your game or an export folder. If using a folder, copy the contents of **Export** into the game directory, retaining the **texturepacks** structure. Only one Forge title set occupies those five slots at a time. Back up any existing custom set first.
5. The export contains five menu and five waist pictures. Champion saves and entrance models stay unchanged. All eight complete sets include a strap and center plate. Intercontinental retains its original strap. European and the alternate Women's model retain both original maps.

If HD is unavailable, confirm the disc region and check the folder for missing files. Keep the two DDS files as DDS. Selecting **Load pack…** again reports the missing filename.

| Title | Strap | Center plate |
| --- | --- | --- |
| WWE | `adfd1d385381abc7-157bd21dd7c4a239-00005e13.dds` | `659b39c5cf838d4c-55fa97bb74f4f405-00005dd3.png` |
| Intercontinental | Disc | `46a57f79b0cf136a-ce9c6f9297153b11-00005dd3.png` |
| United States | `981923e0cd3cf121-114a5917642c101f-00005e13.dds` | `1f2c036259c89647-287d9e46233c2ce6-00005dd3.png` |
| Hardcore | `6f138455f0aef128-9b4c735a49fde1ff-00005e13.png` | `b7e6d3f9d9d38805-7ceb36a8b5c6aa1f-00005dd3.png` |
| Women’s | `591deb839f49c03d-aaf01db80843d266-00005e13.png` | `35b3927112643f75-3c10f7e8d321c833-00005dd3.png` |
| WWE Tag Team | `b4cf5aacf1b23ee9-4b98baa2dc913436-00005e13.png` | `321ee1d8e21dccfa-cf9fc41ca50c2f8d-00005dd3.png` |
| Cruiserweight | `cae31e7941dddaea-c812e859e98ab23f-00005e13.png` | `2f4fa3d07a40888e-31a93870cbe8f58a-00005dd3.png` |
| World Heavyweight | `97faac61d8725eb2-b618d164fdd29641-00005e13.png` | `2f80e3e4821f2c2d-bd8ed5ae88059240-00005dd3.png` |
| World Tag Team | `b51419e8be6d4123-31f9a351918c501e-00005e13.png` | `d695e04582874be6-48d70666535497c4-00005dd3.png` |

#### Shut Your Mouth PAL

For the reviewed PAL original, put the matching PCSX2 PNGs in `TexturePacks/SYM-Titles` beside the portable editor, or use **Load PNGs…** in No Mercy export. The editor detects this pack when you open the disc. Use **HD title textures** to compare against disc art in the browser or Assign belts. The selector affects all matching models on that disc. FIXES and Big Gold retain their own textures. Six optional padded icons are available in the preview dropdown. The stock game uses the rendered strap and plate for its full-width menu picture.

The public build includes the loader. Supply your own pack. The plate and strap pairs must use their PCSX2 filenames. The 8-character filename prefixes in `src/Forge.Gui/TitleTextures.cs` identify the supported set.

## Here Comes the Pain titles and stages

Load the reviewed HCTP disc and choose **Championship belts**. The browser lists 26 models across the flat and waist variants. In **Assign belts**, select a destination and pick any model, including European (2012) and the alternate Women's belt (2014). These numbers are archive IDs. The five-title export uses stock menu and waist textures. Source variants such as Women's can be previewed and assigned to those five slots. The actual Women's and Light Heavyweight destination slots remain unchanged.

Choose **Arenas** for 47 static scenes including backstage rooms and alternate event sets. Use the GLB export for inspection. Missing material references may leave plain surfaces. The browser excludes the single black placeholder. Source IDs distinguish scene variants.

For a ring layout such as SmackDown! 0000 or RAW 0004, choose **Export arena folder…** with either destination. Look under `arenas/hctp_2003_stageNNNN`. See the [arena inventory](Arenas.md) for all 84 tested layouts across the three discs. Ultimate uses its own folder prefix `hctpu_stage`. The experimental arena overlays use stock No Mercy ring and collision data. Some source materials and moving effects are omitted. Match geometry, lighting, entrances, camera alignment and stands need in-game review. Backstage sets are for preview and GLB only.

## Personal Backlash lists

Open **Export saved lists → Custom CAWs**. For the six personal wrestlers alone, leave slots 1–6 checked and deselect 7–14. Forge includes the recipes. An existing `Lists/Backlash Custom.json` supplies matching personal slots. Slots 7–14 use the Preview 6 appearance selections by default. Back up this folder before upgrading. Keep the Rev 1 and Backlash ROMs locally.

For the standalone lists you can start with an empty source path. Choose an initialized Ultimate No Mercy folder or export to a folder and copy its **wrestlers** directory into the game. Direct export adds a Backlash page when the default layout has room. A folder copy uses the game's own handling of unlisted folders. Restart the game to load changes. Keep the normal game ROM installed.

Each numbered folder includes a native costume, portrait and move data. Available custom textures are enabled per wrestler in **hires**. Leave the game's texture packs enabled. Forge keeps entrance-only clothing under game control so the walkout gear clears at the bell. CAWs with no entrance gear keep their ring look. Re-export older native lists to apply the change. Lists containing a rendered ring portrait show it in the roster and **Edit CAW**. Forge exports both a 256×256 PNG and a native 64×64 portrait using that same look. Older lists keep their saved base portraits. **Edit CAW** edits names, measurements and move slots. Use **Save as** to keep a separate list. Moves unavailable in the stock game may be substituted or omitted.

Mixed PS2 lists still require the corresponding discs and HD engine. Keep PS2 and original versions of the same numbered CAW in separate destinations.

### Optional community textures

The Ultimate No Mercy exporter reads a local `Lists/CommunityLooks.json` beside the application. This optional set uses Jay S’s No Mercy artwork for Hogan, Lesnar, Orton and Cena, plus local Leviathan artwork. Move the file out of Lists to use ROM-only looks. Sting, Steiner and Warrior use their Preview 6 parts either way. The standalone Project64 native export uses ROM parts only.

### Private Backlash textures

Use **Export saved lists → Custom CAWs** with Preview 6 or 3 installed in the selected game's `roms` folder. If the local Backlash Custom list contains custom textures for slots 7–14, choose **Protect private textures** and enter your password twice. The verified encrypted copy replaces those private looks in the working list with ROM-backed recipes. The first six personal CAWs remain available.

Copy `Lists/Backlash.forgepack` to the same location in Forge on another PC. Supply the ROMs there and choose **Unlock private textures** before export. Unlocking applies to one export. Changing lists locks the pack. Save As keeps private textures out of JSON. Keep a backup of the encrypted file and your password. There is no password recovery. Game exports, original texture folders and pre-existing copies of lists are readable files.

### Backlash Preview 6 and 3

Keep WWF No Mercy USA Rev 1 in the game's `roms` folder. Add your own Backlash Preview 6 or 3 ROM alongside it with Backlash in its filename. The HD engine with Backlash support imports compatible Create a Superstar parts at startup. Backlash is an additional source. The base game and its saves stay in place.

For all 14 slots, choose **Custom CAWs** with Preview 6 selected. The native designs use ROM parts without a texture pack or password. Slot 7 has four Hogan Types in order. Black nWo tights, nWo shirt and jeans, red and yellow tights, then Hulkamania shirt and jeans. Unlock a private pack only to use its replacement models and textures. For the six personal slots alongside PS2 wrestlers, use **Vanilla replacements with custom additions**. Verify the detected ROM before export. Preview 6 is preferred when both revisions are available.

For **Vanilla replacements with custom additions**, optionally enable **Backlash menu music** and export directly to the game. This reads Preview 6 or 3 locally and writes `music/14.wav`. Keep the option off for the normal menu. Re-export the full list with the option off to remove Forge's unchanged override. This does not change entrance themes. Other Backlash revisions are unverified. Custom arenas, championships and story mode are outside this importer.

## Project64 and WWF Backlash

For ROM-only costumes, open the **Project64** tab, choose Preview 6 and start it once if the save is missing. Close the emulator and refresh the save path. **Export 14 native CAWs** backs up the save and disables GLideN64 replacement textures for Preview 6, including unrelated replacements for this game. It leaves the texture files in place.

The optional private route uses **Lists/Backlash-P6.forgepack**. This private file contains 14 Preview 6 costume and move records and their installed Forge textures. Keep it separate from **Backlash.forgepack**, which belongs to Ultimate No Mercy. Neither pack is part of the application download.

### Restore on another PC

1. Extract the Preview 6 build into a writable folder. Put **Backlash-P6.forgepack** in **Lists** beside NoMercyForge.exe. Keep the pack and its password backed up.
2. Install Project64 with GLideN64. Open the **Project64** tab, confirm the detected folder or use **Choose folder**, and select the original WWF Backlash Preview 6 USA .z64 ROM.
3. Check the detected save location. If the save is absent, a pack with a fresh Preview 6 starter can create it directly in Project64’s standard Save folder. With a custom save location or a pack without a starter, use **Start Preview 6**, reach the main menu, close the emulator and verify the detected file. Browse explicitly if multiple saves exist.
4. Keep Project64 closed. Choose **Use private pack…** while unlocked. Leaving the tab locks it again. Confirm creation or update. Existing saves never use the starter. Forge updates slots 1–14, preserves other slots and progress, backs up changed files under **Forge backups** and installs GLideN64 textures.
5. Start from the ROM with high-resolution textures enabled. Loading an older save state can bring back the previous roster. No earlier ROM, save, texture dumps, PS2 ISOs or Ultimate No Mercy installation are required.

### Capture a new pack after edits

Only use **Create pack from this save** on the PC with the populated Preview 6 save and the matching Forge CAW PNGs already installed. Close Project64, verify the selected save, enter a password of at least ten characters and confirm. Move any existing portable pack to a safe backup location first. The tool will not overwrite it. Capture stores slots 1–14 and the PNGs under GLideN64's **hires_texture/WWF Backlash P6/Forge CAWs**, without the rest of the save. For automatic save creation, select a separate freshly initialized Preview 6 .fla when prompted. This optional file is included in full, so use a clean starter with no personal progress. Cancel that picker to require an existing destination save. Bring the resulting pack to the other PC.

### Ultimate No Mercy presets

**Vanilla replacements** upgrades 47 existing identities. **Vanilla replacements with custom additions** includes 11 extra wrestlers and the six personal CAWs. **Custom CAWs** offers all 14 CAWs. Slots 7–14 require the encrypted texture pack. Saved JSON lists remain available.
