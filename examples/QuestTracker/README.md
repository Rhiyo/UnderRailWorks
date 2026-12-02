# Quest Tracker

Your active quests on the HUD, newest first, with their journal text, and a line in the chat log when one is done or
failed.

- **What it teaches:** quests (`Quests.Active`, `Quests.Info`, `Quests.JournalText`, `Quests.Changed`), wrapping text
  (`Ui.Wrap`, `Ui.TextWidth`), a panel rebuilt only when something changed (`Ui.Panel`, `UiPanel.Background`,
  `ModConfig.OnChanged`), a named HUD part (`Hud.AddPart`) and a chat log line (`Notify.Log`).
- **Try it:** copy `build/Mods/QuestTracker` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save with active quests: the tracker is
  at the top left, below the portrait. F8 shows or hides it; size and lines are in Options -> Works -> Quest Tracker.
- **Tested:** `tools/smoketest/examples.sh` checks that it tracks a quest that starts. By hand: the panel and F8.
