# Changelog

What changed in UnderRailWorks for mod authors and players, release by release, in the style of
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions are explained in
[docs/Versioning.md](docs/Versioning.md). Each release lists what was **added**, **changed**, **removed** and
**promoted to stable**. Read this instead of diffing the API reference. A mod built for an earlier release that uses
something since renamed or removed is refused by Works, which names what it needs, so it can't crash the game.

The section for the next release is "Unreleased". `release.sh` refuses a release that has no section of its own here:
rename "Unreleased (X.Y.Z)" to "X.Y.Z - <date>" when releasing it. Dev builds (`0.0.2-dev.14`) have no section; they
are on the way to the next release, so read "Unreleased" for what they contain.

## Unreleased

### Added

- `Mods.Current`: the id of the mod whose code is running (its handler, command, button click).
- `World.LocalPlayer`: this machine's player character, also while a party member acts (`Party.As`), when
  `World.Player` is that member.
- `Keybinds.All` (every running mod's keys) and `Keybind.Press()`: does what the key going down does, from code (an
  on-screen button, a controller mapping): the mod's `GameEvents.Update` handlers run once with `Pressed` true.
- `Ui.Click(button)`: runs a `Ui.Button`'s click as the player's click does.
- `Character.StopWalk()`: calls off a `Character.WalkTo` under way.
- `Simulation.Refused` (`MirrorRefusal`: what, and for which mod): a copy of another game refused a world change.
  `Simulation.IsApplying`: inside `Simulation.Apply`.
- `Character.SetOutlineColor(mod, color)` and `Character.OwnOutlineColor`: an outline colour of its own for any
  character (was `Party.SetColor` / `Party.ColorOf`).

### Changed

- `Progression.LeveledUp` also runs when `Character.GainLevel` takes a level or `Character.ReplaceSheet` brings a
  higher one, for any character with a player sheet (a party member as `World.Player` meanwhile, as `XpGained`); for
  the player, the level-up screen's Accept doesn't tell of a level `GainLevel` already told.

- The conversation window's members moved from `TalkAs` to `Dialogs`: `TalkAs.AnswerText` -> `Dialogs.AnswerText`,
  `RefreshAnswers` -> `Dialogs.RefreshAnswers`, `CloseShown` -> `Dialogs.CloseShown`, `IsShown` -> `Dialogs.IsShown`;
  `TalkAs.Colored` -> `Text.Colored`.
- A fight no longer stays on while an enemy has noticed a `Party.Add` member (not the player) unless a mod turns on the
  new rule `PartyRule.FightsCountMembers` (`Party.FightsCountMembers`); it was always on for every party.
- `Simulation.PlayerOrdering` tells of the player ending their turn (`PlayerOrderKind.EndTurn`: button, key, the
  game's automatic end) in every game, not only in a copy of another: a handler may cancel it. `Character.EndTurn`
  from code raises no order.
- A copy of another game (`Simulation.IsMirror`) no longer refuses fights starting and ending and turns ending by
  itself (Co-op does it for its joiners). `Combat.Round` can be set.
- The Escape menu's mod rows (`EscapeMenu.AddModAction`, `EscapeMenu.AddButton`) have no tooltip, like the game's own
  rows there: the `tooltip` argument and `EscapeMenu.ModAction.Tooltip` / `MenuButton.Tooltip` stay but show nothing
  there (`MainMenu.AddButton`'s tooltip still shows).
- `Character.TeleportTo` also ends a `Character.WalkTo` under way (the walk was ordered again from the new place).

- `Dialogs.StartOwn` also opens a `Dialogs.Override` conversation for a character with no dialog of its own (one a
  mod placed); it returned false there.
- `ObjectLock.SetLocked` in a copy of another game (`Simulation.IsMirror`) sets the lock's state only: the map's
  actions for "the lock's state changed" no longer run there (they ran in the real game).
- `Dialogs.Start` with an object as the other side (a computer, a machine: `World.ByEntityId`): its lines show under
  the object's name without a portrait, as the game's terminals do. They showed as the player's.

### Removed

Multiplayer plumbing that only Co-op used moved into Co-op (it overrides Works' members itself where it needs to);
other mods keep working in co-op as before:

- `Simulation.KeyNeedsTheRealGame`, `Simulation.ButtonNeedsTheRealGame` (and `KeyPress`, `ButtonPress`),
  `Keybinds.Replay`, `Ui.PressButton`.
- `PlayerScreens`, `IPlayerScreens`, `RemotePopup`, `PopupKind`: `Ui.Ask`, `AskNumber`, `Confirm`, `Choose`,
  `Notify.Log` and `Ui.Window` no longer route to another player's screen themselves (Co-op still does it for its
  joiners), and `Ui.Window` is no longer null for a player on another machine.
- `Party.NeedTogether`, `Party.DontNeedTogether`, `PartyNeed`: a mod that wants the group together builds the rule on
  `Zones.Leaving` / `Dialogs.Starting` and `Party.Missing` (Co-op's travel rule does).
- `FeedLine.Encode` / `FeedLine.Decode` (a feed line as network text; Co-op has its own) and `Party.RaiseLevelUp`
  (Works raises `Progression.LeveledUp` itself now: above).
- `Simulation.ShowCombat` (another game's fight shown in a copy's HUD); `Combat.View()` stays.
- `PartyRule.ReactionsCountMembers`, `FactionArmorCountsAnyMember` and `Safeguards` (with the `Party` properties of
  those names; their enum numbers 1, 2, 4 are retired), and the test commands `works.reactions` /
  `works.armorcheck` (Co-op's `coop.reactions` / `coop.armorcheck`).
- `Party.SetColor`, `Party.ColorOf`: `Character.SetOutlineColor` / `OwnOutlineColor`.
- `TalkAs` (`Talk`, `Choose`, `Close`, `IsOpen`: a conversation held by another character, followed from elsewhere;
  nothing used it).

### Fixed

- `Character.ExportTo` of the player during a zone change (its body out of any area for a moment) failed with "Failed
  to retrieve method element name ... dvx": it took the body's player flag, off then, to mean "not the player" and
  left the HUD's handlers on the sheet. It goes by the game's player sheet now.
- In a copy of another game (`Simulation.IsMirror`) the trigger tiles' bookkeeping runs (who stands on a trigger's
  tiles; the triggers themselves stay refused): the game logged "Trigger proxy ... was notified of an entity exiting
  ... not being tracked" whenever a character walked off one there (and a character made and moved in one frame
  there no longer logs it).
- `Ui.IsShown` (and so `Ui.IsHot`, tooltips and `Ui.Custom` clicks) is false for an element in a window the game has
  closed itself (the Escape menu, a game window): the game takes the window off its screen but leaves its parent set,
  so it counted as shown, and a tooltip came up where the closed window had been.
- `Party.Safeguards` spares a party member a script kills (the lift rides that clear their platform) before
  `Combat.Dying` is asked: a Dying handler that cancelled the death (Co-op's downed rule) ran first and the spare
  never happened.
- A mine laid by a character built from a .char file (`World.SpawnFromCharacterFile`, a co-op joiner's) is that
  character's when it goes off: the game took any player sheet's mine for the player's (its damage, who it provokes,
  the combat log's "<player>'s frag mine").
- The game reads its compressed data (item, character and map files, saves, config.dat) as on .NET Framework again:
  up to the end of the gzip data, ignoring the bytes the game's buffers hold after it. On .NET 10 those bytes were read
  as more gzip data when they happened to start like it, and a file failed to load ("Failed to load library item
  definition for item 'components\weapons\xpbl\spearshaft'... unsupported compression method", with Expedition; #8).

## 0.0.1 - 2026-12-09

The first release. **The whole API is experimental** (docs/Versioning.md): any type or member may be renamed, changed
or removed in a later release, and each such change is listed here. Nothing is marked stable yet.

### Added

- **The game on 64-bit .NET 10 and FNA**, started by three start files beside the game's own, unchanged
  `underrail.exe`. Built for Windows and Linux / Proton (Steam and GOG); tested under Proton on Linux and with
  Microsoft's .NET inside Wine, not yet on real Windows, GOG or a Steam Deck. Saves stay loadable by the unmodded game.
- **Engine fixes**: any resolution, zoom that looks the same on every screen, interface scale and insets, frame rate,
  DPI awareness, and the window icon under Wayland. Each can be switched off in Options -> Works.
- **The mod loader**: mods are folders in `Mods` with a `mod.json` (id, version, `"works"` (the lowest Works they
  need), dependencies, load order, expansions, update keys), a .NET DLL and/or JSON content. There is a Mods screen on
  the main menu, mods switch on and off live, profiles are supported, and mod managers can use `--mods-path` and
  `--works-root`. Each mod is checked against what it uses before it loads (its DLLs and those in its `lib/`; one
  that can't be checked keeps the mod from loading). A preloader patcher whose mod needs a newer Works doesn't run. Mods'
  versions compare as SemVer: `1.2.0-beta` is lower than `1.2.0` (in `requires`, `incompatible` and the update check).
- **Mods made for the stock game run unchanged**: BepInEx 6 plugins (from `BepInEx\plugins` or a folder in `Mods`)
  on a built-in BepInEx stand-in (adapted from BepInEx, LGPL-2.1), and launcher mods built like the Cheat Menu's
  (docs/BepInEx.md; one in the game folder starts switched off).
- **The API** (namespace `UnderRailWorks`) has readable names for the game's code: events and hooks, characters,
  stats and feats, combat and AI, stealth, items and crafting, containers and trade, quests, dialogs and world
  objects, zones and the world map, the interface (windows, HUD, menus, settings pages, keybinds), drawing in the
  world, assets and sounds, content packs and data overlays, mod data in saves, the console, multiplayer plumbing, and
  stable names for the game's code (GameCode). Harmony 2.4.3 is bundled for what the API doesn't cover yet.
- **The mod SDK** (`sdk/`): a template that builds, deploys and packs a mod. Its project imports the build rules from
  the installed Works (`UnderRailWorks\sdk\UnderRailWorks.Mod.targets`), so a mod's repository holds no copy of them.
- `World.ObjectUsed`: an object in the world was used (doors, containers, switches, anything usable), with who
  used it and its kind (`ObjectUse`: `Character`, `Object`, `Kind`, `Door`, `Container`).
- `Inventory.ItemRemoved` (an item left a bag whole) and `Inventory.StackChanged` (a stack's count changed: `Before`,
  `After`), beside `Inventory.ItemAdded`.
- `Characters.Spawned`: a character came into the world, with its zone (`CharacterSpawn.WithZone`) or added while
  it ran (the game's spawns and scripts, `World.Spawn` / `Place`).
- `LoadGameScreen.Created`, `SaveGameScreen.Created` and `CreditsScreen.Created`: the game's Load Game, Save Game
  and Credits screens were just built (their root control; for Load Game also whether it opened in a game).
- Ways to take back a callback registration: `Items.RemoveTooltipEdit`, `Music.RemoveOverride`,
  `Lights.RemoveGameLighting`, `Loot.Remove`, `Outlines.RemoveRequest`, `Outlines.RemovePickThrough` (each also goes
  when its mod is reloaded or switched off).
- Content packs: a `statuses` section (status effects of the mod's own: name, icon, bonuses to abilities, skills and
  stats, stacks), named by their id in the `effect` effect, the `status` condition and the `statusApplied` trigger.
  `UnderRailWorks-content.txt` (`works.content`) lists the game's zones too.
- Drawing: `WorldView.BeginLikeWorld` (the world pass's own batch states, for drawing that must cover exactly the
  game's pixels), and for debugging `WorldDraw.Trace` / `WorldDraw.Tracing` (a mod's lines in `works.drawtrace`'s
  drawtrace.txt) and `WorldDraw.SavePicture` (a picture's pixels, unchanged, as a PNG in `drawdumps\`).
- The Load Game screen marks a save made inside a zone a mod added (`Zones.Add`, a mod's world map or map files): while
  that mod isn't running, a red line "Made in <mod>'s zone <zone>", and Load asks first (without the mod the game
  can't load such a save; the save stays as it is). The save's `UnderRailWorks.json` records the zone and its mod
  (`"zone"`).
- mod.json `"entry"` methods may take a `WorksMod`: the mod's handle (`Info`, `Log`, `Settings`, and what it registers
  owned by the mod), so a plain Harmony mod can use Works' API that takes a mod (`EscapeMenu.AddModAction`, settings,
  keybinds) with no class of its own.
- `Ui.Draggable` (`UiDraggable`, `PanelMove`): an element the player drags by its title bar or a handle, kept reachable
  and brought to the front; the intent-level way beside `UiDrag`. Movable Windows uses it.
- **Mod logos:** the Mods screen shows the selected mod's logo on its card, beside its name and author: `icon.png` in
  the mod's folder (a 256x256 PNG, Thunderstore's package icon too), or the PNG mod.json's new `"icon"` key names.
  A mod without one, or with one that can't be loaded (not a PNG, over 4 MB or 2048 px, broken), shows the
  UnderRailWorks logo (`UnderRailWorks\logo.png`), with one warning in the log. `ModInfo.Icon` follows mod.json
  `"icon"` too. The SDK template's README and [Your first mod](docs/FirstMod.md) say to add one;
  `tools/thunderstore/package.sh` uses it as the mod's package icon.
  The mod list on the left shows them too: each row is two lines, the logo, then the number and name, with the version
  right-aligned under the name (the "(off)" and "(not loaded)" notes on the second line, left).
- **Named scripts** (`Scripts`, `ScriptCall`): `Scripts.Add(mod, name, call => ...)` puts a mod's script into the
  game's own table of scripts by name, so the game's data (script jobs in dialogs, triggers and usable objects, item
  uses, status effects' jobs, the console's `pexecjoblet`) runs the mod's code by name: a campaign's or a mod's data
  calls into its code. Names are global and used as written: start yours with your mod's id. Two mods (or a mod and
  the game) using one name: the later in the load order is used, logged. `Scripts.Exists`, `AddedBy`, `Names`, `Run`.
  From klowd92's pull request (the UnderRail campaign editor).
- `Character.GameObject`: low-level, the game's own object behind a `Character`, for mods that work below the API.
  From klowd92's pull request.
- **Quests named without the mod id in game data**: a campaign's own dialogs, triggers and usable objects (data overlay
  files) that start, complete or fail a quest by a plain name (`find_crate`) act on the mod quest of that short id
  (`mycampaign.find_crate`), in any case. The full name stays the recommended one. A plain name that is a game quest's
  is the game's quest (a pack or code quest with such an id gets a warning on its mod's card); two mods with one short
  id: the later in the load order is used, the clash logged.
- `Highlight`: the game's highlighting (what holding Highlight, Tab by default, shows: creature outlines and
  interactive objects highlighted) is decided by Works. `Highlight.Request(mod, wanted)` / `RemoveRequest` turn it on
  without the key while `wanted` says yes (the key still works as stock); `Highlight.IsOn` says whether it is on.
  The example HighlightToggle makes the Highlight key a toggle with it.
- **XNA 4.0's assemblies by name**, for mods made for the stock game: `Microsoft.Xna.Framework`, `.Game`, `.Graphics`,
  `.Input.Touch`, `.Storage`, `.Video` and `.Xact` are loaded (`UnderRailWorks\xna\`), with XNA 4.0's identity
  (4.0.0.0, token 842cf8be1de50553), so a mod that finds XNA by assembly name (searching
  `AppDomain.GetAssemblies()` for `Microsoft.Xna.Framework.Game`, or `Type.GetType` with XNA's full assembly name)
  finds it. They hold no code: each forwards its types to FNA, so every lookup ends at the types the game runs on.
  VaultVox's Ctrl+hover works unchanged.
- `Items.CodeOf(mod, id)` and `Items.PathOf(mod, id)`: the code and path `Items.Add` gives a mod's item, without the
  game's data (in `Load`, before or after `Items.Add`), so no mod builds `"works." + id` by hand.
- `WorksApi.Version` (this Works' version, e.g. `0.0.2` or `0.0.2-dev.14+g638ab07`) and `WorksApi.IsDevBuild`.
  `FixVersion` (left from UnderRailFixes, in the global namespace) is internal now; `FixStartup` stays public and
  global because the patched game calls it by that name, and is documented as not part of the API.
- `Condition.Flag(mod, name)`, `Condition.AtLeast(mod, name, value)`, `Outcome.SetFlag(mod, name)`, `SetInt(mod,
  ...)`, `AddInt(mod, ...)`: a mod's own variables, named `"<mod id>.<name>"` as content packs name them, so two mods'
  `"met"` don't meet each other's or the game's. The forms taking a full name stay (low-level; their comments say the
  game's variables share that namespace).
- **Arguments for mods' own hooks:** `HookValue<T>` (a `Key` and a settable `Value`) and `CancellableHookValue<T>`
  (the same with a veto), for the hooks an API mod makes (`new Hook<Action<HookValue<T>>>(this, "MyLib.Something")`):
  they keep to the hook rules (one argument object, no returned value to change something) and, being Works' types,
  let dependents describe the hook in an interface of their own without referencing the API mod's DLL. `Cancellable`'s
  constructor is protected, so a mod can derive argument classes with a veto of its own; the new
  `Cancellable.CancelledBy` names the mod whose handler cancelled first (the console's "cancelled by" log line and
  `Crafting.CraftAs`'s refusal name it). The GameText example and the modding guide use them.
- `AbilityNames`, `SkillNames` and `DamageTypes`: the game's base ability, skill and damage type names as constants
  (`SkillNames.HeavyGuns` is `"Heavy Guns"`), for the members that take them as strings (`Character.Ability` /
  `Skill`, `StatBonus`, `Skills.SetAbilities`, `Combat.Damage`...), so a misspelt name doesn't compile instead of
  reading 0. The string parameters stay (mods' own abilities and skills are named by their ids).

### Changed

- **Works forgets a mod whose folder is gone:** at the next start, a mod that has no folder with its `mod.json` under
  the Mods folder in use (also a mod manager's `--mods-path`) loses its place in `mods.ini`'s `@order` and its
  `<id>=1/0` line, and the log says `mods: forgot <id> (its folder is gone)`. Put back, it is a new mod: it goes where
  its `requires` / `sortAfter` / `sortBefore` put it, then after the mods the player ordered, with the default on/off.
  A mod that is there but switched off (on the Mods screen or by a mod manager) keeps its place and setting. Profiles,
  the mod's settings file and its data in saves are left alone.
- **Installing is only copying files; no patcher program.** The patching that builds the game Works runs is
  `UnderRailWorks\UnderRailWorks.Patching.dll`, a library the launcher loads at each start (it rebuilds the patched
  game when the game or Works changed, as before). Uninstalling is deleting the three start files and the
  `UnderRailWorks` folder.
- `WorksSettings.Get` reads `UnderRailWorks.ini` only (no fallback to UnderRailFixes' `UnderrailFix.ini`).
- An `underrail.exe` that UnderRailFixes still patches isn't patched: Works says, at each start, to uninstall
  UnderRailFixes with its own patcher or verify the game files, and starts the game as it is installed.
- `HookOrder`'s numbers are 1000 apart (`First = 0`, `Early = 1000`, `Normal = 2000`, `Late = 3000`, `Last = 4000`;
  were 0 to 4): they are the sort key and mods compile them in, so a level between two can be added later without
  moving these.
- The type `Lock` is now `ObjectLock` (.NET 9 and later have `System.Threading.Lock`: a file importing both namespaces
  could not name it). The `Lock` properties (`Container.Lock`, `Door.Lock`, `WorldObject.Lock`, `LockAttempt.Lock`,
  `LockResult.Lock`) keep their names.
- `GameEvents.GameOver` is now `GameEvents.GameEnding`: it runs before the game ends and can cancel it, so it is named
  like the other before-events (`-ing`).
- After-events no longer hand out an argument whose `Cancel()` or setters do nothing: `Combat.Reloaded` gets
  `ReloadDone` (`Combat.Reloading` gets `ReloadAttempt`, was `Reload`), `StatusEffects.Applied` / `Removed` get a
  read-only `StatusChange` (`StatusEffects.Applying` gets `StatusApply`), `Items.Used` gets `ItemUsed`, `Trade.Dealt`
  gets `TradeDealt`, and `Stealing.ModifySuspicion` gets `TheftSuspicion` (so `Theft`, for `Stolen` and `Caught`, has
  no settable `Suspicion`). Handlers written as lambdas compile unchanged. The build now refuses a hook not named
  `-ing` or `Modify...` whose argument is a `Cancellable`.
- `Traps.Disarmed` is now `Traps.DisarmAttempted` (it runs for failed and set-off attempts too, as `Locks.Attempted`
  does) and `Traps.Detected` is `Traps.Spotted` (its argument was already `TrapSpotted`). `TrapDisarm` and
  `TrapDisarmResult` have the `Trap` itself, as `TrapSpotted` has.
- `[Tooltip]` on a `ModConfig` field is now also its row's hover text in Options -> Works (it was only a comment in
  the settings file), through the new `SettingsPage.Tooltip(key, text)` (hover text on any row of a settings page).
  `[ReloadRequired]` is now `[RestartRequired]`: it means a restart of the game, not a reload of the mod.
- `NewGameOptions.AddSlider` takes its numbers in the order every other slider does: `(mod, key, label, min, max,
  step, fallback, percent)` (was value first); `AddChoice`'s `value` is named `fallback`. `SettingsPage.When`'s
  conditions are optional (`When(key, shown: ...)`), and `SettingsPage.Choice` throws `ArgumentException` when values
  isn't one per text, as `NewGamePage.Choice` does (it threw an index error or dropped values).
- `Character.Feats`, `CharacterCreation.Feats` and `CharacterCreation.FeatsAvailable` return feat keys (as
  `Feats.Give`, `HasFeat` and `TakeFeat` take them), not display names, so what a mod stores works in any language and
  goes straight back into `Feats.Give`. New `Feats.NameOf(key)`: the shown name.
- A `Character` without stats (a placed object, `HasStats` false) reads as neutral values (`Level`, `Health`,
  `Skill(...)` 0; `IsInCombat`, `HasFeat` false; `Faction` null; lists empty) instead of throwing
  `InvalidOperationException`; changing one still throws. `Character.Ability/Skill/BaseAbility/BaseSkill` with a name
  the game doesn't know still read 0, and now write one warning per name to the log. `StatusEffects.Apply` and
  `ModStatus.Apply` return the new `ApplyResult.NotACharacter` for such a target (was `UnknownCode`).
- `CustomStats.AddBaseAbility` / `AddSkill` check their id as every other content id (letters, digits, `_`, `-`),
  throw `ArgumentNullException` without a mod, give the mod part of `Id` in lower case (as status codes and feat keys;
  saved values keep their key), and return the one added before for the same id instead of adding a second.
  `CustomStats.SkillsAdded` is now `CustomStats.Skills`, beside `Abilities`.
- `SaveData.Of(string modId)` is read-only (new `SaveData.IsReadOnly`; `Set`, `Remove` and `Clear` throw
  `InvalidOperationException`): only a mod writes its own section. `SaveData.Get<T>` converts stored lists and
  dictionaries element by element (`Get<List<string>>`, `Get<int[]>`, `Get<Dictionary<string, int>>`), which before a
  save was the passed object and after a load always the fallback.
- Game-wide switches belong to the mods that set them, and go when such a mod is switched off or reloaded:
  `Party.SetRule(mod, PartyRule, on)` (new enum `PartyRule`; the five rule properties are read-only, a rule is on
  while any mod has it on), `Simulation.SetMirror(mod, on)` / `SetFrozen(mod, on)` (`IsMirror` and `Frozen` read-only,
  also off on the main menu), `Session.SetCreationImport(mod, allowed)` (`CreationImport` was a writable field),
  `PlayerScreens.SetProvider(mod, screens)` (`Provider` read-only). `SaveGames.UseLocation` remembers its mod: the
  game's own save location comes back when that mod goes. A mod that stopped (switched off live, or failed) left the
  game unable to save, frozen, or saving to its folder.
  `Party.SetColor` records its mod the same way (another mod's colour for a character is replaced, logged; a mod's
  colours go with it; `ArgumentNullException` without a mod), and `Expansions.SwitchOff(mod, ids)` / `AllOn(mod)` take
  the mod: when it goes, every installed expansion is on again (on the main menu at once, else when the game is back
  there), so a stopped co-op mod can't leave an expansion switched off.
- `ModSettings.Set` writes a change of case (`"Fast"` to `"fast"`; it was dropped as no change), and the new
  `ModSettings.Remove(key)` takes a key out of the settings and the file. `ModSettings.Mod` and `Path` are read-only
  properties (were fields). Where the player left a mod's `Ui.Window` is kept in the mod's settings file as Works' own
  line `@window.<id>` (it was the key `window.<id>`, among the mod's keys, where a mod's own key of that name could
  meet it); a place a dev build saved under the old key is still read, and moved to the new line when the window is next moved.
- `Keybind.ModId` / `KeyId` are now `Keybind.Mod` / `Id`, as on every other mod-made thing. `Keybinds.Add` checks its
  id (letters, digits, `_`, `-`, with `.` between parts; it becomes a key in the settings file) and compares mod and
  id in any case. A switched-off or reloaded mod's actions leave Options -> Controls and stop acting and blocking
  other mods' default keys; adding them again brings them back with the player's key.
- `Item.GetValue` / `SetValue` take the mod: `SetValue(mod, key, value)` stores under `"<mod id>.<key>"`, so mods'
  keys never meet each other's or the game's own (`"Power"`, `"Ticks"`...). The raw bag is `Item.GetGameValue` /
  `SetGameValue` (exact keys, the game's included).
- Works' store shipments (`Stores.AddRestock` / `AddOnce`) are named from the lower-cased mod id and item path (`/`
  read as `\`), so a mod changing how it writes either doesn't get a "once" item delivered again in every save.
  Dev-build saves deliver a mixed-case mod's once-items one more time.
- `Loot.Add` / `Loot.Remove` take `Func<LootRoll, bool>` (and `Func<LootRoll, double>` for a worked-out chance)
  instead of `(character, container)` pairs, and `Items.EditTooltip` / `RemoveTooltipEdit` an `Action<ItemTooltip>`
  (`Tooltip` is renamed `ItemTooltip`, with the `Item`): one argument object that can grow, as hook handlers have.
  `Loot.Add` throws `ArgumentNullException` without a `where`.
- `World.Place(mod, placement)` takes the mod (it used whatever mod Works thought was running) and returns whether it
  was placed. A mod's placements go when it is switched off, reloaded (its `Load` places them again) or fails to load
  (they stayed until a restart, with the old code's `OnUse`). An `Id` another mod placed is refused with an error on
  the card naming both (it silently replaced the other's).
- `Hud.AddPart(mod, id, name, ...)` and `HudText.Add(mod, id, name, ...)` take a lasting id besides the shown name, as
  `Ui.Window` does: layout mods save the player's place under the id (`HudModPart.Id`; `Key` is `<mod>/<id>`), so a
  renamed or translated label keeps it. The id is checked (letters, digits, `_`, `-`). HUD Layout takes over places
  saved under the old `<mod>/<name>` keys.
- `Commands.Add` hands its command a `CommandRun` (the words after the name as a read-only list: `run[0]`,
  `run.Count`, `string.Join(" ", run)`; and `Name`, `Line`) instead of a `string[]`, so it can grow; handlers using
  `args.Length` read `args.Count`. A name another mod has is refused (an error on the card naming both; the first
  stays) instead of silently replacing it, as are `works` and `works.*` names and names with spaces; `Add` returns
  whether it was added. New `Commands.Remove(mod, name)`.
- `Music.Override` / `RemoveOverride` (a `Func<string>` chooser, first answer from the lowest in load order) are
  replaced by the hook `Music.Choosing` (`SongChoice`: `GameChoice`, settable `Song`): handlers see what the game
  plays, run in load order and the last mod has the final say, as everywhere else.
- `Crafting.All` returns a copy (it handed out Works' own cached list: one mod's `Clear()` emptied `Crafting.Known`
  for all).
- `Dialogs.Override(mod, npc, name)` takes the mod: overrides are kept per mod (the later in the load order wins, the
  other's comes back when it goes), go when the mod is switched off or reloaded, and a null npc does nothing (it
  threw).
- `Markers.Add(mod, id, zone, area, x, y, label, color)` takes the area after the zone, as `Triggers.Add` and
  `Zones.AddExit` do (it was last, after the colour); `null` is still any area of the zone.
- `Exits.Disable(mod, zone, area, x, y)`, `Enable(zone, area, x, y)` and `IsEnabled(zone, area, x, y)` take the
  area (`null`: that tile in every area of the zone): a zone's areas (a building's floors) each have their own tiles,
  and switching off a ground-floor exit closed the basement's exit on the same tile too. The walk to an exit and
  `Character.TakeExitAt` check the walker's area. `Disable` throws `ArgumentNullException` without a mod.
- `Inventory.Put(item, merge = true)` and `Container.Put(item, who, merge = true)` return the `Item` that holds what
  was put (`Inventory.Put` returned nothing, `Container.Put` a bool; null now means refused). A stackable item (ammo,
  medicine, components) joins the stacks there and the game keeps copies, so the `Item` passed in is in no bag
  afterwards: use the one returned. `merge: false` puts the item itself in, whole. `ModSlot.Take` returns the bag's
  item that holds it (for a stackable item it returned one that was in no bag).
- **Mods' dialogs, songs and sounds are named after the mod**: `Dialogs.Add`, `Music.Add` and `Sound.Add` (and a
  content pack's `dialogs` and `music` `"add"`) store them as `<mod id>/<name>`, the mod id lower-cased (a song's whole
  id lower-cased, as songs are), and return that name: use it with `Dialogs.Start`, `Dialogs.Override`,
  `Placement.Dialog`, `Music.Choosing`'s `Song`, `Sound.Play` / `Start` / `Remap`. The name given is checked like
  other content ids (letters, digits, `_`, `-`; no `/`). A mod's name never replaces a game dialog, song or sound or
  another mod's any more (it did when the names were equal); `Dialogs.Override` / `Dialogs.Starting`,
  `Music.Replace` and `Sound.Replace` are the ways to do that. Where the game's data names one by its plain name (a
  campaign's dialogs, scripts and maps through the data overlay), the plain name still finds the mod's while it isn't
  one of the game's; two mods with one plain name: the later in the load order (logged). Packs name their own
  dialogs by the plain name (a placement's `dialog`, the `dialogEnded` filter), another mod's by its full name, the
  game's by its path (or `game:<path>`). `Dialogs.Exists` takes the full name; new `Dialogs.Resolve(name)` says which
  conversation a name opens. `Sound.Add` is no longer the same call as `Sound.Replace`.

### Removed

- `UnderRailWorks\UnderRailWorks-Patcher.exe` (install, `--uninstall`, `--remove-mods`) and the Linux patcher
  (`underrailworks-patcher` and `linux\`, about 18 MB): delete them from an earlier dev build's folder.
- Keeping another mod's `underrail.exe.config` aside as `underrail.exe.config.<mod>.backup` (only the patcher did).
- `Character.Key` (its template id, else its shown name: names repeat and are translated, so it was no key to keep in
  a save): use `Character.EntityId` for this very character (kept in saves), `Character.Id` for its template.
  MerchantLedger and VendorDirectory keep their records by `EntityId` now.

### Fixed

- **The Direct3D 11 driver is asked for through SDL too**, not only through the `FNA3D_FORCE_DRIVER` environment
  variable, which SDL ignores when it copied the environment before Works set it; a variable the player set still wins. FNA's own
  log lines are now in `UnderRailWorks.log` (`fna: `), among them `fna: FNA3D Driver: D3D11`, and the first frame logs
  the driver used (`graphics: FNA3D driver ...`, a warning when it isn't the one asked for): thin lines or flickering
  tiles in the world come from FNA's other drivers (docs/Troubleshooting.md).
- **Thin lines along floor tiles, railings and props** (on some graphics cards and drivers, OpenGL among them): the
  game's world drawing kept Direct3D 9's half-pixel offset, which put every sprite's top and left edge on a pixel
  centre under FNA's drivers, so the neighbouring sprite in the texture atlas could show through. Works now takes the
  offset out (`HalfPixelFix` in UnderRailWorks.ini, Options -> Works -> Misc, on by default, applies at once; 0 = the
  game's own offset). The world is now drawn on whole pixels, lined up with the interface. Found and analysed by
  lenom3242 (HalfPixelFixUnderRailWorks), whose mod is no longer needed.
- The `graphics:` log line names FNA's `-gldevice:<driver>` launch option when the player used it ("requested OpenGL
  (launch option -gldevice)"), instead of the D3D11 Works asks for otherwise.
- A map marker's colour is saved with its alpha (`"color": "r,g,b,a"`): a translucent marker came back opaque after a
  load. Saves with the earlier `"colour"` key still load.

### How it behaves (for mod authors)

- **Every mod has a `mod.json` with an `"id"`** (no fallback to the folder's name, which changes with how a mod was
  installed): 1 to 64 ASCII letters, digits, `_` and `-`, starting with a letter or digit, no `.`, not a Windows
  device name (`CON`, `NUL`, `COM1`...). Ids are compared ignoring case. The SDK's build stops without `"id"` or
  `"works"`, and names the mod's folder and zip after the id.
- **`"works"` is required in mod.json** and must be a version: it is the only format version of mods and content
  packs (the content-pack format is experimental, versioned by it). A `"requires"` / `"optional"` / `"incompatible"`
  entry whose id or version doesn't parse, or a `"sortAfter"` / `"sortBefore"` entry that isn't a mod id, keeps the
  mod from loading, with why on its card. `"works"` is read first: a mod for a later Works says which Works it needs,
  whatever else its mod.json holds. Each value must have its JSON type (text in quotes, `"version": "1.2"`, not `1.2`;
  lists in `[ ]`; `startsOff` `true`/`false`), or the mod isn't loaded, with the key named. A dependency has one
  lowest version (`"Id >= 1.2"` or `"Id@1.2"`, both "at least"): a range is an error. Ids `game`, `underrail`,
  `bepinex`, `harmony`, `steam`, `gog`, `galaxy`, `fna`, `player`, `all` and `none` are kept for Works.
- **mod.json and content packs are strict JSON** (RFC 8259; a UTF-8 byte order mark is allowed): no comments, no
  trailing commas, no line breaks inside strings, no `+1`, `.5` or `01`. Errors name the line and column.
- **Mods' settings files** (`config\<mod id>.ini`) start with Works' line `@version=1` (the file's format, for later
  migrations; keys starting with `@` are Works' own and not in `ModSettings.Keys`). `ModSettings.Set` throws
  `ArgumentException` for a key or value that wouldn't read back (a line break, `=` in the key, a key starting with
  `;`, `#`, `[` or `@`) and changes the line that is read when a key is there twice. Numbers are read with the
  invariant culture. A `ModConfig` field of a type it can't read back (not bool, int, float, double, string or an
  enum) makes the config fail to load, naming the field; a value in the file that doesn't read is logged with its key.
- **Events and hooks take one argument object** (a class that can gain fields later), never loose values or a
  delegate type of their own; a hook that changes something has settable fields (`LayerTint.Color`,
  `InterfacePlace.From`, `AnswerLabel.Text`). C# events are hooks too (`Add(this, handler)`, with Works' error
  handling and cleanup): `ModFeat.Gained` / `Lost`, `ModConfig.Changed`, the `Ui*` controls' events.
- **Public enums keep their numbers:** every member's number is written out and enums only ever grow at the end, so a
  built mod's enum values keep their meaning in later releases.
- **A veto sticks:** `Cancellable.Cancel()` vetoes for good and `Cancelled` tells whether any handler has; every
  handler still runs after a veto and should check `Cancelled`.
- **"-ing" events cover Works' own code paths too:** `Equipment.Equip` / `ToQuickSlot` ask `Equipment.Equipping`,
  `Container.TakeAs` asks `Containers.ItemTaking`, `Crafting.CraftAs` asks `Crafting.Attempting` and raises
  `Crafting.Crafted`. The comments of `Equipping`, `Items.Using` / `Used` and `Dialogs.Starting` say which paths they
  cover. `Combat.Dying` is asked for every death, also a script's that kills without a blow; `Combat.Died` isn't raised
  when a Dying handler refused the death. `Combat.Ended` runs after the game ended the fight.
- **A failing handler** is switched off after 10 failures in a row (a run without an error starts the count again); the
  player is told (the mod's card on the Mods screen, the main menu's problem count and notice, or once in the game's
  log while playing). Only its first 3 failures are logged in full, then a count. The same goes for
  `Lights.GameLighting` and `Outlines.Request` / `PickThrough` asks. Works' per-frame steps (the update tick, the
  world-drawing points) fail one way: the game carries on, the mod whose code is on the stack is named, and the log
  gets the first 3 failures in full, then a line a minute. UnderRailWorks.log is capped (past 64 MB only errors, past
  128 MB nothing, each said once).
- **Each mod's DLLs load in a load context of their own** (an `AssemblyLoadContext`): two mods can ship different
  versions of the same library, or DLLs with the same name. References are found in .NET and what Works shares (Works,
  FNA, Harmony, the game: a mod's own copy of those is never loaded), the mod's folder, then the mods it lists in
  `requires` / `optional`. A mod that references another mod's DLL directly is loaded again whenever that mod is
  reloaded or switched on or off. Mods loaded from memory (reloads, mods switched on in the session, `HotReload=1`) get
  their `.pdb` too.
- **Two mods using the same name follow one rule** (docs/ModdingGuide.md, "Two mods using the same name"): texture,
  icon and item-icon replacements, `Text.Set`, songs, sounds and sound remaps and stock feats' requirements:
  the mod later in the load order wins, the clash is logged, and the other's comes back when the winner is switched off
  or reloaded. A pack's quest naming an id that is taken is refused (an error for that quest only).
- **Names a mod writes into saves are its own** (docs/ContentPacks.md, "Names in saves"), with its id lower-cased and
  `.` or `:` before its own name: quests (`Quests.Add` returns the quest's id, `<mod id>.<id>`), pack variables
  (`<mod id>.<name>`), zones (`Zones.Add` returns the zone's id, `<mod id>.<id>`; its files keep the mod's own id),
  items (`works.<mod id>.<id>`), recipes, statuses (`mod:<mod id>:<id>`), equipment slots, triggers' once records
  (`works_once:<mod id>:<id>`) and feats (`mod_<mod id>__<id>`, escaped so two mods' keys never meet). Every `Add`
  that takes an id (items, statuses, feats, quests, recipes, triggers, zones, slots, abilities) refuses one that is
  empty or has `.`, `:`, `\`, `/` or spaces.
- **Content packs' quest ids and variable names are the mod's own:** a pack's `"setFlag": "met_bob"` sets
  `<mod id>.met_bob`, its quest `find_crate` is `<mod id>.find_crate`. A name with a `.` is another mod's
  (`OtherMod.met_bob`, whose part before the `.` must be a well-formed mod id); `game:` names the game's own
  (`game:DutyCalls`).
- **Pack vocabulary a code mod adds is named after it:** `ContentPack.AddCondition` / `AddEffect` / `AddTrigger` /
  `AddSection` take `"<mod id>.<name>"` (`"MyMod.reputation"`) and throw `ArgumentException` for any other name, so a
  later built-in of Works (no `.` in its names) or another mod can never take a mod's word.
- **Content packs are checked at load:** dialogs' links, every condition and effect, unknown keys and unknown trigger
  filters (warnings), damage types (an unknown one is an error). A mistake that left an entry out shows on the mod's
  card and in the main menu's problem count.
- **After a game update Works can't patch yet**, the game starts without Works and mods: the player is told, with
  the link to Works' latest release, once per game version and again each week while it lasts, and the first start
  after a Works update that supports it is modded again. The update check's link for Works is its latest release
  (`/releases/latest`).
- **Every setting the player makes is in `UnderRailWorks\config\`**: Works' own `UnderRailWorks.ini` and each mod's
  `<mod id>.ini`. It is the one folder an update (a mod manager's included) must keep; the rest of `UnderRailWorks\`
  is Works' files, logs and the rebuilt cache.
- **Works' test console commands** (`works.newgame`, `works.usables`, `works.tradebuy`...; marked in
  docs/Console.md) exist only in a test run (`UNDERRAILWORKS_TEST=1`): players' `works` list doesn't show them, with
  or without the Dev Tools mod.
- **Content packs pick the game's lines and characters by its ids first** (docs/ContentPacks.md, "Picking lines and
  characters"): dialog patches' `at` and `option` (and `Dialogs.Patch`'s `AddOption`, `"@name"`) match a node's name
  or the GUID in it, and fall back to text only when no node has that name (logged once, with the node names);
  `loot`'s and `characterDied`'s `character` take a blueprint path (`"creatures\\rathound"`), else an id, else the
  shown name (logged once). `Character.Blueprint` gives the blueprint the game recorded before guessing by name.
  `works.dialog`'s outline shows each node's name; `works.content` lists character templates and every dialog's node
  names.
- **A follower that travels with the player** (`Character.Follow` with `travels`) keeps its side
  (`World.Spawn`'s `Side`) in the next zone instead of going back to its blueprint's faction.
- **`SaveData` keeps Works' own keys apart:** Works keeps some of a mod's state in the mod's section (`newgame.<key>`
  for new-game options, `works_...` for recipes known, abilities' cooldowns, map markers, custom stats).
  `SaveData.Set` refuses keys starting with `works_` or `newgame.` (any case), `SaveData.Keys` leaves them out and
  `SaveData.Clear` keeps them; `SaveData.IsWorksKey` tells such a key.
- **Update checks:** one request per GitHub repository however many mods name it; a check that failed is tried again
  after an hour; `updateKeys` that aren't `GitHub:owner/repo[@Prefix]` or `Nexus:<number>` are logged and skipped.

## Before 0.0.1

Before 0.0.1 nothing was released. UnderRailFixes 1.x, the display fixes Works grew from, is a separate project
(github.com/Rhiyo/UnderRailFixes).
