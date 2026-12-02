# Pacing

How fast you level and what a level gives: the XP (or Oddity points) a level costs, the XP you earn, and extra skill,
feat and ability points per level. Turning it off keeps what you have, and the save still loads in the stock game.

- **What it teaches:** the progression hooks: `Progression.ModifyXpNeeded` (`Needed`), `Progression.ModifyXp`
  (`Amount`) and `Progression.ModifyLevelPoints` (`Skill`, `Feat`, `Ability`, `Level`), driven by settings
  (`ModConfig`).
- **Try it:** copy `build/Mods/Pacing` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Change the values in Options -> Works, then earn some
  XP or level up.
- **Tested:** `tools/smoketest/examples.sh` checks that XP earned at 200 % doubles a gain. By hand: XP needed and the
  extra points at a level-up.
