# Coming from BepInEx

UnderRailWorks isn't BepInEx, but a BepInEx plugin maps onto a Works mod almost line for line. Most of the habits
carry over; two things change.

1. **Mods don't use the game's scrambled names.** Prefer Works' API (readable names for characters, items, combat,
   the interface...). Where you still need Harmony on the game's code, find the method by **stable name**
   (`GameCode`), never by its scrambled name: scrambled names change with every game patch, stable names don't.
2. **It runs on Works' engine:** the game is 64-bit on .NET 10 with FNA (an XNA 4.0 reimplementation). XNA types are
   the same; WinForms, `BinaryFormatter` and other .NET Framework-only APIs aren't there.

| BepInEx | UnderRailWorks |
|---|---|
| `[BepInPlugin(guid, name, version)]` on a `BasePlugin` | `mod.json` (`id`, `name`, `version`, `works`) and a class deriving from `WorksMod` |
| `public override void Load()` | `public override void Load()` (then `PostLoad()` once every mod has loaded) |
| `[BepInDependency("other", ">=1.2")]` | `"requires": ["other >= 1.2"]` in mod.json (`optional`, `incompatible` too) |
| `Config.Bind("Section", "Key", 5, "Description")` | a `ModConfig` class with fields and attributes: Works writes `settings.ini` and builds the page in Options -> Works (`GetConfig<T>()`) |
| `Log.LogInfo(...)` | `Log.Info(...)` (`UnderRailWorks.log`, with your mod's name) |
| `new Harmony(guid).PatchAll()` | the same Harmony (`new HarmonyLib.Harmony("YourMod")`, `<UseHarmony>true</UseHarmony>` in the project) |
| `[HarmonyPatch(typeof(c58), nameof(c58.wx))]` | `GameCode.Method("T01234", "M7")`: a stable name (`works.gamecode of c58` in the game's console gives it) |
| `BepInEx/plugins/YourPlugin.dll` | `Mods/YourMod/YourMod.dll` + `mod.json` |
| `BepInEx/config/guid.cfg` | `Mods/YourMod/settings.ini` |
| started from `BepInEx.NET.Framework.Launcher.exe` | started from Steam as usual (the patcher installs Works once) |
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

## Things BepInEx users look for

- **An in-game config menu:** Options -> Works builds a page from your `ModConfig`; no ConfigurationManager needed.
- **Hot reload:** Works reloads mods without restarting (Mods screen; `works.reload YourMod` in the console).
- **A console:** the game's console (the ` key) with Works' commands; add your own with `Commands.Add`.
- **Mod managers:** Works reads `--mods-path <folder>` (and `--works-root <folder>`) so a manager can keep profiles outside the game. Then the manager installs, updates and removes mods (Works checks no updates) while the Mods screen switches and orders them; a mod the manager switched off (its files renamed `*.old`, as r2modman does) is listed as off there and never loaded.

More: [Modding guide](ModdingGuide.md), [Cookbook](Cookbook.md), the [API reference](api/index.md).
