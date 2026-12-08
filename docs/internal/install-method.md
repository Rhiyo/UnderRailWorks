# The Mod Installation Method (how Works is installed and starts)

The name for how Works is installed and started (the decision is in DECISIONS.md and UnderRailWorks.md). Use this
name for it in docs, code comments and talk, so it isn't confused with installing a mod into `Mods/`. Code: src/Start
(the start files), src/Launcher, src/Installer (`UnderRailWorks.Patching.dll`: `EnsureCache`, the Cecil patching).

- **Installing is copying files into the game folder.** The same on Windows, Linux and Steam Deck, for GitHub,
  Thunderstore and mod managers. No launch options, no installer (none ships: DECISIONS.md), and **`underrail.exe` is never changed**
  (it stays the stock exe, so Steam's file check, VaultVox's hash check and the stock game all see the original).
- **The layout (DECISIONS.md):** beside `underrail.exe` only the three start files and
  `Mods\`; everything else of Works' in one folder, `<game>\UnderRailWorks\` ("Works' folder", `WorksHome` in the
  runtime): the launcher and `dotnet\`, `UnderRailWorks.dll`, FNA and `x64\`, Harmony, Cecil, NVorbis, the Steam helper,
  the patching library (`UnderRailWorks.Patching.dll`), the name map, README/licences, and what Works writes: the logs (`UnderRailWorks.log`,
  `.old.log`, `UnderRailLauncher.log`, `UnderRailWorks.start.log`), `config\` (the player's settings, the only folder
  that holds nothing but them: Works' own `config\UnderRailWorks.ini` and `config\<mod id>.ini`,
  mods' settings and key bindings, ModSettings; an update, a mod manager's included, replaces everything else and
  keeps `config\`), `UnderRailWorks.cache\`. An `UnderRailWorks.ini` at the folder's root (where dev builds before
  `config\` kept it) is moved into `config\` at the next start. A mod manager's profile has the same folder
  (`--works-root`): one layout, uninstall = delete the folder and the three start files. Why each root file stays:
  `underrail.exe.config` must be `<exe>.config` beside the exe (.NET Framework reads it only there);
  `UnderRailWorks.Start.dll` is the app-domain manager the config names by assembly name, which .NET Framework probes
  for in the exe's folder (its application base); `mscoree.dll` must be in the exe's folder for Wine to prefer it
  over its builtin; `Mods\` is the player's. The game's own files (SteamHelper.dll, steam_api.dll, GalaxyCSharp.dll,
  `data\`) stay where the game has them; Works finds them in the game folder. **No .NET program of Works may sit
  beside the stand-in `mscoree.dll`**: Wine gives it the stand-in, which hands it to Wine's builtin mscoree, which
  fails under Wine Mono. That once killed the Steam helper (`UnderrailSteamHost.exe`) in a dev build (every
  call an empty reply: no achievements, Deck checks or Steam networking) until it moved into `UnderRailWorks\`; it
  takes the game's natives and GalaxyCSharp.dll from the game folder (its working folder; SetDllDirectory,
  AssemblyResolve). Test: tools/smoketest/steam.sh (WITH_STEAM=1, InitSteam -> 1; release.sh runs it when
  `affected.sh --release` names it).
- **No migration of earlier installs:** nothing was released before 0.0.1, so the launcher moves or deletes nothing of
  an earlier Works' (the flat layout's clean-up, `MoveFlatInstall`, and the move of mods' `Mods\<mod>\settings.ini`,
  are gone), and nothing of another product's: an `underrail.exe` still patched by UnderRailFixes (it references
  `UnderrailFix`) isn't patched (`Patcher.FixesInstalled`); the launcher tells the player at every start to uninstall
  it with its own patcher or verify the game files, and starts the game as it is installed (`StockGame`). Test:
  tools/check-release.sh (the refusal).
- **The start files** (src/Start) are the three files that start Works when Steam starts `underrail.exe`:
  - `underrail.exe.config` + `UnderRailWorks.Start.dll` (an AppDomainManager): Windows, .NET Framework.
  - `mscoree.dll` (a 32-bit stand-in exporting `_CorExeMain`, built with MinGW): Wine/Proton. Wine prefers the game
    folder's copy over its builtin one without any `WINEDLLOVERRIDES` (measured on GE-Proton 11, Valve Proton 10.0
    and 11.0). Other .NET programs in the game folder get it too: the stand-in starts each again with Wine's own
    mscoree while it is renamed aside, as for the stock game (`run_aside`, `UNDERRAILWORKS_ASIDE` against a loop),
    outside the job object (a launcher that starts the game and exits mustn't take the game with it). Works' own
    programs still stay out of the game folder (above): the rename window is a cost every start would pay.
  - Both start `UnderRailWorks\UnderRailLauncher.exe` (.NET 10), passing the game folder as `UNDERRAILWORKS_GAME_DIR`
    (`--works-root <folder>` instead of `<game>\UnderRailWorks`, and `--mods-path`, for mod managers).
  - Steam's Stop: each start file puts what it starts (the launcher, or the stock game from `run_stock`)
    into a job object with `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE` whose only handle it holds, so ending the
    `underrail.exe` Steam started ends the launcher, the game and the Steam helper too. mscoree.c starts the process
    suspended and resumes it once it is in the job; Start.cs (Process.Start) assigns it right after the start. A job
    that can't be made or joined is noted in `UnderRailWorks.start.log` and the game runs as before.
  - The handshake: each also sets `UNDERRAILWORKS_START` to its own name (`UnderRailWorks.Start.dll` or
    `mscoree.dll`), and the launcher's first line in `UnderRailLauncher.log` is `UnderRailWorks <version>, started by
    <start file>` (the version from `UnderRailWorks\version.txt`; "no start file" when the launcher was run directly).
    Works' folder also ships `files.txt`: every file of the release zip, relative to the game folder (build.sh writes
    both; release.sh writes files.txt again with the licences). Test: nomods.sh.
- **The launcher** builds the patched game into `UnderRailWorks\UnderRailWorks.cache` (`EnsureCache`/`BuildInto`,
  Cecil) at the first start and whenever the game or Works changes (`stamp.txt` starts with the MD5 of
  `underrail.exe`), in ~1 s. Before building it checks the game: the exe's MD5 in the known builds
  (src/Installer/GameBuilds.cs), or else its version (read from the exe) one Works supports (another store's build of
  the same version: patched, with a note in the launcher's log); then every game name compiled into
  UnderRailWorks.dll must resolve in the exe (src/Installer/GameRefs.cs; build.sh runs the same check, and fails when a
  released mod refers to the game at all). Either failing refuses the build as an unsupported game version: the player
  is told (once per version, then weekly) and the stock game starts (below; tests: unpatchable.sh). A crash of the game (an exception out of its Main, or on another thread) is shown in a
  message box naming both logs (`UNDERRAILWORKS_TEST_CRASH=1` fakes one; unpatchable.sh).
- **The patched game keeps the stock metadata tokens** (src/Installer/Tokens.cs): every TypeDef, Field and MethodDef
  has its stock token, so stock-game mods that recognise the game by `MethodBase.MetadataToken` (VaultVox) still do.
  Cecil numbers nested types right after their parent; the stock exe doesn't, so the write lists every type flat in
  stock order and fixes the NestedClass rows in place afterwards (placeholder types at the end hold the rows).
  Works' patches add no member to a game type: keep it so (a new member goes in a new type). check-release.sh checks
  all ~80,000 tokens.
- **Mods' preloader patchers** (mod.json `patcher`, src/Installer/ModPatchers.cs) run inside `EnsureCache` after
  Works' patches, only when the launcher builds (not the build's checks, src/Build/EnsureCache.cs); their DLLs are in the stamp. One that throws is
  left out (the game patched again without it) and listed in `UnderRailWorks.cache\patchers.txt`, which the mod
  loader reads. Test: tools/smoketest/patchers.sh (with mod.json `entry` mods).
- **A game version it can't patch** (DECISIONS.md): the launcher tells the
  player "UnderRailWorks doesn't support this version of UnderRail yet (<why>). Starting the game without Works and
  mods; your saves are fine. Mods come back once Works is updated: get the newest at
  https://github.com/Rhiyo/UnderRailWorks/releases/latest" (the update check can't: it lives in the runtime, which
  isn't loaded) **once per game version** (and Works build: a Works update that still doesn't support it tells again)
  **and again each week** while it lasts, remembered in `UnderRailWorks\UnderRailWorks.unsupported.txt`
  (`game <version> works <md5 of UnderRailWorks.dll>` TAB `<yyyy-MM-dd>`, the day last told); every start logs the
  reason in `UnderRailLauncher.log`. Then
  it exits with `StockGame` (0x5753) and the start files run the stock game: on Windows the app-domain manager
  returns and .NET Framework runs the game's own Main in that process; under Wine the stand-in runs it as for
  `--vanilla` (`run_stock`, below). Nothing else on disk changes, so the first start after a Works update that
  supports the version is modded again. Like in-game loaders (BepInEx), unlike separate launchers (SMAPI, SKSE): Steam's
  Play always goes through the start files, so stopping would leave the player with no game. Never the last patched
  game against new game files. (In early dev builds the game didn't start: calling Wine's builtin mscoree from the
  stand-in fails under Wine Mono and a plain relaunch loaded the stand-in again, looping; `run_stock` moves the
  stand-in aside first.) `UNDERRAILWORKS_TEST_UNPATCHABLE=1` fakes it and skips the message box.
  **A cache that can't be written** (a read-only folder, a full disk, an antivirus) keeps its message and doesn't
  start the game: it's a problem on the player's computer they can fix (the message says how), the stock game in its
  place would hide it at every start, and "told once" couldn't be remembered in a folder that can't be written.
- **The stock game from the start files:** without a launcher (a mod manager's start files left in the game folder and
  the game started from Steam, or Works removed but `mscoree.dll` left), with `--vanilla` on the command line (a
  mod manager's "start vanilla"), or when the launcher exits with `StockGame` (a game version it can't patch, above),
  the start files start the unmodded game. Windows: the app-domain manager just
  returns. Wine: the stand-in renames itself `mscoree.dll.stock`, starts `underrail.exe` again (Wine then gives it its
  builtin mscoree), puts itself back as soon as that process has loaded it, and waits for it (`UNDERRAILWORKS_STOCK`
  in that process: should the stand-in load there anyway, a message instead of a loop). Setting `WINEDLLOVERRIDES`
  from the stand-in doesn't work: Wine reads it from the Unix environment a process starts with (measured). Test:
  tools/smoketest/vanilla.sh.
- **Mod managers (Thunderstore: r2modman, Gale):** the "underrailworks" loader (tools/thunderstore/README.md) puts
  the package's `UnderRailWorks/` folder into `<profile>/UnderRailWorks` and its start files at the profile's root
  only (never into the folder: the Steam helper; the managers copy profile-root files
  into the game folder at each modded start and leave them there), mods into `<profile>/mods/<Team>-<Name>/`, and
  starts the game with `--works-root` and `--mods-path` (`Z:/home/...` under Proton) or `--vanilla`. A mod's id comes
  from its mod.json (package.sh refuses a mod without one). Test: tools/smoketest/profile.sh (`PATHS=wine`,
  `PACKAGES=<package.sh output>`).
- **No patcher program** (DECISIONS.md): the Cecil patching is `UnderRailWorks\UnderRailWorks.Patching.dll`, which only
  the launcher loads (on .NET 10; compiled against .NET Framework 4.8's reference assemblies so the build's checks can
  run it on Mono: src/Build/EnsureCache.cs). Developers install a build with `tools/install.sh` (copies it in, as a
  player does).
- **Another mod's `underrail.exe.config`**: mods for the stock game start the same way on Windows (VaultVox ships a
  config naming its UnderrailVaultVox.dll), and the file has one app-domain manager, so only one program can own it.
  Works keeps no copy of another mod's config: copying Works over it replaces it, copying the other mod over Works'
  stops Works from starting on Windows until Works' config is copied back (docs/FromBepInEx.md).
- **Playing without Works:** remove the three start files (`underrail.exe.config` first). **Uninstalling:** also delete
  the UnderRailWorks folder.
- **A mod must never ship the start files** (`underrail.exe.config`, `UnderRailWorks.Start.dll`, `mscoree.dll`):
  they are Works' (docs/FromBepInEx.md).
- Checked by `tools/check-release.sh` (layout, the first build, a game update, uninstall by deleting) and the smoke tests `nomods.sh`
  (copy-only install), `layout.sh` (an install by copying: nothing beside the game moved or removed, mods' settings
  from `config\`, a dead or hanging Steam helper), `unpatchable.sh`, `vanilla.sh`, `profile.sh` and `steam.sh`. Not
  tested yet: real Windows, the Steam Deck, a launch inside Steam's Linux runtime container (TODO.md).

## Routes that were tried and failed

The no-patch routes tried before the stand-in `mscoree.dll` (proxy DLLs, the config's app-domain manager under Wine,
Image File Execution Options, a `dllmap`, a launcher needing a launch option) and why each fails:
docs/internal/history-1x.md.

## Checked by

`tools/check-release.sh` (also usable after any `./build.sh`) works on a temporary copy of the game folder: the build
copied in as a player does and the patched game built as the launcher builds it (build/EnsureCache.exe on Mono), built
again (up to date, the same game), a simulated game update, uninstalling by deleting the start files and the folder
(the game folder byte for byte as before), an exe UnderRailFixes still patches refused, the exact set of hooks in the
patched game (src/Build/ListHooks.cs; update its `EXPECTED` lists when hooks are added or removed), and every stock
metadata token. The smoke tests `nomods.sh`, `layout.sh`, `unpatchable.sh`, `vanilla.sh`, `profile.sh` and `steam.sh`
run the start files for real (tools/smoketest/README.md).
