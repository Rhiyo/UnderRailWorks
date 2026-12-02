# Minimap

A minimap on the HUD: what you've discovered around you, exits in the game's transition colours, merchants, mods'
markers, and the characters you can see in their Tab outline colours. Left-click or drag on it to look elsewhere;
right-click it for a large map of the whole area, with buttons for the map's other areas.

- **What it teaches:** a large mod built only from the API (about 370 lines): the area's tiles (`World.Player.Area`,
  `Area.KindAt`, `Area.Exits`, `World.ZoneAreas`, `World.FogOfWar`), characters (`World.Visible`, `World.Characters`,
  `Character.OutlineColor`), markers (`Markers.Here`, `Markers.Changed`), the camera (`Camera.Center`), mouse input
  (`Input.MousePressed`, `Ui.IsHot`), drawing into a control (`Ui.Custom`, `UiCanvas`), a HUD part (`Hud.AddPart`) and
  many settings, including an enum (`Corner`).
- **Try it:** copy `build/Mods/Minimap` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save: the minimap is at the bottom right. F7
  shows or hides it; size, corner and what it shows are in Options -> Works -> Minimap.
- **Tested:** `tools/smoketest/examples.sh` checks that it builds the map of the zone. By hand: clicking and dragging
  on it, the large map (right-click), markers.
