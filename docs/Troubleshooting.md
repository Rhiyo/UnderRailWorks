# Troubleshooting

## The game didn't start, or there's no Mods button

- Check that the three start files (`underrail.exe.config`, `UnderRailWorks.Start.dll`, `mscoree.dll`) are **beside
  `underrail.exe`**, not inside the `UnderRailWorks` folder, and that the `UnderRailWorks` folder is there too.
- **Windows, the game doesn't start at all** (or a message says Works' launcher couldn't be started): move
  `underrail.exe.config` out of the game folder and the unmodded game starts again. Then check your antivirus'
  quarantine for Works' files (`UnderRailWorks.Start.dll`, `UnderRailWorks\UnderRailLauncher.exe`, files in
  `UnderRailWorks\dotnet`), restore them (or extract Works again) and put the config back.
- **"UnderRailWorks couldn't build its patched copy of the game ... no permission to write there"**: Works writes its
  files into its `UnderRailWorks` folder, and Windows doesn't let programs write into a game installed under
  `C:\Program Files` (common for GOG). Either give your user account write access to the game's `UnderRailWorks`
  folder (right-click it -> Properties -> Security -> Edit -> your user -> Full control), or move the game outside
  `Program Files` (GOG Galaxy: the game's settings -> Manage installation -> Move). A full disk or an antivirus
  blocking the folder shows the same message with its own reason.
- **Linux / Steam Deck (Proton), no Mods button although the files are there:** look beside `underrail.exe` for a
  `mscoree.dll.stock`. Works renames its `mscoree.dll` to that for a moment while it starts the unmodded game or
  another .NET program (below); if the game was stopped in that moment, the file stays renamed and the game starts
  without Works. Rename it back to `mscoree.dll` (or copy the three start files from Works' zip again; do that too
  whenever you update Works by copying only the `UnderRailWorks` folder).
- **Linux / Steam Deck (Proton), another .NET program in the game folder** (a save editor, a stock-game mod's
  launcher, BepInEx's launcher): Works' `mscoree.dll` starts it again with Wine's own, so it runs as before; Works'
  start log notes it. If one still doesn't start, move `mscoree.dll` out of the game folder while you use it, and put
  it back to play with Works.
- **After a game update** Works may not know the new version yet. It says so (with a link to its newest release) and
  starts the unmodded game until Works is updated.

## Windows: saves or settings aren't written, or a graphics setting doesn't apply

With Works, the game runs as `UnderRailWorks\UnderRailLauncher.exe` (`underrail.exe` only starts it). Anything set
up per program has to name that file:

- **Controlled folder access or an antivirus:** if saves or settings can't be written, allow `UnderRailLauncher.exe`
  (Windows Security -> Virus & threat protection -> Ransomware protection -> Allow an app through Controlled folder
  access).
- **Per-program graphics settings** (Windows' Graphics settings, NVIDIA or AMD control panels): add
  `UnderRailLauncher.exe`; a profile for `underrail.exe` doesn't apply.

## Thin lines or flickering tiles across the world

Works draws the game with FNA's Direct3D 11 driver: FNA's other drivers (SDL_GPU / Vulkan, OpenGL) draw some of the
game's lighting wrong, as thin lines or tiles flickering black (FNA3D issue #274).

- **Check which driver ran:** `UnderRailWorks.log` has a line `graphics: FNA3D driver D3D11; requested D3D11 ...`
  (and FNA's own `fna: FNA3D Driver: D3D11` above it). A `[Warn ]` on that line names another driver.
- **Another driver ran:** set it for every program: Windows: Start -> "Edit environment variables for your account"
  -> New: name `FNA3D_FORCE_DRIVER`, value `D3D11`; then quit Steam completely (Steam -> Exit) and start it again, so
  the game gets the variable. Linux / Steam Deck: launch options `FNA3D_FORCE_DRIVER=D3D11 %command%`.
- **Thin lines along the edges of floor tiles, railings or props** (on any driver; seen with OpenGL, and with D3D11
  on some NVIDIA cards): check that `HalfPixelFix` is on (Options -> Works -> Misc, "Half-pixel fix", or
  `HalfPixelFix=1` in `UnderRailWorks\config\UnderRailWorks.ini`; on by default). It draws the world on whole pixels:
  the game's own drawing is half a pixel off, which only Direct3D 9 expected. It applies at once, so you can tick it
  off and on to compare.
- **D3D11 ran and the lines are still there:** report it (below) with the log and a screenshot, and your graphics card
  and driver version.

## A mod didn't load

The main menu's **Mods** button says when something's wrong ("Mods (2 problems)"). The Mods screen shows each mod's
errors: it needs a newer Works, it requires another mod, or it failed while loading. `UnderRailWorks.log` has the
details. Problems in someone else's mod go to its author.

## A save made on Linux doesn't load in the unmodded game on Windows

That's the game itself, without Works: a save the unmodded game wrote under Proton can fail to load in the unmodded
game on Windows. Load it with Works and save once: Works writes saves in the form both read.

## Logs

All in the game folder's `UnderRailWorks` folder:

| File | What's in it |
|---|---|
| `UnderRailWorks.log` | the game with Works: versions, mods, errors (`UnderRailWorks.old.log`: the run before) |
| `UnderRailLauncher.log` | building the patched game and starting it (`UnderRailLauncher.old.log`: the start before) |
| `UnderRailWorks.start.log` | the start files (on Windows only when something went wrong; started over past 64 KB) |
| `UnderrailSteamHost.log` | only with a mod that uses online play: the Steam helper's networking steps, this session only (no Steam id or name) |

For more detail set `Log=debug` in `UnderRailWorks\config\UnderRailWorks.ini`; `LogConsole=1` shows the log as it's
written. With a mod manager, the logs are in its profile's `UnderRailWorks` folder.

## Reporting a problem

1. Take `UnderRailWorks.log` from the run where it happened (or `UnderRailWorks.old.log` if you've started the game
   since); for a problem at startup also `UnderRailLauncher.log` (or `.old.log`) and `UnderRailWorks.start.log`.
2. Optionally, in the game's console (the `` ` `` key, in a loaded game) type `works.health`: it lists versions, anything that didn't
   start, and mods with problems.
3. [Open an issue](https://github.com/Rhiyo/UnderRailWorks/issues) with the log and what you did.
