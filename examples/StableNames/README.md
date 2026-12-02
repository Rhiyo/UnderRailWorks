# Stable names example

A Harmony patch on the game's own code, found by stable name. It logs a line after the game has drawn 300 frames. This
is the exception route: use it only when Works' API has nothing for what you need (and ask for it in Works).

- **What it teaches:** `GameCode.Method("T08069", "Draw")` finds the game's main class's Draw method by its stable
  name, which stays the same across game updates while the game's scrambled names change; `GameCode.NameOf` gives it
  back. The lookup is checked for null, and the mod has no `WorksMod` class: a static `OnLoad(Harmony,
  Action<string>)` gets a Harmony instance and a way to write to Works' log. See docs/ModdingGuide.md, "When Works
  doesn't have what you need", and the console command `works.gamecode`.
- **Try it:** copy `build/Mods/StableNames` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/) with Harmony referenced. Start the game: Works'
  log (`UnderRailWorks\UnderRailWorks.log`) names the patched method, then says "300 frames drawn".
- **Tested:** `tools/smoketest/examples.sh` checks that its patch by stable name runs.
