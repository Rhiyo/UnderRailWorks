The first release of UnderRailWorks: an engine upgrade and mod framework for UnderRail.

**The engine.** The game runs 64-bit on .NET 10 (bundled) with FNA instead of 32-bit .NET Framework and XNA. On top:
any resolution your monitor supports, zoom that looks the same on every screen, a whole-interface scale and insets for
wide screens, menu backgrounds shown whole, save screenshots fixed above 2048 pixels, an optional frame-rate uncap,
DPI awareness on Windows and the window icon under Proton. All switchable in **Options -> Works**.

**The mod framework.** Mods are folders in the game's `Mods` folder: a `mod.json` and a DLL, a JSON content pack, or
both. A **Mods** screen on the main menu switches them, orders them and shows their errors; each mod's settings are in
Options -> Works. Mods can replace or add the game's data files without touching the game folder (new zones too: they join the
world map), add buttons to the Escape menu, and get one API with
readable names for the game's scrambled ones (characters, items, combat, quests, dialogs, stores, crafting, the
interface, drawing, saves, equipment slots of their own...). A mod is checked against what it uses before it loads,
so one that doesn't fit is refused by name instead of crashing the game. Mod managers can keep profiles outside the
game folder (`--mods-path`, `--works-root`).

**Safe to try.** Saves and settings stay loadable by the unmodded game (checked before every release), and
`--uninstall` puts the original game back.

Tested mainly on Linux (Steam / Proton). Windows and the GOG version haven't been tried on real systems yet: reports
welcome. The API is a preview (0.9): it may still change before 1.0.

Behaviour changes: none (first release).
