# mod.json and the mod folder

A mod is a folder in the game's `Mods` folder (or in the folder a mod manager passes with `--mods-path`). Works reads
its `mod.json` when the game starts. Keys are read ignoring case. A key Works doesn't know is logged as most likely a
typo ("require" for "requires") and ignored.

```json
{
  "id": "BountyHunter",
  "name": "Bounty Hunter",
  "version": "1.2.0",
  "author": "you",
  "description": "Bounties on named hostiles, paid at any merchant.",
  "works": "0.9",
  "game": "1.3.1.2",
  "requires": ["SomeLibrary >= 1.1"],
  "optional": ["Minimap"],
  "sortAfter": ["HudLayout"],
  "incompatible": ["OldBounties"],
  "expansions": ["Expedition"],
  "multiplayer": "both",
  "startsOff": false,
  "updateKeys": ["GitHub:you/BountyHunter"],
  "homepage": "https://github.com/you/BountyHunter",
  "issues": "https://github.com/you/BountyHunter/issues",
  "license": "MIT"
}
```

## Keys

| Key | What it does |
|---|---|
| `id` | The mod's id: other mods name it by this, and its settings, save data and log lines use it. Without it, the folder's name. With the SDK, keep it the same as the project's `AssemblyName` (the SDK names the folder after that). Keep it stable once released. |
| `name` | The name shown on the Mods screen. Without it, the id. |
| `version` | Its version, like `1.2.0` (a suffix after `-` or `+` is ignored). Without it, the version of the mod's DLL. Other mods' `requires` compare against it, and update checks use it. |
| `author`, `description` | Shown on the Mods screen. |
| `works` | The Works API version it was built for, like `0.9`. Information only: a note on the Mods screen and in the log. Whether a mod loads is decided by what it uses: every Works member it calls must exist ([Versions & API stability](Versioning.md)). |
| `game` | The game version it was made for, like `1.3.1.2`. Shown, not enforced. |
| `requires` | Mods that must be installed, switched on and loadable, each `"Id"`, `"Id >= 1.2"` or `"Id@1.2"` (a lowest version). They load first. A missing one keeps this mod from loading, and the Mods screen says why. |
| `optional` | Mods loaded before this one when they are there (same syntax). Not needed. |
| `sortAfter`, `sortBefore` | Ids of mods this one loads after / before when they are there. Load order only. |
| `incompatible` | While one of these (at least that version, same syntax) is switched on and loadable, this mod isn't loaded. |
| `expansions` | The game's expansions it needs: `"Expedition"` and `"Heavy Duty"` (or their ids, `xpbl` and `xphw`). |
| `multiplayer` | `"both"` (the default): everyone in a multiplayer game needs it, the same version. `"client"`: it only changes this player's own screen (a minimap, the HUD's layout), so the others needn't have it. |
| `startsOff` | `true`: switched off until the player switches it on (gameplay rules, difficulty changes). |
| `updateKeys` | Where it's published, for update checks: `"GitHub:owner/repo"` (releases tagged `v1.2.0`), `"GitHub:owner/repo@YourMod"` (several mods in one repo: tags `YourMod-v1.2.0`), `"Nexus:123"`. See the [Modding guide](ModdingGuide.md). |
| `homepage`, `issues`, `license` | Shown on the Mods screen: its page, where to report problems, its licence. |
| `entry` | `"Namespace.Type.Method"`: how a mod without a `WorksMod` class starts (a plain Harmony mod, a port of a stock-game mod). A public static method in one of the mod's DLLs, taking nothing, one `HarmonyLib.Harmony` (the mod's own, id `UnderRailWorks.<id>`) or one `string` (`"UnderRailWorks"`). Works calls it once, at the start, in load order; if it throws, the mod is marked failed with the reason. With `entry`, Works looks for no `WorksMod` class or `OnLoad`. Such a mod has no Unload: it can't be reloaded while the game runs, and switching it on or off takes effect at the next start ([below](#entry-and-patcher-mods-need-a-restart)). |
| `patcher` | `"Namespace.Type"`: a **preloader patcher**, a class in a DLL in the mod's `patchers/` folder whose `public static void Patch(Mono.Cecil.ModuleDefinition game)` rewrites the game's code before the game loads. Read [Preloader patchers](#preloader-patchers) first: its rules keep saves loadable. |

## The folder

| | |
|---|---|
| `mod.json` | The manifest above. A content pack is a mod with only this and `content/`. |
| `*.dll` | The mod's code. Every DLL in the folder is loaded (the mod's own libraries too), then checked for the entry point: one public class deriving from `WorksMod` (or, minimal, a public class with `static void OnLoad(HarmonyLib.Harmony harmony)`, or the method mod.json's `entry` names). Don't put `0Harmony.dll`, `FNA.dll` or `UnderRailWorks.dll` in it: Works brings those. Without a `version`, the DLL named after the id (or the folder) gives it. |
| `content/*.json` | A content pack: items, recipes, dialogs, quests, placements, triggers, stores, loot ([Cookbook](Cookbook.md) and the [content API](https://github.com/Rhiyo/UnderRailWorks/blob/main/UnderRailWorks.md)). |
| `data/` | Laid over the game's `data` folder: a file the game reads from `data\<path>` is read from the mod's `data\<path>` when it has one ([Modding guide](ModdingGuide.md)). |
| `i18n/<language>.json` | The mod's own text in each language (`T("key")` in code). |
| `i18n/<mod id>/<language>.json` | Another mod's text in that language: a translation-only mod needs nothing else (its keys win over the translated mod's own; `Translations.AddFor` does the same from code). |
| `icon.png` | Shown on the Mods screen. |
| `patchers/*.dll` | Preloader patchers (mod.json `patcher`) and the libraries they use. Never loaded as the mod's code: only while the patched game is built, before the game starts. |
| `settings.ini` | Written by Works from the mod's `ModConfig` (the player's settings). Don't ship one: Works writes the defaults on first start, and a shipped one would overwrite the player's settings on every update. |

## Entry and patcher mods need a restart

A mod with an `entry` or a `patcher` starts only with the game (`ModInfo.NeedsRestart`): an entry has no Unload, and
a patcher's changes are in the game's code. Switching one on or off on the Mods screen (or with `ModLoader.SwitchOn` /
`SwitchOff`) writes `Mods/mods.ini` and takes effect at the next start; the Mods screen says so. `works.reload`
refuses a mod with an `entry`. A mod with a `patcher` and a `WorksMod` class can still reload its own code; the
patcher runs again only at the next start.

## Preloader patchers

As BepInEx's preloader patchers: code that changes the game's code itself, with
[Mono.Cecil](https://github.com/jbevain/cecil), before the game loads. Use one only for what Harmony can't do at run
time (adding a field to a game type that must exist before the type loads, changing a constant the JIT has already
inlined, a new type the game's own code refers to). Everything else is a Harmony patch, or better, Works' API.

```json
{ "id": "MyPatch", "version": "1.0.0", "works": "0.9", "patcher": "MyPatch.Patcher" }
```

```csharp
// Mods/MyPatch/patchers/MyPatch.Patcher.dll, built against Works' Mono.Cecil.dll (0.11; it is in the game folder)
using Mono.Cecil;
namespace MyPatch
{
    public static class Patcher
    {
        public static void Patch(ModuleDefinition game)     // or Patch(AssemblyDefinition game)
        {
            // find the code by what it does (a string it uses, a call it makes), not by its scrambled name
        }
    }
}
```

How it runs:

- Works builds the patched game (`UnderRailWorks.cache\UnderRail.Game.exe`) when the game starts, after Works' own
  patches, and then runs each switched-on mod's patcher, in load order (`requires`, `optional`, `sortAfter` /
  `sortBefore` and the player's order among the mods with patchers). The game module it gets is Works' 64-bit one: XNA
  types are FNA's, and Works' hooks are already in.
- **Only "switched on" is checked before a patcher runs:** `requires`, `incompatible`, `works`, `game` and
  `expansions` are read later, when Works loads the mods. A patcher runs even when its mod then doesn't load for one of
  them (a missing requirement, another Works or game version), so it must not assume they hold: check what it needs in
  the game module itself, and change nothing when it isn't there.
- The patched game is rebuilt only when something changed: each patcher DLL's contents, a patcher switched on or off,
  the game or Works. Rebuilding takes a second or two.
- **A patcher that throws is left out:** the game is patched again from the original without it (nothing it changed
  stays), the mod isn't loaded (the Mods screen says "its patcher failed: ..."), and the game starts. So a patcher may
  run more than once in one start, each time on a fresh copy of the game: don't keep state between calls.
- `UnderRailLauncher.log` (game folder) says which patchers ran, failed or moved tokens; `UnderRailWorks.log` too.
- The patcher DLL is loaded into the launcher before the game exists: it must use only Mono.Cecil and .NET, never the
  game's or Works' types (`UnderRailWorks.dll` isn't loaded yet). Put it in `patchers/`, not next to the mod's own DLLs.

**The rules (break them and players lose saves or other mods):**

1. **Saves must stay loadable by the stock game.** Players uninstall Works, Steam restores files, and saves are shared
   between installs. Never add, remove or rename fields of a game type that is saved (anything `[Serializable]` or
   with `GetObjectData`), and never change what such a type writes. Keep new state in new types of your own and in
   your mod's own save data (`WorksMod.SaveData`). Check a save made with your patcher in the stock game.
2. **Keep the game's stock metadata tokens.** Works writes the patched game with every type, field and method at the
   same metadata token as in the stock `underrail.exe`, so mods made for the stock game that recognise the game by
   `MethodBase.MetadataToken` keep working. Adding or removing members in the game's own types (or reordering them)
   moves the tokens of everything after them: put new methods and fields in **new types** (`game.Types.Add(...)`),
   and change existing method bodies in place. Works checks this after each patcher and logs a warning naming the
   one that moved tokens.
3. **Find code by what it does,** not by its scrambled name: names change with every game build. Check that you found
   exactly what you expect and throw otherwise; Works then leaves your patcher out instead of starting a half-patched
   game.
