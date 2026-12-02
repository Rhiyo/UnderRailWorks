# Game Text User

Builds on the [GameText](../GameText) API mod without referencing its DLL: it puts "Game Text example |" in front of
the main menu's version text.

- **What it teaches:** using another mod's API: `mod.json` `"requires": ["GameText >= 1.0"]`, an interface of its own
  with the members it uses (`IGameText`) and `Mods.Api<IGameText>("GameText")` to get an object implementing it, asked
  in `PostLoad` (after every mod's `Load`), and asked again when the other mod is hot-reloaded (`Mods.Reloaded`).
- **Try it:** copy `build/Mods/GameText` and `build/Mods/GameTextUser` (made by `./build.sh`) into the game's `Mods`
  folder, or build it as in [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Look at the version
  text on the main menu. Without GameText it isn't loaded, and the Mods screen says why.
- **Tested:** `tools/smoketest/examples.sh` checks that it hooks GameText and changes the main menu's version text.
