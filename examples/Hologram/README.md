# Hologram

Your character drawn as a see-through blue hologram. A short example of the low-level drawing API.

- **What it teaches:** a "look" (`WorldDraw.DrawLayer`): a handler that draws one layer itself, here only the player's
  own sprite (`LayerKind.Body`, `Layer.Entity.Character`), with `Layer.Draw` and the batch that's already begun, and
  returns false for everything else. It never begins or ends batches or switches render targets, so it works with Wall
  Vision's keyhole. See docs/Drawing.md.
- **Try it:** copy `build/Mods/Hologram` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save. "Draw the player as a hologram" in
  Options -> Works switches it off and on.
- **Tested:** `tools/smoketest/examples.sh` checks that it draws the player's look (works.drawstats). By hand: the
  look itself.
