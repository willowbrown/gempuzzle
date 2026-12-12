# Gem Puzzle

A match-3 puzzle game for Windows, inspired by Jewel Quest, made in Unity. Swap neighbouring gems to line up three or more, and gild every tile on the board to clear the level.

- Real glass gems: reflections, refraction and rainbow dispersion, with a different outline for each cut so every gem is easy to tell apart
- Cascades, combos, and blue-framed tiles that need two matches
- Endless levels: eight board shapes that repeat with rising difficulty, and a level-select screen
- Hint button, optional auto hint, and automatic reshuffle when no moves remain
- Saves automatically, so you can quit any time and pick up where you left off
- Sound effects with a mute toggle that remembers your setting

## Play

Download **GemPuzzle-win-x64.zip** from the [Releases page](../../releases/latest), unzip it and run `GemPuzzle.exe`. Windows 10/11, 64-bit. Nothing else to install.

Click a gem, then an adjacent gem (or drag) to swap. Line up 3 or more of the same gem to gild the tiles beneath them. Blue-framed tiles need two matches.

Your progress and settings are stored in `%AppData%\GemPuzzle`.

## Build from source

Open the `GemPuzzleUnity` folder in Unity 6 (6000.6.12f1 was used) and choose **Gem Puzzle > Build Windows player** from the menu. The build lands in `GemPuzzleUnity/Build`.

From a command line:

```
Unity.exe -batchmode -quit -projectPath GemPuzzleUnity -executeMethod GemPuzzle.BuildTools.Build
```

## Older versions

Versions 1.x and 2.x (WinForms and WPF 3D) are still in the `GemPuzzle` folder and on the Releases page.

by Wil Brown 2027
