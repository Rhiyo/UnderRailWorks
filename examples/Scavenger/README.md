# Scavenger

A new skill, Scavenging (Perception and Intelligence), on the character screen's Other tab. The better you are, the
more salvage (scraps, fusion cells, electronics repair kits) turns up in containers and on fallen creatures. At 40 it
also gives +10 Mechanics.

- **What it teaches:** a mod skill that uses the game's skill points (`CustomStats.AddSkill`, `ModSkill.Value` /
  `Base`, `CustomStats.Changed`), extra loot with a chance per roll (`Loot.Add`), a bonus while a rule holds
  (`Stats.Modify`, `StatBonus.Skill`, `Stats.Refresh`), a console command and translations.
- **Try it:** copy `build/Mods/Scavenger` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). It starts switched off: turn it on in the main
  menu's Mods screen. Put points into Scavenging at a level-up; in the console, `scavenger` shows the skill and the
  loot chance.
- **Tested:** `tools/smoketest/examples.sh` checks its skill through `scavenger`. By hand: salvage in loot, the
  character screen.
