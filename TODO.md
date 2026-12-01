# TODO

Working list for UnderRailWorks. Design, decisions and status are in UnderRailWorks.md.

## Before releasing the API as 1.0 (Nov 2026 review; decisions for Sean)

Done (Nov 13): the API check (locked at GitHub releases only, docs/Versioning.md), the load-time check of mods (ModCheck), [Preview]
for parts not ready to freeze, the implicit public constructors, Cancellable everywhere, owner-less registrations,
Func hooks turned into argument objects, the obvious duplicates made internal. Still to decide:

- [x] **Design review fixes** (Nov 30, an independent read of the whole API): `ModOptions` / `ModPage` internal;
  duplicates merged (`SwapWeapons` into `SwitchWeapons`, `RemoveFromWorld` into `World.Despawn`, `World.OpenTrade` /
  `IsTrading` into `Trade.Open` / `IsOpen`, `Items.Paths` into `Items.All()`, `GameClock.InTurnBasedCombat` into
  `Combat.InCombat`); `Progression.CanLevelUp` -> `BelowLevelCap`; 54 events moved from `GameEvents` to their areas
  (old names kept as [Obsolete]); the NeedsTheRealGame C# events -> hooks on `Simulation`. Rules for new API:
  API-RULES.md, the `works-api-change` skill, checks in apidoc.py (tools/apidoc/exceptions.txt: what predates them).
- [ ] **From the same review, to decide before 1.0** (proposals, Nov 30; nothing done yet):
  - *6. Session functions off `World`:* `StartNewGame`, `StartNewGameAs` (x2), `ChooseNewGameRules` (x2),
    `OpenCharacterCreation` (x2), `CreationImport`, `CharacterFileProblems`, `QuitToMainMenu`, `EndGame`,
    `MakePlayer`, `ExperienceSystemName` into a `Session` class. All are Preview except `World.ExportPlayer`, so this
    can also wait until after the first release without breaking stable mods.
  - *7. Argument objects for the older events that pass loose values* (exceptions.txt [loose-events]; the WorldDraw
    and Online ones are Preview). Stable ones that would change: `GameEvents.ZoneLoaded(string, bool)` ->
    `ZoneLoad { Zone, FirstVisit }`; `Saving`/`Saved(string)` -> `SaveWrite { Name }`; `Dialogs.Started(string,
    Character)` / `Ended(string)` -> `DialogInfo { Name, With }`; `Containers.Opened(Container, Character, bool)` /
    `ItemTaken(Container, Item, Character)`; `Quests.Changed(string, QuestState)`; `Progression.LeveledUp(int)`,
    `ExperienceGained(int)`, `CharacterExperienceGained(Character, int)`; `Party.FollowerArrived(Character,
    Character)`; `Combat.CharacterDying(Character, Character)` / `CharacterDied(Character)`;
    `CharacterCreation.Exporting(string)`; `Trade.Dealt`, `CustomStats.Changed`, `Markers.Changed`,
    `Mods.Reloaded`, `Hud.VisibilityChanged`, `UiEvents.HudDestroyed`, `NewGameOptions.Applied`. Events without
    arguments (`NewGame`, `Combat.Started`...) can stay. A changed delegate type can't keep the old name working, so
    each is a break for every mod using it: do it before the first release that others build on, or not at all.
  - *8. Merge overlapping events:* death (`Combat.Dying` preview + cancellable, `CharacterDying`, `CharacterDied`)
    -> `Dying` (cancellable, before) and `Died` (after), both with a `Death { Character, Killer }`; XP
    (`ExperienceGained` for the player, `CharacterExperienceGained` for anyone) -> one `ExperienceGained` with an
    `XpGained { Character, Amount, Reason }`; level-up (`LeveledUp(int)` player, `LevelUpAccepted(Character)`
    preview) -> one `LeveledUp` with `LevelUp { Character, Level }`. Overlaps with 7.
  - *9. Merchant members into `character.Merchant`* (null when not a merchant): `IsMerchant`, `Stock`, `Markup`,
    `StoreName`, `MakeMerchant` (stays on Character), `SetStock`/`AddToStock`/`RemoveFromStock` (Preview).
    Character has 96 public members; this is tidiness, not correctness.
- [ ] **A comment-accuracy pass**: each public comment checked against its code (the review looked at design, not
  that), and the 671 members without a description (exceptions.txt [undocumented]) written.
- [ ] **Final design review (Nov 30 night), for Sean to decide** (verified against the code; done already: Inventory
  Count/Has/Take accept a path too and Add logs a code; `Character.AttitudeToPlayer` obsolete (= Attitude);
  `LightSource.Centre/Colour` -> `Center/Color`; `Items.ModifyTooltip` -> `EditTooltip`; hook log names qualified):
  - *Death:* `Combat.Dying` (preview, cancellable, no killer), `CharacterDying(Character, killer)`, `CharacterDied`
    read as duplicates. Proposal: `Dying(DeathAttempt { Character, Killer })` + `Died(Death { Character, Killer })`,
    old ones obsolete. (Same as 8 above.)
  - *C# events on mods' registration types* break the "Hook, never event" rule and have loose arguments:
    `ModFeat.OnGain/OnLose`, `ModConfig.Changed`; the UI widgets' events too. Proposal: hooks with argument objects
    (`Gained/Lost(FeatChange)`), or an explicit exemption for UI widgets in API-RULES.md. Done Nov 30:
    `ModAbility.Activated(AbilityUse)` and `ModStatus.Ticked(StatusTick)`, the events kept as [Obsolete] forwarders
    (`Activated` because `Used` is the old event's name: rename when the old one goes).
  - *HUD/menu events in `UiEvents`* (HudCreated 15 uses, HudDestroyed, MainMenuCreated, OptionsCreated,
    WindowOpened) while `Hud.VisibilityChanged/PartAdded/WhenReady` are in `Hud`: move to `Hud.Created/Destroyed`,
    `MainMenu.Created`, `Windows.Opened` with obsolete forwarders.
  - *"Blueprint" means three things:* crafting's `Blueprint` type (Id, Name), `CraftAttempt.Blueprint` /
    `Crafted.Blueprint` (a display name string), and entity templates (`World.Spawn(blueprint)`,
    `Placement.Blueprint`). Proposal: CraftAttempt/Crafted get the Blueprint object (or `BlueprintName` + promote
    `BlueprintId`); maybe rename the crafting type `Recipe`.
  - *XP:* `ExperienceGained(int)` + `CharacterExperienceGained(Character, int)` -> one event with `XpGain`; pick one
    of Experience/Xp in names (`ModifyExperience` beside `ModifyXpNeeded`, `XpFor`).
  - *Locks:* `ModifyAttempt` and `Attempted` share `LockAttempt`; setting Bonus/Force in Attempted does nothing.
  - *Spelling:* `WorldDraw.LayerColour` / `ColourHandler` and many `colour` parameters (US spelling rule): the
    delegate type can't keep its old name working, so it's a break for drawing mods.
  - Smaller: zone leaving has two homes (`GameEvents.ZoneLeaving` player, `Zones.CharacterLeaving` others); map
    marks have `Markers.Add/Remove` vs preview `WorldMap.Mark/Unmark`; `Character.IsCharacter` (a Character that
    isn't); `Party.LeveledUp` is a method that raises an event; `Keybinds.Of(string)` vs others' `Of(WorksMod)`;
    `Lock.Locked` vs `Door.IsLocked`, `Container.Owned` vs `IsLootBag`.
  - Missing compared with SMAPI/tModLoader: a character-spawned event, `Inventory.ItemRemoved`/stack changed, a
    general "world object used" event (doors, levers, computers).
- [ ] **Found by the comment review (Nov 30), not changed** (each needs a decision or a test in game):
  - `CharacterCreation.LowerAbility` on a level-up refuses only at `AbilityMinAtCreation`; the game's row stops at
    the value the level-up started from (dec/bbk.cs `s()`), so it may refund points the game wouldn't. Needs the
    level-up screen's row minimum measured.
  - HUD parts: `Hud.GameObstacles` counts only the game's parts showing now (its comment said hidden ones count, as
    intended: "a part shouldn't jump when the combat panel comes and goes"). The comment now matches the code; whether
    to change the behaviour is yours (it moves default positions).
  - `ModStatus.Apply` takes the old effect off before applying: a `StatusEffects.Applying` handler that refuses the
    new one leaves none (documented).
  - Co-op preview: `Online.Send` splits a message into parts; a refused middle part leaves the receiver's buffer with
    the earlier parts, corrupting the next message.
  - `World.ChooseNewGameRules`: whether `NewGameOptions.Accepted` clears the mods' values before `RulesClosing` reads
    them (the order of two postfixes) is unverified.
  - `Trade.Dealt` runs even when the game's deal handler returns early (no merchant); minor.
  - `Zones.Add` with an id already added: an index already built may keep the old entry.
- [ ] **When to call it 1.0.** Raise `WorksApi.Major`/`Minor` to 1.0 (WorksMod.cs) and every shipped mod's
  `"works"` to "1.0" (one sed), and release; from then on the build refuses breaking changes.
- [x] **Release notes** (Nov 29): 0.0.1's for Works and the four mods in tools/release-notes/.
- [ ] **What stays Preview at 1.0**: co-op's plumbing (Simulation, PlayerScreens, TalkAs, PlayerOrder, CharacterControl,
  remote Character members...), ability ids, the AI's target, the world pass layer by layer (WorldDraw's hooks,
  Outlines, the batch/context handles: back to Preview on Nov 18, one user so far). The composing drawing parts
  (TileMarks, LayerColour, PostProcess, Lights, World.ToScreen/TileBounds) are stable, with Stealth Lens, Lantern and drawing.sh as users. Open: whether tile marks should be lit (they are, by whatever lights the floor). Promote (drop [Preview]) only what has a second user or a
  shape we're sure of.
- [x] **Two save-data stores**: `WorksMod.Data` removed (Nov 14); `SaveData` (and CharacterData) is the one store.
- [x] **Overlapping names** (Nov 14): `Interface.Scale` -> `Interface.PixelsPerUnit` (Ui.Scale is the game's size
  tier, a different number). Kept on purpose: `Hud.WhenReady` (runs now if the HUD exists, then on every
  HudCreated: not the same as HudCreated), `Combat.Dying` (preview, cancellable) beside `CharacterDying` /
  `CharacterDied` (to merge when Dying leaves preview). `Character.RemoveFromWorld` merged into `World.Despawn` (Nov 30).
- [x] **Naming consistency** (Nov 14, before any release, so renamed outright): registering is `Add` everywhere
  (Keybinds.Add, Icons.Add, Items.Add / Items.Added, Dialogs.Add / Dialogs.Exists, Quests.Add, StatusEffects.Add,
  which replaces ModStatuses.Define); US spelling as .NET (Color, Center, LeveledUp: Camera.Center,
  UiWorldView.Center, Exit.GameColor, MapMarker.Color, World.AreaExitColor / ZoneExitColor); the acting character in
  event arguments is `Character` (ContainerOpen, ItemTake, ItemUse, ZoneLeave, XpGain, TrapScore; was Opener / Taker
  / User / Who). Not changed: the AI's arguments keep `Npc` (they are all about the NPC), DialogStart.With (the
  other party), "Ability" for base stats and `Abilities` for usable ones (the game's own words for both).
  `ModOptions.Register` is internal (GetConfig replaced it). Nov 30 later: the builder is public again as
  `SettingsPage` (the low-level way; ModConfig is built on it), with a list of pages per mod.
- [ ] **Positional GameEvents** (ZoneLoaded(string, bool), ContainerOpened(...), CharacterDying(...)...): kept; new
  information comes as a new event or an args overload, never a changed delegate.
- [x] `WorksMod.Load/PostLoad/Unload` stay public (Nov 14): as tModLoader's Mod.Load and SMAPI's Entry; protected
  would change every mod for little (a mod handed another's object could already do worse).
- [ ] **Content-pack format** (frozen with the API): flags are global and are written into saves (as global
  variables): prefix them with the mod's id automatically (with a way to name another mod's or the game's), or keep
  them global with clashes logged (now)? Also `"is"` in conditions vs `"state"` in triggers, and `give` taking a path
  while `take`/`has` take a code. **Decided (Dec 2026): the `quests` section is stable and quest ids stay global, as
  written** (docs/Versioning.md, "Content packs"): the game's own data starts quests by name, and campaigns from the
  campaign editor write this section (content\quests.json) for Works and for their BepInEx plugin alike.
- [ ] Reference assemblies per API version for the SDK (a mod built against 1.0 can't use 1.1 members by accident);
  ModCheck already refuses such a mod at load, by name.

## More save testing (.NET 10)

Every file the game writes must load in the stock, unmodded game. `tools/savecheck/check-saves.sh [--play]` checks
that, but so far only against the player's 8 saves (Nov 2026: all pass). Types that appear in none of them are untested.

- [ ] **More varied saves**, so more of the game's types get written and read:
  - other areas, all the way through the game;
  - the expansions (Expedition: boats and the island; Heavy Duty);
  - vehicles, crafting, merchants and their stores, quests at different stages, companions;
  - combat in progress, status effects, traps, mines, psi;
  - a new game straight after character creation, and an old long-running save.
- [x] **Scripted play on .NET 10 that creates new state** (Nov 29 2026: `tools/smoketest/newstate.sh`): crafting, a
  purchase, a status effect, a bear trap set, a fight, another zone, each saved; all 15 files load in the stock loader,
  no modern names. Still to add: a new game straight through character creation (DevTools -devtools-quickchar accept
  fills it; the clicks from the main menu's New Game aren't scripted yet).
- [x] **config.dat written in game on .NET 10** with a key binding changed (newstate.sh: `works.saveconfig`, the game's own
  writer, as its options' Accept), loaded by the stock game's loader: passes. Not yet: the stock game itself starting
  with it (a stock game copy launched in game).
- [ ] **Saves from Steam's real launch** (inside Steam's runtime container), not only headless test runs. (The game
  itself was played from Steam on .NET 10 in Nov 2026; its autosaves were part of the checked set.)
- [ ] **Real Windows**: .NET 10 on Windows writing saves, the stock game on Windows (Microsoft .NET Framework, XNA)
  loading them. Wine Mono stands in for .NET Framework in the check today.
- [x] **Run check-saves.sh from release.sh** (with --play), so no release can ship without it. It builds its own game
  copies from dist/.
- [x] **Mods' save data** (works.json and per-mod JSON, when built): the stock game must still load saves that have them.

## API behaviour tests (docs/Versioning.md "Behaviour")

- [ ] Work down `build/api-coverage.txt`: 321 stable members no code of ours uses and 289 only shipped mods use (Nov 18
  2026, of 1,097). A smoke check per member (or [Preview] until it has one). release.sh already refuses new untested
  members.
- [x] Update checks (Nov 2026): mod.json "updateKeys" (GitHub, Nexus), UpdateChecks=1 in the ini; left to the mod manager
  with --mods-path.

## Housekeeping

- [x] **Commit the Works code**: moved from the UnderRailFixes `works-poc` branch into this repo (github.com/Rhiyo/UnderRailWorks).
- [x] Repo layout: its own repo; the UnderRailFixes mod lives in `mods/UnderRailFixes` here.
- [ ] Cherry-pick the 1.0.9 and 1.0.10 fixes (`cacda0c`, `48a1bfe` on `release/1.0.9`) onto `main`, once the other
  session's work there is committed.
- [x] Names: `UnderRailWorks.dll`, `UnderRailWorks.ini`/`.log` (1.x's `UnderrailFix.ini` read on the first start),
  `UnderRailWorks-Patcher`, version 1.0.0 (Works is its own product; the UnderRailFixes mod is 2.0.0, its line's next major
  version); an UnderRailFixes 1.x install is recognised and replaced.

## Finish the move to .NET 10

- [x] build.sh: publishes the launcher, fetches the Windows runtime (SHA-512) and Harmony 2.4.3 (SHA-256).
- [x] The patcher installs and uninstalls the new layout (game -> UnderRail.Game.exe, launcher as underrail.exe,
  dotnet\), over a stock game, an existing install, a game update or a 1.x install; tools/check-release.sh tests all
  of it. (Running the 1.x patcher on a Works install: it reads the launcher as a broken exe and stops.)
- [ ] Untested on .NET 10: Steam achievements through the helper, GOG Galaxy, clipboard, the dev console. Long sessions: a 20-minute soak (19 zone loads) plateaued, no errors (Nov 2026).
- [ ] Performance: frame times on .NET 10 against Wine Mono in the same scenes.
- [x] Download size: WPF removed from the bundled runtime (173 -> 119 MB unzipped; tools/trim-runtime.py).
- [x] The launcher gets the game's icon from the player's own exe at install (Windows; LauncherIcon.cs).
- [ ] Port the engine fixes into Works: Harmony where possible; keep in the patcher only the loader hook, the FNA
  retargeting, the 64-bit flags and the SFML/Steam/Galaxy replacements.
- [x] Declarative mod settings: ModConfig (tModLoader's, with our readable ini); UnderRailFixes uses it.
- [x] UI toolkit (first version): Ui.* controls, UiEvents (HUD, main menu, options), GameEvents.Update, Input;
  examples/HelloUI.
- [~] UI toolkit, next (done: key bindings, tooltips, text input, lists, sliders, choices, images, windows; still: draggable panels as a widget): mod keys in the game's key-binding screen, draggable panels, tooltips, text input, more
  attachment points (inventory, dialog, character screen), readable wrappers for dropdowns and sliders outside Options.
- [x] Mods' save data: works.json per save, per-mod JSON, data of a missing mod kept, the Load Game screen's warning
  (mods changed since the save; asks before loading when a missing mod left data), a backup before saving.
- [x] Reload mods without restarting (ModReload.cs: works.reload <mod>, HotReload=1 watches DLLs; collectible
  AssemblyLoadContext from memory). Tested in game: Minimap reloaded (old interface removed, one map), WorksTest
  v1 -> v2 by copying the DLL in while running (no doubled Update handlers), HelloWorks' Harmony patches stay 2 after
  two reloads. Not tested: a mod others reference by assembly (they keep the old one), memory actually freed.
- [ ] Debug tools in Works, not in the mod: the draw-order log and render-target dumps (KeyholeDebug today), and a
  documented "draw exactly like the world pass" helper.
- [ ] Measure the fills/outlines mask: built the same plain-batch way the keyhole's was, probably a pixel or two off.

## Opening up the game (one area per slice: patch points, events, names, a real mod, a doc page)

- [x] Drawing (experimental): WorldDraw, Outlines, names; UnderRailFixes uses it.
- [x] Items: the proven overlay made real: JSON recipes, icons, text, adding to stores and loot.
- [x] Characters, stores, dialogs, everything under data: the data overlay (Nov 29 2026, DataOverlay.cs: every game
  method that reads files rewritten at start-up; textures through ContentManager). Smoke test checks items and clashes.
- [x] Maps: zone overlay, patches on every zone load (visited zones come from the save), cross-zone waypoints, what the
  stock game does with a transition to a missing map. (Nov 2026: new zones from a mod folder, Zones.Add; exits into them from any zone, Zones.AddExit; saves made inside a mod zone need the mod. Edge exits too: Zones.AddEdgeExit. Still: a map editor.)
- [ ] Later: combat, UI, quests.

## Mods

- [x] Minimap (`examples/Minimap`): HUD panel, isometric, walls/props/doors/exits, the player and visible characters in
  their Tab colours; ModConfig settings.
- [ ] Wrap the drawing API (WorldDraw passes a7m/cp9/a2f) in Works types, so UnderRailFixes can be built without the
  game too, like Minimap and HelloUI.
- [x] Minimap next: click to open a larger map, remember explored tiles per area, other floors (Z) of the same area, (Nov 2026: click for a large map, marker labels on hover. Then: other floors on the large map; explored tiles are the game's own, saved per area.)
  map markers for quests or containers.

## Content API (Nov 2026: built, see UnderRailWorks.md "The content API")

- [x] World, characters, inventory, placements; variables, quests, text, notifications; dialogs; lifecycle events;
  saves kept stock-loadable (placements never saved, mod quests as variables, SaveGuard).
- [x] Wrap the drawing API in Works types; UnderRailFixes built without the game (pixel-identical).
- [x] Stores (merchant stock), status effects, equipment; skill/ability conditions as named helpers.
- [x] Dialog started/ended events; zone first-visit flag; combat events tested in game.
- [x] New items (the item overlay), new maps.
- [ ] A save with a completed mod quest and many placements through `check-saves.sh --only`; the stock game
  re-saving a modded save, then Works loading it.

## More test mods (ranked from research: what popular mods do, what UnderRail players ask for)

- [x] Quest Tracker, Word Gets Around, Difficulty Dial, After-Action Report, Contract Board.
- [x] Shot Breakdown: hit chance and damage parts in the tooltip (needs the hit chance's components, not just the total). (done Nov 2026: range and darkness, by the game's formula; examples/ShotBreakdown)
- [x] Vendor Directory (the zone's merchants, trade from the list) and Fair Trade (price settings).
- [x] Merchant Ledger: vendor stock and prices remembered across zones, searchable (Ui.TextBox).
- [x] Pack Mule: sell tagged junk in one click (needs selling through the barter screen's own transaction). (done Nov 2026: mark with Delete, "Offer junk" in barter; examples/PackMule)
- [x] Stealth Lens: show where enemies would notice you (needs detection rules: research). (done Nov 2026: notice distance per enemy while sneaking; examples/StealthLens)
- [x] Survey Pins: the Minimap marks merchants; still: pins with notes, workbenches, locked containers. (done Nov 2026: notes with Insert, locked containers; examples/SurveyPins)
- [x] Neural Reallocation: a respec NPC (points refunded to the game's own unspent points).
- [x] Workbench Planner: recipes, what can be crafted now (mods can now add recipes: Crafting.AddRecipe). (done Nov 2026: key D; examples/WorkbenchPlanner)
- [x] Gauntlet: opt-in challenge modifiers; Grudges: enemies who return; Collector's Checklist. (done Nov 2026)
- [x] HUD Layout: drag the game's HUD parts around, kept relative to an anchor (survives resolution changes) (Works: Input.Mouse, UiElement.X/Y).

- [x] Key bindings for mods in the game's Controls tab (Keybinds); every shipped mod moved to it.

## API gaps (ranked from the moddable-CRPG research: CDDA, RimWorld, Caves of Qud, ToME, sfall, WeiDU, DOS2 SE)

- [x] JSON content packs (text, quests, dialogs, placements).
- [x] Content index dump (items, blueprints, stores, dialogs, status codes). Zones still to add.
- [x] Per-save mod data (WorksMod.Data, plain values in the save).
- [x] Status effect events (applying with a veto, applied, removed). Custom status effects still to do.
- [x] Level-up event; XP curve, XP gains and points per level (Progression).
- [x] New item definitions (clone a stock item, override name/stats; the save holds the stock base). (done: Items.Add, see UnderRailWorks.md.)
- [x] New feats / abilities; level-up and progression hooks (XP curve, points per level): mod feats, mod abilities, CustomStats, CharacterRules, Stats.Modify.
- [x] Cancellable hooks with a set order (HookOrder; trade, containers, taking, dialogs, crafting, equipping, leaving a zone, weapon switching, disarming).
- [x] Equipment (slots, equip/unequip, events). A veto still to do.
- [x] Containers, loot, locks (events, contents, loot rolled, lock attempts).
- [x] Stealth detection hooks (rate untested in game: test sneaking up on hostiles unseen).
- [x] Pickpocketing (ItemStolen), traps (TrapDisarming/TrapDisarmed, Traps.ModifyDetection), crafting events, AI hooks. TrapDetected, Traps.InZone, Trap.Disarm; all tested through in game (lu-b22u).
- [x] Area triggers and interactables (Triggers, usable objects).
- [x] Content packs: triggers; DLL-registered conditions and effects.
- [x] Patching stock dialogs (Dialogs.Patch, content packs' dialogPatches).
- [x] Content packs: stores, item tweaks. (done: "stores", "itemEdits", "recipes" sections.)

## For modders

- [x] A mod template / SDK: sdk/template + UnderRailWorks.Mod.targets (references, mod.json check, copy into the game, PackMod zip); built and installed in a test (Nov 2026).
- [x] Docs: docs/ModdingGuide.md (rules, a first mod), Cookbook.md (an example per area), FromBepInEx.md, API.md.
- [ ] Maps and campaigns: klowd92's campaign editor (github.com/klowd92/underrail-campaign-editor) instead of our own.
  Dec 2026, on the editor's `works` branch: its tools find the original game on a Works install (underrail.exe.backup;
  ctool bindings 21/21 on a Works game folder), and it writes quests as content\quests.json in Works' format (read by
  Works' JSON reader as written); campaigns are packaged as Works mods (mod.json) and its installers put them in Mods\
  on a Works game. Works has `Scripts` (named scripts, [Preview]; UnderRailWorks.md, "Named scripts"), checked outside
  the game, built with build.sh, with a WorksTest check in smoke.sh (not run yet). The editor's CampaignRuntime mod
  (src/Underrail.Campaign.Works there: Campaign.Buff / Mount / weapon abilities / icons / loot, through Scripts,
  Character.GameObject, DataOverlay.Folders (upstream's) and its own Harmony patches, incl. status effects' action names) passes its
  ctool works-test against this build outside the game. Still to do: in-game tests of a campaign on Works (the stim, the
  bike, the flamer, saving in a campaign zone and the stock loader); campaign zips and installers bringing CampaignRuntime.
  Measured Nov 29 (~/UnderRailWorks-research/campaign/FINDINGS.md): its campaigns run as plain Works mods (data
  overlay + ModWorldMap) except quests and its item scripts. Asks for klowd92: quests written as a Works content pack
  (content/quests.json, which their plugin reads too), find the original exe via underrail.exe.backup on a Works
  install, campaigns packaged as Works mods; agree how its item scripts (buffs, mounts) map onto Works.

## Testing gaps (from 1.x, still open)

- [ ] Real Windows, GOG, the expansions, portrait screens, older Linux distros.

## Built 2026-11-05 (see UnderRailWorks.md for each)

AI hooks (target, actions, turns, flight), cancellable events (trade, containers, taking, dialogs, crafting, equipping,
leaving a zone), UI widgets, item kinds/uses/values, decimal/string settings, content-pack items/stores/loot/music/
sounds/recipes, works.reload, docs/API.md, StatBonus for feats and statuses, mod abilities (ability bars), Combat.Damage,
CharacterDying, allies and followers, MoveTo/TeleportTo, mod crafting recipes, key clashes with the game's keys,
startsOff, works.perf. Mods: Bounty Hunter, Beastmaster, Hunger, Ambushes.

## Distribution (Nov 29)

- [ ] Thunderstore: the UnderRail community (Sean: #game-requests on Thunderstore's Discord; draft in
  tools/thunderstore/README.md), then upload under the team Rhiyo (tools/thunderstore/package.sh).
- [ ] One-click installs from r2modman / Gale / the Thunderstore Mod Manager: prepared Nov 30 (Sean submits): the
  ecosystem-schema entry with the `underrailworks` loader, r2modman's and Gale's support, as local branches;
  tools/thunderstore/README.md lists the PRs, branches and descriptions. Works side done and tested (profile.sh with
  Z: paths and the real packages, vanilla.sh: --vanilla and the start files left by a manager start the stock game).
  Not yet: r2modman's own tests (no node here), a real r2modman / Gale launch through Steam.
- [ ] The start files on real Windows (the config + UnderRailWorks.Start.dll route has only run under Wine's tests)
  and on a Steam Deck: needs a tester before the release.
- [ ] Ask Styg before the announcement (the name map ships the game's type and member names; no game code or assets).

## Next

- [x] Nov 2026: House Pets (Jyles' catalogue, living room, feed/follow/home), Campfire Cooking (recipes content pack),
  PlayerHouse API, works.dialog (Dialogs.Describe), Dialogs.Patch on lines that continue to their options, Ui.Ask /
  AskNumber / Confirm / Choose on the game's popups, Ui.Window on the game's titled window, Outlines.PickThrough
  (select characters behind scenery), Zones.Add / AddExit, Container.Name, followers keep their dialog. UI rules: UI.md.
- [x] Mod text and sizes follow the interface size (Ui.LineHeight, Ui.S; UI.md "Sizes").


- [x] Fewer allocations per world layer: hook dispatch done; the wrappers (Layer, WorldView, DrawContext) are structs. Measured
  again (Nov 2026, works.perf 8 in LU-A1, Sprite Target Mask on): 16 MB/s with no mods, 26 with UnderRailFixes, 33 with
  the usual set, no gen 2 collections. The 124-143 MB/s earlier were sessions with the mask off (GPU read-back hit test).
- [x] Followers through zone changes (Follow(..., travels: true)).
- [x] AI weapon choice: switching is hookable (WeaponSwitching); reloading too (Reloading/Reloaded, nh.fr). Tested in game with the player and an NPC in combat, cancel included; Items.Use on an item.
- [x] Map markers from mods (Markers; the Minimap draws them). Journal entries: the game's journal is its quest log, which mod quests already fill (Quests, content packs).
- [x] A modder's cookbook (docs/Cookbook.md, compiled and run).
- [ ] Real Windows: untested. Steam: the helper connects (InitSteam -> 1 with WITH_STEAM=1, Nov 2026); unlocking an
  achievement not tried on purpose (it would change the player's real profile). Sound output: measured from the test run's
  audio sink (Nov 2026): menu music RMS ~3100, in-game music and ambience ~1500 (NVorbis streaming works on .NET 10);
  single sound effects not isolated.

## Multiplayer

Co-op: design, results and open questions in docs/Multiplayer.md.

- [ ] **Remind Sean (asked Nov 24): the gaps in play.** Barter started from a joiner's conversation opens on the host
  (should be the joiner's); leaving mid-conversation (check it's handled, else close it with TalkAs.Close); trading
  items between players (not built).
- [ ] Sean: a real two-person game over Steam (joining, messages, friends list, Invite friends under Proton).
- [ ] Sean: hand play-testing of traps, lifts, pickpocketing, theft, stealth with two players, a long session with saves.
