# Campfire Cooking

A content pack: no code, only JSON. Two cooking recipes known from the start: Cave Hopper Meat into a Cave Hopper
Steak, and a Siphoner Tongue into a Fried Siphoner Tongue.

- **What it teaches:** the smallest content pack: a `mod.json` and one file, `content/recipes.json`, with the
  `recipes` section (result item, slots by item code, category, `known`). See [Content
  packs](https://rhiyo.github.io/UnderRailWorks/ContentPacks/).
- **Try it:** copy `build/Mods/CampfireCooking` (made by `./build.sh`; it's the folder as it is) or this folder into
  the game's `Mods` folder. Load a save, open the crafting window and look in the Processing list; carry some Cave
  Hopper Meat to make a steak.
- **Tested:** `tools/smoketest/examples.sh` checks that both recipes load and are known in game. By hand: cooking them
  at a workbench.
