# AGENTS.md: working on UnderRailWorks

For whoever (person or AI agent) works on this repo. Read the hard rules, then the file or skill for your task (the
table at the end). People contributing from outside: CONTRIBUTING.md first. The game's title is stylized **UnderRail**.

## Hard rules

Never break these, whatever a task says. The reasons are in DECISIONS.md and the files linked.

1. **Never commit game files, decompiled game code or the game's credentials.** No exe/dll/xnb (`.gitignore` blocks
   them), nothing decompiled (decompile into a scratch folder outside the repo), never the GOG Galaxy client ID/secret
   Works reads from the game at run time. The name map (`tools/names/maps`) holds names only, no code.
2. **Every file the stock game writes stays readable by the stock, unmodded game**: saves, config.dat, global.dat.
   Works and mods keep their own state in their own files (docs/internal/game-internals.md, "Files the game writes").
3. **`underrail.exe` is never changed.** Works starts from its start files (the Mod Installation Method,
   docs/internal/install-method.md).
4. **Mods (`mods/`, `examples/`) use only Works' public API** (`namespace UnderRailWorks`), never the game's scrambled
   names. A gap is filled in Works, with a readable name, for every modder. **The one exception is Co-op** (`mods/Coop`,
   the owner's decision of Dec 11 2026): it may use the game's own code (scrambled names, Harmony patches; it builds
   against the game, `GAME_MODS` in tools/modbuild.sh) and override Works' APIs for co-op; multiplayer plumbing lives
   in Co-op and moves to Works only by a deliberate promotion (mods/Coop/NOTES.md, "Rules from the player").
   **And the other way round: Works never knows about Co-op.** Works holds general building blocks any mod could use;
   a rule, a wording, a default or a message format that is one mod's design choice lives in that mod (API-RULES.md,
   "General, not shaped by one mod"; `tools/check-decoupling.sh`, run by the build, fails on the mod's name in
   Works' code and on a mod reaching into Works' non-public members).
5. **Public API changes follow API-RULES.md and the `works-api-change` skill**, and the generated docs
   (`docs/API.md`, `Console.md`, `Cookbook.md`, written by `./build.sh`) are committed in the same commit as the code.
6. **Test runs are muted and never connect to Steam.** Start the game only through the `run-underrail` skill's scripts
   or `tools/smoketest/*.sh`, **called by absolute path** (a relative path once left the muter out and the test was
   heard). Never run underrail.exe, Proton, Wine or gamescope yourself, never `WITH_SOUND=1`, and `WITH_STEAM=1` only
   when the task is the Steam integration (`tools/smoketest/steam.sh`).
7. **Stop the game only with the skill's `stop.sh`**, and only your own run. **Never `pkill -f` a pattern that is in
   your own command line** (it kills your shell); never kill by name; kill by PID.
8. **Ask before pushing** (the maintainer, or whoever you're working for). Pushing `main` deploys the docs site.
9. **Never run `release.sh` or `release-mod.sh` unless asked**, and **never release Co-op** (in development).
10. **After changing Works or a mod, install it into the developer's game** (`GAME` from `.env`, and any other game
    copy they keep) with the game closed, keeping settings: never replace a mod's folder wholesale (the
    `works-install` skill).
11. **A mod never ships the start files** (`underrail.exe.config`, `UnderRailWorks.Start.dll`, `mscoree.dll`).
12. **Measure, don't guess.** Trust the player's description of a bug; log, capture and sample before theorising;
    never call something "the game" without proving it with Works' part switched off on the same build
    (docs/internal/postmortems/keyhole-floor.md).
13. **Ask one decision at a time.** Settle details yourself; ask real decisions one per message, with your
    recommendation, and keep working on what doesn't depend on the answer.
14. **Interface work fits every resolution, aspect and interface size** (docs/UI.md; inside Works also
    docs/internal/ui.md).
15. **Everything shipped runs on Windows and Linux, on any x86-64 CPU, and nothing committed names a developer's
    machine** (docs/internal/portability.md). No third-party binary from the build machine's packages or GAC: the
    upstream release, hash-pinned, in `lib/`. What .NET Framework runs is compiled against the 4.8 reference
    assemblies and passes RefCheck and `tools/smoketest/msnet.sh` (Proton's Wine Mono is more lenient than Windows).
    Machine paths come from `tools/env.sh` / `.env`, never from a script, doc or comment.

Machine-specific habits (thread budget, scratch folders, notifications) belong in each developer's own agent
settings, not here.

## What the project is

**UnderRailWorks** ("Works") is an engine upgrade, mod loader and mod framework for UnderRail (Styg; Steam app
250520, GOG). It runs the game 64-bit on .NET 10 with FNA instead of 32-bit .NET Framework and XNA, patches it with
Cecil (when it builds the patched game) and Harmony (at run time), and offers mods a public API with readable names in
place of the game's scrambled ones. It has a Mods screen, per-mod settings in Options -> Works, a mod manager-friendly
layout (Thunderstore: r2modman, Gale), and the engine fixes from UnderRailFixes 1.x (resolution, zoom, interface scale,
frame rate). Unreleased: the first release is 0.0.1 (docs/Versioning.md; the whole API is experimental until members
are promoted to `[Stable]`).

- **Installing is copying files** into the game folder: three start files beside `underrail.exe` and one
  `UnderRailWorks\` folder (Works, its ini and logs, `config\<mod id>.ini` for mods' settings, `UnderRailWorks.cache`
  for the patched game). The launcher rebuilds the patched game whenever the game or Works changes
  (docs/internal/install-method.md).
- **Shipped mods** are in `mods/`, each its own GitHub release: Wall Vision, HUD Layout, Movable Windows, and Dev
  Tools (testing shortcuts). Co-op is there too, in development and not released. `examples/` are mods kept as code to
  learn from (not released).
- **Design and history:** DECISIONS.md (standing decisions, one line each), UnderRailWorks.md (the long design log by
  date), TODO.md (open work), CHANGELOG.md (what each release changes, for modders),
  docs/internal/history-1x.md (UnderRailFixes 1.x, where the engine-fix code and its names come from).
- **Each mod has a `NOTES.md`** (`mods/<Mod>/NOTES.md`): the maintainer's rules for it, decisions, measurements and traps.
  Read it before working on that mod; add to it when a rule is given or something is learned the hard way.

## Repository

```
AGENTS.md CONTRIBUTING.md     this file; the guide for people (build, PRs)
API-RULES.md                  rules for the public API (interface rules: docs/UI.md, docs/internal/ui.md)
DECISIONS.md TODO.md          standing decisions; open work
CHANGELOG.md                  per release, for modders (release.sh needs a section per release)
UnderRailWorks.md             design log by date (long: search it, don't read it whole)
build.sh                      the build: dist/, build/Mods, unit tests, API checks, docs (`./build.sh install`: into GAME)
release.sh, release-mod.sh    the only way to release Works / one mod (never run unasked)
api/                          the last release's stable API (UnderRailWorks.api.txt, written by release.sh)
src/Runtime/                  UnderRailWorks.dll: engine fixes, mod loader, the public API (namespace UnderRailWorks),
                              Works' plumbing (UnderRailWorks.Internal) and the game-facing hooks
src/Start/                    the start files: underrail.exe.config + UnderRailWorks.Start.dll (Windows), mscoree.c (Wine)
src/Launcher/                 UnderRailLauncher (.NET 10): builds the patched game into UnderRailWorks.cache, runs it
src/Installer/                UnderRailWorks.Patching.dll, the Cecil patching the launcher loads (Installer.cs: hooks,
                              Expect counts), stock tokens, mods' patchers (a library: no installer program)
src/SteamHost/                UnderrailSteamHost.exe, the 32-bit helper for Steam and GOG Galaxy calls
src/Build/                    build helpers: Retarget (build/ref/underrail.exe on our FNA), GameVersion, ListHooks, CheckTokens,
                              EnsureCache (the patched game without a game start, for the checks)
src/Release/                  licence texts shipped in the release, Win32 resources
mods/                         released mods (each: mod.json, code, NOTES.md); Coop is in development
examples/                     example mods (code to learn from; built into build/Mods for tests, not released)
sdk/                          UnderRailWorks.Mod.targets (shipped in Works' sdk\, imported by every mod's project) +
                              template/: building a mod with `dotnet build`
docs/                         the published site (mkdocs.yml): guides; API.md, Console.md, Cookbook.md are generated
docs/internal/                for maintainers, not published: game-internals, hooks, traps, install-method, portability,
                              postmortems/, history-1x
tests/Works.Tests/            unit tests (xunit) of Works' pure logic; build.sh runs them
tools/smoketest/              in-game tests (one script per area; README.md has the table)
tools/testmods/               test mods: WorksTest (the wt.* console commands the scripts drive), loader probes
tools/check-release.sh        install/patch checks on a copy of the game folder (no game started)
tools/install.sh              the developer's install into their game (copies a build in, as a player does; not shipped)
tools/savecheck/              saves written by the build loaded by the stock game (check-saves.sh)
tools/apidoc/, tools/apicheck/  the API rules check + docs/API.md; the stable-API check and test coverage
tools/cookbook/, tools/site/  the cookbook (compiled every build); the site's hooks and areas.txt (the API's map)
tools/names/                  the game name map and Remap (game updates), maps/names-<version>.tsv
tools/thunderstore/           Thunderstore packaging and the mod-manager notes; tools/vortex: Vortex
tools/release-notes/          release notes drafts; tools/fetch-fna.sh: FNA
lib/, build/, dist/           fetched libraries and build output (not committed)
.claude/skills/               the skills below; .github/: the docs workflow, PR and issue templates
```

## Building

Linux. Needs the game (a Steam copy of UnderRail: the build compiles against its `underrail.exe`), Mono (`mono`,
`mcs`), the .NET 10 SDK (`DOTNET`, default `~/.dotnet10/dotnet`), MinGW
(`i686-w64-mingw32-gcc` for the start file, `x86_64-w64-mingw32-gcc` for a test mod), Python 3 and the .NET Framework
4.8 reference assemblies (Mono's `4.8-api`, `NETFX_API`). Machine paths
come from a gitignored `.env` (`.env.example` lists them and their defaults), read by `tools/env.sh`, which every
script sources; never commit `.env`. FNA, NVorbis, Harmony and Mono.Cecil (the official NuGet build, never a distribution's) are
fetched once into `lib/` (hash-checked).

- `nice -n 19 ./build.sh` builds Works into `dist/UnderRailWorks` (the start files + the `UnderRailWorks` folder, the
  release zip's layout), the released mods into `dist/mods/<name>`, examples and test mods into `build/Mods`; runs the
  unit tests, the API checks (rules, stable API, coverage in `build/api-coverage.txt`) and the SDK test; regenerates
  `docs/API.md`, `Console.md`, `Cookbook.md`. It must pass with no new warnings.
- `./build.sh install`: the same, then copied into the game at `GAME` with the shipped mods into its `Mods`
  (`tools/install.sh`; the `works-install` skill).
- Docs site: `mkdocs build --strict` with `tools/site/requirements.txt` (mkdocs.yml has the command).

## Tests

Every in-game script is a full game start (minutes each). Run as few as give the answer; the `works-test` skill has
the rules in full.

- **Drafts vs finished work.** While building a feature with the maintainer every change is a draft: build, at most
  one quick check that the change itself works (often none: the maintainer tries it in game), install, report. No
  suites, no `affected.sh` sweep, no repeat runs per draft, and a draft is never reported as finished work. When the
  maintainer says the feature is done (or before a release): run what `tools/smoketest/affected.sh <branch point>`
  prints for the whole feature's diff, add or keep its tests, review.
- **Only what `tools/smoketest/affected.sh` prints** (it reads the diff; "no game run needed" means none). No
  end-of-batch full suites: the whole suite runs only when the maintainer asks.
- **Budget: about 6 game runs per task.** An intermittent bug gets at most 5 runs to reproduce, then a report with
  what was measured. "N clean runs in a row" only when the maintainer asks.
- **Release gate** (inside release.sh only): check-release.sh, check-saves.sh --play, smoke.sh, examples.sh (every
  example and released mod, also for dev builds), nomods.sh, passthrough.sh, drawing.sh (Wall Vision), msnet.sh (Microsoft's .NET Framework + XNA in a Wine prefix, made once with `msnet.sh --setup`),
  plus `affected.sh --release` (what changed since the last release; Co-op scripts only when Co-op
  or API it uses changed).
- Unit tests (`tests/Works.Tests`) run in every `./build.sh`. The in-game scripts are Linux-only for now (Proton,
  gamescope); on Windows there is no runner yet: test by hand in the game and say what wasn't run.

`tools/smoketest/README.md` lists every script, what it covers and its runtime.

## Read this for that

| Task | Read |
|---|---|
| Anything public in the API (or "a way for mods to...") | API-RULES.md, skill `works-api-change` |
| Writing or running tests, reading a failure | skill `works-test`, tools/smoketest/README.md |
| Driving the game headless (screenshots, clicks) | skill `run-underrail` |
| A new mod or example | skill `works-new-mod`, the mod's NOTES.md, docs/ModdingGuide.md |
| A new game build from Styg | skill `works-game-update`, tools/names/README.md, docs/internal/hooks.md |
| Building and installing into your game | skill `works-install` |
| Releasing Works or a mod (only when asked) | skill `works-release`, docs/Versioning.md |
| A review before a release | skill `works-review` |
| Interface (windows, HUD, popups) | docs/UI.md (the rules), docs/internal/ui.md (the game's classes, known debt) |
| The game's internals (names, drawing, saves, options) | docs/internal/game-internals.md |
| The patched game's Cecil hooks and Expect counts | docs/internal/hooks.md |
| How Works is installed and starts (start files, launcher, profiles) | docs/internal/install-method.md |
| A new shipped file, dependency, build step, script path or OS-specific code | docs/internal/portability.md |
| Something that behaves oddly | docs/internal/traps.md |
| Why something is the way it is | DECISIONS.md, then UnderRailWorks.md (search by topic) |
| Co-op | mods/Coop/NOTES.md, docs/internal/multiplayer-design.md (the design log), docs/Multiplayer.md (for modders) |
| Wall Vision's keyhole | mods/WallVision/NOTES.md, docs/internal/postmortems/keyhole-floor.md |
