# Mana Puzzle (Unity)

The Unity version of Mana Puzzle: Gem Puzzle's rules and features with flat mana tokens instead of gems. The tokens (Plains, Island, Swamp, Mountain, Forest, colorless, and snow from level 6) are drawn in code as textures, so there are no art files to import.

Everything else matches Gem Puzzle 3.x: player profiles and statistics, level times, cascades and combos, blue-framed double tiles, endless levels, hints, auto reshuffle and automatic saving. Data is kept in `%AppData%\ManaPuzzle`, separate from Gem Puzzle's.

## Build

Open this folder in Unity 6 (6000.6.12f1) and choose **Mana Puzzle > Build Windows player**, or from a command line:

```
Unity.exe -batchmode -quit -projectPath ManaPuzzleUnity -executeMethod GemPuzzle.BuildTools.Build
```

Fan-made tribute, not affiliated with or endorsed by Wizards of the Coast. Magic: The Gathering and its mana symbols are trademarks of Wizards of the Coast LLC; the symbols here are original drawings.
