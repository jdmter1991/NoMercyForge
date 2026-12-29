# Forge 0.3.0 • Windows x64

The Live ZIP contains the editor and export tools. It does not contain a game executable, ROM, disc, music, art or example export. Use your own local game files.

## Choose a workflow

* **Native client** is recommended for play. Extract the Live ZIP into a new tools folder. Run NoMercyForge.exe there. After exporting, copy the contents of Forge/Export into an initialized, compatible native game directory. Start Ultimate No Mercy.exe normally. No helper is needed.
* **Companion client** is useful while adjusting exports. Extract the Live ZIP beside the compatible game executable. Keep NoMercyForge.exe, ForgeLive.v1 and the Forge folder together. Start the game normally or use Play game. It starts Forge in the background and closes the helper on exit.
* **Unmodified Ultimate No Mercy 0.88.1** supports the classic portable editor and staged Smooth Play lineups only. Use the regular portable ZIP and the [classic guide](How-to-use.md). The Live ZIP cannot upgrade a stock game executable. The two engine modifications are supplied as source patches for developers.

## Select and export

1. Close the game. Open the top-level NoMercyForge.exe and browse to your own supported disc. Avoid the nested portable editor for Live exports.
2. Keep Export folder selected. The default destination is Forge/Export.
3. Open Export wrestlers… and keep Separate source-game category checked. Tick just the wrestlers you want. Review names and keep themes and TitanTrons enabled where mapped.
4. Choose Export source group. Repeat with a second disc in the same folder. A new numbered folder is added for each batch. The last export of the same source ID wins. Choose an empty destination for a fresh collection.
5. For supported SYM discs, open Title belts, review the previews and select Export 5 title textures. The game retains its championship holders and records.
6. For native installation copy .forge, wrestlers, Smooth Play and texturepacks together. Back up prior mods before replacing a collection. Avoid merging two generated catalogs. Keep the original export for future edits.
7. In Superstar Select, choose Select Game and change the outfit with Type. The client can switch between exported wrestlers without restarting. Restart after changing the files. Keep Smooth Motion and Full Entrances enabled and automatic merging off.

Re-export old collections to generate full-colour portraits, single skinned entrance models and separate Hollywood and red-and-yellow Hogan videos. Source media coverage varies by disc. The engine supports up to 16 active model slots. For command-line export use export-folder with --source-game, --select and --live.
