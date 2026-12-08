# BepInEx plugins and launcher mods

Mods made for the normal game run in Works unchanged: no port, no mod.json.

- **BepInEx 6 plugins:** install them as their page says (into `BepInEx\plugins` in the game folder), then start the
  game as usual from Steam or GOG, not from BepInEx's launcher. Works finds them and runs them on its own built-in
  BepInEx support. Their settings stay in `BepInEx\config\<GUID>.cfg`, the same file BepInEx uses.
- **Launcher mods** (an exe that starts the game with its patches, such as the Cheat Menu's `UnderrailCheats.exe`):
  leave the exe in the game folder and start the game as usual. Works runs the mod inside the game. Only launchers
  built the way the Cheat Menu's is are supported (see below); if a mod also comes as a BepInEx plugin, use that.
- A plugin or launcher can also go in its own folder in `Mods` (no mod.json needed).

Each one shows on the **Mods** screen like any mod: switch it on or off, set its place in the load order. They start
and stop only with the game (switching one needs a restart). Their log lines are in `UnderRailWorks.log`, marked
`bepinex: <plugin name>`.

## For mod authors

Build your plugin for BepInEx 6 (.NET Framework) against the normal game, as you would anyway: the same DLL runs on
BepInEx and in Works. Works provides:

- `BasePlugin` (`Load`, `Log`, `Config`), `[BepInPlugin]`, `[BepInDependency]` (hard: required; soft: loaded first
  when present), `[BepInIncompatibility]`, `[BepInProcess]`;
- `ConfigFile` (`Bind`, `ConfigEntry<T>`, `ConfigDescription`, `AcceptableValueRange`/`List`, `SettingChanged`,
  `Save`, `Reload`), writing BepInEx's `.cfg` format;
- `ManualLogSource` and `Logger.CreateLogSource` (also `$"..."` log calls), `Paths`, `MetadataHelper`;
- Harmony, including HarmonyX's `PatchAll(Type)` and `Patch` overloads (an ILManipulator patch is skipped);
- XNA 4.0 by name and by reference (answered by FNA), and plugins compiled as 32-bit only.

Works runs the game as a 64-bit .NET 10 program. A method using .NET Framework features .NET 10 doesn't have (such as
`AppDomainManager`) is left out with a log line, and the rest of the plugin runs. If your plugin uses part of BepInEx
Works doesn't provide yet, the Mods screen names it; please [open an issue](https://github.com/Rhiyo/UnderRailWorks/issues).

Prefer a BepInEx plugin to a launcher exe. Works runs a launcher only if it loads the game by name
(`Assembly.Load("underrail")`), patches it in the same process and starts it through `Assembly.EntryPoint`: Works answers
that call itself, because the game is already running. A launcher that loads `underrail.exe` by file (under Works
that file is Works' own starter), calls the game's `Main` some other way, starts another process or AppDomain, or runs
code after `Main` returns (it returns at once in Works) isn't supported.

Your plugin still uses the game's scrambled names, so it breaks with game updates as it does on BepInEx. Porting it to
Works' API avoids that: see [Coming from BepInEx](FromBepInEx.md).
