# Ultimate No Mercy folder format and model verification

Forge targets the unmodified Ultimate No Mercy PC client. The PS2 model is converted into the native HD body format. A weighted intermediate preserves skinning and material passes. Keep the port, ROM, source disc and all converted game data local.

This document refers to [ultimate-no-mercy, revision 1395b1f](https://github.com/shadynightinteractive/ultimate-no-mercy/tree/1395b1f870ecca243295d6d087576158ff348bf1). The reference source and the tested Windows binary have separate provenance. A matching source revision for the binary has not been established. The upstream `README.md`, `PUBLISHING.md` and `docs/DEVELOPING.md` describe its ROM import, publishing and generated build dependencies. Forge does not patch, compile or redistribute the game.

## Smooth Play output

A single or batch export uses `Smooth Play/Roster NN`. The user chooses either a portable Export parent or a direct game folder. The latter creates another numbered roster without merging with the installed wrestler folders. `Roster.json` lists member IDs, occupied HD slots, Type order, attachment counts and available media. `Roster.txt` is the player-facing list.

* The renderer loads full-detail `hd.bin`, `hd.json` and `pictures.pak` files. Forge packs the complete geometry into indexed material draws per No Mercy bone. It maps PS2 bind positions to the native stance and stores weighted vertices in the blend table. A short neck folds into the spine. The original skeleton supplies the motion and Smooth Motion interpolation. Fingers have a fixed pose.
* Model directories sort in HD slot order. The primary profile selects an HD slot for each costume. The game supports up to 14 custom HD slots in v0.88.1. Hidden costume profiles take the other slots. Additional unmapped No Mercy characters use built-in records. Never combine two numbered rosters by hand.
* For each reviewed pair, Forge checks the entrance mesh against the match body in each material pass, removes the body and keeps the remaining triangles. The HD bone draw calls a separate rigid accessory for each anchor. These hidden wardrobe profiles use an empty match mesh. No weighted duplicate of the body is drawn. Up to 24 attachment channels are allocated in the roster. Clothing can still intersect in extreme poses. The appearance of simultaneous duplicate entrants needs more testing.
* Both processed media and the original decoded stereo WAV and remuxed MPEG stream are kept once per wrestler. A direct launch uses the older player for eager HD registration. The optional helper reads the stock client’s entrance steps and roster messages for its own session. It supplies stereo sound during walkouts and a separate 4:3 window over the full-screen video step. It preloads 250 frames per mapped video in 4:2:0 and releases the decoders before play. The arena screen remains native. The player inserts silence into the private temporary copy only for themes it could open.
* In the v0.88.1 Windows test, the native player registered both `video.bin` files. Its own full-screen segment still showed the stock Rock clip and a blank segment for Hogan. The latter’s arena screen did use the exported frames. An exchange of the two test clips confirmed these are separate paths. Use the companion, enable Full Screen TitanTrons and keep the game in the foreground for the disc version. In exclusive full screen the game can cover the separate player window.
* A normal exit removes temporary data. The helper uses ordinary launch environment variables and client-generated diagnostics. It does not patch the executable, install a system service or change audio device volume.

## Intermediate profiles and legacy installations

Before HD conversion, Forge prepares `wrestler.json`, `photo.bin` and up to four local `.w13w` files in memory. `wwe13_models` is ordered by costume index 0 through 3. Slot zero supplies the fallback. The intermediate files are also used by the earlier direct-install and championship code below. These are historical format notes for older backups.

* For a new wrestler, `id` identifies a unique folder character, `based_on` names the gameplay donor, and `group` places the character on the Shut Your Mouth page. A new character inherits gameplay settings, including unspecified move slots. The importer sets `keep_relations` to false. A separate addition uses the base suggested for that SYM profile unless the user selects another. See [Moves](NewMoves.md).
* A reviewed upgrade changes a stock folder **in place**. The engine’s ordinary `builtin` branch bypasses weighted registration. Forge first saves the original metadata, then writes a replacement record with `id`, `replaces` and `based_on` all set to the existing stock ID. This selects the weighted branch while keeping the original identity, gameplay donor and moves. There is no second roster entry.
* A reserved ID alone does not establish that the matching wrestler is installed. A missing folder in the inventory may mean a player removed it. A folder supplied by another game is outside the stock upgrade path. Reimporting game content can regenerate stock files.
* The runtime allocates IDs and stages wrestlers for each match. Each packed ID and each photo seat must be unique. A count of possible IDs is not a tested roster capacity. Duplicate folders can acquire suffixes or lose a replacement claim. Keep a single owner of a replacement and back up the roster and saves first.

The folder parser and registration live in `exe/WWFNoMercyRecomp/src/main/arcade_wrestlers.cpp`. See `read_meta`, `read_slots`, the scan for `wwe13_models` and the costume registration code. `mod/src/roster.c` manages staging seats and `mod/src/parts.c` selects the model. The numeric model tag occupies the record at +0x264 and +0x268. `arcade_scene.cpp` issues a weighted draw, then `arcade_view.cpp` gets the current joint transforms and hand pose for the active slot. `wwe13/wwe13_wrestler.cpp` reads the file and performs CPU skinning. Registration alone does not prove that the renderer can open and draw the model.

### Protecting an existing roster

Close the game before installing or restoring. Use the portable game directory after first import. Keep your own backup of the installation and saves. Never delete `.NoMercyForge` while a change remains installed.

1. Forge inventories active wrestler folders and checks competing ID claims. Each upgrade requires a single matching built-in folder in the reviewed set of 64. Its only entry must be the original `wrestler.json`. Both identity fields, the exact source description and a SHA-256 digest of the stock description are checked. Duplicate claims, personal files or changed metadata block the upgrade. A new addition uses its own directory under `wrestlers/Shut Your Mouth` and requires an installed base.
2. Forge stores a verified copy of the old metadata in `.NoMercyForge/<id>`, stages the new files, verifies hashes and rechecks the stock directory. A pending `install.json` records the file hashes and transaction ID. The installer moves the assets first and the metadata last, verifies the result and marks the transaction active.
3. Restore checks all recorded hashes and the required backup before reversing the changes. A later edit stops restoration to protect it. The installer removes only its own files and restores the original metadata. An interrupted install can be restored using its receipt. A different package for an already active identity requires a restore first.
4. A roster batch records each individual transaction ID in `matches.json`. Restoring a batch skips an independent installation made later under the same name. An ambiguous legacy batch may require individual restoration.

## W13W v1 layout

All multi-byte fields below are little endian. Counts and indices are unsigned 32-bit integers unless specified. The table describes this writer’s output. The reader in `Package.cs` validates its own export profile before packaging.

| Region | Contents in order |
|---|---|
| Header | u32 `0x57313357`, u32 version 1, f32 scale |
| Texture pages | Two consecutive sets of width, height and `width × height × 4` bytes of tightly packed RGBA8 |
| Joints | Count, then u8 byte length, ASCII name without a terminator, signed i32 parent, f32 translation XYZ and f32 rotation XYZ |
| Vertices | Count, then 50 bytes per vertex. Eight f32 values encode XYZ, normal XYZ and UV. Three u16 joint indices precede three f32 weights. |
| Indices | Count, then one u32 per corner in triangle order |
| Draws | Count, then 10 bytes each. A page byte and cull byte precede the first index and number of indices. |

Body page 0 is required. An all-cutout model receives a one-pixel white body page. An absent cutout page has dimensions 0 × 0. The writer uses page 1 for any material with a nonopaque texel. The target uses alpha testing and two-sided rendering here. Do not expect graded transparency, source-specific materials or vertex tint. The writer repeats each referenced UV rectangle with a four-pixel guard on each side. It duplicates vertices shared across material boundaries and preserves negative and repeating UVs. Packing stops on missing or ambiguous texture names, bad indices, invalid UVs or an atlas larger than 4096 on either axis.

## Skinning and scale

See [SYM geometry](Geometry.md) for the source scene. The intermediate frame has X toward the actor’s left, Y up, Z forward. The adapter verifies the side of each hand and foot, the head above the pelvis, a unique set of landmarks, topological parents and neutral skin reconstruction. A source pose is reconstructed from weighted inverse-bind and bind transforms. The maximum neutral error must be below 0.001 source units.

| SYM | Runtime name after `Bip ` | Target pose role |
|---|---|---|
| `root`, `koshi`, `mune`, `kubi`, `atama` | Pelvis, Spine, Spine1, Neck, Head | 1, 2, 3, 4, 5 |
| `l_momo`, `l_sune`, `l_ashi` | L Thigh, L Calf, L Foot | 7, 6, 8 |
| `r_momo`, `r_sune`, `r_ashi` | R Thigh, R Calf, R Foot | 14, 13, 15 |
| `l_ninoude`, `l_kote`, `l_te` | L UpperArm, L Forearm, L Hand | 12, 11, 9 |
| `r_ninoude`, `r_kote`, `r_te` | R UpperArm, R Forearm, R Hand | 19, 16, 17 |
| `l_yubi00` through `l_yubi42` and mirrored digits | Finger chains on the respective hand | Hand curl driven by the runtime |
| `l_tsumasaki` and `r_tsumasaki` | L Toe0 and R Toe0 | Follow the feet |
| Other joints | Unique auxiliary names | Follow their nearest mapped ancestor |

The writer derives a uniform fit by dividing a standing pelvis height by the distance from `root` to the lowest vertex with retained foot or toe influence. Automatic package sizing uses two reference measurements, described below. A manual pelvis setting bypasses the automatic adjustment. Vertex positions already include this scale. Joint positions are unscaled world bind differences relative to each parent, with Y and Z negated to compensate for the target loader’s X rotation. The loader applies scale during joint reconstruction. Joint rotations in the file are zero because the neutral frame was already evaluated from the source. Applying the source angles again would double the rest pose.

* The source body multiplier is a signed little-endian Q12 value at byte 244 of `M/CHAR/0###`. Dividing by 4096 gives the source multiplier. A nominal 190 cm grid reproduces this disc’s values. For example, 4312 gives Hogan a nominal 200 cm. Hair and billed heights are excluded. Only the optional SYM size mode uses 89 target units times this multiplier for the body’s standing pelvis. The 89-unit reference is a calibration choice.
* A new wrestler gets a native height code based on nearest whole inches minus 60, clamped to 0–35. Upgrades keep the native settings and use the stock primary costume as the reference. The US Rev 1 roster at ROM offset `0x47D24` provides four pointers per ordinal. The primary record’s byte 6 carries its height code. Taka and Jim Ross have costume-specific values, so a single reference can be approximate.
* The port scales the stance using integer `size = floor(code × 255 / 36)` for codes 0–35. Codes 36–39 use the preset sizes 0, 106, 247 and 56. The scale is `0.97 + size × 0.12 / 255`. Reviewed upright animations `0x2DDE` and `0x2DE0` have a pelvis Y of 97 before the −10 part offset. Forge uses 87 times the native scale as the sole anchor. Default No Mercy sizing targets 2.34 units per inch using the primary costume’s standing height divided by its root-to-sole length, bounded to 1.98–2.10 to limit hair and accessory bias. Presets without an inch value use the source nominal height. In both modes an extra child under the animated root absorbs any difference between the body and stance references. Other poses can still move a foot through or above the mat.

Repeated influences on one joint are added before keeping the largest three. Ties use joint index, and the remaining weights are normalized. `Unm.Measure` reports discarded weight, affected vertices, mapped and inherited joints, and bind error. Inherited joints preserve topology, including hair, attachment and twist chains. The target has no corresponding independent motion for most of them. The shoulders follow the chest because the runtime’s additional clavicle correction assumes a different neutral arm angle. The result uses the target’s wrestling animations and contact logic. No SYM animation clips or collision volumes are transferred.

The approved accessory pairs are listed in `Package.EntranceLayer`. The app, model writer and title sync use the same pairs. A new receipt records whether the wrestler has a shared entrance. Removing a synced title restores that layer for a single costume. Multi-slot exports keep the native costume selection during title sync. The Hand option is a static preview.

For the Hollywood variant, `0322` is the match body and `0327` adds entrance clothing. Only matching source archive and wrestler IDs are accepted. Shared landmarks must agree within 0.005 source units. Additional weighted chains are appended with unique names so a shirt decoration cannot become a head hair joint solely because the original names coincide. The source body remains unchanged. Only single-outfit packages use the override. Multi-outfit exports omit it so the game selects the active costume for entrances too.

## Local checks and limits

The synthetic `UnmTests.Run()` exercises the writer and independent reader, mirrored joint placement, inherited joints, duplicate weights, top-three reduction, page splitting, strict end of file, portrait alpha, folder paths, move slots and IPU framing. It has no disc, ROM or decoder dependency.

In the reviewed Hollywood model, 2,460 source vertices became 2,464 vertices after material splits. All 2,997 triangles and 112 source joints were preserved in the original writer test. Optional SYM sizing adds one joint. Eighty-seven vertices lost a fourth influence, with a maximum discarded share of 13.78%. A separate check against the upstream weighted reader and skinning code found a neutral Y range of 0 to 188.128 at the original 91.7-unit test fit. In that check, moving the root by 27 units displaced the model once, with less than 0.00001 unit residual. Isolated left and right arm rotations affected their respective sides.

The full source sweep checked 353 entries comprising 309 character and accessory entries, 38 stages and 6 objects. No validation errors were reported. An isolated Windows match loaded the Hollywood body against a stock opponent. Another loaded Hollywood and a converted Al Snow at the same time. Captures showed their clothing and faces in motion, standing, grounded and in a grapple. Contact poses can overlap, especially around the hands. These checks cover specific models and poses. They do not establish that every costume, entrance, finisher, grapple or body size is calibrated.

## Portrait

The 2,080-byte `photo.bin` begins with 16 big-endian RGBA5551 colors. Slot zero is transparent. The following 2,048 bytes contain 64 × 64 4-bit indices, high nibble first. A weighted area filter precedes quantization. The Hollywood preset uses a disc menu image. Other portraits can be rendered from the model.

## Source move selections

For a reviewed optional `PAC/MOVES.PAC`, the reader checks the per-profile move IDs against the nested `MOVE/CATE` category tables. Each table has a little-endian record count, 40-byte entries and a trailing index. The ID is at byte 0 and the label starts at byte 8. Profile identity and name must match the model. The two SYM finisher fields are at offsets `0x18` and `0x1A`. These source IDs are distinct from the native IDs below. See [new wrestler moves](NewMoves.md) for how the importer chooses a base and native substitutions.

## Hollywood Hogan moves

SYM profile `0032` selects Atomic Leg Drop 1 and 2 (6005 and 6007), Axe Bomber (3361 at `0xAA` and `0xBA`) and two Big Boot selections (3006 and 5858). The native port has one special standing Leg Drop route.

When adding a separate Hollywood Hogan, the importer sets ten of the 292 zero-based No Mercy USA Rev 1 slots. The remaining 282 carry a null move and keep the donor’s selection and flags. Upgrades of an existing wrestler retain that wrestler’s moves. The choices use native animations and hit records. No SYM animation clips are copied.

| Position | Native move ID | Selection |
|---|---|---|
| 30 | 16250 | Back Body Flip |
| 94 | 3390 | Spinebuster |
| 188 | 5690 | Big Boot |
| 192 and 196 | 6880 | Clothesline from Hell, an **Axe Bomber approximation** |
| 209 | 7980 | Standing Leg Drop |
| 211 and 212 | 8160 | Running Leg Drop |
| 213 | 8670 | Stomp 01 |
| 214 | 9120 | Stomp 01, alternate ground list |

**Leg Drop finisher.** With SPECIAL active, stand at the head of a downed opponent and press B. The port’s `legdrop` extension redirects standing ground strike 209 or 210 to a separate 7980 entry with the finisher record. This route consumes SPECIAL under ordinary rules. A running attack against a downed opponent uses the regular ground strike list. Running Leg Drop 8160 has no finisher override.

**Axe Bomber approximation.** Run toward an upright opponent and press B for the standard running strike. Neither Ax Bomber nor Axe Bomber appears by name among the 1,680 reviewed ROM move entries. Clothesline from Hell is a running clothesline with its own native timing and impact. Slot 192 or 196 is selected by the run state. The alternate input, corner and staggered-opponent branches can use other moves. There is no separate Axe Bomber SPECIAL trigger.

The selection tables and each animation and move-record reference were checked against the supplied ROM. The upstream roster validator accepted the output. An earlier isolated match snapshot contained the extra Leg Drop record and its SPECIAL flag. This establishes that the record loaded. A controlled hit is still needed to verify the finisher in play. The relevant target functions are `read_slots` in `arcade_wrestlers.cpp`, `edits_put_native` in `native/native_movex.cpp`, `move_entry_impl` in `native/native_logic_rt.cpp` and the running and ground strike handlers in `native/native_rom_goto_combat_editor.cpp`.

## Entrance media

The reviewed singles profile at `M/CHAR` carries a video number at byte 318 and a music number at byte 319. Byte 320 is checked against the profile index. The music and video numbers can differ. The local theme converter decodes the chosen ADS stream once to stereo PCM WAV at its original sample rate. The IPU converter reconstructs MPEG sequence, GOP, intra-picture and slice framing around existing encoded video. It accepts the observed 352 × 240 IPUM variant and assumes the NTSC rate 30000/1001. Its coding-flag interpretation follows the [FFmpeg IPU decoder](https://github.com/FFmpeg/FFmpeg/blob/master/libavcodec/mpeg12dec.c). `arcade_media.cpp` identifies the separate `theme.*` and `titantron.*` files. Neither converter fetches any material. A successful remux checks framing. Actual decoding and in-game playback are separate checks.

## Other target formats

The experimental stage picture follows the separate arena loader. See [the geometry notes](Geometry.md) for its limits. An arena picture does not import the source collision or camera system. Native titles use imported palettes, UI graphics, waist sprites, save slots and career state. A reviewed SYM belt can be fitted visually to a separate entrance model. The match costume and portrait stay unchanged. No target title or championship save state is written by the model converter.
