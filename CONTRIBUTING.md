# Contributing to UnderRailWorks

Thanks for helping. This page is for people; AI agents working in the repo read [AGENTS.md](AGENTS.md) (its hard
rules apply to everyone). Making a mod rather than changing Works itself? You don't need any of this: start from
the [Modding guide](docs/ModdingGuide.md) and `sdk/template`.

## Where to ask

- **Questions, ideas, "is this a bug?":** open a [GitHub issue](https://github.com/Rhiyo/UnderRailWorks/issues).
- **A bug:** the Bug report form (it asks for the log and your setup).
- **Something your mod needs that Works lacks:** the API request form. Say what the mod needs to do, not only the
  member you'd like: there may be a way already, or a better shape for it.
- **A security problem:** privately, never in a public issue ([SECURITY.md](SECURITY.md)).
- Before a large change (a new API area, a change to how Works installs or starts), open an issue first, so we can
  agree on the shape before you write it. The standing decisions are in [DECISIONS.md](DECISIONS.md).

## Building

Linux (Windows builds aren't set up). You need:

- **UnderRail itself** (Steam; GOG untested for building): Works compiles against your copy of the game's
  `underrail.exe` (`GAME`, by default `~/.local/share/Steam/steamapps/common/Underrail`; set it in `.env`, below).
- **Mono** (`mono`, `mcs`, `mkbundle`; Arch: `mono`). (Mono.Cecil is fetched by the build: the official NuGet build,
  not your distribution's, which fails on Windows.)
- **The .NET 10 SDK** (`DOTNET=...` if it isn't at `~/.dotnet10/dotnet`).
- **MinGW** (`i686-w64-mingw32-gcc`, `x86_64-w64-mingw32-gcc`) and **Python 3**.
- **.NET Framework 4.8 reference assemblies** (Mono's `4.8-api`, `NETFX_API`; Arch's `mono` has them in
  `/usr/lib/mono/4.8-api`): what runs on .NET Framework is compiled against them.

Paths that differ on your machine (the game, Steam, the .NET SDK...) go into a `.env` in the repo root:
copy `.env.example`, which lists every variable with its default, and uncomment what you need. Every script reads it
through `tools/env.sh`. `.env` is gitignored; never commit it (build.sh and release.sh refuse to run if it is tracked).
Nothing you commit may name your own machine's paths, and everything shipped must run on Windows and Linux on any
x86-64 CPU: [docs/internal/portability.md](docs/internal/portability.md) has the rules (how each kind of file is
built and checked, third-party binaries, code that differs between systems).

Then `./build.sh`. It fetches FNA, Harmony and NVorbis once (hash-checked), builds Works into `dist/UnderRailWorks`
(what goes into the game folder), the shipped mods into `dist/mods`, and the examples and test mods into `build/Mods`.
It also runs the unit tests and the API checks, and regenerates the API reference. It must finish with no new
warnings. To try your build, copy `dist/UnderRailWorks/.` into a copy of the game folder (not your only one), or run
`./build.sh install`, which installs it into `GAME` with the patcher (the game must be closed) and copies the shipped
mods into its `Mods` folder.

One mod on its own (Linux): `tools/build-mod.sh <mod folder> [--zip] [--out <dir>]` builds an `examples/` or `mods/` folder (or any
folder with a `mod.json`) against the built Works into `<dir>/<id>/`, and with `--zip` into a zip to extract into the Mods folder
(after a `./build.sh`). On Windows use the SDK template (`dotnet build`, docs/ModdingGuide.md).

The docs site: `pip install -r tools/site/requirements.txt && mkdocs build --strict`.

## What can't be committed

- **The game's files and code:** no `underrail.exe`, game DLLs, data or assets (`.gitignore` blocks exe, dll and
  xnb), and **no decompiled game code**, not even a snippet in a comment or an issue. Decompile into a folder outside
  the repo. The game is Styg's.
- **The game's credentials** (its GOG Galaxy client ID and secret): Works reads them from your game at run time.
- Build output (`build/`, `dist/`, `lib/`), your settings, logs and saves.

## Rules for changes

- **The public API** (anything public in `namespace UnderRailWorks`) follows [API-RULES.md](API-RULES.md): search
  for what exists first, one home per concept, events as hooks with one argument object, a `//` comment on every
  public member written from its code, US spelling. `./build.sh` checks the mechanical rules and fails on a break.
  The step-by-step is `.claude/skills/works-api-change/SKILL.md` (written for agents, readable by people).
- **The API is experimental until marked `[Stable]`** ([Versioning](docs/Versioning.md)): renaming an experimental
  member is fine, done everywhere in the repo at once and listed in [CHANGELOG.md](CHANGELOG.md) under "Unreleased".
- **The docs go with the code.** `./build.sh` rewrites `docs/API.md`, `docs/Console.md` and `docs/Cookbook.md`:
  commit them in the same commit as the change. Never edit them by hand. Update the hand-written pages that mention
  what you changed.
- **Saves stay loadable by the unmodded game.** Never change what the game writes into its own files.
- **Mods in this repo use only Works' API**, never the game's scrambled names. If a mod needs something Works lacks,
  add it to Works.
- **Interface work** fits every resolution and interface size: [docs/UI.md](docs/UI.md) and, inside Works, [docs/internal/ui.md](docs/internal/ui.md).
- **New code:** the style of the file you're in (4 spaces, braces on their own line, `//` comments).
  `.editorconfig` has the basics; lines up to 160 characters are a guide for new code. Don't reformat existing code
  in a change that does something else.

## Tests

There is **no hosted CI**: every test needs the real game, which can't be put on a CI machine. So you run the tests
and your pull request says which you ran.

- `./build.sh` runs the unit tests (`tests/Works.Tests`) and the API checks.
- The in-game tests are `tools/smoketest/*.sh` (Linux only; no Windows equivalent yet): each starts the game
  headless, in a throwaway copy and Proton prefix, muted and without Steam, and checks the log.
  [tools/smoketest/README.md](tools/smoketest/README.md) lists what each covers. They need Steam, Proton and gamescope
  (`.claude/skills/run-underrail/SKILL.md` has the one-time setup, `scripts/setup.sh`), and most load a save: pass
  one of your own with `SAVE=<folder name in My Games\Underrail\Saves>` (a save made in a town zone, such as South
  Gate Station, suits most scripts). Run the ones `tools/smoketest/affected.sh <branch point>` prints for your change
  (it reads the diff and needs no game; a changed Harmony patch brings in `passthrough.sh`), not the whole suite.
- A change to the public API: also `tools/smoketest/examples.sh --since <branch point>`, which loads every example and
  shipped mod against your build and plays the features of those that use what you changed.
- A change to what runs on .NET Framework (the start files, the Windows patcher, the Steam helper):
  `tools/smoketest/msnet.sh` checks it on Microsoft's own .NET Framework 4.8 and XNA 4.0 in a Wine prefix
  (`msnet.sh --setup` builds that prefix once, about 2 GB).
- Something new or a bug fixed: add a test (a `wt.*` command in `tools/testmods/WorksTest` and a check in a smoke
  script, or a unit test), so it stays fixed. `.claude/skills/works-test/SKILL.md` explains how.
- Can't run the game tests (Windows, no Proton)? Say so in the pull request; describe what you checked by hand, with
  a screenshot or the relevant lines of `UnderRailWorks/UnderRailWorks.log`.

## Commits and pull requests

- One logical change per commit. The first line says what changed, in plain words (`Lights.Modify: ...`,
  `smoke.sh: ...`), up to about 100 characters; the body says why and how it was tested.
- A pull request fills in the template's checklist: what it changes, the tests run (with an excerpt of their result
  lines or a screenshot), the docs regenerated, the CHANGELOG line for API changes.
- By contributing you agree your contribution is licensed under the repo's [MIT licence](LICENSE).
