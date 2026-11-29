# Thunderstore

UnderRail has no Thunderstore community yet. Getting there, in order:

1. **Request the community** (done by a person, on Discord): <https://discord.thunderstore.io/>, channel
   `#game-requests`, following the post guidelines next to "New Post". Draft post below. Thunderstore staff add
   the game to their ecosystem schema (<https://github.com/thunderstore-io/ecosystem-schema>,
   `games/ADD_GAME.md`) and announce it in the channel.
2. **Make a Thunderstore team** (the namespace packages are uploaded under) on thunderstore.io. `package.sh` uses
   `TEAM=Rhiyo` unless told otherwise.
3. **Release on GitHub first** (`release.sh`, then `release-mod.sh` per mod): their zips in `dist/release` are what
   gets packaged.
4. **Package and upload:** `TEAM=<team> tools/thunderstore/package.sh` writes `dist/thunderstore/<Team>-<Name>-<version>.zip`;
   upload each on thunderstore.io (UnderRailWorks first: the mods depend on it), picking categories there.

What players get then: the packages on the website, installed by hand like the GitHub zips (each package's README
says how). **One-click installs from r2modman / Gale / the Thunderstore Mod Manager** need more: the schema's
`packageLoader` decides how a manager launches the game, and none of its values (bepinex, melonloader, ..., `none`)
passes Works its folders. Resonite's BepisLoader got its own value (`bepisloader`) plus launcher support in r2modman.
UnderRail would need the same: a loader value whose launch passes `--works-root <profile>/UnderRailWorks --mods-path
<profile>/mods`, with the start files in the game folder (`mscoree.dll`, `underrail.exe.config`,
`UnderRailWorks.Start.dll`: src/Start; every Works install has them since Nov 30 2026, and Proton needs no override
for them; tested by tools/smoketest/profile.sh). That's a later step, with the r2modman and Gale maintainers.

Icons: `make-icons.py` draws lettered placeholders; a real 256x256 PNG in `icons/<Name>.png` replaces one.

## Draft #game-requests post

> **UnderRail** (Stygian Software, 2015; Steam 250520, also on GOG). Isometric turn-based RPG on .NET / XNA.
>
> **Modding today:** data-file mods on Nexus (about 45), a few BepInEx 6 plugins, and UnderRailWorks
> (<https://github.com/Rhiyo/UnderRailWorks>, MIT): an engine upgrade (64-bit .NET 10 + FNA, any resolution) and a
> mod framework with its own loader, API, Mods screen and settings, released with three mods (Wall Vision,
> HUD Layout, Movable Windows). We'd publish Works and its mods on Thunderstore, with more from other authors as the
> API grows.
>
> **Install layout:** Works installs by copying its files into the game folder (small start files start it; the game's
> own files are never changed); mods are
> folders, `Mods/<Name>/` with a `mod.json`. Works already reads `--mods-path <folder>` and `--works-root <folder>`
> so a manager can keep profiles outside the game folder. For a start, a site-only community is enough (manual
> downloads); mod manager support would need its own loader entry, which we can help with.
>
> **Contact:** the UnderRailWorks GitHub (issues).
