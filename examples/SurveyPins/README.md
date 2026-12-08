# Survey Pins

Pin notes to the map: point at a spot, press a key and type a note; the pin shows on the Minimap (rest the mouse on it
to read it). The key on a pin removes it. Locked containers you've found get a pin with their lock's difficulty, until
you open them.

- **What it teaches:** markers kept in the save's mod data (`Markers.Add`, `Markers.Of`, `Markers.Remove`), the tile
  under the mouse (`World.HoveredTile`), the game's own popups (`Ui.Ask`, `Ui.Confirm`), containers and locks
  (`World.Containers`, `Container.Lock`, `ObjectLock.IsLocked` / `Difficulty`) and what's discovered (`Area.KindAt`,
  `TileKind.Nothing`). It shows how one mod's data appears in another (the Minimap).
- **Try it:** copy `build/Mods/SurveyPins` and `build/Mods/Minimap` (made by `./build.sh`) into the game's `Mods`
  folder, or build it as in [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Point at a spot and
  press Insert. The locked-container pins can be switched off in Options -> Works.
- **Tested:** `tools/smoketest/examples.sh` checks that it loads and registers. By hand: Insert to pin a note, the
  pins on the Minimap.
