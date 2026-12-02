# Status Board

A small HUD panel spells out what the game only shows as icons: your health, your status effects by name with the
turns they have left, and in combat your AP and MP and whose turn it is. It also says over your head when an effect
wears off.

- **What it teaches:** status effects (`Character.StatusEffects`, `StatusEffect.TurnsLeft` / `Stacks` / `Permanent`,
  `StatusEffects.Applied`, `StatusEffects.Removed`), the fight's state (`Combat.ActionPoints`,
  `Combat.MovementPoints`, `Combat.Round`, `Combat.Current`), a HUD text at the top centre (`HudText.Add`,
  `HudAnchor.Top`), and plurals (`Text.Count`).
- **Try it:** copy `build/Mods/StatusBoard` (made by `./build.sh`) into the game's `Mods` folder, or build it as in
  [Your first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Load a save: the board is at the top centre.
  Take a drug or start a fight to see more. In Options -> Works it can show only in combat.
- **Tested:** `tools/smoketest/examples.sh` checks that it loads and registers. By hand: the panel's statuses and
  turns, the floating text when one ends.
