# The Prospector

A content pack: no code, only JSON. An old prospector near the north gate of South Gate Station cut his hand and asks
for a bandage, which starts a small quest. Big Bret mentions him, and sells his lucky pick once.

- **What it teaches:** most sections of a content pack in one file, `content/prospector.json`: `quests`, `dialogs`
  (branches on quest state, conditions on items and skills, outcomes), `placements`, `dialogPatches` (a new option in
  Big Bret's conversation), `items` (a copy of a game item with new stats), `itemEdits`, `stores`, `loot` and
  `recipes`. See [Content packs](https://rhiyo.github.io/UnderRailWorks/ContentPacks/).
- **Try it:** copy `build/Mods/TheProspector` (made by `./build.sh`; it's the folder as it is) or this folder into the
  game's `Mods` folder. Load a save in South Gate Station, find the Old Prospector at the north gate, and bring him a
  bandage.
- **Tested:** `tools/smoketest/examples.sh` checks that its quest, item and recipe exist, the prospector is placed and
  Big Bret has the new option. By hand: the conversations and bringing the bandage.
