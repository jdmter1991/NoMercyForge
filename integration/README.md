# Historical V1 prototypes

For current native folder support use the [HD engine release](https://github.com/jdmter1991/ultimate-no-mercy-hd-folders/releases/tag/v0.88.1-hd.2). The following patches are historical and are not required for V2.

# Optional engine integration

These are source changes for developers working from [Ultimate No Mercy](https://github.com/shadynightinteractive/ultimate-no-mercy) revision 1395b1f870ecca243295d6d087576158ff348bf1. They are separate from the C# editor and covered by the upstream GNU GPL v3 license in COPYING. Modified for Forge Live, December 2026. No compiled engine, extracted game content or game data is provided.

1. Use a clean checkout of that revision, with the upstream build prerequisites and your own game files.
2. Apply Native.patch with git apply at the engine repository root. Build the Windows client using the upstream build process. This variant can read a complete export copied into the game directory.
3. For the background helper variant apply Companion.patch **after** Native.patch before building. This replaces the native startup code with a handshake to NoMercyForge.exe. Only use the marker and sibling executable from a trusted Live build. Keep the game and its tools in a folder you control.
4. See [the editor guide](../docs/Forge-Live.md) for export and layout. Never install both executable variants in the same folder. Stock 0.88.1 does not perform this handshake. Use the classic portable editor and staged lineup with stock builds.

Both variants use the same streaming and rendering changes. The companion build remains available independently of upstream adoption. The patches target one revision and have not been tested with newer upstream revisions.
