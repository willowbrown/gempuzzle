# Gem Puzzle

A 3D match-3 puzzle game for Windows, inspired by Jewel Quest. Swap neighbouring gems to line up three or more, and gild every tile on the board to clear the level.

- Faceted 3D gems in seven different cuts, rendered with WPF 3D (no external assets)
- Cascades, combos, and reinforced purple tiles that need two matches
- Seven board shapes that repeat with rising difficulty
- Hints, automatic reshuffle when no moves remain, and synthesised sound effects

## Play

Download **GemPuzzle-Setup.exe** from the [Releases page](../../releases) and run it. It installs for just you (no admin rights needed) and adds a Start menu entry. Prefer no installer? Download **GemPuzzle-win-x64.zip**, unzip it and run `GemPuzzle.exe`. Windows 10/11, 64-bit; .NET is included.

Click a gem, then an adjacent gem (or drag) to swap. Line up 3 or more of the same gem to gild the tiles beneath them. Purple tiles need two matches.

## Build from source

Requires Visual Studio 2026 (or the .NET 10 SDK) with the .NET desktop workload.

```
dotnet build GemPuzzle.slnx -c Release
```

Or open `GemPuzzle.slnx` in Visual Studio and press F5.

The Windows installer is built with [Inno Setup](https://jrsoftware.org/isinfo.php) from `installer/GemPuzzle.iss` (the build command is at the top of that file).
