# Gauntlet

Challenges chosen per game, like the game's own difficulty: on the new-game screen pick Off, Tough, Brutal or Custom.
They make hits harder, your attacks weaker, action points fewer, merchants dearer and experience smaller. The choice
is kept with that game, and a HUD note lists what's on.

- **What it teaches:** a choice on the new-game screen (`NewGameOptions.AddChoice`, `NewGameOptions.Applied`,
  `NewGameOptions.Get`), kept with the game (`SaveData.Of`, read again on `GameEvents.GameStarted`), several rule
  hooks at once (`Combat.ModifyIncomingDamage`, `Combat.ModifyTurnPoints`, `Prices.ModifyBuying`,
  `Progression.ModifyXp`) and a HUD text (`HudText.Add`, `HudLines`).
- **Try it:** copy `build/Mods/Gauntlet` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Start a new game: Game Rules -> Mods tab -> Gauntlet.
  Custom takes its values from Options -> Works -> Gauntlet when the game starts.
- **Tested:** `tools/smoketest/examples.sh` checks that it registers its new-game choice and hooks. By hand: choosing
  a challenge on the new-game screen's Mods tab and playing with it (the HUD note).
