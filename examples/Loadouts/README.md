# Loadouts

Three gear sets per game: save what you wear and wield, and put a set back on with one click or one key. The items
must be in your bag, and it doesn't work during combat.

- **What it teaches:** the player's equipment (`Character.Equipment`, `EquipSlot`, `Equipment.Equip`), sets kept with
  the game (`SaveData`, with old values moved over from `Variables.Global`), a window of rows with buttons
  (`Ui.Window`, `UiRows.In`, `UiRows.Button`, `Ui.Resize`), and keys with and without a default (`Keybinds.Add`).
- **Try it:** copy `build/Mods/Loadouts` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save and press K: Save a set, change your gear,
  then Wear it. The "Wear loadout 1-3" keys have no default: set them in Options -> Controls.
- **Tested:** `tools/smoketest/examples.sh` checks that it loads and registers. By hand: K, saving and wearing a set.
