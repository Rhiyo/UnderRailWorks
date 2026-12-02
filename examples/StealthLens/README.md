# Stealth Lens

While you sneak, a label over each enemy in view says how close you can get before it starts noticing you, by the
game's own detection rule: red when it's noticing you already, amber within 2 tiles of that line, green beyond. It can
also mark the floor where each enemy would notice you.

- **What it teaches:** the game's detection rule as a question (`Stealth.Notice` and its `SightRange`, `Within`,
  `Noticing`; `Stealth.NoticesAt`), whether the player sneaks (`Character.HasStatusEffect("stealthMode")`), labels
  over characters (`Ui.Overlay`, `Character.ScreenBounds`) and coloured floor tiles (`TileMarks`, `Replace`, `Clear`).
- **Try it:** copy `build/Mods/StealthLens` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Turn on stealth mode near hostiles. "Show where
  enemies notice you" in Options -> Works switches the floor marks.
- **Tested:** `tools/smoketest/examples.sh` checks that it loads and registers. By hand: labels and marked tiles while
  sneaking.
