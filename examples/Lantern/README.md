# Lantern

An example lighting mod: the game's lighting replaced by its own, with light from the game's light sources and from a
lantern you carry, stopped by walls, darker where no light reaches, and a soft glow around each light.

- **What it teaches:** the composing drawing API (docs/Drawing.md): switching the game's lighting off
  (`Lights.GameLighting`), where light comes from (`Lights.Sources`, `Lights.Ambient`) and what blocks it
  (`Area.KindAt`, `TileKind`), tinting every world layer (`WorldDraw.LayerColor`, `LayerTint`, `LayerKind`) and an
  effect over the finished world (`WorldDraw.PostProcess`, `WorldPicture`), plus settings with `EnabledIf`. It works
  alongside every other mod's drawing and Wall Vision's keyhole.
- **Try it:** copy `build/Mods/Lantern` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save and walk around a dark place. Darkness,
  lantern reach and glow are in Options -> Works.
- **Tested:** `tools/smoketest/examples.sh` checks that it colours the world and post-processes it (works.drawstats,
  works.drawtrace). By hand: the look in a dark area.
