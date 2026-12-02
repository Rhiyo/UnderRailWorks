# Traps (each of these cost time)

Add to it when something costs time.

## The game's code

- **Obfuscated property accessors**: `euz.Location`'s setter is named `g`. Find accessors through the
  `PropertyDefinition` (Cecil) or `GetProperty` (reflection), never by `set_Name`.
- **Field/method name clashes**: `esj` (size) has fields `c`/`d` and methods `c()`/`d(...)`; C# can't pick, so the
  runtime reads those fields by reflection. More, read by reflection: `b0b.ac`/`ad` (scale), `a2f.a` (id), `dnn.y`
  (zoom), `bym.a`; mcs crashes (CS0584) or picks wrongly on some of them.
- **The game's static helpers**: `GetMethod` with `BindingFlags.Instance | NonPublic` misses static ones (`t1.a(dak,
  wj)`); a null MethodInfo there silently dropped the rest of an options page's rows. `GameNames.Check` now logs every
  lookup that comes back null at startup.
- **XNA type identity**: Works and mods compile against `build/ref/underrail.exe` (the game exe pointed at our FNA, made
  by src/Build/Retarget.cs) and `FNA.dll`, the way the patched game runs. (Before, against Wine Mono's FNA and the
  stock exe, game members with XNA types in their signatures didn't compile (CS0012) and were called by reflection;
  some of that reflection is still in the runtime and now optional.)
- **Never look XNA types up by name** (`Type.GetType("...GraphicsAdapter, Microsoft.Xna.Framework.Graphics...")`):
  Works answers `Microsoft.Xna.Framework*` with FNA for mods, but a lookup by name can still load another copy. Use
  `typeof`.
- **Walls and props are `c5x` like creatures**: anything per-character must check for the `amc` aspect (once every
  wall counted as a keyhole target: 1,128 "targets" a frame).
- **Floor tiles are drawn after characters** in the world order: anything that cuts "what's drawn after the character"
  must keep floors (`b0b.IsFloor`/`IsGround`) out of it, or holes show black.
- **Don't redraw characters**: their `by8` composite rebuilds its cached render target on every draw (an earlier keyhole
  did, and lagged massively with two keyholes); the keyhole redraws only floors and silhouettes.
- **UnderRail's `Update` never calls `Game.Update`**, so FNA's `FrameworkDispatcher.Update` never runs (streamed music:
  game-internals.md, "The 64-bit game on FNA").

## Patching and building

- Cecil drops IMAGE_FILE_LARGE_ADDRESS_AWARE; the patcher copies the original COFF characteristics.
- An exe-loading launcher must not touch game types before loading the patched copy (the stock exe would load).
- **The Linux patcher must bundle a baseline x86-64 Mono runtime, not the build machine's**: the build machine's mono
  was a distribution's x86-64-v4 build, and bundling it shipped AVX-512 in UnderRailFixes v1.0.0-1.0.6 (crashed on Zen 3 and most
  CPUs). build.sh bundles `lib/mono-generic`: `mono-sgen` + `libmono-native.so` from the Mono project's Ubuntu 20.04
  packages (6.12.0.200, hash-pinned; baseline x86-64 and glibc 2.29, where Arch's packages need 2.38), with the class
  libraries from the local Mono (`mkbundle --simple --runtime ... --i18n none -L /usr/lib/mono/4.5 -L .../Facades`).
  check-release.sh fails on any ymm/zmm instruction. Shipped natives otherwise: FNA3D/FAudio have no AVX, SDL3 has
  AVX2 paths behind its own CPU detection; all .NET code is JIT-compiled on the player's CPU.
- `mkbundle --simple` can't load embedded native libraries: `libmono-native.so` ships next to the binary, with a
  wrapper script setting `LD_LIBRARY_PATH` and `src/Bundle/mono.config` mapping `System.Native`. The wrapper also sets
  `TERM=dumb` (Mono 6.12 crashes on newer terminfo files, mono/mono#21862).
- **Arch's Mono `mcs` puts some types in mscorlib that .NET Framework keeps elsewhere** (`Queue<T>` is in System.dll).
  FNA built with plain `mcs` failed on Wine Mono (TypeLoadException); `fetch-fna.sh` builds it against
  `/usr/lib/mono/4.8-api`, and so does build.sh for the Steam helper (built against Mono's, it died loading GalaxyRunner
  under Wine Mono). Check new .NET Framework code with a reference-mscorlib diff if in doubt.
- Cecil can't rewrite an assembly inside the bundled Linux patcher when that needs resolving mscorlib (e.g. enum
  constants): it has no mscorlib on disk. Do such rewrites at build time (as src/Build/Retarget.cs does).

## Running and testing

- **No .NET program of Works may sit beside the stand-in `mscoree.dll`** (the game folder): Wine gives it the
  stand-in, which hands it to Wine's builtin mscoree, which fails under Wine Mono. That once killed the Steam helper
  in a dev build, and no test without Steam could see it (install-method.md; tools/smoketest/steam.sh).
- **Test launches from Steam, not just `proton` directly**: Steam runs the game inside the Steam Linux Runtime
  container (`SteamLinuxRuntime_4/_v2-entry-point --verb=waitforexitandrun -- proton ...`). There the 64-bit Wine
  Mono couldn't load .NET config ("Couldn't impersonate token"), which killed the game at its first `Trace.WriteLine`
  (`FnaMode.DiagnosticsSettings` works around it); outside the container it worked. The game's console output from
  a Steam launch ends up in `~/.local/share/Steam/logs/console-linux.txt`.
- **A fresh config.dat is not the player's**: test runs start without one, and the game then had Sprite Target Mask
  off (its Wine check never fires), so the world's hover hit test read pixels back from the GPU: 10-30 ms per update,
  lost key presses at 120 FPS. Works now turns the mask on for new configs (ConfigDefaults). When input or timing looks
  wrong, measure update times first (UnderRailWorks.md, "Lost key presses at 120 FPS"), and try the player's config
  (`launch.sh --config`).
- **The game reaches Steam by itself when `steam_appid.txt` is in its folder**, whatever the environment: test copies
  must not have one (launch.sh and check-saves.sh remove it). Every new launch script: grep it for `SteamAppId` and
  `STEAM_COMPAT_CLIENT_INSTALL_PATH`.
- **A relative path to the skill's scripts** made launch.sh look for mute.sh in the game folder: no muter, and the test
  was heard. Call them by absolute path; launch.sh now refuses to start without a live muter.
- **Code that starts game processes** (the start files, the launcher) can outlive a run and relaunch the game after
  `stop.sh` killed the muter: check that `stop.sh` leaves nothing behind (it warns when processes of the run are alive).
- **`cat $LOG | grep -q` under `set -o pipefail`** fails when grep matches early and cat dies of SIGPIPE (menus.sh
  once): let grep read the files (`grep -qh pattern $LOG`).
- Under zsh, `$VAR` with spaces doesn't word-split; use bash for test loops.
- **Never `pkill -f` a pattern that appears in your own command line**: it kills your shell. Kill by PID.
- Process names are cut to 15 chars in `ps`/`pgrep` (`pgrep -x` needs the cut name).
- The Steam game shares its Proton prefix with anything run in it by hand, so **a game started there writes the
  player's real config.dat and saves**. Test runs use a throwaway prefix (the `run-underrail` skill); never run a test
  in the player's.
