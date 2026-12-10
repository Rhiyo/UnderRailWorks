<p align="center"><img src="https://raw.githubusercontent.com/Rhiyo/UnderRailWorks/main/assets/logo/social-preview.png" alt="UnderRailWorks: mod framework and engine fixes for UnderRail"></p>

<p align="center">
<a href="https://github.com/Rhiyo/UnderRailWorks/releases/latest"><img src="https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2FRhiyo%2FUnderRailWorks%2Fbadges%2Fvirustotal-release.json" alt="VirusTotal scan of the latest release"></a>
<a href="https://github.com/Rhiyo/UnderRailWorks/releases"><img src="https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2FRhiyo%2FUnderRailWorks%2Fbadges%2Fvirustotal-dev.json" alt="VirusTotal scan of the latest dev build"></a>
</p>

UnderRailWorks is a mod loader and engine upgrade for [UnderRail](https://store.steampowered.com/app/250520/UnderRail/).
It runs the game as a modern 64-bit program, fixes how it looks on today's screens, and lets you install, switch and
configure mods from the main menu.

> **Early release.** Works is new and its mod API may still change between versions. Built for Windows and Linux
> (Proton); tested under Proton on Linux and with Microsoft's .NET inside Wine, **not yet on real Windows, the GOG
> version or a Steam Deck**. Reports are very welcome: see
> [Testing on Windows](https://rhiyo.github.io/UnderRailWorks/TestingWindows/).

## Features

- **Any resolution** your monitor supports, including ultrawide, 4K and 8K.
- **Zoom and interface scale** that look right on big screens, and insets to keep the HUD centred on ultrawide.
- **64-bit on .NET 10**, bundled: nothing else to install.
- **A mod loader:** drop mods into the `Mods` folder; a Mods screen on the main menu switches them on and off, sets
  their order and shows what's wrong. Each mod's settings are in Options -> Works.
- **Mods that survive game updates:** UnderRail's code names are scrambled and change with every patch. Works maps
  them to stable, readable names and gives mods an API on top, so after a game patch only Works needs an update, not
  every mod.
- **Safe:** your game files are never changed, and saves stay loadable without Works.

## Requirements

- UnderRail 1.3.1 (Steam or GOG), on Windows 10/11 (64-bit) or Linux. Not yet run on real Windows, GOG or a Steam
  Deck (see above).

## Install

1. Close the game and download `UnderRailWorks-X.Y.Z.zip` from the
   [latest release](https://github.com/Rhiyo/UnderRailWorks/releases/latest).
2. Open the game folder. Steam: right-click UnderRail -> Manage -> Browse local files. GOG Galaxy: the game's settings
   -> Manage installation -> Show folder.
3. Extract the zip, open the `UnderRailWorks-X.Y.Z` folder inside it and copy its contents into the game folder, next to `underrail.exe`: the `UnderRailWorks` folder and
   the three files `underrail.exe.config`, `UnderRailWorks.Start.dll` and `mscoree.dll`.
4. Start the game as usual. The main menu now has a **Mods** button.

## Mods

### Installing a mod

1. Extract the mod's zip into the game's `Mods` folder, so you get `Mods/<Mod name>/` (Works creates `Mods` on its
   first start).
2. Start the game, open **Mods** on the main menu and make sure the mod is switched on.
3. Its settings, if it has any, are in **Options -> Works**.

### Mods from the Works developer

These mods are made alongside Works and published as their own downloads on this repository's
[Releases](https://github.com/Rhiyo/UnderRailWorks/releases) page and on
[Thunderstore](https://thunderstore.io/c/underrail/):

| Mod | What it does | Thunderstore |
|---|---|---|
| **Wall Vision** | See and select characters hidden behind walls and scenery. | [Wall Vision](https://thunderstore.io/c/underrail/p/Rhiyo/Wall_Vision/) |
| **HUD Layout** | Move the HUD's parts where you want them. | [HUD Layout](https://thunderstore.io/c/underrail/p/Rhiyo/HUD_Layout/) |
| **Movable Windows** | Drag the game's windows (inventory, notes, map...) by their title bar. | [Movable Windows](https://thunderstore.io/c/underrail/p/Rhiyo/Movable_Windows/) |

Works itself is on Thunderstore too: [UnderRailWorks](https://thunderstore.io/c/underrail/p/Rhiyo/UnderRailWorks/)
(use Manual Download there: no mod manager supports UnderRail yet).

## Updating

- **Works:** copy the new release over the old one. Your settings in `UnderRailWorks\config\` are kept.
- **Mods:** replace the mod's folder; its settings are kept.
- **After a game update:** nothing to do. If Works doesn't support the new game version yet, it tells you and starts
  the unmodded game until Works is updated. Saves you overwrite meanwhile lose their mods' data (see
  [Versions](https://rhiyo.github.io/UnderRailWorks/Versioning/#game-updates)).

## Uninstall

Delete the three start files and the `UnderRailWorks` folder (and `Mods` if you like). To play without Works for a
while, just move the three start files out of the game folder (`underrail.exe.config` first).

Your saves stay loadable without Works. The one exception: a save made inside a new area a mod adds needs that mod.

## Help

See [Troubleshooting](https://rhiyo.github.io/UnderRailWorks/Troubleshooting/), or [open an issue](https://github.com/Rhiyo/UnderRailWorks/issues)
with `UnderRailWorks\UnderRailWorks.log` attached.

## FAQ

**Does Works go online?** Only to check GitHub (and Nexus Mods, for mods that use it) for updates, at most twice a
day. Nothing about you or your game is sent. Turn it off with `UpdateChecks=0` in
`UnderRailWorks\config\UnderRailWorks.ini`.

**Do BepInEx mods work?** Yes: Works is its own loader, but it runs BepInEx 6 plugins made for the normal game
unchanged (and launcher mods built like the Cheat Menu's). Install them as their page says and start the game as usual
([details](https://rhiyo.github.io/UnderRailWorks/BepInEx/)).

**Will a Works update break my mods?** The API is still experimental, so a mod may occasionally need an update. Works
then names that mod on the Mods screen instead of crashing, and your saves are safe.

## Making mods

Guides, a first-mod walkthrough and the API reference: **https://rhiyo.github.io/UnderRailWorks/**. Building Works
itself: [CONTRIBUTING.md](https://github.com/Rhiyo/UnderRailWorks/blob/main/CONTRIBUTING.md).

## Licence

MIT ([LICENSE](https://github.com/Rhiyo/UnderRailWorks/blob/main/LICENSE)), except Works' BepInEx stand-in (`src/BepInEx`, the `bepinex` folder of a release), which is
adapted from BepInEx and licensed under the LGPL-2.1 ([src/BepInEx/LICENSE](https://github.com/Rhiyo/UnderRailWorks/blob/main/src/BepInEx/LICENSE)). Third-party notices are in the release's `THIRD-PARTY-NOTICES.txt`. UnderRail is made by
Stygian Software; this project is not affiliated with them.
