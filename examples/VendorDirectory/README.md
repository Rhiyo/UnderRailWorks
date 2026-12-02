# Vendor Directory

A list of every merchant in the current zone, nearest first, with how many items they had when you last traded and a
Trade button: within reach by default, or from anywhere in the zone if you switch that on.

- **What it teaches:** finding characters (`World.Characters`, `Character.Merchant`, `Merchant.Stock`), opening the
  game's trade window (`Trade.Open`) and noticing it open (`Trade.Opened`), a window of rows refreshed while it's open
  (`Ui.Window`, `UiRows.In`, `UiRows.Button`), plurals (`Text.Count`) and plain game variables (`Variables.Global`).
- **Try it:** copy `build/Mods/VendorDirectory` (made by `./build.sh`) into the game's `Mods` folder, or build it as
  in [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). In a town, press F6. "Trade from anywhere in
  the zone" and the reach are in Options -> Works.
- **Tested:** `tools/smoketest/examples.sh` checks that F6 lists the merchants. By hand: Trade from the list.
