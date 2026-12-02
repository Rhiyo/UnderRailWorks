# Collector's Checklist

A window with every oddity in the game: the ones you've studied (and how often) in green, the ones in your bag not
studied yet in amber, and the rest in grey.

- **What it teaches:** reading the game's item data (`Items.All`, `Items.Code`, `Items.Name`), the player's progress
  (`Progression.StudiedOddities`), the bag (`Inventory.Items`), a window with a coloured list (`Ui.Window`, `Ui.List`
  with `ItemColors`) and a key that opens and closes it (`Keybinds.Add`, `UiWindow.IsOpen`).
- **Try it:** copy `build/Mods/CollectorsChecklist` (made by `./build.sh`) into the game's `Mods` folder, or build it
  as in [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save and press Home.
- **Tested:** `tools/smoketest/examples.sh` checks that Home opens the list. By hand: the list's colours and what it
  marks as carried.
