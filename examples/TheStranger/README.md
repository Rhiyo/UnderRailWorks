# The Stranger

A new character near the north gate of South Gate Station says someone with your face owes him 10 charons. Pay him
(now or later, which starts a quest) and he gives you two bandages for your trouble.

- **What it teaches:** a character added to an existing map (`World.Place`, `Placement`), a conversation with a branch
  on quest state and flags (`Dialogs.Add`, `Branch`, `Condition.Flag`, `Condition.Quest`, `Condition.Code`), outcomes
  (`Outcome.StartQuest`, `Outcome.CompleteQuest`, `Outcome.SetFlag`, `Outcome.Code`), a quest (`Quests.Add`,
  `Quests.State`, `Quests.Start`) and the player's money and bag (`Inventory.TakeMoney`, `Inventory.Add`). Only plain
  variables and the quest's state go into the save.
- **Try it:** copy `build/Mods/TheStranger` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save in South Gate Station and talk to
  the Stranger at the north gate.
- **Tested:** `tools/smoketest/examples.sh` checks that its quest exists by its full id and the stranger is placed. By
  hand: the conversation: paying or not.
