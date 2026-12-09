# Thunderstore

**Where things stand (Dec 2026):**
- UnderRail's community exists, site-only: <https://thunderstore.io/c/underrail/> (live schema entry
  `games/data/underrail.yml` in ecosystem-schema: `r2modman: null`, Steam only, no loader).
- No mod manager (r2modman, the Thunderstore Mod Manager, Gale) lists UnderRail, and the site's "Install with Mod
  Manager" button can't work for it. Players use **Manual Download**; the package READMEs say so (package.sh).
- One-click installs need three PRs, pushed to Rhiyo's forks as branch `underrailworks` (Dec 9 2026), not yet
  opened: the schema's loader and UnderRail's r2modman block, r2modman's support, Gale's support ("The PR branches").

**Packages** (team `Rhiyo`; names are permanent, Thunderstore shows `_` as a space; the table is `PACKAGE` in
package.sh, the only place they're set):

| Mod id (`mod.json`, `Mods/<id>/`) | Package | Suggested categories |
|---|---|---|
| UnderRailWorks | `Rhiyo-UnderRailWorks` | Libraries, Tools, AI Generated |
| WallVision | `Rhiyo-Wall_Vision` | Mods, AI Generated |
| HudLayout | `Rhiyo-HUD_Layout` | Mods, AI Generated |
| MovableWindows | `Rhiyo-Movable_Windows` | Mods, AI Generated |

package.sh refuses every other zip (Coop included). A mod's dependency on Works is the version its mod.json `works`
names; one on another mod is that mod's newest release zip.

**A package version can't be changed or deleted once uploaded**, and only a higher version replaces it. A mistake
found after upload (layout, manifest, description, icon) costs a release number: a new Works or mod release
everywhere, not only on Thunderstore. So check the packages **before** the GitHub release is published.

The steps, in this order:

1. **The team:** create `Rhiyo` on thunderstore.io before anything else (team names are unique and permanent).
2. **Check Works' package before releasing it:** at the commit to release, `./build.sh`, then zip the build as the
   release would be (`cd dist && zip -qr <scratch>/rel/UnderRailWorks-X.Y.Z.zip UnderRailWorks`) and run
   `REL=<scratch>/rel OUT=<scratch>/ts tools/thunderstore/package.sh`. Check its output: the manifest in
   <https://thunderstore.io/tools/manifest-v1-validator/>, the README in <https://thunderstore.io/tools/markdown-preview/>,
   the zip's layout (`unzip -l`). Then `release.sh`.
3. **The same for each mod:** `DRY_RUN=1 release-mod.sh <Mod> "notes"` (after Works' release, so its `works` is the
   released version), package.sh over `dist/release`, check; then the real `release-mod.sh`.
4. **Package and upload:** `tools/thunderstore/package.sh --from-github` writes
   `dist/thunderstore/<Team>-<Package>-<version>.zip`. Upload each on thunderstore.io, community UnderRail,
   UnderRailWorks first (the mods depend on it), with the categories above. **Every package gets `AI Generated`**:
   Thunderstore's global rules say "A package with AI generated assets or code should be given the `AI Generated`
   category if such a category exists in the community the package was uploaded to." UnderRail's community has it.
5. **Schema edit, r2modman PR, Gale PR** (below). r2modman's game list comes from the schema, so its PR needs the
   schema edit; Gale keeps its own game list, so its PR can go in any time. When a manager supports UnderRail, edit
   the package READMEs on the site (no new version needed) to bring back the manager install, with this line:
   "Uninstalling in the manager leaves three small start files in the game folder (they start the unmodded game);
   delete them to remove Works completely."

Icons: the UnderRailWorks package gets the logo (`assets/logo/logo-256.png`); a mod's package gets the mod's own logo
(the picture its mod.json `icon` names, else `icon.png` in its folder: what the Mods screen shows), else a 256x256 PNG
in `icons/<mod id>.png`, else a lettered placeholder from `make-icons.py`. package.sh stops when the icon isn't a
256x256 PNG. Works' package also carries `CHANGELOG.md` (the page's Changelog tab).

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
- `package.sh` refuses a mod whose mod.json has no `id` (Works refuses such a mod too: a folder name is never an id).
- The player's settings are all in the profile's `UnderRailWorks/config/` (Works' own `UnderRailWorks.ini`
  and the mods' `<mod id>.ini`), its logs in `UnderRailWorks/`: each profile has its own. Gale's fork names
  the log (`UnderRailWorks/UnderRailWorks.log`) and the config folder (`UnderRailWorks/config`).
- **A manager must keep `UnderRailWorks/config/` when it updates or uninstalls the loader package**: it is the only
  folder of Works' the package doesn't ship, and it holds every setting the player made (Works' and every mod's).
  Everything else in `UnderRailWorks/` may be replaced (the cache is rebuilt, the logs are only logs). Both prepared
  branches below still replace the whole folder; the change each needs is listed with it.

## The PR branches

Branch `underrailworks` in <https://github.com/Rhiyo/ecosystem-schema>, <https://github.com/Rhiyo/r2modmanPlus> and
<https://github.com/Rhiyo/gale>, one squashed change each on the upstream default branch of Dec 9 2026 (rebase before
opening if upstream moved). Open the schema PR first; the r2modman PR depends on it, Gale's doesn't. Descriptions are
kept short, like the other loader PRs there (GDWeave, Rivet, MIO).

- **ecosystem-schema** (<https://github.com/thunderstore-io/ecosystem-schema>): the `underrailworks` loader
  (`models.ts`, `defaults.ts`, `packageLoaders.ts`, `Rhiyo-UnderRailWorks` in `modloader-packages.yml`, as MIO's
  8bf07af) and an `r2modman` block in the live `games/data/underrail.yml` (Steam 250520 + `other`, `underrail.exe`,
  no data folder). A game's r2modman block for a loader r2modman hasn't shipped gets reverted (MIO: #469, restored in
  #498), so staff may merge the loader first and the block after r2modman's release. Checked: `yarn run validate`,
  `yarn lint`, `yarn test`.
- **r2modman** (<https://github.com/ebkr/r2modmanPlus>), modelled on MIO's loader (#2284):
  `src/installers/UnderRailWorksInstaller.ts` (the package's `UnderRailWorks/` into the profile item by item, keeping
  its `config/` through updates and uninstalls; the start files to the profile root), `UnderRailWorksGameInstructions.ts`
  (`--works-root`/`--mods-path`, `Z:` paths on Linux, `--vanilla`), the loader value in `ecosystemTypes.ts`,
  `ecosystemJsonSchema.json`, `registry.ts`, `PlatformInterceptorImpl.ts`, `GameInstructions.ts`, `ModLinker.ts`
  (exclusion), and tests. Checked: `pnpm typecheck`; the UnderRailWorks and GameInstructions tests pass. Upstream's
  own suite has 36 failing tests on Linux with or without this change; the ModLinker tests are Windows-only. Setup
  needs `pnpm exec quasar prepare` after `pnpm install`.
- **Gale** (<https://github.com/Kesomannen/gale>): `src-tauri/src/profile/install/installers/underrail_works.rs`
  (loader and mod installers; toggle/uninstall leave `UnderRailWorks/config/`), `game/mod_loader.rs`,
  `profile/launch/mod_loader.rs`, `games.json`, `src/lib/types.ts`, `src/lib/util.ts`. Checked: `cargo test --lib` (62
  pass; needs an empty `build/` next to `src-tauri`), `pnpm check` (after `pnpm exec paraglide-js compile --outdir
  src/lib/paraglide`).
- Not tested: a real r2modman or Gale run installing Works and launching the game.
