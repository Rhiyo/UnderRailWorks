# BepInEx plugins and launcher mods

Mods made for the normal game run in Works unchanged: no port, no mod.json.

- **BepInEx 6 plugins:** install them as their page says (into `BepInEx\plugins` in the game folder), then start the
  game as usual from Steam or GOG, not from BepInEx's launcher. Works finds them and runs them on its own built-in
  BepInEx support. Their settings stay in `BepInEx\config\<GUID>.cfg`, the same file BepInEx uses.
- **Launcher mods** (an exe that starts the game with its patches, such as the Cheat Menu's `UnderrailCheats.exe`):
  leave the exe in the game folder, start the game as usual and switch the mod on in the main menu's Mods screen (an
  exe in the game folder starts switched off: other .NET tools kept there look the same). Works then runs the mod
  inside the game. Only launchers built the way the Cheat Menu's is are supported (see below).
- **A mod that comes as both** (the Cheat Menu does): when the exe patches with a Harmony id the plugin also uses,
  Works runs only the plugin and says so on the exe's card. Remove the exe.
- A plugin or launcher can also go in its own folder in `Mods` (no mod.json needed; the DLL may sit in a subfolder,
  such as `plugins\`).
- **With a mod manager's profile:** `BepInEx\plugins` and `BepInEx\config` are the profile's (beside its mods
  folder), not the game folder's. Plugins and launcher exes in the game folder are then ignored, with a line in the
  log.
- Not supported: BepInEx preloader patchers (`BepInEx\patchers`).

Each one shows on the **Mods** screen like any mod: switch it on or off, set its place in the load order. They start
and stop only with the game (switching one needs a restart). Their log lines are in `UnderRailWorks.log`, marked
`bepinex: <plugin name>`.

Works' BepInEx stand-in (the `bepinex` folder) is adapted from BepInEx and licensed under the LGPL-2.1.

## For mod authors

Build your plugin for BepInEx 6 (.NET Framework) against the normal game, as you would anyway: the same DLL runs on
BepInEx and in Works. Works provides:

- `BasePlugin` (`Load`, `Log`, `Config`, `HarmonyInstance` with the id `BepInEx.Plugin.<GUID>`), `[BepInPlugin]`, `[BepInDependency]` (hard: required;
  soft: loaded first when present; version ranges are ignored), `[BepInIncompatibility]`, `[BepInProcess]`;
- `ConfigFile` (`Bind`, `ConfigEntry<T>`, `ConfigDescription`, `AcceptableValueRange`/`List`, `SettingChanged`,
  `Save`, `Reload`), writing BepInEx's `.cfg` format;
- `ManualLogSource` and `Logger.CreateLogSource` (also `$"..."` log calls), `Paths`, `MetadataHelper`;
- Harmony, including HarmonyX's `PatchAll(Type)`, `Patch` overloads (an ILManipulator patch is skipped),
  `Harmony.CreateAndPatchAll`, `UnpatchSelf`, `UnpatchID`, `CodeMatcher.MatchForward`/`MatchBack(bool, ...)`,
  `SearchBack` and `Transpilers.EmitDelegate`. Not there: HarmonyX's static `UnpatchAll()`, ILManipulators,
  `[HarmonyWrapSafe]`, `HarmonyLib.Tools` and MonoMod (a plugin using them isn't loaded, see below);
- `Assembly.Location`: your plugin's own file (the game's is `underrail.exe` in the game folder);
- XNA 4.0 by name and by reference (answered by FNA), and plugins compiled as 32-bit only.

Each plugin class (each `[BepInPlugin]` GUID) is a mod of its own, also several in one DLL; plugins that reference
each other's DLLs share one copy, as on BepInEx.

Works runs the game as a 64-bit .NET 10 program. A method using .NET Framework features .NET 10 doesn't have (such as
`AppDomainManager`) is left out with a log line, and the rest of the plugin runs. A constructor, an async or iterator
method, or a class built on such features can't be left out quietly: it fails when used, and the Mods screen says the
plugin probably won't work. If your plugin uses part of BepInEx
or HarmonyX that Works doesn't provide yet, it isn't loaded and the Mods screen names what's missing; please
[open an issue](https://github.com/Rhiyo/UnderRailWorks/issues).

Prefer a BepInEx plugin to a launcher exe. Works runs a launcher only if it loads the game by name
(`Assembly.Load("underrail")`), patches it in the same process and starts it through `Assembly.EntryPoint`: Works answers
that call itself, because the game is already running. A launcher that loads `underrail.exe` by file (under Works
that file is Works' own starter), calls the game's `Main` some other way, starts another process or AppDomain, or runs
code after `Main` returns (it returns at once in Works) isn't supported.

Your plugin still uses the game's scrambled names, so it breaks with game updates as it does on BepInEx. Porting it to
Works' API avoids that: see [Coming from BepInEx](FromBepInEx.md).
