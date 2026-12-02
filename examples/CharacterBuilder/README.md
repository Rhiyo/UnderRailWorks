# Character Builder

The game's character-building numbers as settings: ability points and their range at creation, skill points and feats
at creation, skill points per level, and how often you get a feat or an ability point. The defaults are the game's
own, so it changes nothing until you change a value.

- **What it teaches:** the smallest kind of rules mod: a `ModConfig` class with headers and ranges, copied into
  `CharacterRules` when the mod loads and again when the player changes a setting (`ModConfig.Changed`).
- **Try it:** copy `build/Mods/CharacterBuilder` (made by `./build.sh`) into the game's `Mods` folder, or build it as
  in [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). It starts switched off: turn it on in the
  main menu's Mods screen. Change a value in Options -> Works, then start a new character, or level up an existing
  one.
- **Tested:** `tools/smoketest/examples.sh` checks that its rules are applied at load (the log's "rules:" line). By
  hand: the creation screen's numbers and a level-up.
