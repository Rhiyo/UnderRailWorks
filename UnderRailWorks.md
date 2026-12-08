# UnderRailWorks

The source of truth for UnderRailWorks: what it is, the rules it keeps, what's decided, and what's next. Change this
file when a decision changes; keep it to one page.

## What it is

A mod framework for UnderRail (Styg). Two parts:

1. **The organiser**: gets mods into the game and manages them. It covers installing (the patcher), the loader, the
   `Mods` folder, enabling and disabling mods, load order, and showing errors.
2. **The modding layer**: opens the game up for mods. It covers readable names for the game's scrambled classes, hooks
   and events, access to the game's data (items, characters, maps, dialogs), and the engine fixes.

Mods are .NET DLLs that change the game at runtime with **Harmony** (MIT).

UnderRailFixes' game-side fix (Occluded characters) becomes a mod on UnderRailWorks, **Wall Vision** (`mods/WallVision`;
named the UnderRailFixes mod, 2.0.0, until Nov 18 2026, when it was renamed: it's not a fix, and the name clashed with the 1.x download). The engine fixes
move into Works: resolution, zoom, UI scale and insets, frame rate, 64-bit mode, window icon, DPI, save screenshots.

## Rules (never break these)

- **No game code or files are shipped.** Mods patch the player's own game at runtime; no decompiled code goes in the
  repo or a release.
- **Every file the stock game writes stays readable by the stock game**: saves, config.dat, global.dat. Players
  uninstall, and Steam restores the stock exe.
- **One broken mod never stops the game or the other mods.** It's logged, skipped, and shown to the player.
- **64-bit only, on our FNA.** UnderRailWorks always runs the game as a 64-bit process on the FNA we ship (the
  1.x 64-bit mode), on Windows and under Proton alike. There's no 32-bit or Microsoft XNA mode to support.
- **Everything Works writes is readable text**: `.ini` for settings people edit (Works' and each mod's), JSON for
  data Works and mods write (manifests, save sidecars, per-mod data), plain text logs. Open it in a text editor and see what's there. Only the game's own files stay in its binary
  format (gzip'd .NET BinaryFormatter), because the stock game must read them.
- **Versions:** UnderRailWorks is its own product, starting at 0.0.1, and doesn't need to work with UnderRailFixes 1.x
  (which stays maintained on its own line). One version number, dev builds as `0.0.2-dev.14`, the API experimental
  unless marked stable (docs/Versioning.md).

## Decisions

The current list, one line each: DECISIONS.md. The table below keeps the longer reasons for the early ones.

| Decision | Why |
|---|---|
| **One version number; the API experimental by default** (Dec 1 2026, the owner; the decision's write-up is in the research notes, not in the repo) | Works is one product: the "API version" (0.9) beside the release number confused more than it said. With 1,770 members none can honestly be promised yet, so everything is experimental and members are promoted to `[Stable("0.0.x")]` one at a time; `mod.json` `"works"` is the lowest Works a mod needs, enforced; dev builds are `<next>-dev.N` pre-releases, older than their release (SemVer). docs/Versioning.md |
| Harmony for mods, not a rebuilt game (tModLoader style) | Styg hasn't allowed shipping a rebuilt game; Harmony patches in memory |
| **The Mod Installation Method: Works starts from start files; `underrail.exe` is never changed** (Nov 30 2026, the owner: "make it all the same"; named the Mod Installation Method; replaces the patcher replacing the exe): `underrail.exe.config` + `UnderRailWorks.Start.dll` on Windows, a stand-in `mscoree.dll` under Wine/Proton (src/Start). Installing is copying files, the same everywhere, no launch options: measured, Wine takes the game folder's `mscoree.dll` without any override (GE-Proton 11, Valve Proton 10.0 and 11.0). The launcher builds the patched game into `UnderRailWorks.cache` at the first start and after a game or Works update. A game version Works can't patch: a message and no start, as SMAPI does (never the last patched game; running the stock game from the stand-in fails under Wine Mono, and relaunching it loaded the stand-in again: measured). The patcher remains as the cleanup of older installs and does the same copy. | The same install for GitHub, Thunderstore and mod managers (they only place files); no game file changed; a game update needs nothing from the player. Windows side untested on real Windows (the config route is the one VaultVox uses there). |
| **The start files start the stock game when Works isn't wanted** (Nov 30 2026): without a launcher (a mod manager's files left in the game folder, started from Steam; Works removed but `mscoree.dll` left) or with `--vanilla` (a manager's "start vanilla"). Under Wine the stand-in moves itself aside, starts `underrail.exe` again and puts itself back once that process has Wine's own mscoree (replaces the "delete mscoree.dll" message) | r2modman and Gale copy a profile's root files into the game folder and leave them there, as they do for BepInEx's doorstop: playing vanilla from the manager or from Steam must give the stock game, as it does with BepInEx games. Measured: `WINEDLLOVERRIDES` set inside the stand-in doesn't reach the new process; moving the file aside does (tools/smoketest/vanilla.sh). A game version Works can't patch still stops with a message (SMAPI's way) |
| ~~Keep a small patcher that changes `underrail.exe`~~ (until Nov 30 2026) | Superseded by the Mod Installation Method above (the old belief that proxy DLLs need a launch option under Proton didn't hold for mscoree) |
| The loader starts from the existing startup hook (`FixStartup.Run`) | No new patch point; it runs before the window exists |
| Harmony is loaded by reflection | Our runtime has no compile-time reference to Harmony, so a missing `0Harmony.dll` only turns mods off |
| Mods reference the Works runtime and `FNA.dll` only, not `underrail.exe` (Nov 2026; replaces "mods reference the patched exe") | Works is a decoupled layer over the game, tied to game versions in one place: a game update means fixing Works' names (checked at startup), not every mod. tModLoader has no such layer (mods use Terraria's readable classes directly); UnderRail's names are scrambled and change between versions, and we can't ship a renamed game. Harmony on raw game types stays possible as a last resort, but a gap in the API is fixed in Works |
| A name map for the whole game, carried across updates (Fabric's intermediary names), resolved at run time by `GameCode`; the exe isn't renamed (Nov 29 2026; replaces "not now: a name map") | Mods that must patch the game use stable names that survive updates instead of scrambled ones. Carrying the map is automatic: measured 0 wrong on scrambled copies and on the real 1.2.0.23 -> 1.3.1.2 update (tools/names/README.md). Works' API stays the first choice; the map is for the rest |
| 64-bit on our FNA only; no 32-bit/XNA mode | One graphics library everywhere: mods and Works can use XNA types directly against our `FNA.dll`, with no Reach limits (2048 px targets, keyhole tiles) or type retargeting. Same game on Windows and Proton |
| A mod is any public class with `static OnLoad(Harmony)` or `OnLoad(Harmony, Action<string> log)` | Simplest entry point that works with no shared interface |
| No Godot port | About 8,800 types and 60,000 methods to rewrite, and the data files are the game's own .NET objects. Reconsider once the naming layer and data tools exist |
| Map editor is a separate, later project | Needs the data access and naming layer first |

## How the game is opened up (the tModLoader model, with Harmony)

tModLoader puts hook calls into Terraria's code, routes them to static "Loader" classes that loop over mods, gives
mod content IDs after vanilla's, lets "Global" classes change vanilla content, and saves mod data in sidecar files
so vanilla saves stay vanilla. Works does the same, adapted:

| tModLoader | UnderRailWorks |
|---|---|
| Patch files against the decompiled game, shipped rebuilt | Works' own Harmony patches on the player's game; nothing rebuilt or shipped |
| Static Loaders (`ItemLoader`, `NPCLoader`...) loop over mods | Works' Loaders (items, characters, maps, combat, UI) loop over registered mods |
| New content gets IDs after vanilla's | **Data overlay**: the game loads content by path (`Rules\Items\<path>.item`...); Works checks each mod's `data` folder first, so mods add or replace files |
| `GlobalItem` / `GlobalNPC` | Per-item / per-character hooks that also run on vanilla content |
| `ModSystem` | Events (Part 2) |
| Mod data in `.twld`/`.tplr`; "unloaded item" placeholders | Saves already store items by path only; a missing item loads as a "?" placeholder (proven, below). Extra mod state goes in sidecar files |
| MonoMod detours for the rest | Harmony directly |
| Readable source | Scrambled names: a **mapping file** per game version (as Minecraft's Forge/Fabric do); Works and mods use the readable names |

**Proven (spike, Nov 2026, 64-bit under Proton)**:
- **Item overlay:** items load through one method, `ez2.b(string path, bool logError)`, which reads
  `<data>\Rules\Items\<path>.item` with `bk3.LoadFromBinaryFile<bk3>`. The `HelloItems` mod adds a Harmony prefix
  that serves `Mods\<mod>\data\Rules\Items\<path>.item` first. A new item, `works\hellothrowingknife`, loaded and
  went into the player's inventory, given the way the game's own console command `playerGiveItem` does it:
  `ez2.a(path)`, then `Bag.z3(item)`.
- **Making mod data without shipping game data:** a small tool loads a vanilla `.item` with the game's own classes,
  changes it, and writes the new file. It needs the game's type resolver set up first, as `tb.Initialize` does:
  create `af9`, call `b(true)`, `a(true)`, `av1()`, `d()`, then set `dds.a`. Real mods would make their files this
  way, on the player's machine or from code at load time.
- **Saves:** the item went into the save as `LIDP:P = works\hellothrowingknife` (`LibraryItemDefinitionProvider`), the
  path only. No mod types and none of the item's data are stored.
- **The stock, unmodded game loads that save.** The item shows as a "?" placeholder; the game logs the missing
  definition and returns a default one. The provider writes its path back unchanged when saved, so the item should
  come back when the mod is reinstalled (not tested yet).
- **Text:** item names and descriptions come from `qv.b("ItemNames/" + name)`, already patched in HelloWorks, so mods
  can add text the same way.

**Still to check:** the other loaders (characters `.char`, stores, dialogs `.udlg`, maps `.uzl`/`.uz`) and whether
one shared point covers them all. Most go through the generic `eoq.DeserializeFromBinaryFileCompressed<T>`, and
patching a generic method with Harmony is unreliable, so the plan is one patch per loader. Also: a stock save
round trip (mod item → stock save → mod back), and mod items that need new code, not just new data.

## Settings and UI for mods (as tModLoader)

Two separate systems, as tModLoader's ModConfig and its UI toolkit:

1. **Settings: `ModConfig`** (`src/Runtime/ModConfig.cs`). The mod declares a class with public fields and attributes
   (`[Header]`, `[Label]`, `[Tooltip]`, `[Range]`, `[Increment]`, `[ReloadRequired]`, `[Hidden]`; `[Label]` on enum
   members names the choices). Works finds it, writes `settings.ini` with comments and defaults the first time, builds
   the Mods tab rows (bool: tick box, enum: dropdown, int: slider) with a Restore defaults button, writes changed values
   on Accept and calls `OnChanged`. The mod writes no UI code; `GetConfig<T>()` gives it the values. `SettingsPage` (the
   low-level builder ModConfig's rows are built on; `SettingsPage.Add`) is for anything a config can't express; a mod
   can have both. Wall Vision uses a config class (`WallVisionConfig`).
2. **UI toolkit** (`src/Runtime/Ui.cs`). The game's own controls under readable names (`Ui.Label`, `Ui.Button`,
   `Ui.TickBox`, `Ui.Panel`, `Ui.Add/Remove/Move/Resize/Show/SetText/SetColor`), so mod UI looks like the game's and
   follows Works' interface scale and insets. The game has no named interface layers like Terraria's; instead mods
   attach to screens as the game builds them: `UiEvents.HudCreated` (the in-game screen, rebuilt after each load or
   relayout), `MainMenuCreated`, `OptionsCreated`; `GameEvents.Update(seconds)` each update; `Input.Pressed(Keys.X)`.
   These hooks are Harmony patches Works makes itself (new hooks are Harmony, not the patcher). Elements are the game's
   own control types, so a mod can go further with the game's API or Harmony. Example: `examples/HelloUI` (a session
   clock panel on the HUD, toggled by a key from its config).
   Tested in game: the panel, its border, the key toggle, the Hide button, both mods' generated settings pages, and a
   setting changed in the Mods tab applying at once. Not yet: keys in the game's own key-binding screen (the mod's
   config holds its key for now), dragging panels, tooltips, windows that take keyboard focus.

## The Minimap mod (`examples/Minimap`)

A larger test of the API: a HUD panel (UI toolkit) with a ModConfig (size, tiles across, corner, opacity, characters,
exits, toggle key), drawn from the game's own data through Works' world API (`World`, `Area`, `Character`,
`Ui.Custom`). Its first version reached past Works with scrambled names (aspect classes, a name field, a subclass of
the game's control); those became Works' `TileKind` classification, `World.Visible` and `Ui.Custom`, and the mod is
now built without the game.
- Isometric like the screen (the game's projection, a7m.vq: screen x from x - y, y from x + y), rebuilt 4 times a
  second into a texture.
- What the game's data says (measured, not guessed: a grid dump and the entities' names and aspects): everything solid
  has the `cd0` aspect ("SEA"); unnamed solids form the walls, named ones are props (desks, shelves, barrels), doors
  have `cnb` ("DEA"); exits are area transitions (`b0j`, "ATT") and zone transitions (`cdo`, "ZTT").
- The player as a gold dot and the characters the player can see as dots in their Tab outline colour (as eg0 picks it:
  gold for the player, sandy brown for passive, else the `adi.ae` table): "can see" = the game drew them this frame
  (from the drawing events), so stealthed or out-of-sight characters stay hidden.
- Exits in the game's transition colours (a23: blue to another area, red to another zone), only while open.
- The shroud: with the game's fog of war on (`dnn.h.a == edg.b`), only what the observer (`dnn.c.d`) has discovered
  (`b0b.b(observer)`) is drawn, as the world view does. Measured: 1,952 of 6,241 tiles hidden in a part-explored area.
- Placed bottom right by default, beside the action bar (judged from a screenshot at the player's 32:9 screen with
  30 % side insets: the top right covered the view ahead and an icon).
- Tested in game: layout against the screen in three places, the player dot, three NPC dots (blue: allies), exits.

## Saves and mods (copying tModLoader)

**What tModLoader does** (read from its source: `WorldIO.cs`, `WorldFileData.tML.cs`, `UIWorldListItem.TML.cs`,
and the same for players):
- Vanilla data stays in the vanilla file (`.wld`/`.plr`); mod data goes in a sidecar (`.twld`/`.tplr`) holding:
  `usedMods` (the names of the mods enabled when last saved), `usedModPack`, the mod versions at world creation,
  per-mod header data, and any mod save errors.
- **No warning when loading.** Instead, the world/player list shows a warning icon on any entry whose mods differ:
  hover gives a short line ("Missing 2 mods; 1 new mod"), click gives the full list of missing and new mods (and a
  changed mod pack). It compares names only, not versions. A second icon shows if a mod failed while saving.
- Content from a missing mod is kept as "unloaded" data and written back on every save, so nothing is lost when the
  mod returns.
- Before saving it copies the file to `.bak`; a corrupt save can be restored from it.

**How UnderRail saves** (from the decompiled code)
- A save is a folder (`Saves/<name>/`: `info.dat`, `global.dat`, `chunk0.dat`, `.map` files, `screenshot.png`).
- Saving deletes the old folder, or moves it to `<name> (previous)`, then writes a fresh one (`d6f`, the save
  method). Any extra file in the folder is lost on every save and must be written again after it.
- Items are stored by path only (`LIDP:P`), so a missing mod's items load as "?" placeholders (proven in the spike)
  and keep their path when saved: the game's own "unloaded item".

**Plan: the same, in UnderRail's terms**
- [ ] **Sidecar per save**, `Saves/<name>/works.json` (readable JSON, see the Rules), written right after each save:
      the enabled mods (`usedMods`, ids), their versions, the mods and versions when the character was created, Works
      and game versions, and mod save errors. Per-mod data (a Works API like tModLoader's `SaveData`/`LoadData`, as
      key/value data) goes in `works/<mod id>.json` beside it. Values are only strings, numbers, booleans, lists and
      objects (like tModLoader's `TagCompound`), never game objects. Files are written to a temp file and renamed, so
      a crash can't leave half a file. Floats are written round-trip exact. Large data (e.g. a custom map) is never put in JSON: it
      gets its own file in the game's format next to it, and the JSON names that file.
- [ ] **Unloaded mod data kept**: data belonging to a mod that isn't loaded is read and written back unchanged.
- [x] **Load Game screen** (LoadWarning.cs, Nov 2026): each save records the mods that were running
      (UnderRailWorks.json "running", in load order). Selecting a save shows "Mods: 2 missing, 1 added, 1 updated
      since this save" under the game's details (orange; red when a missing mod left data in the save). Load asks
      first (the game's message box) only when a missing mod left data: its data is kept either way. Order isn't
      compared. Saves from before the list only show missing mods that left data. Not done: an icon in the list itself.
      **Saves made inside a mod's zone** (Dec 2 2026): UnderRailWorks.json "zone" records the zone and the mod it
      needs (`Zones.OwnerOf`: the mod whose `Zones.Add` is in effect, else the mod whose `Maps\World\*.world` added
      its locale (ModWorldMap), else the mod whose data serves `Maps\Locale\Static\<id>.uz` when the game has none).
      While that mod isn't running, selecting the save shows a red "Made in <mod>'s zone <zone>" above the mods line,
      and Load asks first, naming the mod and saying the save stays as it is (without the mod the game refuses it,
      "Locale with id ... not found"). Running: nothing extra. modzone.sh checks it with Zones.Add (ModZone); the
      world-map and data-overlay owners (a campaign editor's zones) aren't run by a script.
- [ ] **Backup before saving**: copy the folder first. It must go outside `Saves` (e.g. `Saves Backup/<name>/`), or
      the game would list it as a save. The game's own `(previous)` copies only cover some saves.
- [ ] **Vanilla access stays (a Rule):** a save made with Works loads in the stock game; mod items show as "?". If
      the stock game saves over it, the game drops the sidecar (it rewrites the folder), but mod item paths survive.
      Works then treats it as a save without Works info: no warning.
- [ ] **To prove:** a mod item survives stock save → mod reinstalled; the game ignores an extra file in a save folder;
      the hook points for "after save", "load screen entry" and "before load".

**Built (Nov 2026): the state in plain variables, mod objects never saved** (`src/Runtime/Saves.cs`). Measured from
the game's code: a save folder is `global.dat` (the game state `cyt`, written by `d6f.b(folder, transitional)`) plus
bulk storage, where each visited zone is stored by `bl1.yp` (on every save, and when the player leaves the zone; the
zone-change autosave runs after that); the stock binder throws on any unknown type. So:
- **Placed characters are never saved.** A mod declares placements (`World.Place`); Works spawns them when their
  zone loads (after a save loads: once the player is placed, on the first update) and takes them out right before
  `bl1.yp` stores the zone, putting them back after a save (and re-applying the placement once the save's own
  redeploy has run: AutoUpdate blueprints reload their template data on deploy).
- **Mod quests** are taken out of the quest lists while `global.dat` is written; their state is kept in a global
  variable per quest (`works_quest_<id>` = `"active|completed|failed,read,index"`) and rebuilt after a load. The
  stock game sees a string variable, nothing else (the five "fail all active quests" scripts would otherwise hit a
  null quest definition).
- **Mods keep their own state in `Variables`** (bool, int, float, string only): saved by the game, ignored by the
  stock game, and kept even if the stock game re-saves the file.
- **SaveGuard**: the binder hook (`e6e.av5` -> `FnaMode.SavedName`) refuses any type from Works or a mod: the save
  fails (the game writes `SaveError-*.txt`) rather than becoming unloadable.
- Proven: a quicksave with a mod quest active and a placed character: `global.dat` holds only the variable, the
  stranger is in neither file, and the stock loader (`check-saves.sh --only <folder>`) reads all three files; after
  quickload the quest is active again and the stranger is back.
- The sidecar plan above stays for what variables can't hold (large or structured mod data) and the Load Game
  warning icon; not needed by anything yet.

## The content API (Nov 2026)

Researched per domain from the decompiled code (four specs with file:line evidence), then built and tested in game
through two example mods. Mods see only Works' types; the game's are inside.
- **World** (`World.cs`, `Characters.cs`): `World.Player`, `World.Visible`, `World.FogOfWar`, `World.ZoneId`,
  `World.Place(Placement)` / `World.Placed(id)`; `Area` (Name, Width, Height, `KindAt`, `Exits`); `Character`
  (Id, Name (settable: the data's and the entity's, the hover label), Level, Faction, Passive, IsDead, Kill, Health,
  MaxHealth, `Ability`/`SetBaseAbility`, `Skill`/`SetBaseSkill` by name (the game's own stat objects, then `efk.bl()`
  as its console does), Feats, Experience/GiveExperience (`awq.a`), `AttitudeToPlayer`/`SetAttitudeToPlayer`,
  `CanTalk`, `Variables`, `Inventory`). Spawning is the game's own helper (`vq.a(blueprint, zone, bt4)`, as its
  spawnEntity command); a placement's dialog is the game's dialog aspect (`bn5`), added as the game's scripts do.
- **Inventory**: Count/Has by code, Add by path (the game's GiveItemsJob way: lootable, "Item acquired"), Take by
  code (RemoveItemFromPlayerAction's way: "Item lost"), Money/AddMoney/TakeMoney (charons, `currency.sc`).
- **Variables** (`Content.cs`): `Variables.Global` (where all story state lives), `Variables.Zone`,
  `character.Variables`; primitives only.
- **Quests**: the game defines quests in code (`b4m`: `ao5.a(group, name, xp, oddityXp, text)`), has no stages (a
  multi-step quest is several quests), runs them through its quest controller (`ek2`: start, complete with XP, fail).
  `Quests.Add/Start/Complete/Fail/Advance/State/All/Active...`; the journal shows mod quests under their group.
- **Text**: `Text.Get("category/key")`, `Text.Set(mod, ...)` (a hook at the start of `qv.b`: Works' text first, in every
  language, in memory only). **Notify**: `Notify.Log` (the chat line), `Notify.OverPlayer` (floating text).
- **Dialogs** (`Dialogs.cs`): a builder (lines, options with `Condition`s and `Outcome`s, greyed options, branches,
  Next/End, `$(context.var)` tokens) from which Works builds the game's own dialog model (`azm`: Question = NPC
  line, Answer = option, junctions) on every opening; Works' conditions and outcomes are nodes of their own (dialog
  models are never saved). One hook: the start of `dka.amu` (open a dialog by name), which also serves
  `Dialogs.Override(character, name)`. The game's dialog window, speaker name and portrait, numbered options.
- **Events** (`GameEvents`): Update, NewGame, GameLoaded, ZoneLoaded(zoneId), Saving/Saved(folder),
  QuestChanged(id, state), CharacterDied, CombatStarted/Ended (Harmony on `d6f.arf/ari/arp/arg`, `ek2`, `amc`, `crp`).
- **Examples**: `examples/HelloQuest` (a quest and a conversation with whoever is nearest), `examples/TheStranger` (a
  new character at South Gate Station, a conversation, a quest paid in charons with an item reward), built without
  the game. `tools/testmods/WorksTest`: test keys (F10: 20 charons) and event logging.
- **Tested in game** (Nov 2026, test copy, 2560x720): spawn, Talk by clicking, branches by quest state, hidden and
  greyed options, money check/take/give, item reward, quest XP, journal entry, chat lines, quicksave (stock-loadable,
  checked), quickload (quest and stranger back).
- **Events added**: ZoneLoaded(zoneId, firstVisit) (first visit = the game's own test, `d6f.a(bfc)`, which copies the
  map's layer only then), DialogStarted/Ended (`zq.n1/n2`), ItemAdded to the player's bag (`dcw.g`),
  ExperienceGained (`amc.a(int, string)`).
- **More**: `Ui.Wrap/TextWidth` (the interface font), `Quests.Info/JournalText` (as the journal formats it, `eb2`),
  `Character.Say` (speech bubbles, `c0s`; the game also logs them), `Items.Code/Name` (item path -> code, name).

## Combat, HUD, windows, trade, effects (Nov 2026)

Researched from the game's code (specs with file:line evidence), built in `Combat.cs` and `Hud.cs`, tested in game.
- **Combat** (`crp`, the `d02` service): `TurnStarted`, `TurnEnding`, `RoundEnded`, `ModifyTurnPoints` (AP/MP after
  the refill, `d4n.a()`), `ModifyHitChance` (the three builders `euf.a` -> `bg3.a`; the game's targeting preview
  shows the changed value, measured: 0.62 + 30 points = 0.92 on screen), `ModifyIncomingDamage` (prefix of
  `nw.a(cwt)`, the one damage pipeline every source goes through: parts per damage type, `Scale`, `Cancel` = miss),
  `AttackResolved` (its postfix: HP lost, killed; a miss returns an outcome with a null damage list), `ByPlayer`
  from the attacker's uid (`cwt.i.d` vs the player's `efk.Uid`), `Combat.ActionPoints`, `Combat.Log` (the combat
  feed: `vr` + `bey.a` + `a7v.a`; `Notify.Log` goes to the chat feed, which a fight hides), `Notify.Over` (floating text).
  Character data has no link back to its entity: Works finds it by scanning the zone once, cached.
- **HUD** (`ci3` builds its parts once, in its constructor; a new `ci3` after loads and resolution changes):
  `Hud.Get(HudPart)` handles for the portrait, action bar, system bar, combat panel... (move/hide with `Ui`),
  `Hud.Visible`, `Hud.VisibilityChanged` (the game's F2 toggle resets every part). The decompiler names a field
  `m_x` when a method is also called `x`: the real field is `x` (found because Hud.Get returned nothing; the startup
  name check now also checks tables of lookups).
- **Points**: `Character.SkillPoints / AbilityPoints / FeatPoints` (the player's unspent points, `e3q` g/h/j and
  b/d/f; the game only lets you spend them on its level-up screen), `SkillNames`.
- **Merchants**: `World.Characters` (everyone in the zone), `Character.Stock`, `Markup`, `Trade.Opened`,
  `Character.MakeMerchant(store)` / `Placement.Store` (placed characters only: the merchant aspect plus the dialog
  aspect the barter screen takes, `aim(..., j7)`; without it the screen crashed), `Item.Value/Weight`.
- **Text boxes**: `Ui.TextBox(width, maxLength)` -> `UiTextBox` (Text, Changed: checked once per update): the game's own
  field (c68, set up as its split-stack dialog does). `Input.Typing`: a text field has the keyboard (a focused t3:
  mod boxes, the game's fields, its console; checked only when a key changed); Keybind.Pressed/Down are false
  meanwhile, as the game's hotkeys are. A click outside a mod's focused box gives the focus back to what had it before
  (focus service d1a: aa7 focused, aa4 set): the game's hotkeys arrive through the focused control, and with none (a
  box on the HUD kept it) no key reached the game. Tested: typing "kkk" doesn't fire the minimap's K; after a click
  away K and I work. (Test trap: a click on the world at some spots leaves the game without keys in the headless
  runner; click the bottom HUD edge with focus first.)
- **Key bindings go through the game's Controls tab** (Nov 2026; every mod key): `Keybinds.Add(mod, id, label,
  defaultKey)` -> `Keybind` (Key, Pressed, Down). The Controls list (ar4) holds Hotkey values and builds a row (cbx)
  per value; mod actions get Hotkey values from 100000 up, appended before the rows are built (prefix on ar4.a(size));
  Works answers their label (d1o.c, "Minimap: Show/hide") and key (d1o.a), and saves them on Accept in the mod's
  settings.ini (key.<id>; prefix on cbx.a(settings)), so config.dat never holds a mod's key. The game's own capture
  row and its conflict question work for them as for its own. A mod's settings page lists its keys ("change them in
  Options -> Controls"); the log notes two mods with the same default. Since Nov 30 2026: `Keybind.Rebind(key)`
  (binds and saves from code; false when another action has the key: both act), `Keybinds.Changed` (KeybindChange:
  from the Controls tab's Accept, a `SettingsPage.KeyField`, or Rebind) and `SettingsPage.KeyField(keybind, label)`
  (the capture field a cbx builds, taken out of its row; no conflict question there, the clash is logged). Tested:
  Rebind J / I (the game's Inventory: false) / None / U, a Controls-tab rebind to K, a KeyField rebind to L. Tested: rows shown, K captured, saved in the
  mod's file, K then toggles the minimap. (Trap: an enum default value on a public parameter, Keys defaultKey =
  Keys.None, made the build's retargeting resolve XNA: overloads instead.)
- **No buttons in mod settings** (decided Nov 2026, tried and removed): a settings page applies on Accept and can be
  cancelled; a button acts at once, can't be undone with Cancel, and needs a game in some cases (none on the main
  menu). Actions belong in the mod's own UI (e.g. HUD Layout's Layout button on the HUD). `Windows.CloseOptions(save)`
  stays (closes Options as Accept/Cancel would).
- **Options tab headers fit the window**: with the Mods tab added the headers ran past the tab control, and the part
  outside took no clicks (the game passes a click only to a control whose parent contains the point; measured:
  the Mods tab only answered in its first few pixels at 2560x720 with insets). Works narrows the headers so the last
  ends inside (`dpg.b(size)`).
- **Mod elements hide with the HUD**: the game hides its HUD part by part (`ci3.a(false)` from `dka.j()`: while the game
  menu, Options or the character sheet is open, or with the HUD toggle off). Every element a mod puts directly on the
  HUD (`Ui.Add` to the root, `Hud.AddPart`) is tracked and hidden with it, then shown again as the mod last wanted
  (a mod's own show/hide while the HUD is hidden is kept for later). Mods do nothing for it.
- **Mod HUD parts**: `Hud.AddPart(mod, name, element, x, y)` puts a mod's element on the HUD as a named part
  (`Hud.ModParts`, `Hud.PartAdded`), so layout mods move mods' panels like the game's; a rebuilt panel is added again
  and the layout re-applies the player's position. The Minimap and the Quest Tracker use it.
- **Open windows**: the game's windows with a title bar are `a9t` (title label, close button at the right, title height
  `a9t.i`), built anew as children of the in-game screen each time they open. `Windows.OpenWindows` lists them as
  `OpenWindow` (Kind: Inventory, Notes, Crafting, Oddities, Psi, Map, CombatStats, Barter, Container; Element;
  TitleHeight). The character sheet (`iw`) has no title bar of that kind.
- **Windows**: `Windows.Open/Close(Window.Inventory | Notes | Map | ...)` (the `ps` methods the HUD buttons call,
  refused while `ps.alg()`). **Trade.Open(merchant)** (`ps.amw`), **Prices.ModifyBuying / ModifySelling** (postfixes of
  `dvp.aqd`, `b6o.d`). `Character.IsMerchant`.
- **Status effects**: no registry by code in the game (types obfuscated, the console's lookup fails): Works builds one
  from the effect types it can construct (127 codes); `StatusEffects.Apply(character, code, turns)` through the
  game's own `br5.a` (stacking rules intact; tested: Agility Boost, its icon and countdown by the portrait),
  `character.StatusEffects`, `HasStatusEffect`, `Remove`. Since Nov 30: `StatusEffects.Apply(c, code, turns, stacks,
  refresh)` (a ModStatus's code too), `StatusEffect.Stacks` / `TurnsLeft` settable (stacks: the character's static
  effects off, `els.Stacks` set (its `c8()` recomputes them), on again, `efk.bl()`), `StatusEffects.Ticked`
  (`StatusTick`; postfixes `els.o()` / `els.e(double)`, the owner from the effect's `Context` (`ll.a()`)). Tested
  (tools/smoketest/rolls.sh): herculeanWithdrawal x3 took Strength 10 -> 7, set to 1 stack -> 9; its ticks logged.

## The drawing API in Works types (Nov 2026)

`DrawApi.cs`: struct handles around the game's objects (no allocations: the world pass runs them for every layer of
every frame): `WorldView` (a7m: Zoom, Clip, ShaderLayers, BeginWorldBatch), `DrawContext` (cp9: Device, EndBatch,
ResumeBatch, Batch), `GameBatch` (ob: Begin, End), `LayerShader` (cmk: Find, Effect, SetParameters), `Layer` (a2f:
Bounds, Source, Tint/SetTint, Id, Owner, Entity, IsFlat, Drawable, ShaderName/ShaderParameter, Draw, DrawAsGame,
IsPlainSprite), `LayerSet` (bym: Entity, HasOutline), `MapObject` (b0b: MapPosition, IsFlat, Character), `MapTile`,
`LayerView`. Equality is the game object's identity, `Key` gives it for identity tables, `IsNull` replaces null
checks. WorldDraw's events and Outlines take these; the game-typed helpers (Layers, Entities, Areas, WorldViews,
DrawContexts) are internal to Works now. UnderRailFixes was ported (mechanical) and is built without the game.
Proven pixel for pixel against the build before (old vs new, same save, 2560x720): keyhole 7 px apart (two shots
of the same build differ by 10), lines 0.6 px, fill 2.4 px, a scene without effects 0.

## Content packs: mods as data (Nov 2026)

Most mods in the most moddable comparable games are data, not code (Cataclysm DDA's JSON, RimWorld's XML Defs, Caves of
Qud's blueprints, WeiDU's dialog patches). A Works mod may hold `content/*.json` (with or without a DLL):
`text`, `quests`, `dialogs` (nodes with text, options, branches, `if` / `enabledIf` conditions, `do` effects) and
`placements`. Conditions and effects are small objects (`{ "money": 10 }`, `{ "skill": "Biology", "min": 10 }`,
`{ "takeMoney": 10 }`, `{ "startQuest": "id" }`...), all mapped onto the C# API, so packs follow the same save rules.
Format and the full list: the header of `src/Runtime/ContentPacks.cs`. Example: `examples/TheProspector` (no code: an
NPC, a conversation with a hidden and a greyed option, a quest, a reward). Tested in game: the conversation, the
options' conditions, the quest started and completed, the bandage taken, 25 charons paid. A bad entry is logged with
the file and skipped.
**Triggers** (CDDA's effect-on-condition, in small): `{ "on": event, filters, "if": condition, "do": effects,
"once": true }` for zoneEntered, questChanged, levelUp, itemAdded, equipped, statusApplied, characterDied,
dialogEnded, combatStarted/Ended, gameLoaded, newGame. Code mods extend the vocabulary with
`ContentPack.AddCondition` / `AddEffect` (`PackArgs` reads the arguments), `AddTrigger` (a new "on" event: the mod
adds the event's handler and calls `PackTrigger.Fire`) and `AddSection` (a new top-level section; `PackSection.Each`
goes entry by entry); Works' own sections and trigger events are registered through those two (Nov 30 2026), and
`ContentPack.ParseCondition` / `ParseEffects` build pack conditions and effects from code (`Condition.Holds`,
`Outcome.Apply` run them). Packs load after all mods' code so they can use them. Tested (tools/smoketest/extras.sh):
a custom section with parsed conditions, a custom trigger event with filters, "if" and "once", parsing from code. Tested: status, equip (with a DLL condition) and zone triggers fired; a "once" trigger did not fire
again after a quicksave and quickload.
Research on what else those games offer, ranked (per-save data, item/status/feat definitions, cancellable hooks,
equipment, loot, stealth, AI, crafting, dialog patches, a content registry): see TODO.md.

## Status effect events, levels, per-save data, the content index (Nov 2026)

- `StatusEffects.Applying` (set `Cancel` to refuse the effect), `StatusApplied`, `StatusRemoved` (removed, expired
  or replaced): `br5.a(els, ...)` and `br5.c(els)`, which every removal goes through. Tested: Agility Boost applied,
  expired 15 s later (3 turns out of combat).
- `Progression.LeveledUp(level)`: the character screen in level-up mode (`iw`, `a9m.b`) closed with Accept
  (`amm.a(cku.a)`, the base class's close-with-result; Harmony must patch it there, not on iw). Tested.
- (`WorksMod.Data`, plain values in the save's global variables `md_<mod>_<key>`, was removed before the first release
  (Nov 2026): one store for a mod's save data, `SaveData`. Unreleased builds' `md_` variables stay in old saves, unread.)
- `ContentIndex.Write()`: `UnderRailWorks-content.txt` with every item path = code (name), blueprint, store, dialog
  and status effect code (about 4,000 lines), for writing content packs and mods.
- Hook groups now install separately: one that fails (moved by a game update) leaves the others working (a failing
  group used to stop every group after it).

## Equipment (Nov 2026)

`Character.Equipment`: `[EquipSlot]` (Helmet, Armor, Belt, Boots, Shield, PrimaryWeapon, SecondaryWeapon), `All`,
`QuickSlots`, `Equip(item[, secondary])` (from the bag, the game's `bn.a` with Primary/Secondary: `None` equips
nothing), `Unequip(slot)` (into the bag). `Equipment.Equipped` / `Unequipped` for every slot change of any character
on the map (acd's private notifiers: `a(coh)` gets the **old** item, `b(coh)` the new one, because `c1.b()` is the
old value). Tested: armour off and on twice, events in order, the bag consistent.

## Progression (Nov 2026)

`Progression.ModifyXpNeeded` (postfix on `c2h.a(level, ExperienceSystem, intelligence)`: the level-up check and the
deduction on level-up both use it), `ModifyLevelPoints` (around e3q's private `a()`, the per-level grant; level 1 is
`b()` and untouched), `ModifyExperience` (prefix on `e3q.c(amount)`), `XpFor(level)`, `Oddity`. Tested: level 2
gave 40 + 10 skill points and an extra feat; the Oddity costs 4, 6, 8, 9, 12 became 2, 3, 4, 4, 6 at 50 %.

## Patching the game's conversations (Nov 2026)

`Dialogs.Patch(mod, "characters\\bigbret1", p => { p.AddOption(atLineText, text, goTo, when, effects); p.Line(...) })`
(WeiDU's EXTEND, in small): options on every stock NPC line whose English text contains `atLineText`, leading into the
patch's own lines; `"@"` goes back to that stock line, `"@text"` to another stock line. Applied in a postfix on
`aji.a(model, name)` (the loader `bmz.y3` reads the file fresh every time, then aji fills in the texts), so nothing is
written to the dialog files or the save. `Dialogs.StockLines(name)` lists a dialog's NPC lines. Content packs:
`"dialogPatches"`. Tested: WorksTest (code) and TheProspector (JSON) both added an option to Big Bret's first line;
the mod line showed, and "@" returned to Bret's stock line with all his options.

Low-level (Nov 30 2026): `DialogPatch.StockLines` (inside the patch function) gives the loaded NPC lines as
`StockLine` (Name, Text get/set, Options, OptionLines = the lines whose options show after it, the "options holder"
rule; `InsertOption(index, text, goTo, when, effects)`) and their options as `StockOption` (Name, Text get/set,
Index get/set = move, `HideWhen` / `GrayWhen(Condition)` ANDed/ORed with the game's own conditions through a
`WorksCondition` that also calls the stock `dnh.cw`, `Remove`). `AddOption` / `AddOptionGrayed` are built on them:
after the patch function, each matching line's OptionLines get `InsertOption` at the end, `"@"` still the matched
line; goTos are linked after the function, so lines may come after the options (one naming nothing is taken out and
logged). Tested (tools/smoketest/dialogcraft.sh, `interfacing\sgs_medicalcomputer` with Waylon): the empty line after
"Welcome... Main" with its text changed, "Access patient records" hidden, "Access medical inventory" removed, "Exit"
moved first and renamed, an inserted option to a patch line whose "@" Back returned to it, a greyed one, AddOption by
text and on the option-less "Welcome" line (landed on the next line): all as expected in the window
(Dialogs.LineShown and a screenshot).
Content packs (Nov 30 2026): a dialog patch's `"change": [ { "at", "option", "hideIf", "grayIf", "move", "remove" } ]`
changes the game's own options on the lines matching "at" (matched as AddOption matches lines; options by text or node
name), through `StockOption.HideWhen` / `GrayWhen` / `Index` / `Remove`, before the "add" options go in. Tested
(tools/smoketest/cleanups.sh, WorksTest's content/dialogchange.json, works.dialog outlines): an option removed, one
greyed, one moved first, one hidden, one naming nothing logged.

## Containers, loot and locks (Nov 2026)

- `World.Containers` (the zone's `c7j` containers), `Container` (Items, Add stock items, Remove, Position, Searched,
  Lock, `Open()` for the player without walking or the lock).
- `Containers.Opened(container, opener, firstTime)` (`c7j.mz`), `ItemTaken(container, item, taker)`
  (`c7j.kl`), `LootGenerated(target)` (around `ery.mx`, which rolls each entity's loot once, at its first deploy:
  first zone visit or spawn; the loot is saved, so only stock items may be added).
- `Lock` (Locked, Kind, Difficulty, Pickable, KeyCode, `TryPick(character)`), `Locks.ModifyAttempt` (Bonus or
  Force), `Locks.Attempted` (around `d2b.a(amc, LockType, int)`: no dice, skill + tool bonus vs difficulty).
- `Container.Owned`, `IsOwner(character)`, `Witnesses(thief)`: the game's theft rule without running it (`c3g.a(amc)`
  is not a check: it provokes; the owner test is `c3g.a(efk)`; protectors are `c3g.g()` ids and `c3g.d()` factions,
  and in mode `c2n.b` only those in the area whose vision `bm6.b(thief, false)` sees the thief count).
- Tested: loot rolled for the spawned NPCs; the nearest locker opened with 2 added stacks; a difficulty-30 lock
  opened with skill 16 + 50. The game's own rules held: picking a guarded locker, and taking from an owned one in
  view of its protector, both turned a guard hostile.
- Mapped but not yet in the API (`scratchpad/specs/loot-locks-stealth.md`, not committed): pickpocketing (`b87`),
  detection (`bui.a`, `cn8.agf`), traps (`qw.a`, `ds.fr`), crafting (`cwp.a`, `ahu.i`), corpse loot (`asy.a`).

## Stealth (Nov 2026)
Nov 30: `Stealth.Notice(observer, target)` / `NoticesAt(observer, target, tile)` for any target (the player-only ones
forward with World.Player; the setup is one `NoticeSetup`). Tested (tools/smoketest/actors.sh): a spawned Ironhead
gunner -> a spawned foundry worker 1.4 tiles away: noticing, within 10; the same gunner -> the player: within 8.3.

`Stealth.ModifyDetection` (postfix on `bui.a(target, detection, stealth, distance, sight, angle, light,
darkvision)`: awareness gained per scan step) and `Stealth.ModifyInstant` (`bui.a(detection, stealth)`: "seen at
once"). Sneaking is the status effect `stealthMode` (its `df` state sets `SpecialStates.g`). Tested: the instant
check ran (detection 90 vs stealth 16: seen at once) and was overridden; it runs about 300 times a second near a group
of guards, so handlers must be cheap. **Not yet seen in game:** the rate hook (the guards had already detected the
character before it sneaked, so the game skipped the rate); Difficulty Dial's "how fast enemies notice you" uses it.

## Noises and investigations; Noisemaker (Nov 30 2026)
- The game's "noise backup request": an NPC's AI cortex property `NoiseBackup_NextRequestLocation` (`ddq.an`, a `bt4`
  area name + position). The behaviours with the branch "FulfillNoiseBackupRequest" (`bwv` "soldier" and the ones
  built on it, `eqf` "dog", `fs` "neutralAnimal"; not `e61` "Rathound") copy it to `..._CurrentRequestLocation`
  (`ddq.am`), bark `CombatSpeakEvent.Special_HeardNoise`, trek there (`ceq` "TrekToBackupLoc"; with
  `CatchSightOnlyBackup` the ranged variant, to sight range) and clear it on arrival or failure (`eth.e`). Measured:
  gunners in the same room stopped about 1 tile from the spot; ones outside its walls stopped about 4 tiles away.
  The combat tactic `cqw` also reads it. The game itself only sets it for an NPC hostile to the player that is
  suspicious of them while they sneak (Advanced AI on): the player's position, no hearing, no walls, no radius.
- `Ai.CanInvestigate` (the behaviour tree, `bm6`'s `el7` field, has the branch), `Ai.Investigate(npc, tile)` (sets
  `ddq.an`; a stock type, saved), `Ai.InvestigatingAt`. `Stealth.MakeNoise(tile, radius)`: everyone in the player's
  area within radius who can investigate, not the party, not fighting. `ItemUse.Tile` (a throw's `ak1` target) and
  `Items.UseAt(user, item, tile)`.
- **Noisemaker** (examples/Noisemaker): a copy of the flare (the game's own throw targeting); at first its
  `Items.Using` cancelled the throw and made the noise at once (no animation, no flight, no AP: the owner noticed in
  game, Dec 1). Now the game's whole throw happens and `Items.Landing` (below) cancels the flare's landing and ticks
  `ExplosiveTick` (looped `Sound.Start`, volume by distance) and calls MakeNoise where it landed. Gap found: `Items.Code` of a mod's own item fails during Load ("Failed to locate service d67"); the mod
  uses Items.Add's documented code `works.<mod>.<id>`.
- Tested (tools/smoketest/noise.sh, the test save, 22 checks): MakeNoise radius 10 sent two neutral gunners 6 tiles
  away and a hostile one 6.7 away that hadn't seen the player; they walked from 6.3/6.1/6.7 to 1.0/1.1/4.0 tiles of
  the spot (the hostile one stopped at a wall, still unaware, no fight); the one 14 tiles away stayed; a rathound:
  CanInvestigate false. A stock flare and the Noisemaker thrown with Items.UseAt carry ItemUse.Tile; the Noisemaker
  made its noise and was used up. **Not working in the headless test:** the player's own throw (quick slot key, then
  a click on the tile): the aiming cursor shows, but the click throws nothing, a stock flare included, so the test
  input is the suspect; the game's own throw goes through `amc.a` -> `cp.b` -> `cp.a` (Items.Using), as UseAt does.
- **`Items.Landing`** (Dec 1 2026; `ItemUse`, cancellable): the flare's throw (capability `kh` "ThrowFlare", action
  `ekm`) picks the landing tile in `ekm.fr` (the aimed one, or a nearby one when it scatters: `awq.a` with `euf.c`
  of skill and distance) and queues one sequence `qy`: throw sound, the projectile's flight (`es2.a`), `c7` (the
  projectile taken off), then the landing: "NetFall" and "Flare" sounds, `blt` (the burning flare entity and its
  light), `awb` with `ekm.b` (creatures on the tile; `awq.a` with the thrower for hostile ones), `eu8` (a status on
  creatures of kind `d8o.g` around it). A transpiler routes `ekm.fr`'s `cix.g9(sequence)` through
  `ActivityHooks.QueueFlare`, which notes the sequence with its `c7`; a prefix on `c7.a()` raises the event (tile =
  the projectile's position then) and on Cancel removes the actions after `c7`. A prefix on `ix.g9` never saw this
  call although `ekm.fr` ran (not found out why; probably inlined). Only the flare's throw so far: each grenade has
  its own action class.
- Measured (noise.sh, 28 checks): the Noisemaker thrown with `Items.UseAt` landed 2.4 s after the call (animation +
  flight), the game used one up, no new object in the zone and no light (noise-landed.png); a stock flare thrown the
  same way left a burning `Flare` object on exactly Items.Landing's tile and lit the room (noise-flare.png). Throws
  scatter: aimed 31,21, landed 34,19. In a fight (a hostile rathound): AP 50 -> 35 at landing, landed 1.8-2.0 s
  after the call. A copy of the flare shares its cooldown ("throwFlare", 5 s, standing still in a fight): a fight
  that started under 5 s after a flare's throw refused the Noisemaker (UseAt False) in two runs. The player's quick-slot throw still can't be driven headless (Dec 1): `Q` (the slot's key) and clicking
  the slot both left the normal cursor and a click on the floor walked there, while other keys (I: inventory) work.

## Places that survive resolution changes (Nov 2026)

HUD Layout and Movable Windows 1.0 saved pixel positions per HUD size (`Part@2560x720=x,y`): after a resolution or
interface-scale change the layout was simply gone (and nothing kept a part on screen on a smaller HUD).
`Ui.Place(element)` now writes a place relative to the nearest edge or the centre on each axis (`R20,B150`: 20 from
the right, 150 from the bottom; `C`/`M` for the centre), `Ui.Restore(element, place)` puts it back on any size and
keeps it inside its parent, `Ui.Place(x, y, w, h, parentW, parentH)` converts old pixel entries, `Ui.KeepInside`
clamps while dragging. Both mods convert their 1.0 entries on first use. The game rebuilds its HUD after a resolution
change (new `ci3`), so HudCreated re-applies everything. Tested at 2560x720 and 1600x900 (a 1.0 entry from 1792x720
converted and kept its place relative to the edges).

## HUD anchors, grid snapping (Nov 2026)

- `HudAnchor` (nine), `Hud.AnchorOf(part)`: the game's own anchors, read from ci3's layout (portrait top left at
  10,10; system bar, zone security, alert top right; action, XP and ammo bars and the speed indicator bottom centre;
  combat panel bottom right; zoom indicator centre; feed and the speed/zoom buttons bottom left).
- `Hud.AddPart(mod, name, element, anchor, dx, dy)`: mods anchor their parts (offsets inward from the anchored
  edges); `Hud.At(anchor, element, dx, dy)`; `HudModPart.Anchor`. Minimap, Quest Tracker, Status Board use it.
- `Ui.Place(element, anchor)`, `Ui.AnchorOfPlace`, `UiCanvas.Text` (the interface font), `Input.Wheel`. `Ui.Place`
  returns null for an element not on screen (a removed panel), so pixels are never written.
- HUD Layout: a part keeps its natural anchor unless dropped in the opposite third; the wheel over a part picks the
  anchor yourself (Auto, then each of the nine); the overlay labels the anchor and draws a line to the screen's
  anchor point; snapping to a grid counted from the anchor (settings: on/off, size 2-40, default 10 like the game's
  margins; Shift drags freely). A drag follows a part by name when its mod rebuilds it. Tested in game.

## Mod windows, HUD lifecycle, tolerant hooks (Nov 2026)

- `Ui.Window(mod, id, title, w, h)` -> `UiWindow`: a title bar, a close box, dragged by the title (its place kept per
  mod in settings.ini as an anchored `Ui.Place`), Escape closes the topmost one: Works intercepts Escape in the game's
  key handler `dka.a(object, ane)` (`ane.a == 27`; the handler's `e()` closes the game's topmost screen or opens the
  menu), so the game menu doesn't open meanwhile. `Top` is where content starts; `Closed`; windows close with their
  HUD. Merchant Ledger, Vendor Directory, Loadouts and the After-Action Report use it. Tested: open (K), drag, Escape.
- `UiEvents.HudDestroyed` and `Hud.Exists` false on returning to the main menu (Hud.Current used to stay set, and
  mods kept acting on the dead HUD).
- A failing handler is logged (first 3 times) and only removed after 10 failures.
- `Progression.MaxLevel`, `CanLevelUp`.
- From a review of all mods: After-Action Report resets on load / new game; Vendor Directory skips hostile merchants
  and combat, and no longer rebuilds its window every second (that swallowed clicks on Trade); Contract Board
  bounties count only hostile kills; Neural Reallocation explains the level cap instead of taking the money;
  Minimap's hidden state survives HUD rebuilds and merchant squares follow zone changes at once; Difficulty Dial
  announces the detection setting; Loadouts opens with K by default.

## Temporary characters; switching mods (Nov 2026)
- Nov 30: `World.Spawn(blueprint, area, x, y, side, facing)` (any area of the current zone; the old one forwards with
  the player's area), `World.FreeTilesNear(area, x, y, radius)`, `Placement.Side` / `Placement.Facing` (facing only
  when created: Apply runs again after every save), `Character.SetSide(Side)` with the spawn rules (each side
  also resets the others' Passive and overrides). Measured: the game copies a character's override for "player" to
  "playerNativeAlly" on its updates (`efk.a`: `an[asp.c] = an[asp.a]`, or removes it); an Ally (faction
  playerNativeAlly) reads Attitude Neutral (no faction-table row). Tested (actors.sh): a spawn into StationAlpha-Level5's
  second area "room" (in World.Characters, facing 6), spawns facing 2 and 4.

- `World.Spawn(blueprint, x, y, hostile | Side)`: a character now, in the player's area, created once (a
  placement marked Temporary: taken out around saves, forgotten with its zone or on load, never re-created);
  `World.Despawn`; `World.FreeTilesNear(x, y, radius)`.
- `Side.PlayerOnly`: fights the player and no one else. An NPC's attitude to a faction is its own override
  (`efk.an`), else the faction table (`oj.abu`), else neutral; the spawn gets a faction no table knows plus an
  override hostile to "player". Measured: hostile rathounds at South Gate were killed by the guards in two seconds;
  making the guards Passive didn't stop them; giving the spawns the player's own faction turned the whole station on
  the player; with PlayerOnly the guards stayed out and the rathounds fought the player alone.
- Mods load at start. In a game the Mods tab's switches are greyed ("switched on and off from the main menu's
  Options"); at the main menu they apply at the next start, and the status says "On at restart" / "Off at restart".

## Stacked HUD parts; guarded locks (Nov 2026)

- Anchored mod parts sharing an anchor stack instead of covering each other: in first-added order (kept across HUD
  rebuilds), each visible part goes where it asked or just past the earlier ones it would overlap (down for top and
  middle anchors, up for bottom ones); re-stacked when one is shown, hidden or resized; a part the player moved with
  HUD Layout stays put (and is in the way where it is). Tested: Minimap and Quest Tracker both top left, stacked.
- `Lock.Guarded` / `Lock.Witnesses(thief)` (the lock's protection mode `d2b.o()` and its entity's owners), shared
  with containers (`Ownership`). Watchful Eyes' "no picking in view of a guard" now covers doors too. Tested: the
  guarded gate locker refused, no fight.

## Mod parts clear of the game's HUD at any size (Nov 2026)

Fixed offsets chosen at one resolution covered the game's parts at another (the game lays its HUD out per size
tier: at 3584x1440 the HUD is 2509 wide and every part is bigger). Now the game's visible parts are obstacles for
anchored mod parts: each overlap pushes the part past that obstacle along its anchored axis or sideways, whichever
moves it least and stays on screen; re-flowed when a game part is shown, hidden or moved. Obstacles are what a part
draws, not its control: the union of visible child controls (the portrait's control is 737x474, the target
portrait's covers the top centre while hidden), or the control itself when its children are hidden (zone security
icon; the combat panel `djx`, an 82-wide strip down the right edge: its round button, and in combat the AP bar).
Measured at 3584x1440 (logged as "hud: drawn parts"): the Layout button goes under the system bar beside the zone
icon, the Minimap beside the round button, the Status Board stays at the top.
HUD Layout's bar: snap on/off and grid size on the bar, dragged by its text (place remembered), hidden while a part
is being dragged, sized to the game's buttons at every tier. Tested at 3584x1440.

## Hovered character, resistances (Nov 2026)

`World.Hovered` (the world view's `dnn.an2()`, set each frame in `a7m.ag5` from its layer hit test, the thing the
game outlines white), `Character.Resistances` (`efk.Defense.af()[DamageType]`: `du2.a()` threshold, `du2.c()`
resistance), `Character.Detection`. Tested at 3584x1440 and 2560x720 with insets: the Scanner shows an SGS Sentry's
level, health, attitude, detection and resistances.
**Retracted (Nov 2026):** a "fix" here (`WorldHitTest`, shifting the mouse by the world view's inset offset in
`a7m.a(x, y, out bool)`) broke hovering and talking to NPCs with insets: the game's hit test was right all along.
Measured afterwards with a sweep over a stationary sentry and turret: with the shift 0 of 12 points hit, without it
11 of 12. The "proof" had been clicks aimed at the wrong pixels that the shift moved onto a character 384 pixels
away. Rule: verify a hit-test change with a sweep over a target that doesn't move, with and without the change.

## API packaging; what Works writes into saves (Nov 2026)

- Namespaces: the API is `UnderRailWorks`; plumbing the patched exe calls (UiScaleFix, FnaMode, SteamBridge, the
  display modes, the options tab, WorldDrawHooks...) is `UnderRailWorks.Internal` (the patcher finds those types in
  either place). `FixStartup` and `FixVersion` stay in the global namespace for good: exes patched by an older
  version call `FixStartup.Run` by that name and get its "patch again" message instead of a crash.
- Public data on API types are properties, not fields (a field can't become a property later without breaking
  every mod built against it). Mods' own `ModConfig` settings stay fields (they are the mod's, read by attribute).
- `Interface.PixelsPerUnit` / `ToPixels` / `CapturingSaveScreenshot` and `WorksSettings.Get` replace the internals the
  UnderRailFixes mod used.
- One Works version for everything, no API version (Dec 1 2026, docs/Versioning.md): a mod's `"works"` is the lowest
  Works version it needs, enforced; the API is experimental unless marked `[Stable]`.

**What Works and its mods write into saves (a promise: these names and formats stay, so saves keep their mod data):**
all are the game's own global variables with plain values, which the stock game keeps and ignores.

| Variable | Written by | Value |
|---|---|---|
| `works_quest_<questId>` | `Quests` (a mod quest's state; the quest itself is taken out of the save) | string "active\|completed\|failed,read,index" |
| `cp_<modId>_<triggerId>` | content packs' `"once"` triggers | bool |
| any name a mod passes to `Variables.Global` / `Zone` / a character | mods | string / int / bool / float |

Placed and spawned characters are never in a save (taken out around saving); mod dialogs, dialog patches, keybinds,
HUD parts and windows are never saved; mod settings live in `UnderRailWorks/config/<mod id>.ini` (Works' folder; `Mods/<mod>/settings.ini` until Dec 2026), mods on/off in `mods.ini`.

## Assets: pictures, sounds, texture packs, icons, menu art (Nov 2026)

The game loads every texture by name through one resource manager (`a4q`, the `cne` service: `GetResource<T>(name)`
-> a cache of `b5s` entries, `c == -1` never expires). Works makes that cache case-insensitive and puts a mod's
texture into it under the game's name, so the game draws it everywhere it would draw its own; a prefix on a4q's
private static `a(b5s)` keeps those entries from being disposed. Replacements are applied each update until all are
in, and before a menu background is built (`czo.a`). Hit-test masks stay the game's (keyed by name), so a sprite
sheet must keep its layout.
- `Assets.Texture(mod, file)` (PNG/JPEG, premultiplied on load like the game's content), `Assets.Sound(mod, file)`
  (WAV), `Assets.Replace(mod, gameAsset, file | texture)`, `Assets.Game(gameAsset)` (the texture the game draws now,
  from its resource cache `dr3.a().GetResource<Texture2D>`, so replacements included), `Assets.Export(gameAsset, png)`
  (Assets.Game's texture un-premultiplied, to edit), `Assets.Loaded` (what the game has loaded now: find the texture behind something on screen),
  `Assets.GameTextures`.
- **Texture packs without code**: `Mods/<mod>/textures/<game asset path>.png`, e.g.
  `textures/Portraits/Male/ag1_l.png`, `textures/Locale/Creatures/pl_ds/id.png`.
- Icons: names like `armors.12` are cells of atlases (`Icons\armors`, 33x33, ten a row) resolved by `ejh.b(name)`;
  most of the game asks it with the item definition's icon name `bk3.a3()`. `Icons.Add(mod, id, file)` gives a
  `works:<mod>:<id>` name `ejh.b` answers (`Icons.Add(mod, id, texture, source)` cuts one from a texture);
  `Icons.SetItemIconName(mod, itemCode, name)` makes `a3()` return a name (ours or a game one) for that code, and
  `Icons.SetItemIcon(mod, itemCode, file)` is Add + SetItemIconName. `Icons.Replace(mod, gameIconName, file)` answers
  a game name in `ejh.b` with a picture (`Feats.SetIcon` does it for "Feat.<key>"); gone when the mod goes. The quick-slot proxy saves the name it copies (`av.i`, `CP:I`, in `ejh.a(av, ...)`): a postfix puts the
  game's own name back, so saves never hold a mod's icon name (**not yet tested with an item in a quick slot**).
- `MainMenu.SetBackground(mod, file)`: replaces every main-menu concept art variant (`concept\*mm\<aspect>`); the
  logo is part of the art. BackgroundFit decides crop or letterbox.
- `MainMenu.AddButton(mod, text, onClick)` (Nov 2026): a button in the main menu's column, above Exit, in the
  game's style for the menu theme (`a8k.a(zt)`, colours copied from Exit). After `a8k.c()` the mods' buttons take
  Exit's place, Exit moves down by the column's spacing (1.5 button heights, 55 in Classic) and the panel grows
  upwards, so its bottom stays where the game put it. Added every time the menu is built. Tested at Small and Huge.
  Since Nov 30 2026 it is built on the low-level `MainMenu.AddButton(mod, text, onClick, MainMenu.GameButton after)`
  (right after one of the game's six buttons, all always built; Resume is only greyed): each game button moves down
  by the mods' buttons before it, the panel grows by them. Tested at 1280x720: "WT after Load" below Load Game, Mods
  and Co-op still above Exit, "WT at the bottom" after Exit; clicks reach the mod.
  Dec 1 2026: that one takes EscapeMenu.AddButton's `tooltip` and `availableWhen` and returns the same `MenuButton`
  (Text, Tooltip). availableWhen is asked as the mod each time the game builds the menu; false: not shown (as in the
  Escape menu; logged "main menu: not shown (availableWhen false): ..."). Tooltips get a "From <mod>" line as the
  Escape menu's do. Works' tooltips had no root on the main menu (only the HUD or Options) and were hidden with the HUD
  while the Escape menu is open (its rows' tooltips never showed): a tip now goes on the screen its element is on and is
  shown while its element is. Tested (tools/smoketest/menus.sh): the tooltip on "WT after Load", "WT unavailable" not
  shown, the Escape menu's "Test row" tooltip.
- `Ui.Window` also opens on the main menu when no HUD exists (over `a8k`; closed when a game starts, as HUD windows
  are on a new HUD).
- `Ui.Ask(..., alsoAllow)`: the save-name popup's box only types what is in its character list (`e4u.a(c68)`:
  letters, digits, space; `t3.a(char)` checks `m()`), so an address couldn't be typed. alsoAllow adds characters
  (Co-op passes ".:-"). Tested: `.`, `:` and the keypad's `.` go in.
- Tested in game: the menu background; the bandage's icon in the inventory; a texture pack recolouring the player's
  HUD portrait and the player's sprite sheet in the world; exports of icon atlases, a portrait, a sprite sheet.
  Never commit exported game textures: they are the game's files.

## Clock, item use, crafting, stealing (Nov 2026)

From the research notes' `clock-items-crafting.md` (not in the repo):
- `GameClock.WorldTime` (the save screen's play time; restocks and quest timers; runs in real time in combat),
  `TurnTime` / `Turns` (frozen in turn-based combat but for 5 s per player turn), `Paused` (`ps.ak4()`: dialogs, the
  menu, the character sheet; not inventory, loot, barter or crafting), `InTurnBasedCombat`;
  `GameEvents.GameTimeAdvanced(delta)` (`d6f.a(object, c4i)`, once per un-paused frame). The game has no day/night,
  rest, hunger or fatigue.
- `Items.Use(user, item, target)`: the item's first capability (`Definition.a2()[0].Value`) through a proxy
  (`ecf.a`) queued with `cp.b`, as the game's AI uses bandages; AP, cooldowns and the game's checks apply.
  `Items.Using` (cancellable; prefix on `cp.a(eu7, c5x, object)`, every user, NPCs too) and `ItemUsed`
  (postfix on `dea.dt()` of a consumable's action `a62`, the stack already taken).
- `Crafting.Crafted` (postfix `ahu.i()`: the blueprint's name, the items).
- `Stealing.Stolen` / `CaughtStealing` (`rc.a(coh)` / `rc.a()`), `Stealing.ModifySuspicion` (`b87.a(efk,
  efk, coh, double)`: per item; also the window's preview every frame; caught at 1.5 in all, no dice).
- `Crafting.All` (119 blueprints: id, name, category), `Crafting.Known`, `Crafting.Learn(id or name)` (`e3q.b(Type)`,
  stock blueprints only). `Stealing.Pickpocket(thief, victim)` (the Pickpocket ability `eag` through a proxy, as
  `Items.Use`). `Equipment.ToQuickSlot(item, slot)` (`bn.SwapIn`; `bn.a` skips medicine: a bandage's quick-slot flag
  `I:QQ` is unset in the data, yet players can slot it).
- Tested: the clocks (world time and the summed ticks agree to the millisecond over 5 s), `Items.Use` on a bandage
  (90 -> 180 health), the veto, both item events; crafting (Throwing Net learned, crafted in the window, ItemCrafted
  fired); pickpocketing (four items stolen from a Sentry at 0.33 suspicion each, then CaughtStealing);
  a bandage with a mod icon in a quick slot (icon shown) then a quicksave: no `works:` name anywhere in the save, the
  slot's icon field `CP:I` empty. **Not verified:** using an item from a quick slot in the headless runner (neither
  the key nor a click used it).

## Save data files, translations, mod APIs, hook order, error reports (Nov 2026)

- `SaveData.Of(mod)` / `WorksMod.SaveData`: structured per-game data (strings, bools, numbers, lists, dictionaries)
  in `Saves/<save>/UnderRailWorks.json` (folder: `d5x.d(name)`), written after each save, read when one loads,
  cleared on a new game; sections of mods not installed are kept. The stock game never reads it. Tested: written,
  restored by a quickload. Since Nov 2026 (review before the first release): written through a temporary file and
  `File.Replace` (a crash mid-write leaves the old file); one that can't be read is renamed `UnderRailWorks.json.bad`
  and the player told, instead of the next save replacing it with nothing; `Set` refuses NaN/infinity and types JSON
  can't hold, at the call (once one NaN made the file unreadable for every mod); a save the game failed to write
  (it catches its own errors and writes SaveError-*.txt; `global.dat` missing or older than the save) gets no
  UnderRailWorks.json and no `GameEvents.Saved`. Mod statuses of mods not installed are kept, and statuses are tied
  to the character's unique id (names repeat), with its key as a fallback for older saves.
- `WorksMod.T(key, args)` / `Translations`: `Mods/<mod>/i18n/<language>.json`; the language is the game's
  (`aji.a.a`, the Localization folder name; null: "english"), falling back to english.json, then the key. T is
  built on `Translations.Text(modId, language, key)` (null when missing), which looks in files added with
  `Translations.AddFor(translator, modId, language, file)`, then other loaded mods' `i18n/<modId>/<language>.json`,
  then the mod's own.
- `Mods.Provide(mod, api)`, `Mods.Api<T>(id)`, `Mods.Call(id, method, args)`, `Mods.Event(name)` / `Raise`.
  `Api<T>` with an interface of the asking mod's own (Nov 2026, as SMAPI's GetApi): ApiProxy.cs emits a class that
  implements it and forwards each member to the API object (methods by name and parameter types, properties and events
  through their accessors, enums converted by number), through compiled expression delegates (so the API's type
  may be internal). One collectible dynamic assembly per proxy (the interface may come from a hot-reloaded,
  collectible mod). A member with no match: null and one log line naming it. `Mods.Call` picks the overload whose
  parameters take the arguments, and logs instead of throwing.
- `HookOrder` (First, Early, Normal, Late, Last) on every hook's `Add`.
- A failing handler is always logged (whatever Log= says), counted on the mod's card in the Mods tab, and the player
  is told once per mod per session in the game's log.
- mod.json: `incompatible` (a mod that loads with an incompatible one is skipped with the reason), `homepage`,
  `issues`, `license`, `game`; `icon.png` (ModInfo.Icon).

## Item definitions, new items, tooltips (Nov 2026)

From the research notes' `items-stores.md` (not in the repo): every stat is on the definition (`bk3`); data-file items
share a cached definition per path and save only the path; crafted items (and `coh.c()`) carry their own copy.
- `Items.Definition(path)` -> `ItemDefinition` (Code, Name, Description, Icon, Value, Weight, MaxStack; weapons:
  Damage ranges, ActionPoints, CritChance, CritDamage, MinStrength; armour: Resistances / SetResistance,
  ArmorPenalty). `Items.EditDefinition(mod, path, edit)`: applied to the cached definition and whenever `ez2.b(path,
  bool)` loads it; never saved.
- `Items.Add(mod, id, basePath, edit)` -> `works\<mod>\<id>`, code `works.<mod>.<id>`: a prefix on `ez2.b` answers
  that path with the base definition's clone (`tw()`), edited. Saves hold the path; the stock game loads such a save
  (checked with tools/savecheck --only: global.dat, chunk0.dat, info.dat OK) and shows the item as "Unknown".
- `Item.Definition`, `Item.MakeUnique()` (`coh.c()`: its own definition, saved whole as stock types).
- `Items.EditTooltip(mod, (item, tooltip) => ...)`: postfix on `cq4.a(coh, efk, object, bool, bool, eg, c3n,
  double?, bool)`; `Tooltip.AddLine / AddValue / InsertLine / Find / RemoveLine / AddSeparator / InTrade`.
- Tested: a defined "Works Stim" (name, description, value 1234, weight) given and shown; the stock bandage renamed
  and revalued; a tooltip line on both.

## Music and sounds (Nov 2026)

- `Music.Replace(mod, id, ogg)`, `Music.Add(mod, id, ogg)` (the song table built in `b6d.c()`: `za.SourcePath` may
  be absolute), `Music.Choosing` (a hook: SongChoice.Song set to an id) (prefix on `c4m.ai6()`, the per-frame choice; ours is marked
  `works:<id>` in its current choice; the game takes over again when no mod answers), `Music.Songs`, `Music.Current`.
- `Sound.Replace(mod, id, wav)` / `Add` (the sound table: `d6c`'s SoundEffect set to the WAV's), `Sound.Play(id)`
  (intent-level, on `Sound.Start(mod, id, volume, loop, kind)`: a `SoundHandle` over the Guid `b6d.aeb` returns:
  `ad7` stop, `ad8` pause, `ad9` resume, `aea` volume, `aec` SoundState, `aed` heard volume; a mod's handles still
  playing are stopped when it is reloaded or switched off). `SoundKind` = the game's `c9z`: a Effects, b Ambient,
  c Music, e Interface (the options sliders, t1), d no slider (master only). Measured: one sound at volume 1 heard
  0.6 / 0.3 / 0.24 / 0.6 / 0.18 by kind = the bank's 0.6 x the config's 1 / 0.5 / 0.4 / 1 / 0.3. `Sound.Remap(mod, old, new)` (prefix on `b6d.aeb`), `Sound.Ids` (638).
- Trap hit while building it: `"x".StartsWith("\u0001")` is true under ICU culture comparison (control characters
  are ignored): the marker cleared the game's choice every frame and the menu music restarted ~50 times a second.
  Always compare game strings Ordinal.
- Tested: the mod's OGG played by the override, the area music back when it stopped.

## Console commands (Nov 2026)

The game has a developer console in the release build (the ` key in game: `ci3.k()` opens `j9`; Enter runs
`bdg.c(line)`; output `bdg.a(format)` with [cmd] [val] [param] [war] [error] markup). `Commands.Add(mod, name, help,
run => reply)` (run: the CommandRun, words and line) is answered in a prefix on `bdg.c(string)` before the game's table; `Commands.Print`,
`Commands.OpenConsole()`. Built in: `works`, `works.give <path> [n]`, `works.spawn <blueprint> [hostile]`,
`works.var <name> [value]`, `works.mods`, `works.content`. Tested: works.var and works.mods typed in the console.

## Stores and loot rules (Nov 2026)

- `Stores.AddRestock(mod, store, path, count)` / `AddOnce`: shipments (`d6w` with a `dcw` of the item; unique for
  once) appended to the store definition the merchant reads afresh on every (re)stock (postfix `c8j.a(string)`). Saved:
  the delivered items and the shipment name (a string the stock game drops at its next restock).
- `Loot.Add(mod, (character, container) => bool, path, chance, count)`: appended to the `c9y.c()` list while
  `ery.mx()` rolls an entity's loot (so the game applies durability and NPC auto-equip); Works' own RNG.
- Tested: the test merchant (store bigbret) sold the mod's Works Stim x3 and a JKK jacket; a spawned rathound's loot
  had the rule's Fabric Scraps x7.
- Nov 30: the low-level hooks under them. `Stores.Loading` (`StoreLoad`: the fresh `p9` of each `c8j.a` read,
  its `d6w` shipments as `StoreShipment`: name, fixed items `dcw`, random items `c9y` (`HasRandomItems`), unique,
  clears-stock, condition; Add / Remove); AddRestock / AddOnce are Works' handler there (first), same shipment names.
  `c8j.a` runs for `dvp.aqc` (stock check) and `dvp.b` (trade rules). `Loot.Rolling` (`LootRoll`: the top-level
  `c9y.c()` list of `ery.mx`, matched by reference to `ery.f()`, so nested tables don't fire it; Add(path, stacks,
  `LootEquip` = the game's AutoEquipMode), Remove); Loot.Add is Works' handler there (first). Tested (rolls.sh): a
  spawned foundry worker's roll emptied, a boning knife equipped Primary and 2 bandages in its bag; bigbret's own
  shipment removed, one added and delivered (Stygian Coin x13) beside Works' two.

## Mod status effects (Nov 2026)

`StatusEffects.Add(mod, id, name, description, icon)` -> `ModStatus` (`Apply(who, turns[, stacks])` -> ApplyResult,
`MaxStacks`, `Has`, `Remove`, `Ticked` (a hook with `StatusTick`; the old `OnTick` event removed Dec 1); code `mod:<mod>:<id>`). A food buff (`c9i`, whose name, icon and
description are data) with its code field rewritten and its MaxStacks (protected setter) set from the ModStatus (c9i's
own is 1, so br5.a capped every carrier at 1 stack before). Ticks: Works' handler on `StatusEffects.Ticked` (postfix
`els.o()`: an owner's combat turn; `els.e(double)`: true = a tick, every 5 s outside combat). **Never in a save file:** Works takes every `mod:` effect out of the player's and the loaded
characters' effect lists (found by code: the game applies a copy of the effect it is given) before `d6f.b` (global)
and `bl1.yp` (zone) write, puts them back after, records owner / time left / stacks in UnderRailWorks.json at
`d6f.arg`, and re-applies them after a load. Icons: stock names such as `Status.Poison`, `Status.PsiBoost`,
`Status.5`. Tested: shown by the portrait, ticking, absent from global.dat and chunk0.dat, recorded in the sidecar,
restored after loading the quicksave; the save passed the stock loader. Field-name trap again: `br5.m_c` is `c` in
the binary (the decompiler adds `m_` on clashes); every reflected field needs the fallback.

## Area triggers, usable objects (Nov 2026)

- `Triggers.Add(mod, zone, area, tiles, entered, left)` -> `AreaTrigger` (`PlayerOnly`, `Remove`): Works checks
  where characters stand 5 times a second (the game's own triggers are saved objects of the area: not used).
- `Placement.OnUse`: an object placed by a mod runs the handler when used (prefix on `bim.a(c5x, string, bool,
  bool)`); an object without a use of its own gets a plain `bim` (placed entities are never saved). `World.Use(user,
  placementId)`. Stock "device" blueprints (levers, consoles) have no use aspect: their uses come from the maps.
- Tested: the trigger's enter, a placed lever used through `World.Use` and with a real mouse click (the handler ran
  both times).

## Mod feats (Nov 2026)
Nov 30: `Feats.Remove(character, key)` (`an2.b(Type)`: the feat's `@as`, so OnLose; then `efk.bl()`),
`Feats.CanTake(character, key[, out why])` (the level-up list's rules, `Feats.WhyNot`, also behind
`CharacterCreation.FeatsAvailable`; the reason is the game's requirement `ToString`, e.g. "needs Agility 12"),
`Feats.SetIcon(mod, key, file)` for any feat (an icon alias for "Feat.<key>"; Feats.Add's icon goes through it, so
through ModFiles.Resolve). `Character.TakeFeat` is CanTake + Give + a point. Tested (actors.sh): Works Grit given
(Strength 10 -> 12) and removed (OnLose, 10); taken with a point; nimble refused "needs Agility 12"; the stock Nimble
showed the mod's picture on the character sheet's Feats tab.

`Feats.Add(mod, id, name, description, FeatRequirements { Abilities, Skills, Level }, icon)` -> `ModFeat` (`Key`
"mod_<mod>_<id>", `OnGain`, `OnLose`), `Feats.Give(character, key)`, `Character.HasFeat(name or key)`. A feat is a
class deriving `ai8` in the registry `ck.m_a` (key = type name lower case without a `d29` attribute); Works has one
`WorksFeat : ai8` (requirements as the game's `awr`/`bap`, gain/lose callbacks) and emits a subclass per mod feat
(System.Reflection.Emit, works on .NET 10) named by the key; texts via `FeatNames/<name>` and `Feats/<wn()>`; icons
answered for "Feat.<key>". A save keeps the key string (`ctu FR:FTN`); an unknown key is skipped by the game.
Tested: the feat given, listed on the character sheet with its description, its key in global.dat, the save
passes the stock loader, and loaded with the mod switched off it plays with the feat simply absent.
Not done: real stat modifiers (`cy()` static effects): a mod feat's effect is the mod's code (events, hooks,
HasFeat checks).

## NPC AI hooks (Nov 2026)

- `Ai.ChooseTarget` (postfix on the target node `bq1.f7()`: a handler may return another character; Works writes it
  as the AI's "PrimaryTarget" with the game's `bzv.a(amc)` and takes the "found" branch; never a Works-placed
  character, which leaves the map around saves), `Ai.Acting` (prefix on `cp.b(proxy, user, target)`, NPCs only:
  `Cancel` makes the node fail and the tree try something else), `Ai.TakingTurn` (prefix on `e1k.avi()`: `EndTurn`).
- `Commands.Execute(line)` runs a console line from code (mods' and Works' commands, else the game's own).
- Tested: with every NPC but a rathound ending its turn, the rathound targeted and fought the player alone
  (180 -> 69 health) while the station guards stood by. Not covered: weapon choice.
- `Ai.ShouldFlee` (true / false / null): postfix on `fh.f7()` when it is a tactic's root selector `or.j`; true picks the
  flee branch `or.k`, false the selector's next branch whose condition holds. Tested: the same rathound told to flee
  ran off and never attacked (health stayed 180).

## Cancellable events (Nov 2026)

`Trade.Opening` (prefix `dka.amw`), `ContainerOpening` (`c7j.mz`), `ItemTaking` (`c7j.kj`, the window's
"can remove"), `DialogStarting` (in the `dka.amu` prefix; `Name` can be changed to open another dialog; not barks),
`Crafting` (`ahu.i`): a handler sets `Cancel`. With the earlier ones (StatusApplying, ItemUsing, Locks.ModifyAttempt,
Ai.Acting) most player actions can be refused. Tested: trade, container and dialog refused.

- `Equipment.Equipping` (the player putting an item into a gear or quick slot): a prefix on the screen's move
  `c69.a(source, target, item)` when the target is a `PlayerGearItemSlotControl<T>`; refused, the move doesn't start.
  **Trap, twice:** `c69.a` takes the item out of the source (`A_0.yd()`, inside its condition) *before* it asks the
  target (`A_1.ye`), so refusing anywhere inside the move loses the item: first in the data slot's check
  (`ItemSlot<T>.c`), later in the target's `ye` once that was limited to "inside the move" (a screenshot looked right;
  logging the bag and gear showed the armour gone from both). Verify item moves by listing bag and gear, not by eye.
  Tested: refused -> armour in the bag, shirt worn; not refused -> armour worn, shirt in the bag.
- `GameEvents.ZoneLeaving` (From, To, Entry; prefix on `a0l.a(c5x, c2w, int, Point?)`, which every exit and script uses
  to queue the ChangeZone workflow) and `World.Travel(zone, entry)` (the same call). Tested: travel to lu-c1b refused,
  and done without the refusal.

## UI widgets (Nov 2026)

`Ui.Image(texture, w, h)`, `Ui.Tooltip(element, text)` (after 0.5 s, wrapped, kept on screen), `Ui.List(w, h, row)`
-> `UiList` (Items, Selection, Selected, wheel scroll, scroll bar), `Ui.Slider(w, min, max, value)` -> `UiSlider`
(Step, Changed, drag or click), `Ui.Choice(w, options, index)` -> `UiChoice` (click / right-click, Changed). Drawn
with `Ui.Custom` in the game's colours; input in Works' update (weak references, so a removed widget costs nothing).
Tested in a mod window: all five.

## Item kinds; decimal settings; content packs for the new APIs (Nov 2026)

- `Item.Kind` (Weapon, Armor, Shield, Component, Ammo, Currency, Throwable, Consumable, Other: from the definition's
  class), `Item.Tier`, `Item.Condition`, `Item.GetValue / SetValue(key)` (the item's own CustomProperties: saved with
  it, primitives only, ignored by the stock game), `Items.All(kind)`.
- ModConfig: float/double fields get sliders (Range, Increment as the step); string fields show their value with a
  pointer to settings.ini.
- Content packs: `items`, `itemEdits`, `stores`, `loot`, `music`, `sounds` (packs without code get a stand-in mod for
  the APIs). TheProspector defines "Prospector's Lucky Pick" (a boning knife renamed, 15 % crit), sells it once at
  bigbret, edits the bandage's description and adds a loot rule. Tested: the knife in the merchant's stock with the
  pack's name, description and crit chance.

## Hot reload (Nov 2026)

`works.reload` (console) re-reads mods' pictures and texture packs, translations and every ModConfig from disk. Code
needs a restart (.NET can't unload a mod's DLL that Harmony has patched into; content packs' dialogs and quests are
registered once). Tested: a texture pack portrait changed on disk from red to green, shown after works.reload.

## Stat bonuses for mod feats and statuses (Nov 2026)

`StatBonus.Ability / Skill / Evasion / Dodge / Fortitude / Resolve / Initiative / Detection / Health / CarryCapacity /
Psi / PsiRegeneration`: the game's own flat modifier objects (`ax6`, `dpw`, `a6z`, `bel`, `ddl`, `ciw`, `b5x`, `ds1`,
`dxd`, `bgl`, `d72`, `emn`; matched by their StaticEffects description keys). `Feats.Add(..., bonuses:)` returns them
from the feat's `cy(efk)` (collected by `efk.bl()` while held, never saved); `StatusEffects.Add(..., bonuses)` puts
them into the status carrier (stripped from saves with the status). Tested: Strength +2 from a feat and Agility +1
from a status shown green on the character sheet; a save with both passes the stock loader.

## Mod abilities (Nov 2026)
Nov 30: `ModAbility.CanUse(user, target[, out why])`, `UseAs(user, target)` (any user; `Use(target)` is UseAs with
the player), `CooldownLeft` settable (one cooldown per ability, whoever used it), `OnBar` (false: off Works' bar, the
key still works) and `Ui.AbilityIcon(ability, size)` (the bar's icon, click included; the bar is built from it).
Tested (actors.sh): Zap used as a spawned gunner on the player (10 damage, cooldown 2, a second use refused); cooldown
set 0 / 1 / 9 -> 0 / 1 / 2; Second Wind off the bar and its icon on the HUD (screenshot).

The game's own abilities (`c3n` and co.) are saved in the character and would crash the stock game, so a mod ability
is Works' own: `Abilities.Add(mod, id, name, description, icon, apCost, cooldown, target, key)` -> `ModAbility`
(`Available`, `Range`, `Used` (a hook with `AbilityUse`; named `Activated` until Dec 1, when the old `Used(user, target)` event went), `CooldownLeft`, `Use(target)`). Each mod with abilities gets an ability
bar (a HUD part "Abilities", anchored bottom, so HUD Layout moves it): icons with AP cost, cooldown count, greyed when
short of AP, tooltips; a click or the key uses it. Character targets: point at the character and press the key
(Works never has to swallow a world click). AP is spent in turn-based combat on the player's turn; cooldowns in
turns (`GameClock.Turns`) are stored in the mod's per-save data (`works_ability_<id>`). Icons load when first drawn
(no graphics device during Load). Tested: a click healed 90 -> 110 and the second click was refused by the cooldown;
F7 on a sentry did 10 damage once; in combat 15 AP spent (50 -> 35) and a second use refused.

## Combat.Damage (Nov 2026)

`Combat.Damage(target, amount, type, source, resistances)`: `Defense.a(new cwt { b = true (hit), q = resistances,
f = [csk(type, amount)], i = new ap9(source) })`, as the game's scripted damage does (bv7, a5e bleeding). Goes
through evasion/shields/resistances, the combat log, death and Works' damage events; returns the health taken.
Tested: 500 to a rathound -> 499 ("evades 1"), died, CharacterDied fired; 10 electricity shown in the combat log.

## Bounty Hunter, and what it (and a review) found (Nov 2026)

Bounty Hunter (examples/BountyHunter) uses an ability with a character target, a mod status with stat penalties on an
NPC, a feat with requirements and a bonus, death events, money, a window with a list, translations and a decimal
setting. Tested: mark a rathound (B), kill it, 12 charons paid, ledger (Y) with the translated texts. Found and fixed:
- **Statuses are gone at CharacterDied** (measured: none left; the game clears them while the character dies). New
  `Combat.CharacterDying(victim, killer)`: a prefix on the same death method (`amc.a(cwt, bool)`; Dead is already
  set by the blow there); the killer is found by the blow's recorded Uid (`cwt.i.d`). (Dec 1 2026: merged into
  `Combat.Dying(DeathAttempt { Character, Killer })`, now also asked for scripts' direct deaths, and `Combat.Died(Death)`.)
- **HUD parts were keyed by name only**: two mods' "Abilities" bars knocked each other out of the stacking.
  `HudModPart.Key` = mod/name; HUD Layout uses it and takes over entries saved under the old "mod:<name>" keys.
- **Two mods' default keys**: both actions fired. Now the second mod's action starts unbound (logged); a key the player
  chose is kept. WorksTest's F6/F7 had clashed with Vendor Directory and Minimap all along.
- **build.sh's mod() copied only the DLL and mod.json**: now every file but the source (i18n/, art, sounds).
- i18n: `en.json` accepted for English; a missing text is logged once per mod.
- `ModConfig.Changed` event; `ModAbility.ApCost` / `Cooldown` settable.

An independent review of the day's code found, all fixed:
- Widgets and ability icons in closed or hidden windows still took clicks and tooltips; tooltips kept removed
  elements alive. `Ui.IsShown` (every parent visible up to the live HUD / Options) and `Ui.IsHot` (Works' controls
  track the game's own MouseEnter/Leave, so a game window above them blocks them too).
- Ability clicks and keys while the HUD is hidden or the game paused (checked: not paused in turn-based combat).
- `works.reload` didn't re-read settings.ini (ModSettings.ReadAgain), and scanned switched-off mods' texture packs.
- `Equipping` was asked every frame while dragging (the cursor's drop check): now once, before the move (`c69.a`).
- `Item.Condition` was 0 for items without durability; `Item.SetValue` refuses non-plain values (they're saved in the
  item, II:CP, and would break the save for the stock game); sliders format with the invariant culture (U+2212 minus
  under ICU); a widget handler that throws is reported for its mod and doesn't stop the others.

## Allies, followers, game key clashes; Beastmaster (Nov 2026)

- `Side.Ally`: the spawn joins the game's "playerNativeAlly" faction (the one it gives the player's force fields),
  so the faction table makes it the player's friend and the player's enemies' enemy, both ways. Tested: an allied
  rathound targeted and killed a hostile one ("killed by Rathound") and survived.
- `Character.Follow(leader, distance)` / `StopFollowing` / `IsFollowing`: out of combat, every 0.5 s a follower more than
  distance tiles behind is ordered (the movement aspect `ale.a(tile)`, as the game's AI moves) to a free tile near its
  leader; in combat its own AI fights. (The game's own follow goal `aqs`, AI properties FollowTarget/FollowDistance,
  exists only in the "soldier" AI.) Tested: followed the player across the station.
- **Mod keys against the game's**: once the game's key table exists (`cnk.aq1().e().c()`), a mod default on a game key
  starts unbound (logged; a key the player set is kept and reported) and the game's whole table is logged once. It
  caught G (Crafting), B (Recharge Shield), Y (quick slot 6), F9 (Quick Load) in my own mods. Mods should use
  `Keybinds.Add`; keys read with `Input.Pressed` can't be checked.
- Beastmaster (examples/Beastmaster): Call Companion (J) summons an allied rathound for N turns, follows, HUD part with its
  health and time left; one at a time; the cooldown is in the save data. Tested: called, HUD part, quicksave with it
  present -> stock loader OK, quickload: companion not in the save, cooldown kept.
- WorksTest's autorun.txt takes `wait <seconds>` lines (whole test sequences without typing in the console).

## Mod recipes (Nov 2026)

`Crafting.AddRecipe(mod, id, name, category, resultPath, RecipeSlot.Item(label, code, skill, count) / AnyOf(...))` ->
`ModRecipe` (Count, KnownByDefault, Known / Learn / Forget per save in the mod's save data), and a `recipes` section in
content packs. A game recipe is a blueprint class (`cwp`) known by type in the save (PC1:B), so a mod one learned the
game's way would break the save for the stock game. Works' blueprint object (one emitted subclass: `cwp`'s abstract
Name / TechnicalName / Quality / Category getters have obfuscated names, overridden with DefineMethodOverride) is
added to the crafting window's lists in a postfix on `eed.c()` (its private `i` all, `j` craftable, `k` rows, through
its own `a(cwp)` / `c(cwp)`); its slots are the game's `cgo(eh0(codes, skill), label, optional, count)` and its result
`ez2.a(path)`. Crafting is the game's own (component slots, skill checks, components used up, ItemCrafted). Tested: 2
bandages + 1 flare -> a health hypo (5 -> 3, 3 -> 2, ItemCrafted fired), a JSON recipe for a mod item, a save after
crafting passes the stock loader.
Low-level (Nov 30 2026): `AddRecipe(mod, id, name, category, Func<RecipeCraft, Item> make, slots)`: `WorksBlueprint.by`
calls make with the crafter (`Combat.OfData` of the game's efk) and the slot items; the path overload is built on it
(`Items.Create(Result, Count)`, read at craft time). `Items.Create(path, stacks)`: a free item (`ez2.a`). The crafting
window's preview (`ahu.h`) builds the result through `cwp.a` -> `by` on every slot change, so make must not change the
game. Measured: the bag stacks by code (`coh`'s comparer: `Definition.a5()`), so a unique-definition result keeping
the hypo's code merged into a stock hypo stack; give such results their own code. Tested (dialogcraft.sh): "C1 Tonic"
(health hypo, unique, own code, value 777, values) crafted from 2 bandages by CraftAs, the same after save + load,
the save passes the stock loader; the Field Kit (path overload) still crafts.

## Hunger; Item.Uses (Nov 2026)

- `Item.Uses`: the names of the game's capabilities on the item's definition (`Definition.a2()`: "Food" for food,
  the capability `b0p`...), so mods can tell food from medicine.
- Hunger (examples/Hunger): satiety drops with GameTimeAdvanced, food (ItemUsed + Uses "Food") refills it, Hungry /
  Starving mod statuses with StatBonus penalties, a HUD meter, per-save state written in `Saving`, `hunger.set`.
  Tested: 25 % hungry, 5 % starving (icon, red meter), eating canned fish -> 45 %, status gone; quicksave at 20 %,
  changed to 90 %, quickload -> 20 % and one Hungry status; the save passes the stock loader, the state is only in
  UnderRailWorks.json.
- WorksTest's autorun.txt is also picked up mid-game (checked every second): test steps after the load without the
  console.

## mod.json "startsOff" (Nov 2026)

`"startsOff": true`: a mod mods.ini doesn't name yet starts switched off (written as `<id>=0`, logged); the player
switches it on in the Mods tab. For gameplay rules a player should choose (Hunger has it). Tested: Hunger removed from
mods.ini -> "starts switched off", Hunger=0 written.

## Moving characters (Nov 2026)

`Character.MoveTo(x, y)` (the movement aspect `ale.a(tile)`: pathfinding at its own speed; not in turn-based combat)
and `Character.TeleportTo(x, y)` (`a0l.a(c5x, area, position)`, the game's scripted placement). Tested: the player
teleported (16,1) -> (16,5) and walked back to (16,1).

## works.perf, hook dispatch, a second review (Nov 2026)

- `works.perf [seconds]`: times every mod's handlers per hook (Stopwatch only while on), then logs the busiest by mod
  and hook, process allocation (MB/s, via .NET's GC.GetTotalAllocatedBytes by reflection) and GC counts. Measured at
  2560x720 with the keyhole on: UnderRailFixes ~94 ms/s (its DrawLayer is the keyhole drawing layers into its picture,
  work the game would do anyway), the game alone allocates ~84 MB/s and does gen2 collections by itself.
- `Hook.Run` no longer allocates a closure per call, and the per-layer world hooks loop over their handlers directly:
  process allocation 143 -> 124 MB/s. The wrapper objects per layer remain (~13 MB/s).
- Second review, fixed: "Craft all" looped forever when a mod refused crafting (eed.a loops while its button is
  enabled; eed.b() re-enabled it; now a refused craft leaves it off; tested, one refusal, game responsive); a gear
  swap could lose the item coming back (now asked once, before the move); HUD Layout brought a reset part back from its
  migrated old keys (old keys cleared after migration); followers re-pathed every 0.5 s (now only when the leader moved
  on or the follower stopped). Checked safe by the review: mod blueprints never reach a save (only the selected
  blueprint's name string, which the stock game ignores), CheckGameKeys runs after config.dat's bindings.

## Ambushes (Nov 2026)

examples/Ambushes (startsOff): on returning to a zone, a chance of a pack (World.Spawn PlayerOnly, 5-8 tiles away,
gathered round one tile); clearing it gives experience; an `ambush` console command. Tested: 3 rathounds sprang, the
station's guards stayed out, killing all three gave 100 XP ("You gain 100 XP for clearing an ambush").

## Map markers (Nov 2026)

`Markers.Add(mod, id, zone, x, y, label, colour, area)` / `Remove` / `Of(mod)` / `All` / `Here`, `Markers.Changed`: kept
in each mod's per-save data (`works_markers`), so per game and never in the game's files. The Minimap draws `Here` as
diamonds, on its edge in the marker's direction when farther away ("Show markers"). Found here: SaveData returned a
value as it was stored this session (a typed list) but as JSON read it back after a load (List<object>), so the same
Get gave null before and a list after. `SaveData.Set` now stores the JSON shape at once (lists as List<object>,
dictionaries as Dictionary<string, object>, numbers as double). Tested:
a near marker on the map, a far one on the edge, both back after quicksave + quickload.

## Cookbook (Nov 2026)

`tools/cookbook/Cookbook.cs`: one example per API area, built by build.sh as a mod (not shipped), turned into
`docs/Cookbook.md` by `tools/cookbook/cookbook.py`; its `cookbook` console command runs every example (all 15 ran in
game). Writing it found: `Tooltip.AddLine` needed a colour (now optional), and `UiEvents.HudCreated` misses the HUD
that already exists when a mod subscribes late: `Hud.WhenReady(mod, build)` runs now and on every rebuild.

## Exported characters (Nov 2026)

The game exports the player at its end (a workflow step, `b7j` -> `d6f.arv()`) as an `ajk` (version, DLC list, the
player's `e3q`, date) in `My Games/Underrail/Characters/<name>.char`: BinaryFormatter with the save binder, read by a
new game's Import (`e7u` dialog, `ajk.a(path)`; the creation screen `iw` takes `ajk.a` as its character). So an
export follows the save rules: the stock game must read it.
- Around `ajk.b(path)` (writing): `CharacterCreation.Exporting(path)`, mod statuses stripped (and put back), and the
  mods' `CharacterData` (a SaveData section per mod, "character:<mod>", saved with the game) written to
  `<name>.char.works.json`.
- `ajk.a(path)` postfix reads the side file; when the creation screen takes that character (`iw.a(object, el5)`), its
  data goes into the new game (the game makes its new-game state before the creation screen), and
  `CharacterCreation.Imported` fires when that game's first zone has loaded. Loading a save instead drops it.
- Mod feats travel inside the .char as their key (the stock game skips unknown keys, as in saves).
- `World.ExportPlayer()` / `works.export`; `check-saves.sh --only` takes a .char (read as the import reads it).
- Tested: a player with a mod feat and a mod status exported: the .char has the feat's key, no mod status, no Works
  types, and the stock game reads it (`asd.char -> ajk`); New Game -> Import -> the mod feat on the Feats tab, and the
  new game started with the exported CharacterData. Deleting an export in the dialog (its confirmation, `e7u.b.g0("Y")`) deletes the side file too (tested).
  Later, with mod skills: Survival 12 and Scavenging 30 exported (one side file, two mods), imported into a new game:
  Survival 12 there.

## Stat rules: Stats.Modify, skill weights, the game's feats (Nov 2026)

- `Stats.Modify` (StatRebuild: Character, Add(StatBonus)): a prefix on `efk.bl()` (the rebuild of every stat) adds the
  handlers' bonuses to the character's effect list `z` (not saved) and a finalizer takes them out again.
  `Stats.Refresh(c)` rebuilds now. Flat bonuses go in before the game's percentages (+7 dodge showed as +8 with
  Nimble's percentage), as the game's own.
- `Skills.SetAbilities(skill, {ability: weight})` / `SetSynergies`: a skill's value is points x (1 + the best related
  ability's weight x factor); each skill class names those in `fi()` / `fj()`, postfixed for every skill class.
  Tested: Melee 22 -> 17 with Intelligence x2 instead of its own.
- The game's feats: `Feats.SetRequirements(key, ...)` (postfix `j0`), `Feats.AddBonuses(key, ...)` (postfix `cy`),
  `Feats.SetDescription(key, text)`; only the classes of changed feats are patched (when changed; queued before Works'
  hooks are in). Mod feats' Level requirement now reaches the game (`c6x`). Tested on Nimble: Stealth 16 -> 29 with
  +13, the sheet shows the new text and "Agility 12, Level 9".
- `Character.Defense` (Dodge, Evasion, Fortitude, Resolve: the Defense tab's values) and `Character.Initiative`.

## Character rules (Nov 2026)

`CharacterRules`: AbilityPointsAtCreation (game 5, over abilities starting at 5), SkillPointsAtCreation (120),
FeatsAtCreation (2), SkillPointsPerLevel (40), AbilityPointEveryLevels (4, below the level cap), FeatEveryLevels (2),
AbilityMinAtCreation (3), AbilityMaxAtCreation (10). The game's numbers are `aiy` static readonly fields, which .NET
compiles into the methods using them, so Works adds differences after the game's steps: postfixes on `e3q.b()`
(creation) and `e3q.a()` (level up) on the point counters (fields `c`/`d`/`e`: the decompile's `m_c`... are ILSpy's
renames), `c3p.a()` (the creation screen's "can raise", up to the maximum at level 1) and `e44.a(e3q)` (the creation
rows' minimum). The results are plain numbers in the save and exports. Tested: 8 points at creation, Strength to 12
(+ gone), Dexterity to 1 (- gone), 150 skill points.
**Trap found:** an exception in a postfix goes into the game: the first version (a null field) made New Game do
nothing, silently. Every rules postfix now catches and logs.
`Skills.SetSynergies` tested: Throwing 0 -> 15 from Melee (a synergy only adds below the level's skill cap, as the game).

## The Steam helper crashed (Nov 2026)

`UnderrailSteamHost.exe` (the 32-bit helper for Steam / GOG calls in the 64-bit mode) was built with Arch's Mono `mcs`,
whose mscorlib holds `Queue<T>` (in .NET Framework it is in System.dll): under Wine Mono the helper died loading
`GalaxyRunner` (TypeLoadException in the game's console log), Works started a new helper for every call and every
answer was an error, so Steam calls (achievements) never reached Steam. Built now against
/usr/lib/mono/4.8-api (`-nostdlib`): one helper, InitSteam answers. The same build line is in UnderRailFixes 1.x
(github.com/Rhiyo/UnderRailFixes, build.sh), which shipped it in v1.0.5-v1.0.10's 64-bit mode.
With the helper working, a test run's game found the running Steam client by itself through `steam_appid.txt` in the
game folder (InitSteam -> 1 with no Steam environment): the test copies have no steam_appid.txt now (run-underrail's
launch.sh removes it unless WITH_STEAM=1; check-saves.sh no longer copies it). Measured: InitSteam -> 0 in test runs.

## New abilities and skills (Nov 2026)
Nov 30: `ModSkill.ValueFor(character)` (the player's Value; 0 for anyone else: only the player has points) and
`ValueFor(character, points)` (the formula with that character's abilities). Tested: 10 points -> 10 for the player,
11 for a gunner (Constitution 6).

The game's abilities and skills are fixed lists of its own classes inside the character (bn2 / ech), saved in saves
and exports, so mod ones are Works' own (player only): `CustomStats.AddBaseAbility(mod, id, name, desc, start)` /
`AddSkill(mod, id, name, desc, {ability: weight})` -> `Base` (points, in the mod's CharacterData: saved, exported,
imported) and `Value` (a skill: points x (1 + best weight x the game's ability factor `c2h.d`), abilities game or mod).
The character screen (`iw`) gets an "Other" tab after the game's (postfix `iw.c()`): +/- spend the game's own ability /
skill points (the counters' setters `e3q.b(int)` / `d(int)`, which raise the change events; the game's Base / Skills
tabs' refresh `a()` is called so their "remaining" stays right), creation range from CharacterRules, the game's
per-level skill cap `csn.a(level)`; Cancel (`amm.a(cku.b)` on the screen) restores the values it opened with, as the
game restores its points. The game's "spend all points" checks count them. Effects are the mods' (Stats.Modify...).
Tested: creation (Luck 5 -> 8, Survival capped at 15 at level 1), level up (Survival +5 then Cancel -> 0 and 40 points
back; +10 and the rest on game skills, a feat, Accept), quicksave, changed to 99 (value 107 with Constitution),
quickload -> 10; the save passes the stock loader.
New: `Ui.SmallButton(text, w, h, click)`; `Ui.IsShown` also accepts the game's current screen (bcm.aau / aaw / aa0),
so widgets work outside the HUD and Options (the character screen at creation).
Traps: `amm.a(cku)` is the base window's close (patch it there, filter on iw); the character screen's tabs are added
in `iw.c()`, not `e()`.

## A review of the character code, fixed (Nov 2026)

- Stats.Modify: bonuses went into an effect list the game threw away on a character's first rebuild after a load
  (`bl()` starts with `ak()`, which makes a new `z` then): `ak()` is called first. Nested rebuilds kept one shared
  static list (a handler calling Stats.Refresh recursed forever, others leaked entries): now Harmony's `__state` per
  call and a per-character re-entry guard. And the game's rebuild while loading runs before the player is known, so
  Works rebuilds the player once the loaded zone is ready (measured: Mechanics 16 -> 26 after a quickload).
- Import: cancelling the import dialog wiped the already-imported character's data (now ignored); cancelling the
  creation screen now drops the imported data (it leaked into the next new game); no name check (renaming an imported
  character lost its data). Tested: import then cancel -> "data dropped".
- The Other tab's "-" floor is taken again when the tabs are rebuilt (after an import: no free respec).
- Feat requirements on the creation screen: ability/skill types came from the player's data, absent there, so
  requirements vanished; now fixed tables (abilities' classes, skills' `[a1("Name")]`). Nimble with changed
  requirements is no longer offered at creation.
- Feat bonuses / requirements are added only by the feat's own nearest `cy` / `j0` (a feat calling its patched base
  would get them twice); cached per type.

## Scavenger (Nov 2026)

examples/Scavenger (startsOff): a mod skill, Scavenging (Perception 1, Intelligence 0.5), on the Other tab; its value sets
the chance of extra salvage in loot (new `Loot.Add` overload with a chance worked out per roll), and from 40 it gives
+10 Mechanics (Stats.Modify; CustomStats.Changed -> Stats.Refresh). Loot rules now log what they add. Tested:
Scavenging 80 [86 with the abilities], Mechanics 16 -> 26, rathounds dropping repair kits, scraps and a fusion cell from
its rules.

## Character Builder (Nov 2026)

examples/CharacterBuilder (startsOff): every CharacterRules number as a Mods-tab setting, defaulting to the game's own.
Tested: AbilityPoints=10 -> 10 points on the creation screen.

## Followers across zones (Nov 2026)

`Character.Follow(leader, distance, travels: true)`: when the player leaves a zone (the a0l.a prefix, after
ZoneLeaving), Works notes travelling followers that are its spawns (their Placement: blueprint, setup, name) and their
health; when the next zone is ready they are spawned again next to the player, following, and
`Party.FollowerArrived(new, old)` lets mods swap their reference. Still never saved. Beastmaster's companion uses
it. Tested: called a companion, travelled to lu-c1b: "Rathound arrived with the player", the HUD part still tracks it.

## Weapon switching (Nov 2026)

`Combat.WeaponSwitching` (Character, ToSecondary; cancellable): prefix on `dcu.a(WeaponKey)`, the switch the
player's X key, the AI's swap nodes (`Offense.k()` in the tactics) and scripts all use. `Character.UsingSecondaryWeapon`
/ `SwitchWeapons()`. Tested: X switched to secondary; refused, the switch back didn't happen.

## The test mods (Nov 2026)

Built to find what the framework lacks (each gap went into Works, never into the mod), all built without the game:
| Mod | What | Exercises |
|---|---|---|
| Minimap | the area around you, exits, visible characters, merchants (gold squares) | World, Area, Ui.Custom, ModConfig, World.Characters |
| QuestTracker | active quests on the HUD with journal text, done/failed lines | Quests, Ui.Wrap, events |
| WordGetsAround | nearby friendly characters remark on your deeds; `AddLine` library API for other mods | Character.Say, Variables, CharacterDied |
| DifficultyDial | damage taken/dealt, hit chance, AP as settings | Combat hooks, ModConfig |
| AfterActionReport | a summary after each fight, career totals | Combat events, Ui panel, Variables |
| ContractBoard | generated bounties and deliveries as quests from a placed contractor | Placement, dynamic dialogs, Quests, Text, Items, events |
| VendorDirectory | F6: the zone's merchants, nearest first, Trade from the list (in reach, or anywhere as a setting) | World.Characters, Stock, Trade.Open, TradeOpened |
| FairTrade | merchants' buy markup and sell price as settings (proven on the barter screen: 750 -> 375 at 50%) | Prices hooks |
| NeuralReallocation | a placed neurotechnician resets skills or abilities for charons; the points are the game's own unspent points, placed on its level-up screen (tested: 120 refunded + 40 for level 2 = 160 on the screen) | Character skills/abilities/points, dynamic dialog, Inventory |
| MovableWindows | the game's titled windows dragged by their title bar, clicked to the front; a moved window stays open when another opens on its side (dka.c/d close a side's windows); right-click a title to put it back | Windows.OpenWindows, OpenWindow.StaysOpen, Ui.ToFront, Input mouse |
| Loadouts | three gear sets per game, saved with the save; Wear swaps from the bag, not in combat | Equipment, SaveData, Keybinds (unbound by default), UiPanel.Clear |
| Pacing | XP per level, XP earned, extra skill / feat / ability points per level | Progression (ModifyXpNeeded, ModifyExperience, ModifyLevelPoints) |
| WatchfulEyes | opening a container that isn't yours names who would see a theft; optional: no lock picking in view of a guard | ContainerOpened, Container.Owned / IsOwner / Witnesses, Locks.ModifyAttempt (Force) |
| ThePit | an arena: pay the pit master, waves of creatures that fight only the player, pay per wave, best run per save, a HUD part | World.Spawn (Side.PlayerOnly), FreeTilesNear, Despawn, CharacterDied, anchored Hud.AddPart, SaveData |
| Scanner | point at a creature: level, health, attitude, threshold/resistance per damage type, detection vs your stealth (always / in combat / while a key is held) | World.Hovered, Character.Resistances / Detection, anchored Hud.AddPart |
| FieldMedic | after a fight, if hurt, uses a bandage (above 40 % health) or a health hypo from the bag, with a sound from its folder | CombatEnded, Items.Use, Assets.Sound |
| MerchantLedger | every merchant's stock and prices recorded on trade (plain variables), L opens a search over all of them | TradeOpened, Stock/Markup, Ui.TextBox, Keybinds, Character.Key |
| StatusBoard | health, status effects in words with turns left, AP/MP and whose turn in combat; a HUD part | StatusEffects, Combat.ActionPoints/MovementPoints (any fighter: crp.ahu), Hud.AddPart |
| HudLayout | a Layout button on the HUD (a setting, off by default; movable itself) or a key (none by default): drag the HUD's parts, Reset all, Done (the game's, and mods' named parts: Minimap, Quest Tracker), right-click to put one back; saved per HUD size | Hud handles, Ui.Custom overlay (catches the clicks), Input.Mouse, Settings |
| TheStranger, HelloQuest (examples) | a character, a conversation, a quest | the content API |
Tested together in one save, then a quicksave with a contract active, both placed characters and every mod's
variables: the stock loader reads it (`check-saves.sh --only`), and after quickload the contract is back.
Ideas researched (tModLoader's most popular mods, other RPGs' mods, UnderRail players' complaints): the full list,
ranked, is in TODO.md.

## What the modder writes vs what Works does

Like tModLoader: Works carries the weight, mods declare what they want. Code (and Harmony) only for new behaviour.

| Mod adds | The modder writes | Works does |
|---|---|---|
| An item | A JSON recipe: id, base item, changes, icon PNG, where it appears | Builds it from the player's own files, serves it, text and icon, stores/loot, save placeholder |
| A new map | The map file (from the map editor) | Serves it through the overlay, registers its waypoints |
| An exit on a vanilla map | A short patch entry: zone, area, tiles, destination waypoint | Applies it on every zone load (data and saves), keeps saves vanilla-safe |
| New behaviour (effects, UI, quests) | C# code against Works' readable API and events; Harmony as the fallback | Loads it, isolates errors, names, events |
| Settings | An `.ini` with defaults | Shows them in the Mods tab |
| Save data | Key/value pairs through the API | Writes `works/<mod>.json`, keeps it when the mod is missing |

## Add, modify, replace

Mods never ship copies of the game's files. Three ways to touch content, all applied by Works at load:

| | How | Example |
|---|---|---|
| **Add** | New id under the mod's name (`works\<mod>\<id>`), built from a recipe or the mod's own file | A new knife; a new map |
| **Modify** (the normal way) | A patch: Works loads the vanilla object, then applies the listed changes to it | "crawlerpoisonthrowingknife: damage 12-18"; "zone X: add an exit at (x, y)" |
| **Replace** (last resort) | The mod's whole file served instead of the game's | Only for content the mod fully owns; discouraged for vanilla files |

- **Items:** the game caches each definition after loading it (`ez2.m_a`), and saves store items by path only, so a
  modified definition applies to every copy, including ones already in saves. Values that belong to one copy
  (stack size, quality, condition) stay with that copy.
- **Maps:** a patch applies to the zone object each time it loads, from the data files or from a save (visited zones
  live in the save).
- **Several mods, same thing:** patches apply in load order and can touch different fields of the same item or map.
  Two mods setting the same field: the later one wins, and the Mods tab shows the conflict (like a mod manager
  does for Skyrim).
- **Removing a mod:** nothing to undo. Its patches are simply not applied on the next load, because the game's own
  files were never changed.

## Adding content: items and maps

**A new item** (the overlay is proven, the rest is the plan):
1. **Defined as a recipe, not a game file**: a JSON entry with an id, a vanilla item to start from, and what to
   change (name, description, stats, icon). Works builds the item at load from the player's own vanilla files, the
   way the spike's `MakeItem` tool does, so a mod ships no game data at all.
2. **Served by the overlay**: the hook on `ez2.b(path)` returns it for `works\<mod>\<id>`, like any vanilla item.
3. **Text and icon**: name and description through the `qv.b` text hook; a new icon from a PNG in the mod (the
   texture loader hook is still to find).
4. **Getting it into the world**: added to stores, loot or containers by a patch ("add to store X"), or given by
   a mod's event code.
5. **Saves**: stored by path; "?" placeholder if the mod is missing (proven).

**How maps are put together** (from the decompiled code; not yet tested)
- The world: `Maps\World\SouthUnderrail.world` and `GlobalMap.uz`. Each zone is a `.uz` file with `.uzl` level
  files in `Maps\Locale\Static` (also `Maps\Events`, `Maps\Transports`), loaded by path (`c1a.a(path)`,
  `doq.a(path)`).
- A zone (`c1a`) holds areas (`aud`). An area holds triggers; an area transition (`b0j`) names a destination
  **waypoint** (`ATT:DW`), found by name in the zone (`c1a.g(name)` → `csd`: area, location, direction). How a
  transition reaches a waypoint in another zone is still to find (the world file is the likely index).
- **Visited zones are stored in the save**: the game keeps working copies of zones it has loaded (`cgtemp`) and
  copies them into the save. So a zone's file only matters until the player first enters it.

**A new map**
1. Made in the map editor (the later project) or built in code from the game's parts, and saved in the game's own
   format (`.uz`/`.uzl`), since it's large data. It's the author's own map, using the game's tiles and objects by
   reference.
2. Served by the same overlay, on the zone loader: `Mods\<mod>\data\Maps\...`.

**Changing a vanilla map (e.g. a new exit to the new map)**
1. **A patch, never a modified copy** of the vanilla file (that would ship game data, and two mods changing one map
   would overwrite each other). The patch is JSON or code: "in zone X, area Y, add a transition at tiles (x, y)
   to waypoint Z in my map", plus a door or sign object if wanted.
2. **Applied every time the zone loads**, from the data files *and* from a save, because visited zones come from
   the save. Each addition has an id, so it's only added once.
3. **Vanilla access**: the added trigger is a vanilla type, so the stock game should still load the save; stepping on
   a transition to a missing map is the unknown. Possibly Works removes its additions from zones before each
   save and puts them back after, so saves never hold them. To test.

**Proven (Nov 2026)**: a new zone from a mod's folder (`Zones.Add`, below, "New zones"). **To prove next**: a
transition placed in an existing zone at load (today: a placed object whose OnUse calls World.Travel works the same
way for the player); a new zone made from scratch (needs the map editor).

## How the API grows

The game is opened up one **area** at a time (drawing, characters, items, maps, combat, dialog, UI), not all at once.
That stays coherent because every area follows the same framework rules, taken from tModLoader where they fit:

| Rule | tModLoader | UnderRailWorks |
|---|---|---|
| Mod entry | one `Mod` class: `Load`, `PostSetupContent`, `Unload`, `Logger` | one `WorksMod` class (`WorksMod.cs`): `Load`, `PostLoad`, `Log`, `Settings`, `Harmony`, `Info`. A bare `static OnLoad(Harmony)` still works for tiny mods |
| Hooks | named by kind: `Pre…` (false skips vanilla), `Post…`, `Modify…`, `Can…` | `Hook<T>` (every handler runs) and `ReplaceHook<T>` (the first handler that takes the step replaces the game's; never two drawings) (`Hooks.cs`). Modify/Can kinds added when an area needs them |
| Hook order | mod load order | mod load order (requirements first) |
| A hook throws | usually takes the game down | the handler is removed and logged with the mod's name; the game and other mods carry on |
| Versions | mods built for a tModLoader version | `"works": "0.0.1"` in mod.json: the lowest Works version the mod needs, enforced (a dev build satisfies only earlier releases). Everything is **experimental** unless marked `[Stable]`; stable members keep an `[Obsolete]` forwarder when replaced (docs/Versioning.md) |
| Dependencies | `build.txt`: modReferences, weakReferences, sortAfter/Before | `mod.json`: requires (`Id@1.2`), optional, sortAfter/Before |
| Reload | in game, without restarting | **not possible**: .NET Framework / Mono can't unload a DLL; switches apply at the next start |
| Settings | `ModConfig` classes: fields with attributes, UI generated, JSON | `ModPage` rows + `settings.ini` today; next: a declarative config class (fields + attributes → rows and ini), tModLoader's idea with our readable ini |
| Game names | the game's real source names | scrambled names, so Works keeps readable accessors (`GameNames.cs`) checked at startup: **every** member Works looks up must resolve, or the log says which (`GameNames.Check`; on its first run it found two 1.x lookups with wrong flags). Harmony on raw game types is the fallback |
| Mods and game names | mods use tModLoader's API (`Player`, `NPC`, `UIElement`), not Terraria internals | **mods compile against Works and FNA only, never the game exe**: a scrambled name in a mod is a compile error, not a judgement call. Works hands out its own types (`Character`, `Area`, `UiElement`...) with the game's objects inside. A mod that needs something the API lacks is the signal to add it to Works (with a name check and a doc line), never to reach past it. Every shipped mod is built this way (build.sh), UnderRailFixes included since the drawing API was wrapped (Nov 2026) |
| Shared services | per-mod config, localization, save data (TagCompound) | settings, options UI, logging; save data (sidecar JSON) and localization still to do |

**Each area is a slice**: its patch points, its events (the model above), readable names for its objects, one real
mod that uses them, and a short doc page. Slices are independent once the foundations hold.

**Done: drawing (experimental)**: `WorldDraw` events (LayerStarting, RouteLayer, DrawLayer, RouteTileExtras, WorldDone,
ShaderPassStarting/Done, InterfaceOffset), `Outlines` (mods request outlines for every creature Tab would outline;
the extra ones are hidden from the game's pass for the mod to draw), names for layers, entities, the world view and
the draw context. The real mod: UnderRailFixes (Occluded characters), now with no reflection of its own. The name
check found a 1.x bug on its first run: `a7m.aq` (the clip state) is static, so 1.x's instance lookup was always
null and fills/outlines would fail whenever the world's clip doesn't start at 0,0.

**Done: the world, read-only (experimental)** (`World.cs`), found by building the Minimap: `World.Player` (as the
game finds it: `cnk.aqu().v().b()`), `World.Visible` (the characters the game drew last frame: in sight, not
stealthed; tracked only once a mod asks), `World.FogOfWar` (the world view's shroud, through `ps.akw()`, so it holds
before the first frame), `Character` (Position, Area, Attitude, OutlineColor as Tab, Name, IsPlayer), `Area` (Width,
Height, `KindAt(x, y)` = Nothing / Floor / Wall / Prop / Door with the shroud applied, `Exits` with `GameColor`).
UI handles: `UiElement`, `UiPanel`, `UiTickBox`, and `Ui.Custom(w, h, canvas => ...)` for elements a mod draws itself
(`UiCanvas`: Bounds, Device, DrawTexture, Fill, Frame), so mods never subclass the game's controls.

## Modern .NET (spike, Nov 2026)

**Result: UnderRail runs on .NET 10** (10.0.14, the latest LTS) under Proton, with no Wine Mono: main menu, your
quicksave, Occluded characters (keyhole pixel-identical to the Wine Mono build), both mods, Harmony patches. Saves
work both ways: an old save loads on .NET 10, and a save written on .NET 10 loads in the **stock, unmodded game**
(its assembly names are only mscorlib, System, underrail and XNA, like the stock game's). config.dat written on .NET 10
reads back with the game's own loader under .NET Framework rules.

How it runs (`src/Launcher`, `src/Runtime/CoreCompat.cs`):
- `underrail.exe` is our .NET 10 launcher (apphost with `AppHostDotNetSearch=AppRelative`: the runtime is in the
  game folder's `dotnet\`, so no install and no launch options). It loads the patched 64-bit game, renamed
  `UnderRail.Game.exe`, and runs its Main; the game's references resolve from the game folder.
- Runtime: Microsoft.NETCore.App + Microsoft.WindowsDesktop.App 10.0.14 win-x64 (WinForms for the game's window,
  clipboard, monitor and dev console code): 76 MB zipped, 173 MB unpacked, hash-checked against Microsoft's releases.
- BinaryFormatter: the `System.Runtime.Serialization.Formatters` compatibility package (unsupported by Microsoft but
  the full implementation) with `EnableUnsafeBinaryFormatterSerialization`.
- Harmony: 2.4.3's net10.0 build (2.3.6 refuses .NET 10's runtime).
- What modern .NET lacks, found by scanning every framework member the exe uses (about 5,200; ~70 missing):
  WinForms and System.Drawing (supplied by WindowsDesktop), AppDomains and NetDataContractSerializer (dead code in
  the game), and for data: `System.Random` isn't serializable any more (a surrogate reads and writes .NET Framework's
  inext/inextp/SeedArray; a seeded Random runs the same algorithm), and modern assembly names in written type names
  (`FrameworkNames`: TypeForwardedFrom, else mscorlib, inside generics too). The game's event records (DEI) store
  delegates as method name + target + type string, not .NET delegate serialization, so they work.

Gains: RyuJIT/modern GC instead of Mono; mod reload becomes possible (collectible AssemblyLoadContext); current C#
for mods; one runtime on Windows and Proton.

**Save check** (`tools/savecheck/check-saves.sh [--play]`): (1) every save and config.dat loaded and written again on
Windows .NET 10 under Proton by the game's own code (RoundTrip); (2) with --play, each save loaded in the .NET 10 game,
played and saved from the menu, which covers objects .NET 10 creates itself (the StringEqualityComparer bug only showed
there); (3) every result loaded by the stock game's loader on Proton's Wine Mono (StockCheck) and scanned for modern
names. First full run (Nov 2026, the player's 8 saves): baseline 25/25, round trip 25/25, played 24/24 load in the stock
loader, no modern names. System Mono is not a stand-in for the stock runtime (it rejects System.Random); Wine Mono is.

Still to do before it ships: build.sh (dotnet publish, runtime fetch + hash), the patcher's install/uninstall of the
new layout (game -> UnderRail.Game.exe, launcher as underrail.exe, dotnet\), the save check in release.sh, Steam/achievements through the helper, the dev console and clipboard, performance numbers,
real Windows, GOG, long sessions, and the stock game loading a .NET 10 config.dat in game.

## Status

**Proof of concept done** (branch `works-poc`, Nov 2026):
- `ModLoader.cs` loads `Mods/<name>/*.dll`.
- The `HelloWorks` example mod patches `qv.b` (the main-menu version text) and `tb.Draw` (a frame counter).
- Proven under Proton in 64-bit and 32-bit mode; a throwing mod is contained.
- Running in the user's Steam copy.
- Item overlay and save spike done: see "How the game is opened up".
- **Occluded characters as a mod** (`mods/WallVision/`, the UnderRailFixes mod until Nov 18): runs on Works' world-drawing events (`WorldDraw.cs`:
  the existing patch points call it; with no handler each does exactly what the game does; a throwing handler is
  removed). Its settings are in `UnderRailWorks/config/WallVision.ini` (taken from `UnderrailFix.ini` on first start).
- **Mods tab** (replaces the Fixes tab: the game's tab row has no room for an eighth tab), after tModLoader's Mods
  menu: a card per mod (switch, name, version, author, Loaded / Off / Not loaded, why, description, Requires /
  Works with, a settings button). Each mod's settings and Works' engine fixes are views of their own in the same tab
  with a Back button (`TabScroll` shows one view at a time). Mods describe settings with `SettingsPage` (`ModOptions.cs`:
  Toggle, Choice, Slider, TextField, Button, Text, Row for their own elements, Heading, Subsection, Section, When, Get,
  Set). Switches go to `Mods/mods.ini`
  (next start).
- **Manifests and dependencies** (`mod.json`, `ModLoader.cs`), as tModLoader's `build.txt`: `requires`
  (`modReferences`: `"Id@1.2"` = at least 1.2; must be installed, on, new enough and loadable, and loads first),
  `optional` (`weakReferences`: loads first when present), `sortAfter` / `sortBefore`. Unmet requirements skip the
  mod with the reason in the log and on its card; a requirement that fails while loading skips its dependents; a
  load-order loop is reported. Switching a mod on in the tab switches on what it requires. Tested: missing mod,
  too-old version, failing mod, switched-off requirement, auto-enable.

Not tested: Windows (the 64-bit mode on Microsoft's .NET Framework has never run on real Windows; this is the
biggest risk of going 64-bit only), GOG.

## Part 1: the organiser

- [ ] A mod manifest (`mod.json` or `.ini`): id, name, version, author, game version, dependencies, load order hints.
- [ ] Enable/disable without deleting, kept in our own settings file.
- [ ] Load order from dependencies, and a clear error for missing or incompatible ones.
- [ ] An in-game **Mods** tab: list, enable/disable, version, errors, per-mod settings. Built from the Fixes tab code
      (`src/Runtime/Options.cs`).
- [ ] Per-mod settings stored in the mod's own file, shown in the Mods tab.
- [ ] Installing mods: drop a folder into `Mods`. Later: install from a zip, check for updates (GitHub or Nexus; there's
      no Steam Workshop for UnderRail).
- [ ] Optional outside launcher app, if it earns its place. The game must still start correctly from Steam.

## Part 2: the modding layer

- [ ] **Naming map**: readable names for the scrambled classes and members (e.g. `a7m` is the world view, `t1` the
      options screen), kept per game version, with a check that fails loudly when a game update moves something.
- [ ] **Events** mods can subscribe to without Harmony: game started, map loaded, frame/update, item created, damage
      dealt, dialog opened, options applied.
- [ ] **Test the 64-bit mode on real Windows** first: it is now the only mode.
- [x] **Build directly against FNA** (Nov 2026): `Retarget.cs` now only makes `build/ref/underrail.exe`, a copy of the
      game exe pointed at our `FNA.dll`; Works and every mod compile against that and `FNA.dll`, with no rewriting
      afterwards (they reference only `FNA`). Wine Mono's FNA, SFML and the music's SFML branch are gone from the build;
      UnderRailFixes lost its Microsoft XNA / Reach branches (the 2048 limits, `KeyholeTiles`; the keyhole's front
      picture is always one screen-sized target). The patcher's `--32bit` only prints that there is no such mode.
- [ ] **Data overlay**: mods add or replace data files from their own `data` folder. Items done in the spike
      (`ez2.b`); next characters, stores, dialogs, maps.
- [ ] **Data tools**: make and edit the game's data files with its own classes (the spike's item tool), the basis for
      mod authoring and the map editor.
- [ ] **Port the engine fixes**: rebuild today's ~50 patcher hooks as Harmony patches (call-site edits become
      transpilers). Keep in the patcher only what Harmony can't do: the loader hook, pointing the exe at FNA, the
      64-bit flags, and the SFML/Steam/Galaxy replacements that change field types.
- [ ] **UnderRailFixes as a mod**: Occluded characters on the Works API.

## Open questions

- Repo layout: a new `UnderRailWorks` repo, or this one renamed? Where does the UnderRailFixes mod live?
- (Settled) Names: `UnderRailWorks.dll`, `UnderRailWorks-Patcher`; Works starts at 1.0.0, the UnderRailFixes mod at 2.0.0 (renamed Wall Vision 1.0.0, Nov 18); a 1.x install is detected and replaced.
- The manifest format, and how per-mod settings look in the Mods tab.
- How Harmony patches behave across game updates, and how mods state which game versions they support.

## Lost key presses at 120 FPS: the GPU hit test (Nov 2026)

Symptom: with `FrameRateFix=1` / `MaxFps=120`, key presses were often lost while the cursor rested over the world or a
window above it (in test runs 1 in 10 got through). Measured, layer by layer:
- Wine delivered every key to the game thread, but the game read events only every 160-570 ms: a press and its
  release came in the same poll, and FNA never saw the key down.
- The polls were rare because each game update took 10-30 ms (normally 0.2 ms). With a fixed 120 Hz timestep (8.3 ms
  per update) FNA never caught up: up to 60 updates per frame (its 500 ms cap), a frame every half second.
- The time was all in the world view's hover hit test (a7m.a(int, int, out bool), from eux.d1 -> ci3.ag5 -> mv.ag5 ->
  a7m.a(x, y)): with Sprite Target Mask (VS:M) off it reads each layer's pixel under the cursor back from the GPU
  (`Texture2D.GetData`), which stalls on FNA. How long depends on the GPU queue, so some sessions were fine, about half
  were slow. It runs whenever the world view counts as moused over, windows above it included.
- The test runs started without config.dat. The game turns the mask on for new configs only under Wine, and its check
  (`SteamHelper_IsRunningOnWine`) isn't exported by the game's SteamHelper.dll, so it never fires. The player's own
  config.dat had VS:M on: 0 of 24 presses lost.

Fix: ConfigDefaults turns the mask on for a new config.dat (the game's own setting, stock-readable). Fresh sessions:
5 of 5 healthy, 0 of 30 presses lost. Ruled out on the way (measured): mods (all off: still lost), Works' per-frame
work (0.1 ms), STA vs MTA, .NET tiered compilation and PGO, exceptions, the Map window, Movable Windows.

## Consolidation from a review of the mods (Nov 2026)

- `GameEvents.GameStarted`: after NewGame and after GameLoaded. Mods reset per-game state there; four mods reset only
  on load (Beastmaster's companion survived New Game) and three registered the same reset twice.
- `HudText` / `HudLines`: a HUD part of text lines, rebuilt only when they change, back by itself after HUD rebuilds;
  Status Board, Scanner and The Pit use it (about 20 lines each removed). `Text.Count(n, "turn")` for plurals.
- Null checks on World.Player in reward handlers (Ambushes, Bounty Hunter, The Pit).
- Already there, now in the cookbook: `Hud.WhenReady` covers the HUD-created boilerplate.
- `UiDrag`: an element follows the mouse from a press until release, kept inside its parent or by a Keep rule;
  HUD Layout (parts and its bar) and Movable Windows (title kept reachable) use it. Tested in game.
- Merchant Ledger 1.1 keeps its records in SaveData (one "m:<merchant>" entry each) instead of delimited strings in
  game variables; 1.0 records are moved over at GameStarted and their variables removed. Tested: migrated, saved,
  reloaded, the save loads in the stock game.
- `UiRows`: rows of text with right-aligned buttons in an area of a window, cleared and refilled in place (the
  window stays: rebuilding it mid-click lost the click). Loadouts and Vendor Directory use it. Tested in game.

## Traps (Nov 2026)
Nov 30: `Trap.Reveal(character)` (the spotted-by set `ed2.a`; for the player also `b4h.a(entity, false)`, the
discovered flag the map shows, as the scan does) and `Trap.IsDiscovered` (`b4h.j()`). Tested (actors.sh, lu-b22u):
unknown and hidden -> known and discovered; again false; a spawned NPC known.

`Traps.Disarming` (change Difficulty for this attempt, or Cancel), `Traps.Disarmed` (Outcome:
Disarmed, Recovered, Failed, CriticalFailure, worked out with the game's own comparisons in ds.fr: no dice), and
`Traps.ModifyDetection` (postfix on qw.a(efk), the detection score; the character sheet shows it too). The difficulty
change is written into the trap (ed2.d) for the call and put back in a finalizer. Tested in game: detection (a scan
every 2-3 s, the score changed); the disarm hooks install, but a disarm wasn't played through (laying a trap by input
in a test run didn't work out). Wired in WorksTest (`wt.trapslot` puts a trap in a quick slot).
`Traps.Detected`, `Traps.InZone` (Trap: Position, difficulties, KnownTo, Disarm). Tested through in game
(Nov 2026): lu-b22u has 5 map traps (found by scanning the map files for "TA0:D"; `wt.b22` travels there, `wt.traps`
lists them and teleports next to one); spotted by the player within a second, `wt.disarm` (Trap.Disarm) queued the
disarm, TrapDisarming lowered the difficulty to 0 and TrapDisarmed said Disarmed; the trap was gone after. With the
difficulty left at 50 (skill 16) a click on the trap gave CriticalFailure and the frag mine killed the character, as
the game decides. What it took (each measured, don't redo):
- The trap aspect is registered as its base type (SetAspect((b4h)ed2)): GetAspect<ed2>() finds nothing; use
  GetAspect<b4h>() as ed2 (the game reads r.b is ed2).
- qw.a(efk), the detection score, is inlined into the scan: a postfix never counted there, and invoking it by
  reflection runs the original. Its two callers (amc.a(List<ak1>), dm1.b()) are transpiled to TrapHooks.Score.
- **Combat.OfData cached a character's data -> its entity, and a zone change gives the player a new entity**: the
  cache kept the old one, which no longer counted as the player, so every hook going through OfData (combat, stats,
  detection) saw a stranger after travelling. The cache entry is now checked (same data, in an area) before use.
- A click on a trap uses capability bb3 (dka: trap under the cursor); Trap.Disarm queues it with ecf.a + cp.b.
  (bim.a, the usable-object path, returned true and did nothing.)
- Laying a trap in a test doesn't work out: Q and the slot click walk; NPCs don't act out of combat; Items.Use lays
  the player's own trap under the player.

## Reloading (Nov 2026)

`Combat.Reloading` (cancellable: Character, Weapon, Ammo) and `Combat.Reloaded` (after a reload that loaded
ammo), on the game's reload action nh.fr, which the player and NPCs' AI both use. The weapon is worked out as nh.fr
does (its mode field: 0 the weapon in hand, 2 the target item, else the action's item). `Items.UseOn(user, item, Item
target)` uses an item on another item (the game's use call takes any object as its target): ammo on a weapon reloads
it. Tested in game (`wt.gun`, `wt.reload`): Reloading with the weapon and ammo, Reloaded, the magazine full. Before
the item overload, Items.Use(ammo) aimed at the player and the game's reload failed (mode 1, no weapon). NPCs in
combat (`wt.gunner`: a hostile Ironhead Gunner next to a player who takes no damage, Space to end turns): it spawns with
an empty rifle and reloads on its first turn; Reloading/Reloaded named the 7.62mm Jaguar and its ammo. Cancelled for
NPCs (`works.var wt_noreload true`): the AI tries about once a turn and its turn ends normally (no hang; it doesn't
fight instead). The `]` key and the ammo bar didn't reload in a headless run.

## The player's house; House Pets; dialog outlines; Ui.Ask (Nov 2026)

- **The game's house system** (Core City, zone `cc_ph`, area `cc_ph1`): Jyles at the Core City Housing Corporation
  (`characters\cc_jyles`, in `cc-res`) sells everything for it. The state is a saved table `cc_ph_houseState`
  (`PlayerHouseElement` -> value, e.g. `MainFloorDebris` "cleared", `MainFloor_LivingRoom_Rug`
  "mainFloor_livingRoom_rug_blue"); on entering the zone, `dxt` swaps the furniture tagged with the old and new value
  in from the hidden layer `cc_ph_l3.uzl`, so furniture ends up in the zone's save. Burglar events and a ninja
  ambush check the renovation and `loc_cc_ph_securityLevel`.
- `PlayerHouse`: `Owned`, `Renovated(floor)`, `Element(name)`, `Elements`, `SetElement(name, value)` (only values the
  game uses: the table is saved), `SecurityLevel`, `HasItem`, `FloorTiles(floor)` (the renovation's debris
  rectangles), `RoomTiles(room)` (ground floor, measured from walkable tiles: living room x 1-10 y 12-18, kitchen
  x 1-7 y 7-10, entrance hall x 12-15 y 12-17). Mods add things with placements, never new elements.
- `Dialogs.Describe(name)` / console `works.dialog <name>`: a readable outline of a game conversation (every line,
  its conditions, greyed-out conditions and effects by their data tags), written to `UnderRailWorks-dialog-*.txt`.
- **Fixed in `Dialogs.Patch`:** a line without options of its own that continues to the line showing them (Jyles'
  "What room do you want to start from?" goes on to an empty line holding the rooms) got the option itself, became a
  question, and the game's options never showed (and Jyles' dialog can't be closed with Escape: stuck). The option
  now goes on the line(s) that show the options.
- `Ui.Ask(mod, id, title, question, initial, onAnswer)`: a small window with a text box that has the keyboard; OK or
  Enter answers. `UiTextBox.Focus()`. `Container.Name`, `Container.Area`.
- **House Pets** (examples/HousePets): a "pet" option in Jyles' ground-floor room list (cat 200, dog 350; most 4 pets);
  pets are kept in the mod's save data and placed in the living room on each visit once the ground floor is
  renovated; talking to one: pet it, name it (Ui.Ask), rename. Tested in game: buying both through the dialog (money
  taken, stock rooms and exits intact), delivery, wandering (the game's idle AI: within the living room and the
  passage by its lockers), the house's plasma patrol (faction playerHouse, Ally) ignoring them, naming, quicksave and
  quickload (names kept). A pet on a tile hemmed in by furniture never moves; the mod picks open tiles.

## Picking characters behind scenery; Ui.Ask on the game's popup (Nov 2026)

- **How the game picks what's under the mouse** (`a7m.a(x, y, out bool)`): every layer drawn with a pick type
  (`a2f.p`, `dm6`: a none, b interactive, c solid scenery with height) goes into `a7m.y` in drawing order; the test
  walks it front to back, pixel-exact (`a7m.a(a2f, Point)`: the sprite mask or a GPU readback). Solid scenery (`dm6.c`)
  ends the search in normal cursor mode, so a character behind a wall can't be picked. Shader-pass layers (Tab's
  outlines, added after the world) are checked first and their creature is kept even when a wall follows: that's why
  Tab lets you click through walls. Characters out of the player's line of sight aren't drawn at all, so nothing
  (Tab included) can pick them.
- `Outlines.PickThrough(mod, wanted)`: hidden outlines (built for a mod's request, not drawn) go into the pick list as
  Tab's would. Wall Vision: "Select characters behind scenery" (default on, works with the effects off).
  Tested A/B in the same scene by toggling the setting live (works.reload): a dog behind the living room's front
  wall, seen through the keyhole, is picked only with the option.
- `Ui.Ask(mod, question, initial, onAnswer, okText)` now opens the game's save-name popup (`e4u`) with the question
  above the box: the game's frame, fonts, button sizes and screen dim for every interface size. The old window had
  fixed offsets and looked wrong at 5120x1440. The box gets the keyboard on opening and again if a closing
  conversation takes it back. Rules for interface work: UI.md.
- `Ui.AskNumber` (the split-stack popup `tg`: its slider's range and value set, the "remainder" label hidden),
  `Ui.Confirm` / `Ui.Choose` (the message box `bnr`, sized from the text measured with its own fonts), all in
  UiPopups.cs with `Ui.Ask`; console `works.split` shows the game's own split popup for comparison. Tested at
  2560x720 and at the player's 5120x1440 config: each renders like the game's own and answers with Enter.
  `Ui.Window` / `Ui.TextBox` comments and the table at the top of docs/API.md point at them.
- **Occlusion and the game's "unseen" rules** (eg0, the creature layer builder): a stealthed character the player
  hasn't detected gets no layers at all (not drawn, no outline, not pickable); one only partly detected is drawn
  but not pickable and gets no outline; characters out of the player's line of sight aren't drawn. Occluded
  characters and "Select characters behind scenery" only work on outline layers, so they can't reveal or target
  anything the game hides: they cover what Tab already shows and allows. Hit chances, cover and stealth detection
  are computed on the map, not from what's on screen.
- **What the developers intended** (looked up Nov 2026): Dev Log #46 (1.0.1.4) added character outlines "which
  should improve visibility and make targeting somewhat easier when things are happening behind walls and other
  obstacles" (https://www.stygiansoftware.com/forums/index.php?topic=2056). In 2012, asked for a Fallout-style
  transparency bubble, Styg answered that Tab highlights through walls and Z selects the deepest object first: "Not
  the best solution, though, and I'm currently looking for a better one"
  (https://stygiansoftware.com/forums/index.php?topic=34.0). Stealth is meant to hide by detection, line of sight
  and light (Dev Log -31), which the game enforces before drawing (above). No source found of an encounter that
  relies on a visible character staying hidden behind scenery; not verified by playing specific encounters.
  Ethereal characters get no outline, so the occlusion features skip them too.
- `Ui.Window` is now the game's titled window (`a9t`, as the notes window): the interface size's frame, title strip,
  font and close button (its own button closes it; Works still drags it by the title and closes it with Escape).
  `height` still counts a 22-high title (content keeps its room; place it from `Top`); the window is widened to fit
  its title and never shorter than the frame's picture (`a9t.f`, 96: shorter, the frame's middle drew above the
  window). `UiPanel.Background` on a window sets its see-through-ness; `Clear` keeps the title and button. Tested at
  2560x720 and 5120x1440 (the player's config): Loadouts, Merchant Ledger, Vendor Directory; close button, drag,
  reopen at the dragged place, Escape. Mod text stays C13b at every interface size (UI.md, Known debt).

## Campfire Cooking (Nov 2026)

`examples/CampfireCooking`: a content pack (JSON only): Cave Hopper Meat -> Cave Hopper Steak, Siphoner Tongue -> Fried
Siphoner Tongue, known from the start, in the crafting window's Processing tab. The game's own description of the
meat says it "should not be consumed raw. It's much tastier in the form of a cooked meal", but the base game has no
recipe for it. Tested: the recipe lists under Processing, the meat goes in its slot, Create makes one steak from one
meat; the leftover meat stays in the slot until the window closes (the game's crafting panel, ahu.i: leftovers back
into the slots; ahu.f returns them to the bag), so checking the bag with the window open looks like they were used.

## House Pets 1.1 (Nov 2026)

- Feed a pet (raw Cave Hopper Meat or Campfire Cooking's steak, when carried), take it along ("Come on, you're coming
  with me": Character.Follow with travels, so it changes areas with the player), send it home ("Go on home now": in
  the house it stays; elsewhere it leaves and is back in the living room on the next visit). A pet about to drop
  below a third of its health bolts for home instead (Combat.ModifyIncomingDamage, the blow cancelled). Out-with-the-
  player is never saved: after a load, or if a pet didn't arrive after a zone change, it's at home.
- **Works fix:** a follower re-created in the next zone lost its conversation (and store, and OnUse): the new
  placement copied only blueprint, name, faction and Setup. It now copies Dialog, Store and OnUse too.
- Trap found: a mod's map of character -> pet went stale after a zone reload (the old character object still there,
  its entity gone), so "come along" went to a ghost. Check `Character.Area != null` and prune on ZoneLoaded
  (followers arrive before it).
- Tested: feeding, taking the dog out (arrived with its dialog), a fatal hit cancelled and the dog home again, the cat
  out and back in after a zone reload (one cat, no duplicate), "go home" inside the house (stayed when the player left).


## New zones (Nov 2026)

`Zones.Add(mod, id, name, likeZone)`: a zone from `Mods\<mod>\data\Maps\<id>.uz` + `<id>_L1.uzl` (the game's own
format; a map editor makes them). `World.Travel(id, waypoint)` takes the player there, to one of the zone's own
waypoints. How the game loads a zone (traced Nov 2026): the ChangeZone workflow (`di4`) ends in `d6f.arp`, which looks
the id up in the world index (`SouthUnderrail.world` -> `dse`, a list of `bfc`: id, name, music, locale type, base
level; `d6f.aq0()`), seeds a first visit by copying `<id>_L1.uzl` into the save's store (`d6f.a(bfc)`: `bmg.a(key,
path)`), then `bl1.a(id)` reads the static `<id>.uz` from the game's data (`c1a.a(path)`) and the level from the store.
Works adds the zone to the index (a postfix on `aq0`, details copied from likeZone), seeds the first visit from the
mod's file, and serves the `.uz` from the mod's folder when the game's data has none (a prefix on `c1a.a`).
Entry points are the zone's own waypoints (`c1a.g(name)`, case-sensitive). Extra "autolayer" files are only searched
in the game's folder (`d6f.ars`), not needed for a simple zone.

Tested with a copy of a game zone under a new id (test copy only, never committed): first visit (the zone, its
characters and waypoint), leaving and coming back (not a first visit: its state came from the save), quicksaves
inside and after. **Saves:** the stock game refuses a save made inside a mod zone with its own message ("Failed to
load the saved game. Locale with id 'wt_testzone' not found in the current game"), nothing breaks; a save made after
leaving the zone loads and plays in the stock game (the zone's level stays in the save, unused). So, as with any mod
that adds places, a save inside the mod's zone needs the mod.

**Exits** (`Zones.AddExit(mod, id, zone, area, x, y, toZone, toWaypoint, name, blueprint)`): a usable object placed in
any zone (a placement: re-added on each load, never saved, so saves stay stock-loadable) that takes the player to a
waypoint of another zone; default look: a hole in the ground (`objects\largemachines\tchortparts\tchortholes`).
Placed objects now show a placement's `Name` as their hover label. Tested: from the residential district outside the
player's house into the mod zone and back (by script), and by hand: hovering shows "Strange hole" with the use cursor,
clicking walks there and travels. So a new dungeon is reachable from the game's world without touching its maps.

## Pack Mule; Items.Hovered, Trade.Offer / WillBuy (Nov 2026)

- `Items.Hovered`: the item under the mouse in any game window (the deepest visible control implementing the game's
  item-cell interface `ta`, mouse over it, holding an item). `Trade.IsOpen`, `Trade.Window` (the barter window, to put
  a button on), `Trade.WillBuy(item)` (the game's own test, `b6o.aeg`: what it doesn't cross out), `Trade.Offer(item,
  stacks)`: from the player's bag into their offer, as the game's Auto button does (bag `z5`, offer grid `b6o.g.l().z3`,
  then `b6o.g()` recounts). The game's Trade button still makes the deal.
- **Pack Mule** (examples/PackMule): hover an item, press Delete (rebindable) to mark that kind of item as junk (per save;
  "Junk (Pack Mule)" in its tooltip); "Offer junk" at the barter window's top right offers all junk the merchant buys.
  Tested: marking from the inventory during barter, the tooltip line, offering (a merchant who only buys plants: the
  Cave Ears went in, the meat stayed in the bag, "1 item offered (1 not wanted here)"), Auto + Trade sold them.
- Test harness trap: run-underrail's `inp.sh key` sent navigation keys (Delete, Insert, Home/End, PgUp/PgDn, arrows)
  without the extended flag, so Wine reported their number-pad twins (Delete arrived as the keypad's "."). Fixed in
  input.cs (`Ext`).

## Workbench Planner; Crafting.Plans (Nov 2026)

- `Crafting.Plans(character)`: for each known recipe (the game's blueprints and mods' recipes) a `CraftPlan`: the
  required slots nothing in the bag fills (`Missing`), the skills the picked components need (`Needs`, from the
  blueprint's own private `a(components)`, the numbers the crafting window shows) and those the character lacks
  (`Lacks`). Components are picked first-fit; nothing is crafted or moved. `UiList.ItemColors`: a colour per row.
- **Workbench Planner** (examples/WorkbenchPlanner, key D): a window with every known recipe, ready ones first (green), the
  rest with what they still need ("Fried Siphoner Tongue: needs Siphoner Tongue", "Throwing Net: needs Tailoring 25");
  selecting one shows its category and the skills its parts need. Tested with mod recipes and a game blueprint, with
  Tailoring 40 (ready) and 10 (needs 25).

## Shot Breakdown; Combat.ShotBreakdown (Nov 2026)

- The game's hit-chance preview (`dka`, shown by `esm` as "xx%" by the cursor) calls the ranged formula `euf.a(att,
  tgt, min(distance, weapon range), target light (c5x.l, averaged), darkvision, ammo, burst, 1.0, awq.a(...))`;
  melee: `euf.a(att, tgt, awq.b(...), 1.0)`. `Combat.ShotBreakdown(target)` repeats the plain-attack call, and again
  from 3 tiles and at a fully lit target, so the differences are the game's own (no formula copied).
- **Shot Breakdown** (examples/ShotBreakdown): while the mouse is on a hostile, a note under the game's "xx%":
  "Range -18% (40% from close)", "Darkness -8% (30% if lit)" (tested: an Ironhead gunner 7 tiles away in the player's
  house, Beretta 99; the game showed 22%). Nothing shows when neither costs anything, or for melee weapons.

## Stealth Lens; Stealth.Notice, Character.ScreenBounds, Ui.Overlay (Nov 2026)

- `Stealth.Notice(observer)`: the game's own detection rule for the player as they stand: the AI sensor (`cn8`) calls
  `bui.a(target, Detection, Stealth skill a2n, distance bnx.a(tile, entity), SightRange, angle bnx.a(pos, facing,
  pos), light c5x.l(), darkvision)` each scan; positive = gaining; `bui.a(detection, stealth)` = spotted at once.
  Works samples the distance (0.1 tiles) for where the rate turns positive (`Within`).
- `Character.ScreenBounds` (where it was drawn last frame, interface units; from World's layer tracking, shadows and
  markers left out), `Ui.Overlay(draw)` (a full-HUD canvas that never takes the mouse: `iz` refuses it).
- **Stealth Lens** (examples/StealthLens): while sneaking, a label over each hostile in view: "notices within 7.4"
  (amber within 2 tiles of it, green beyond), "noticing you" (red), "can't notice you". Tested in the player's house
  against an Ironhead gunner (Detection 60 vs Stealth 29, light 0.39): 7.4 tiles; at 8 tiles nothing happened, at
  4.5 the label turned red and the gunner detected the player within about 20 s (combat).

## Survey Pins; World.HoveredTile; Minimap 1.1 (Nov 2026)

- `World.HoveredTile`: the map tile under the mouse (the world view's `dnn.an1()` -> `ak1.Location`), null over the
  interface.
- **Survey Pins** (examples/SurveyPins): Insert on a spot -> `Ui.Ask` for a note -> a marker (light blue); Insert on a pin
  -> `Ui.Confirm` to remove it. Locked containers on discovered tiles get an orange pin "Locked Locker (30)" (name,
  difficulty) until opened (setting). **Minimap 1.1**: a marker's label shows while the mouse rests on its diamond.
  Tested in South Gate Station: the pin "Stash", the locker pins, the hover labels, removing the pin.
- WorksTest's debug hotkeys now skip while a text box has the keyboard (typing "stash" opened Bret's dialog: H).
- **Minimap 1.2**: a click on the minimap opens a large map window ("Map: <area>"; again, or Escape, closes it): the
  same picture (shroud, exits, merchants, characters, markers with hover labels), by default the whole area centred
  (an isometric W x H area spans W + H tiles across), or a fixed span around the player (setting). Tested in South
  Gate Station North.
- `Camera` (Camera.cs): `Center` (the map position the world view is centred on, tiles: the camera `a3u` position
  `t1()/t2()`; setting it moves the view as right-drag scrolling does), `Zoom` (`dnn.y`), `TileWidth/Height` (half a
  tile on screen at this zoom: the world view's `a7m.as` x zoom), `ViewSize`. Measured: centre (16.5, 1.5) with the
  player at (16, 1), tile 64x32 at zoom 1.33.
- **Minimap 1.3** (like an area map in Baldur's Gate): a white box shows what the screen is looking at (the screen's
  rectangle maps to a rectangle on the isometric minimap: one map step is Camera.TileWidth on screen and k2 pixels
  there); left-click or drag on the minimap or the large map moves the view there (the player doesn't move);
  right-click the minimap opens the large map. Tested both maps in South Gate Station North.
- **Fixed: moving the Global Map window (Movable Windows) left its map behind.** A world view (`a7m`: the world and
  the map window's map `d69`) works out its screen origin (`m_b` from `at()`) only when resized (`a7m.f()`, from
  `jq`); the game never moves windows that hold one. `Ui.Move` now calls `f()` on every world view inside the moved
  element. Tested: the Global Map dragged 300 units, its map moved with it.

## Ui.WorldView: a live view of the world in a mod's window (Nov 2026)

`Ui.WorldView(width, height, centre)` -> `UiWorldView` (`Center` get/set): a second `mv` on the player's area, set up
as the game's own remote-view popup does (`aqu`: its own camera bw7 bounded to the area, input options off, the
player's sight `dnn.c`, cursor mode `edg.b`, no zoom wheel). Three traps found by measuring:
- **Placement:** `Ui.Add` moved the element before attaching it, so the view worked out its screen origin with no
  parent and drew nothing; `Ui.Add` now re-lays out world views after attaching (as `Ui.Move` does after moves).
- **Clipping:** a world view draws as far as the screen unless its clip rectangle is set when its pass starts
  (`a7m.vo` reads it). A parent clips only through `euz.UseScissorRect`, whose **getter has an obfuscated name**, so
  overriding the property from Works compiles but is never called (logged: False). The holder (`UiClipControl`) sets
  the clip around its draw instead: end batch, set scissor (Works' mapping), begin a clipping batch (the view's pass
  starts by ending one), draw, then end, restore, reopen as `a7m.vo` does.
- Each view redraws the area every frame: keep them small and few.
Tested: WorksTest `wt.pip` (a window showing the spot 6 tiles from the player), clipped, the main view untouched,
dragged with its window, with and without UnderRailFixes' occlusion effects.
- **Minimap 1.4**: the large map steps through the zone's other areas ("<" ">": a building's floors, a station's
  levels; `World.ZoneAreas` from `c1a.Areas`), each with what the player has explored there (no player dot or view
  box on other floors). "Remember explored areas" needs nothing from the mod: the game keeps its own fog of war per area
  in the save (measured in the player's house: 364 tiles hidden on the first visit, 217 when back after exploring;
  `wt.areas` counts discovered tiles per area: ground floor 187 of 404, upper floor and basement 0, never visited).

## Mod text and sizes follow the interface size (Nov 2026)

The player plays on Huge (logged now at HUD creation: "ui: interface size Huge, text font Fonts\C22sb, line 36").
Mod text used C13b at every size (small on Large and Huge). Now: the text font is the theme's (`wj.fo`), `Ui.LineHeight`,
`Ui.Scale` (`wj.g4`), `Ui.S(n)`; Works' widgets, HudText, the abilities bar, the custom stats page and every mod's
layout use them (Quest Tracker, After-Action Report, Merchant Ledger, Loadouts, Bounty Hunter, Vendor Directory,
Workbench Planner, Beastmaster, Hunger, HUD Layout, Shot Breakdown, Stealth Lens, Minimap); `UiRows` rows grow to the
game's button height; `Ui.TextBox` takes the theme's field height. Checked at Small and Huge (HUD, Loadouts, Ledger,
Vendors, Planner). Rules: UI.md, "Sizes".
- **Edge exits** (`Zones.AddEdgeExit(mod, id, zone, area, tiles, toZone, toWaypoint)`): a Works area trigger that
  sends the player to another zone's waypoint when they walk onto its tiles, as the game's own transitions; listed in
  `Zones.EdgeExits` (the Minimap draws them in the game's red for "another map"). Entries in the first second after a
  zone loads are ignored (the player is a new character object, so standing on the tiles at arrival counts as entering;
  afterwards they're inside and it fires only after stepping off and on). Tested: walking onto 2 tiles in the
  residential district took the player into the mod zone; the minimap showed the strip. Not tested: arriving on one.

## Gauntlet, Grudges, Collector's Checklist; catalogue APIs (Nov 2026)

- `Items.All()` (every item path), `World.Blueprints` (every entity blueprint), `Progression.StudiedOddities` (the
  player's `e3q.m_h`: oddity code -> times studied, what the Oddities window counts), `Character.Blueprint`: entities
  don't keep their blueprint, so a best guess: the creature blueprint whose file name is the character's name in
  lower case without spaces ("Praetorian Bomber" -> ...\praetorianbomber; "Praetorian Enforcer" matches none).
- **Gauntlet** (examples/Gauntlet): opt-in challenges in Options -> Mods (damage taken/dealt %, fewer AP, prices %, XP %),
  a HUD note while any is on. Tested: damage taken 200% (10 -> 20), the note.
- **Grudges** (examples/Grudges): hostiles alive and hurt when a fight ends are remembered (name, guessed blueprint, zone);
  entering another zone, with a chance, one is spawned hostile 5+ tiles away with a warning. API for other mods:
  `Mods.Call("Grudges", "Hold", character)`. Tested through the API (a Praetorian Bomber returned hostile in the
  player's house); the fight-ending path itself wasn't played through.
- **Collector's Checklist** (examples/CollectorsChecklist, Home): every oddity, studied ones green with counts, ones in
  the bag amber, "N of 125 studied". F4 first: Works found it was Bounty Hunter's and left it unbound (logged), so Home.
- Save check after all of this: 61 of 61 files load in the stock game.

## Smaller download: no WPF in the bundled runtime (Nov 2026)

The bundled Windows .NET 10 runtime was 173 MB, 95 MB of it Microsoft.WindowsDesktop.App (WinForms and WPF). Following
every assembly reference from the game, Works and Harmony (Mono.Cecil) reaches WinForms only; about 49 MB is never
referenced, nearly all WPF. `tools/trim-runtime.py` (run by build.sh) removes the WPF family and its native libraries
(202 files with their language resources, 53.5 MB) and their entries in the framework's .deps.json (the host checks
the files it lists); smaller unreached pieces WinForms may load by name stay. Runtime folder: 173 -> 119 MB. Tested:
the game starts on it under Proton, loads, changes zone, quicksaves; tools/check-release.sh passes. Not tested on
real Windows.
- **Launcher icon**: on Windows the patcher copies the game's icon resources (its first RT_GROUP_ICON, 32512, and the
  RT_ICON images it lists) from the player's own underrail.exe into the launcher (installed as underrail.exe, an
  apphost with no icon) with the Win32 resource APIs (src/Installer/LauncherIcon.cs); nothing shipped. Tested with
  the Windows patcher under Wine: the launcher got group 32512 and both images (12840 and 3240 bytes, as the game's),
  and the game starts through it. Linux: skipped (no Explorer). Not seen in a real Windows Explorer.
- **Soak test** (Nov 2026): 20 minutes in the HousePets save with every mod on, into the house and out every 2 minutes
  (19 zone loads: placements, pets, minimap, HUD rebuilds). Memory: 1023 MB at start, rising to a plateau of 1371 MB
  by 17 minutes, then 1118 MB after a collection: caches, no leak. No errors in the log.

## Options on the new-game screen (NewGameOptions, Nov 2026)

The game's new-game flow (workflow StartNewGame, `dmb`): create the game (`a2g` -> `d6f.arf`: GameEvents.NewGame),
then the Game Rules screen (`c9v`, opened by `hj` from `bnu`: Rules tab = difficulty and experience system; Custom tab
= the custom difficulty's sliders), Accept (`c9v.a(bool)`) -> character creation. So NewGame fires *before* the
player picks anything.
- `NewGamePage.Add(mod, page => ...)` (Nov 30 2026): the low-level row builder for that tab: Heading (a label in
  the Rules tab's heading font; c9v has no heading builder), Separator (`c9v.b(bool)`), Toggle (Ui.TickBox in
  `c9v.a(key, label, control, extra, centre, wide, offset, hover)`), Slider (numbers or names), Choice (an aw9 made
  as t1.CreateComboBoxFromEnum does, at t1's size: at c9v's 22 px row height its open rows drew nothing; added last
  with `c9v.d()`), Row (a mod's element). AddSlider / AddChoice are built on it (both still the slider row). Tested:
  every kind shown, the dropdown opened and picked, the custom row clicked, Accept -> the values in SaveData.
  Dec 1 2026: Choice takes `(key, label, texts, values, string fallback)` as SettingsPage.Choice and keeps the value
  string in SaveData ("newgame.<key>"), read with `NewGameOptions.Get(mod, key, string fallback)`; the rows' values
  (and `NewGameRules.ModValues`) are int or string. Tested (menus.sh): Plum shown at first, Pear picked, "pear" read
  back after Accept.
- `NewGameOptions.AddSlider(mod, key, label, value, min, max, step, percent)` / `AddChoice(mod, key, label, names,
  value)`: rows in a "Mods" tab Works adds to that screen (a postfix on the c9v constructor: a new `cvh` page, the
  screen's own row builder `a(key, label, value, min, max, small, large, percent, changed, text, wide)` pointed at it
  by setting its fields aj/ai/ah/ak). On Accept (postfix on `c9v.a(bool)`) the values go into each mod's SaveData
  ("newgame.<key>") and `NewGameOptions.Applied` runs; `NewGameOptions.Get(mod, key, fallback)` reads them later.
- **Gauntlet 1.1** uses it: Off / Tough / Brutal / Custom on the new-game screen, kept with that game (Custom: the
  Options values when the game starts); older games are Off. Tested: the Mods tab with the game's slider, Brutal
  chosen, Accept -> "challenge for this game: damage taken 200%, ...". Not played through: character creation and
  a save/load of that new game (the values use the same per-save data as every other mod).
- Edge exits also ignore the first second after they're made (one made under the player sent them at once).
  Arriving on one was tested: no bounce; stepping off and on travelled.
- **Grudges 1.0.1**: hostiles are noted when they take damage during the fight (one that flees may have left the area
  by the time the fight ends), struck off when they die. Tested with a real fight (wt_testzone with its neutrals
  removed: they and the Praetorians in cc-res kill a fleeing rathound, which correctly leaves no grudge): the rathound
  fled, combat ended, "Rathound holds a grudge", and on entering the next area "Rathound returned in cc_ph".

## Reloading mod code (ModReload.cs, Nov 2026)

- `works.reload <mod>` / `works.reload code` / `HotReload=1` (UnderRailWorks.ini; checks DLL times every second,
  reloads once a DLL stopped changing). With HotReload=1 every mod loads from memory into its own collectible
  AssemblyLoadContext (reached by reflection: Works compiles against Mono's reference assemblies); otherwise mods load
  with LoadFrom as before and a reload puts the new code in a collectible context.
- Ownership: `ModScope.Current` is the running mod (Load/PostLoad, each hook handler, commands); `Ui.Add` records
  elements against it. Every HookBase registers in `ModScope.Hooks` (RemoveOwner, RunFor).
- A reload: Unload() -> hook handlers, Harmony (`UnpatchAll("mod.<id>")`), windows, HUD parts, owned
  interface, commands, triggers, loot/store rules, dialog patches, item edits list, Mods.Provide, NewGameOptions,
  settings page, ModConfig types of the old assembly, abilities/skills/recipes -> context unloaded -> LoadCode ->
  PostLoad -> GameStarted / ZoneLoaded / HudCreated for that mod only (Hud.WhenReady skips its immediate build during
  a reload, since HudCreated runs after).
- Things the game holds stay: feats keep their emitted type (Feats.Add reuses it), item edits aren't applied again
  to cached definitions (ModScope.Reloading).
- `works.patches [owner]`: Harmony patch counts by owner.

## CharacterControl (Control.cs, Nov 2026, for the Co-op mod)

- `CharacterControl.Take(mod, c)` / `Release` / `IsControlled` / `All`: prefix on `bm6.r7(eds)` keeps only the
  awareness step `a(eds)` (skips the combat step `b(eds)` with its 15 s turn timeout `m_ab`, and the out-of-combat
  tactic `m_c.avh()`). Release clears `m_ab`.
- `Character.Attack(target)` = `amc.b(amc)` (btk AutoAttackAction; walks into range, AP checked by the game),
  `EndTurn()` = the current `d4n.f()`, `IsTakingTurn`. `MoveTo` works on its own combat turn (djk through the action
  queue, MP spent in em1.hj), refuses non-floor tiles; it can't tell a missing path.
- `AttitudeTo(other)` (efk.a(faction table = cyt.ac(), other's FactionId)), `SetAttitudeToFaction(faction, a)`.
- AI target choice `bq1.f7`: candidates must be hostile; `playerNativeAlly` targets are a fallback (only when
  nothing else); then nearest. A co-op character belongs in faction "player".

## Multiplayer support: what Co-op needed (Nov 2026)

All game-side; the networking stays in the Co-op mod (docs/Multiplayer.md). Each is usable without networking.
- **Menus:** `MainMenu.AddButton(mod, text, onClick)` (game-styled, above Exit; the column grows upwards);
  `Ui.Window` also opens over the main menu; `Ui.Ask(..., alsoAllow)` (the save-name box only types letters, digits,
  spaces: an address needs ".:").
- **Saves on command:** `SaveGames.SaveNow(name)` (cnk.arg, synchronous), `SaveGames.Load(name)`
  (LoadGameFromMainMenu / LoadGameFromLocale), `SaveGames.Folder`, `SaveGames.CanSave` (cnk.arh: not in combat).
- **Identity and placement:** `Character.EntityId` (cae.qe(), kept in saves; spawned characters get a new one),
  `World.ByEntityId`, `Character.Facing`, `Character.PlaceAt(Vector3, facing)` (a0l.a, fractional).
- **Walking:** `Character.WalkTarget` / `IsWalking` (the current djk), `Character.WalkTo` (re-orders a walk the game
  cut short). A walk step stops for good where two bodies' footprints meet (bpr.fr, the collision handler's kq says
  characters collide; everyone has a 0.75 footprint): while a controlled character steps, the player and other
  controlled characters don't block it (ControlHooks.Passable). `MoveTo` in combat: only a character *in* the fight
  waits for its turn.
- **Using things:** `Character.UseObject(entityId)` (ale.b: walk there, use, as the player's click),
  `Character.TakeExitAt(x, y)` (ale.a(tile, trigger); the game then changes zone for everyone), `World.ExitTiles`,
  `World.Doors` (`Door.IsOpen` set quietly with passability, `Toggle`, `IsLocked`), `Container.EntityId`,
  `Inventory.Put(item)` (an existing item into a bag).
- **The player's orders:** `Simulation.PlayerOrdering` (tf.lj: every click order and the attack key; Kind Walk /
  Attack / Talk / Use / Ability / Travel, the tile, Target, TargetEntityId; Cancel).
- **A world shown from elsewhere:** `Simulation.Frozen` (held by mods: `SetFrozen`) (ix.a runs walking only: em1 / qy / bpr / dnf / bsz;
  crp.aho skipped), `Camera.Follow(character)` (dka.akx().ae0).
- **Player-style characters:** `World.SpawnFromCharacterFile(path, x, y)` (a .char sheet, the body built as the
  player's by d6f.a(au2), then given a StandAloneProvider with its own sheet), `Character.ExportTo(path[, date])`
  (as d6f.arv: the HUD's and body's handlers off the sheet while it's written), `Character.HasPlayerSheet`,
  `World.MakePlayer(c)` (cyt.a(sheet), au2.a(body), the providers swapped, e2b.d moved, the HUD rebuilt with
  ps.anc(); tested: the HUD showed the new character's 30/90 health and the game's low-health bark),
  `World.StartNewGame()` (the menu's New Game: azl.aty()). Exports compare equal only with a fixed date; the sheet's
  bytes change all the time anyway (its fog of war, clocks).
- **Conversations held by another character:** `TalkAs.Talk(speaker, npc, onLine, onEnd)`, `TalkAs.Choose(i)`,
  `TalkAs.Close()`. The speaker walks there (WalkTo; the game's own approach step didn't move a controlled character)
  and starts it without approach (j7.a(target, false, null, true)); cyt.v() is swapped to the speaker's sheet while
  the dialog evaluates (zq.n1, and each answer: runtime aud/aue then zq.nz), so its own skills and items answer the
  checks and scripts give to it; the window stays hidden (the controller's b(false)) and the counters zq.n1 raises
  (dka.aml / amf / amh) are lowered, and raised again before zq.n2 lowers them, so the game isn't paused. One at a time.
- **Combat:** `Combat.Join(c)` (crp.ahn(amc)), `Combat.Leave(c)` (crp.a(amc)). In a fight the whole zone is
  turn-based and every character with an AI is in the turn order (registered by crp.ahx when it becomes active); a
  fight doesn't end while a hostile combatant has detected any `Party` member (crp.ahs extended).
- **The party:** `Party.Members` (the player + characters mods add: what "the players" means for any mod),
  `Party.Add/Remove/Contains`, `Party.NeedTogether(mod, PartyNeed.EnterZone | Talk | Use, key, distance)` checked at
  a0l.a(c5x, c2w), dka.amu and bim.a (refused with a floating line), `Party.Missing(who, distance)`.
  `Exits.Disable/Enable/IsEnabled(zone, x, y)` (refuses the walk to the exit, ale.a(tile, trigger)). The game's own
  exits can also be closed by map scripts (each trigger has a condition: b0j.Condition, cdo.c()).
- `works.body <name>`: a character's footprint, size, entity state, combat state (debugging).

### Multiplayer support, round 2 (2026-11-12)
- **Trading:** `Item.Pack/Unpack` (items with the game's own serializer and binder, eoq + dds: every detail kept),
  `Character.SetStock` / `StoreName`, `Trade.Open(merchant)` (dka.amw), `Trade.IsOpen`.
- **Experience:** XP is hooked where a player sheet takes it, `e3q.c(int)` (the player's own path, awq.a for kills,
  quests and the console, never went through amc.a); `Progression.ModifyExperience` now says `Who`, `Reason` (from
  awq.a / amc.a) and `FromOddity` ("studying an oddity: ..."); `Progression.CharacterExperienceGained(character, xp)` (Dec 1 2026: merged into `ExperienceGained(XpGained)`);
  `GiveExperience` works for any player sheet.
- **Sight:** `Character.CanSee(other)` (the game's field of view, walls and all: bm6.a(tile); wider than the sight range: an NPC's is at least 10 tiles), `Character.SightRange` (the sheet's: the player 13, a Commoner 10, a Rathound Alpha 8),
  `Character.HasNoticed(other)` (its AI's detected state, bm6.e; not sight: a starting fight tells the enemies about
  the player's whole side).
- **A copy of another game:** `Simulation.IsMirror` (held by mods: `SetMirror`; off on the main menu) makes Works' world-changing calls refuse (logged once each) and
  skips mod placements on zone load; `Simulation.Apply(...)` is the copy's own way through.
- **Zones as data:** `Zones.Export(zoneId)` / `Import(bytes)` / `ZoneOf` (the three stored blobs, lmaps\<zone>_L1.uzl,
  .uzdm, .ap, from bmg's ccc; the current zone stored first with d6f.arr(false)), `Variables.Snapshot()` /
  `SetValue`, `Zones.CharacterLeaving` (a non-player taking an exit; `ZoneLeave.Character`),
  `World.Despawn(c)` (any character but the player).
- **World map:** `WorldMap.Mark(mod, key, zoneId, colour)` / `Unmark`: an outline on that zone's map node (a postfix
  on eg0.a(e5q, d69)); the map's ids are in their own case ("CC-RES"), and its MapOutline shader is always orange,
  so marks use the creature Outline shader, which takes OutlineColor.
- **Fixes found on the way:** `World.MakePlayer` unbinds the HUD from the old sheet first (ps.amy: the quick-bar slots
  dvx subscribe and never let go, and a zone stored with that character then failed: "Zone transition failed"); a
  controlled character stopped between tiles is settled onto one (an attack's approach starts from a tile); a sheet
  copied from a character here gets a new Uid (the killer was found by Uid); a spawn's real blueprint
  (`Character.Blueprint`) instead of a name match.
- **Conversations for everyone:** `Dialogs.LineShown(TalkLine)` (zq.nz: every line of any conversation;
  `TalkLine.Talker` is who holds it, from zq's initiator), `TalkAs.Talk(..., pause)` (pause as for the player's own),
  `Character.TalkTo(npc)` (j7.a, the player's click).
- **The acting player:** `Party.Acting`, `Party.As(character, action)`: while a party member acts, `World.Player` is
  that member for mods' handlers (object use, container opening, item taking, items into their bag, their XP). So
  mods written for one player act for whoever did it in co-op.
- **Player screens:** `PlayerScreens.Provider` (`IPlayerScreens`: Popup, Message), set by a multiplayer mod (`SetProvider`, owned: gone with the mod). Ui.Ask,
  AskNumber, Confirm, Choose and Notify.Log go to the acting player's screen when that's another player's; the answer
  runs the callback here as that player. Single player: unchanged. A mod can aim one at a player with
  `Party.As(player, () => Ui.Confirm(...))`.
- **Keys for the real game:** `Simulation.KeyNeedsTheRealGame` (on a copy: a mod key whose handler was refused a world
  change), `Keybinds.Replay(mod, key, who)` (that mod's Update handlers once with the key pressed, who as the player),
  `IPlayerScreens.IsRemote` (Ui.Window isn't opened here for a remote acting player), `Party.LeveledUp(who, level)`.
- **Abilities for any character:** `Character.UseAbility(abilityId, itemId, target)` (as the AI: ecf.a(capability,
  eru(the character), item), cp.b for aimed ones, cp.a for toggles; target a Character, a Point or null for itself),
  `Character.SwitchWeapons()`, `Character.Reload()` (d3k.a), `Item.AbilityId`, `Item.Id`; `PlayerOrder.AbilityId` /
  `ItemId` / `TargetsTile` / `TargetsSelf` for the player's du and e06 orders. The game's em8.f1 always acts as the
  player, so orders aren't replayed: the ability is built for the character.
- `Hud.AddPart` stacks again after PartAdded handlers (a part moved to a saved place by HUD Layout no longer covers
  another).
- **Deaths and game over:** `Combat.Dying` (DeathAttempt: cancel and the character is left at 1 health; prefix on
  efk.a(cwt, cru, bool), every death's path), `GameEvents.GameOver` (cancel: the game goes on; dgz.cr, which fires
  for any death in the player's faction), `World.EndGame()` (the game's death screen, dka.y()).
- **Buttons for the real game:** `Simulation.ButtonNeedsTheRealGame` (on a copy: a mod button whose click was refused a world
  change), `Ui.PressButton(mod, text, who)`; a Ui.Button's click runs as its mod (ModScope.Current).
- `Character.ReplaceSheet(path)`: a player-style character (not the player) takes the sheet from a .char in place.
- `Ai.CurrentTarget(npc)` / `Ai.SetCurrentTarget(npc, target)`: the character an NPC's AI is after (null: it chooses again).
- `Ai.IgnoresTarget` (npc, candidate) -> true: left out when the NPC chooses whom to fight (the game's own choice runs on the rest).

## Release review (Nov 14 2026): what was found and fixed before freezing the API

Five read-only reviews (loader, save data, names, world/items, interface), each finding checked in the code first.
- **Loader:** versions are compared as major.minor.build.revision with missing parts 0 (`"0.9"` and `"0.9.0"` were
  unequal, so a mod with `"works": "0.9.0"` was refused); `v1.2` and `1.2.0-beta` read as 1.2 / 1.2.0; a mod without
  `"version"` gets its DLL's before requirements are checked (the DLL named after it, or the only one, not a library
  it ships); duplicate ids (an old copy beside a new one) and ids outside `[A-Za-z0-9._-]` are refused; a DLL that
  fails to load stops the mod; a PostLoad failure takes its dependents out (at start and on reload: never
  half-running); `mods.ini` lines are matched on the trimmed id (hand-written `Foo = 0`, duplicates); `settings.ini`
  goes in the mod's folder, not `Mods/<id>`; a loop in sortAfter / sortBefore / optional drops those orderings with
  a log line instead of refusing both mods (only a loop of requirements does); where requirements move a mod against
  the player's order, the log says so; the player's order keeps switched-off mods in their places.
- **Hooks:** a run keeps its handlers' owners even when a handler adds or removes one meanwhile (copy-on-write arrays
  each with their owners: `ownersOf`), so what they add stays theirs and errors name them; the reload catch-up runs
  as the mod; failure counts of a removed mod's handlers are dropped (they kept the old code alive).
- **Hot reload:** patches a mod made with its own Harmony instance are removed too (every patch whose method is in
  the mod's assemblies); a fixed build of a mod whose code failed is tried (it used to need a restart).
- **Cross-mod:** `Mods.Api<T>` with the asking mod's own interface (ApiProxy, see the section on mod APIs);
  `Mods.Call` matches parameter types and never throws.
- **Save data:** see "Save data files" (atomic write, `.bad`, NaN refused, failed saves, statuses). `WorksMod.Data`
  removed: `SaveData` is the one store.
- **World and items:** wrappers of the same game object are equal (Item, Container, Lock, ItemDefinition: new
  objects on every call, used as dictionary keys by mods); `Character.IsInWorld`; no empty or negative stacks
  (`Inventory.Add/Take`, `AddMoney`, `TakeMoney` now false for amounts not above 0, `Item.Stacks` at least 1);
  `Kill` and `Health` do nothing to the dead (the game ran deaths twice); `Party.Members` has the real player while
  a member acts (`World.RealPlayer`); `World.Visible` / screen bounds and followers are forgotten on a load;
  `Notify.Over` and `Equip` can't throw into a mod / lose an item; `Variables.Set` returns false at the main menu
  instead of throwing; `Character.Id` / `Key` work for placed objects; console commands log a clash.
- **Interface:** callbacks Works runs for a mod (widgets, popup answers, settings buttons, main-menu buttons,
  OnChanged) run as that mod (`ModScope.As`), so what they add goes on reload; settings.ini numbers accept "1,5",
  refuse NaN, and are kept inside `[Range]`; mods' sliders show their value, not "N%"; an enum default that isn't a
  member no longer kills the settings page; windows of a rebuilt main menu are closed; text boxes no longer polled
  once off screen; main-menu buttons once per mod and text, the panel kept on screen; new windows start inside the
  screen; mods' keys don't fire in Options or Escape while typing; keys added later are checked against the game's;
  tooltips survive their element being off screen for a while; popup questions wrap.
- **Game rules** (a sixth review): damage dealt from inside a damage handler stops after 3 levels (it recursed into
  a stack overflow, which nothing catches); corpses skip the damage hooks; `Combat.Damage` returns 0 when the damage
  is absorbed (it threw) or the target is dead; removing a part from `IncomingDamage.Parts` sets that part to 0 (it
  shifted amounts onto other types; `DamagePart.Type` is read-only); `Combat.Round` restarts only for a fight that
  wasn't going (crp.ahn runs on every hostile attack) and on a load; `TurnEnding` only when the game ends the turn;
  turn points written back only when a handler changed them (fractions kept); a cancelled death keeps the health it
  had (1 if none) and clears the attack's kill flag; `StatusApplied` only for applied effects (not one kept out by
  a stronger one); feat keys are letters, digits and '_' (a '.' in the mod id lost the feat); an ability's AP never
  goes below 0; a failing `OnUse` is reported and doesn't run the stock use too; `TrapDisarmed` says Recovered only
  when the trap had an item; `GameOverAttempt.Who` names the death that ended the game.
- **Content packs** (a seventh review): quest ids as defined (the game matches journal entries by exact name); one
  condition / effect per object, unknown keys and built-in names taken by mods refused; numbers and true/false parsed
  strictly; every entry reported with file, index and id; item paths checked at the first main menu (not at load:
  the game's item data isn't there yet, and a failed lookup used to be cached for the session); effects safe
  without a player (newGame); QuestChanged only on a change; a hot reload loads the pack again; mod files must be in
  the mod's folder. Open (format decisions for 1.0): quest ids and flags are global and go into saves (prefix with
  the mod id?); `"is"` (conditions) vs `"state"` (triggers); `give` takes a path, `take`/`has` a code.
- **UnderRailFixes (Occluded Characters)**, an eighth review: a keyhole error no longer leaves the world batch begun
  (the game's next Begin threw) nor a front tile bound (split is marked before the targets are switched); the GPU
  memory (up to three screen-sized targets) is freed once the effects are off (between frames, from the game's
  update) and on Unload (hot reload leaked ~90 MB at 5120x1440 each time); the last map's world view isn't kept
  alive; settings taken from 1.x respect its GameplayFixes switch. Open: per-frame work before anyone is covered
  (arrays per layer, Bounds reads) with the default Lines effects: measure before changing.
- **Names** (TODO.md, "Before releasing the API as 1.0"): `Add` for registering, US spelling, `Character` for the
  acting character, `Interface.PixelsPerUnit`.

## API mods (Nov 18 2026)

When Works lacks something that needs the game's code, a mod can patch it with Harmony once and offer it to other
mods (SMAPI's framework mods, tModLoader's library mods), so the game code lives in one place and other mods build on
a stable API. Works' part: `new Hook<T>(mod, name)` / `new ReplaceHook<T>(mod, name)` (public now), giving an API
mod's events the same ownership, order and failure handling as Works' hooks; only the maker runs one
(`Run(mod, ...)`, `RunUntil`; Works' own hooks can't be run by mods, logged once), and a hook goes with its maker's code
on unload/reload (with the handlers other mods added: they re-add on `Mods.Reloaded`). With `Mods.Provide` /
`Mods.Api<T>` (interfaces, no DLL reference) and `requires` versions that's the whole pattern. Example pair:
`examples/GameText` (one patch on the game's text lookup `qv.b`, offered as `Shown`) and `examples/GameTextUser`;
smoke.sh checks the chain, the refusal, and a hot reload of the API mod (the consumer re-hooks, the text changes once).
Guide: docs/ModdingGuide.md "Making an API mod". An API mod used by several mods is the first candidate to move into
Works.

## Mods screen and live switching (Nov 18 2026)

Switching mods on and off, their order and profiles moved out of Options -> Mods into a **Mods** button on the main
menu (Works' own, first above the mods' buttons): `ModManager.cs`, a Works window (`Ui.OpenWindow` with no mod: centred,
place not remembered) with the mod list (loaded ones numbered in load order, then the rest by name), the selected mod's
details (status, the last switch's result, description, requires / works with / not with / needed by, a pointer to its
settings) and Switch on/off, Up, Down; Profiles... and Automatic order at the bottom. Options -> Mods keeps the
settings: Works' engine fixes and a button per loaded mod with settings.

Switching is live, from the main menu only (in a game it's refused: that game's saves would be made with other mods
than it was played with): `ModReloader.SwitchOff` (dependents first, Unload, Forget as a reload, placements, the code
released) and `SwitchOn` (requirements first, Works version, incompatibilities, LoadCode into a collectible context,
content and texture packs, PostLoad, after the loaded mods; Mods.Reloaded raised). `ModScope.Leaves(mod, what)` records
what the game keeps until a restart (items, feats, quests, status effects, zones, pictures, music, sounds); the screen
says so after switching such a mod off. Order changes apply from the next start (the loaded mods' patches and
registrations are in load order already). Console: `works.mod on|off <id>`. smoke.sh switches GameText off (GameTextUser
with it) and GameTextUser on (GameText with it) on the menu, then checks the API mod works in game, and that switching
in a game is refused. tModLoader and SMAPI both need a reload/restart for this.

## Old mods on a new Works: decided by use, not by number (Nov 18 2026)

The loader no longer refuses a mod because its mod.json `"works"` differs (another major, a newer minor, another 0.x
minor). ModCheck decides: every Works type/member used exists with the same signature and is public; every override
in the mod's classes still overrides a Works method (else silently never called); every abstract member of a Works base
and every member of a Works interface it implements is implemented. All there: it loads, the declared version shown in
the Mods screen's details and logged when different; no player warning (nothing to act on). Retired API
(`[Obsolete]`) is noted for authors. As SMAPI (tModLoader refuses builds for other tModLoader versions and ports source
with tModPorter). Test mods: OldButFine (declares 0.5, loads), GoneOverride (overrides a stand-in WorksMod.OnFuture:
refused by name), NeedsNewer (uses World.FutureFeature: refused). Not covered by a test yet: the abstract/interface
checks. Next, only if a major ever needs it: SMAPI-style rewriting of renamed members at load.

## Options -> Mods sections, settings rules, main menu rebuilt (Nov 18 2026)

- **Sections:** Options -> Mods is one view: Works' line, then a section per part (Works' engine fixes, each loaded mod
  with settings) behind a "+ Name" header button, closed until clicked (open ones stay open while the game runs).
  `TabScroll.Fold`: a y-range of the page (as built) that can be closed; Show places rows at their y less the closed
  folds above (a fold inside a closed fold isn't counted twice); Refold recounts the scroll range. By y-range rather
  than by control, so dropdowns (added to the page last by t1) fold with their row.
- **Settings rules** (ModConfig.cs): `[EnabledIf]`, `[ShowIf]` (a setting of this mod or "OtherMod:Field", a value or
  "!value"), `[EnabledIfMod]`, `[ShowIfMod]`; `OnEdit(field, SettingsEdit)` for changing settings while the player
  edits (SettingsEdit.Get/On/Set, this mod's or another loaded mod's; a value set there doesn't call OnEdit again, so
  two mods can't loop). SettingsPage records each row's controls and y-range; ModOptions.Tick (every update while an Options
  page with mod settings exists) polls the rows for the player's edits, calls OnEdit, then applies every row's rules
  (greyed: controls disabled, labels in grey; hidden: the row's fold closed). Wall Vision greys its effect rows while
  Show occluded characters is off. Tested in game (WorksTest's config): greyed and hidden rows, a missing mod, another
  mod's setting, OnEdit setting its own and Wall Vision's settings. Greyed dropdowns don't open but keep their colours.
- **Main menu rebuilt** when the Mods window closes, if a mod switched while it was open changes the main menu (its
  buttons, a texture replacement, a MainMenuCreated handler, music): `MainMenu.Rebuild` = a new a8k with the current
  one's controller (as the game does). Switching off now undoes a mod's texture replacements (`AssetStore.Forget`:
  dropped from the game's cache, the original loads next time) and its item icons, so pictures no longer stay until a
  restart; a reload puts them back (the texture pack is scanned again). Tested: a texture-pack mod replacing the menu
  art switched on (art shown) and off (the game's art back) live, Co-op off (Join a Game gone).
- **Mods screen:** To top, Refresh (`ModLoader.Rescan`: new folders read and switched on as at a start, removed ones
  gone or noted, changed DLLs reloaded), action buttons wrap into rows when they don't fit, long names cut, the list
  scrolls to the selection. Escape closes mod windows on the main menu too (the in-game key handler doesn't run there).

## Works tab and staged Mods screen (Nov 18 2026, later)

- The Options tab is called **Works**. Works' own settings (Resolution, Interface, Zoom, Frame rate groups) sit under
  the "UnderRailWorks x.y.z" heading, not in a section; then a **Mods** heading and an accordion row per loaded mod with
  settings. The row is drawn (Ui.Custom), not a button: the whole width clickable, a chevron at the left (right when
  closed, down when open), the title in the interface's orange, the version right-aligned in grey, a one-unit rule in
  dark orange under it, a faint fill under the mouse (web frameworks' accordion / disclosure header).
- The Mods screen stages its changes: Switch on/off (requirements staged on, dependents staged off, each noted), Up /
  Down / To top / Automatic order, profiles, Refresh's new mods; the list shows them in yellow ("on/off when
  accepted"). **Accept** makes them (off first, then on in the staged order, the order written for the next start,
  the profile marked in use, the main menu built again if needed) and closes; if a switch fails the window stays with
  the reasons. Cancel, Escape and the close button drop them. Mods that failed to load are listed unnumbered after the
  load order and aren't retried by Accept (switch off and on, or Refresh after fixing, to retry). The left bottom
  buttons move to a row of their own when they don't fit beside Accept / Cancel.


## Drawing API: composing parts, routing, the world pass back to Preview (Nov 18 2026)
The drawing API had one user (Wall Vision) and let mods break each other: `DrawLayer` was the only way to change a
layer, one mod took it, and the keyhole took every layer after its split, so a mod lower in the load order that took a
layer hid it from the keyhole (holes, scenery that never faded).
- **Composing parts (stable):** `TileMarks` (a mod's set of marked tiles; drawn in each tile's extras step right after
  the game's grid, with the world batch, so they lie on the floor and the keyhole carries them), `WorldDraw.LayerColor`
  (every handler changes the colour in turn; Works sets the layer's tint before LayerStarting and puts it back after
  the layer is drawn: scenery layers persist between frames), `World.ToScreen(Vector3)` / `World.TileBounds(Point)`
  (a7m.vq; the tile size is a7m.as, an esj, read by reflection), `Stealth.NoticesAt(observer, tile)`.
- **Routing vs looks:** `RouteLayer` / `RouteTileExtras` (where a layer goes) and `DrawLayer` (how it looks) are
  separate. A look that changes the render target is stopped (checked with FNA's GetRenderTargetsNoAllocEXT, only
  when looks exist).
- **Routes are requests (Nov 20 2026, before 0.0.1):** RouteLayer was a ReplaceHook: one mod took a layer and drew it
  where it liked with `LayerStep`, so a second router never combined with Wall Vision's keyhole. Now every mod's
  handler adds requests to one `LayerRoute` (Hide, AlsoInto(picture[, blend]), SplitHere) and Works carries them out
  (LayerRoute.cs, `Passes`): the split first, the copies in the order asked (each with every mod's look and tint), then
  the layer into the current picture unless hidden. Works owns the render-target and batch switching (the world batch
  restarted as a7m begins it: Deferred, AlphaBlend, PointClamp, depth Default in the current picture and None
  elsewhere, a scissor rasterizer), and after WorldDone's handlers puts each split's picture onto its Below, the
  last first, so several mods' splits nest. Mods' own pictures: `WorldDraw.Picture(mod, name)`. Wall Vision's
  keyhole was ported onto it (split; floor near a hole hidden, copied below and copied into its own picture with the
  Cut blend) and lost its own target switching (BindTile, AlsoOnScreen, EraseInFront, the old tile list). Checked by
  pixel-comparing the keyhole on the same save before and after, and by drawing.sh (WorksTest copying characters into
  its own picture and hiding shadows during Wall Vision's split).
- **Preview again:** every world-pass hook, `Outlines`, `DrawContext`, `GameBatch`, `LayerShader`, `LayerView`, and
  the drawing/tint members of `Layer`, `WorldView`. Read-only handle members stay stable (LayerColor hands out Layer).
- **Second user:** Stealth Lens marks the floor where each enemy in view would notice the player (setting, on).
- `works.drawstats`: layers coloured, routed (by mod), drawn by a look (by mod; inside a route), tile marks (inside a
  route). drawing.sh: `wt.drawcompose` with the keyhole on must show looks and marks inside Wall Vision's route
  (measured: 12,182 looks and 13,606 marks inside the route over 600 frames); `wt.drawbadlook` must be stopped.

## Drawing: post-processing, Lights, trace, helpers, docs/Drawing.md (Nov 19 2026)
- **Post-processing stage** (`WorldDraw.PostProcess`, stable): a new patch point `WorldDrawHooks.WorldStarting` after
  the world pass's first `cp9.a()` (in the method with the SetRenderTarget(null) reset; check-release's hook list has
  it). While an effect exists, Works binds its own screen-sized target (Depth24Stencil8, PreserveContents: Wall Vision
  switches away and back) there, keeping the viewport; Wall Vision saves that as its "screen", so its keyhole
  composites into Works' picture. After WorldDone's handlers the effects run in load order (ping-pong between two
  targets; false = unchanged), then the result is drawn onto what was bound before (screen or save screenshot).
- **Lights** (stable): the game lights per tile (ak1.d: Guid -> c3y stamps, alr.aej() -> ae8 colour/kind; ak1.Lightning
  = area start light with stamps, clamped min/max); a thing's light = its tiles' average; a7m.a(b0b, bool inSight)
  returns it and a7m.ir multiplies each layer's tint by it. A Harmony postfix on that method runs
  `Lights.Modify` (`ObjectLight`: the thing, in sight, its settable colour; nothing when no handler); `Lights.GameLighting`
  is Works' handler on it while any request is there (only for things in sight: the fog of war's remembered colour is
  left). Measured with works.perf: a handler sees ~150 objects a frame in a small room. `Lights.Sources` groups stamps by source Guid
  (the game keeps no other position for a light): light-weighted centre, reach, brightest colour; cached 0.5 s/area.
- **Helpers:** `Layer.Kind` (LayerKind), `Layer.IsInFrontOf(character)` / `Covers` (Wall Vision's measured rule).
- **`works.drawtrace [frames]`:** drawtrace.txt in the game folder; each layer's requests (hidden by, copied into,
  split by) follow its line.
- **Examples:** `examples/Lantern` (game lighting off, per-tile light with Bresenham wall shadows through LayerColor,
  glow through PostProcess) and `examples/Hologram` (a DrawLayer look). drawing.sh runs both with the keyhole and
  checks drawstats and the trace (39 checks). Every hook comment names its step of the frame (WorldDraw.cs).

## Done, moved from TODO.md (Dec 1 2026)

The finished items of TODO.md as they stood on Dec 1 2026, by its sections (TODO.md now lists open work only;
the standing decisions among them are in DECISIONS.md).

### Before releasing the API as 1.0 (Nov 2026 review; decisions for the owner)

- [x] **Design review fixes** (Nov 30, an independent read of the whole API): `ModOptions` / `ModPage` internal;
  duplicates merged (`SwapWeapons` into `SwitchWeapons`, `RemoveFromWorld` into `World.Despawn`, `World.OpenTrade` /
  `IsTrading` into `Trade.Open` / `IsOpen`, `Items.Paths` into `Items.All()`, `GameClock.InTurnBasedCombat` into
  `Combat.InCombat`); `Progression.CanLevelUp` -> `BelowLevelCap`; 54 events moved from `GameEvents` to their areas
  (old names kept as [Obsolete]); the NeedsTheRealGame C# events -> hooks on `Simulation`. Rules for new API:
  API-RULES.md, the `works-api-change` skill, checks in apidoc.py (tools/apidoc/exceptions.txt: what predates them).
- [x] **Release notes** (Nov 29): 0.0.1's for Works and the four mods in tools/release-notes/.
- [x] **Two save-data stores**: `WorksMod.Data` removed (Nov 14); `SaveData` (and CharacterData) is the one store.
- [x] **Overlapping names** (Nov 14): `Interface.Scale` -> `Interface.PixelsPerUnit` (Ui.Scale is the game's size
  tier, a different number). Kept on purpose: `Hud.WhenReady` (runs now if the HUD exists, then on every
  HudCreated: not the same as HudCreated), `Combat.Dying` (cancellable) beside `CharacterDying` /
  `CharacterDied` (to merge: item 8 above). `Character.RemoveFromWorld` merged into `World.Despawn` (Nov 30).
- [x] **Naming consistency** (Nov 14, before any release, so renamed outright): registering is `Add` everywhere
  (Keybinds.Add, Icons.Add, Items.Add / Items.Added, Dialogs.Add / Dialogs.Exists, Quests.Add, StatusEffects.Add,
  which replaces ModStatuses.Define); US spelling as .NET (Color, Center, LeveledUp: Camera.Center,
  UiWorldView.Center, Exit.GameColor, MapMarker.Color, World.AreaExitColor / ZoneExitColor); the acting character in
  event arguments is `Character` (ContainerOpen, ItemTake, ItemUse, ZoneLeave, XpGain, TrapScore; was Opener / Taker
  / User / Who). Not changed: the AI's arguments keep `Npc` (they are all about the NPC), DialogStart.With (the
  other party), "Ability" for base stats and `Abilities` for usable ones (the game's own words for both).
  `ModOptions.Register` is internal (GetConfig replaced it). Nov 30 later: the builder is public again as
  `SettingsPage` (the low-level way; ModConfig is built on it), with a list of pages per mod.
  Dec 1 (before 0.0.1, so outright, no forwarders): `Lights.ModifyLight` -> `Lights.Modify`; `Stores.Restocking` /
  `StoreRestock` -> `Stores.Loading` / `StoreLoad` (it runs at every read of a store file, not at restocks);
  `SpawnSide` -> `Side`; `StockOption.GreyWhen` -> `GrayWhen`, `DialogLine.OptionGreyed` / `DialogPatch.AddOptionGreyed`
  -> `OptionGrayed` / `AddOptionGrayed`, content packs' `greyIf` -> `grayIf`, `WorldDraw.LayerColour` / `ColourHandler`
  -> `LayerColor` / `ColorHandler`, every public `colour` / `centre` parameter -> `color` / `center`, the obsolete
  `LightSource.Centre` / `Colour` removed; `ModAbility.Activated` -> `ModAbility.Used` (the obsolete C# events
  `ModAbility.Used(user, target)` and `ModStatus.OnTick` removed); "Choice" is a pick-one control: `TalkChoice` /
  `TalkLine.Choices` -> `TalkOption` / `TalkLine.Options` (dialog options, as everywhere else), `TargetChoice` ->
  `NpcTarget` (as NpcAction, NpcTurn), `NewGamePage.Choice` takes texts, values and a string fallback like
  `SettingsPage.Choice` (`NewGameOptions.Get(mod, key, string fallback)` reads it); `MainMenu.AddButton(..., after,
  tooltip, availableWhen)` returns a `MenuButton` like `EscapeMenu.AddButton` (`EscapeMenu.MenuButton` is now the
  shared `MenuButton`).
- [x] **Positional events** (the 48 in exceptions.txt [loose-events]): converted to one argument object each (Dec 1
  2026); the [loose-events] section stays empty and nothing is added to it.
- [x] `WorksMod.Load/PostLoad/Unload` stay public (Nov 14): as tModLoader's Mod.Load and SMAPI's Entry; protected
  would change every mod for little (a mod handed another's object could already do worse).

### More save testing (.NET 10)

- [x] **Scripted play on .NET 10 that creates new state** (Nov 29 2026: `tools/smoketest/newstate.sh`): crafting, a
  purchase, a status effect, a bear trap set, a fight, another zone, each saved; all 15 files load in the stock loader,
  no modern names. Still to add: a new game straight through character creation (DevTools -devtools-quickchar accept
  fills it; the clicks from the main menu's New Game aren't scripted yet).
- [x] **config.dat written in game on .NET 10** with a key binding changed (newstate.sh: `works.saveconfig`, the game's own
  writer, as its options' Accept), loaded by the stock game's loader: passes. Not yet: the stock game itself starting
  with it (a stock game copy launched in game).
- [x] **Run check-saves.sh from release.sh** (with --play), so no release can ship without it. It builds its own game
  copies from dist/.
- [x] **Mods' save data** (works.json and per-mod JSON, when built): the stock game must still load saves that have them.

### API behaviour tests (docs/Versioning.md "Behaviour")

- [x] Update checks (Nov 2026): mod.json "updateKeys" (GitHub, Nexus), UpdateChecks=1 in the ini; left to the mod manager
  with --mods-path.

### Housekeeping

- [x] **Commit the Works code**: moved from the UnderRailFixes `works-poc` branch into this repo (github.com/Rhiyo/UnderRailWorks).
- [x] Repo layout: its own repo; the UnderRailFixes mod lives in `mods/UnderRailFixes` here.
- [x] Names: `UnderRailWorks.dll`, `UnderRailWorks.ini`/`.log` (1.x's `UnderrailFix.ini` read on the first start),
  `UnderRailWorks-Patcher`, version 1.0.0 (Works is its own product; the UnderRailFixes mod is 2.0.0, its line's next major
  version); an UnderRailFixes 1.x install is recognised and replaced.

### Finish the move to .NET 10

- [x] build.sh: publishes the launcher, fetches the Windows runtime (SHA-512) and Harmony 2.4.3 (SHA-256).
- [x] The patcher installs and uninstalls the new layout (game -> UnderRail.Game.exe, launcher as underrail.exe,
  dotnet\), over a stock game, an existing install, a game update or a 1.x install; tools/check-release.sh tests all
  of it. (Running the 1.x patcher on a Works install: it reads the launcher as a broken exe and stops.)
- [x] Download size: WPF removed from the bundled runtime (173 -> 119 MB unzipped; tools/trim-runtime.py).
- [x] The launcher gets the game's icon from the player's own exe at install (Windows; LauncherIcon.cs).
- [x] Declarative mod settings: ModConfig (tModLoader's, with our readable ini); UnderRailFixes uses it.
- [x] UI toolkit (first version): Ui.* controls, UiEvents (HUD, main menu, options), GameEvents.Update, Input;
  examples/HelloUI.
- [x] Mods' save data: works.json per save, per-mod JSON, data of a missing mod kept, the Load Game screen's warning
  (mods changed since the save; asks before loading when a missing mod left data), a backup before saving.
- [x] Reload mods without restarting (ModReload.cs: works.reload <mod>, HotReload=1 watches DLLs; collectible
  AssemblyLoadContext from memory). Tested in game: Minimap reloaded (old interface removed, one map), WorksTest
  v1 -> v2 by copying the DLL in while running (no doubled Update handlers), HelloWorks' Harmony patches stay 2 after
  two reloads. Not tested: a mod others reference by assembly (they keep the old one), memory actually freed.

### Opening up the game (one area per slice: patch points, events, names, a real mod, a doc page)

- [x] Drawing (experimental): WorldDraw, Outlines, names; UnderRailFixes uses it.
- [x] Items: the proven overlay made real: JSON recipes, icons, text, adding to stores and loot.
- [x] Characters, stores, dialogs, everything under data: the data overlay (Nov 29 2026, DataOverlay.cs: every game
  method that reads files rewritten at start-up; textures through ContentManager). Smoke test checks items and clashes.
- [x] Maps: zone overlay, patches on every zone load (visited zones come from the save), cross-zone waypoints, what the
  stock game does with a transition to a missing map. (Nov 2026: new zones from a mod folder, Zones.Add; exits into them from any zone, Zones.AddExit; saves made inside a mod zone need the mod. Edge exits too: Zones.AddEdgeExit. Still: a map editor.)

### Mods

- [x] Minimap (`examples/Minimap`): HUD panel, isometric, walls/props/doors/exits, the player and visible characters in
  their Tab colours; ModConfig settings.
- [x] Minimap next: click to open a larger map, remember explored tiles per area, other floors (Z) of the same area, (Nov 2026: click for a large map, marker labels on hover. Then: other floors on the large map; explored tiles are the game's own, saved per area.)
  map markers for quests or containers.

### Content API (Nov 2026: built, see UnderRailWorks.md "The content API")

- [x] World, characters, inventory, placements; variables, quests, text, notifications; dialogs; lifecycle events;
  saves kept stock-loadable (placements never saved, mod quests as variables, SaveGuard).
- [x] Wrap the drawing API in Works types; UnderRailFixes built without the game (pixel-identical).
- [x] Stores (merchant stock), status effects, equipment; skill/ability conditions as named helpers.
- [x] Dialog started/ended events; zone first-visit flag; combat events tested in game.
- [x] New items (the item overlay), new maps.

### More test mods (ranked from research: what popular mods do, what UnderRail players ask for)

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

### API gaps (ranked from the moddable-CRPG research: CDDA, RimWorld, Caves of Qud, ToME, sfall, WeiDU, DOS2 SE)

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

### For modders

- [x] A mod template / SDK: sdk/template + UnderRailWorks.Mod.targets (references, mod.json check, copy into the game, PackMod zip); built and installed in a test (Nov 2026).
- [x] Docs: docs/ModdingGuide.md (rules, a first mod), Cookbook.md (an example per area), FromBepInEx.md, API.md.

### Built 2026-11-05 (see UnderRailWorks.md for each)

AI hooks (target, actions, turns, flight), cancellable events (trade, containers, taking, dialogs, crafting, equipping,
leaving a zone), UI widgets, item kinds/uses/values, decimal/string settings, content-pack items/stores/loot/music/
sounds/recipes, works.reload, docs/API.md, StatBonus for feats and statuses, mod abilities (ability bars), Combat.Damage,
CharacterDying, allies and followers, MoveTo/TeleportTo, mod crafting recipes, key clashes with the game's keys,
startsOff, works.perf. Mods: Bounty Hunter, Beastmaster, Hunger, Ambushes.

### Next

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
### Done parts of items still open then

Done (Nov 13): the API check (since Dec 1: the stable API only, docs/Versioning.md), the load-time check of mods
(ModCheck), [Preview] for parts not ready to freeze (since Dec 1: everything experimental, [Stable] for what's
promised), the implicit public constructors, Cancellable everywhere, owner-less registrations, Func hooks turned into
argument objects, the obvious duplicates made internal. Still to decide:

  - *7. Argument objects for the older events* and *8. Merge overlapping events*: done Dec 1 2026 (CHANGELOG.md,
    Unreleased): every event takes one argument object (exceptions.txt [loose-events] is empty and stays so); death is
    `Combat.Dying(DeathAttempt { Character, Killer })` (now asked for scripts' direct deaths too) + `Combat.Died(Death)`;
    XP is one `ExperienceGained(XpGained { Character, Amount, Reason })`; `LeveledUp(LevelUp { Character, Level })`.
    Not merged: `LevelUpAccepted(LevelUpAccept)` (every Accept on the level-up screen; LeveledUp only when the level
    changed, and for Party.LeveledUp).
- [ ] **Final design review (Nov 30 night), for the owner to decide** (verified against the code; done already: Inventory
  Count/Has/Take accept a path too and Add logs a code; `Character.AttitudeToPlayer` obsolete (= Attitude);
  `LightSource.Centre/Colour` -> `Center/Color`; `Items.ModifyTooltip` -> `EditTooltip`; hook log names qualified):
  - *Death:* `Combat.Dying` (cancellable, no killer), `CharacterDying(Character, killer)`, `CharacterDied`
    read as duplicates. Proposal: `Dying(DeathAttempt { Character, Killer })` + `Died(Death { Character, Killer })`,
    old ones obsolete. Done Dec 1 2026 (outright, as above).
  - *C# events on mods' registration types* break the "Hook, never event" rule and have loose arguments:
    `ModFeat.OnGain/OnLose`, `ModConfig.Changed`; the UI widgets' events too. Proposal: hooks with argument objects
    (`Gained/Lost(FeatChange)`), or an explicit exemption for UI widgets in API-RULES.md. Done Nov 30:
    `ModAbility.Activated(AbilityUse)` and `ModStatus.Ticked(StatusTick)`; Dec 1: `Activated` renamed `Used` and the
    old C# events (`Used(user, target)`, `OnTick`) removed (never released). Dec 1 later: every public C# event is a
    Hook (`ModFeat.Gained/Lost(FeatChange)`, `ModConfig.Changed`, `MainMenuPage.Opened/Closed`, the UI widgets'
    `Closed/Changed/Selected`; since Dec 1 later each with its own argument object, e.g. `SliderChange { Slider, Value }`).
  - *Spelling:* `WorldDraw.LayerColor` / `ColorHandler` and many `colour` parameters (US spelling rule): the
    delegate type can't keep its old name working, so it's a break for drawing mods. Dec 1 later: the delegate is
    gone (`LayerColor` takes `LayerTint { Layer, Color }`), and so are the other custom handler delegates.

### Works, finished after Dec 1 2026

- [x] *A crash very early in the start ended the game silently* (Dec 2 2026): a mod's patch throwing about 30 frames in
  (PatchClash, boom.txt "30"), 2 of 50 runs under Proton ended with exit code 3 and nothing told. Wine's trace
  (WINEDEBUG=+seh,+process) in both: an access violation in libvulkan_radeon.so inside vkDeviceWaitIdle, on the game's
  thread while the exception unwound: the game's Main disposes the game in a finally (DXVK's device teardown), and that
  ran before the launcher's catch (MethodInfo.Invoke caught the exception inside). The driver crash is outside Works;
  the launcher now calls the game's Main directly and tells the player and logs from an exception filter, before the
  game's finally runs. unpatchable.sh covers it (boom.txt "30 kill": the process ends in the game's Dispose).
- [x] *The comment review's bugs (Nov 30), settled Dec 2 2026:* `CharacterCreation.LowerAbility` on a level-up refuses
  at the row's own minimum (the base when the ability tab was built, as the game's minus); `ModStatus.Apply` asks
  `StatusEffects.Applying` before taking the one on off, so a refusal keeps it; `Trade.Dealing` / `Dealt` aren't
  raised when the barter window has no merchant (the game's handler returns); `Zones.Add` of an id again updates the
  world index at once to the entry in effect (OwnedStack's winner; a gone mod's zone taken out). Checked by reading
  the code, no change: `Session.ChooseNewGameRules` reads the Mods tab's values in hj's close handler, which
  c9v.a(bool) calls (amm.z()) before it returns, so before NewGameOptions.Accepted's postfix clears the rows.
  `Hud.GameObstacles`: kept as it is (the owner's call): it counts only the game's parts showing now; counting hidden ones would
  move default positions. kfixes.sh covers the first, second and fourth (wt.kfxp / kflower, kfrefuse, kfzone).
- [x] *The comment-accuracy pass's suspected bugs, fixed Dec 2 2026* (each checked in the code first): `UiPanel.Clear`
  clears the children's Parent; a `UiTextBox` put on a screen after a frame off it is polled again (held weakly
  meanwhile); a reload that fails takes the running mods requiring it along (StopDependents), as at startup;
  `ModLoader.ApplyProfile` switches by each mod's switch; mod slots' own moves at saves and loads raise no
  `Inventory.ItemRemoved`; `ItemMoves.MoveAs` takes `Places`' "slot:<n> <name>"; no NewGameOptions write or `Applied`
  for `Session.ChooseNewGameRules`' screen; `Skills.SetAbilities` / `SetSynergies` per mod (OwnedStack); null mods
  throw ArgumentNullException. Checks in kfixes.sh, slots.sh, fixes.sh, contexts.sh, menus.sh. `WorldMap` marks
  didn't outlive a switch-off (Forget runs then too): no bug. noise.sh made deterministic (throws next to the player).
- [x] *The UnderRailFixes 1.0.9 and 1.0.10 fixes* (Dec 2 2026): nothing to port. `cacda0c` (a7m.aq is static, aw9.b()
  private) was already in GameNames.cs (`ClipField`, plus the lookup check that logs wrong flags) and Options.cs
  (`TabScroll.Close`); `48a1bfe` (the keyhole mask's silhouettes drawn with the world pass's batch, `ByAlpha`) was
  already in mods/WallVision/ShowCovered.cs.
- [x] *Engine fixes on Harmony* (Dec 2 2026): 27 of the Cecil hooks are Harmony patches made at the start
  (src/Runtime/EngineFixHooks.cs, before the mods): zoom (limits, label, wheel, buttons), the Options tab (build,
  Accept, applied), save screenshots, and the interface scale's mouse (7 calls), clip rectangles (11), cursor warp,
  world view sizing and shake, floor clicks, dims, menu backgrounds, loading-screen size. Proof of equivalence: a
  .NET 10 tool applied the transpilers to the new patched game's methods and compared them, instruction by
  instruction (operands by name, branch targets by index, exception blocks), with the Cecil-patched game's: identical
  for all 19 transpiled methods, and all 19 differ without the transpilers (the control). The prefixes/postfixes sit
  where the Cecil calls did (start / every return). Groups are all or nothing (a failure takes its patches off and the
  fix is off: FixSettings.DisplayHooksFailed for scale+zoom). Kept as Cecil (reasons in EngineFixHooks.cs): the
  loader, enu's ctor, and methods of 100 bytes of IL or less the JIT may inline (a Harmony patch then silently doesn't
  run: measured for qw.a, Traps.cs), the generic world batch, Wall Vision's per-layer hooks. Tests: check-release.sh,
  drawing.sh at 3840x2160 UI 200% (39/0), smoke.sh (76/0); the patch inventory matches passthrough-patches.txt.
- [x] *The small-method hooks on Harmony too* (Dec 2 2026): the Cecil hooks kept for fear of the JIT's inlining
  were measured, then moved. A probe mod (Harmony prefixes counting calls of each candidate game method, and of the
  Works function its Cecil hook called) and an EventPipe record of the JIT's inlining decisions over a 6-minute run
  (options and 40 dropdown toggles, a load, a zone change, the keyhole on with 12 + 8 creatures, 800 forced calls of
  the cold ones from game callers): Harmony (MonoMod) sets the runtime's NoInline flag on every method it patches, and
  every later compile, tier 1 and OSR included, refused to inline them ("noinline per IL/cached result"). Counts
  matched: tb.k0 777 + k4 12,606 = Virtual 13,383; bc2.w3 = Begin6 22,129; the generic world batch's b() = Transform
  3,717,910 (Harmony patches the value-type instantiation UrGenericSpriteBatchBase<b04, dyj> fine); a7m.a = Drawn =
  DrawLayer 4,325,980; the tile step = TileExtras 2,096,723; a7m.b(cp9) = a7m.vo = the pass hooks 12,620; aw9.a/b =
  Opened/Closed 20; egd.ToString = Label 20,562. The misses all had one cause: a caller compiled before the method was
  patched. Game code isn't (only Main, at tier 0, runs before FixStartup), but a Harmony patch compiles its replacement
  method fully optimised at once and inlines small methods not yet patched: efw.a(key) missed 12,743 times (once a
  frame, inlined into Works' dka.b replacement), efw.a() and one efw.a(key) into t1.h's, cp9.a(RasterizerState) into
  tb.Draw's, euz.iv's, a7m.vo's, bg1.iv's, by8.a's; and the probe's own A-side counters (Begin5, InScreen,
  ResolutionStore.Default, the outline hooks) were inlined into the probe's B replacements the same way. So
  EngineFixHooks now patches small methods first: groups resolution list, dropdown scrolling, interface scale and zoom
  (its small methods first), world drawing (a7m.a first), Options tab, save screenshots; the mods after. Moved: cnt's
  constructors and GetObjectData, efw.a() / a(key), egd.ToString, aw9.a/b, tb.k0/k4, cp9.a / bc2.w3, the world
  batch's projection, daj.iz, the world drawing points (a7m.a, the tile step, a7m.b(cp9), a7m.vo, eg0's outline
  builder): 19 methods, transpiled IL identical to the Cecil patches' (and all 19 differ without the transpilers).
  New groups: "resolution list" (fails -> FixSettings.ResolutionHooksFailed: ResolutionFix off, so config.dat never
  meets the extra modes), "dropdown scrolling", "world drawing" (WorksMod.Unavailable names it; none of WorldDraw's
  events run). The patched exe keeps only FixStartup.Run, FrameRate.Apply, WindowIcon.Apply and the 64-bit layer.
  The middle way (the patcher setting NoInlining on the game methods) isn't needed: Harmony sets the same flag.
  Re-measure on a runtime update (MonoMod writes the flag at a fixed MethodDesc offset). Tests: check-release.sh (34
  hooks in the 64-bit exe), drawing.sh at 3840x2160 UI 200% (44/0), menus.sh (25/0), passthrough.sh (17/0, with
  the 19 new lines reviewed in passthrough-patches.txt), smoke.sh (76/0), nomods.sh (19/0).
- [x] *Content index zones, content packs' statuses* (Dec 2 2026): `works.content` lists the zones by their map files
  (maps\locale|events|transports\static\*.uz, lower case; the game's own spelling has capitals). Content packs got a
  `statuses` section (StatusEffects.Add underneath: name, icon by game name or picture, maxStacks, bonuses as
  `{ ability | skill | stat, by }`), and the `effect` effect, `status` condition and `statusApplied` filter name a
  pack's own status by its id (resolved when used: "mod:<mod>:<id>" once the mod has it, else the game's code; another
  mod's as "<mod>.<id>", "game:" for the game's). No game status code contains '.', so the '.' rule can't meet one
  (checked in the content index). The equipment veto was there already (Equipment.Equipping, EquipAttempt.Cancel).
- [x] *Debug tools in Works* (Dec 2 2026): the draw-order log was Works' already (works.drawtrace); mods now add their
  own decisions to it (`WorldDraw.Trace`, `WorldDraw.Tracing`: Wall Vision writes each keyhole layer's cut / kept), and
  save pictures with `WorldDraw.SavePicture` (pixels unchanged, `drawdumps\<mod>-<name>.png`; Wall Vision's
  KeyholeDebug=2 dumps go through it). `WorldView.BeginLikeWorld`: the world pass's exact batch states (a7m.vo:
  deferred, alpha blend, point clamp, default depth, a scissor-test rasterizer with default culling), documented in
  docs/Drawing.md ("Drawing exactly like the world pass", "Debugging your drawing"). drawing.sh 42/0 (wt.drawdebug:
  a 16x8 picture saved and read back 10/20/30/255, BeginLikeWorld, a Trace line; Wall Vision's decisions in the trace).
- [x] *Draggable panels* (Dec 2 2026): `Ui.Draggable(element)` -> `UiDraggable` (Handle, Keep, ToFront, Enabled,
  Dragging, Moved(PanelMove), TitleBar(h)), built on UiDrag; a press goes to it only when nothing in front takes the
  mouse there by the game's own test (euz.iz, so Works' pass-through overlays don't block it). A mod's UiWindow, which
  Works already dragged by its title bar, hands its drag to the UiDraggable when it has one (its place still saved in
  the mod's settings). Movable Windows uses it (its own drag code gone; right-click restore and StaysOpen stay in the
  mod). ui.sh (new): a window dragged with the real mouse (inp.sh), Moved 200,150 -> 350,230, a body press doesn't
  move it, the place remembered: 8/0.
- [x] *Wall Vision's fills/outlines mask measured and fixed* (Dec 2 2026): with KeyholeDebug=1 Wall Vision now draws
  the mask's silhouettes a second time with the world pass's batch (WorldView.BeginLikeWorld) and compares the two
  pixel by pixel. With the plain batch (as it was): 128 of 1,827 covered pixels differed, along the edges (vertical
  edges a column apart in places), and no whole-pixel shift from -3 to 3 did better: not an offset, the batches round
  edges differently. Both the mask and the fill's own body silhouette now use the world pass's batch: 0 differ
  (drawing.sh checks it, 43/0). Outlines are still drawn the way the game's shader pass draws them.

- [x] *The comment pass's four minor API items* (Dec 2 2026): `Crafting.AddRecipe` takes only the game's eight
  category names (BlueprintCategory.All is the crafting window's "show all" filter, eed.cs: no blueprint has it, and
  Enum.TryParse also took "3" and "99"); `Session.EndGame` returns false with no player (the ps service is dka's,
  registered from its constructor to d6f.are); `Quests.State` takes the id as defined (Canonical) and compares
  exactly, as ek2.atb/atc/atd do; `WorldPicture.Offset` (internal, never set) became From/Scale, read in
  PostProcess.Start while the save screenshot's picture is bound, so ToPixels gives its pixels (Lantern's glows were
  at the screen's positions in a 4K quicksave's 1080p picture). Checks: dialogcraft.sh 16/0 (All, 3, 99 refused),
  loader.sh 43/0 (wt.questcase: started by the upper-case id, State Active by any case, one journal entry, failed by
  it; wt.endgame on the main menu false), drawing.sh at 3840x2160 UI 200% 45/0 (wt.ppmap: the player at 0.500,0.467
  of the screen's 3840x2160 picture and of the F5 quicksave's 1920x1080 one; SaveGames.SaveNow takes no screenshot,
  only the game's save workflow does, eet -> tb.lc).
- [x] *The three "the JIT inlines it" notes re-measured* (Dec 2 2026): a probe build counted, in one run (windows
  opened in turn, two flares thrown, lu-b22u's traps), the calls of each small method with a Harmony patch applied
  before its callers': qw.a(efk) postfix 101 = 99 trap scans (amc.a(List<ak1>)) + 2 character sheets (dm1.b); the 12
  per-window close one-liners dka.ad/al5/am9/alt/al7/aly/anb/al0/x/al9/alw/al2: 140 calls inside 6 dka.c() and 11
  dka.d(), exactly 5 and 10 each; ix.g9 from ekm.fr: 2 of 2 flares. All seen: the misses in Nov were the order of
  patches (hooks.md, "Small methods and the JIT"). Traps.cs now patches qw.a directly (a postfix, first in
  TrapHooks.Install; the two call-site transpilers and the reflection call of the original are gone). Hud.cs keeps
  its state swap on dka.c/d (hooks on the one-liners would still need c/d patched, since Hud.Close and the HUD buttons
  call the same methods) and Activities.cs its call-site rewrite of ekm.fr (it has the ekm, the thrower's use, at
  hand); both notes now say so with the counts. Tests: actors.sh 24/0, passthrough.sh 17/0 (qw.a's postfix
  reviewed), the probe run (not committed).
