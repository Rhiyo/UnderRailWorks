# Hello Works

The smallest example mod: start here. About 30 lines, only Works' public API.

- **What it does:** writes "hello from HelloWorks" in `UnderRailWorks\UnderRailWorks.log` when it loads; when you
  arrive in a zone it logs the zone's id and shows a short message over your character; in the console (the `` ` ``
  key), `helloworks.where` prints your name, zone, area and tile.
- **What it teaches:** a mod class (`WorksMod`, `Load`), the mod's log (`Log.Info`), a game event
  (`GameEvents.ZoneLoaded` and its `ZoneLoad` argument), a message (`Notify.OverPlayer`), a console command
  (`Commands.Add`), and reading the world (`World.Player`, `World.ZoneId`, `Character.Area`, `Character.Position`).
- **Try it:** build it as in [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/) (or copy the built
  `build/Mods/HelloWorks` into the game's `Mods` folder), load a save, open the console and type `helloworks.where`.
- **Tested:** `tools/smoketest/examples.sh` checks the load line, the zone line and
  `helloworks.where`.
