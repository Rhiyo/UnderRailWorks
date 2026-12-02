# Contract Board

A contractor near the north gate of South Gate Station offers generated jobs: bounties (put down a number of hostiles)
and deliveries (bring supplies). Each job you take is a quest under "Contracts" in the journal, with its progress in
the text, paid in charons and XP when you turn it in.

- **What it teaches:** a placed character (`World.Place`, `Placement`), a conversation whose options are built from
  the current state (`Dialogs.Add`, `Option`, `OptionGrayed`, `Outcome.Code`, `Condition.Code`), a pool of quests
  (`Quests.Add`, `Quests.Start`, `Quests.Complete`, `Quests.Active`), journal text changed live (`Text.Set`), state in
  plain game variables (`Variables.Global`), and events that move the jobs on (`Combat.AttackResolved`,
  `Inventory.ItemAdded`).
- **Try it:** copy `build/Mods/ContractBoard` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Talk to the Contractor at the north gate of
  South Gate Station and take a job.
- **Tested:** `tools/smoketest/examples.sh` checks that its quests exist by their full ids and the Contractor is placed.
  By hand: taking, doing and turning in a contract, and its journal text.
