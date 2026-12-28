# How new wrestlers get moves

Adding a separate wrestler selects a No Mercy base and writes a partial moveset alongside the model. Upgrading an existing wrestler keeps that wrestler’s moves. Choosing a different base for an addition changes the inherited moves and gameplay settings. The reviewed choices still apply.

## What to expect

The report names the source action, the native substitute, the native ID and the slots it occupies. An arrow indicates a substitution. A slot marked **SPECIAL** has its first flag set. A source finisher can become a regular attack when that is the closest supported control. The original game’s animations, timing, pin transitions, damage and AI do not transfer.

| New character | Suggested base | Examples of the match |
|---|---|---|
| Hollywood Hulk Hogan | Kane | The existing preset uses Big Boot, running Clothesline from Hell for Axe Bomber and a special Leg Drop. Stand at a downed opponent’s head with SPECIAL active and press B. |
| Brock Lesnar | Kurt Angle | Fireman Carry to Pancake preserves the F-Five’s carry and face-first landing but loses the full spin. Triple Powerbomb Pin adds a lift to Double Powerbomb Pin. German suplexes, Bearhug and the running clothesline round out the set. |
| Rob Van Dam | Eddie Guerrero | Frog Splash occupies aerial special slot 262. Spinning kicks, shoulder thrusts and a running senton come from other source selections. |
| Randy Orton | Edge | The disc lists Overdrive and Complete Shot. Their substitutes are Falling Neck Breaker and Downward Spiral. |
| Ric Flair | Dean Malenko | Figure 4 Leg Lock fills leg-hold slots 157 and 240. Multiple Chops approximates the corner chop. |
| Rhyno | Edge | Spear in running slots 192 and 196 approximates the Gore as a regular running strike. |

## Matching rules

1. Use the wrestler’s four-digit `M/CHAR` profile across all its costumes. The two finishers are the little-endian IDs at offsets `0x18` and `0x1A`. The source lookup resolves these through category 3 in `PAC/MOVES.PAC`. The preset choices were reviewed against the supplied disc.
2. Start from the same stock wrestler where one exists. For other identities the preset chooses a stock performer with similar moves or style. Choices reflect the reviewed profile and can differ from another edition or era of the wrestler.
3. Apply the signature choices first. For the other slots, require a matching source menu category and label. A maneuver from an unrelated category cannot displace a signature. The first matching choice for each open slot wins. If the source move table cannot be verified, only the previously reviewed preset remains.
4. Save 292 entries in `moves.json`. A row of `[null, 0, 0, 0]` preserves the base’s selection and flags. Up to 29 slots per named profile were selected on the reviewed disc. The four ambiguous labels WSM, OJL, KTM and OMP retain the entire base moveset. No extra move records are created for these rules. Hogan keeps the separate leg-drop behavior described above.

The 66 named profiles were checked against both USA Rev 1 move menus, the native animation and record tables, the installed stock base IDs and the upstream JSON validator. These checks cover data compatibility. Reachability, exact hit timing, opponent reactions and AI choices need match play to confirm. See [the target format](Target.md) for what the port inherits from each base.
