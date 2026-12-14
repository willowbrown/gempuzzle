# Gem Puzzle

A match-3 puzzle game for Windows, inspired by Jewel Quest, made in Unity. Swap neighbouring gems to line up three or more, and gild every tile on the board to clear the level.

- Real glass gems: reflections, refraction and rainbow dispersion, with a different outline for each cut so every gem is easy to tell apart
- Player profiles: anyone on the computer can add their name, and each player keeps their own progress, saved game and statistics
- Cascades, combos, and blue-framed tiles that need two matches
- Endless levels: eight board shapes that repeat with rising difficulty, and a level-select screen
- Hint button, optional auto hint, and automatic reshuffle when no moves remain
- Saves automatically, so you can quit any time and pick up where you left off
- Sound effects with a mute toggle that remembers your setting

## Play

Download from the [Releases page](../../releases/latest) and pick one:

- **GemPuzzle-Setup.exe**: the installer. It installs for just you (no admin rights needed) and adds a Start menu entry.
- **GemPuzzle-Setup.zip**: the same installer inside a zip, for browsers or mail programs that block `.exe` downloads.
- **GemPuzzle-win-x64.zip**: no installer. Unzip it and run `GemPuzzle.exe`.

Windows 10/11, 64-bit. Nothing else to install.

Click a gem, then an adjacent gem (or drag) to swap. Line up 3 or more of the same gem to gild the tiles beneath them. Blue-framed tiles need two matches.

### Players and statistics

The game asks who is playing when it starts. Pick your name or type a new one. The **Players** button switches player at any time and shows each player's statistics: levels completed, best and total score, moves, gems cleared, tiles turned gold, biggest combo, time played and more.

Everything is stored on the computer in `%AppData%\GemPuzzle`. Each player has a folder under `players\` with their own `save.txt`, `progress.txt` and `stats.json`, so you can read or back up the data as plain files. To remove a player, delete their folder.

## Build from source

Open the `GemPuzzleUnity` folder in Unity 6 (6000.6.12f1 was used) and choose **Gem Puzzle > Build Windows player** from the menu. The build lands in `GemPuzzleUnity/Build`.

From a command line:

```
Unity.exe -batchmode -quit -projectPath GemPuzzleUnity -executeMethod GemPuzzle.BuildTools.Build
```

The installer is built with [Inno Setup](https://jrsoftware.org/isinfo.php) from `GemPuzzleUnity/installer/GemPuzzle.iss` (the build command is at the top of that file).

## Mana Puzzle

A spin-off with the same rules and features but flat Magic-style mana tokens instead of gems.

- **Windows and Android:** download `ManaPuzzle-Setup.exe` (or `ManaPuzzle-Setup.zip`, the same installer zipped for browsers and mail programs that block `.exe` files) or `ManaPuzzle.apk` from the [Mana Puzzle release](../../releases/tag/mana-v1.0.0). The Unity project and build notes are in [`ManaPuzzleUnity`](ManaPuzzleUnity).
- **In a browser:** [play it online](https://wilbrown.net/manapuzzle/play/) (nothing to install, works on phones too). The source is [`ManaPuzzle/index.html`](ManaPuzzle), a single self-contained file you can also open straight from disk.

Fan-made tribute, not affiliated with or endorsed by Wizards of the Coast.

## Older versions

Versions 1.x and 2.x (WinForms and WPF 3D) are still in the `GemPuzzle` folder and on the Releases page.

by Wil Brown 2027
