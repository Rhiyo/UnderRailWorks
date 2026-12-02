# Workbench Planner

A window with every recipe you know, the game's and mods', and whether you can make it now from what you carry: ready
ones first in green, the rest with the components or skill levels they still need. Select one for details.

- **What it teaches:** the crafting data (`Crafting.Plans` and each plan's `CanCraft`, `Missing`, `Lacks`, `Needs`,
  `Category`), a window with a selectable list (`Ui.Window`, `Ui.List`, `ItemColors`, `Selected`), a key
  (`Keybinds.Add`) and translated text (`T`).
- **Try it:** copy `build/Mods/WorkbenchPlanner` (made by `./build.sh`) into the game's `Mods` folder, or build it as
  in [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save and press D.
- **Tested:** `tools/smoketest/examples.sh` checks that D opens it. By hand: picking a row.
