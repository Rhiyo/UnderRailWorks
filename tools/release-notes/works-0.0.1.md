The first release of UnderRailWorks: UnderRail on 64-bit .NET 10 + FNA, with a mod framework.

- **Engine fixes:** any resolution, zoom that looks the same on every screen, interface scale and insets, frame-rate
  uncap, save screenshots above 2048 px. Switchable in Options -> Works.
- **Mods:** folders in the game's `Mods` folder (DLL and/or JSON content), a Mods screen on the main menu, one API with
  readable names. BepInEx 6 plugins and launcher mods made for the stock game run unchanged.
- **Safe to try:** the game's own files are never changed; delete the start files and the `UnderRailWorks` folder to go
  back. Saves stay loadable by the unmodded game.
- Tested under Proton on Linux; not yet on real Windows, GOG or a Steam Deck: reports welcome. The mod API is
  experimental (changes are listed in CHANGELOG.md).

Behaviour changes: none (first release).
