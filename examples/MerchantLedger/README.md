# Merchant Ledger

Every time you trade, the merchant's stock and prices are written down. The ledger searches everything you've seen:
type part of an item's name and it lists who had it, where, and what they asked.

- **What it teaches:** the trade window opening (`Trade.Opened`) and what a merchant has (`Character.Merchant`:
  `Merchant.Stock`, `Merchant.Markup`, `Item.Value`), structured per-save data (`SaveData.Set` with dictionaries and lists,
  `SaveData.Keys`), moving old data out of game variables (`Variables.Global`), and a window with a search box
  (`Ui.TextBox` and its `Changed` event).
- **Try it:** copy `build/Mods/MerchantLedger` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Trade with a few merchants, then press L and
  type part of an item's name.
- **Tested:** `tools/smoketest/examples.sh` checks that a trade records the merchant's stock. By hand: L and
  searching.
