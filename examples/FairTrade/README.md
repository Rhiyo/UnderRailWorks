# Fair Trade

Merchants' prices as two settings: what they charge you and what they pay you for your goods, each as a percentage of
the game's price.

- **What it teaches:** the shortest useful mod, about 25 lines: two settings (`ModConfig`) and two price hooks
  (`Prices.ModifyBuying` and its `Markup`, `Prices.ModifySelling` and its `Factor`).
- **Try it:** copy `build/Mods/FairTrade` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Set the percentages in Options -> Works, then
  open trade with any merchant.
- **Tested:** `tools/smoketest/examples.sh` checks that What merchants charge at 200 % doubles a merchant's price
  factor. By hand: the prices in the barter window.
