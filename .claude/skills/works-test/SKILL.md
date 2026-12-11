---
name: works-test
description: Write, run and read UnderRailWorks' tests - unit tests (tests/Works.Tests), in-game smoke scripts (tools/smoketest/*.sh) driven by WorksTest's wt.* console commands, check-release.sh, check-saves.sh, passthrough.sh - pick them with tools/smoketest/affected.sh, keep to the game-run budget, and the scoped release gate. Use when a change needs testing, when asked to run a test or the suite, to decide whether a change needs a game run at all, to add a test for a bug or an API member, to read a FAIL line, or to choose which script covers an area. Not for driving the game by hand (that is run-underrail).
---

# Testing UnderRailWorks

Every in-game test starts the game through the `run-underrail` skill's scripts: headless, **muted**, in a throwaway
prefix, **without Steam**. Never start the game any other way, and call every script by **absolute path**
(`/path/to/UnderRailWorks/tools/smoketest/x.sh`): a relative path once left the muter out and a test was heard.
`tools/smoketest/README.md` lists every script, what it covers, how many games it starts and how long it takes.

**Linux only (for now):** the in-game scripts, the run-underrail skill and `check-saves.sh` need Proton, gamescope
and PipeWire/PulseAudio (the muter). There is no Windows runner yet: on Windows build (`./build.sh` needs Linux too
today), test the change by hand in the game, and say in your report which scripts `affected.sh` named that you
couldn't run. `affected.sh` itself (git + Python 3) works anywhere.

Each script is a full game start: one to five minutes, one to five games. Game runs are the expensive part of every
task, so the rules below decide whether they happen at all.

## Drafts and finished work (this decides whether tests run)

There are two modes; know which one you are in.

1. **Building a feature with the maintainer: every change is a draft.** Build, at most **one** quick check that the
   change itself works (often none: the maintainer tries it in game), install, report. No suites, no `affected.sh`
   sweep, no repeat runs per draft. A draft is not finished work: never report it as done, tested or ready, and say
   what wasn't run.
2. **Finishing: when the maintainer says the feature is done (or before a release).** Run what
   `tools/smoketest/affected.sh <branch point>` prints for the whole feature's diff (e.g.
   `affected.sh $(git merge-base main HEAD)`, or the commit before the feature), add or keep the tests the feature
   needs, review. That is the moment the scripts run, once, over everything the feature changed.

## Which tests: affected.sh

`tools/smoketest/affected.sh` reads a diff and prints the scripts it needs, one per line with the reason (the changed
file and the API members or rule that pulled the script in), checks outside tools/smoketest as `(check, ...)` lines,
and `no game run needed` when nothing needs a game (docs, `*.md`, comments-only changes, the API baseline, build-only
tools, unit tests).

```
tools/smoketest/affected.sh                    # working tree + staged vs HEAD (untracked files too)
tools/smoketest/affected.sh <ref>              # everything since <ref>, working tree included: a feature's diff
tools/smoketest/affected.sh <hash>^!           # one commit;  <a>..<b> a range
tools/smoketest/affected.sh --since-release    # since the last release tag (v1.2.3; dev-build tags don't count)
tools/smoketest/affected.sh --release          # the release gate (below); --names: names only
```

- **Run only what it prints.** Nothing more "to be safe", and no end-of-batch full suites: a batch of changes is one
  diff, and `affected.sh` over it is the batch's test set.
- **The full unscoped suite** (every script) runs only when the maintainer asks for it.
- How it maps: `tools/smoketest/affected.map` (hand-written, `glob | what | why`, first match wins: launcher,
  installer, start files, the mod loader's internals, mods, test mods, docs...) and, for `src/Runtime/*.cs`,
  `build/test-map.txt` (written by `./build.sh` through `tools/apicheck/ApiUse.cs`: which API members each script's
  run reaches through the `wt.*` commands it names, the test mods it loads, and the `Type.Member` names its header
  mentions). A change in a src/Runtime file is traced to the public members its lines serve (a private helper: the
  public members in the file that call it; an internal hook class: the `Type.Member` names its code uses). Members
  most scripts reach (World.Player, WorksMod.Log) count as smoke.sh's. A hook whose handler in a test mod logs a
  line a script checks (`Locks.Attempted` logs "lock attempt", which coop-objects.sh checks) selects that script,
  though WorksTest adds the handler in every run. A changed Harmony patch adds passthrough.sh.
- **A `# gap:` line** means a file nothing maps (it fell back to smoke.sh) or API no script reaches. Fill
  `affected.map`, or say in your report that the change has no test.
- `steam.sh` is marked "needs Steam running": it is the one script that connects to Steam (`WITH_STEAM=1`).
- `check-release.sh` starts no game; `check-saves.sh --play` starts games (it counts toward the budget).
- New script: give it a header naming what it covers (`Type.Member`, the `wt.*` commands, `EXTRA_MODS`); the map
  picks it up at the next build. New file area with no API: add a line to `affected.map`.

## Budget

- **About 6 game runs per task** (one script = one run, whatever it starts). Past that, stop and report what you
  ran, what it showed and what you'd run next; the maintainer decides.
- **An intermittent bug gets at most 5 runs to reproduce.** Then report with what was measured (logs, captures,
  timings, which runs failed): don't keep rolling the dice.
- **"N clean runs in a row"** only when the maintainer asks for it.
- A failure is rerun **once, alone**, before calling it flaky; find the cause either way (measure, don't guess).

## The release gate

Only inside `release.sh` (the `works-release` skill). Scoped, not the whole suite:

| Part | Why it always runs |
|---|---|
| `tools/check-release.sh` (no game) | copy install, first cache build, game update, uninstall by deleting, byte for byte: the release zip itself |
| `tools/savecheck/check-saves.sh --play` | every save the build writes loads in the stock game (hard rule 2): any code can change what a save holds |
| `smoke.sh` | the API areas mods use most, every example and test mod loading, save data through a save and load; the fallback for anything unmapped |
| `examples.sh` | every example and released mod against this build: loaded with no error or refusal and what its main feature hangs on registered; the feature itself played (a log line or console result each) only for the mods that use an API member changed since the last release tag (`--since <ref>`; `build/example-use.txt` has each mod's members), whose own files changed, or all when the test changed; it prints which and why. Mod authors try dev builds against the examples, so dev builds run it too |
| `drawing.sh` | Wall Vision's own test: a released mod (also at 3840x2160, UI 200%) |
| `nomods.sh` | the release zip as a new player installs it: copied, no mods; the first start builds the cache |
| `passthrough.sh` | with no mods the game computes what the stock game does (API-RULES.md "Before a release"); Harmony patches live in many files |
| `msnet.sh` | what Windows runs on .NET Framework (the start file, the Steam helper) and the saves Works writes, on Microsoft's own .NET Framework and XNA in a Wine prefix: every other test runs them on Wine Mono, which is more lenient and never reads `underrail.exe.config` (docs/internal/portability.md). Needs its prefix (`msnet.sh --setup`, once): without it a release stops (exit 3, with how to make it) |
| + `affected.sh --release` | the scripts what was committed since the last release tag needs |

Not in the core, because `affected.sh` names them when their area changed: `vanilla.sh`/`profile.sh` (src/Start,
the launcher), `layout.sh` (the launcher, the Steam helper), `steam.sh` (the Steam helper, the start files).
**Co-op scripts are never in the Works gate** while Co-op isn't released (`affected.sh --release` drops them and says
so); run them when working on Co-op, and for a Co-op release. A dev build (`release.sh --dev`) runs only
check-release.sh, check-saves.sh --play, smoke.sh and examples.sh, and msnet.sh when its prefix exists (a warning when
not). A mod's release (`release-mod.sh`) runs smoke.sh, examples.sh and the mod's own `MOD_TESTS`.

**A new example or released mod** gets a line in examples.sh's `REG` table (what its main feature registers) and a
check of the feature itself (a log line it writes, or a console result): the run fails for a mod without a `REG` line,
so none is left out.

## Other tiers

| Tier | Command | When |
|---|---|---|
| Unit | `./build.sh` (runs `dotnet test tests/Works.Tests`) | logic that needs no game: add a unit test |
| One script | `nice -n 19 /path/to/UnderRailWorks/tools/smoketest/<area>.sh` | what affected.sh prints |
| Harmony patch added/changed | `tools/smoketest/passthrough.sh` + a line in `passthrough-patches.txt` | always (affected.sh names it) |
| Install/patching code | `tools/check-release.sh` (no game started, ~1 min) | src/Installer, src/Start, src/Launcher, build.sh layout |
| Anything .NET Framework runs on Windows | `tools/smoketest/msnet.sh` (Linux only; `msnet.sh tools` starts no game, ~1 min) | src/Start, src/Installer, src/SteamHost, Mono.Cecil, save writing (affected.sh names it) |
| Files the game writes | `tools/savecheck/check-saves.sh [--play]` (Linux only) | anything that touches saves or config.dat |

## Running

- Build first: the scripts test `dist/` and `build/Mods`, not the source (`nice -n 19 ./build.sh`).
- Once per machine, before the first in-game script: the run-underrail skill's `scripts/setup.sh` (the base prefix
  every run copies, `BASE_PFX`, made from your game's Proton prefix; the game must have been started once through
  Steam with Proton) and, for msnet.sh only, `tools/smoketest/msnet.sh --setup` (`MSNET_PFX`).
- Machine paths (the game, Steam, the .NET SDK, the test copy and base prefix, Proton) come from the repo's `.env`
  (copy `.env.example`; gitignored, never committed), read by `tools/env.sh`; unset ones get the Linux defaults. An
  environment variable wins over `.env`.
- One script: `nice -n 19 /path/to/UnderRailWorks/tools/smoketest/hooks.sh > OUT.txt 2>&1`. It prints `FAIL:` lines
  and ends with `<name> test: N passed, M failed (log: ...)`; exit 0 only when nothing failed.
- Several at once: each game is a Proton prefix + gamescope + a .NET 10 process. Leave the machine usable: run at most
  **4 games at a time** in all (e.g. two co-op scripts side by side, or four single-game scripts; coop.sh briefly
  starts 3), all under `nice -n 19`, and keep headroom for the person at the computer (at least 16 GB of RAM free,
  `free -g`). Count other sessions' runs too: the run folders in the
  run-underrail skill's cache folder (`$CACHE/runs/`, see its `common.sh`).
- **Every script has its own run names and port**, so any can run beside any other: each one stops its run names at
  the start, so two scripts sharing one would kill each other's game (a new script picks unused ones: "Writing an
  in-game test").
- Saves: scripts that load a game copy the save `SAVE` from the game prefix's saves (`My Games/Underrail/Saves/` in
  `REAL_PFX`; only copied, never written). SAVE has no default: set it in `.env` (`.env.example`) or pass
  `SAVE=<a save folder of your own>`. No save yet: play your own Steam copy to South Gate Station early in the game
  and save there (`tools/smoketest/README.md` says what the scripts expect of it).
- Never `WITH_STEAM=1` except `steam.sh` (the Steam helper test; Steam must be running). smoke.sh, drawing.sh and
  most co-op scripts fail when their log shows `helper: InitSteam -> 1` without it; a new script should check too.
- Another session's runs are not yours: never stop them.

## Reading a failure

1. The `FAIL:` line names the check and the log pattern it expected. Open the log it prints
   (`<copy>/UnderRailWorks/UnderRailWorks.log`, written at `Log=debug` in test copies; lines
   `HH:mm:ss.fff [Level] source: text`; the game's own Trace output as `game`). `UnderRailLauncher.log` beside it covers
   the start (patching, the cache).
2. Find the step: `autorun:` / `console: <command> -> <result>` lines show what WorksTest ran and what came back.
   Look for `[Error`, `[Warn`, `patch .* failed`, `hooks failed`, `switched off`.
3. Screenshots, when the script takes them, are in its `WORK` folder (the script's default is under the
   run-underrail skill's cache folder: `$CACHE/<name>/`).
   `KEEP_PREFIX=1` keeps the run's prefix to inspect what the game wrote.
4. A check that fails while the line is in the log is a test bug (menus.sh had `cat | grep -q` under pipefail: SIGPIPE).
   Rerun the script **once, alone** before calling anything flaky, and find the cause either way: measure, don't guess
   (at most 5 runs for an intermittent one, then report: "Budget").
5. A failure that looks like "the game" needs proof with Works' part switched off on the same build.

## Writing an in-game test

A script per area (`tools/smoketest/<area>.sh`); copy the shape of `hooks.sh` or `fixes.sh`:

- **Header comment**: what it covers, which WorksTest file, the usage line. It feeds the README table: add a row there.
- `set -uo pipefail`; `HERE`, `REPO`, `SKILL="$REPO/.claude/skills/run-underrail/scripts"`, `DIST`, `MODS`, then
  `. "$HERE/../env.sh"` (GAME, DOTNET... from `.env` or the defaults; never a hard-coded machine path).
- `WORK="${WORK:-$HOME/.cache/underrail-test/<area>}"` (the scripts' convention) and `export TEST_GAME="$WORK/game" RUN=<area>`: **the run name,
  the work folder and any port must be unique** across all scripts (`grep -h "RUN=\|PORT=" tools/smoketest/*.sh`).
- `. "$HERE/gamecopy.sh"`, then `timeout 60 "$SKILL/stop.sh"` (your own leftover run) and `gamecopy "$TEST_GAME"`: a
  copy of the stock game with `data` linked, this build installed by copying, as a player does (the launcher builds the
  cache at the first start), the released mods plus WorksTest, `Log=debug`. Only those mods: `EXTRA_MODS="A B"`
  adds a few from build/Mods when the test is about them, `MODSET=all` every example (smoke.sh, drawing.sh only): an
  unrelated mod in a run changes what the game does.
- Drive it with **WorksTest** (tools/testmods/WorksTest, never shipped): it runs console lines from
  `Mods/WorksTest/menurun.txt` on the main menu and from `autorun.txt` once a zone is loaded (`wait <seconds>` pauses;
  the file is deleted when read). `wt.load <save>` from the menu loads a game. Helpers most scripts define:
  `waitfor <file> <regex> [seconds]`, `run <lines...>` (writes autorun.txt and waits for the last line's
  `console: <command> ->`), `check <name> <regex>` / `never <name> <regex>` against the log (let grep read the file:
  no `cat | grep -q` under pipefail).
- Clicks and keys only when the test is about the interface: `"$SKILL/inp.sh"`, `"$SKILL/shot.sh"` (game pixels at
  1280x720; the run-underrail skill has the coordinates and the focus rules). Clicking on the main menu: call
  `closenotice "$LOG"` (gamecopy.sh) first: test mods' problems bring up the modal Mods notice at every start, and it
  takes the first click.
- End with `timeout 60 "$SKILL/stop.sh"`, the Steam check (copy it from smoke.sh), and
  `echo "<area> test: $pass passed, $fail failed (log: $LOG)"; [ "$fail" -eq 0 ]`.

### A wt.* command

- In `tools/testmods/WorksTest`, in the file for its area (`HooksTest.cs`, `ActorsTest.cs`... a `void XxxTest()`
  method of the partial class, called from `Load` in WorksTest.cs):
  `Commands.Add(this, "wt.thing", "wt.thing <arg>: (tests) what it does", a => { ...; Log.Info("thing: " + r); return r; });`
- Log one line with a unique prefix and everything a check needs (values before and after, not just "ok"); the
  console logs the return value as `console: wt.thing -> <result>`.
- Use only the public API (WorksTest is a mod). Reflection into `UnderRailWorks.Internal` only to read counts a test
  needs, as HooksTest does.
- `build/api-coverage.txt` counts a member as tested only when a test mod's code reaches it from a command that a
  smoke script names: a command no script runs doesn't count. A member can't be promoted to `[Stable]` without one.

### A unit test

`tests/Works.Tests` (xunit, .NET 10): a `<Compile Include="../../src/Runtime/X.cs" Link="Runtime/X.cs" />` line in
`Works.Tests.csproj` and an `XTests.cs` file. The source file is compiled in as it is, so it must not touch the game
or FNA. Warnings are errors there.

## Adding to the release gate

- Works: a script is in the gate when `affected.sh --release` names it, so map its area in `affected.map` (or let the
  API map find it). The fixed core (`CORE` in `tools/smoketest/affected.py`, the table above) changes only with a
  reason that holds for every release; say it in the commit. A mod's own tests: `MOD_TESTS` in `release-mod.sh`.
- Update the README table's "Release gate" column in the same commit.
- Gate scripts must pass on a clean machine state, alone and beside the other gate scripts.

## Other checks

Why some checks exist at all (Wine Mono is more lenient than Windows; the build machine's own libraries and CPU are not
the players'): docs/internal/portability.md. A new shipped file or dependency gets its check there and in
check-release.sh.

- `tools/check-release.sh`: a copy install, the cache built as the launcher builds it, built again, a game update,
  uninstall by deleting (byte for byte) on a temporary copy; the hooks list (`EXPECTED`, update it when a Cecil hook is
  added or removed: docs/internal/hooks.md), stock tokens, RefCheck, manifests, no build paths.
- `tools/savecheck/check-saves.sh [--play] [--only NAME]` (Linux only, runs under Proton; `--play` starts games):
  saves the build writes, loaded by the stock game's loader. No Windows equivalent yet: load a save made with the
  build in the unmodded game by hand.
- `tools/sdk-test.sh` (build.sh runs it): the SDK template builds, deploys and packs.
- `tools/names/test-remap.sh`, `test-namemap.sh`: the name tools against a scrambled copy (no game started).
- `tools/smoketest/affected.sh`: which scripts a diff needs (above); `build/test-map.txt` is its API map.
- Other resolutions (Linux only): `launch.sh 7680 4320` (8K), `3840 2160`, `2160 3840` (portrait) in the
  run-underrail skill (headless, any size; `VISIBLE=1` to watch it in a window); compare screenshots (4K and 8K should look identical).
  On Windows: set the resolution in the game's options by hand.
