# Difficulty Dial

Tune combat to taste: damage you take and deal, your hit chance, your action points per turn, and how fast enemies
notice you sneaking. Every value applies at once, and nothing is written to saves.

- **What it teaches:** modifying hooks, each changing one number as the game works it out:
  `Combat.ModifyIncomingDamage` (`Scale`), `Combat.ModifyHitChance`, `Combat.ModifyTurnPoints` and
  `Stealth.ModifyDetection`; settings with tooltips (`ModConfig`), and a line in the combat log (`Combat.Log`, on
  `Combat.TurnStarted`).
- **Try it:** copy `build/Mods/DifficultyDial` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Change the values in Options -> Works ->
  Difficulty Dial, then start a fight: on your first turn the combat log lists the values in use.
- **Tested:** `tools/smoketest/examples.sh` checks that Damage taken at 200 % doubles a hit. By hand: the other
  settings in a fight, and the combat log line.
