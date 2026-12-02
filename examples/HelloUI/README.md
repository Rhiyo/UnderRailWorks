# Hello UI

A small panel on the HUD shows how long this session has been played, with a Hide button. A key shows or hides it.

- **What it teaches:** settings from a `ModConfig` class with no UI code (`Header`, `Label`, `Tooltip`), and a panel
  on the in-game HUD, added again each time the HUD is built (`Hud.Created`, `Ui.Panel`, `Ui.Label`,
  `Ui.Button`, `Ui.Add`, `Ui.Show`, `Ui.SetText`), plus a key (`Keybinds.Add`) and `PostLoad` with
  `ModLoader.IsLoaded`.
- **Try it:** copy `build/Mods/HelloUI` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save: the clock is on the left of the screen.
  Page Up shows or hides it (rebindable in Options -> Controls); "Show the clock panel" in Options -> Works sets whether
  it shows at the start.
- **Tested:** `tools/smoketest/examples.sh` checks that its panel is added to the HUD. By hand: Page Up and the Hide
  button.
