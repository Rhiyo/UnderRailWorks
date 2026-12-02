# Hello Quest

A quest and a conversation, the second step after Hello Works. A key starts a conversation with the nearest character
you can see; it gives you a small favour to do, and asking again completes it.

- **What it teaches:** a quest (`Quests.Add`, `Quests.State`), a conversation built in code (`Dialogs.Add`, `Branch`
  with `Condition.Quest`, `Line`, `Option`, `Next`, `Dialog.End`), outcomes (`Outcome.StartQuest`,
  `Outcome.CompleteQuest`, `Outcome.SetFlag`, `Outcome.AddInt`), starting it on anyone (`Dialogs.Start`), and finding
  the nearest character (`World.Visible`, `Character.CanTalk`) with a key (`Keybinds.Add`).
- **Try it:** copy `build/Mods/HelloQuest` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save, stand near someone and press End
  (rebindable in Options -> Controls). Talk twice to finish the quest.
- **Tested:** `tools/smoketest/examples.sh` checks that its quest exists and starts by its full id. By hand: End to
  talk to someone, and the conversation.
