# Word Gets Around

Friendly characters near you now and then comment on what you've done: quests finished, bodies left behind, money,
wounds, your level. Other mods can add their own lines.

- **What it teaches:** rules over game state (`Quests.Completed`, `Quests.Active`, `Variables.Global`,
  `Character.Health`, `Inventory.Money`, `Character.Level`), a character speaking (`Character.Say`), choosing nearby
  speakers (`World.Visible`, `Character.CanTalk`, `Character.Attitude`), and a library API as a plain public static
  class (`WordGetsAround.AddLine`; other mods add "WordGetsAround" to their `mod.json` `"requires"`).
- **Try it:** copy `build/Mods/WordGetsAround` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Walk around a town after finishing a few quests.
  The pause between remarks and the distance are in Options -> Works.
- **Tested:** `tools/smoketest/examples.sh` checks that it counts kills. By hand: the lines characters say
  (chance-based).
