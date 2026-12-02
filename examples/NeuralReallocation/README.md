# Neural Reallocation

A neurotechnician near the north gate of South Gate Station resets your skills or your abilities for charons. The
points come back as the game's own unspent points, to place on its level-up screen at your next level-up.

- **What it teaches:** a placed character with a shop-like conversation (`World.Place`, `Dialogs.Add`, `Option` with
  `Condition.Code` and `Outcome.Code`), the character's build (`Character.SkillNames`, `BaseSkill` / `SetBaseSkill`,
  `BaseAbility` / `SetBaseAbility`, `SkillPoints`, `AbilityPoints`), `Progression.BelowLevelCap`, and money
  (`Inventory.Money`, `Inventory.TakeMoney`).
- **Try it:** copy `build/Mods/NeuralReallocation` (made by `./build.sh`) into the game's `Mods` folder, or build it
  as in [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Talk to the Neurotechnician at South Gate
  Station's north gate. Prices are in Options -> Works.
- **Tested:** `tools/smoketest/examples.sh` checks that the technician is placed in South Gate Station. By hand:
  paying for a respec in the conversation.
