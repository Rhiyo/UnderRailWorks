The first release of UnderRailWorks: an engine upgrade and mod framework for UnderRail.

**The engine.** The game runs 64-bit on .NET 10 (bundled) with FNA instead of 32-bit .NET Framework and XNA. On top:
any resolution your monitor supports, zoom that looks the same on every screen, a whole-interface scale and insets for
wide screens, menu backgrounds shown whole, save screenshots fixed above 2048 pixels, an optional frame-rate uncap,
DPI awareness on Windows and the window icon under Proton. All switchable in **Options -> Works**.

**The mod framework.** Mods are folders in the game's `Mods` folder: a `mod.json` (naming the mod's id and the lowest
Works version it needs) and a DLL, a JSON content pack, or both. A **Mods** screen on the main menu shows them with
their logos, switches them, orders them and shows their errors; each mod's settings are in Options -> Works (kept in
`UnderRailWorks\config`). Mods can replace or add the game's data files without touching the game folder (new zones
too: they join the world map), add buttons to the main menu and the Escape menu, and get one API with
readable names for the game's scrambled ones (characters, items, combat, quests, dialogs, stores, crafting, the
interface, drawing, saves, equipment slots of their own...). A mod is checked against what it uses before it loads,
so one that doesn't fit is refused by name instead of crashing the game. Mod managers can keep profiles outside the
game folder (`--mods-path`, `--works-root`). BepInEx 6 plugins and launcher mods (like the Cheat Menu's) made for the
stock game run unchanged, on a built-in BepInEx stand-in.

**Safe to try.** Works never changes the game's own files: it is three start files beside `underrail.exe` and an
`UnderRailWorks` folder, and deleting them leaves the original game. Saves and
settings stay loadable by the unmodded game (checked before every release; a save made inside a zone a mod adds needs
that mod). After a game update Works can't patch yet, the unmodded game starts, with a message saying so.

Built for Windows and Linux (Proton). Tested under Proton on Linux and with Microsoft's .NET inside Wine; not yet run
on real Windows, the GOG version or a Steam Deck: reports welcome. The mod API is experimental: names may still change between releases (each change is in CHANGELOG.md), Works
names the mod that needs an update, and saves are safe.

Behaviour changes: none (first release).
