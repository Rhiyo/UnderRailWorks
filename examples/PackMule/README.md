# Pack Mule

Mark kinds of items as junk: hover an item in any window and press a key. Junk says so in its tooltip, and at a
merchant an "Offer junk" button puts all of it from your bag into your offer. The game's own Trade button still makes
the deal.

- **What it teaches:** the item under the mouse (`Items.Hovered`), adding to tooltips (`Items.EditTooltip`), the
  barter window (`Trade.Window`, `Trade.WillBuy`, `Trade.Offer`), adding a button to a game window each time it opens
  (`Ui.Button`, `Ui.Add`, `Ui.IsShown`), per-save marks (`SaveData.Of`) and translations.
- **Try it:** copy `build/Mods/PackMule` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Hover an item in your inventory and press Delete
  (again to unmark), then open trade with a merchant and click "Offer junk".
- **Tested:** `tools/smoketest/examples.sh` checks that it loads and registers its tooltip edit. By hand: Delete on a
  hovered item, the tooltip line, Offer junk at a merchant.
