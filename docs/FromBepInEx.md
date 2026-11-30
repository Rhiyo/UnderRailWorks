# Coming from BepInEx or a Harmony mod

UnderRailWorks isn't BepInEx, but a BepInEx plugin maps onto a Works mod almost line for line. Most of the habits
carry over; two things change.

1. **Mods don't use the game's scrambled names.** Prefer Works' API (readable names for characters, items, combat,
   the interface...). Where you still need Harmony on the game's code, find the method by **stable name**
   (`GameCode`), never by its scrambled name: scrambled names change with every game patch, stable names don't.
2. **It runs on Works' engine:** the game is 64-bit on .NET 10 with FNA (an XNA 4.0 reimplementation). XNA types are
   the same, and most .NET Framework code runs unchanged; .NET Framework-only features that modern .NET dropped
   (creating AppDomains, .NET Remoting, `.exe.config` files) aren't there.

| BepInEx | UnderRailWorks |
|---|---|
| `[BepInPlugin(guid, name, version)]` on a `BasePlugin` | `mod.json` (`id`, `name`, `version`, `works`) and a class deriving from `WorksMod` |
| `public override void Load()` | `public override void Load()` (then `PostLoad()` once every mod has loaded) |
| `[BepInDependency("other", ">=1.2")]` | `"requires": ["other >= 1.2"]` in mod.json (`optional`, `incompatible` too) |
| `Config.Bind("Section", "Key", 5, "Description")` | a `ModConfig` class with fields and attributes: Works writes `settings.ini` and builds the page in Options -> Works (`GetConfig<T>()`) |
| `Log.LogInfo(...)` | `Log.Info(...)` (your mod's `Log`: a line in `UnderRailWorks.log`, Works' LogOutput.log, with the time, level and your mod's id; also `Warn`, `Error`, `Debug`; `Log=` in UnderRailWorks.ini sets the level written, `LogConsole=1` shows it live as BepInEx's console does) |
| `new Harmony(guid).PatchAll()` | the same Harmony (`new HarmonyLib.Harmony("YourMod")`, `<UseHarmony>true</UseHarmony>` in the project) |
| `[HarmonyPatch(typeof(c58), nameof(c58.wx))]` | `GameCode.Method("T01234", "M7")`: a stable name (`works.gamecode of c58` in the game's console gives it; `GameCode` is [Preview](Versioning.md)) |
| `BepInEx/plugins/YourPlugin.dll` | `Mods/YourMod/YourMod.dll` + `mod.json` |
| `BepInEx/config/guid.cfg` | `Mods/YourMod/settings.ini` |
| a preloader patcher in `BepInEx/patchers/` (`Patch(AssemblyDefinition)`) | `Mods/YourMod/patchers/*.dll` + `"patcher": "Namespace.Type"` in mod.json, with `static void Patch(ModuleDefinition)` or `Patch(AssemblyDefinition)` ([Preloader patchers](ModJson.md#preloader-patchers)) |
| started from `BepInEx.NET.Framework.Launcher.exe` | started from Steam as usual (Works' start files, copied into the game folder, start it) |
| a whole replaced game file | the mod's `data` folder: `Mods/YourMod/data/<path>` is read instead of the game's `data/<path>` |

## A small port

A BepInEx plugin that multiplies the game speed by patching a scrambled method:

```csharp
[BepInPlugin("you.gamespeed", "Game Speed", "1.0.0")]
public class Plugin : BasePlugin
{
    [HarmonyPatch(typeof(c58), nameof(c58.wx))]      // breaks with the next game patch
    class SpeedPatch { static void Postfix(c60 __instance) { /* ... */ } }
    public override void Load() { new Harmony("you.gamespeed").PatchAll(); }
}
```

The same as a Works mod:

```json
{ "id": "GameSpeed", "name": "Game Speed", "version": "1.0.0", "works": "0.9",
  "updateKeys": ["Nexus:123"] }
```

```csharp
using HarmonyLib;
using UnderRailWorks;

public sealed class SpeedConfig : ModConfig
{
    [Label("Speed"), Range(1, 4)] public int Multiplier = 2;
}

public sealed class GameSpeed : WorksMod
{
    public override void Load()
    {
        var config = GetConfig<SpeedConfig>();
        var target = GameCode.Method("T01234", "M7");      // the stable name works.gamecode gives for it
        if (target == null) { Log.Info("not found in this game version: speed unchanged"); return; }
        new Harmony("GameSpeed").Patch(target, postfix: new HarmonyMethod(typeof(GameSpeed), nameof(After)));
    }
    static void After() { /* ... */ }
}
```

The setting shows up in Options -> Works, the mod survives game patches as long as Works ships the new name map, and
players are told about new versions (`updateKeys`).

## A Harmony mod for the stock game (underrail.exe.config)

Some UnderRail mods load without BepInEx. They ship an `underrail.exe.config` whose `appDomainManagerType` starts the
mod before the game's Main, and they use Harmony on the game's scrambled names through reflection (VaultVox does).
Most of that code runs on Works unchanged. Measured with VaultVox: every one of its patches installed, and dialogue
capture worked. What has to change:

- **The entry point, and no `underrail.exe.config`.** Works runs the game on .NET 10, which doesn't read that file, and
  Works uses `underrail.exe.config` itself: it's one of its start files on Windows. A mod's zip that brings its own
  replaces Works' (Works then doesn't start). So the mod needs a `mod.json` in `Mods/YourMod/` naming your existing
  bootstrap as its `"entry": "Namespace.Type.Method"` (a public static method taking nothing, a `Harmony` or a string;
  [mod.json](ModJson.md)), or a public class with `public static void OnLoad(HarmonyLib.Harmony harmony)`, or a
  `WorksMod`.
- **Your files go in your folder,** not the game folder: `Path.GetDirectoryName(typeof(YourMod).Assembly.Location)`,
  not `AppDomain.CurrentDomain.BaseDirectory` (that's the game folder). With a mod manager, your folder isn't even
  inside the game folder.
- **Don't ship `0Harmony.dll`.** Works brings Harmony 2.4; mods built against Harmony 2.x run on it (VaultVox, built
  against 2.2, does). An older copy extracted into the game folder no longer breaks Works: it keeps its own in
  `UnderRailWorks.cache`.
- **64-bit only.** Native DLLs you load (a speech engine, a hook library) need 64-bit builds; a 32-bit one fails with
  error 193.
- **Metadata tokens are the stock game's.** `underrail.exe` stays the stock exe under Works (its hash is the stock
  game's), and the code that runs, Works' patched copy (`UnderRailWorks.cache\UnderRail.Game.exe`), keeps every type,
  field and method at its stock metadata token, so a version check on `MethodBase.MetadataToken` sees the stock values
  (since Nov 30 2026: every one is checked on each build; VaultVox itself not tried again yet. A mod's preloader patcher that adds members to the game's types can still move them, with a warning in the
  log.) Better still, check that the members you patch exist (as `GameCode` does).
- **XNA lives in `FNA`.** XNA types such as `Microsoft.Xna.Framework.Game` and `GameTime` are in the assembly `FNA`, not
  `Microsoft.Xna.Framework.Game` / `Microsoft.Xna.Framework`. Find them with `typeof` (compile against FNA) or by
  searching every loaded assembly for the type's full name, never by assembly name.
- **The Escape menu's free row** (between Options and Quit) is shared: a button you put there stays where you put it,
  and Works' own mod rows go below it. With Works, use `EscapeMenu.AddModAction` (Works places it), or
  `EscapeMenu.AddButton` to put a row right after one of the game's buttons.

## Things BepInEx users look for

- **An in-game config menu:** Options -> Works builds a page from your `ModConfig`; no ConfigurationManager needed.
- **Hot reload:** Works reloads mods without restarting (Mods screen; `works.reload YourMod` in the console).
- **A console:** the game's console (the `` ` `` key) with Works' commands; add your own with `Commands.Add`.
- **Mod managers:** Works reads `--mods-path <folder>` (and `--works-root <folder>`) so a manager can keep profiles
  outside the game. Then the manager installs, updates and removes mods (Works checks no updates) while the Mods
  screen switches and orders them; a mod the manager switched off (its files renamed `*.old`, as r2modman does) is
  listed as off there and never loaded.

More: [Modding guide](ModdingGuide.md), [Cookbook](Cookbook.md), the [API reference](api/index.md).
