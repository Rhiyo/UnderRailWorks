# Portability: every platform, every CPU, no machine paths

Works is built on one Linux machine and runs on other people's Windows PCs, Linux PCs and Steam Decks. Every bug this
file is about passed all tests on the build machine: UnderRailFixes' Linux patcher bundled the build machine's Mono
and crashed with AVX-512 on most CPUs (its v1.0.0-1.0.6); the Steam helper compiled against the build machine's Mono
died under Wine Mono (`Queue<T>`); Works' Windows patcher (gone since) shipped the distribution's `Mono.Cecil.dll` and
could not run on Windows at all (`MissingMethodException`, found before the first release). The rules below are what
the build and the checks enforce; when you add a file to the release or a path to a script, they apply to it.

## 1. Every shipped binary runs on Windows and Linux, on any x86-64 CPU

Two runtimes are involved. The stock game is a **32-bit .NET Framework** program: on Windows it runs on Microsoft's
.NET Framework 4.x and XNA, under Proton on Wine Mono and its FNA. Works runs the game **64-bit on the .NET 10 it
brings** (`UnderRailWorks\dotnet`, Microsoft's Windows build, the same files on Windows and under Proton). What runs
where:

| Output | Runs on | Built by | Must be checked against |
|---|---|---|---|
| `UnderRailWorks.Start.dll`, `UnderrailSteamHost.exe` (32-bit: the game's `SteamHelper.dll` is) | .NET Framework 4.x on Windows; Wine Mono under Proton | `mcs` with the `NETFX` flags in build.sh (`-nostdlib` + the .NET Framework 4.8 reference assemblies, `NETFX_API`), never Mono's own class libraries | RefCheck in `tools/check-release.sh` (every framework type and member exists in 4.8), and `tools/smoketest/msnet.sh` (run on Microsoft's own CLR) |
| `UnderRailLauncher.*`, `UnderRailWorks.dll`, `0Harmony.dll`, `FNA.dll`, `NVorbis.dll`, mods | the bundled .NET 10, 64-bit, on both systems | `dotnet publish` (launcher: `win-x64`, the runtime found only in `dotnet\`), `mcs` (IL only), official packages | the in-game tests: under Proton they run on the same Windows .NET 10 runtime a Windows player gets |
| `xna\Microsoft.Xna.Framework*.dll` (XNA 4.0's names for mods) | the bundled .NET 10, loaded by Works before mods' code | `src/Build/XnaFacades.cs` (Cecil) from `src/Build/xna-types.txt` and our `FNA.dll`: XNA 4.0's identity (name, 4.0.0.0, XNA's public key, not signed: .NET 10 never checks strong-name signatures) and type forwards to FNA, no code. The names are XNA's (taken from XNA 4.0's metadata once; no Microsoft binary is used at build time or shipped), so no third-party notice | loader.sh (XnaLookup, XnaMod); the build fails when a listed type isn't FNA's |
| `mscoree.dll` (32-bit: the game's process loads it) | Wine only (Windows never loads the game folder's copy) | MinGW `i686-w64-mingw32-gcc` (build.sh), wide-character APIs only | `check-release.sh`: imports only DLLs Windows and Wine have in the box (no `libgcc`, `libwinpthread`, `libstdc++`, `vcruntime`) |
| `x64\FNA3D.dll`, `FAudio.dll`, `SDL3.dll` | the 64-bit game process | FNA's official fnalibs build (`tools/fetch-fna.sh`, hashes in `lib/fna/SOURCES.txt`) | the same import check; no AVX outside code the library switches on by CPU detection (SDL3 does) |
| `UnderRailWorks.Patching.dll` + `Mono.Cecil.dll` (IL only) | the bundled .NET 10, loaded by the launcher; Mono in the build's checks (src/Build/EnsureCache.cs) | `mcs` with the `NETFX` flags, the official Mono.Cecil NuGet build | RefCheck in `check-release.sh` (so it stays loadable on both), the in-game tests (every start builds the cache with it) |

- **Baseline x86-64 only.** No AVX, AVX2 or AVX-512 unless the code checks the CPU first. A distribution built for
  newer CPUs (x86-64-v3/v4) puts them into everything it compiles and packages.
- **32-bit or 64-bit is decided per process**, by what that process must load: `underrail.exe` and what it loads
  (the start files) and the Steam helper are 32-bit; the launcher, the game it runs and `x64\` are 64-bit. A native
  DLL of the wrong size fails to load, and a 64-bit native in the game folder would be picked up by the 32-bit game.
- **Every `.exe` has a Win32 manifest and version information** (a DLL only version information). `asInvoker` (without
  a manifest Windows may guess from a 32-bit program's file name that it is an installer and ask for administrator rights),
  `supportedOS` for Windows 10/11, and for the process the game runs in per-monitor DPI awareness and long paths:
  `src/Release/program.manifest` + `program.rc` (the helper, and the version information of the patching library, embedded with `mcs -win32res`),
  `src/Launcher/app.manifest`. `check-release.sh` checks them. Version information names Works and the build
  (`build/gen/BuildInfo.cs`, `src/Start/mscoree.rc`), so a bug report's file properties say which Works it is.

## 2. Never ship a third-party binary from the build machine

Not from its distribution's packages, not from Mono's GAC, not from `/usr/lib`. Such a file is built for that
distribution's runtime and CPU level: Arch's `Mono.Cecil.dll` calls members only Mono has, its `mono` needs a newer
glibc and CPU than players have. **Fetch the upstream project's own release, pin its hash, keep it in `lib/`** (not
committed), as build.sh does for NVorbis, Harmony, Mono.Cecil and the Windows .NET 10 runtime, and `tools/fetch-fna.sh` for FNA. A new dependency gets the same: a URL of the upstream release,
a SHA-256 in the script, its licence text in `src/Release/` and a line in release.sh's notices. `check-release.sh`
verifies what can be verified afterwards (Mono.Cecil's hash and that the patching library and Works were compiled against it).

What the build machine may supply: compilers (`mcs`, `dotnet`, MinGW) and reference assemblies to compile against.
Their output must still pass the checks in the table.

## 3. Testing: Proton is not Windows

The in-game tests run Windows binaries under Proton. For the .NET 10 side that is the real runtime. For the .NET
Framework side it is **Wine Mono, which is more lenient than Microsoft's .NET Framework**: it has members .NET
Framework lacks, it resolves type names .NET Framework rejects (a save the stock game wrote under Proton names
`WineMono.FNA` and does not load in the stock game on Windows), and **Wine does not read `underrail.exe.config`**,
so the Windows start route (`UnderRailWorks.Start.dll`) never runs in those tests at all.

- Anything that runs on .NET Framework, and anything that changes what Works writes into saves or config.dat, must
  pass **`tools/smoketest/msnet.sh`** before a release: a Wine prefix with Microsoft's own .NET Framework 4.8 and XNA
  4.0 (`msnet.sh --setup` builds it once). It is in the release gate's core; `affected.sh` names it for the start
  files, the launcher, the Steam helper and save writing.
- **Only a real Windows PC shows:** whether Windows ignores the game folder's `mscoree.dll`; mark-of-the-web,
  SmartScreen and antivirus on the downloaded zip; UAC and the manifests; Steam's Stop and overlay; real GPU drivers,
  display scaling and cursor warps; the bundled .NET 10 on Windows itself; `Program Files` permissions. Say in a
  report what was run where; "tested on Windows" means a Windows PC, not this prefix (README, "Where it's been
  tested").
- A check that can run without a game belongs in `tools/check-release.sh`, so every build can run it.

## 4. Code that differs between systems

Where Works already branches (read these before adding another):

- **Starting:** `src/Start/Start.cs` (Windows: the app-domain manager named by `underrail.exe.config`) and
  `src/Start/mscoree.c` (Wine: the stand-in). They do the same job and must be changed together
  (docs/internal/install-method.md).
- **Under Wine or not** (`wine_get_version` in ntdll): `FixStartup.IsWine` in `src/Runtime/Startup.cs` (DPI awareness
  is Windows-only), `Wine` in `src/Runtime/WorksLog.cs` (the log's first lines), the game's own
  `SteamHelper_IsRunningOnWine` through `src/Runtime/SteamBridge.cs`, `src/Runtime/ConfigDefaults.cs` (Sprite Target
  Mask in a new config).
- **Linux paths arriving in a Windows process** (a mod manager under Proton passes `/home/...`): mapped to Wine's
  `Z:` drive in `mscoree.c` (`works_root`) and `src/Launcher/Launcher.cs`.
- **Windows-only APIs:** the job
  object in the start files, `SetDllDirectory` and `FNA3D_FORCE_DRIVER` in `src/Runtime/FnaMode.cs`.
- **Settings for native libraries.** SDL3 (and through it FNA3D) reads its own copy of the environment, taken once at
  SDL's first use of it; `Environment.SetEnvironmentVariable` after that never reaches it. Set an SDL/FNA3D setting
  as an SDL hint too (`FnaMode.ForceDriver`), early, and log what the library reports it used, not what was set
  (`FnaMode.Ready`'s `graphics:` line): a log line of the value set once hid which driver a Windows PC really ran.

Rules for new code:

- **Open files.** Windows refuses to replace, move or delete a file another program has open, and an antivirus,
  OneDrive or the indexer opens files right after they are written. Replace Works' files through
  `UnderRailWorks.Internal.FileRetry` (`src/Runtime/FileRetry.cs`: a temporary file, then `Replace`, a few tries),
  and never assume a delete took effect at once. A running program cannot delete itself.
- **Path separators.** `Path.Combine` and `Path.GetFileName`, never a hard-coded `/` or `\` in a path that reaches
  the system. (Text shown to players uses `\`: the game is a Windows program on every system.)
- **Case.** Linux file systems tell `Mods` from `mods`; Windows doesn't. Spell every file and folder name exactly as
  it is on disk, in code, mod.json and scripts; a wrong case works on Windows and under Wine's lookups, then fails in
  a Linux tool.
- **Line ends.** Files a Windows tool parses (`underrail.exe.config`, an `.ini` a player opens in Notepad) and files a
  Linux tool parses (`.sh`, `.env`) keep their own. Readers of text files accept both (`tools/env.sh` strips `\r`; ini and JSON readers
  split on either).
- **Culture.** Parse and format numbers and dates that go into files with `CultureInfo.InvariantCulture`
  (a German Windows writes `1,5`). The game process uses Windows' own culture data (`System.Globalization.UseNls` in
  `src/Launcher/UnderRailLauncher.csproj`), as the stock game did.
- **Odd paths.** Spaces, non-ASCII letters and long paths are normal (`C:\Program Files (x86)\...`, a user named
  `Jörg`, a mod manager's profile tree). Pass a command line on as it came instead of splitting and quoting it again
  (`ArgsAfterProgram` in Start.cs, `args_after_program` in mscoree.c); use the wide (`...W`) Win32 functions in
  native code and `CharSet.Unicode` in P/Invokes; never build a shell command from a path.
- **No assumption about the install folder.** Steam libraries, GOG under `Program Files` (not writable: the launcher
  says so), a profile elsewhere (`--works-root`).

## 5. Paths: nothing of the developer's machine in the repo or the release

- **Nothing committed names a developer's own path or user**: not code, scripts, docs, skills, comments or test
  expectations. Scripts get machine paths from **`tools/env.sh`** (sourced by every script): its defaults are generic
  and `$HOME`-relative, and a gitignored **`.env`** overrides them per machine (`.env.example` lists every variable).
  build.sh and release.sh refuse to run when `.env` is tracked.
- **A new machine-specific setting** is a variable in `tools/env.sh` with a generic default and a commented line in
  `.env.example`, never a path written into a script. (`MSNET_PFX`, `CECIL`, `DOTNET` are examples.)
- **Docs and skills** use placeholders (`<your game folder>`, `/path/to/UnderRailWorks`) or the variables' names.
- **Build output embeds no build path**: `DebugType` none and `PathMap` in the launcher's project, no `.pdb`/`.mdb`
  shipped, `-pathmap` for `mcs` and `-ffile-prefix-map` for `gcc` if debug information is ever kept.
  `check-release.sh` fails on `/home/` (and its UTF-16 form, and the build user's `$HOME`) anywhere in `dist/`, and on
  a `.env` in `dist/` or a release zip.
- Scratch files, decompiled code and research notes live outside the repo.
