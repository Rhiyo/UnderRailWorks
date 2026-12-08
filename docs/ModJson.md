# mod.json and the mod folder

A mod is a folder in the game's `Mods` folder (or in the folder a mod manager passes with `--mods-path`) holding a
`mod.json` (and, for a code mod, its DLL). Works reads its `mod.json` when the game starts. Every mod needs one, with at
least `id` and `works`: a folder with only a DLL, or a `mod.json` without either key, isn't loaded, and the Mods screen
says why. Anything else in `Mods` isn't a mod, and the Mods screen says what to do with it: a zip not extracted, a DLL
straight in `Mods`, a folder whose mod is one folder further down (a zip extracted with its own folder). Works' own
`Mods/profiles` folder and empty folders are left alone. Keys are read ignoring case. A key Works doesn't know is
logged as most likely a typo ("require" for "requires") and ignored. Each value must have the type shown below: text
in quotes (`"version": "1.2"`, not `1.2`: a number would read `1.10` as `1.1`), lists in `[ ]`, `startsOff` `true` or
`false`; a value of another type is an error naming the key, and the mod isn't loaded. `works` is checked first: a mod
made for a later Works says which Works it needs even when its mod.json uses something this Works can't read.

```json
{
  "id": "BountyHunter",
  "name": "Bounty Hunter",
  "version": "1.2.0",
  "author": "you",
  "description": "Bounties on named hostiles, paid at any merchant.",
  "works": "0.0.1",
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
  "license": "MIT",
  "icon": "art/logo.png"
}
```

## Keys

| Key | What it does |
|---|---|
| `id` | **Required.** The mod's id: other mods name it by this, and its settings, save data, the names it writes into saves and log lines use it. There is no fallback to the folder's name (a mod manager installs to `Team-Name`, a GitHub zip extracts to `Name-main`: the same mod would get another id, and lose its saved data, per install method). 1 to 64 ASCII letters, digits, `_` and `-`, starting with a letter or digit; no `.` (names a mod writes into saves are `<id>.<name>`, so a dot would make them ambiguous), and not a Windows device name (`CON`, `PRN`, `AUX`, `NUL`, `COM1`-`COM9`, `LPT1`-`LPT9`). Compared ignoring case everywhere, and written lower-case into the names it puts in saves (`mymod.met_bob`), so changing only its case changes nothing. Keep it the same once released. With the SDK, the mod's folder and zip are named after it. Works keeps `Works`, `profiles`, `tokens`, `game`, `underrail`, `bepinex`, `harmony`, `steam`, `gog`, `galaxy`, `fna`, `player`, `all`, `none` and anything starting with `UnderRailWorks` for itself. A mod whose id breaks these rules isn't loaded, and the Mods screen says why. The mod's Harmony id is `mod.<id>`. |
| `name` | The name shown on the Mods screen. Without it, the id. |
| `version` | Its version, like `1.2.0` (`1.2.0-beta`: a version with a `-` suffix is lower than the same numbers without one, as in SemVer; `+...` is ignored). Without it, the version of the mod's DLL. Other mods' `requires` compare against it, and update checks use it. |
| `author`, `description` | Shown on the Mods screen. |
| `works` | **Required.** The lowest UnderRailWorks version the mod needs, like `0.0.1`; missing or not a version, the mod isn't loaded. It is also the version of every format the mod uses (content packs among them). Enforced: on an older Works the mod isn't loaded, and the Mods screen says which version it needs. A dev build counts as older than the release it leads to (`0.0.2-dev.14` satisfies `0.0.1`, not `0.0.2`); `"0.0.2-dev"` asks for any build on the way to 0.0.2 (write that to run on dev builds before a release, and `"0.0.2"` after it). Then every Works member the mod uses must exist ([Versions & API stability](Versioning.md)). |
| `game` | The game version it was made for, like `1.3.1.2`. Shown, not enforced. |
| `requires` | Mods that must be installed, switched on and loadable, each `"Id"`, `"Id >= 1.2"` or `"Id@1.2"` (both: at least 1.2; `@` never means exactly that version). An entry in any other form is an error and the mod isn't loaded: `"Id < 2.0"`, and ranges (`"Id >= 1.2 < 2"`, `"Id >= 1.2, < 2.0"`): there is one lowest version, no upper bound. They load first. A missing one keeps this mod from loading, and the Mods screen says why. |
| `optional` | Mods loaded before this one when they are there (same syntax). Not needed. |
| `sortAfter`, `sortBefore` | Ids of mods this one loads after / before when they are there. Load order only. |
| `incompatible` | While one of these (at least that version, same syntax) is switched on and loadable, this mod isn't loaded. |
| `expansions` | The game's expansions it needs: `"Expedition"` and `"Heavy Duty"` (or their ids, `xpbl` and `xphw`). |
| `multiplayer` | `"both"` (the default): everyone in a multiplayer game needs it, the same version. `"client"`: it only changes this player's own screen (a minimap, the HUD's layout), so the others needn't have it. |
| `startsOff` | `true`: switched off until the player switches it on (gameplay rules, difficulty changes). |
| `updateKeys` | Where it's published, for update checks: `"GitHub:owner/repo"` (releases tagged `v1.2.0`), `"GitHub:owner/repo@YourMod"` (several mods in one repo: tags `YourMod-v1.2.0`), `"Nexus:123"`. A key in any other form is logged and not checked. See the [Modding guide](ModdingGuide.md). |
| `homepage`, `issues`, `license` | Shown on the Mods screen: its page, where to report problems, its licence. |
| `icon` | The mod's logo, a PNG in its folder (a path relative to it, `/` or `\`), in place of `icon.png`. Not needed when the logo is `icon.png` ([The folder](#the-folder)). A path outside the mod's folder, or a file that isn't there, is logged and `icon.png` is used if there is one. |
| `entry` | `"Namespace.Type.Method"`: how a mod without a `WorksMod` class starts (a plain Harmony mod, a port of a stock-game mod). A public static method in one of the mod's DLLs, taking nothing, one `HarmonyLib.Harmony` (the mod's own, id `mod.<id>`), one `string` (`"UnderRailWorks"`) or one `UnderRailWorks.WorksMod`: the mod's handle (its `Info`, `Log`, `Settings`), to pass to Works' API that takes a mod (`EscapeMenu.AddModAction(mod, ...)`, settings pages, keybinds); what it registers is the mod's, as for a `WorksMod` class. A DLL that serves both the stock game and Works can stay one DLL: only the `WorksMod`-taking method refers to Works, and the stock game's path never calls it. Works calls it once, at the start, in load order; if it throws, the mod is marked failed with the reason. With `entry`, Works looks for no `WorksMod` class or `OnLoad`. Such a mod has no Unload: it can't be reloaded while the game runs, and switching it on or off takes effect at the next start ([below](#entry-and-patcher-mods-need-a-restart)). |
| `patcher` | `"Namespace.Type"` (it runs only when the mod's `"works"` is this Works or older): a **preloader patcher**, a class in a DLL in the mod's `patchers/` folder whose `public static void Patch(Mono.Cecil.ModuleDefinition game)` rewrites the game's code before the game loads. Read [Preloader patchers](#preloader-patchers) first: its rules keep saves loadable. |

## The folder

| | |
|---|---|
| `mod.json` | The manifest above. A content pack is a mod with only this and `content/`. |
| `*.dll` | The mod's code. Every .NET DLL in the folder is loaded (the mod's own libraries too), then the entry point is looked for: one public class deriving from `WorksMod` (or, minimal, a public class with `static void OnLoad(HarmonyLib.Harmony harmony)` or `static void OnLoad(HarmonyLib.Harmony harmony, Action<string> log)`, where `log` writes a line to Works' log as `mods: <id>: ...`, or the method mod.json's `entry` names), first in the DLL named after the id or the folder (when it has one there, the other DLLs aren't searched). Native (non-.NET) DLLs the mod's `DllImport`s use may sit here too, or in `x64/` or `native/`: they're not loaded as code, and Works finds them for the mod (64-bit builds only). Don't put `0Harmony.dll`, `FNA.dll` or `UnderRailWorks.dll` in it: Works brings those. Without a `version`, the DLL named after the id (or the folder) gives it. |
| `lib/*.dll` | Libraries the mod uses, loaded when its code first asks for them. Checked against this Works like the mod's own DLLs. |
| `content/*.json` | A content pack: items, recipes, dialogs, quests, placements, triggers, stores, loot ([Content packs](ContentPacks.md) has the format). |
| `data/` | Laid over the game's `data` folder: a file the game reads from `data\<path>` is read from the mod's `data\<path>` when it has one ([Modding guide](ModdingGuide.md)). |
| `i18n/<language>.json` | The mod's own text in each language (`T("key")` in code). |
| `i18n/<mod id>/<language>.json` | Another mod's text in that language: a translation-only mod needs nothing else (its keys win over the translated mod's own; `Translations.AddFor` does the same from code). |
| `icon.png` | The mod's logo, shown on the mod's card on the Mods screen (scaled to the card; any interface size). A 256x256 PNG, as Thunderstore needs for a package's icon, so one picture serves both. mod.json `icon` names another file instead. Without one, the card shows the UnderRailWorks logo. A file that isn't a PNG, is over 4 MB or over 2048 pixels on a side, or doesn't decode shows the UnderRailWorks logo too, with one warning in the log. `ModInfo.Icon` gives the file. |
| `patchers/*.dll` | Preloader patchers (mod.json `patcher`) and the libraries they use. Never loaded as the mod's code: only while the patched game is built, before the game starts. |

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
{ "id": "MyPatch", "version": "1.0.0", "works": "0.0.1", "patcher": "MyPatch.Patcher" }
```

```csharp
// Mods/MyPatch/patchers/MyPatch.Patcher.dll, built against Works' Mono.Cecil.dll (0.11; in the game's UnderRailWorks folder)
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
- `UnderRailLauncher.log` (in Works' `UnderRailWorks` folder) says which patchers ran, failed or moved tokens; `UnderRailWorks.log` too.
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
