# After-Action Report

When a fight ends, a window sums it up: rounds, damage you dealt and took, hits, misses, critical hits, kills and
attacks dodged. A second column keeps career totals for the save.

- **What it teaches:** combat events (`Combat.Started`, `Combat.AttackResolved` and its result, `Combat.RoundEnded`,
  `Combat.Ended`), totals kept in plain game variables (`Variables.Global`), a window with labels (`Ui.Window`,
  `Ui.Label`, `Ui.SetColor`, `UiWindow.Closed`), the HUD's life (`Hud.Created`, `Hud.Destroyed`), a
  key (`Keybinds.Add`) and settings (`ModConfig`).
- **Try it:** copy `build/Mods/AfterActionReport` (made by `./build.sh`) into the game's `Mods` folder, or build it as
  in [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Win a fight and the report appears; F11 shows
  the last one again. In Options -> Works you can switch the automatic report off and set how many seconds it stays.
- **Tested:** `tools/smoketest/examples.sh` checks that a fight's end logs its summary ("fight over: ..."). By hand:
  the report window and F11.
