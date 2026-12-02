# Vortex extension (untested)

Vortex support for UnderRail with UnderRailWorks, for Windows players (Vortex runs on Windows only). Written to
Vortex's game-extension API (https://nexus-mods.github.io/vortex-api/2022/04/03/Creating-a-game-extension.html) but
**not run in Vortex yet**: no Vortex or Node on the machine it was written on.

- Finds UnderRail (Steam app 250520; GOG not yet: its store id isn't known here).
- An archive with `UnderRailWorks/UnderRailWorks.dll` (the Works release) goes to the game folder as laid out: the
  three start files beside `underrail.exe` and the `UnderRailWorks` folder. Nothing to run afterwards (the
  **UnderRailWorks patcher** tool only switches installs older than the start files).
- An archive with a `mod.json` (a Works mod) goes to `<game>\Mods\<id>\`, the folder that holds `mod.json`, named by
  its id.
- Game id `underrailexpedition`, UnderRail's Nexus section.

To publish:
1. Add a `gameart.jpg`: the game's art isn't ours to ship, so use one you may.
2. Zip `index.js`, `info.json` and `gameart.jpg`.
3. Upload it to Nexus as a Vortex extension (Vortex's own site, under Extensions), or open a pull request to
   https://github.com/Nexus-Mods/vortex-games.

Test first in Vortex on Windows:
- installing the Works release;
- installing a mod zip (one from this repo's releases);
- the patcher tool;
- enabling, disabling and uninstalling a mod.
