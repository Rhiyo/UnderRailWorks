# Bounty Hunter

A Mark Target ability makes a hostile easier to hit (-10 dodge and evasion for 6 turns), and killing a marked hostile
pays a bounty in charons. A new feat, Headhunter, pays 50% more. A ledger window lists the bounties of this game.

- **What it teaches:** a targeted ability (`Abilities.Add` with `AbilityTarget.Character`, `ModAbility.Range`), a mod
  status effect with bonuses (`StatusEffects.Add`, `StatBonus.Dodge`, `ModStatus.Apply` / `Has`), a feat (`Feats.Add`,
  `FeatRequirements`, `Character.HasFeat`), a hook that runs last (`Combat.Dying` with `HookOrder.Last`), money
  (`Inventory.AddMoney`), per-save data (`SaveData`), a window with a list (`Ui.Window`, `Ui.List`), translations and
  a decimal setting.
- **Try it:** copy `build/Mods/BountyHunter` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). In a fight, press F4 (or the ability's icon) and
  click a hostile; kill it while it's marked. F10 opens the ledger. Headhunter shows on the level-up screen from level
  4 with Perception 6.
- **Tested:** `tools/smoketest/examples.sh` checks the Marked status on a hostile, and its bounty when it dies.
  By hand: marking with F4 and a click, and the F10 ledger.
