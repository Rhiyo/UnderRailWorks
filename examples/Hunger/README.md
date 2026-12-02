# Hunger

An optional survival rule: you get hungry as game time passes and eat the game's food to stay fed. Hungry and starving
cost strength, agility and dodge. A meter on the HUD shows how fed you are.

- **What it teaches:** game time (`GameEvents.GameTimeAdvanced`, not while paused), noticing what the player eats
  (`Items.Used`, `Item.Uses`), status effects with stat penalties (`StatusEffects.Add`, `StatBonus.Ability`,
  `StatBonus.Dodge`), a value kept per save (`SaveData`, `GameEvents.Saving`, `GameEvents.GameStarted`), a drawn HUD
  part (`Ui.Custom`, `Hud.AddPart`), translations and a console command.
- **Try it:** copy `build/Mods/Hunger` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). It starts switched off: turn it on in the main menu's
  Mods screen. Load a save and watch the meter; in the console, `hunger.set 20` makes you hungry and `hunger.set`
  shows the value. Eat something to fill up.
- **Tested:** `tools/smoketest/examples.sh` checks `hunger.set` and its status on the player. By hand: eating,
  the HUD meter over game time.
