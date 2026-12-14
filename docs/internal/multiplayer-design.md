# Multiplayer (co-op) mod: design log and open questions (maintainers)

For maintainers: the design log of the Co-op mod (mods/Coop, not released yet), oldest decisions further down;
version numbers in headings are Co-op's development builds. Short names like `d6f.d1` are the game's scrambled names.
What a mod author needs is on the published page, docs/Multiplayer.md.

Started 2026-11-11. The final test of the framework: a co-op mod (mods/Coop, 0.7). This file records what the
player wants, what is known about the game, what was built and measured, and the questions still open.

**Where it stands (2026-11-12):** a joiner joins from the main menu, makes a character in the game's own creation
(or picks one saved with the host's game), and plays it in the host's world: their copy loads the host's save and
mirrors it (positions, walks with the game's animation, health, deaths, doors), their HUD and inventory are their own
character's, and their clicks walk, attack, use doors/levers/containers (loot goes to their own bag), take exits (the
group travels), and talk (the conversation runs on the host for their character, relayed to their window). They join
fights like anyone: in sight of an enemy or by fighting. Everyone is in the host's zone (see "Players in different
zones" below).

## Co-op's own game code; multiplayer plumbing out of Works (Dec 11 2026)

The owner: "Co-op would have to have some internal code, it makes sense. It can override Works APIs too to make them
function better in co-op so if other mods use those APIs they get working in co-op. I can imagine we might find some
new APIs that might work well for Works, let's keep it all to Co-op now and promote it later if it's good." So Co-op
is the one mod that may use the game's own code (scrambled names, Harmony patches, direct calls; it compiles against
the game: `GAME_MODS` in tools/modbuild.sh, its game names checked by the build as Works' are), and multiplayer
plumbing lives in Co-op; a piece moves to Works only by a deliberate promotion. Overriding Works' APIs to work better
in co-op is a direction, not built yet. Moved out of Works the same day (all added after Works 0.0.1, never released;
Works' public API is 0.0.1's again): the object copies and scenery state (`CoopCopies.cs`, was `WorldObject.Snapshot`,
`World.SpawnCopy`, `WorldObject.SceneryState` / `SetSceneryState`, `World.AllObjects`, `WorldObject.Trap` / `Area`),
and in `CoopGame.cs` the fog of war's setter and `InSight`, `PlayScene`, a move into another area, abilities aimed
at an item and the order's item target, a lock attempt's outcome, a fight's initiator, party teleports, and an
object's conversation opening for the host's character (was `PartyRule.ObjectDialogsAreThePlayers`). Works kept the
fixes to its existing members (CHANGELOG "Unreleased"). Co-op's test commands for them are `coop.*`, test runs only
(`CoopTests.cs`). The one Works internal Co-op reaches (by reflection): the list of `Character.WalkTo` walks, to call
one off when it moves a character into another area. Below, older sections name these by their Works names of then.

## More plumbing out of Works; Co-op overrides Works' members (Dec 14 2026)

An audit found Works still too Co-op-specific; the owner approved moving the rest of the multiplayer plumbing into
Co-op (all unreleased or experimental, so no forwarders; CHANGELOG "Unreleased"). Works keeps general pieces: the
party (`Party.Add`, `Members`, `Acting`/`As`, `Missing`, the rules), `Simulation.IsMirror`/`Apply`/`Frozen`, player
orders, the combat view, `Online`. Moved, as Co-op's own code:
- `CoopWorks.cs`: Co-op's Harmony patches on Works' own methods (the first such overrides). A joiner's mod key or
  button whose handler was refused on the copy is done again on the host (was `Simulation.KeyNeedsTheRealGame` /
  `ButtonNeedsTheRealGame`, `Keybinds.Replay`, `Ui.PressButton`); mods' popups, messages and windows for a joiner go
  to their screen (was `PlayerScreens`: prefixes on `Ui.Ask` / `AskNumber` / `Choose` / `Window`, `Notify.Log`); a
  joiner's level-up raised for other mods (was `Party.RaiseLevelUp`; Works' own since the second pass, below).
- The travel-together rule (was `Party.NeedTogether(PartyNeed.EnterZone)`): a `Zones.Leaving` handler, first, with
  `Party.Missing` and Co-op's own note of who stepped onto an exit (Dec 10's rule kept: a script's transfer isn't
  refused). The Talk / Use needs had no user and went.
- Pickpocketing refused for joiners (was part of `PartyRule.Safeguards`): `CoopGame.Pickpocketing`.
- Feed lines as network text (was `FeedLine.Encode` / `Decode`): `FeedCodec` in Net.cs.
Changed in Works: a fight staying on while an enemy has noticed any member is the opt-in `PartyRule.FightsCountMembers`
(Co-op turns it on); `TalkAs`'s window members are `Dialogs.AnswerText` / `RefreshAnswers` / `CloseShown` / `IsShown`
and `Text.Colored`; `TalkAs.Talk` and the rest (no caller since every conversation became the host's) went.
Later the same day (second pass): Co-op no longer reflects into Works. New general members instead: `Mods.Current`,
`World.LocalPlayer`, `Keybinds.All`, `Keybind.Press`, `Ui.Click`, `Character.StopWalk`, `Simulation.Refused` /
`IsApplying`; Works raises `Progression.LeveledUp` itself from `GainLevel` / `ReplaceSheet`. A joiner's mod key is
sent when Works reports the refusal (`Simulation.Refused`) while one of that mod's keys is down, whatever the handler
order. Also moved to Co-op: the fight shown in a copy and its refusals (`CoopCombat.cs`, was `Simulation.ShowCombat` /
`CombatViewHooks`; the player's End Turn is a general `PlayerOrder` now), the rules only Co-op used
(`CoopParty.cs`: `ReactionsCountMembers`, `FactionArmorCountsAnyMember`, `SpareFromScripts`, was
`PartyRule.Safeguards`; `coop.reactions` / `coop.armorcheck`), and `Party.SetColor` became
`Character.SetOutlineColor`. What still depends on patching Works: prefixes on `Ui.Button`, `Ui.Ask`, `AskNumber`,
`Choose`, `Window` and `Notify.Log` (public; the two small ones are marked NoInlining; a missing one is logged as
"works: ... wasn't found", which coop.sh fails on).
Differences to test: keys pressed on a joiner are noted around mods' `GameEvents.Update` handlers only (Works' ticks
before them, e.g. widgets', no longer count a refusal), and other mods' `Zones.Leaving` handlers now see a refused
leave as cancelled (before, they weren't called).

## Conversations out of the host's sight (Dec 10 2026)

The owner chose to let a joiner start a conversation with an NPC far from the host, so its place must show. Measured
(a probe of the world view's fog state, screenshots sampled): the game turns the camera to the speaker; the view draws
by the fog of war (mode edg.b, the player's observer), so a never-discovered room is not drawn at all (0,0,0) and an
out-of-sight character isn't drawn either; and the host's camera stayed on the speaker after the end. The game's own
cutscenes switch the shroud off while their camera is away (ps.anf(edg.a), then edg.b). Built the same way: the fog
of war can be switched (then Works' `World.FogOfWar` setter, now `CoopGame.SetFogOfWar`) and `InSight` reads the game's sight; Co-op switches the fog off for a
conversation whose speaker is out of the host's sight (FOG to joiners) and puts the host's view back on their
character after it when it ended more than 10 tiles away. In sight: unchanged. `coop-talkshop.sh` samples both screens.

## A downed player under lasting damage (Dec 10 2026)

Measured: a poison's, bleed's or burn's tick is a hit (Defense with no attacker) every 5 s outside a fight and at the
start of its owner's turn in one; on a downed player Combat.Dying refuses the death (1 health) and the game's
incapacitation, cleared by the hit, is put back in the same frame. The turn still passes at once. The flaw was getting
up: out of a fight 3 s after the down, or at the fight's end, at a third of the health, with the effect still ticking:
downed again at the next tick, over and over (an effect that outlasts the fight heals the player back each time).
Decided (no soft-lock, no exploit, close to single player): the effects run as they would; damage while down never
kills (as before); a downed player something hurt gets up only once nothing has hurt them for 6 s, out of a fight or
after one (Combat.AttackResolved notes the hit; the blow that downed them doesn't count). Nothing can keep them down
for good: every lasting effect runs out, and a gas cloud or fire they lie in has its own end (by the game's code; not run). Only Co-op code:
no new Works members (WorksTest's "Works Sting" test status does the ticks in `coop-down.sh`).

## Things made during play, scripted scenery (Dec 10 2026)

The owner: objects made mid-zone (traps, mines, a script's additions) and scripted map changes must reach joiners;
"note that a joiner location could cause issues if it's where the map is changing."

- **Objects made during play:** the host keeps, per joiner, the ids the save it sent held (taken right after the save)
  and sends every other non-character object as OBJNEW with Works' `WorldObject.Snapshot`; the joiner builds a passive
  copy with the same id (`World.SpawnCopy`). Built from plain values (place, size, draw order, blocking codes, the look's
  sprite records, a hidden entity's / trap's fields), not the game's serializer, which fails on an entity (its events
  reach the live map: TODO's measurement). A trap's trigger is a separate entity on the tile (cos) and isn't copied,
  so the copy never goes off. Measured in one game: snapshot, remove, copy: the same snapshot back, the same picture
  (75 pixels differ: the blinking light). Junction's report suggested this shape ("a bare entity with the host's id");
  written from our own reading of c11.a, b4h, ed2.
- **Visibility:** the game shows a trap when its discovered flag is set (the player laid it, or spotted it); a joined
  character's trap wasn't discovered on the host. The host now shows traps any joined character knows, and passes on
  which are shown (OBJTRAP); hidden enemy traps stay hidden on every screen.
- **Scenery:** the map's jobs change formation codes, opacity, frames or place in place. Compared twice a second for
  every object (`WorldObject.SceneryState`, 1778 objects: 2 ms, no changes while standing), sent as OBJSTATE. A world
  sent again after scenes was the alternative: 1.5-1.9 s per send in the tests' logs, a save on the host, a load that
  closes the joiner's windows, and blind to changes between scenes, so not done.
- **A joined character on a tile made solid:** the walk order is taken but nothing moves; Co-op walks it from the
  nearest free tile when its walk hasn't started a second after the order (out of fights). `coop-objects.sh` covers
  all of it.

## Sessions: players join only before the game starts (Nov 20 2026, Co-op 0.0.1)

Joining a game under way caused the hardest problems (a world that moved on: fights, conversations, other zones, a
character arriving mid-fight), so for the first release players join only in a lobby, before the game starts:

- **The main menu's Co-op page** (Nov 24): one Co-op button opens a page in the menu's column (Works'
  `MainMenu.AddPage`): Host New Game, Host Saved Game, Join a Game, Back (Escape too).
- **Co-op saves have their own folder** (Nov 24): `My Games\Underrail\Saves\Co-op Saves` (Works' `SaveGames.UseLocation`
  points the game's save paths, `d5x.k()` / `d5x.d(name)`, there). In use while hosting or joined, while a co-op
  game is played (also after hosting stopped), and on the Co-op page; so single-player Load Game / Resume never list
  co-op saves, and Host Saved Game lists only them. A co-op save found among the single-player saves (older ones)
  is copied into Co-op Saves when hosted. The saves are the game's own format (a stock game loads one moved into
  Saves). Inside the game's Saves folder on purpose: UnderRail's Steam Cloud rule is everything under
  `My Games\Underrail\Saves` (checked in Steam's app info), and the game's save list skips folders without an
  info.dat (d6f.arm), so the folder never shows in Load Game, with or without Works.
- **A new game, start to intro** (Nov 24). Host New Game shows the game's own Rules screen first (Works'
  `Session.ChooseNewGameRules`: the screen alone, Back instead of Close; `NewGameRules` keeps difficulty, XP system,
  custom settings and the Mods tab's values), then the lobby shows them as text with Edit settings for the host (sent to
  the joiners as settings). Everyone (the host too) makes their character in the lobby (`Session.OpenCharacterCreation`:
  creation alone, no Rules screen, Back returns to the lobby and keeps the character made before; Accept:
  `CharacterCreation.Accepting` cancelled (`NewCharacter.Cancel()`), the sheet written as a .char). Start game is
  enabled when the host and everyone who joined have one, and starts the game with the rules and the host's character
  (`Session.StartNewGameAs(file, rules)`: no Rules screen, no creation). A character built from a .char follows the
  game's XP system.
- **The intro, and what broke it** (Nov 24, measured: single-player and co-op runs, logs and shots):
  - A save before a zone's first game update stops what the zone starts on arrival: a new game's intro
    conversation (`intro1`, with its cutscene) never opened. Co-op saved the world for the joiners right when the
    zone loaded, so the host started in the room, free to move, with no cutscene. Measured in single player with a
    save forced at each point (UNDERRAILWORKS_TEST_SAVEAT / _SAVEFRAMES, Works' test switches):
    | save | intro |
    |---|---|
    | after any step of the arrival workflow (ezo, dzv, cg, by, ehb, the last) | never |
    | 1 frame after the workflow | never |
    | 2, 5, 30 frames after; after the first game update (d6f.d1) following the workflow | every time |
    The zone's entry triggers (a7c) fire in its first game update; a save before that (it writes the trigger's list
    of who is inside, JTR:A) seems to leave the player counted as already inside, so the entry never fires.
    The game's own autosave on a transition is no guide: it's made before the new zone is built (a transitional
    save; loading it builds the zone again, rolling a first visit's loot again).
    Fix, for every arrival (new game, transition, loaded save): Works' `GameEvents.ZoneSettled` (the first game update
    after the workflows' last step, ehb) and Co-op sends the world then (10 s fallback if it never comes). Until
    then only the host's character sets off triggers (`Party.TriggersCountMembers` off). Tested: the intro, then Skip
    intro's transition with its arrival conversation (sgs_vencel), on both sides (coop-intro.sh).
  - A joiner's game ran the map's triggers and conversations itself: it played its own intro once its window was
    closed, and after the host's Skip intro the two games were in different places. Works now refuses map triggers
    (ya.e/f/g/h) and dialog starts (dka.amu) on a mirror (`Simulation.IsMirror`); the joiner sees the host's
    conversation in Co-op's Conversation window (a joiner arriving mid-conversation gets its current line).
  - With `Party.TriggersCountMembers`, a joined character placed in the start room could count as the player for
    the intro's trigger (`a7c`) before the host did; seen once, not the cause (the intro still failed with it off) but
    worth knowing: a member can take a one-shot trigger meant for the player.
  - Test trap: a test game's mouse parked at the screen's corner edge-scrolls its camera (the joiner's view seemed
    off-centre). Park it mid-screen (`inp.sh move 640 300`) before judging a view.
- **Host New Game** (main menu): straight into the lobby, with places for 4 players (the host and three others; Nov
  24, there was a player-count window before). Each joiner makes a character in the game's own creation on their
  machine and takes a place. The host starts once at least one has joined (places nobody took are dropped): they make
  their own character, and everyone starts together. Co-op's and other mods' options: Game settings... in the lobby.
- **Host Saved Game** (main menu): the host picks a save and is in its lobby. Its co-op characters are the places;
  each joiner takes one. The save loads only when every place is taken: a saved character never goes missing from the
  game it belongs to.
- After the start nobody joins (refused: "the game has already started"). A player who leaves leaves their character,
  passing its turns.
- **Death (0.0.1):** one rule, not an option: a player whose health runs out is downed (1 health, incapacitated,
  left alone by enemies, turns passed) and gets up with a third of their health when the fight ends (a few seconds
  later outside a fight). Game over only when every player is down at once, or the host is down with nobody else
  playing. Healing items work only on their user, as in the game (its healing code takes a target, but nothing in the
  game aims one at another character). The code for "Others revive them" and "Dead for good" is kept, not offered.
- The host loading another game while hosting: only one with exactly the players' co-op characters (reloading after a
  defeat, an earlier save of this game); any other ends the session.
- Fixed rules in 0.0.1: the group travels together (every player near the exit, 10 tiles), and everyone gets all the XP
  anyone earns (no Shared XP option). (Since Dec 10: "near the exit" is asked only of exits walked onto; a script's
  transfer takes everyone. See "Forced movement and gathering on combat" below.)
- **Different mods:** a joiner whose mods (those not "multiplayer": "client") differ is refused, and gets the host's
  list with each mod's homepage. **Match host** (Co-op window, `coop.match`) switches their installed mods to the
  host's set at once (Works' `Mods.Match`; "client" mods untouched; their own set kept as the profile "Before co-op")
  and joins again; what's missing is listed with where to get it. Mods are never sent between players (another
  player's code). **Restore my mods** (`coop.restore`, `Mods.RestoreProfile`) goes back. Not yet compared: the Works
  version, the game version and DLC.
- **Expansions:** a hosted game uses only expansions every player has. Host New Game: each expansion the host has
  is ticked in the lobby and can be unticked; one the host or a player in the lobby lacks is greyed out and off.
  Host Saved Game: the save's expansions (the game loads a save only with them); a player without one is refused.
  Players send their expansions with HELLO; the lobby's set goes to everyone (EXPANSIONS) and both sides switch
  the rest off (Works' `Expansions.SwitchOff`: the game's "installed" caches answer no) before the game is made or
  loaded, the joiner before making its character. Back on the main menu with no session, all installed ones are on
  again. Tested with marker files only (`tools/smoketest/coop-expansions.sh`); not with the real expansions.
- **Conversations are the host's (Nov 23):** a joiner clicking an NPC opens that NPC's conversation with the host's
  character, at once and from where everyone stands (Works' `Dialogs.StartOwn`); the host answers in the game's own
  window, and the game's checks (skills, items, quests) see the host only, so the story has one protagonist as written.
  Joiners follow it in their Conversation window and can suggest an answer (click; again to take it back): the host's
  window shows `[Mira]` after it (Works' `TalkAs.AnswerText` / `RefreshAnswers`), every player's window too. Checking
  every player's stats was rejected (too easy), and the starter's (cheats, odd side effects).
- **Map triggers count any player (Nov 23):** the game's player-only triggers (story, quest-state, trigger barks,
  dialog and music areas, scripted player-only triggers: `ya` subclasses with an IsPlayer / player-aspect test) fire for
  any player stepping in: Works' `Party.TriggersCountMembers` sets the member's IsPlayer flag and player aspect for the
  trigger's call (ya.e/f/g/h) and puts them back. What a trigger then does to "the player" (dialog jobs, ~290 cutscenes
  built around `aqu().v().b()`) happens with the host, and its conversation is the host's.
- **Faction armour (Nov 23):** the game's three faction-armour conditions (map data: "wearing CAU armor", "wearing
  Tchortist armor", "not wearing the Gray Army uniform") count the party: met if any player wears it (Works'
  `Party.FactionArmorCountsAnyMember`; checked per member's sheet). One disguised player is enough; players could split
  factions between them: a known leniency that can't block anything (with every player judged alone, a faction with one
  armour set could make content impossible).
- **Inventory (Nov 23):** what takes items or money (dialog takes RIFPA / T13 / T132, the take job RIFPJ, payments,
  scripts) uses only the host's bag, as in single player. The game's takes never refuse or roll back (they take what's
  there: a check that counted every bag followed by a take from the host's would take part of it), so checks aren't
  widened either: map triggers check items through the dialog conditions (SADC -> PHIC), mostly paired with takes, and
  the only check-only cases outside conversations are quest items. Instead: **quest items always go to the host**
  (Works' `Item.IsQuestItem`: the item category the game's own scripts keep safe, bk3.bi() == a0.c, or a "plot." code;
  Co-op moves them from a joiner's bag every second), and **players give each other** items (whole stacks, condition
  kept: Works' `Inventory.Remove` / `Put`) and charons (any amount): the Co-op window's Give..., `coop.give`. Money is
  an item (currency\StygianCoin). The survey of every check and take is in the session notes of Nov 23.
- **NPC reactions to any player (Nov 23):** NPCs' own AI steps that look at the player (walking up to talk, guards,
  attacking on sight, stealth flares, idle comments: the steps whose condition's code calls `cyt.v()`, read from their
  IL once) are asked again per party member with the player's sheet pointing at that member's body (`au2`'s body field:
  position, combat state and visibility are the member's; stats and gear stay the host's), and the step's action then
  runs for that member (Works' `Party.ReactionsCountMembers`; `works.reactions` counts them).
- **Shared shop (Nov 23):** see CoopShop.cs. A shop the host's game opens opens for every player (once the host's window
  is up: opening restocks the merchant). A joiner's Trade button doesn't make the deal on their machine (Works'
  `Trade.Dealing`, cancelled): both offers go to the host by code, value and stacks (item ids differ between machines),
  the host checks every item is there and moves them item by item between the real merchant and its copy of the joiner
  (`Merchant.RemoveFromStock` / `AddToStock`, `Item.Split`; replacing the whole stock left the host's open window
  broken), then sends the joiner their character and every shop the new stock. An item another player got first: the
  deal is refused, nothing moves. The host's own deals reach every shop through `Trade.Dealt`. Tested: the host buys,
  the joiner's shop updates; the joiner buys and pays through the host; a stale offer refused.
- **Barter from a conversation, leaving in the middle (Dec 10):** measured, then tested (`coop-talkshop.sh`).
  - A conversation's Barter answer runs the game's start-bartering action (SBA -> `ps.amw`, the same opening
    `Trade.Open` uses) and the conversation ends there. So when a joiner starts a merchant's conversation and the host
    picks Barter, the conversation closes on every screen and the shared shop opens on every screen; the joiner who
    started it trades from their own bag like anyone. Measured with the game's Big Bret dialog on a spawned trader
    (`wt.dialogof`): nothing in Co-op needed changing. (`Dialogs.StartOwn` did: it refused a character with an
    override but no dialog of its own.)
  - A joiner who leaves or drops while a conversation is open (also one they started): it is the host's
    conversation, so it stays open on the host and goes on; orders are free again when it ends. Measured before the
    fix: that already held, but the leaver's vote stayed on the host's window. Now the vote goes (every window shows
    it gone), the leaver's seat no longer counts as having the shop open (before, the shop never ended on the host,
    and a rejoining player's seat still counted), and the leaver's own game forgets the host's conversation and shop
    (before, "a conversation is going" stayed set there: it kept that machine's own sheet from going out if it hosted
    next, and old votes could mark its own conversations' answers).
- **Sheet versions (Nov 23):** a joined character changes on both machines; each host copy has a version raised with
  every sheet sent or taken, and a joiner's sheet made from an older version, or while the host's copy has an unsent
  change, is refused (the host's copy goes back). Nothing is lost or doubled; a joiner's simultaneous change can be
  undone. (Exporting a character refreshed every open window; a non-player's export no longer does.)
- **No importing in co-op (Nov 23):** while hosting or joined, character creation has no Import button (Works'
  `Session.CreationImport`), for the host too, and the host refuses a joiner's new character that isn't fresh (level 1, no
  XP). A character exported from another game could carry items and stats from mods or setups this game doesn't have
  (a mod's item loads as an "Unknown" item; points a mod allowed look like stock data), so for now every co-op
  character is made in creation.
- **Lobby character checks, rejoining (Nov 23):** an incoming character with feats or skills of an expansion
  the game doesn't use, a level above 25 or specializations without Expedition, items this game doesn't have, or a newer
  game version is refused, naming each (`Session.CharacterFileProblems`, `works.charcheck`). (A turn time limit was
  built and removed again on Nov 24: not needed.) A player who left reconnects under the same name to their own
  character (and only that).
- **Joiners' actions (researched Nov 23):** lockpicking, electronic locks, hacking consoles, hot-wiring and boarding
  vehicles, and studying oddities use the joiner's own sheet. Fixed: a trap a joiner spots is revealed and disarming
  gives them XP (`Party.TrapsCountMembers`); lift cutscenes that kill every non-player character on the lift spare
  party members, and a joiner's pickpocketing is refused (the game's window is the player's) (`Party.Safeguards`); a
  joiner looting an owned container runs its theft check with them as the taker (`Container.TakeAs`). Not fixed:
  crafting is the player's window (joiners craft on their own machine; their sheet reaches the host). There's no
  resting or time skip in the game. Untested in a scene: traps, pickpocketing, theft. The Deep Caverns exit lift
  was run (Dec 10, `coop-lift.sh`, World.PlayScene): the safeguard had never fired (Combat.Dying's prefix ran first
  and Co-op downed the joiner); it now runs first. Open: a library script's plain removal of every entity on three
  tiles (mods/Coop/TODO.md).
- **Locks and terminals from a joiner's screen (Dec 10):** measured with real input on the joiner's game
  (`tools/smoketest/coop-locks.sh`, 33 checks, passed). The lockpick or Haxxor armed and a lock clicked goes to the host as an
  ability on that object and is run as the joined character; the outcome comes back (`Locks.Attempted`,
  `LockResult.Outcome`) and is said on the joiner's screen in the game's words. A fusion cell's recharge of the
  Haxxor needed the ability's item target (`PlayerOrder.TargetItemId`, `Character.UseAbility` with an `Item`). A
  computer a joined character uses opens its conversation for the host's character
  (`PartyRule.ObjectDialogsAreThePlayers`): one protagonist for terminals as for people. What's left:
  mods/Coop/TODO.md.
- **Forced movement and gathering on combat (Dec 10):** two general rules instead of special cases per quest
  (`mods/Coop/CoopTogether.cs`, `tools/smoketest/coop-together.sh`; what was measured: mods/Coop/NOTES.md).
  - Whenever the game's scripts move the host's character within the zone other than by its walking, every other
    player's character is brought onto free tiles next to it (Works' `Party.Teleported`, seen by comparing each
    member's place between game updates: the game has one placement call for ladders, waypoints and dialog or
    cutscene teleports, but scripts also write positions directly). The joiners' copies are told at once (JUMP); a
    move into another area of the zone sends them the world again.
  - Scripts that go through the game's zone change (lift conversations, transfer jobs, also to another place of
    the same zone: the game reloads the zone for those) were already travel for everyone, but were refused while
    a player was far away: `Party.NeedTogether` is now asked only of exits walked onto (and of members other than
    the player), so "everyone near the exit" can't stop a scene.
  - When a fight starts, players farther than 10 tiles from the player it started on are brought to that player,
    on the side away from the enemies (`Combat.Started`, `CombatStart.Initiator`), before the first turn. Downed
    players are brought too; dead ones not. Not on conversations.
  - Safeguards: the tiles are free floor connected to the anchor's tile (not the far side of a wall); Co-op's own
    moves aren't taken for a script's (a host brought to a joiner's fight doesn't pull the joiner again).
- Later, to make it more dynamic: rejoining your own character after a disconnect, joining between zones.
- Console (tests): `coop.hostnew <players> [port]`, `coop.hostsave <save> [new players] [port]`, `coop.start`;
  Works: `SaveGames.Names`, `SaveGames.ModData` (a save's co-op characters without loading it).

## What it should do (the player's design)

- An option in game (on the HUD, or its own menu) makes the running game a multiplayer one (the host).
- Someone joining sees a character list: the host's character first (not choosable), then the co-op characters saved
  with this game. They pick one (it is then taken: nobody else can pick it) or make a new one, and enter the world.
- A new character starts at the game's start or near the host's character. A saved one starts where it left, or near
  the host's character.
- The co-op characters are saved with the save (the mod's SaveData next to it, never inside the game's save: the
  save must stay loadable by the stock game).

## What is known about the game (measured in the decompile, Nov 2026)

- "The player" is one entity: the game state's `v().b()` (`cnk.aqu().v().b()`), referenced directly about 1,166
  times in 540 files (experience, inventory and character windows, dialogs, quests, the camera, triggers...).
  (`aqu().ac()` is the faction table, not the player: an earlier note here said otherwise.) `c5x.IsPlayer` is a flag
  on the entity (`e2b.d`, about 175 uses). Making the game accept a second "player" is out of reach; joiners'
  characters stay ordinary characters the mod controls (CharacterControl), in the player's faction.
- Combat is turn-based through `crp` (turn start `crp.f()`, end `crp.ahq`); Works already has TurnStarted /
  TurnEnding / ModifyTurnPoints and AI hooks (`Ai.ShouldFlee`, weapon switching), and followers (placed characters
  that follow the player, keep dialog/store across zones).
- The simulation is not deterministic (its own random numbers, real-time movement and AI outside combat), so
  "lockstep" (both games run the same inputs) won't stay in sync.
- Only the zone the player is in is live; other zones are stored states.
- Steam: the game's own steam_api.dll (2014) has lobbies and relayed P2P (SteamMatchMaking009, SteamNetworking005),
  so nothing of Steam's needs shipping: see "Playing through Steam" below (Nov 23). Direct connection (LAN, port
  forwarding, a VPN) still works beside it.

## Likely architecture (to confirm with a spike)

Host-authoritative: the host's game is the only real simulation. Each joiner runs their own copy of UnderRail
(they must own the game) as a client: it loads the host's world and shows it, receives what changed (characters'
positions and animations, health, doors, containers, items, combat turns, dialog lines) and sends only its
character's commands (move here, attack that, use this, say this answer). The joiner's character is, on the host, a
character placed by the mod and controlled by those commands instead of by the AI.

## Where things go (decided 2026-11-11)

- **The multiplayer mod** owns the networking (plain .NET sockets: host/join, messages, who is connected, its
  protocol and versioning), the character list, what to send when, and its menu/HUD option. Nothing in it needs the
  game's internals. Other mods that want to work in co-op get the mod's API through `Mods.Provide` (an optional
  dependency), not through Works. If a second networking mod ever needs the same layer, move it into Works then.
- **Works** gets the game-side pieces (they need the game's internals, and are useful without networking too):

## New Works API this needs (first estimate)

- A second controllable character: make a non-player character act on commands (walk to, attack, use, pick up,
  talk), take its combat turns from a remote player instead of the AI, end its turn.
- Character creation for a co-op character (the game's own creation screens, outside a new game) and keeping it in
  SaveData (stats, skills, feats, inventory, position).
- Replication: reading and applying the state a client shows (entity positions/animations, health, statuses,
  doors, containers, items on the floor), and a client mode where the local game doesn't simulate.
- Per-character versions of what is now "the player": experience, inventory window, character window, dialog.

## Open questions (one at a time, later)

1. Leaving mid-combat: does the character stay (AI-controlled, passive, or skipping turns) or vanish? What if it
   was its turn?
2. Leaving mid-conversation: does the conversation end, or does the host take it over?
3. Conversations: who talks? Only the one who started it, with the others watching (and seeing the choices)? Can
   two conversations run at once? Dialog conditions check "the player" (skills, items, quest states): whose?
4. Experience: shared (each gets the full amount), split, or only for whoever earned it? Oddity XP (studying
   items): per character?
5. Does the game's own machinery accept a second human-controlled character in combat turns, stealth detection,
   enemy targeting, traps, doors, zone transitions? (Measure each, don't assume.)
6. Quests and story: the game keeps one quest log and global variables. Is progress shared by everyone (the host's
   world), and what does a joiner's own character keep when it joins another host's game?
7. Zone changes: everyone must be in the host's zone (only one is live). Does a zone exit take everyone along, or
   wait until all are on it?
8. Real time outside combat: the game pauses for menus and dialogs. Does one player's inventory or dialog pause
   everyone?
9. Death: a joiner's character dies: game over for them only, revival, or respawn near the host?
10. Loot and trading: who gets what is picked up, can players hand each other items, merchants' stock shared?
11. Saving: only the host saves? What happens to joiners' characters when the host loads an older save?
12. Joiners' game version and mods must match the host's (check on join).
13. Cheating/trust: friends only (no anti-cheat); say so.
14. Connection: through Steam lobbies (relayed by Steam) or an address (LAN / port forward / VPN).

### Where the open questions stand (2026-11-12)

1. Leaving mid-combat: the character stays and passes its turns (orphan); someone can pick it up again.
2. Leaving mid-conversation: not handled yet (the conversation stays open on the host; TalkAs.Close would end it).
   (Dec 10: it stays with the host and goes on; see "Barter from a conversation, leaving in the middle" above.)
3. Conversations: the one who clicked talks, with their own sheet answering the checks; only they see it; one at a
   time (the game's limit).
4. Experience: not shared yet; kills give XP to the host's player only (the game's rule). Undecided.
5. The game's machinery: turns, targeting, doors, walking (after the collision fix), using objects, exits, looting,
   conversations all work for a co-op character; stealth not checked.
6. Quests and story: the host's (one world); a joiner's character keeps only its sheet (stats, items, XP).
7. Zone changes: anyone taking an exit takes the group (unless Party.NeedTogether says everyone must be near).
   Separate zones: see below.
8. Real time: a joiner's conversation doesn't pause the host; the host's own menus paused the host's world until Dec 14 2026 (now they don't while a joiner is in it: mods/Coop/CoopPause.cs).
9. Death: the host's choice (get up after the fight, others revive, dead for good); see Death (Co-op 1.6).
10. Loot: each takes into their own bag; trading between players not built.
11. Saving: only the host; joined characters' sheets and places are saved with the host's save data; loading puts
    them back there (Co-op 1.4).
12. Versions: Co-op's version must match exactly.
13-14. As planned: friends only, direct connections.

## Step 1 results (2026-11-11, no network; Works CharacterControl + the Coop mod's console commands)

Tested in game (test zone and Station Alpha, the player in god mode):
- A controlled character (spawned, faction "player") walks out of combat and, on its own turn, in combat (spending
  movement points, e.g. 42 -> 12); attacks with its weapon (the game walks it into range, takes AP, rolls hits and
  crits); ends its turn. Several rounds against two Rathound Alphas until they died; combat ended normally.
- Its turn waits for its controller: 35 s and about 2 minutes tested (an AI turn ends after 15 s). The game only
  holds the controlled character's AI step (bm6.r7), keeping its awareness.
- Enemies target it like the player when it is in the player's faction: a Rathound Alpha next to it attacked it, not
  the player further away. In `playerNativeAlly` (the force-field/turret faction) enemies rank it last
  (`bq1.f7`: that faction is a fallback target) and kept attacking the player. The station's own neutrals see it as
  an ally, as they see the player.
- Initiative: it gets its own place in the turn order like anyone.
- Gaps found: MoveTo can't tell "no path" (a closed door): it queues the walk and nothing happens; it now refuses
  tiles that aren't floor. Works' hostile spawns were hostile to the player only (now also to playerNativeAlly).
- Not yet checked: faction "player" side effects (crimes, reputation, who gets blamed), its death, items/inventory,
  using objects and doors, talking, stealth, zone changes (a spawned character stays behind).

## Step 2 so far (2026-11-11, Co-op 0.3)

- Networking in the mod (Net.cs): TCP port 27650, a line per message, words separated by tabs. Joiner: HELLO
  version name, PICK n, NEW name, GO x y, ATTACK [name] (none: the nearest hostile), FOLLOW, END, STATUS, BYE. Host:
  LIST hostName, CHAR n name free|taken, LISTEND, PLAYING name x y, STATE name hp max combat current ap mp x y dead
  (pushed when it changes), TURN ap mp, SAID text, BYE reason.
- The Co-op window (HUD button): host / join (address popup), the host's list of who plays what and its addresses,
  the joiner's character list, the playing view (health, whose turn, messages, End turn / Attack nearest / Follow
  host / Walk to... / Leave). Tested both sides against scripted peers at 2560x720 (Small) and 5120x1440 (Huge).
- Co-op 0.3.1: a "Join a Game" button on the main menu (Works' MainMenu.AddButton) asks the address and opens the
  Co-op window over the menu: joining, choosing and playing work without loading a save (tested against a scripted
  host). The address box didn't accept `.` or `:` before (Works' Ui.Ask now takes extra characters).
- Works fix found on the way: HUD parts the player had placed were only reserved when the stacking reached them, so
  a later-stacked one (the Layout button) could end up on top of another (fixed inside Works' HUD stacking).

## Step 3 so far (2026-11-11, Co-op 0.4): the joiner in the host's world

- When a joiner's character enters (and when the host changes zone), the host saves ("coop-host", Works'
  SaveGames.SaveNow: cnk.arg) and sends the save's files; the joiner writes them as "coop-join" and loads it
  (SaveGames.Load). In combat the game doesn't save: the world goes when the fight ends.
- The joiner's world is frozen (Works' Simulation.Frozen: ix.a and crp.aho skipped). The host sends every character's
  position, facing, health and death 10 times a second (only changes), matched by the game's entity id (cae.qe(),
  kept in saves); co-op characters (and characters spawned after the save) are spawned on the joiner from the
  host's SPAWN line. The joiner's camera follows their character (Camera.Follow).
- The joiner's clicks (Works' Simulation.PlayerOrdering, tf.lj) go to the host: walk -> GO x y, attack -> ATTACKID
  <key>; other orders (talk, use, abilities, exits) are refused for now.
- Tested with two test copies: join from the main menu, world sent (6 files, 835 KB) and loaded in ~1 s, both games
  showing the same room and positions; walking out of combat and in combat on its turn; End turn from the joiner;
  turns going round. Not yet: attacking by clicking an enemy (the spawned Rathounds weren't drawn on either side),
  walking animation (positions jump 10 times a second), doors/containers/items, the joiner's HUD (it still shows
  the host's character), zone changes.

## Step 3, round 1 (2026-11-11, Co-op 0.5)

- Walking: the host sends WALK <key> <tile> when a character's walk order changes (Character.WalkTarget: the current
  djk's tile); the joiner's copy walks there itself, so it moves with the game's own animation and speed. The frozen
  world now runs walking only (Simulation.Frozen: ix.a runs em1 / qy / bpr / dnf / bsz, nothing else). Positions
  only snap when the copy is more than 3 tiles off or stands still somewhere else. Measured: Claude's position on
  the joiner went 31.7 -> 32.3 -> 33.4 -> 34 over a second, the walking frame showing.
- Attacking by clicking an enemy: works (hit for 27, both sides told).
- Deaths: World's character lists skip the dead, so the host remembers what it sent and sends DEAD / GONE.
- Doors: the host sends DOOR <id> <0|1> on change; the joiner sets it (Door.IsOpen: b0e.d, passability too).
  Clicking a door, lever, container... sends USE <id>; the host's character walks there and uses it
  (Character.UseObject: ale.b, as the player's click). Locked doors are refused with a message. Containers open
  for the host's NPC without a window; the joiner doesn't see their contents yet.
- Exits: clicking an exit sends EXIT x y; the host's character walks there and takes it (Character.TakeExitAt:
  ale.a(tile, trigger), as the player's click). The game then changes zone for everyone (a0l.a starts ChangeZone
  for any character); joined characters are spawned next to the host and the world is sent again. Tested: cc-res
  -> cc_ph, the joiner reloaded in 2 s.
- Seen: a co-op character walking a long way through corridors as an NPC got stuck on the host (both copies agreed
  on where); its health resets when it's spawned again in a new zone.

## Step 3, round 2 (2026-11-12, Co-op 0.6-0.7)

Decided with the player: co-op characters are made in the game's own creation screen; the host keeps playing while a
joiner makes theirs (they only enter once it's done); conversations don't interrupt the host.
- **Characters:** New character... (on the main menu) starts the game's New Game on the joiner's machine (rules,
  creation; Session.StartNewGame); when that game's first zone loads, the player is exported (.char) and sent (NEW name
  sheet); the joiner then loads the host's world. The host builds it as the game builds the player
  (World.SpawnFromCharacterFile), keeps the sheet (base64) in its save data with the record, and exports it again on
  save, on leaving a zone, before taking an exit, and every 5 s out of combat when level, XP or items changed (the
  bytes change constantly: fog of war, clocks). A taken name (an import keeps its name) is numbered. Tested end to
  end (Import used for speed).
- **The joiner's HUD:** the joiner's copy builds the character from the same sheet and makes it its player
  (Session.MakePlayer): portrait, health, inventory, quick bar are theirs. A new sheet rebuilds the body there.
- **Conversations:** a click on an NPC sends TALK; the host's character-for-the-joiner walks there and the game runs
  the conversation with the joiner's sheet answering the checks (Works' TalkAs), hidden on the host, the host not
  paused; lines and answers go to the joiner's Conversation window. Tested with Jyles (cc-res): his greeting, five
  answers, an answer and his reply. Barter from a conversation would open on the host: not handled yet.
  (Since the shared shop: it opens for everyone, the starter included; tested Dec 10.)
- **Looting:** opening a container sends its contents (the host's loot window cancelled); the joiner's Loot window
  takes one or all into their own bag. Tested: SGS Credits x200 from a desk reached the joiner's bag.
- **Combat:** the game brings the player's whole side into a fight; a joined character with no enemy in the fight
  within 14 tiles that hasn't attacked or been attacked is taken out (Combat.Leave) and walks in real time; it joins
  (Combat.Join) when one comes within sight or it fights. Tested: 17 tiles away it stayed out and walked during the
  fight, and joined when walked up to it.
- **Walking fixed:** two bodies' footprints stop a walk for good (bpr.fr); controlled characters now pass the player
  and each other (Works). Before, a co-op character next to the host couldn't walk past them.
- **Party rules (Works):** Party.NeedTogether for entering a zone / a conversation / an object; Exits.Disable. Co-op
  adds joined characters to Party.Members. Tested: an exit off refused; travel refused while a member was far away.

## Enemy targeting (Co-op 1.11, 2026-11-13)

- Bug: after the first save while a player character was in the world (and the world is saved for every join),
  enemies stopped starting fights. Works' internal Adopt (which takes over a character as a placement) made a Placement
  with the default Friendly = true, so putting the character back after the save made it passive and neutral. Adopting
  now leaves the character as it is.
- Enemies go for joined players as for the host (tested: a Rathound next to Mira targeted and bit her).
- Bug: every co-op body had the player's own entity id (the game builds player bodies with one fixed id, aju.a).
  The game keys AI memory, targets and entity references by that id, so an enemy that noticed one player could never
  notice the other. Works' SpawnFromCharacterFile now gives each body a new id (the host's player keeps the fixed one,
  which the game's scripts look the player up by). On a joiner the host's body keeps it and the joiner's own gets a new
  one: its world is frozen, so no script there looks for its player.
- A downed player is left out of an enemy's choice (Works' Ai.IgnoresTarget): the game's own rules pick among the rest
  (detected, hostile, nearest, in sight first). Enemies after them drop them (Ai.SetCurrentTarget) and anything aimed
  at someone downed is called off (Ai.Acting). Tested: the Rathound noticed both players; Mira downed, it turned on
  the host. (An earlier version sent enemies to the nearest standing player, which skipped detection.)
- `works.memory <npc>`: whom an NPC has noticed, and its target.
- A downed joiner no longer gets "Your turn".
- Status effects mirrored to joiners also wear off there (tested: a stun, then Second Wind, then nothing, both sides).

## Lighter sheet updates (Co-op 1.10, 2026-11-12)

- A changed sheet (items, XP, level) is swapped into the existing body (Works' Character.ReplaceSheet: the provider
  gets the new sheet, its Uid kept) on the host and for other players' characters on joiners, instead of a new body.
  A joiner's own character still gets a new body (swapping the local player's sheet in place left the HUD portrait
  and Works' bag view on the old one). Tested: the joiner put a hypo on its belt; the host took the sheet in place.
- Fixed on the way: the first sheet-change check recorded a starting point lazily, so a change made right after
  joining was never sent; the starting point is now recorded when the character enters.

## Status effects, mod buttons (Co-op 1.9, 2026-11-12)

- NPCs' status effects (stunned, burning...) mirror to joiners (FX <key> <codes>): applied or removed on the copy.
  Tested: Waylon stunned on the host, stunned on the joiner.
- Mod buttons (Works' Ui.Button) clicked on a joiner's machine whose handler was refused a world change are forwarded
  (Simulation.ButtonNeedsTheRealGame); the host clicks its own button of that mod with that text (Ui.PressButton), as the
  joiner. A button's click now runs as its mod (ModScope), which is also how the refusal is told apart. Works for
  buttons on screen on both machines (a mod's HUD buttons); one only in a joiner's window can't be found on the host
  (they're told). Tested with a HUD button giving 7 coins: refused on the joiner, given on the host as Mira.

## Classic XP, level-ups, rejoining mid-fight (Co-op 1.8, 2026-11-12)

- Tested in a new Classic-XP game made in the test copy (New Game, Classic, the imported character, intro skipped):
  Mira killed a Rathound: "XP 70 earned by Mira, 35 to each other player (50%)"; her XP 70, the host's 35. The game
  gives kill XP to the host's player; Co-op moves it to the killer.
- Level-up: Mira given 3000 XP on the host; on the joiner's machine the game's level-up screen (Level 2) opened from
  her character screen; her sheet came back at level 2 and the host's mods heard "Mira reached level 2" as her.
- Rejoining (or joining) during a fight: the world is now saved and sent during the fight too (the game's "may save"
  is a rule for the player's saves; cnk.arg works in a fight). Tested: left and rejoined mid-fight, the world came at
  once ("asd's turn").

## Corpses and hostility (Co-op 1.7, 2026-11-12)

- Deaths now play out on joiners (the frozen world also runs the dying action d3q, the body's fade ad6 and removal
  c7), so the game's corpse appears there too. A corpse is a new entity on each machine (different ids): a joiner's
  use sends the object's tile as well, and the host falls back to the container on that tile. Tested: a JKK
  Gunslinger killed on the host; the joiner opened its own copy of the corpse and got the host's corpse's 9 items.
- Found on the way: Works skipped mod placements on copies, which also blocked Co-op's own mirroring of spawned
  characters (fixed: skipped only outside the copy's own changes, `Simulation.Apply`).
- Hostility mirrors (POS carries hostile/neutral): an NPC turning on the players on the host does so on joiners, so
  their click attacks rather than talks. Tested with Waylon.

## Death (Co-op 1.6, 2026-11-12)

Decided with the player: the host chooses the rule when hosting; the host's character follows the same rule; game
over only when every player is down or dead, or the host is out and nobody else is playing (the last joiner leaving
ends it).
- Rules: **Get up after the fight** (downed at 1 health, incapacitated; up at a third of their health when the fight
  ends, or after a moment outside a fight), **Others revive them** (Revive in the Co-op window next to them; in a fight
  it takes the reviver's turn), **Dead for good** (as single player; a joined player chooses or makes another).
- Measured: every death goes through efk.a(cwt, cru, bool); the game over is dgz.cr(f8), which ends the game for any
  death in the player's faction (a co-op character's death would have ended it). Works: Combat.Dying
  (cancellable, left at 1 health), GameEvents.GameEnding (cancellable), Session.EndGame (dka.y()).
- Tested each: rule 0 Mira downed and back up; rule 1 the host revived her; rule 2 she died, the game went on and the
  joiner got the character list without her; the host downed and back up at 30/90 while the joiner played; both
  down under rule 1: the game's death screen.
- Also: a "Your turn" floating line for joiners and everyone's health in the Co-op window (PARTY).

## Abilities and items (Co-op 1.5, 2026-11-12)

- A joiner's ability or item use (a psi power, a feat's ability, a hypo, a grenade, a toggle like stealth: the game's
  du / e06 orders) is cancelled on their machine and sent (ABILITY <capability type> <item id> <target>); the host
  builds the same ability for their character as the game's AI does (Works' Character.UseAbility: ecf.a with the
  character's own invoker, cp.b / cp.a), so their own skills, AP and cooldowns apply. Weapon swap (SWAP) and reload
  (RELOAD) likewise. Tested: a health hypo used from the joiner's inventory healed Mira 42 -> 90 on the host; a frag
  grenade thrown by Mira hit a Rathound four times. The game's own rule holds: grenades are thrown from the belt.
- Works fix: a HUD part could end up under another after a HUD rebuild (HUD Layout put its button back at the saved
  place after the stack was worked out): the stack is worked out again after PartAdded handlers. Seen as the joiner's
  Co-op button vanishing after their character was rebuilt.

## Saving and loading (Co-op 1.4, 2026-11-12)

- A save keeps every co-op character (Co-op's save data next to it): name, sheet, zone and tile (written on every save).
- The host loading a save (or starting a new game) while hosting keeps everyone connected: each connected player's
  character as that save has it (its sheet, its place) is placed where it was saved if the host is in that zone, else
  next to the host; a save that never had them puts them next to the host (with the character they had). Then the
  world goes to everyone again. Tested: saved with Mira at 34,21, moved her to 29,24, quickloaded: back at 34,21; loaded
  an older save without her: next to the host (31,23).

## Other mods in co-op (Co-op 1.1, 2026-11-12)

Goal (the player's): as many mods as possible work in co-op without being written for it, and co-op mods can be built
on top of Co-op.
- **Unaware mods.** Mods run on the host (the real game); joiners see the result through the mirror; on a joiner's
  machine Works refuses world changes (Simulation.IsMirror), so nothing appears that only one machine has.
- **The acting player (Works, `Party.Acting` / `Party.As`).** While a party member does something, `World.Player` is
  that member for mods' handlers: using an object (bim.a, so OnUse, Containers.Opening, Containers.ItemTaking...), taking from a
  container, items going into their bag (Inventory.ItemAdded), XP they gain (Progression.XpGained), their
  conversation (TalkAs already swaps the sheet). Tested with handlers written for single player: "Mira opens Desk",
  "Mira got SGS Credits x200", "asd gained 40 XP" then "Mira gained 20 XP".
- **Popups on the right screen (Works' PlayerScreens, Co-op 1.2).** Ui.Ask / AskNumber / Confirm / Choose and
  Notify.Log go to the acting player's screen (or one named with Party.As); a multiplayer mod provides the screens
  (IPlayerScreens: Co-op sends POPUP to that joiner, the answer comes back and the callback runs on the host as that
  player). Tested with an unaware Containers.Opening handler asking "Search the Desk?": shown on Mira's player's screen
  only, "Yes" there ran the callback on the host with World.Player = Mira.
- **Keys and windows (Co-op 1.3).** A mod's key pressed on a joiner's machine runs there (a window it opens shows
  there, built from the mirrored world). If the handler tried to change the world (Works refused it on the copy) the
  key goes to the host (Simulation.KeyNeedsTheRealGame), which runs that mod's Update handlers once with the key pressed and
  the joiner's character as World.Player (Keybinds.Replay). On the host, a mod window for a player on another machine
  isn't opened (Ui.Window returns null, as with no HUD). Tested: Minimap's key stayed local; a test key giving 7 coins
  and opening a window: refused + window on the joiner, then on the host coins given and no window, the coins in the
  joiner's bag.
- **Level-ups:** spent on the joiner's own character screen; when their sheet comes back with a higher level the host
  raises Progression.LeveledUp as them (Party.RaiseLevelUp). Not seen in game yet.
- **Still not covered (at Co-op 1.1):** mod buttons (Ui.Button) clicked on a joiner's machine that change the world:
  refused there, not forwarded (forwarded since Co-op 1.9, see "Status effects, mod buttons"); level-ups happen on
  the joiner's screen (Progression.LeveledUp doesn't fire on the host). World.Player is not changed outside an action: HUD mods, minimaps and windows
  mean "this screen's player".
- **Building on Co-op.** Co-op's rules can each be switched off by a mod doing it its own way (CoopApi):
  TravelTogether, EveryoneListens, ConversationsPause, SharesXp; plus IsMirror, PlayerOf, CharacterOf, SendWorld,
  host options, mod messages. Tested: with TravelTogether off (from WorksTest) the host left alone.

## Co-op 1.0: the bare minimum (decided 2026-11-12)

The player split the work: Co-op is plain multiplayer that keeps the game's own rules, and anything that bends them
becomes a separate mod later, built on APIs (Works' and Co-op's).
- **Conversations:** whoever clicks talks and answers; every other player listens (a read-only Conversation window
  following each line, "<name> is talking"; the host sees a joiner's conversation the same way). The game pauses, as
  for any conversation. Works: Dialogs.LineShown (every line of any conversation, with who holds it),
  TalkAs.Talk(..., pause), Character.TalkTo. Tested both ways with Jyles.
- **Travel:** the group travels together: an exit is taken only with every player within 10 tiles of whoever takes
  it (Works' Party.NeedTogether while hosting); refused with a message otherwise. Tested both ways. No separate zones.
- **Combat:** the whole zone, as the game does it: every player takes their turns. (The 8 s auto-pass is gone.)
- **Hosting options:** Host this game... opens a window with Shared XP (the % of what any player earns that each other
  player also gets, 0-100, default 100) and any other mod's options; values remembered. Tested: 50 % gave the joiner
  50 of the host's 100.
- **Co-op's API** (Mods.Api<CoopApi>("Coop") or Mods.Call): IsHosting / IsJoined, Players, PlayerJoined / PlayerLeft,
  XpShare, AddHostOption / AddHostChoice / HostOption, and a mod's own messages (Handle, SendTo, SendToAll,
  SendToHost). Tested from WorksTest by Mods.Call: an option on the Host window, a message to the host and its reply.
- **Left for later mods** (their Works pieces stay: Zones.Export/Import, Variables.Snapshot, WorldMap.Add,
  Combat.Join/Leave, TalkAs, Zones.Leaving, Simulation.IsMirror): players in different zones, fights that
  aren't the whole zone, a campaign mod with separate conversations, other XP rules. The separate-zones code and the
  four XP modes were removed from Co-op (they're in git history: Co-op 0.8-0.11).

## Round 3 (2026-11-12, Co-op 0.8-0.9; separate zones and XP modes since moved out): built from the design below

- **Fights, as the game does them (decided 2026-11-12):** traced in the decompile: nobody "joins" a fight. Every
  character with an AI is registered with the combat manager when it becomes active (amc.mx -> crp.ahx), and a fight
  makes the whole zone turn-based with all of them in the turn order (allies, pets, the player); an ally with nothing
  to do passes its turn (its AI's combat step). A fight ends only when no hostile combatant has detected the player
  (crp.ahs), checked when the player ends a turn. Detection is the vision sensor's (cn8.abj): the other's tile in the
  observer's field of view and within its real SightRange. The field of view itself is wider (an NPC's is at least
  10 tiles, aju.w; the player's SightRange + 2), which is why a Rathound (sight 8) "saw" a tile 10 away.
  So co-op characters are always in the turn order, can't walk in real time during a fight anywhere in the zone
  (nobody can), and a fight doesn't end while an enemy has detected any party member (Works: the game's check extended
  to Party.Members). A joined character not involved (no enemy sees it and it sees none, by the sensor's rule, and it
  hasn't fought) gets its turn but it passes after 8 s unless its player does something; involved, it's an ordinary
  turn. Tested both: far away (21 tiles) the turns passed; next to the host the turns were its player's.
  Earlier versions (taking characters out of the fight so they walk in real time; a distance; the AI's memory, which
  knows of characters far out of sight once a fight starts) are gone.
- **To think through (the player: "potentially has huge ramifications"):** fights that aren't the whole zone (players
  far from a fight playing in real time) would need the game's single turn order split; until then the whole zone
  goes turn-based, as in single player.
- **Trading:** a conversation's trade opens on the joiner's machine (their character, their money, the merchant's
  stock packed and sent); on closing, the merchant's stock and the joiner's sheet go back. Tested: a throwing net
  blueprint bought, 500 -> 458 charons. A mod's spawned merchant gets its store on the joiner too.
- **The joiner's own changes:** equipping, using, dropping on the joiner (level, XP, bag or gear changed) sends their
  sheet; the host rebuilds the character from it (keeping its own health).
- **Experience:** chosen with Host this game...: everyone in full / full if nearby (20 tiles) / split / only who earned
  it (a joined character's kill: the game gives kill XP to the host's player, Co-op moves it to the killer); oddities:
  the same, or only the finder. Each mode tested with 100 XP; kill credit and oddities not seen in game (the saves
  used have no Classic-system kill XP).
- **Conversations:** a joiner leaving or closing the Conversation window ends it on the host.
- **Other mods on joiners:** Works refuses their world changes (Simulation.IsMirror). Tested: a spawn refused.
- **Players in different zones:** as designed below (CoopZones.cs). Tested in cc-res / cc_ph: a joiner taking an exit
  alone ran cc_ph on their machine; variables both ways; walking back in rejoined (placed by the host, a mirror
  again); the host leaving with the joiner far away left them running cc-res (saved and sent first), and coming back
  had it handed over (263 KB). World map: each side's map outlines the other players' zones in blue.
- Not done: more than one joiner apart in the same zone (refused instead), travelling characters (glent) with a
  handed-over zone, scripts on zone entry meant for "the player" on a joiner's machine, a joiner's machine crashing
  while apart (up to 60 s of their zone lost).

## Players in different zones (asked 2026-11-12; designed, then built: round 3)

The player wants players free to be in different zones, the world map showing where *your* character is, and an API
to make some zones (and some conversations or objects) need everyone together (the last part is built: Party.NeedTogether).

**The limit:** a game process has one live zone (c1a); the others are stored. So whoever is alone in a zone must
simulate it on their own machine.

**What the game makes possible (measured in the decompile, 2026-11-12):**
- A stored zone is exactly three compressed blobs in the in-memory bulk storage (`bmg`'s static `ccc`), under
  `lmaps\<zoneId>`: `_L1.uzl` (doq: its layer state), `.uzdm` (l8), `.ap` (az0: pending actions and
  ElapsedZoneTime), written by `bl1.yp(loc, zone, leaving)` (also callable while staying: `d6f.arr(false)`), read back
  when the zone loads (`bl1.a(id, out doq)` over the static map). Raw access: `ccc.d(name)` / `ccc.a(name, bytes,
  ...)` / `ccc.e(name)`. So a zone can be taken out of one game and put into another.
- Characters that travel between zones (`cka`) are stored apart, `glent\<id>.*`, indexed (with their zone) in
  `cyt.b()`: a handoff carries those too.
- Global state lives in the game state cyt: variables `cyt.r()` (a PropertyCollection), quests `cyt.t()` (active,
  completed, failed), notes `cyt.w()`, factions `cyt.ac()`, explored places `cyt.z()` / transitions, times `cyt.p()` /
  `cyt.o()`, delayed events, pending per-zone actions. No built-in diff: compare those collections.
- The world map shows `cyt.c().b()` (the current zone): a joiner simulating their own zone sees themselves there
  naturally. Showing other players' zones too: a postfix on the map drawing (`eg0.a(e5q, d69)`) can outline more nodes.

**The design:**
1. **Zone owners.** The host owns its zone. A joiner who takes an exit alone (no Party rule against it) becomes the
   owner of the zone they enter: the host takes their character out of its zone, sends the target zone's three
   blobs (and its travelling characters) plus the current global state, and the joiner's game unfreezes and travels
   there itself (World.Travel), with their own character as the player (already the case).
2. **Global state flows to the host.** The owner of a zone sends changes to global variables, quests, notes,
   factions and explored places (a diff every few seconds); the host applies them, and forwards them to everyone.
   The host's own changes go out the same way. (Conflicts are unlikely: a quest step happens in one zone.)
3. **Handing a zone back.** When its owner leaves it, or the host (or another player) wants to enter it, the owner
   stores it (`arr(false)`), sends the blobs to the host, which replaces its stored copy (`ccc.a`), and the one
   entering gets it from the host. Two players in one zone: the first one there owns it and the other mirrors it
   (the mirror code, generalised: today only the host can be the source).
4. **Saving.** Only the host saves, so before a save it asks every owner for their zone and the global diff
   (asynchronous: the save waits a moment, or saves what it has and the next save catches up).
5. **The world map.** Each machine shows its own player's zone (as the game does); the host also outlines the
   joiners' zones, and each joiner the others' (the eg0 postfix).
6. **Works APIs this needs (first estimate; separate zones were later taken out of Co-op):** storing, exporting and
   importing a zone, a snapshot / diff / apply of the global state, and outlining a zone on the world map. What
   exists in Works now: `Zones.Export(zoneId)` / `Zones.Import(data)` and `WorldMap.Add` (both built for Co-op).
- Risks: saves (an imported zone must stay loadable by the stock game: the blobs are the game's own format, so they
  should); scripts that run on zone entry for "the player" running on the joiner's machine; merchants (stored with
  their zone, so they move with it).

## Same mods for everyone; Co-op first (Nov 2026)

- **Which mods must match.** A mod.json says `"multiplayer": "client"` when it only changes this player's own screen
  (Minimap, HUD Layout, Movable Windows, Quest Tracker, Scanner, Status Board, Wall Vision...); the default
  `"both"` means every player needs it at the same version. HELLO carries the joiner's "both" mods (`Mods.Running(true)`,
  id@version); the host compares with its own (`Mods.Differences`) and refuses with what differs ("only the host has:
  Grudges 1.0.0; other versions: Fair Trade 9.9.9 / 1.0.0"), and tells the host. Like tModLoader's mod sides and
  Minecraft Forge's network check; there's no download of missing mods.
- **Order.** Co-op's handlers that decide for everyone (a joiner's orders, deaths and game over, downed players not
  targeted, looting and trading) use `HookOrder.First`, so other mods see their result (e.g. an event already
  cancelled) wherever Co-op is in the load order. Order isn't compared between players: everything that counts
  (fights, trades, prices, the world) happens on the host, with the host's order; a joiner's world is a mirror where
  Works refuses changes, so a joiner's own order only affects its client-side mods.
- **Co-op's saves.** "coop-host" (written to send the world) is deleted once read, "coop-join" once loaded, so
  neither shows in Load Game (`SaveGames.Delete`).

## Making other mods work in co-op

What the player asked: Co-op should replace Works' calls so other mods work in multiplayer as long as Co-op loads
first. What that can and can't mean:
- **Mods run on the host.** The host's game is the real one: a mod's handlers there change the real world, and the
  joiners see the result through the mirror (positions, health, doors, items in their bag through the sheet). A
  joiner's copy is frozen and gets overwritten: mods there should only show things, never change the world (a spawn
  there would be a ghost only that joiner sees).
- **"The player" vs "the players".** A mod that gives the player an item, heals the player or checks the player's
  skill means one character. Works now has `Party.Members` (the player + co-op characters): a mod written against it
  works in co-op without knowing about Co-op. Co-op fills it.
- **Next steps, as planned then (since built, see "Other mods in co-op"):** (1) a Works flag for "this game is a
  mirror" so Works' world-changing calls (Spawn, Place, Inventory.Add, Variables...) do nothing on joiners unless the
  mirror itself makes them (`Simulation.IsMirror`); (2) Works events that are about the player (Inventory.ItemAdded,
  LevelUp, Equipped...) also raised for party members (`Party.Acting`: `World.Player` is the acting member during
  their action); (3) mod UI (popups) that a joiner's action triggers on the host shown on that joiner instead
  (`PlayerScreens`). Patching Works itself from Co-op (Harmony on Works' methods) would have worked for (1), but the
  flag is cleaner and keeps Works the one place that knows.

## Plan

1. (done, see above) Spike, no network: in the host's game, a second character controlled by console commands (walk, attack on its
   combat turn instead of the AI, use, talk). Answers question 5 and most of the "second controllable character" API.
2. Networking basics (in the mod): host and join between two copies (two test copies on this machine), a character list, and
   the joiner's commands moving their character on the host.
3. The client view (replication), the hardest part.
4. Then the open questions above, one at a time.

## Playing through Steam (Nov 23)

- **GOG: dropped for now (Nov 24).** Galaxy lobbies/P2P were written (commit 1a166bf) but never run: no GOG copy
  here, they need the GOG Galaxy app running (most Linux GOG players use Heroic/Lutris without it), and no co-op mod
  we found uses Galaxy (RimWorld Multiplayer: GOG copies use LAN / direct connect only). GOG players join by address.
  Works' `Online` stays store-neutral, so it could come back.

- **Works' `Online`**: the store the game is signed in to (Steam only, see below). Friends-only lobbies,
  reliable messages of any length (parts of 256 KB, joined on arrival) relayed by the store, the friends hosting,
  the store's invite dialog, and invites accepted in the store's friends list / overlay (`InviteAccepted`, also when
  Steam starts the game with `+connect_lobby`). All on the game's thread (polled from the helper every frame while in
  a lobby, once a second otherwise).
- **Helper** (UnderrailSteamHost.exe, src/SteamHost/OnlineHost.cs): Steam through the game's 2014 steam_api.dll by
  vtable (SteamMatchMaking009, SteamNetworking005, SteamFriends014, SteamUser017, SteamUtils006; layouts from those
  versions' headers). Wine Mono can't call thiscall through a delegate (the helper died on the first call), so each
  method is called through a 10-byte stub (stdcall in, `this` into ECX). Call results (lobby made / entered) polled
  through ISteamUtils; callbacks (member joined/left, invites, P2P session requests) read from the Steam client's
  queue (steamclient's `Steam_BGetCallback`).
- **Co-op**: a lobby opened from the main menu also makes a store lobby (its size: the game's players), so friends see
  it in Join a Game (the window lists friends hosting; "By address..." for the old way) or join from their friends
  list; the host's Co-op window has "Invite friends...". Store players are `OnlinePeer`s beside the TCP ones (one
  packet per frame per player: the frame's lines). `coop.join online:<lobby>`, `coop.join friend [name]`,
  `coop.friends`, `coop.online`.
- **Tested**: real Steam with one account (signed in, lobby made, members, a message and a 700 KB one to myself,
  joining a closed lobby answered "no longer exists"; `works.online`); Co-op end to end through Works' test store
  (`UNDERRAILWORKS_TEST_STORE`: lobbies and messages as files; tools/smoketest/coop-online.sh, 13 checks).
  **Not yet:** two Steam accounts (another player joining for real: member callbacks, P2P between two people, the
  friends list, the overlay invite under Proton).
