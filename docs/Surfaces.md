# SYM surfaces and local model previews

## Character source

For the reviewed build, PAC/CH2.PAC contains the EMD2 family. Select the corresponding entry and decode the YOBJ at member 2 with the RTX3 bank at member 9. Texture names in the YOBJ table are case-insensitive material keys. The ordinal in that table need not match the bank directory order.

| EMD2 IDs | Checked visual details | Bank size |
| --- | --- | --- |
| 0322, 0323 | Hollywood, black bandana, nWo, blue lightning, gloves | 30 maps |
| 0320, 0321 | Yellow bandana and red/yellow attire | 28 maps |
| 0324, 0325 | Red bandana and red/yellow attire | 28 maps |
| 0326 | Red shirt, orange glasses and feathers | 6 maps |
| 0327, 0328 | Black nWo shirt, white glasses and feathers | 6 maps |

The two models in each body pair have different geometry and the same bank. The logo called nwo also appears in the red/yellow banks where its pixels spell HULKSTER. Match the attire by inspecting the pixels. The separate accessory banks require fitting their corresponding mesh.

The reviewed Hollywood menu portrait is nested in MENU/MNCM/TIM2, decimal members 2 then 21. Another copy is at 1 then 30. Expand the inner BPE payload and pass its bytes to SymTexture.Portrait. Each produces the same 128 by 128 RGBA image. The primary numbered MNSP slot 0032 depicts a different person. The MNS5 and MNES slots 0001 are red/yellow portraits.

## Reading textures

* The RTX3 bank has a 16-byte header. Records span 32 bytes each and contain a 16-byte name, txc extension, little-endian length and offset, and four unused bytes. The decoder accepts contiguous payloads and 16-byte alignment.
* Format 19 uses linear 8-bit indices. Swap address bits 3 and 4 before reading the 256-entry RGBA palette. Format 20 uses low-nibble-first indices and a 16-entry palette. Format zero in some stage banks carries direct 32-bit pixels.
* DecodeRaw preserves the source fourth component. This component can contain small values on opaque faces. Decode doubles the fourth component with saturation on masks containing both clear and opaque pixels. The reviewed Glass meshes have closed lenses. Their dark colors have fourth bytes as low as 1, so ordinary opaque coverage keeps the glasses visible. On MaeGami, sc_hair, KamiIta, Botan, Tome, Diamon and TokMoji, values up to 8 count toward the 1% clear threshold. These hair, snap and jewelry textures still need at least 5% solid samples. Other maps use zero for that threshold. Exact PS2 per-material blend behavior remains unverified.
* The TIM2 portrait reader handles version 4, one image, 16- or 128-byte alignment, 8-bit indexed color and a 32-bit palette. Supported dimensions are 128 by 128, 256 by 128 and 256 by 256.
* Portraits.Render uses a depth buffer, wrapped bilinear texture lookup, supersampling for thumbnails and directional light. It shows a selected model in its bind pose. Results do not establish gameplay or animation quality.

## Body coverage and missing maps

A fourth component of zero can mean a transparent cutout or a material effect. Applying every low value as transparency can punch holes in a wrestler’s skin, legs or boots. `Catalog.Decode` passes the YOBJ material information to the coverage check. For each 208-byte material record, `SymMesh` takes the texture index from +40 and records a second pass when the values at +80 and +92 are 1 and `0xffff0000`.

For wrestler bodies only, `SymTexture.ResolveBodyCoverage` examines those second-pass surfaces after the initial alpha adjustment. When more than a quarter of the nonzero samples have a value between 1 and 254, the importer treats the map as a solid surface. Ignoring empty borders in that calculation matters for boots. RGB is unchanged. The asset’s `OpaqueCorrections` lists the affected maps.

The test skips `Glass` and `mc_bac`. It leaves single-pass hair cards and predominantly binary cutouts such as teeth and decals alone. It does not force every texture on an outfit to be opaque. The rule is a heuristic for the reviewed disc. Compare the rendered preview with `DecodeRaw` when investigating a mask.

Two local omissions have narrowly scoped fallbacks. Bradshaw’s 0242 and 0243 borrow only the missing `kuchi` map from 0240. Triple H’s 0029 body member 2 borrows only `hhh13` from 0022. In each case two outfits from that same character supply identical copies. The importer keeps every map already present in the selected outfit.

## Belt previews

The reviewed BG/SOBJ models 0172 through 0177 contain a closed strap loop and separate plate and strap textures. Read mesh member 0 and texture member 10. The plate faces negative Z with the top toward positive X in the decoded coordinate system. The camera brings the plate forward and upright. Front, back and side views use the original geometry. The six modeled accessories are distinct from clothing textures on the wrestler.

```csharp
var belt = catalog.Decode(catalog.Find("BG/SOBJ/0172"));
var wearer = catalog.Decode(catalog.Find("0322"));
var placement = BeltExport.Measure(belt, wearer);
var fitted = BeltExport.Fit(belt, wearer);
var views = BeltExport.Previews(belt, wearer, 256);
var frontPng = Png.Encode(views["front"]);
var icon = BeltExport.Icon(belt);
```

Fit measures a band around the hip joint, matches the closed loop to its width and depth with uniform scale and clearance, and gives the accessory a rigid attachment to koshi. Set hand to true for a placement estimate at r_te. An optional offset vector adjusts placement in decoded source units. The hand remains open in the neutral pose. There is no separate dangling strap animation. Inspect the waist and waist-side views for intersections. The rigid loop does not reshape itself around heavy clothing.

## Stock championship artwork

`BeltExport.Icon` produces a small centered model preview. For a title replacement, `BeltArt.Create` reads the 128 × 128 center plate and 256 × 128 strap independently. It uses the actual YOBJ plate triangles as a mask and lays out both sides and the studs from the strap's UV regions. This preserves the artwork when flattening the closed loop. The order of the two source textures is reversed on 0172.

```csharp
var art = BeltArt.Create(belt);
byte[] waistPng = Png.Encode(art.WaistHD);
byte[] menuPng = Png.Encode(art.MenuHD);
```

| Use | Source for a 4× PNG | Native size | Indexed output |
| --- | --- | --- | --- |
| Worn championship | WaistHD, 256 × 128 | Waist, 64 × 32 | Palette is a 512-byte RGBA5551 table. Texture has an 8-byte header and 2,048 CI8 indices. |
| Title menu | MenuHD, 512 × 128 | Menu, 128 × 32 | Icon has a 16-byte TEX header, 16 RGBA5551 colors and 2,048 packed CI4 bytes. |

The stock worn mesh mirrors one center-to-tip half over the waist. The center sits at U=1 and side plates start around U=18 in its native pixel coordinates. Text on a worn plate can therefore appear mirrored. The full menu graphic keeps both sides and the original lettering. Artwork replacement uses the game’s existing shape, attachment and champion identity. It does not add a championship or change save lineage. The separate waist and hand previews above use SYM geometry, so their outlines differ from a stock in-game title.

## Reproducible checks

TextureTests.Run builds its inputs from scratch. It checks nibble order, palette address permutation, direct color, TIM2 alignment, alpha, truncated and overlapping records, texture sampling, case-insensitive material lookup, determinism and depth rejection. Keep any local decoded previews and comparison files outside version control.
