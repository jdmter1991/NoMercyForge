# SYM geometry and stage notes

## Model input

Use a decoded little-endian YOBJ from this disc profile. The member number on a wrestler is 2. A nested PAC or BPE envelope must be opened first. Keep the original member for inspection. YOBJ offsets are relative to byte 8. The size at +4 bounds all reads and excludes the trailing POF0 relocation data.

The three counts at +0x18 are draw groups, joints and texture labels. The four pointers at +0x24 identify those tables and the model record. A group is 64 bytes. Its joint-palette runs occupy 32 bytes each and precede the position and normal blocks. Positions have W=1, normals W=0. A rigid run consumes no weight records. Blended runs use V4-32 packets with destination 640 plus the first position index. A four-float record gives shares in palette order. The joint palette uses one-based IDs. Parent IDs in the 80-byte joint records and vertex references in strips are zero-based. The 0 sentinel in a rigid run on the mat and apron is retained as a fixed identity transform. Weighted vectors are merged by joint and normalized. A few four-way source weights sum to less than one.

Each 208-byte material references a texture slot at +40 and a strip list at +200. Each corner has UV, a local vertex reference and RGBA. Corner reuse is by position index, UV and color together within one group. Winding alternates and restarts at each strip. Texture labels can repeat, vary by case and appear in a different order than their bank. Match names before interpreting numeric slots. Do not clamp repeated UVs. Some clothing details wrap many times.

The scene uses right-handed axes with positive X toward the wrestler's left, positive Y up, positive Z toward the face and UV origin at the top left. Units remain SYM model units. Scene bind and inverse bind matrices are in model space. They use System.Numerics row-vector conventions. Euler XYZ is a reconstruction of the local rotations. Neutral reconstruction and joint spheres check consistency. They do not prove animated finger or helper-joint behavior against a PS2 capture. Some turnbuckle cards have zero normals and both winding directions. The decoder uses the first nondegenerate incident face there.

## Local GLB

GLB 2.0 files contain a mesh, grouped indexed primitives, the reconstructed source joint tree and skin, and PNG images embedded in the binary chunk. They contain no animation clips. The local model can be examined with any compatible viewer. A missing texture leaves its material untextured. Untextured source props use an empty label. Alpha on ordinary clothing and cards is a preview approximation. Keep the source member and palette if editing the artwork.

## Stage preview

The BG stage packs contain several kinds of scene, including backstage rooms. Bank 200 covers most stages and stage 0021 uses 0. Static geometry is taken from YOBJ members below 150, at their stored world positions. Some later members are local-space props, moving effects, action-specific pieces or collision data. They are excluded from assembly. Inspect individual members separately.

Part 50001 includes draw flags and Japanese annotations. The reader adds copies for reflection across the YZ plane and 180-degree Y rotation, and excludes event-only and move-camera-only parts. Explicit translucent materials retain their coverage channel. Text schedules from 60010 onward pair a member number with a duration. Only the first frame of each schedule appears. The preview groups triangles by original member number. Stage.Review lists included modules, alternate frames held back, flagged pieces and unresolved texture labels. Its Review list focuses on likely ring, cage, event and local-space pieces and is not an exhaustive directory.

## Arena fitting

The experimental W13A v5 target is restricted by source hash to BG/STG/0000. By default its stage and static crowd replace the base arena's set and crowd through the upstream picture field. No Wii disc or derivative assets are required. The base selection is stock arena 0 with game_arena enabled. The static writer emits piece 0 and piece 1. With W13D stands, Forge omits the static crowd draws and the native crowd node runs the stands. No ring override, custom walk, wall overrides, dynamic signs or movie screen hooks are emitted. The stock ring, posts, pads, aprons, moving ropes and collision logic stay authoritative.

The SYM mat member 953 spans about 30.1 units from center to edge. Member 954 is a 12-unit apron. The fitted surroundings use the stock mat extent of 280 at Y=90, posts at 270 and stock rope corners at 230. The approach-side ramp begins near source Z=96.75 and reaches the deck at Z=239, height 12. Piecewise depth and height fitting maps these landmarks onto the stock RAW approach at Z=1500 and Z=2300, height 160. The XY and Z scales differ, so the exporter uses the inverse scales on normals. Accessory placement, aisle contact, barricade alignment, camera effects, entrance routes and cage modes still need direct gameplay checks. The report lists omitted effects and retained source modules.

The target checks are in upstream arcade_arenas.cpp, arcade_view.cpp (w13_load), wwe13_arena.h and wwe13_arena.cpp. The standalone preview renderer always adds red guide ropes. It does not render the stock ring. A preview image therefore cannot establish a playable arena result.

### Isolated match result and limitations

A No Mercy-only singles trial loaded the converted stage on base 0 with Kane and The Rock. The log selected the custom folder with its own set and crowd and kept the native ring. The final state reached 1,468 match frames with no bad matrices. The capture showed one live stock ring, a lit aisle, the SYM crowd and shattered stage. A bright patch remained beside the right ramp edge. This was a QA-direct arena choice. Manual arena-page selection, entrances, wall contact and special match types require additional checks.

In this isolated configuration the first custom folder uses internal index 23, exposed to the native QA runner as arena 24. Ten stock choices precede thirteen reserved import choices, including when those games are absent. Do not rely on the same numeric choice in an installation with other folders.

The arena installer accepts the tested picture and metadata hashes and only adds a new folder. It refuses to reorder other custom folders. Staged data and a receipt stay under the portable target's .NoMercyForge directory, outside arena discovery. Verification checks both owned file hashes and refuses extra files. Rollback moves the unmodified installation back under that private history directory. If someone edits or adds files, rollback stops to protect those changes. The fit report accompanies local exports and is excluded from the installed game folder.

All 38 stage packs on the reviewed disc produced static previews. Eight had unresolved texture keys. The stage assembly includes backstage environments, and only 0000 has been fitted and tested in a match.
