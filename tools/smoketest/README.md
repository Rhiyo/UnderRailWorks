# In-game tests (tools/smoketest)

Each script starts the game through the run-underrail skill's scripts (headless, muted, a throwaway Proton prefix,
no Steam), drives it with WorksTest's `wt.*` console commands (tools/testmods/WorksTest) and checks
`UnderRailWorks.log`. Run one after `./build.sh`, **by absolute path**, under `nice -n 19`; it ends with
`<name> test: N passed, M failed` and exits 0 only when nothing failed. How to write, run and read them: the
`works-test` skill (`.claude/skills/works-test/SKILL.md`).

Runtimes are wall-clock times of single runs on a fast desktop machine, measured when 3 scripts
ran at once; *est.* = not measured, estimated from the games it starts. "Games" counts the game
starts (in turn unless "at once"). Co-op scripts using `coophost` also make a first run to export the joiner's
character when it isn't cached yet (`prepared/` in the run-underrail skill's cache folder, kept while the save and
WorksTest are the same).
Scripts that load a game copy the save `SAVE`: the name of a save folder in your own game's `Saves` folder
(`My Games/Underrail/Saves` in the Proton prefix `REAL_PFX`, see `.env.example`), only copied, never written. The
scripts have no default: set `SAVE=<a save of yours>` in your `.env` (see `.env.example`) or the environment, e.g.
`SAVE=mysave nice -n 19 /path/to/UnderRailWorks/tools/smoketest/smoke.sh`; a script stops with a message when it is unset or the save is missing. They expect a save in South Gate
Station early in the game (many checks use Waylon, the station's medical computer and its north exit).

**Linux only for now** (Proton, gamescope, the PipeWire/PulseAudio muter): on Windows there is no runner yet; test by
hand in the game and say which scripts weren't run.

**Which scripts to run:** `tools/smoketest/affected.sh` (no game started) prints the scripts a change needs; run only
those (the works-test skill: drafts, budget, release gate).

| Script | Covers | Games | Runtime | Release gate |
|---|---|---|---|---|
| `smoke.sh` | the API areas mods use most (items, gear, containers, doors, XP, feats, statuses, equipment, camera, areas, markers, stats, export and clones, merchants, spawning, combat and deaths, translations, cross-mod calls, hook order, save data through a save and load, named scripts through the game's table and `pexecjoblet`); the loader's refusals; `works.gamecode check`; every example mod loaded | 1 | 2:15 | core (dev builds too); every mod release |
| `examples.sh [--since <ref> \| --all] [--list]` | every example (`examples/`, all of them, startsOff ones switched on) and released mod against this build: each loads with no error, warning or refusal and registers what its main feature needs (`wt.modreg`: hooks and content; a `REG` line per mod, a new mod without one fails); its main feature is played only for the mods using an API member changed since `<ref>` (default the last release tag; `affected.sh --members` against `build/example-use.txt`), whose own files changed, or all when the test changed (it prints which and why; `--list` only prints that), by a log line or console result: quests and items by their full ids, placements, recipes, statuses, prices, damage and XP settings, a fight (marks, bounties, grudges, summaries, treatment), drawing (Hologram, Lantern), the dialog patches by node GUID, keys that open windows, Movable Windows (the inventory dragged by its title bar with the real mouse, StaysOpen) and HUD Layout (a part dragged in arrange mode, kept in `config\HudLayout.ini` and after the HUD is rebuilt); what only a person can judge is in each example's README | 1 | 5:30 | core (dev builds too); every mod release |
| `passthrough.sh` | with no mods the game's logic is stock: Works' Harmony patches against `passthrough-patches.txt`, and the same seeded session with and without patches | 3 | 2:30 | core |
| `loader.sh` | the loader's rules: save guard for mods from memory, Harmony ids, Works' patches put back after `UnpatchAll`, native DLLs, what in Mods isn't a mod, the Mods button's problem count, mods built against XNA | 1 | 0:41 | when changed |
| `bepinex.sh` | mods made for the stock game (docs/BepInEx.md): test plugins built from `bepinex/*.cs` as stock-game plugins are (32-bit, BepInEx 6 + HarmonyX names): two plugin classes in one DLL, `Config.Bind` and the `.cfg`, `HarmonyInstance`, `PatchAll(Type)`, `CreateAndPatchAll`/`UnpatchSelf`, `Assembly.Location` (its file, the game's `underrail.exe`), a log listener, a .NET Framework-only method left out, `[BepInDependency]` on a plugin in the same folder (one shared copy), an unsupported HarmonyX member refused by name, a launcher exe run once with its game start answered | 1 | ~1:00 | when changed |
| `contexts.sh` | mods' load contexts: two mods shipping different builds of one library each run their own; a mod referencing another's DLL runs against its current code after a reload and after switching off and on, line numbers after a reload (.pdb); a game method patched by Works and a mod: logged and on the mod's card; two mods using one text, quest id, pack variable, feat key and named script (also a game script's name) (the later wins and the other comes back; refused quest and feat on the card); a content pack's mistakes reported at load (BadPack); no data overlay rewrite without data mods | 1 | 0:35 | when changed |
| `hooks.sh` | the hooks' contract: a veto sticks, -ing events on the code paths, Remove for callback registrations, 10 failures in a row switch a handler off (Mods button, notice, card) | 1 | 0:34 | when changed |
| `menus.sh` | `MainMenu.AddButton`, the new-game screen's Mods tab (`NewGamePage.Choice`), `EscapeMenu.AddButton` (no tooltip), a tooltip in a window the game closes (`wt.staletip`: none after it closed) | 2 | 1:07 | when changed |
| `log.sh` | `UnderRailWorks.log`: header, levels, the ini migration, `.old.log`, `LogConsole`, `WorksLog.Written` | 2 | 1:30 *est.* | when changed |
| `plumbing.sh` | low-level members: switching mods on/off, profiles, translation-only mods, `Commands.Running`, data files, textures, icons, saves | 1 | 1:30 *est.* | when changed |
| `kfixes.sh` | a code review's fixes (switching on with requirements, profiles, StockLines recursion, statuses) | 1 | 0:52 | when changed |
| `fixes.sh` | behaviour fixed once, kept fixed (Containers.Opened after a cancel, despawned placements, quick slot asks Equipping) | 1 | 0:50 | when changed |
| `actors.sh` | feats, shots, notice, mod abilities, spawning with sides, traps, mod skills for any character | 1 | 0:50 | when changed |
| `attacks.sh` | attack details in the damage hooks (attacker, weapon, ammunition) | 1 | 0:49 | when changed |
| `rolls.sh` | status stacks and ticks, loot rolls (`Loot.Rolling`), store loads (`Stores.Loading`) | 1 | 0:41 | when changed |
| `dialogcraft.sh` | node-level patches of a stock dialog (`DialogPatch.StockLines`), a recipe whose result the mod's code makes, quest names in the game's own data (dotted ids, plain names resolved by Works; QuestShort) | 1 | 1:03 | when changed |
| `cleanups.sh` | `Notify.Log`, `Sound.Remap`, content packs' dialog `change`, outlines (an API cleanup pass) | 1 | 1:20 | when changed |
| `extras.sh` | sound handles, the tile-extras hook, per-object light, content-pack extensions | 1 | 1:16 | when changed |
| `noise.sh` | noises and investigations (`Ai.Investigate`, `Stealth.MakeNoise`) with the Noisemaker example | 1 | 4:21 | when changed |
| `modzone.sh` | a save made inside a mod's zone (`Zones.Add`, the test mod ModZone): its `UnderRailWorks.json` records the zone's mod; with the mod switched off the Load Game screen's red "Made in ..." line and the question before Load | 1 | 1:30 | when changed |
| `resave.sh` | the stock game (no Works) playing a save made with mods and quicksaving over it: a pack item worn, a mod feat and save data, all back when Works loads that save (its UnderRailWorks.json deleted by the stock game; the copy inside the save restores it). Needs check-saves.sh's stock game copy | 3 (one at a time) | 2:30 | when changed |
| `slots.sh` | mods' equipment slots (`EquipmentSlots`, `Ui.ItemSlot`): worn, refused, on an NPC, through a zone change and save; the save as the stock game reads it | 1 | 1:30 *est.* | when changed |
| `newstate.sh` | new state made on .NET 10 (crafting, a purchase, a status, a trap, a fight, another zone, config.dat), each saved and loaded by the stock game's loader | 1 | 2:00 *est.* | when changed |
| `drawing.sh` | the drawing API Wall Vision uses: every drawing event and handle (`wt.drawprobe`), each effect, a failing drawing handler switched off; Lantern and Hologram; screenshots | 1 | 2:45 | core (also at 3840x2160, UI 200%: Wall Vision is a released mod); Wall Vision releases |
| `ui.sh` | interface widgets with the real mouse: `Ui.Draggable` (a window dragged by its title bar: `Moved`, where it ends up; a press on its body doesn't move it) | 1 | 1:00 *est.* | when changed |
| `sdk.sh` | a modder's first mod as docs/FirstMod.md walks it: the shipped template (`UnderRailWorks\sdk\template`, net10.0) built with `dotnet build`, loaded in game (Load, GameLoaded with save data, its settings file), then rebuilt while the game runs and hot-reloaded (`HotReload=1`) | 1 | 1:10 | when changed |
| `nomods.sh` | a copy-only install with no mods: Works' own interface and features start, the Mods folder made; FNA3D used the D3D11 driver (FNA's own `FNA3D Driver` line and Works' `graphics:` line) | 1 | 1:00 *est.* | core |
| `layout.sh` | an install by copying: the patched game built at the first start, nothing beside the game moved or removed, a mod's settings from `config\` (not a `settings.ini` in its folder); a dead or hanging Steam helper | 2 + 2 helper runs | 2:30 *est.* | when changed |
| `patchers.sh` | mod.json `entry` and `patcher` mods (preloader patchers, a failing one left out), the stock metadata tokens | 3 | 2:30 *est.* | when changed |
| `profile.sh` | Works and mods in a mod manager's profile (`--works-root`, `--mods-path`; `PATHS=wine`, `PACKAGES=` for package.sh's zips) | 1 | 1:00 *est.* | when changed |
| `msnet.sh` | what Windows runs on .NET Framework, on **Microsoft's .NET Framework 4.8 and XNA 4.0 in a Wine prefix** (Wine Mono is more lenient, and Wine never reads `underrail.exe.config`): a probe that Microsoft's CLR is the one running; RefCheck against its real framework files (Start.dll, Steam helper); the Steam helper answering piped commands; the stock game's menu; Works through `underrail.exe.config` + `UnderRailWorks.Start.dll` with no stand-in `mscoree.dll` (a new game made, saved, loaded, saved again, a key binding changed); those saves and config.dat in the stock loader (StockCheck, 0 failed) and in the stock game (Resume Last Saved, F5, the changed key); the unsupported-version fallback in the same process. Needs no save of yours, but its prefix: `msnet.sh --setup` once (about 2 GB, 6-15 min, winetricks + xvfb-run; `MSNET_PFX`). Phases can be run alone (`msnet.sh tools`: no game). Exit 3: no prefix | 4 | 4:46 | core (a release stops without the prefix; a dev build runs it when the prefix exists) |
| `vanilla.sh` | the start files starting the stock game: `--vanilla`, and start files left by a mod manager without Works | 2 | 1:00 *est.* | when changed |
| `unpatchable.sh` | a game version Works can't patch (the known-builds gate; a game name Works uses missing: told once per version, the stock game starts, its menu reached and a save loaded and quicksaved; a second start not told again), an unknown exe of a supported version (patched, noted), a cache that can't be written, a crash's message, a crash from a mod's own Harmony patch (the mod named) | 8 | 3:00 | when changed |
| `steam.sh` | the Steam helper **with Steam** (`WITH_STEAM=1`, Steam running): InitSteam answers 1 beside the start files | 1 | 1:00 *est.* | when changed |
| `coop.sh` | Co-op: hosting a saved game, refusals (single-player save, mod mismatches), a joiner as Mira, turns, travel | 5, up to 3 at once | 4:30 | when working on Co-op; Co-op releases |
| `coop-midfight.sh` | a joined character in a fight; a save mid-fight loaded without the joiner | host + joiner | 2:30 | when working on Co-op; Co-op releases |
| `coop-create.sh` | a joiner makes a new character in the game's creation (`CharacterCreation.Accepting` cancelled): sent to the host, back to the lobby | 3 at once | 2:00 | when changed |
| `coop-intro.sh` | a new co-op game from the Rules screen to the intro; the intro conversation for host and joiner; Skip intro | host + joiner | 2:15 | when changed |
| `coop-online.sh` | Co-op through a store lobby (Works' `Online`, the test store) | host + joiner | 1:30 | when changed |
| `coop-items.sh` | a joiner's gear, use, drops and bags done by the host; trigger tiles' bookkeeping on the joiner's copy (no "Trigger proxy" errors) | host + joiner | 4:30 | when changed |
| `coop-loot.sh` | a joiner looting a container in the host's world | host + joiner | 2:07 | when changed |
| `coop-shop.sh` | a shared shop; a race between the host's gift and the joiner's own change | host + joiner | 2:55 | when changed |
| `coop-talkshop.sh` | barter from a conversation a joiner started (the game's Big Bret dialog on a spawned trader: the shop opens for everyone); a joiner dropping with the shop open; a joiner leaving mid-conversation (it stays with the host) and joining again; a conversation out of the host's sight drawn on both screens (sampled pixels), the host's view back after it | host + joiner (the joiner twice) | 4:00 *est.* | when changed |
| `coop-levelup.sh` | a joiner's level-up spent on the host by the screen's rules | host + joiner | 1:35 | when changed |
| `coop-fightgear.sh` | AP for gear changes in a fight, a joiner's move on their turn | host + joiner | 2:24 | when changed |
| `coop-down.sh` | downed players and game over (the host's death screen answers a real click on Load); an NPC walks over a downed player's tile; loading a save brings the joiner back; lasting damage (a test status ticking 5 damage) on a downed player outside a fight and through a fight's end: never kills, keeps them down until it stops, up once | host + joiner | 3:00 | when changed |
| `coop-locks.sh` | a joiner's lockpicking and hacking with real input on their own screen (the tool right-clicked, the lock clicked: done by the host as their character; the game's refusals told to them; a fusion cell recharging the Haxxor), a plain click on a locked container told to them in the game's words, and a real computer object opening its terminal for everyone (for the host's character; the joiner votes by click; the window back after their character is sent again mid-conversation) | host + joiner | 4:30 *est.* | when changed |
| `coop-together.sh` | the group kept together: the host's character put somewhere at once brings the joiner's (her walk called off, at once on her screen; into another area of the zone the world is sent again); a fight brings the far player to the one it started on (the joiner's fight, an enemy's, everyone near, a downed player); the zone's elevator (its conversation's transfer) with the joiner 20 tiles away takes everyone | host + joiner | 3:30 *est.* | when changed |
| `coop-lift.sh` | the Deep Caverns exit lift's scene (coop.scene "Dc_ElevatorAscends": Co-op's CoopGame.PlayScene) with host, joiner and a neutral worker on its platform: the worker killed, the joiner spared (Party.Safeguards), both arrive in cv-dc together | host + joiner | 2:00 | when changed |
| `coop-objects.sh` | the host's map changes (lock, light switch, removed object, a monitor's view) on the joiner's copy; traps laid during play copied and gone when disarmed, one disarmed by the joiner's real click on its copy; scenery a map job changes; a map character taken away | host + joiner | 1:50 | when changed |
| `coop-traps.sh` | traps and mines set off by walking onto them, as in single player: a joined character (its own order, one a real click) onto the host's bear trap, its own, an NPC's bear trap and frag mine; the host onto the joined character's frag mine (hers, not the host's); an NPC onto the joined character's bear trap; on the joiner's screen the copy goes, the hit is told, health follows | host + joiner | 6:10 | when changed |
| `coop-elevator.sh` | arriving by Station Alpha's elevator and what the joiner hears: a joined character's body has its own sheet's look with the host of the other gender (#24); two worlds sent a moment apart load the newer one on the joiner (#21); after the elevator to level 9 the joined character stands on a tile it can walk from (#20); the elevator's and a fight's sounds reach the joiner (#18); a map job's change to a nameless object reaches the copy | host + joiner | 4:00 *est.* | when changed |
| `coop-sync.sh` | the joiner's copy agrees with the host's game: the game speed is the host's (the joiner's Speed Up refused, the host's followed); two characters sent to one tile at once stand where the host has them on both screens, the door on the way alike; a door only the copy would open stays as the host has it; a joined character walks through closed doors only with its own player's "Automatically open doors" on (host and copy alike); the host's menus (Escape menu, character sheet) leave the world running with a joiner in it and pause with nobody joined; a joiner's unarmed attack drawn walking and striking on their own screen, and left where it struck on the host's; each player's action bar their own after a zone change | host + joiner | 3:00 *est.* | when changed |
| `coop-play.sh` | what a joiner sees and hears of the host's world: door and security camera sounds, light switches and the lights they power alike on both, a pistol's hit chance alike on both, XP gained in a fight shown at once, walks clicked onto or next to the host without a jump, a blue exit taken by the joiner brings everyone along, only the host's area sent to the joiner, the host's sheet exported during a zone change | host + joiner | 4:00 *est.* | when changed |
| `coop-expansions.sh` | expansions in co-op: greyed when a joiner lacks one, switched off on both | 4 | 3:36 | when changed |

Every script has its own run names, work folder and port (the co-op scripts each a fixed one), so any of them can run
beside any other.

The whole set is about 75 minutes of runs one after another; 3 at a time it takes
about half an hour: it runs only when the maintainer asks. **Release gate** (release.sh): "core" scripts always,
"when changed" ones when `affected.sh --release` names them (what changed since the last release; Co-op scripts only
when working on Co-op; never in Works' release gate while Co-op isn't released), plus `tools/check-release.sh` and `tools/savecheck/check-saves.sh --play`.
`affected.sh`, `affected.py` and `affected.map` here are the selector, `gamecopy.sh` a helper: none is a test.

Helpers here: `gamecopy.sh` (sourced: the test game copy with this build, the released mods and WorksTest;
`EXTRA_MODS`, `MODSET=all`; `buildcache` (the patched game without a start); `coophost` for co-op scripts), `coopsave.py` (makes a co-op save), `msnet/Probe.cs` (msnet.sh's probe of which CLR
runs), and
`passthrough-patches.txt` (the reviewed list of Works' Harmony patches).

Handing testers a mod: `tools/build-mod.sh <folder> --zip` (one mod) or `tools/test-mods.sh <Works version>` (every example into
`dist/test-mods/`, one zip each and one with all, each with a README.txt saying it is a test build).
