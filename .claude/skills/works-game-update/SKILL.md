---
name: works-game-update
description: Runbook for a new UnderRail game build (Styg patches the game, Steam updates underrail.exe) - keeping the old exe, finding which of Works' patch points and game names moved (Expect counts, Remap, GameNames.Check), carrying the name map (tools/names), updating FixVersion.ForGame, and what to rerun. Use when the game updated, when the launcher says "this game version isn't supported", when the build fails to compile against a new underrail.exe, or when the log lists "game members not found in this game version".
---

# A new game build

The game's types and members have scrambled names that change with each build. Works is tied to one game build
(`FixVersion.ForGame` in src/Runtime/Version.cs; 1.3.1.2, MD5 `0046fd2c81955dff092f2cf00d1f60f8`) in four places,
and an update is caught in each:

| Where | What breaks | How it shows |
|---|---|---|
| The Cecil hooks (src/Installer/Installer.cs) | a patch point moved or changed | the launcher (or check-release.sh's cache build) stops before writing: `this game version isn't supported (<what>: found N, expected M)`; the player is told (once per game version and Works build, again weekly while it lasts, with a link to the latest release) and the stock game starts without Works (unpatchable.sh) |
| src/Runtime compiled against the game | a scrambled type or member is gone | `./build.sh` fails to compile (it compiles against `$GAME/underrail.exe`, through `build/ref/underrail.exe`) |
| Lookups by name at run time (reflection, Harmony targets) | a name now means something else or nothing | `GameNames.Check` at startup: `UnderRailWorks: game members not found in this game version: ...` in the log; a Harmony patch whose target is gone: `UnderRailWorks: patch ... failed` |
| The name map (`tools/names/maps/names-<version>.tsv`) | no map for the new exe's MD5 | build.sh warns "no game name map for this game build"; `GameCode` (stable names for mods) returns nothing |

Players need nothing from us until then except a Works release: the launcher rebuilds the patched game whenever the
exe's MD5 changes, and refuses (never runs the old patched game) when it can't patch the new one.

## 0. Before Steam overwrites the old exe

Remap and the name map need **both** builds. Keep every build's `underrail.exe` outside the repo (for
example `<your exes folder>/<version>/underrail.exe`). Also keep the installed
`UnderRailWorks\UnderRailWorks.dll` (or `dist/`) from before the update: Remap reads the game references of a Works
built against the old exe, and build.sh can only build against the exe in the Steam folder. If the old exe is already
gone: Steam's beta branches or `download_depot` (tools/names/README.md, "Whole game, across a real update"; needs a
Steam login that owns the game).

## 1. What changed

```bash
cd /path/to/UnderRailWorks
. tools/env.sh; export MONO_PATH="$(dirname "$CECIL")"     # CECIL: lib/cecil/Mono.Cecil.dll (fetched by ./build.sh)
mcs -nologo -out:/tmp/GameVersion.exe -r:"$CECIL" -r:System.Core.dll src/Build/GameVersion.cs src/Installer/GameRefs.cs
mono /tmp/GameVersion.exe NEW/underrail.exe; md5sum NEW/underrail.exe          # the new version and MD5
mcs -nologo -out:/tmp/Remap.exe -r:"$CECIL" tools/names/Remap.cs tools/names/GameMap.cs tools/names/NameMap.cs -main:Remap
mono /tmp/Remap.exe OLD/underrail.exe NEW/underrail.exe OLD-WORKS/UnderRailWorks.dll > remap.txt   # exit 1: some UNMATCHED
```

`remap.txt` has one line per game type, field and method Works references: `old -> new`, or `UNMATCHED`. Matching
uses what survives a rebuild (save tags, save-code names, kept names, strings, the shape of the code); measured 0 wrong
on scrambled copies and on the real 1.2.0.23 -> 1.3.1.2 update. UNMATCHED ones changed in code: find them by hand
(decompile both builds with `ilspycmd` into a scratch folder outside the repo, compare what the old member did).
`mono /tmp/Remap.exe --all OLD NEW` scores the whole game (how much of the build changed).

## 2. Update Works

(The build and its checks are the same as ever: what is shipped must run on Windows and Linux on any CPU, and
nothing committed names your machine's paths: docs/internal/portability.md. The new exe goes into a scratch folder
outside the repo; `GAME` in `.env` points the build at it.)

1. **Rename in the source**: apply `remap.txt` to src/Runtime (and src/Installer's string names: `GetType("aw9")`,
   `"cnt"`...). Renames that land on another existing name need care: rename through a temporary name. Never by a
   blind search-and-replace on one- or two-letter names; go reference by reference (LSP, or the compiler's errors).
2. **Build against the new exe**: `nice -n 19 ./build.sh` until it compiles with no new warnings. The build also
   resolves every game name compiled into UnderRailWorks.dll against the exe (CheckGameRefs, src/Installer/GameRefs.cs)
   and fails with the ones missing.
3. **The Cecil hooks**: build the patched game on a copy (`tools/check-release.sh`, ~1 min, or a gamecopy run). Each `Expect`
   failure names its patch point; fix the matching code in Installer.cs (the counts are in the `Expect` calls;
   docs/internal/hooks.md has what each hook is for), and the `EXPECTED` lists in check-release.sh if a hook changed.
   The engine fixes' Harmony hooks (src/Runtime/EngineFixHooks.cs: resolution, dropdowns, interface scale, zoom, the
   world drawing points...) check the same counts at the start: in the test run's log, `<group> hooks failed, so that
   fix is off` names the patch point. Keep their order (small methods first: hooks.md "Small methods and the JIT").
4. **The name map**: carry it, so mods' stable names keep working:
   `mono /tmp/Remap.exe --map NEW/underrail.exe <new version> tools/names/maps/names-<new version>.tsv --from OLD/underrail.exe tools/names/maps/names-<old version>.tsv`
   Commit the new map (names only). build.sh ships the map whose MD5 matches the exe it builds against.
5. **Run time**: start a test run (the `works-test` skill) and read the log: `mods: N game members checked` (no
   "not found" line), no `patch ... failed`, and `works.gamecode check` in a game: every stable name resolves
   (smoke.sh runs it).
6. **`FixVersion.ForGame`** in src/Runtime/Version.cs and **`GameBuilds`** in src/Installer/GameBuilds.cs (the new
   exe's MD5 in `Known`, its version in `Versions`; the launcher refuses other versions with "a Works update is
   needed"): set them to the new version only once Works has been checked on
   it (release.sh refuses a release when it doesn't match the game; players see "made for <version>" otherwise). Also
   the version, Steam build and MD5 at the top of docs/internal/game-internals.md, and the obfuscated names there and
   in docs/internal/hooks.md where they changed.
7. **The pass-through list**: `tools/smoketest/passthrough-patches.txt` names the patched game methods by their
   scrambled names: regenerate the names that moved, keep each line's reason (read it against the code again).

## 3. Rerun

The scripts here are Linux only (Proton, gamescope); on Windows there is no runner yet: test by hand and say what
you couldn't run (the `works-test` skill).

- `tools/check-release.sh`, then the **whole suite** (tools/smoketest/README.md), `passthrough.sh` (the stock game's
  logic with no mods: the game's own code changed too), `tools/savecheck/check-saves.sh --play` (the new game's
  stock loader against saves the build writes), `tools/names/test-remap.sh` and `test-namemap.sh`.
- In game by hand (run-underrail): the main menu, Options -> Works, a new game through character creation, a save
  loaded, a zone change, combat, the shipped mods (Wall Vision's effects, HUD Layout, Movable Windows).
- Check what the update changed for mods: an API member whose game behaviour changed gets its comment fixed and a
  CHANGELOG line.

## 4. Release

A Works release for the new game build (the `works-release` skill), when the owner asks. Players on the new game
can't start Works until then: the launcher tells them and starts the stock game, without Works and mods.
