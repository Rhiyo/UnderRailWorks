# Scanner

Point at a creature and a readout shows what the game keeps to itself: its level, health and attitude, its damage
threshold and resistance per damage type, and its detection against your stealth.

- **What it teaches:** the character under the mouse (`World.Hovered`), reading a character (`Character.Level`,
  `Health`, `Attitude`, `Resistances`, `Detection`, `Skill`), a HUD text with its own look (`HudText.Add`, `MinWidth`,
  `Background`, `Border`, `HudLines`), a held key (`Keybind.Down`) and an enum setting.
- **Try it:** copy `build/Mods/Scanner` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save and rest the mouse on a hostile. In
  Options -> Works you can show it always, only in combat, or while Left Alt is held, and include friendly and neutral
  characters.
- **Tested:** `tools/smoketest/examples.sh` checks that it loads and registers. By hand: the readout over a hovered
  creature, Left Alt mode.
