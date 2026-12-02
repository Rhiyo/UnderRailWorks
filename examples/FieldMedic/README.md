# Field Medic

After a fight, if you're hurt, it treats you with what's in your bag, the way the game's own characters do: a bandage
when you're above 40% health (bandages don't work below that), else a health hypo. One item at a time, with the game's
own checks.

- **What it teaches:** using an item as the game does (`Items.Use`), the bag's items and codes (`Inventory.Items`,
  `Item.Code`), a delay after `Combat.Ended` counted in `GameEvents.Update`, a sound shipped with the mod
  (`Assets.Sound`, `treat.wav`), and settings (`ModConfig`).
- **Try it:** copy `build/Mods/FieldMedic` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Carry bandages or health hypos and finish a
  fight below 70% health. The threshold, hypos and sound are in Options -> Works.
- **Tested:** `tools/smoketest/examples.sh` checks that after a fight it treats you with a bandage. By hand: a health
  hypo when too hurt for bandages, and its sound.
