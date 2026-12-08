# Game fundamentals

What a modder who knows C# but not UnderRail needs to know about how the game is put together, as Works' API shows
it. Each section names the members to use; the [API reference](api/index.md) has the details, and the
[Modding guide](ModdingGuide.md) and [Cookbook](Cookbook.md) show them in use.

## The world: zones, areas, tiles

| Term | What it is | In the API |
|---|---|---|
| Zone | One map the game loads as a whole (a town, a station, a cave). Leaving it through a red exit loads another zone. Zone ids look like `cc-res` or `lu-c1b`. | `World.ZoneId`, `GameEvents.ZoneLoaded` (`ZoneLoad.Zone`), `Placement.Zone` |
| Area | A part of a zone: a building's floors, a station's levels. Blue exits lead to another area of the same zone. Area names look like `cc_ph1` (the player's house). | `World.ZoneAreas`, `Character.Area`, `Area.Name`, `Placement.Area` |
| Tile | One square of an area's grid. | `Point` tiles in `World.FreeTilesNear`, `Placement.X` / `Y`, `AreaTrigger.Tiles` |

**Coordinates.** Positions are in map units, where 1 is one tile.

- Tile x runs from 0 to `Area.Width - 1` (across), tile y from 0 to `Area.Height - 1` (down). The numbers are per
  area: tile 10, 12 in one area has nothing to do with 10, 12 in another.
- `Character.Position` and `WorldObject.Position` are a `Vector3`: x and y on the map (fractional while a character
  walks) and z, the height. A whole-number position is the middle of that tile. Works' own tile checks take the
  position rounded down (`(int)Position.X`, `(int)Position.Y`): `AreaTrigger` and `works.spawn` do.
- `Character.Facing` and `Placement.Facing` are map directions: 0 north, 1 north-east, and so on to 7 north-west.
- `Area.KindAt(x, y)` says what a tile holds (`TileKind`: `Nothing`, `Floor`, `Wall`, `Prop`, `Door`).
  `World.ExitTiles` lists the exit tiles of the player's area, and `Area.Exits` gives each exit with `ToOtherZone`.
- On screen: `World.ToScreen(position)` and `World.TileBounds(tile)` turn map positions into interface units.

**Finding where you are.**

| You want | Use |
|---|---|
| The zone id | `World.ZoneId` in code. `UnderRailWorks.log` also has a line `saves: zone loaded: <id>` on every arrival. |
| The area | `World.Player.Area.Name` |
| Your tile | `works.view` in the console prints the player's position ("player at x,y,z"); the tile is x and y rounded down. In code: `World.Player.Position`. |
| A tile you point at | `World.HoveredTile` (the tile under the mouse, null over the interface) |
| Objects near you, with their tiles | `works.usables [radius]` in the console lists them (id, name, kind, tile); a test-only command, there only with `UNDERRAILWORKS_TEST=1` set ([Console commands](Console.md)) |

No console command prints the zone id or area name; read `World.ZoneId` and `World.Player.Area.Name` from your mod
(a `Commands.Add` command or a log line) until one exists.

## The game's content and its names

The game refers to its content by path or by name. These are what the API takes:

| Kind | Looks like | Where it comes from | How to list or find it |
|---|---|---|---|
| Blueprint | `creatures\generichumans\foundryworker`, `objects\items\bucket` | A file under `data\meta\playfield\blueprints\locale` (without `.upeb`): what a creature or object is made from | `World.Blueprints`; `works.content`. `Character.Blueprint` guesses it for the game's own characters (they don't keep theirs). |
| Item path | `consumables\medicine\bandage`, `currency\StygianCoin` | A file under `data\Rules\Items` (without `.item`) | `Items.All()`; `works.content` |
| Item code | `currency.sc` (`ItemCodes.Charons`) | Inside the item's definition: what the game counts and takes items by | `Items.Code(path)`, `Item.Code`; `works.content` prints path = code (name) |
| Store | `bigbret` | A merchant's stock file under `data\Rules\Stores` | `works.content`; `Character.Merchant.StoreName` |
| Dialog | `characters\cc_jyles` | A conversation file under `data\dialogs` | `works.content`; `works.dialog <name>` writes its outline (lines, conditions, effects) |
| Quest id | the game's name for the quest | The quest definitions | `Quests.All` (`QuestInfo.Id`), `Quests.Active` / `Completed` / `Failed` |
| Status effect code | | The game's effect types, plus mods' `ModStatus` codes | `StatusEffects.Codes`; `works.content` |
| Global variable | a name, with a bool, int, float or string value | The game's story flags and quest progress, saved with the game | `Variables.Global.Snapshot()`; `works.var <name> [value]` reads or sets one |

**Item path or item code?** `Inventory.Add`, `Items.Create` and `works.give` take the path. `Inventory.Count`, `Has`
and `Take` take either (a path is turned into its code). Mods' own items (`Items.Add`) get the path
`works\<mod id>\<id>` and the code `works.<mod id>.<id>`, the mod id lower-cased.

**`works.content`** writes `UnderRailWorks-content.txt` in Works' folder with item paths (and their codes and names),
blueprints, stores, dialogs and status effect codes. It doesn't list zones, quests or variables: use the members in
the table for those.

Besides the global variables there are `Variables.Zone` (the current zone's own) and `Character.Variables` (one
character's). All three hold only bool, int, float or string, so the stock game can still read the save.

## Time

| Clock | What it is | In the API |
|---|---|---|
| Real time | Frames as they are drawn | `GameEvents.Update`: once per game update, `GameUpdate.Seconds` since the last |
| World time | The game's clock (the save screen's "Play time"). Restocks and quest timers count it. It stops while the game is paused. | `GameClock.WorldTime`; `GameEvents.GameTimeAdvanced` (`GameTimeStep.Elapsed`): game time this frame, scaled by the game's speed (resting and travel pass hours), not raised while paused |
| Turn time | A turn is 5 seconds of it. Out of combat it runs; in turn-based combat it stands still except 5 s per player turn. | `GameClock.TurnTime`, `GameClock.Turns` |

`GameClock.Paused` is true while a dialog, the game's menu or the character sheet is open: nothing in the world moves.

**Exploration and combat.** Out of combat the world runs in real time. When a fight starts the zone becomes
turn-based: `Combat.InCombat` is true, and every fighter takes turns with action points and movement points.

| Event or member | When |
|---|---|
| `Combat.Started` / `Combat.Ended` | A fight starts / ends |
| `Combat.TurnStarted` / `Combat.TurnEnding` | A fighter's turn starts / is about to end (`Combat.Current` is whose turn it is) |
| `Combat.RoundEnded`, `Combat.Round` | A round ended; the round number, from 1 |
| `Combat.ModifyTurnPoints` | A fighter's AP and MP for the turn starting |
| `Combat.ActionPoints(c)`, `Combat.MovementPoints(c)`, `Combat.IsFighting(c)` | A fighter's AP, MP, and whether it is in the turn order |

`GameEvents.Update` runs every frame, in combat or not, on the main menu too. Use `GameTimeAdvanced` for things that
should follow the game's clock (and stop while paused), `Update` for things tied to the screen.

## What a mod sees, in order

All hooks run on the game's thread. Add and remove handlers there too.

1. **Works loads the mods**, in the game's `Main`, before the window exists: `WorksMod.Load` for each mod (after the
   mods it requires), then `WorksMod.PostLoad` for each, in load order, once every mod has loaded. Add hook handlers,
   settings and content in `Load`; look at other mods (`ModLoader.IsLoaded`) in `PostLoad`. The graphics aren't up
   yet: `Assets.Texture` returns null here, while the file-based `Assets.Replace` loads when needed. A mod without a
   `WorksMod` class can have a static `OnLoad(Harmony)` instead ([mod.json](ModJson.md)).
2. **Main menu.** `MainMenu.Created`. There is no game: `World.Player` and `World.ZoneId` are null,
   `Variables.Global.Available` is false, `Quests.Active` is empty. `GameEvents.Update` already runs.
3. **A game starts.**
   - New game: `GameEvents.NewGame`, then `GameEvents.GameStarted` (`GameStart.IsNew` true). Both come *before*
     character creation, so there is no player yet.
   - Loaded save: `GameEvents.GameLoaded`, then `GameEvents.GameStarted` (`GameStart.Save` is the save's folder
     name). The game state, the current zone and the player are there.
   - `GameStarted` is the place to reset per-game state; `SaveData` already belongs to the new game.
4. **The zone is there**: `GameEvents.ZoneLoaded` (`ZoneLoad.Zone`, `ZoneLoad.FirstVisit`) once the zone is loaded
   and the player is in it. Characters placed with `World.Place` are already in the world.
5. **The zone has settled**: `GameEvents.ZoneSettled` after the zone's first game update. What the zone starts on
   arrival (entry triggers, a new game's intro) has started by then.
6. **Playing**: `GameEvents.Update` every frame, `GameTimeAdvanced` while not paused, and every area's own events
   (`Combat.*`, `Items.Used`, `Dialogs.Started`, `Quests.Changed`...).
7. **Saving**: `GameEvents.Saving` (`SaveWrite.Name`: "quicksave", "autosave" or the player's name), then the game
   writes, then Works writes the mods' `SaveData`, then `GameEvents.Saved`. If the game failed to write the save,
   there is no mod data and no `Saved`.
8. **Leaving the zone**: `Zones.Leaving` with `IsPlayer` true (`From`, `To`, `Entry`; cancel it and the player stays), then
   `ZoneLoaded` and `ZoneSettled` again for the new zone.
9. **The end**: `GameEvents.GameEnding` when a death would end the game (cancel it and the game goes on). Back on the
   main menu, `Hud.Destroyed`.

**The HUD.** `Hud.Created` runs each time the in-game screen is built: a new game, a load, and also a change
of resolution or interface size. Add HUD elements there every time, and drop your references in
`Hud.Destroyed`.

**Mods switched on or reloaded mid-game.** `WorksMod.Unload` runs before a mod is switched off or its code reloaded
(not at game exit). A mod loaded again while a game runs gets `GameStarted` and `ZoneLoaded` (with `FirstVisit`
false) so it can catch up.

## Where a mod's state lives

| State | Where | API |
|---|---|---|
| Per save | `UnderRailWorks.json` in the save's folder, next to the game's files, one section per mod | `SaveData` (`WorksMod.SaveData`): `Set`, `Get<T>`, `WrittenBy` for migrating |
| About the player character | Saved with the game, and carried into an exported character | `SaveData.CharacterOf(mod)` (`WorksMod.CharacterData`) |
| Settings | `config\<mod id>.ini` in Works' folder (`<game>\UnderRailWorks`, or a mod manager's profile) | `ModConfig` (`GetConfig<T>()`), shown in Options -> Works; `WorksMod.Settings` for raw keys |
| Small values inside game state | Saved by the game itself | `Variables`, `Item.SetValue`: plain values only |

**Saves must stay readable by the unmodded game.** A player who removes your mod must still be able to load their
save. So:

- Never put your own types into the game's state. Works refuses to save any type from Works or a mod: the save fails
  instead of becoming unloadable.
- `SaveData` takes only null, strings, bools, numbers, and lists and string-keyed dictionaries of those.
- What you put into the world (`World.Place`, `World.Spawn`, `World.SpawnObject`, triggers, exits) is never saved.
  Placements are made again each time their zone loads; spawned characters and objects are gone when the zone is
  left.
- Mods' quests are taken out of the save while it is written and kept in global variables the stock game ignores.

## Glossary

| Term | Meaning |
|---|---|
| AP / MP | Action points and movement points: what a fighter spends in a turn-based fight |
| Attitude | How a character stands towards the player (`Character.Attitude`), from its faction and its own override |
| Blueprint | The template a creature or object is made from, named by its path |
| Charons | The game's money (`ItemCodes.Charons`, `currency.sc`) |
| Entity id | The game's own id for one character or object, kept in saves (`Character.EntityId`, `WorldObject.EntityId`) |
| Expansion | Expedition (`xpbl`) and Heavy Duty (`xphw`); `Expansions` says which are in use |
| Faction | The group a character belongs to (`Character.Faction`); attitudes go by it |
| Global variable | A named value in the game state: story flags, quest progress (`Variables.Global`) |
| Item code / item path | What the game counts items by / where an item's definition is (see above) |
| Oddity | Classic XP comes from kills and quests; the Oddity system gives XP for studying oddities (items) and quests instead (`Session.ExperienceSystemName`, `XpGain.FromOddity`) |
| Placement | A character or object a mod puts in a zone, made again each time the zone loads (`World.Place`) |
| Player sheet | A full character sheet as the player has (`Character.HasPlayerSheet`): XP, points to spend |
| Turn | 5 seconds of turn time; in a fight, one fighter's go |
| Zone / area / tile | A loaded map / a part of it / one grid square (see above) |

The console's commands are listed in [Console commands](Console.md).
