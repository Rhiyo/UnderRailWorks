# Thunderstore

UnderRail has no Thunderstore community yet. Everything for one-click installs from the Thunderstore mod managers
(r2modman, the Thunderstore Mod Manager, which is built from r2modman, and Gale) is prepared but not submitted:
three branches in the maintainer's local clones of the managers' repositories, not pushed anywhere and not in this
repo. These are the maintainer's steps. Anyone else taking this up starts from a fresh clone of each upstream
repository (its default branch; links in "The prepared branches"), makes the changes listed there, and runs the
repository's own tests.
The steps, in this order:

1. **Request the community** on Discord: <https://discord.thunderstore.io/>, channel `#game-requests`, following the
   post guidelines next to "New Post". Draft post below. It says the schema entry and the manager support are ready.
2. **Ecosystem schema PR** (UnderRail + the `underrailworks` loader). Thunderstore staff usually make the entry
   themselves; offering the branch in the post saves them that. Once merged and the community exists:
3. **Make a Thunderstore team** (the namespace packages are uploaded under) on thunderstore.io. Everything here uses
   `Rhiyo` (`TEAM=Rhiyo` in package.sh, and the loader package id `Rhiyo-UnderRailWorks` in all three branches):
   with another team name, change it in the three branches too.
4. **Release on GitHub first** (`release.sh`, then `release-mod.sh` per mod): their zips in `dist/release` are what
   gets packaged.
5. **Package and upload:** `TEAM=<team> tools/thunderstore/package.sh` writes `dist/thunderstore/<Team>-<Name>-<version>.zip`;
   upload each on thunderstore.io (UnderRailWorks first: the mods depend on it), picking categories there.
6. **r2modman PR** and **Gale PR** (below). r2modman's needs the schema's `underrailworks` value (its game list comes
   from the schema); Gale keeps its own game list, so its PR can go in any time.

Until the managers support it, players get the packages on the website and install them by hand (each package's
README says how, and how to install with a manager once that works).

Icons: the UnderRailWorks package gets the logo (`assets/logo/logo-256.png`); a mod's package gets the mod's own logo
(the picture its mod.json `icon` names, else `icon.png` in its folder: what the Mods screen shows), else a 256x256 PNG
in `icons/<Name>.png`, else a lettered placeholder from `make-icons.py`. package.sh stops when the icon isn't a
256x256 PNG.

## How the managers install and start Works

The loader is `underrailworks` (a value of its own, as Resonite's BepisLoader and MIO's loader got: the schema's `none`
loader passes no arguments and can't place the start files). With it:

| | Where |
|---|---|
| The UnderRailWorks package (`Rhiyo-UnderRailWorks`): the release folder's contents at the zip's root, i.e. a manual install's layout: three start files and an `UnderRailWorks/` folder | its `UnderRailWorks/` folder into `<profile>/UnderRailWorks/`; the package's own `manifest.json`, `icon.png`, `README.md` stay out |
| Its three start files (`mscoree.dll`, `underrail.exe.config`, `UnderRailWorks.Start.dll`, at the package's root) | `<profile>/` (the root) only: both managers copy the profile's root files into the game folder at each modded start, and leave them there. Never into `<profile>/UnderRailWorks/`: Works' Steam helper there would get the stand-in `mscoree.dll` and die |
| A mod package (`mod.json` at the zip's root, or in one folder of it) | `<profile>/mods/<Team>-<Name>/` (the folder holding `mod.json`) |
| A mod switched off in the manager | every file renamed `*.old` (Works lists it as "switched off in your mod manager", never loads it) |
| Start modded | Steam with `--works-root <profile>/UnderRailWorks --mods-path <profile>/mods`; under Proton the paths are `Z:/home/...` |
| Start vanilla | Steam with `--vanilla` |

What Works does with that (all measured in game, tools/smoketest):
- The start files in the game folder run the profile's launcher (`--works-root`); Works loads the profile's mods
  (`--mods-path`), takes each mod's id from its mod.json (not the `Team-Name` folder), leaves updates to the manager,
  and the Mods screen orders mods and switches them (except the ones switched off in the manager). The patched game is
  built into `<profile>/UnderRailWorks/UnderRailWorks.cache`. `profile.sh` (Linux paths), `PATHS=wine profile.sh`
  (`Z:/home/...`, as both managers pass them) and `PACKAGES=<package.sh output> PATHS=wine profile.sh` (the profile
  made from the real packages as the managers lay them out): 14, 14 and 15 checks (with the Steam helper answering
  and nothing of Works written into the game folder).
- `--vanilla`, or no launcher next to the start files (the game started from Steam after the manager left them
  there): the stock game. `vanilla.sh`, 9 checks (stock main menu, Wine's own mscoree in the game process, the
  stand-in put back).
- `package.sh` refuses a mod whose mod.json has no `id` (Works refuses such a mod too: a folder name is never an id), and
  the packages' READMEs say how to install with a manager.
- The player's settings are all in the profile's `UnderRailWorks/config/` (Works' own `UnderRailWorks.ini`
  and the mods' `<mod id>.ini`), its logs in `UnderRailWorks/`: each profile has its own. Gale's fork names
  the log (`UnderRailWorks/UnderRailWorks.log`) and the config folder (`UnderRailWorks/config`).
- **A manager must keep `UnderRailWorks/config/` when it updates or uninstalls the loader package**: it is the only
  folder of Works' the package doesn't ship, and it holds every setting the player made (Works' and every mod's).
  Everything else in `UnderRailWorks/` may be replaced (the cache is rebuilt, the logs are only logs). Both prepared
  branches below still replace the whole folder; the change each needs is listed with it.

## The prepared branches

Each is a clone of the upstream repository with one local branch on top of its default branch, in the maintainer's
local clones only (rebase onto the current default branch before submitting). To submit: fork the repository on
GitHub, then in the clone `git remote add fork git@github.com:<you>/<repo>.git && git push fork <branch>` and open
the PR from the fork, with the description below. Without the maintainer's clone: clone the upstream repository, make
a branch from its default branch, and make the changes each section lists.

### 1. ecosystem-schema: UnderRail and the `underrailworks` loader

- Repository: <https://github.com/thunderstore-io/ecosystem-schema>, local
  branch **`underrail`** (2 commits).
- `games/src/models.ts`, `schema/packageLoaders.ts`, `schema/defaults.ts`: the loader value `underrailworks`
  (name "UnderRailWorks", no install rules), as MIO's was added. `games/misc/modloader-packages.yml`:
  `Rhiyo-UnderRailWorks`, root folder `""`.
- `games/data/underrail.yml`: label `underrail`, Steam 250520 and `other` (GOG copies), folder `Underrail`,
  `underrail.exe`, no data folder, the default categories, no assets yet (`iconUrl: null`; staff provide them).
- Tested: a Python copy of the schema's zod validator (a local script, not in the repo).
  Not run: the repo's own `yarn run validate` / `yarn test` (no node where it was prepared).

PR description draft:

> **Add UnderRail and the UnderRailWorks package loader**
>
> UnderRail (Stygian Software, Steam 250520, also on GOG) for the community requested in #game-requests.
> Its mods run on UnderRailWorks (https://github.com/Rhiyo/UnderRailWorks), which gets its own loader value,
> `underrailworks`, as MIO and BepisLoader did: the manager puts the loader into `<profile>/UnderRailWorks` with its
> three start files at the profile root (copied into the game folder at launch), mods into
> `<profile>/mods/<Team-Package>/`, and starts the game with `--works-root`/`--mods-path` (or `--vanilla`).
> The loader package is registered as `Rhiyo-UnderRailWorks`. The r2modman and Gale support is ready in PRs of
> their own. No assets yet.

### 2. r2modman: the loader's installers and launch

- Repository: <https://github.com/ebkr/r2modmanPlus>, local
  branch **`underrailworks-loader`** (2 commits), modelled on MIO's loader (#2284).
- `src/installers/UnderRailWorksInstaller.ts`: the loader package into `UnderRailWorks/` plus the start files at the
  profile root; uninstall removes both. Mods: MIO's mod.json installer (`mods/<Team-Package>/`, `*.old` toggling).
- `src/r2mm/launching/instructions/instructions/loader/UnderRailWorksGameInstructions.ts`: modded
  `--works-root <profile>/UnderRailWorks --mods-path <profile>/mods` (`Z:` + real path on Linux), vanilla `--vanilla`.
- `ModLinker.ts`: `underrailworks` excluded (the profile's UnderRailWorks folder isn't copied into the game).
- `ecosystemTypes.ts`, `ecosystemJsonSchema.json`, `registry.ts`, `PlatformInterceptorImpl.ts`, `GameInstructions.ts`:
  the new loader value. UnderRail's game entry comes with the next schema sync, as for other games.
- Tests added (vitest): `test/vitest/tests/unit/Installers/ModLoader/UnderRailWorks.Tests.spec.ts`, two cases in
  `GameInstructions/GameInstructionGenerator.ts.spec.ts`, one in `ModLinker/ModLinker.spec.ts`. **Not run**: no node
  where it was prepared. Before submitting: `pnpm install && pnpm test && pnpm typecheck` (needs node 22 + pnpm, see the
  repo's mise.toml).
- Not done: "Copy log to clipboard" for this loader (the log is now in the profile, `UnderRailWorks/UnderRailWorks.log`).
- **Change still needed (not made in the branch):** in `UnderRailWorksInstaller.ts`, install/update must
  copy the package's `UnderRailWorks/` into `<profile>/UnderRailWorks` without deleting `<profile>/UnderRailWorks/config/`
  (remove the old files except `config/` before copying, or copy over), and uninstall must remove the package's files
  and the start files but leave `<profile>/UnderRailWorks/config/`; add a unit test for each (a `config/x.ini`
  surviving an update and an uninstall). Mention it in the PR description ("the player's settings in
  `UnderRailWorks/config/` survive updates and uninstalls").
- The 2nd commit: the package's layout is the manual install's (start files at its root, an
  `UnderRailWorks/` folder); the installer copies that folder and puts the start files at the profile root only.

PR description draft:

> **Implement UnderRailWorks modloader installers (UnderRail)**
>
> Adds the `underrailworks` package loader (ecosystem-schema PR #…) for UnderRail's mod loader UnderRailWorks
> (https://github.com/Rhiyo/UnderRailWorks), following the MIO loader:
> - The loader package's `UnderRailWorks` folder goes into `<profile>/UnderRailWorks`; its three start files
>   (`mscoree.dll`, `underrail.exe.config`, `UnderRailWorks.Start.dll`, at the package's root) to the profile root,
>   so ModLinker copies them into the game folder. Under Proton, Wine loads that `mscoree.dll` from the game folder without a DLL override.
> - Mods are folders with a `mod.json`, installed like MIO's into `mods/<Team-Package>/`; disabling renames to `*.old`,
>   which UnderRailWorks shows as switched off in the mod manager.
> - Modded: `--works-root <profile>/UnderRailWorks --mods-path <profile>/mods` (Z: paths under Proton). Vanilla:
>   `--vanilla`; the start files left in the game folder then start the unmodded game (also when the game is started
>   from Steam directly).
> - ModLinker doesn't copy the profile's `UnderRailWorks` folder into the game folder.
>
> Tests for the installers, the launch arguments and ModLinker are included.

### 3. Gale: the same for Gale

- Repository: <https://github.com/Kesomannen/gale>, local
  branch **`underrailworks`** (2 commits; the 2nd: the current package layout, log and config paths).
- `src-tauri/src/profile/install/installers/underrail_works.rs`: `UnderRailWorksInstaller` (package into
  `UnderRailWorks/`, start files to the profile root, which Gale copies into the game folder before a modded launch)
  and `UnderRailWorksModInstaller` (the shallowest folder with `mod.json` into `mods/<Team-Package>/`, `*.old`
  toggling), with unit tests.
- `src-tauri/src/game/mod_loader.rs`: `ModLoaderKind::UnderRailWorks` (loader package `Rhiyo-UnderRailWorks`, log
  `UnderRailWorks/UnderRailWorks.log` and config folder `UnderRailWorks/config` in the profile, no proxy DLL). `src-tauri/src/profile/launch/mod_loader.rs`: the arguments
  (`Z:` paths under Proton, `--vanilla`). `src-tauri/games.json`: UnderRail (Steam 250520). `src/lib/types.ts`,
  `src/lib/util.ts`: the loader in the frontend (modpacks supported).
- **Change still needed (not made in the branch):** in `underrail_works.rs`, `UnderRailWorksInstaller`'s
  install (and so an update) must not delete `<profile>/UnderRailWorks/config/` before it extracts the package, and its
  uninstall must leave `config/` (remove the package's files and the start files only); add a case to its unit tests
  (a `config/x.ini` kept through an update and an uninstall). If Gale's config view (the config folder it is told
  about in `mod_loader.rs`) edits files there, that already points at the right folder.
- Tested: `cargo test --lib` in `src-tauri`: 61 passed (again after the layout change), 6 of them new (both installers on real zips, the launch
  arguments with Proton and vanilla, the games.json entry). Needs an empty `build/` folder next to `src-tauri` for
  Tauri's compile-time check (not committed). Not run: the frontend (`pnpm check`, no node here), a real Gale launch.

PR description draft:

> **Add UnderRail (UnderRailWorks loader)**
>
> Adds UnderRail (Steam 250520) with its mod loader UnderRailWorks (https://github.com/Rhiyo/UnderRailWorks),
> Thunderstore community `underrail`:
> - The loader package (`Rhiyo-UnderRailWorks`) is extracted into `UnderRailWorks/` in the profile, and its three
>   start files also to the profile root, so they're copied into the game folder at launch (Wine loads that
>   `mscoree.dll` from the game folder without a DLL override).
> - Mods: the folder holding `mod.json` goes into `mods/<Team-Package>/`; toggling renames to `*.old`, which
>   UnderRailWorks shows as switched off in the manager.
> - Launch: `--works-root <profile>/UnderRailWorks --mods-path <profile>/mods` (Z: paths under Proton), vanilla
>   `--vanilla` (the start files in the game folder then start the unmodded game).
>
> Unit tests for both installers are included.

## Draft #game-requests post

> **UnderRail** (Stygian Software, 2015; Steam 250520, also on GOG). Isometric turn-based RPG on .NET / XNA.
>
> **Modding today:** data-file mods on Nexus (about 45), a few BepInEx 6 plugins, and UnderRailWorks
> (<https://github.com/Rhiyo/UnderRailWorks>, MIT): an engine upgrade (64-bit .NET 10 + FNA, any resolution) and a
> mod framework with its own loader, API, Mods screen and settings, released with three mods (Wall Vision,
> HUD Layout, Movable Windows). We'd publish Works and its mods on Thunderstore, with more from other authors as the
> API grows.
>
> **Install layout:** Works installs by copying its files into the game folder (three small start files start it;
> the game's own files are never changed); mods are folders, `Mods/<Name>/` with a `mod.json`. For mod managers,
> Works runs from a profile: `--works-root <profile>/UnderRailWorks --mods-path <profile>/mods`, with the start files
> copied into the game folder (Proton needs no DLL override), and `--vanilla` for an unmodded start.
>
> **Ready to submit:** an ecosystem-schema entry (label `underrail`) with its own loader value `underrailworks`
> (like BepisLoader and MIO), and matching r2modman and Gale changes with tests. A site-only community is fine to
> start with if the loader needs more review.
>
> **Contact:** the UnderRailWorks GitHub (issues).
