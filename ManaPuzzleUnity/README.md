# Mana Puzzle (Unity)

The Unity version of Mana Puzzle: Gem Puzzle's rules and features with flat mana tokens instead of gems. The tokens (Plains, Island, Swamp, Mountain, Forest, colorless, and snow from level 6) are drawn in code as textures, so there are no art files to import.

Everything else matches Gem Puzzle 3.x: player profiles and statistics, level times, cascades and combos, blue-framed double tiles, endless levels, hints, auto reshuffle and automatic saving. Data is kept in `%AppData%\ManaPuzzle`, separate from Gem Puzzle's.

## Build

Open this folder in Unity 6 (6000.6.12f1) and choose **Mana Puzzle > Build Windows player**, or from a command line:

```
Unity.exe -batchmode -quit -projectPath ManaPuzzleUnity -executeMethod GemPuzzle.BuildTools.Build
```

## Windows installer

The installer is built with [Inno Setup](https://jrsoftware.org/isinfo.php) from `installer/ManaPuzzle.iss`, using the player that **Mana Puzzle > Build Windows player** puts in `Build`. From PowerShell, in the repository root:

```
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" /DAppVersion=1.0.0 "/DSourceDir=$PWD\ManaPuzzleUnity\Build" "/DOutDir=$PWD\dist" ManaPuzzleUnity\installer\ManaPuzzle.iss
```

This makes `dist\ManaPuzzle-Setup.exe`. The Releases page also offers it as `ManaPuzzle-Setup.zip` (just the same installer zipped, for browsers and mail programs that block `.exe` downloads); make that with `Compress-Archive -Path dist\ManaPuzzle-Setup.exe -DestinationPath dist\ManaPuzzle-Setup.zip`. It installs for just you (no admin rights needed), adds a Start menu entry, offers an optional desktop shortcut, and has its own app ID, so it installs alongside Gem Puzzle.

## Android

`ManaPuzzle.apk` is on the [Releases page](../../releases/tag/mana-v1.0.0) next to the installer. It is a 64-bit ARM build that runs in landscape, and you sideload it (allow installs from your browser or file manager when Android asks). Players, statistics and saves are kept in the app's own private storage.

To build it yourself, run the Windows build first (it creates `Assets/Scenes/Main.unity`), then:

```
Unity.exe -batchmode -quit -projectPath ManaPuzzleUnity -executeMethod GemPuzzle.BuildTools.BuildAndroid
```

The APK lands in `Build-android/ManaPuzzle.apk`. It is signed with the release key read from `GemPuzzleKeys/keystore-info.txt` in your user folder (outside the repository). Android only installs updates signed with the same key, so keep that key safe.

## App icon

The icon (five mana tokens on a gold ring) is drawn in code by `Assets/Editor/IconTools.cs`. Every build applies it as the project's default icon, which covers the Windows exe, the installer (`installer/ManaPuzzle.ico`) and the Android launcher. **Mana Puzzle > Generate icon** redraws the files.

Fan-made tribute, not affiliated with or endorsed by Wizards of the Coast. Magic: The Gathering and its mana symbols are trademarks of Wizards of the Coast LLC; the symbols here are original drawings.
