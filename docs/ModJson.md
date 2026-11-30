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

## The folder

| | |
|---|---|
| `mod.json` | The manifest above. A content pack is a mod with only this and `content/`. |
| `*.dll` | The mod's code. Every DLL in the folder is loaded (the mod's own libraries too), then checked for the entry point: one public class deriving from `WorksMod` (or, minimal, a public class with `static void OnLoad(HarmonyLib.Harmony harmony)`). Don't put `0Harmony.dll`, `FNA.dll` or `UnderRailWorks.dll` in it: Works brings those. Without a `version`, the DLL named after the id (or the folder) gives it. |
| `content/*.json` | A content pack: items, recipes, dialogs, quests, placements, triggers, stores, loot ([Cookbook](Cookbook.md) and the [content API](https://github.com/Rhiyo/UnderRailWorks/blob/main/UnderRailWorks.md)). |
| `data/` | Laid over the game's `data` folder: a file the game reads from `data\<path>` is read from the mod's `data\<path>` when it has one ([Modding guide](ModdingGuide.md)). |
| `i18n/<language>.json` | The mod's own text in each language (`T("key")` in code). |
| `i18n/<mod id>/<language>.json` | Another mod's text in that language: a translation-only mod needs nothing else (its keys win over the translated mod's own; `Translations.AddFor` does the same from code). |
| `icon.png` | Shown on the Mods screen. |
| `settings.ini` | Written by Works from the mod's `ModConfig` (the player's settings). Don't ship one: Works writes the defaults on first start, and a shipped one would overwrite the player's settings on every update. |
