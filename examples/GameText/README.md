# Game Text

An example API mod. Works has `Text.Set` to replace a text for good, but nothing to change the game's text as it is
looked up. This mod adds that with one Harmony patch and offers it to other mods as a hook, so only this one mod
touches the game's code. It does nothing visible by itself; [GameTextUser](../GameTextUser) uses it.

- **What it teaches:** the rules of an API mod (docs/ModdingGuide.md, "Making an API mod"): its own namespace and id,
  the API in one public class with only .NET and Works types (`GameTextApi`), offered with `Mods.Provide`; a `Hook<T>`
  so other mods' handlers are owned, ordered and removed when they unload (`Hook.Run`, `Hook.Any`), with Works'
  `HookValue<T>` as its argument (the text's key and the text, which handlers may change) so it keeps the hook rules
  and dependents still need no reference to this DLL; and every game
  lookup checked, with the feature off and one log line when it isn't found (`Working`).
- **Try it:** copy `build/Mods/GameText` and `build/Mods/GameTextUser` (made by `./build.sh`) into the game's `Mods`
  folder. Works' log (`UnderRailWorks\UnderRailWorks.log`) says "ready", and the main menu's version text changes.
- **Tested:** `tools/smoketest/examples.sh` checks that it patches the text lookup (by stable name) and offers its
  hook.
