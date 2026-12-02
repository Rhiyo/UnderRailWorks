---
name: works-install
description: Build UnderRailWorks and install it (and the changed mods) into the developer's Steam copy of UnderRail (and any other game copy they keep, set in GAME), with the game closed, keeping every setting - the one-folder layout (start files + UnderRailWorks\), config\<mod id>.ini, never replacing a mod's folder. Use after any change to Works or a mod (the developer wants every change installed unless told not to), or when asked to install, update or check what's installed.
---

# Installing into the Steam game

The developer wants every change to Works or its mods installed into their Steam game once it's built and tested,
without being asked, unless they said not to. Also into any other game copy they keep (for example a second copy
used to join their own co-op games; ask where it is, it has no fixed path), the same way. Say in your reply what was
installed where.

## The layout (the Mod Installation Method, docs/internal/install-method.md)

```
<game>/underrail.exe                    the stock exe: never changed, never copied over
<game>/underrail.exe.config, UnderRailWorks.Start.dll, mscoree.dll    the start files (beside the exe, nowhere else)
<game>/UnderRailWorks/                  everything else of Works', and what it writes:
    config/UnderRailWorks.ini           Works' settings (the developer's: never overwrite or delete; an older install's
                                        UnderRailWorks/UnderRailWorks.ini is moved here at the first start)
    config/<mod id>.ini                 every mod's settings and key bindings (the developer's: never touch)
    UnderRailWorks.log, .old.log, UnderRailLauncher.log, UnderRailWorks.start.log
    UnderRailWorks.cache/               the patched game, rebuilt by the launcher when the game or Works changes
<game>/Mods/<Mod>/                      the mods; Mods/mods.ini = which are on and their order (the developer's)
```

A build (`dist/UnderRailWorks`) has the start files and the `UnderRailWorks` folder with no ini, logs, `config` or
cache in it, so copying it over an install keeps all of the developer's state.

## Steps

1. **The game must be closed**: `pgrep -aix underrail.exe` and `pgrep -af UnderRailLauncher` (Linux; on Windows,
   Task Manager or `tasklist | findstr /i "underrail UnderRailLauncher"`). If the developer's game runs (under Proton a
   process whose prefix is the game's, `$REAL_PFX`, i.e. `steamapps/compatdata/250520`, or one in another copy of
   theirs), don't install: say so and do it later. Test runs (prefixes under `$CACHE/runs/`, default
   `~/.cache/underrail-test/runs/`) are not the developer's game, but never install into a copy a run is using.
   `./build.sh install` and `tools/install.sh` refuse while any UnderRail process runs, test runs included: wait.
2. **Build** (if not already, with the tests that cover the change passed): `nice -n 19 ./build.sh`.
3. **Works into Steam**: `./build.sh install` does build + install in one go (into `GAME` from `.env`, default
   `~/.local/share/Steam/steamapps/common/Underrail`); with a fresh build already there:
   ```bash
   tools/install.sh                  # into GAME; tools/install.sh <game folder> for another copy
   ```
   It copies the start files and the `UnderRailWorks` folder in as a player does (over what's there, nothing of the
   developer's removed; files earlier dev builds shipped and this one doesn't, the patcher program and `linux/`, are
   removed) and the shipped mods into `Mods`. The launcher builds the patched game at the next start. There is no
   installer program: Works is installed by copying files.
4. **The mods**, copied **over** their installed folders, never deleting or replacing a folder:
   ```bash
   mkdir -p "$GAME/Mods"; cp -r dist/mods/. "$GAME/Mods/"                 # the shipped mods (tools/install.sh does this)
   cp -r build/Mods/<Example>/. "$GAME/Mods/<Example>/"                   # an example the work was about
   ```
   Examples only when the work was about them or the developer has them installed (check `ls "$GAME/Mods"`; e.g.
   Noisemaker); never test mods (tools/testmods: WorksTest, probes).
5. **Another game copy** the developer keeps, if any: `tools/install.sh <that copy's folder>`. It has its own
   `config\` (Works' `UnderRailWorks.ini` and the mods') and `Mods\mods.ini`: keep them as they are.
6. **Check**: `md5sum dist/UnderRailWorks/UnderRailWorks/UnderRailWorks.dll "$GAME/UnderRailWorks/UnderRailWorks.dll"`
   match (install.sh checks it too and says what it installed); the three start files are beside `underrail.exe`.

## Never

- Never `rm -rf` a mod's folder or the `UnderRailWorks` folder to "install clean": the developer's settings, logs and
  files a mod keeps would go. (Mods' settings are in `config\`, but older ones kept `settings.ini` in their folder,
  which Works moves over at their first use.)
- Never copy `dist/` into the game while the game runs, never into the player's Proton prefix, and never replace
  `underrail.exe` (Steam's file check and the stock game must see the original).
- Never install an experiment (a worktree's build, a debugging build) into the Steam game: make a test copy for that
  (`tools/smoketest/gamecopy.sh`, the run-underrail skill).
- Never uninstall Works from the developer's game unless asked.

## Undo

The previous build is whatever the last commit's build was: check it out (a worktree), build, install the same way.
Uninstalling is deleting the three start files and the `UnderRailWorks` folder (with Works' and the mods' settings in
`config\`): only on the developer's request.
