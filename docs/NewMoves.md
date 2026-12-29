# Moves and CPU settings

New additions start with a No Mercy base. Replacements retain their stock moves and CPU profile by default. **Moves + CPU** controls the two choices independently for each wrestler. The reviewed Hogan preset always starts with the shared Brisco and Patterson slot. The settings apply to all outfits in the current session.

## What to expect

The report names the source action, the native substitute, the native ID and the slots it occupies. An arrow indicates a substitution. A slot marked **SPECIAL** has its first flag set. A source finisher can become a regular attack when that is the closest supported control. The original game’s animations, timing, pin transitions, damage and AI do not transfer.

| New character | Suggested base | Examples of the match |
|---|---|---|
| Hollywood Hulk Hogan | Gerald Brisco and Pat Patterson (`jim_ross`) | Big Boot → ear cup → Leg Drop, Strong Lariat option, standalone SPECIAL Leg Drop, an enzuigiri substitute and Clothesline from Hell for Axe Bomber. |
| Brock Lesnar | Kurt Angle | Fireman Carry to Pancake preserves the F-Five’s carry and face-first landing but loses the full spin. Triple Powerbomb Pin adds a lift to Double Powerbomb Pin. German suplexes, Bearhug and the running clothesline round out the set. |
| Rob Van Dam | Eddie Guerrero | Frog Splash occupies aerial special slot 262. Spinning kicks, shoulder thrusts and a running senton come from other source selections. |
| Randy Orton | Edge | On the original SYM disc, Overdrive and Complete Shot use Falling Neck Breaker and Downward Spiral. The reviewed modified slot uses Shane McMahon's stock moves. |
| Ric Flair | Dean Malenko | Figure 4 Leg Lock fills leg-hold slots 157 and 240. Multiple Chops approximates the corner chop. |
| Rhyno | Edge | Spear in running slots 192 and 196 approximates the Gore as a regular running strike. |

## Matching rules

1. Use the SYM wrestler’s four-digit `M/CHAR` profile across all its costumes. The two finishers are the little-endian IDs at offsets `0x18` and `0x1A`. The source lookup resolves these through category 3 in `PAC/MOVES.PAC`. The preset choices were reviewed against the supplied disc.
2. Start from the same stock wrestler where one exists. For other identities the preset chooses a stock performer with similar moves or style. Choices reflect the reviewed profile and can differ from another edition or era of the wrestler.
3. Apply the signature choices first. For the other slots, require a matching source menu category and label. A maneuver from an unrelated category cannot displace a signature. The first matching choice for each open slot wins. If the source move table cannot be verified, only the previously reviewed preset remains.
4. When move overrides exist, write 292 entries in `moves.json`. A row of `[null, 0, 0, 0]` preserves the base’s selection and flags. The extra paired entries and standing Leg Drop extension are specific to Hogan.

## Computer behavior

The default addition uses the verified No Mercy base’s 184-byte move selection and 32-byte abilities record. Forge patches CPU bits 92 through 148 of the abilities section, then decodes the result again as a check. Hogan also receives heavyweight ability settings. The stock loader can clear the adjacent relationship fields for an added wrestler. The test game retained the exported CPU fields. The roster includes no emulator codes, game executable changes or runtime memory writes by Forge.

On the two SYM builds, the reader checks the matching `MOVES.PAC` table and the COM4 profile assignment. Here Comes the Pain uses its own WAZA labels, CHAR offsets `0x20` and `0x22` for the two finishers and a separate COM assignment when available. The tool uses labels, ratings, native move matches and reviewed presets to estimate tendencies. It cannot run the original PS2 decision scripts. It skips source labels for a known substituted model.

In the UI use **Suggested tendencies**, **Keep the No Mercy base** or **Custom tendencies**. A field edit switches to Custom. The first nonzero preference is used by the native setup routine. Availability, stock special cases and match conditions can affect the final choice. To use the second choice by itself, set the first to None.

In the CLI, `--source-moves` opts stock replacements into mapped moves and suggested CPU settings. `--inherit-cpu` keeps the stock ability record. For one wrestler, `--cpu` accepts 13 comma-separated integers in the following order.

| Field | Values |
| --- | --- |
| 1. Style | 0–5 |
| 2–3. Early standing and grounded decisions | 0–2 each |
| 4. First preference | Native move slot, or 0 |
| 5–6. Late standing and grounded decisions | 0–3 each |
| 7. Second preference | Native move slot, or 0 |
| 8. Attack mix | 0–4 |
| 9–10. Defense against strikes and grapples | 0–2 each |
| 11–12. Aggression and outside behavior | 0–4 each |
| 13. Taunt frequency | 0–2 |

Allowed preferences are 0, 70, 81, 94, 104, 128, 138, 155–158, 198, 209–216, 230, 236, 261 and 262. These are native **slots**. The game resolves them against the wrestler's own move list. Use `forge.exe moves` to inspect the donor, suggested values, ROM availability, route and mapped moves before exporting.

## Hogan

With his preset and the verified ROM, Hogan’s first preference is the front SPECIAL. The linked move travels in his export for every outfit. Use `--hogan-special boot-drop` to require this setup or `--hogan-special lariat` to choose Strong Lariat. The latter preset favors the grounded Leg Drop. Without the ROM, automatic mode uses the lariat and stock CPU behavior.

The standalone head strike follows the [Revenge move guide](https://gamefaqs.gamespot.com/n64/199288-wcw-nwo-revenge/faqs/3369). The choices also draw on the [No Mercy taunt guide](https://gamefaqs.gamespot.com/n64/914112-wwf-no-mercy/faqs/9825) and [Hogan move notes](https://www.tapatalk.com/groups/no_mercy_library/hulk-hogan-t1473.html). The enzuigiri choice is an approximation based on the [leftover move guide](https://gamefaqs.gamespot.com/n64/914112-wwf-no-mercy/faqs/29411). No additional games or move libraries are required.

[Target format and test limits](Target.md) covers the paired move sequence, data layout and the difference between base damage and observed stamina changes.
