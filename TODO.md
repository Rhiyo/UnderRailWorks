# TODO

Open work only. Finished items go to UnderRailWorks.md (the design log; older finished items are at its end, "Done,
moved from TODO.md"), decisions to DECISIONS.md. Items marked "Owner" are the maintainer's to do or decide; ask one
decision at a time.

## API: to decide before 1.0 (proposals from the pre-release reviews; the owner decides)

All of it is experimental (docs/Versioning.md), so each change can also come after the first release, as a rename
listed in CHANGELOG.md.

- [ ] **When to call it 1.0.0**: when the framework is considered stable (docs/Versioning.md). Until then releases
  count up the last number (0.0.1, 0.0.2...); what the middle number will mean is open.
- [ ] **What to promote to [Stable] first** (one member at a time, by the test in docs/Versioning.md; nothing is
  stable at 0.0.1). Not soon: co-op's plumbing (Simulation, PlayerScreens, TalkAs, PlayerOrder, CharacterControl,
  remote Character members...), ability ids (scrambled type names), the AI's target, the world pass layer by layer
  (WorldDraw's hooks, Outlines, the batch/context handles: one user so far). Candidates: the composing drawing parts
  (TileMarks, LayerColor, PostProcess, Lights, World.ToScreen/TileBounds), with Stealth Lens, Lantern and drawing.sh as
  users. Open: whether tile marks should be lit (they are, by whatever lights the floor).
- [ ] Reference assemblies per Works release for the SDK (a mod built against 0.0.3 can't use 0.0.4 members by
  accident); ModCheck already refuses such a mod at load, by name.

## API: found by the comment review, not changed

Each needs a decision or a test in game.

- [ ] Co-op plumbing: `Online.Send` splits a message into parts; a refused middle part leaves the receiver's buffer with
  the earlier parts, corrupting the next message.

## Tests

- [ ] Work down `build/api-coverage.txt` (counts only test-mod code a test run reaches, and only console commands a
  smoke script runs). At the last count, 868 of 1,817 members were reached by a test run, 499 only by shipped mods and
  450 by nothing; 98 of 244 test commands no script ran. A member can only be promoted to [Stable] with a test that runs.
- [ ] **More varied saves** for `tools/savecheck/check-saves.sh` (so far the maintainer's 8 saves and newstate.sh's 15
  files: all pass), so more of the game's types get written and read:
  - other areas, all the way through the game;
  - the expansions (Expedition: boats and the island; Heavy Duty);
  - vehicles, crafting, merchants and their stores, quests at different stages, companions;
  - combat in progress, status effects, traps, mines, psi;
  - a new game straight after character creation (DevTools `-devtools-quickchar accept` fills it; the clicks from the
    main menu's New Game aren't scripted yet), and an old long-running save;
  - a save with a completed mod quest and many placements through `check-saves.sh --only`; the stock game re-saving
    a modded save, then Works loading it.
- [ ] **Saves from Steam's real launch** (inside Steam's runtime container), not only headless test runs.
- [ ] **Real Windows**: .NET 10 on Windows itself writing saves, the stock game on Windows loading them. Measured
  so far in a Wine prefix with Microsoft's .NET Framework 4.8 and XNA 4.0, not on Windows
  (tools/smoketest/msnet.sh, in the release gate): the start through underrail.exe.config +
  UnderRailWorks.Start.dll, the Steam helper answering, saves and config.dat Works wrote loading in the stock loader and the stock
  game (a changed key binding kept), the unsupported-version fallback. Still only real Windows can show: whether
  Windows ignores the game folder's mscoree.dll, SmartScreen/Defender on the downloaded zip, Steam's Stop and
  overlay, real GPU drivers and display scaling (`DpiAware=0` with the launcher's manifest: the game's thread made
  unaware, never run on Windows), the bundled .NET 10 on Windows, Program Files permissions, the launcher's and
  helper's manifests against UAC.
- [ ] **Sprite Target Mask stays off in existing players' config.dat** (Works only turns it on in a new config): the
  readback path on native D3D11 is unmeasured (needs real Windows).
- [ ] check-saves.sh checks on Wine Mono, which accepts names Microsoft's .NET doesn't: a save the stock game wrote
  under Proton names `WineMono.FNA` and fails in the stock loader on Microsoft's CLR (the game's own behaviour;
  re-saved through Works it loads). The maintainer's test save is such a save, so msnet.sh makes its own. Open:
  running check-saves.sh's stock side on the msnet prefix too.
- [ ] Untested on .NET 10: Steam achievements through the helper (unlocking one not tried on purpose: it would change
  the tester's real Steam profile), GOG Galaxy, clipboard, the dev console. Long sessions: a 20-minute soak (19 zone
  loads) plateaued, no errors.
- [ ] Performance: frame times on .NET 10 against Wine Mono in the same scenes.
- [ ] Testing gaps: real Windows, GOG, the expansions, portrait screens, `DpiAware` on Windows, the Frame rate cap in
  game.

## Works

- [ ] **Intermittent: a Beastmaster companion targeted the player after arriving in a zone** (examples.sh, about 1 run in
  several: "ai: Rathound targets <player>"; passed on the re-run). Either test timing or a rare case where a follower's
  Side isn't restored on arrival (UnpackFollowers). Measure with the AI log around "follow: Rathound arrived".

- [~] UI toolkit, next (done: key bindings, tooltips, text input, lists, sliders, choices, images, windows, draggable
  panels (`Ui.Draggable`)): more attachment points (the inventory and character sheet already have one,
  `Windows.Opened` with the window's element; dialog and the character creation screen don't), readable wrappers for
  the game's own styled dropdown and slider outside Options (Works' `Ui.Choice` / `Ui.Slider` are its own look; the
  game's styled ones exist only through `SettingsPage` / `NewGamePage` rows).
- [ ] Opening up the game, later: combat, UI, quests (one area per slice: patch points, events, names, a real mod, a
  doc page).
- [ ] Left over from finished items: **Owner: a play test**: the stealth detection rate in game (sneaking up on
  hostiles unseen; so far only the test scripts have run it). Equipment: putting
  gear on can be vetoed (`Equipment.Equipping`, `EquipAttempt.Cancel`); taking it off can't (no `Unequipping` yet,
  only `Unequipped` after the fact): add it when a mod needs it.

- [ ] **Shims for existing mods (after 0.0.1):** run current UnderRail mods in Works with no changes by
  their authors: a BepInEx 6 stand-in for the ~7 stock-exe plugins on Nexus (modelled on Resonite's BepisLoader), and
  starting an `underrail.exe.config` mod's AppDomainManager (VaultVox) from the config Works backs up (OtherConfig.cs).
  Measure each mod against a prototype first. The small step already there: `"entry"` methods may take a `WorksMod`.

## Distribution (the owner's steps marked)

- [ ] Thunderstore: the UnderRail community (Owner: #game-requests on Thunderstore's Discord; draft in
  tools/thunderstore/README.md), then upload under the team Rhiyo (tools/thunderstore/package.sh).
- [ ] One-click installs from r2modman / Gale / the Thunderstore Mod Manager: prepared, the owner submits: the
  ecosystem-schema entry with the `underrailworks` loader, r2modman's and Gale's support, as local branches;
  tools/thunderstore/README.md lists the PRs, branches and descriptions. Works side done and tested (profile.sh,
  vanilla.sh). Not yet: r2modman's own tests (not run yet), a real r2modman / Gale launch through Steam.
- [ ] The start files on real Windows and on a Steam Deck: needs a tester before the release. (The config +
  UnderRailWorks.Start.dll route runs on Microsoft's .NET Framework inside Wine in every release's gate,
  tools/smoketest/msnet.sh; not on Windows itself.)
- [ ] Ask Styg before the announcement (the name map ships the game's type and member names; no game code or assets).
- [ ] Maps and campaigns: klowd92's campaign editor (github.com/klowd92/underrail-campaign-editor) instead of our own.
  Measured (research notes, not in the repo): its campaigns run as plain Works mods (data overlay + ModWorldMap)
  except quests and its item scripts. Asks for klowd92: quests written as a Works content pack (content/quests.json,
  which their plugin reads too), campaigns packaged as Works mods; agree how its item scripts (buffs, mounts) map
  onto Works.

## Multiplayer

Co-op: design, results and open questions in docs/internal/multiplayer-design.md; its rules in mods/Coop/NOTES.md.

- [ ] Co-op asks the Steam helper for network info (`NetInfo`) before the game's own `InitSteam`, so with Steam the
  store only shows up on the 10 s retry (seen in the helper's log). Ask after InitSteam instead.
- [ ] **Owner: the gaps in play.** Barter started from a joiner's conversation opens on the host
  (should be the joiner's); leaving mid-conversation (check it's handled, else close it with TalkAs.Close); trading
  items between players (not built).
- [ ] Owner: a real two-person game over Steam (joining, messages, friends list, Invite friends under Proton).
- [ ] Owner: hand play-testing of traps, lifts, pickpocketing, theft, stealth with two players, a long session with saves.
