# Shot Breakdown

While the mouse is on a hostile, a note by the cursor says what range and darkness take off your hit chance, by the
game's own formula: for example "Range -16% (78% from close)". Nothing shows when neither costs anything.

- **What it teaches:** asking the game's hit formula a question (`Combat.ShotBreakdown` and its `Chance`, `IfClose`,
  `IfLit`, `Ranged`), a drawn note that follows the mouse (`Ui.Custom`, `Input.Mouse`, `Ui.Move`, `Ui.ToFront`,
  `Hud.Root`, `Hud.Exists`) and translated text with arguments (`T`).
- **Try it:** copy `build/Mods/ShotBreakdown` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Hold a ranged weapon and rest the mouse on a
  hostile that is far away or in the dark.
- **Tested:** `tools/smoketest/examples.sh` checks that it loads and registers. By hand: the note by the cursor over
  an enemy.
