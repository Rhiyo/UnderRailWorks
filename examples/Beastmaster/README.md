# Beastmaster

A new ability, Call Companion: a rathound joins you, follows you (to other areas too) and fights at your side for a
number of turns. One at a time, with a small HUD line showing its health and the turns it has left.

- **What it teaches:** a mod ability (`Abilities.Add` with an icon, AP cost, cooldown and default key;
  `ModAbility.Available`, `ModAbility.Used`), an ally (`World.Spawn` with `Side.Ally`, `Character.Follow`,
  `World.Despawn`), followers changing areas (`Party.FollowerArrived`), game time (`GameClock.Turns`), a drawn HUD
  part (`Ui.Custom`, `Hud.AddPart`) and settings that change the ability live (`ModConfig.Changed`).
- **Try it:** copy `build/Mods/Beastmaster` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save and press J, or use the paw icon on
  the ability bar. Turns, cooldown and AP cost are in Options -> Works.
- **Tested:** `tools/smoketest/examples.sh` checks that J calls the rathound. By hand: the companion fighting beside
  you, following you through an exit, and leaving after its turns.
