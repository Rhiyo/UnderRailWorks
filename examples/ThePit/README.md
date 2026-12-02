# The Pit

A pit master near the north gate of South Gate Station runs a gauntlet: pay the entry and waves of hostile creatures
come at you, each bigger than the last, each cleared wave paying out. Your best run is kept with the save.

- **What it teaches:** a placed character with a conversation (`World.Place`, `Dialogs.Add`), temporary enemies that
  are never saved (`World.FreeTilesNear`, `World.Spawn` with `Side.PlayerOnly`, `World.Despawn`), `Combat.Died`, a
  countdown in `GameEvents.Update`, money (`Inventory.TakeMoney`, `AddMoney`), a HUD text (`HudText.Add`) and per-save
  data (`SaveData`, with an old game variable moved over).
- **Try it:** copy `build/Mods/ThePit` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Talk to the Pit Master at South Gate Station's north
  gate with 20 charons. Fee, reward and the pause between waves are in Options -> Works.
- **Tested:** `tools/smoketest/examples.sh` checks that the pit master is placed in South Gate Station. By hand: a run
  of waves and the payouts.
