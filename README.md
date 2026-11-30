# UnderRailWorks

An engine upgrade and mod framework for [UnderRail](https://store.steampowered.com/app/250520/UnderRail/) (Styg).

- **The game, modernised:** 64-bit, any resolution your monitor has, zoom and interface scale that work on big screens.
- **Mods that survive game updates:** one install, then mods are folders you drop in, switch on and off from the main
  menu, and configure in Options. They use Works' API instead of the game's scrambled names, so a game patch doesn't
  break them.
- **Three mods to start:** see characters behind walls, a movable HUD and movable windows.
- **Safe to try:** saves stay loadable by the unmodded game (checked before every release), and no game file is changed:
  removing three files gives you the plain game back.

> **Version 0.0.1, the first release.** Tested mainly on Linux (Steam / Proton). Windows, the Steam Deck and the GOG
> version haven't been tried on real systems yet: reports welcome.

**Needs:** UnderRail 1.3.1 (Steam or GOG; built against 1.3.1.2), on Windows, Linux or Steam Deck. Nothing else to
install: the .NET runtime comes with it.

## What it does

### The engine

- **64-bit on modern .NET.** The game runs as a 64-bit program on .NET 10 (bundled: nothing to install) with
  [FNA](https://fna-xna.github.io/) instead of the 32-bit .NET Framework and XNA it was built for. Music, Steam and
  saving go through Works' replacements for the 32-bit parts.
- **Your own game files, untouched.** Nothing of the game is shipped, and nothing of yours is changed: Works builds
  its patched copy of the game from your own `underrail.exe` into `UnderRailWorks.cache`, and starts it from small
  start files next to the game.

### Engine fixes

All switchable in game (**Options -> Works**) or in `UnderRailWorks.ini`; with a group off the game behaves as stock.

- **Any resolution:** the resolution list comes from what your monitor supports (ultrawide, 1440p, 4K, 8K, portrait),
  long lists scroll, and the resolution is kept in Works' own settings, so `config.dat` stays as the stock game wrote it.
- **Zoom that looks the same on every screen:** the world is shown at the size a 1080p screen would show it, with the
  game's own zoom numbers; wider zoom limits (further out than the game allowed) and a choice of starting zoom.
- **Interface scale:** the whole interface scaled up for big screens (crisp whole-number steps chosen automatically,
  or your own percentage).
- **Insets:** keep the HUD and menus in a centred area of a very wide screen while the world still fills it.
- **Menu backgrounds:** shown whole instead of cropped, if you like.
- **Save screenshots on big screens:** the game crops them to the top-left 2048 pixels; Works makes them show what a
  1080p screen would.
- **Frame rate:** no 60 FPS cap, or your own cap (off by default: not tested thoroughly yet).
- **High-DPI screens on Windows:** Windows' display scaling no longer stretches the game.
- **Window icon** under Proton (Wayland), where the window otherwise has none.

### The mod framework

- **Mods are folders** in the game's `Mods` folder: a `mod.json` and a .NET DLL, a JSON content pack, or both.
- **Replace or add the game's own files** without touching the game folder: a mod's `data` folder is laid over the
  game's (items, characters, dialogs, maps, textures, sounds...), and switching the mod off brings the originals back.
  New zones join the world map, so a mod can add places to travel to.
- **A Mods screen** on the main menu: switch mods on and off, set their order, see their errors. Code mods switch on and
  off without restarting the game (a mod's game files are fully in use after a restart).
- **Mod settings** in **Options -> Works**, one section per mod, kept in the mod's own `settings.ini`.
- **Dependencies and load order** as in [tModLoader](https://github.com/tModLoader/tModLoader): a mod can need or work
  with another, and Works sorts them and says what's missing.
- **One API with readable names** for the game's scrambled ones: characters, items, quests, dialogs, stores, combat,
  the interface, drawing, saves and more, all in the `UnderRailWorks` namespace. Works checks each mod against what it
  actually uses before loading it, so a mod that doesn't fit is refused by name instead of crashing the game.
- **Mods never touch the scrambled names.** The game's code names (`c58`, `dka`...) change with every game patch, so a
  mod written against them breaks on each update. Works keeps the mapping to them in one place, behind its API: after
  a game update only Works is updated, and mods built on its API keep working unchanged.
- **Mods' data in saves** without changing the save: a save made with mods still loads in the unmodded game.
- **More for mods:** equipment slots of their own, buttons in the Escape menu, keybinds in the game's Controls tab,
  console commands, and update checks (players see when a mod has a newer version).
- **Mod managers welcome:** Works reads `--mods-path` and `--works-root`, so a manager can keep profiles outside the
  game folder. Thunderstore support is in the works.
- **Harmony** ([pardeike/Harmony](https://github.com/pardeike/Harmony)) is bundled for mods that need something the
  API doesn't have yet.

## Mods

Works comes with **no mods installed**. Each mod is its own download on the
[Releases page](https://github.com/Rhiyo/UnderRailWorks/releases):

| Mod | What it does |
|---|---|
| **Wall Vision** | See and select characters behind walls and scenery: a keyhole, lines, dots, a fill or an outline where they're hidden, set per kind of character (you, hostiles, others). |
| **HUD Layout** | Drag the game's HUD parts and mods' panels where you want them; saved per HUD size. |
| **Movable Windows** | Drag the game's windows (inventory, notes, crafting, map...) by their title bar; a window you moved stays open when another opens beside it. |

**In development:** Co-op (2-4 players, a lobby from the main menu, everyone with their own character). It's in
[`mods/Coop`](mods/Coop) but not released yet.

More mods live in [`examples/`](examples) as code to learn from (a minimap, a quest tracker, difficulty and pacing
settings, a merchants' ledger, a respec NPC, an arena...). They aren't released and may not be finished.

## Install

1. Close the game. Extract `UnderRailWorks-X.Y.Z.zip` from the
   [Releases page](https://github.com/Rhiyo/UnderRailWorks/releases) and copy what's inside its folder into the
   UnderRail folder (Steam: right-click UnderRail -> Manage -> Browse local files).
2. Start the game from Steam as usual. The first start takes a few seconds longer (Works builds its patched copy of
   the game). The main menu has a **Mods** button, and **Options -> Works** shows Works' version.

The same on Windows, Linux and the Steam Deck: no launch options, nothing to run.

**Adding a mod:** extract its zip into the game's `Mods` folder (you get `Mods/<Mod name>/`), then switch it on from
the main menu's Mods button if it isn't. Updating a mod the same way keeps its settings.

**Updating Works:** extract the new release over the old one.

**After a game update:** nothing to do: Works builds its patched copy again from the updated game at the next start.
If the update changed the game in a way Works doesn't know yet, Works says so when you start the game, and how to play
without it until a Works update.

**Coming from UnderRailFixes 1.x, or an earlier Works that replaced `underrail.exe`:** run
`UnderRailWorks-Patcher.exe` (Windows) or `./underrailworks-patcher` (Linux) once after copying the files in: it puts
the original `underrail.exe` back. (Steam's "Verify integrity of game files" does the same.) Works takes over
UnderRailFixes' settings.

**Playing without Works, or uninstalling:** move `underrail.exe.config`, `UnderRailWorks.Start.dll` and `mscoree.dll`
out of the game folder (these three start Works; put them back to play with it again). To remove Works completely,
also delete `UnderRailWorks*`, `underrailworks-patcher`, `UnderRailLauncher*`, `FNA.dll`, `NVorbis.dll`,
`0Harmony.dll`, `System.Runtime.Serialization.Formatters.dll`, `UnderrailSteamHost.exe`, `Mono.Cecil.dll`,
`README.md`, `LICENSE.txt`, `THIRD-PARTY-NOTICES.txt`, `linux`, `x64`, `dotnet` and, if you don't want them any more,
`Mods` and `UnderRailWorks.ini`. Your saves are untouched and load in the unmodded game.

<details><summary>How Works starts (the Mod Installation Method)</summary>

Works installs the same way everywhere, by copying files: this is its Mod Installation Method. The game's own
`underrail.exe` is never changed. When Steam starts it, `underrail.exe.config` (Windows) or `mscoree.dll` (Linux /
Steam Deck, under Proton) starts Works' launcher instead, which runs the game 64-bit on .NET 10 (the runtime is in
`dotnet`). The launcher builds the patched game into `UnderRailWorks.cache` from your `underrail.exe` and keeps it up
to date: when Works or the game changes, it builds it again at the next start. Every place it changes is checked
first; on an unknown game version it stops before writing anything, and the game doesn't start with Works until Works
is updated.
</details>

## Questions

**Does it use BepInEx?** No. Works is its own loader, like SMAPI for Stardew Valley: BepInEx's .NET builds don't fit a
game Works has moved to 64-bit .NET 10. BepInEx plugins port over almost line for line
([Coming from BepInEx](docs/FromBepInEx.md)), and Works mods keep working after game updates where plugins break.

**Will it break my saves?** No. Saves made with Works (and its mods) load in the unmodded game; every release is
checked by loading the saves it writes in the stock game.

**What happens when UnderRail updates?** Nothing for you to do: Works rebuilds its patched copy from the updated game
at the next start. If the update moved code Works patches, Works says so when the game starts, and how to play without
it until Works is updated. Mods built on Works' API don't need updating.

**Can I go back?** Move the three start files out of the game folder (see Install above): the game is the plain game
again, and your saves load in it.

## Reporting a problem

1. **The log**: `UnderRailWorks.log` in the game folder (Steam: right-click UnderRail -> Manage -> Browse local files).
   Works writes it on every run, and keeps the run before as `UnderRailWorks.old.log`: send the one from the run where
   it happened (if you've started the game again since, that's the `.old.log`). It starts with the versions of Works,
   the game, Windows/Wine/Proton and every mod. If the problem was at startup, add `UnderRailLauncher.log` from the same
   folder. For more detail, set `Log=debug` in `UnderRailWorks.ini` (same folder) and play until it happens again.
2. In the game, open the console (the `` ` `` key) and type `works.health`: it lists the versions, any part of Works that
   didn't start, and mods with problems.
3. [Open an issue](https://github.com/Rhiyo/UnderRailWorks/issues) with the log and what you did. The Mods screen shows
   which mod had errors; problems in someone else's mod go to its author.

`LogConsole=1` in `UnderRailWorks.ini` shows the log as it's written: in a console window on Windows, and on the
standard error under Wine/Proton (the terminal you started the game from; from Steam, probably
`~/.local/share/Steam/logs/console-linux.txt`).

## For modders

The guides and the API reference are on the website, **https://rhiyo.github.io/UnderRailWorks/** (sources in
[`docs/`](docs)):

- [Modding guide](docs/ModdingGuide.md): setup, the rules, what to do when Works lacks something, making an API mod.
- [Coming from BepInEx](docs/FromBepInEx.md): a plugin mapped onto a Works mod, line for line.
- [Cookbook](docs/Cookbook.md): an example per API area, compiled on every build.
- [Drawing](docs/Drawing.md): how a frame of the world is drawn, lighting, effects, and how drawing mods combine.
- [Multiplayer](docs/Multiplayer.md), [Versions and API stability](docs/Versioning.md), [UI rules](UI.md).
- [API reference](docs/API.md): every public type and member, generated from the code.

The quickest start is `sdk/template`: copy it, rename `MyMod`, `dotnet build` (the mod is built and copied into the
game's `Mods` folder; `dotnet build -t:PackMod` makes a release zip). It needs the .NET SDK and Works installed in the
game.

A mod is a folder in `Mods` with a `mod.json` and a DLL whose main class derives from `WorksMod`:

```json
{ "id": "MyMod", "name": "My Mod", "version": "0.1.0", "author": "me", "works": "0.9",
  "description": "What it does.", "requires": ["WallVision@0.0.1"] }
```

```csharp
using UnderRailWorks;

public sealed class MyConfig : ModConfig            // settings: Works builds its section in Options -> Works and settings.ini
{
    [Header("Visuals")]
    [Label("Show the effect")] public bool ShowEffect = true;
    [Label("Strength"), Range(0, 100), Increment(5)] public int Strength = 75;
}

public sealed class MyMod : WorksMod
{
    public override void Load()
    {
        var config = GetConfig<MyConfig>();
        UiEvents.HudCreated.Add(this, hud => Ui.Add(hud, Ui.Button("Hello", () => Log.Info("clicked")), 20, 200));
        GameEvents.ZoneLoaded.Add(this, (zone, firstVisit) => { if (firstVisit) Notify.OverPlayer("Welcome to " + zone); });
    }
}
```

A character, a conversation and a quest (shortened from [`examples/TheStranger`](examples/TheStranger)):

```csharp
Quests.Add(this, "stranger_debt", "South Gate Station", "A stranger says I owe him 10 charons.", xp: 75);
Dialogs.Add(this, "stranger/talk", d =>
{
    d.Line("start", "You owe me 10 charons.")
        .Option("Here.", "paid", Condition.Code(() => World.Player.Inventory.Money >= 10),
                Outcome.Code(() => World.Player.Inventory.TakeMoney(10)), Outcome.CompleteQuest("stranger_debt"))
        .Option("Later.", Dialog.End, Outcome.StartQuest("stranger_debt"));
    d.Line("paid", "Pleasure.").Next(Dialog.End);
});
World.Place(new Placement { Id = "stranger", Zone = "LU-SouthGateStation-N", Area = "LU-SouthGateStation-N",
    X = 14, Y = 21, Blueprint = "creatures\\generichumans\\foundryworker", Name = "Stranger", Dialog = "stranger/talk" });
```

**The API is a preview (0.9).** A mod says which API version it was built for; until 1.0 a new version may still
change what mods use, and parts marked **[Preview]** may change in any release. Works checks each mod against what it
actually uses, so a mod keeps loading as long as everything it uses is still there. `UnderRailWorks.Internal` is
Works' own plumbing, not API.

## Building and releasing

Linux, with Mono (`mcs`, `mkbundle`), Mono.Cecil 0.11, the .NET 10 SDK (`DOTNET`, default `~/.dotnet10/dotnet`), a
Steam copy of UnderRail and any Proton. See `AGENTS.md` for the details.

- `./build.sh` builds Works into `dist/UnderRailWorks`, the released mods (`mods/`) into `dist/mods/<name>`, and the
  examples and test mods into `build/Mods`. `./build.sh install` also installs Works and the released mods into the
  Steam copy.
- `./release.sh X.Y.Z -F notes.md` releases Works (tests, packages, tags `vX.Y.Z`, publishes).
- `./release-mod.sh <Mod> [X.Y.Z] -F notes.md` releases one mod from `mods/<Mod>` (its own tests, tag
  `<Mod>-vX.Y.Z`, its own release). `DRY_RUN=1` builds the zip and shows the notes without publishing.

## Licence

MIT (`LICENSE`). Third-party notices for what the release bundles are in `src/Release` and in each release's
`THIRD-PARTY-NOTICES.txt`.
