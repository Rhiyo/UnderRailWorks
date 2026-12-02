# Ambushes

Sometimes, when you come back to a place you've visited before, a pack of creatures is waiting a few tiles away. They
fight only you (station guards stay out of it), clearing them gives experience, and they are never saved.

- **What it teaches:** a zone event (`GameEvents.ZoneLoaded` and its `FirstVisit`), spawning temporary characters
  (`World.FreeTilesNear`, `World.Spawn` with `Side.PlayerOnly`), `Combat.Died`, `Character.GiveXp`, a delay
  counted in `GameEvents.Update`, translated text (`T`, `i18n/english.json`), a console command (`Commands.Add`) and a
  hidden setting (`Hidden`).
- **Try it:** copy `build/Mods/Ambushes` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). It starts switched off: turn it on in the main menu's
  Mods screen. Load a save, open the console (the `` ` `` key) and type `ambush`, or raise the chance in Options -> Works
  and walk back into an area you've seen.
- **Tested:** `tools/smoketest/examples.sh` checks that the `ambush` command springs a pack. By hand: an ambush on
  arriving somewhere again, and the XP for clearing it.
