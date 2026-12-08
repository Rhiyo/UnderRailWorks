# UnderRailWorks for modders

UnderRailWorks is an engine upgrade and mod framework for [UnderRail](https://store.steampowered.com/app/250520/UnderRail/)
(Styg). It runs the game 64-bit on .NET 10 and FNA, and loads mods: .NET DLLs (or content packs with no code) in the
game's `Mods` folder, switched on and off from the main menu's **Mods** screen, with their settings in
**Options -> Works**.

Mods use Works' API (namespace `UnderRailWorks`): events, readable wrappers for the game's code (which is obfuscated:
its classes have scrambled names like `c5x` that change with every game update), settings, the game's own popups and
windows, drawing in the world, content (items, dialogs, quests, characters and objects placed in the world), and saves
that stay loadable by the stock game. Dependencies and load order work like tModLoader's. The API is **experimental**: names
may still change between releases (each change is in the changelog), Works tells the player which mod needs an update,
and saves are safe. See [Versions & API stability](Versioning.md).

!!! note "This site follows the development version"
    It is rebuilt from `main`, so it may list members your installed Works doesn't have yet. Your Works' own
    reference is `UnderRailWorks.xml` beside its DLL (your IDE reads it); CHANGELOG.md's "Unreleased" section lists
    what is newer than the last release.

## Install it to make mods

Install Works as a player does ([Install](https://github.com/Rhiyo/UnderRailWorks#install)): copy the release's
`UnderRailWorks` folder and its three start files (`underrail.exe.config`, `UnderRailWorks.Start.dll`, `mscoree.dll`)
into the game folder, beside `underrail.exe`, and start the game as usual. The main menu then has a **Mods** button.
For a mod to work on, you also need the .NET 10 SDK; Works' folder brings the rest (the mod template, the build rules,
`UnderRailWorks.dll` with its documentation file).

Where things are, in the game folder:

| What | Where |
|---|---|
| mods | `Mods\<mod>\` (each a folder with its `mod.json`) |
| Works' log | `UnderRailWorks\UnderRailWorks.log` (the run before: `UnderRailWorks.old.log`; the launcher's: `UnderRailLauncher.log`) |
| Works' settings | `UnderRailWorks\config\UnderRailWorks.ini` (`Log=debug`, `HotReload=1`, `LogConsole=1`...) |
| a mod's settings | `UnderRailWorks\config\<mod id>.ini`, and in game under **Options -> Works** |
| the mod template | `UnderRailWorks\sdk\template` |

A mod manager's profile has its own `Mods` and `UnderRailWorks` folders in place of the game folder's.

## Start here

[Your first mod](FirstMod.md) walks you from nothing to a mod that loads in the game: the .NET 10 SDK, the template
that ships in Works' folder (`UnderRailWorks\sdk\template`), building, the log, hot reload, packaging and
publishing. No code? [Content packs](ContentPacks.md).

Then read, in this order:

- [Modding guide](ModdingGuide.md): the rules every mod keeps, what to do when Works lacks something, and making an
  API mod that other mods build on.
- [Game fundamentals](GameFundamentals.md): zones, areas, tiles, blueprints and item paths, and the order a mod sees
  things happen in.
- [mod.json](ModJson.md): every key of a mod's manifest, and what goes in its folder.
- [Content packs](ContentPacks.md): mods as data (items, recipes, dialogs, quests, placements, triggers...).
- [Cookbook](Cookbook.md): an example per API area, compiled on every build.
- [Console commands](Console.md): Works' commands in the game's console (reloading a mod, its settings, patches...).
- [Drawing](Drawing.md): how a frame is drawn, lighting and effects, and how mods share the world's drawing.
- [Interface rules](UI.md): anything the player sees must work at every resolution and interface size.
- [Your mod in multiplayer](Multiplayer.md) (experimental) and [Versions & API stability](Versioning.md).
- [API reference](api/index.md): every public type and member, generated from the code's comments.

Example mods, one or more per API area (Minimap, Quest Tracker, House Pets, Hunger...), are in
[`examples/`](https://github.com/Rhiyo/UnderRailWorks/tree/main/examples); the released ones (Wall Vision, HUD Layout,
Movable Windows) in [`mods/`](https://github.com/Rhiyo/UnderRailWorks/tree/main/mods).
