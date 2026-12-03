# Highlight Toggle

Makes the game's Highlight key a toggle: press it once and highlighting (outlines on the characters in view, usable
objects highlighted) stays on; press it again to turn it off. While it's off, holding the key works as in the stock
game. The key is whatever you bound to Highlight in Options -> Controls (Tab by default).

- **What it teaches:** `Highlight.Request` (the game's highlighting turned on by a mod while its question says yes),
  reading one of the game's own key bindings (`Keybinds.GameKey("Highlight")`) with `Input.Pressed` instead of a fixed
  key, a per-game reset on `GameEvents.GameStarted`, settings (`ModConfig`) and `Notify.OverPlayer`.
- **Settings** (Options -> Works): "Start each game with highlighting on" (off by default), "Show a notice when
  toggled" (on).
- **Try it:** copy `build/Mods/HighlightToggle` (made by `./build.sh`) into the game's `Mods` folder, load a game and
  press Tab: the outlines stay after you let go; press Tab again and they go.
- **Tested:** `tools/smoketest/examples.sh` presses Tab and checks the toggle's log line and that outlines are drawn
  with no key held (`wt.outlines`), and none after the second press. By hand: not yet.
