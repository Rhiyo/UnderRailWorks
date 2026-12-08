# Your first mod

From nothing to a mod that loads in the game, step by step, with what you should see after each step. It takes about
ten minutes. The steps were tried as written on Linux with the `dotnet` command line (the same steps are a test,
`tools/smoketest/sdk.sh`). **Windows and the IDEs haven't been tried yet**: the commands are the same, and where something
differs it's said below.

No code at all? A mod can also be only data: see [Content packs](ContentPacks.md).

## 1. What you need

- **UnderRail with UnderRailWorks installed.** Copy the release's files into the game folder
  ([Install](https://github.com/Rhiyo/UnderRailWorks#install)) and start the game once: the main menu has a
  **Mods** button.
- **The .NET 10 SDK** (not only the runtime): <https://dotnet.microsoft.com/download>. Check with `dotnet --version`
  (10.0 or newer).
- An editor. Any works, since the build is the `dotnet` command:
  - Visual Studio or Rider on Windows (a version that supports .NET 10);
  - Rider or VS Code with Microsoft's C# extension on Linux.

## 2. Get the template

Works ships a mod template in its own folder: **`<game folder>\UnderRailWorks\sdk\template`**. It holds:

| File | What it is |
|---|---|
| `MyMod.csproj` | the project: .NET 10, finds the game, and imports Works' build rules from the installed Works (`UnderRailWorks\sdk\UnderRailWorks.Mod.targets`: references Works, copies the mod into `Mods`, packs a zip), so your project holds no copy of them and always builds with the rules of the Works you have |
| `MyMod.cs` | the code: a setting, a key, a line in the log, a message, data kept with the save |
| `mod.json` | the mod's manifest: id, name, version, the Works it needs ([mod.json](ModJson.md)) |
| `i18n/english.json` | the mod's texts, translatable |
| `README.md` | the template's notes: replace it with your mod's page (it is copied into the mod and its zip) |

Copy the `template` folder somewhere outside the game folder (your projects folder) and rename it, and `MyMod`
inside it, to your mod's id. The id is permanent once you publish: settings, save data and other mods use it.
Use ASCII letters and digits (`BetterBandages`; `_` and `-` are allowed too, but no `.` or spaces), at most 64
characters, compared ignoring case ([mod.json](ModJson.md) has the rules). Rename `MyMod` in:

- the folder, `MyMod.cs`, `MyMod.csproj`;
- `<AssemblyName>` in the `.csproj`;
- the class names in the `.cs` file (`MyMod`, `MyModConfig`);
- `"id"` and `"name"` in `mod.json`.

The same template is on GitHub ([`sdk/template`](https://github.com/Rhiyo/UnderRailWorks/tree/main/sdk/template)),
but the copy in your Works folder matches the Works you have.

### The target framework

The template targets `net10.0`. Under Works the game runs on .NET 10, so a mod can use anything .NET 10 has (records,
spans, `System.Text.Json`...). Works' own DLL is built against .NET Framework 4 reference assemblies, which .NET 10
loads as they are: you don't need to match that. Don't target `net48` or `netstandard2.0` unless your mod must also
load somewhere else; .NET 10 is what runs it.

### mod.json and its "works" value

```json
{ "id": "MyMod", "name": "My Mod", "version": "1.0.0", "author": "me", "works": "0.0.1",
  "description": "What it does, in a sentence or two." }
```

- `"id"` and `"works"` are required: the build stops without either, and Works doesn't load a mod without them.
- `"version"` is your mod's version: Works shows it, update checks compare it, and the zip in step 7 is named after
  it. It's the only place to change it.
- `"works"` is the lowest Works version your mod needs. The template's says the Works it came with. An older Works
  refuses the mod by name (on the Mods screen) instead of crashing. A **dev build** of Works (`0.0.2-dev.14`) counts
  as older than the release it leads to, so a mod written against one says `"0.0.2-dev"`. More in
  [Versions & API stability](Versioning.md).

## 3. Tell the build where the game is

The build needs the game folder (the one with `underrail.exe`) for Works' build rules and DLLs and to copy your mod
in. It tries the usual places by itself: Steam's default library on Windows and Linux, Flatpak Steam, and GOG's default
folders. Anywhere else (a second Steam library, an SD card, another drive), set `UnderRailPath` once, in one of these
ways:

- a file `Directory.Build.props` in your projects folder (or the mod's folder), used by every mod under it:
  ```xml
  <Project>
    <PropertyGroup>
      <UnderRailPath>D:\SteamLibrary\steamapps\common\Underrail</UnderRailPath>
    </PropertyGroup>
  </Project>
  ```
- an environment variable: `UnderRailPath=/mnt/games/SteamLibrary/steamapps/common/Underrail`;
- on the command line: `dotnet build -p:UnderRailPath=...`.

On Linux under Proton this is the Linux path of the game folder: the build runs natively, not in Wine.

**Works in a mod manager's profile?** Also set `UnderRailWorksPath` to the profile's `UnderRailWorks` folder. The
build still copies the mod into the game folder's `Mods`: build with `-p:ModFolder=<profile>/mods/MyMod`, or copy the
folder over yourself. Simpler while developing: Works installed in the game folder (step 1).

## 4. Build

In the mod's folder:

```
dotnet build
```

or **Build** in your IDE (open the `.csproj`). You should see, at the end:

```
MyMod -> <game folder>/Mods/MyMod
Build succeeded.
```

The build copies into `Mods/MyMod` your DLL and its `.pdb`, and every other file in the folder: `mod.json`, `i18n/`,
pictures, sounds, `content/`, `data/`... Left out: source (`*.cs`), project files, `bin/`, `obj/`, hidden folders,
`NOTES.md`, `TODO.md`. A build error naming `UnderRailPath` means step 3.

Your IDE shows each Works member's description on hover and in completion: it reads `UnderRailWorks.xml` beside
`UnderRailWorks.dll` in Works' folder. The same text is in the [API reference](api/index.md).

## 5. See it in the game

Start the game as usual (from Steam). On the main menu, **Mods** lists My Mod, switched on. Its settings are in
**Options -> Works**, under its name (from `MyModConfig`). Its key is in **Options -> Controls** ("Say hello"),
unbound until you pick one.

Load a saved game: the chat log says "My Mod: this game has been loaded 1 times." Load it again after saving and the
number grows. That number lives with the save (`SaveData`), not in the game's own save data.

### The log

Works writes **`<game folder>\UnderRailWorks\UnderRailWorks.log`** on every run (the run before is
`UnderRailWorks.old.log`). With a mod manager's profile, it's in the profile's `UnderRailWorks` folder. You should
find:

```
[Info ] mods: MyMod: loaded
[Info ] mods: loaded MyMod 1.0.0 (MyMod.dll, MyMod)
[Info ] mods: MyMod: a saved game loaded, 1 times so far
```

Your mod writes there with `Log.Info`, `Log.Warn`, `Log.Error` and `Log.Debug`. Errors in your handlers are caught
and logged with their stack trace (with line numbers, from the `.pdb`), the Mods screen marks the mod, and the
player gets one message. More detail: `Log=debug` in `UnderRailWorks\config\UnderRailWorks.ini`; to watch it live,
`LogConsole=1`.

If the mod isn't on the Mods screen, the log says why: a mod.json it couldn't read, a `"works"` newer than the
installed Works, or a Works member the mod uses that this Works doesn't have.

## 6. Change it while the game runs (hot reload)

Set `HotReload=1` in `UnderRailWorks\config\UnderRailWorks.ini` and start the game. Now change your code (say, the text in
`Log.Info("loaded")`) and `dotnet build` while the game runs. Within a couple of seconds:

```
[Info ] mods: MyMod: loaded again
[Info ] reload: reloaded MyMod 1.0.0
```

Works ran your `Unload()`, removed everything you registered through it (handlers, commands, interface, patches...),
loaded the new DLL and ran `Load` again; in a running game your `GameStarted`, `ZoneLoaded` and `Hud.Created` handlers
run once to catch up. Save data, settings and key bindings stay. Without `HotReload` the game keeps your DLL open, so
on Windows the build can't replace it while the game runs: use `HotReload=1`, or close the game first. On Linux the
build does replace it; then type `works.reload MyMod` in the console (the `` ` `` key, in a loaded game). What can't be undone without a restart is in the
[Modding guide](ModdingGuide.md#4-testing). A content pack with no code isn't reloaded this way: switch it off and on
on the Mods screen.

## 7. Debugging

- **The log first.** It has every exception from your handlers with its stack trace and line numbers.
- **Attaching a debugger** (not tried yet): the game runs inside `UnderRailLauncher.exe` (Works' folder), on .NET 10
  (CoreCLR), not .NET Framework. On Windows, attach your IDE's .NET (Core) debugger to `UnderRailLauncher.exe` once
  the main menu is up; breakpoints need the `.pdb` beside your DLL, which the build copies. Under Proton on Linux the
  game is a Windows process inside Wine, and Linux debuggers can't attach to it: use the log.
- **After a hot reload** the new DLL and its `.pdb` are loaded from memory: stack traces keep their line numbers, but
  a debugger may not bind breakpoints in the reloaded code. Restart the game for that. (With `HotReload=1` mods load
  from memory from the start.)

## 8. Package

```
dotnet build -t:PackMod
```

writes `bin/MyMod-1.0.0.zip` (the version from `mod.json`) holding one folder, `MyMod/`, with the same files the build
copies into `Mods`.

**Give it a logo:** add a 256x256 `icon.png` next to `mod.json`. The build copies it with the mod, the Mods screen
shows it on your mod's card (without one, the card shows the UnderRailWorks logo), and Thunderstore needs one too, as
the package's icon ([below](#thunderstore)). Another file name: mod.json `"icon": "art/logo.png"`
([mod.json](ModJson.md)). Players extract it into the game's `Mods` folder. Before you share it: load a save with your mod,
play, save; then remove the mod and load that save in the plain game: it must still load.

## 9. Publish

### GitHub (update checks included)

Put the zip on a GitHub release and add `updateKeys` to `mod.json`, so players are told when a newer version is out
(on the Mods screen and in the log):

```json
"updateKeys": ["GitHub:you/MyMod"]
```

- One mod per repository: tag releases `v1.0.0`, `v1.1.0`...
- Several mods in one repository: `"GitHub:you/MyMods@MyMod"`, tags `MyMod-v1.0.0`.
- Nexus: `"Nexus:123"`, your mod's page number in UnderRail's section.

Works compares the newest release's version with `"version"`, at most every 12 hours, and sends nothing about the
player.

### Thunderstore

UnderRail's community is <https://thunderstore.io/c/underrail/>. Mod managers (r2modman, Gale) don't support
UnderRail yet: players download from the site and install by hand. A package is your zip's folder contents at its
root plus what Thunderstore requires:

| File | What |
|---|---|
| `manifest.json` | write it by hand: `name`, `version_number` (X.Y.Z), `website_url`, `description` (up to 250 characters), `dependencies`: `"Rhiyo-UnderRailWorks-<your mod.json works>"` and each mod you `require` |
| `icon.png` | 256x256 PNG: your mod's `icon.png` (or the picture mod.json `icon` names) when it has one |
| `README.md` | the package page |
| `mod.json`, your DLL and files | as in `Mods/MyMod/` |

The package `name` takes only letters, digits and `_` (no `-`, unlike a mod id; `_` shows as a space) and can never
change; it may differ from your mod's id. Once the managers support UnderRail, they install a mod into a folder named
after the package (`mods/<Team>-<Name>/`): Works
knows the mod by its mod.json `id` (required), never by its folder's name, so it is the same mod however it was
installed. A mod switched off in a manager
has its files renamed `*.old`; Works lists it as off. Works' own packages are made by
[`tools/thunderstore/package.sh`](https://github.com/Rhiyo/UnderRailWorks/blob/main/tools/thunderstore/package.sh),
which shows the layout in full.

## Next

- [Modding guide](ModdingGuide.md): the rules every mod keeps (saves, interface, drawing) and what to do when Works
  lacks something.
- [Game fundamentals](GameFundamentals.md): zones, areas, tiles, blueprints, and the order things happen in.
- [Cookbook](Cookbook.md): an example per API area; the
  [example mods](https://github.com/Rhiyo/UnderRailWorks/tree/main/examples), simplest first.
