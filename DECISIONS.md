# Decisions

The standing decisions for UnderRailWorks: one line each, with the date and the reason. Change a line when a decision
changes (strike nothing out: replace it, and say what it replaced). The detail and the history are in
UnderRailWorks.md (search it by topic), docs/Versioning.md and the files linked. A new decision by the owner goes here
in the same commit as the work it shapes.

## The product

- **Works is its own loader, not BepInEx; it runs BepInEx 6 plugins and launcher mods made for the stock game
  unchanged** (2026-11-28 research; 2026-12-07, d5cc675: a built-in BepInEx stand-in, adapted from BepInEx, LGPL-2.1;
  it replaced "no BepInEx compatibility host", 2026-11-30). BepInEx can't start or host a game Works has moved to
  64-bit .NET 10 and FNA; every large XNA/FNA modding scene runs its own loader (SMAPI's model). Players keep their
  plugins; authors port to Works' API to survive game updates (docs/BepInEx.md, docs/FromBepInEx.md).
- **Mods change the game with Harmony at run time; no rebuilt game is shipped** (Nov 2026). Styg hasn't allowed
  shipping a rebuilt game; Harmony patches in memory (tModLoader's model, with Harmony). Harmony is bundled.
- **No game code or game files are shipped; decompiled code never enters the repo** (Nov 2026). The game is Styg's.
- **The Mod Installation Method: installing is copying files, and `underrail.exe` is never changed** (2026-11-30; it
  replaced the patcher that replaced the exe). Wine takes the game folder's stand-in `mscoree.dll` with no override
  (measured); Windows reads `underrail.exe.config`. The same install for GitHub, Thunderstore and mod managers, and
  Steam's file check and the stock game always see the original (docs/internal/install-method.md).
- **No standalone patcher program in the release** (2026-12-03): the patching is `UnderRailWorks.Patching.dll`, a
  library the launcher loads; installing and uninstalling are copying and deleting files. Players don't need a patcher,
  VirusTotal flagged `UnderRailWorks-Patcher.exe` (3/69, ML "dropper" heuristics), and the mkbundle'd Linux patcher was
  ~18 MB. No migration of UnderRailFixes 1.x either: players uninstall it with its own patcher first.
- **The start files start the stock game when Works isn't wanted** (2026-11-30): no launcher, or `--vanilla`. Mod
  managers leave a profile's start files in the game folder; playing vanilla must still give the stock game.
- **After an unsupported game update Works tells the player once per version and starts the stock game** (2026-12-02,
  the owner; replaces "a message, and the game doesn't start" of 2026-11-30). Like in-game loaders (BepInEx), unlike
  separate launchers (SMAPI/SKSE), because Steam's Play always goes through Works' start files. Never the last patched
  game on new game files; the stock game starts the way `--vanilla` does (Wine: the stand-in moves aside, no loop).
  The message links Works' latest release and comes again weekly while the version stays unsupported (2026-12-02,
  the owner, from the pre-release review: the update check lives in the runtime, which doesn't load then).
- **One `UnderRailWorks\` folder beside the game; only the three start files and `Mods\` in the game folder**
  (2026-12-01, the owner, pre-release review). Each root file has a reason to be there (install-method.md); uninstall
  is deleting one folder and three files; a mod manager's profile has the same folder (`--works-root`).
- **Mods' settings in `<Works folder>\config\<mod id>.ini`** (2026-12-01, the owner, pre-release review). Per install
  and per mod-manager profile; replacing a mod's folder on an update keeps them. Mods' per-save data stays beside the saves (Steam Cloud syncs only the Saves folder).
- **64-bit on our FNA only; no 32-bit or Microsoft XNA mode** (Nov 2026; the owner, 2026-11-05). One graphics library
  everywhere, no Reach limits, the same game on Windows and Proton; 32-bit/XNA is not a test target or a risk to list.
- **Every file the stock game writes stays readable by the stock game** (Nov 2026). Players uninstall, Steam restores
  files, Windows/Proton/Works share the saves. Checked by tools/savecheck before every release.
- **Everything Works writes is readable text**: ini for settings people edit, JSON for data, plain-text logs (Nov 2026).
  Only the game's own files keep the game's binary format, because the stock game must read them.
- **One broken mod never stops the game or the other mods** (Nov 2026): it's logged, skipped and shown to the player.
- **With no mods, Works plays like the stock game** (2026-11-30): every Harmony patch is a pass-through until a mod
  uses its API, or a listed, intended change (tools/smoketest/passthrough.sh); Works' own handlers come only with a
  mod's first use (no work without mods).
- **The patched game keeps the stock metadata tokens; Works adds no member to a game type** (2026-11-30). Stock-game
  mods that recognise the game by token (VaultVox) keep working.
- **Works ships with no mods; each shipped mod is its own release** (Nov 2026). Players choose; a mod's update
  doesn't need a Works release.
- **Co-op is not released** until the owner says so (Nov 2026). It's in `mods/Coop` for development.
- **The game name map ships in the repo and the release (`UnderRailWorks-names.tsv`)** (2026-11-29; the owner chose it
  knowingly, 2026-12-01, pre-release review). Stable names for the whole game's code (Fabric's intermediary names),
  carried across updates, so mods' Harmony patches survive them. Names only, no code; asking Styg before the
  announcement is still open (TODO.md).
- **No Godot port; a map editor is a separate project, and klowd92's campaign editor is used instead of our own**
  (Nov 2026; Nov 29). ~8,800 types to rewrite; campaigns from that editor run as Works mods.
- **After a crash the launcher tells the player and writes the log before the game shuts down, and then lets the
  game shut down as usual** (2026-12-02). The game's own shutdown can still crash in the graphics driver (seen with a
  Radeon Vulkan driver under Proton), but the player has been told by then; skipping the shutdown would hide problems
  in it.
- **The Steam/GOG helper never holds the game for long** (2026-12-02): 3 s per call; 15 s for starting a store's
  client and for a freshly started helper's first answer (slow machines); after a timeout no helper for the rest of the
  session.

## The API

- **Mods use only Works' API, never the game's scrambled names** (the owner, Nov 2026). Mods reference Works and
  FNA only, not the game exe, so a game update means updating Works, not every mod. A gap found by a mod is filled in
  Works with a readable name.
- **A framework for every modder, not for our mods: low-level and intent-level members in pairs** (the owner,
  2026-11-30). A member needs no user among our mods; the intent-level one is built on the low-level one
  (API-RULES.md).
- **One version number; dev builds `<next>-dev.N`; `mod.json` `"works"` is the lowest Works a mod needs, enforced**
  (2026-12-01, the owner, pre-release review). The separate "API version" confused more than it said.
- **The whole API is experimental by default; members are promoted to `[Stable("x.y.z")]` one at a time**
  (2026-12-01, same decision). None of 1,800 members could honestly be promised yet; `[Preview]` was retired.
- **Experimental members are renamed or removed outright (no `[Obsolete]` forwarder), listed in CHANGELOG.md;
  stable ones only through forwarders** (2026-12-01). Works refuses a mod that uses a gone name, by name.
- **Version numbers change only at a GitHub release** (the owner, 2026-11-13). Between releases git tracks changes;
  Co-op's builds recognise each other by a protocol number, not the version.
- **Old mods are judged by what they use, not by their number** (2026-11-18, ModCheck), with `"works"` enforced as a
  floor since 2026-12-01: every Works member a mod uses must exist with the same signature.
- **Events are `Hook<T>`, never C# events; one argument object per handler; `-ing` runs before and can cancel, `-ed`
  after; a veto sticks** (2026-11-30 to 2026-12-01, the API review). Hooks know each handler's mod (errors, removal on
  reload, 10 failures in a row switch one off); an argument class can grow without breaking mods.
- **What a mod adds is named after the mod; game data may use the plain name** (the owner, 2026-12-09, pre-release
  review WD-04). Quests, zones and pack variables are `<mod id>.<name>`, dialogs, songs and sounds `<mod id>/<name>`
  (the id lower-cased), returned by the member that adds them, so mods never meet the game's names or each other's by
  accident; replacing a game thing goes through its explicit member (`Dialogs.Override`, `Music.Replace`...). A plain
  name in the game's data (a campaign's) still finds the mod's thing when it isn't the game's (two mods: the later).
- **One store for mods' save data: `SaveData` (and `CharacterData`)** (2026-11-14; `WorksMod.Data` removed). Two
  stores answered the same question.
- **`WorksMod.Load` / `PostLoad` / `Unload` stay public** (2026-11-14): as tModLoader's `Mod.Load` and SMAPI's `Entry`;
  protected would change every mod for little.
- **The generated reference (docs/API.md, Console.md, Cookbook.md) is committed with the code it describes**
  (Nov 2026). The site deploys from main; release.sh refuses docs that don't match the code.

## Co-op (mods/Coop)

- **The host is the one protagonist** (the owner, Nov 2026): joiners only join in a lobby, the host holds every
  conversation (joiners suggest answers), checks and payments use the host's bag, quest items go to the host.
  Restricting beats flexibility: nothing may break the game's mechanics or make content impossible.
- **Joiners request, the host enacts with the game's own rules** (the owner, 2026-11-28). Joiner-local changes had
  bypassed the rules (free weapon swaps, duplication); every change a joiner makes is performed by the host acting as
  that character. What Works needed for it was added as general API, not co-op-only.
- **Test copies load only the released mods plus WorksTest** (the owner, 2026-11-25). Example mods in a co-op run
  changed what both games did.


## Working on it

- **Test runs are muted, never connect to Steam, and start only through the run-underrail skill** (the owner,
  2026-11-05 and 2026-11-14). Test sound reached the owner's other games; Steam showed them playing.
- **No hosted CI; GitHub Actions stay switched off except for a release or a docs deploy** (2026-12-01). Every test
  needs the real game; a pull request says which tests were run (CONTRIBUTING.md).
- **Install into the developer's game (`GAME`) after every change, game closed, settings kept** (the owner, Nov 2026).
- **Experiments stay out of release code; they are removed by hand, not blocked by guard scripts** (the owner,
  2026-11-13: HDR may come back).
- **Wall Vision cuts whole pieces, not pixels** (the owner, 2026-11-19). A hole that splits a wall looked worse than
  an occasional extra piece cut.
- **Interface work fits every resolution, aspect and interface size and reuses the game's own popups** (the owner,
  Nov 2026; UI.md).
- **Tests are scoped to the change** (the maintainer, 2026-12-02: whole suites after every batch took hours). Run
  only the scripts `tools/smoketest/affected.sh` names; the release gate is scoped to what changed since the last
  release plus a small save-safety and install core; the full suite only when the maintainer asks. A task has a
  budget of game runs; an intermittent bug gets a few runs to reproduce, then a report with what was measured.
