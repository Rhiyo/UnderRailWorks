# Grudges

Enemies who survive a fight with you hurt (they fled, or you did) hold a grudge. Later, entering another area, one of
them may have tracked you down: it turns up hostile a few tiles away, with a warning.

- **What it teaches:** noting characters during a fight (`Combat.ModifyIncomingDamage` with `HookOrder.Late`,
  `Combat.Died`, `Combat.Ended`), remembering what they were made from (`Character.Blueprint`) in the mod's save data
  (`SaveData.Of`), spawning one again (`World.Spawn` with `Side.Hostile`, `Character.Name`), and a small API for other
  mods (`Mods.Provide`; they call `Mods.Call("Grudges", "Hold", character)`).
- **Try it:** copy `build/Mods/Grudges` (made by `./build.sh`) into the game's `Mods` folder, or build it as in [Your
  first mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/). Hurt an enemy and run from the fight, then go through
  a few area exits. Raise the chance in Options -> Works to see it sooner.
- **Tested:** `tools/smoketest/examples.sh` checks that a held enemy comes back in another zone. By hand: an enemy
  that flees hurt, and coming back later.
