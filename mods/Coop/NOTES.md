# Co-op: notes for whoever works on it next (person or AI)

What the code doesn't say: the rules the owner set (as the player), decisions and why, things measured, traps. The design
history and test results are in `docs/internal/multiplayer-design.md`; read that for the long story. Keep this file short and current:
add a rule when the player gives one, fix a line when it stops being true.

## Rules from the player

- **Co-op may hold game internals; multiplayer plumbing lives here, not in Works** (Dec 11 2026). The owner: "Co-op
  would have to have some internal code, it makes sense. It can override Works APIs too to make them function better
  in co-op so if other mods use those APIs they get working in co-op. I can imagine we might find some new APIs that
  might work well for Works, let's keep it all to Co-op now and promote it later if it's good." So Co-op (only Co-op:
  other mods keep to Works' API) uses the game's scrambled names, Harmony patches and direct game calls where it needs
  them (`CoopGame.cs`, `CoopCopies.cs`: internal, not an API for other mods; its own Harmony id "mod.Coop"; it builds
  against the game, `GAME_MODS` in tools/modbuild.sh). It may also override Works' APIs so other mods using them work
  in co-op (`CoopWorks.cs`, since Dec 14: Harmony prefixes on a few of Works' public methods for joiners' popups and
  buttons; everything else through Works' public members, no reflection into Works). New multiplayer plumbing
  goes here (and Works never names or knows Co-op: API-RULES.md, "General, not shaped by one mod"; what Co-op needs
  from Works becomes a small general public member there, never reflection into Works' internals:
  `tools/check-decoupling.sh` fails the build on it); a piece moves to Works only by a deliberate promotion (the works-api-change skill), once it has proved
  itself. docs/internal/multiplayer-design.md, "Co-op's own game code" and "More plumbing out of Works".
- **The host is the protagonist.** One world, the host's. Conversations, skill checks, the shared bag and the story go
  through the host's character; joiners suggest (vote), the host decides. Leniency only where it can never block
  content.
- **Host and joiner UI line up where it makes sense.** The same window shape, sections in the same order, buttons in
  the same places (your character's action under the players table, settings beside their heading, the leave/cancel
  button bottom right). Both lobbies are built by one layout (`CoopLobbyView.cs`, `BuildLobbyWindow`): change it there,
  not in one side only. Anything new shown on both sides should come from one builder too.
- **One builder for anything both sides show; the game's own window where the game has one.** Lobby, in-game Co-op
  window, players table: shared builders (`CoopLobbyView.cs`, `CoopPlayersUi.cs`). Looting, trading, conversations:
  the joiner gets the game's real window fed from the host's state, not a recreation, so it's "like the real game".
- **Each player has a colour, used everywhere they show** (`CoopColors.cs`): the host the game's own player colour
  (gold, Tab), then pink, turquoise, violet (clear of the game's attitude colours and its orange UI). Tab outline,
  minimap dot (Works' `Character.SetOutlineColor`), name in the lobby, in votes (`Text.Colored`).
- **Joiners see what the host sees.** A conversation looks the same for everyone (the game's own window on every
  screen, built from the host's line: `CoopTalk.cs`), the camera in a conversation is the host's, and it opens on
  whoever started the conversation (a joiner's click, or a member who set off its trigger).
- **Forced movement moves all players, wherever they are.** When the game's scripts move the host's character other
  than by its own walking (a ladder, a lift, a conversation's or cutscene's "place the player at"), every other
  player's character is brought onto free tiles next to it: downed ones too, dead ones not (`CoopTogether.cs`).
  Travel is the same rule: a script that sends the host's character to a zone takes everyone, however far apart;
  only an exit walked onto still needs everyone within 10 tiles.
- **Gather on combat.** When any fight starts, every player's character farther than 10 tiles (`GatherTiles`) from
  the player it started on (whoever attacked or was attacked or spotted first; the host's character if it is
  involved, else that joiner, and then the host's character goes to them) is brought next to that player, on the
  side away from the enemies. Players within the radius stay where they are. **Not on conversations** (rejected:
  too annoying).
- **Nothing moves during a conversation.** The game pauses for one in single player; in co-op joiners' orders are
  refused while it's open (a stray step could start a fight).
- **A player's character walks by its own player's "Automatically open doors"** (Dec 14 2026). A joined character's
  walk leads through closed doors only when its joiner's own game option is on (off: closed doors block the way, as
  for the player in single player); the host's character follows the host's option. Every machine paths every
  player's character the same way, so no copy opens a door the host's world doesn't.
- **The host's menus don't pause the world** (Dec 14 2026). While a joiner is in the world, the host's Escape menu
  (with Save, Load and Options opened from it), character sheet, help screen and split popup leave the simulation
  running for everyone; enemies can attack the host's character meanwhile (accepted). Still as in single player: a
  conversation (the rule above), the death screen, loading, zone changes, a save being written, and everything when
  nobody is joined (`CoopPause.cs`).
- **Windows fit any resolution and interface size** (Works' UI rules, `docs/UI.md`); every window is checked by Works
  ("ui: window ... fits" in the log). Keep a window's width; put buttons where they belong instead of widening it.
- **Players' names:** a store name (Steam), else "Player"; the same name again gets "(2)", "(3)" (`UniqueName`).
- **Co-op saves live in `Saves\Co-op Saves`** (inside Saves: Steam Cloud keeps them, Load Game skips the folder).
- **Importing characters is off in co-op** (another game's or another mod set's items and stats might not exist here).
- **GOG multiplayer is out for now** (Galaxy needs its app, which Linux GOG players lack; untested). GOG players join by
  address.

## Things measured (don't redo)

- **Never save before a zone's first game update.** A save at any step of the arrival workflow, or one frame after,
  stops what the zone starts on entry (a new game's intro never opened). Co-op sends the world on Works'
  `GameEvents.ZoneSettled` (the first game update after arrival). Details: `docs/internal/multiplayer-design.md`, "The intro".
- **A joiner's game is a copy** (`Simulation.IsMirror`): it runs no map triggers and starts no conversations of its
  own (Works refuses both); Co-op's own view of the host's conversation goes through `Simulation.Apply`.
- **Making a character the player rebuilds the HUD** (`Session.MakePlayer`): windows and the conversation window go
  with the old one. Open them after; reopen what was open.
- **Ask the game whether a conversation window is up** (`Dialogs.IsShown`); a flag of our own went wrong when a
  window's close event came after the next one opened (the joiner's window closed and never came back).
- **Conversation text goes as the dialog has it** (`TalkLine.RawText`, its `\r\n` kept): the game's narration layout
  needs the `\r` (with `\n` alone a line repeated).
- **Looting is the game's loot window on the joiner's copy of the container** (`CoopLoot.cs`): contents from the
  host, every take/put done on the joiner's screen first, then for real on the host; anything the host refuses puts
  both sides back. Opening an owned container in its owner's sight provokes them: that's the game's own rule (c7j's
  protection mode), for the player too.
- **Any hit wakes an incapacitated character** (the game clears incapacitation on damage): a downed player gets the
  status again after each hit (`CoopDeath.cs`).
- **Scripts that clear a place of characters** (`CoopGame.SpareFromScripts`, CoopParty.cs). The lift rides (Deep Caverns exit lift
  "Dc_ElevatorAscends", "Cv_ElevatorDescends", "Tch_ElevatorDescends") kill every non-player character on their platform
  with the game's script death (no attacker) and remove the objects there, then travel. Other map scripts kill every
  character in a region (or of a faction) the same way: zones tch-lib, tch-ww1, tch-ww4, tch-util1, rkl1-a, a vault's
  rolling rock and a few more map jobs; the same call, so the same safeguard. Measured Dec 10 (`coop-lift.sh`: `coop.scene` (CoopGame.PlayScene) runs the exit lift's scene in
  dc-cve with host, joiner and a neutral worker on the platform): the worker died, the joiner arrived in cv-dc next to
  the host. But the safeguard never ran: Works' Combat.Dying prefix on the same game method ran first, Co-op's downed
  rule cancelled the death and the joiner went down instead (up 6 s after arriving). Fixed in Works: the safeguard's
  prefix runs first and a spared member is never put to Combat.Dying; now "a script would have killed Mira ...
  spared", no down. Not covered: one region in the Tchortist library script also removes every entity on 3 tiles
  (x 2, y 22..24 of its area) from the map without killing, characters included and the player too (no player check);
  a joiner standing there would vanish from the host's world. Not run (zone not reached in a test).
- **Lasting damage on a downed player** (poison, bleeding, burning; gas clouds deal plain hits each turn). Measured Dec
  10 (`coop-down.sh`, a probe with the game's own poison, bleed and burn): each tick is a hit through the game's
  damage, every 5 s outside a fight and at the start of the owner's turn in one; on a downed player its death is
  refused (1 health) and the incapacitation it clears is back in the same frame. Effects run out as in single player.
  Before: out of a fight the player got up 3 s after going down, at a third of their health, and the next tick downed
  them again (seen: 18 s later), over and over until it ran out; at a fight's end the same. Now a downed player
  something hurt gets up only once nothing has for 6 s (longer than the 5 s tick), out of a fight or after it: never
  killed, no repeated downs, no early heal. Getting up out of a fight with nothing on now takes 6 s (was 3).
- **An end-turn from TurnStarted is undone by the game** (it clears "turn ended" after starting the turn); Works makes it
  once the start is over. And the death screen only comes once no action is under way, so `Session.EndGame` ends the
  fight first.
- **Dropping on the ground** (`CoopLoot.cs`, `Mirror.cs`): the game drops into a loot bag on the dropper's tile
  (b3g.yb -> et5.a; one bag per tile, reused; a flotsam crate on water). A joiner's drop is cancelled there
  (Works' Items.Dropping: the item goes back to the bag) and done by the host (DROP -> Containers.DropOnGround); every
  loot bag on the host's ground goes to joiners as BAG with the same id and its items, again when they change. Before
  this, a joiner's drop made a bag on their copy only and the item was gone for good. Empty bags stay as entities on
  both sides (not drawn). The display name ("Stuff") isn't the template ("DroppedItem").
- **Using an item from the inventory** goes to the host (ABILITY); the host's answer is the joiner's whole sheet, which
  rebuilds their character and the HUD: the game windows that were open are opened again.
- **The host makes a joiner's changes** (in progress): a joiner's game doesn't change their own character;
  it sends what the player did and the host does it with the game's own code, acting as that character. Done: moves in
  the inventory window (MOVE: Works' ItemMoves; the host builds the game's inventory window for the joined character
  off screen, makes it the game state's player for the call and runs the game's drop, c69.a: its checks, AP in a fight).
  Measured before: a joiner's copy isn't in the fight, so their equips there were free (the host paid 50 AP for a knife),
  and their whole sheet sent back (MYSHEET) undid the host's own changes (rounds, wear). Since moved too: see below.
- **After a joiner's move the host answers with ITEMS**, not their whole character: their copy sets the bag and slots in
  place (Works' ItemMoves.SetPlaces: the bag keeps its order, a new item takes the cell of one that went, as the game
  does with a swap), so their windows stay open and nothing is rebuilt. Everyone else still gets the SHEET.
- **An off-screen game window disturbs the character's data:** making one subscribes its controls to the bag's and the
  slots' events, which hold one handler/listener each (the bag's m_d), not a list. Measured: the player's open
  inventory went deaf after an off-screen window was made for them; one left subscribed kept the character from being
  saved or exported. Works notes every field of the sheet, bag, gear and slots before making the window and puts them
  back before anything changes (once: a second time would undo the change).
- **Also done the same way:** stack splits (SPLIT: Works' ItemMoves.SplitAs), level-ups (LEVELUP: the
  character screen's rules, Works' PointRules), crafting (CRAFT: the joiner's crafting window picks; Works'
  Crafting.CraftAs runs the recipe's own result, cwp.a, from their bag; CRAFTED empties their window's slots; no
  MYSHEET while that window is open, its slots hold items out of the bag). Reloading by drag is a MOVE.
- **Object state:** the host sends each object's state every 0.5 s (OBJ: switch on/off with the game's own
  toggle, so lights follow; lock locked/open) and objects gone (OBJGONE), per zone (the zone id goes with them: a
  host that moved on doesn't empty the zone a joiner is still in; that bug took the intro's elevator and triggers).
- **Things made during play** (`coop-objects.sh`): a trap or mine laid on the host (by the host's character, a
  joined one, or an NPC), an object a script or a mod adds: the host sends every object that isn't in the save the
  joiner loaded (OBJNEW, its zone, `CoopObject.Snapshot`) and the joiner's game makes a passive copy with the
  same id (`CoopCopies.SpawnCopy`): drawn as on the host (a bear trap's copy and its original gave the same picture), no
  trigger, so it never goes off there; when the host's goes (sprung, disarmed, picked up) OBJGONE finds the copy by
  that id. Loot bags stay BAG's. Packing the entity with the game's serializer had failed (its events reach the live
  map); the copy is built from the entity's plain values (sprites, place, blocking codes, a trap's difficulties).
  A joiner arriving later gets the traps with the host's save (the game saves them) and nothing twice: the baseline is
  what the save held (`coop.sendworld` in the test).
- **Traps are shown to everyone a player knows them for:** the game marks a trap discovered only for its own player (a
  joined character's trap was hidden on the host's screen, and so on the copy). The host shows a trap that any joined
  character knows (laid it, spotted it) to the host's character too (`Trap.Reveal`), and passes on which traps are
  shown (OBJTRAP). An enemy's trap nobody has spotted stays hidden everywhere, as in single player.
- **Traps and mines set off by walking** (`coop-traps.sh`; read in the game: cos.a and its kr per trap kind). The
  game's trap trigger doesn't ask who laid the trap: anyone who steps on it sets it off (only flying creatures, and
  the coil spiders' web for their own faction, are left out); the layer is the attacker. Who knows a trap or shares
  its faction only steers walking around it (the path cost; an NPC treats its own faction's trap as a wall), and a
  click on a trap the player sees is a disarm. Measured in single player: the player's own bear trap and frag mine go
  off on the player (bear trap 36 + bleeding, trapped 15 s; a frag mine killed the player at 90 HP and hurt Waylon,
  who turned hostile), an NPC's on the player, the player's on a neutral NPC (it stayed neutral). In co-op every
  case behaves the same: a joined character walking (their own order, or a real click on a hidden trap's tile) onto
  the host's, their own or an NPC's trap or mine, the host onto a joined character's mine, an NPC onto a joined
  character's trap. On the joiner's screen the copy goes (OBJGONE), the hit is told ("... hit you for N", the
  combat feed) and health follows. One difference was found and fixed in Works: a mine's explosion names "the player"
  for any owner with a player sheet (e5y), so a joined character's mine was the host's ("asd's frag mine", the host
  the attacker); now it is theirs. An explosion's short-lived effect objects (about 50 per frag mine) reach the
  joiner as OBJNEW copies and go with OBJGONE within a second: not looked at on screen.
- **Scenery the map's scripts change in place** (gates, rubble, barriers, a group shown or hidden): the game's jobs
  change an object's tile formation codes (what it blocks: bcy "STFM", a42, a8q, al6), its opacity (an6 "SGV2" and
  others), its frame or its place. The host compares every object's `CoopObject.SceneryState` twice a second
  (1778 objects in Station Alpha level 5: 2 ms; none changed in 10 s of standing) and sends changes (OBJSTATE), set on
  the copy with `SetSceneryState`. Chosen over sending the world again after scripted scenes: a world sent again cost
  1.5-1.9 s (a save on the host, 800-950 KB, a load on the joiner that closes their windows) in the co-op tests' logs,
  and would still miss changes between scenes. A map character a script takes away goes on the copy too (GONE with the
  zone id; before, only Co-op's own spawns were removed there).
- **A joined character on a tile a script makes solid** (measured, `coop-objects.sh`: a bucket under Mira given the
  codes a gate gets, 0,1,2): the game takes the walk order ("walking") but the character doesn't move (still there 6 s
  later); off the tile the same walk went. The host now notices a joined character's walk that hasn't started a second
  after the order and walks it from the nearest free tile next to it (put there first; out of a fight only). Not
  handled: the host's own character there (the game's own case, as in single player), and a fight (no free move then).
  A joiner standing where the map is changing can still cause oddities a script didn't plan for (a scene's walk
  blocked by their body, a gate shutting on them): note it when play-testing.
- **A conversation out of the host's sight** (`coop-talkshop.sh`, Waylon in another room): the game turns the camera
  to whoever speaks (the host's went from the joiner who started it to Waylon, 19.5,1.5, in 5 s). The world view draws
  by the fog of war (the in-game view's shroud mode, by the player's line of sight): an entity never discovered isn't drawn, and a
  character out of sight isn't drawn either. Measured: around Waylon 0 of 145 entities discovered, the screen's world
  part 0,0,0 on both screens for the whole conversation, and the host's camera stayed there after it (black again).
  The game's own cutscenes switch the shroud off while their camera is away and back on after (the Deep Caverns
  lifts do). Co-op does the same: a speaker out of the host's sight (`CoopGame.InSight`; for
  an object's conversation, an undiscovered tile under whoever started it) turns `World.FogOfWar` off until the
  conversation ends, on the host and on every joiner (FOG); after it the host's view goes back to their character
  when the conversation left it more than 10 tiles away. A conversation in sight is untouched (as single player).
- **Test trap:** in the co-op tests both games' cameras were at map x 0 (y the character's) a few seconds after the
  joiner arrived, before any command: the world is black there (nothing discovered) until something centres the view.
  Likely edge scrolling while the mouse still sat in the screen's corner (see the trap below); not looked into further.
- **Monitors:** the game shows a monitor's camera view only to the player (bx4.cr). A joined character's
  use goes to its player (VIEW; Works' Monitors.ViewChanged, Monitors.Show/Close), like conversations go to all.
- **The host's own character** goes to joiners when it changes (HOSTSHEET, every 5 s, out of combat, only with no game
  window open and no conversation: exporting the player closes the game's windows; it broke a deal in the shop test).
- **Lockpicking and hacking** (`coop-locks.sh`): in game you right-click the lockpick or the Haxxor (it becomes
  the cursor), then click the door or container. On a joiner's screen that click is an ability order with the object
  as its target (ABILITY, not USE; a click on something it can't open drops the tool again, as in the game); the host
  runs it as their character (Works' UseAbility: the walk, the 5 s, their skill, the tool's bonus, a lockpick used up,
  5 energy from the Haxxor) and the lock reaches every copy with the objects' state (OBJ). The game tells only its
  own player how an attempt went, so the host passes the outcome on (LOCK; Works' Locks.Attempted and
  LockResult.Outcome) and the joiner's game says it in the game's words and colours: the line in the Chat and Combat
  feeds, the words over the lock. A guarded lock's owners turn hostile.
  - The test save's zone (Station Alpha, level 5) has all of it: mechanical locks (the safe at 11,23: 90; the locker
    at 10,8: 40), electronic ones (the door at 27,19: 50, unguarded), a personal computer at 28,23, a laptop at 17,17,
    the elevator at 25,0. `wt.locks` lists the locks. WorksTest adds 50 to every attempt.
  - **The Haxxor comes empty**, and a fusion cell recharges it by the cell's "recharge item" use aimed at the
    Haxxor in the bag (right-click the cell, the right one of its three uses, then the Haxxor). An ability aimed at
    an item had no target on the host (it ran "on Mira" and used the cell up for nothing): it goes as
    `item:<id>:<code>` now (`CoopGame.OrderTargetItemId`, used by `CoopGame.UseAbilityOnItem`). Dragging the cell onto the Haxxor only swaps their
    places, in single player too.
  - **A copy's locks are set without the map's actions** for "the lock's state changed" (Works' ObjectLock.SetLocked
    in a copy): they ran on the host. None of the test zone's 19 locks has any (`wt.lockjobs`).
- **Terminals** (`coop-locks.sh`): a joiner's click on a computer is a use like any other (USE: their character
  walks there and uses it), and the conversation it opens is the host's, as every conversation: Works opens it for
  the host's character in the joined character's place (`CoopGame.ObjectDialogsAreThePlayers`; the personal
  computer says "Security Scope: asd", with the host's messages), shown to everyone, joiners vote. Before, it opened
  on the host with the joined character as its talker (their messages, their access level, and the dialog's "player"
  not the protagonist). On the joiner's screen it shows under the computer's name, as on the host's (Works'
  Dialogs.Start gives an object its own "interface" actor; it showed as the joiner's character speaking).
- **Barter from a conversation** is the game's start-bartering action on the Barter answer: the conversation ends
  there and the shop opens through the same opening as any shop, so the shared shop covers it (for everyone, the
  joiner who started the conversation included). Measured with Big Bret's dialog (`coop-talkshop.sh`).
- **A joiner leaving or dropping** (`SeatLeftViews`, `ForgetHostViews` in CoopTalk.cs): a conversation is the host's
  whoever started it, so it stays open on the host and goes on; the leaver's vote goes, their shop window stops
  counting (the shop ends when the rest close theirs), and their own game forgets the host's conversation and shop.
  Anything new a joiner can have open or pending on the host needs its line in those two.
- **What moves the player without walking** (read in the game; `coop-together.sh` runs 1 through Works' call and 2 through a real elevator):
  1. The game's "put this character there" (a0l.a with an area and a position; by waypoint name through it): 122
     classes call a0l.a (this and its other overloads), among them ladders (c2r, c56 "FromLadder"), the map action "teleport" (aby), the dialog action
     "move the player to a waypoint" (bjw) and the cutscenes' placements. It calls off what the character was doing.
     Works' `Character.TeleportTo` is the same call.
  2. The zone change (a0l.a with a zone and an entry; the ChangeZone workflow, which saves, unloads and loads **also
     when the destination is the zone you are in**): exit triggers walked onto (b0j to another area of the zone,
     through 1; cdo to another zone), the map's transfer job (be6: lifts, hatches, objects used), a ladder with a
     zone (c2r), `World.Travel`. Everyone arrives with the host as after any travel; Works asked for the group to be
     together for all of these (by its code a lift's conversation was refused with a player far away; not run
     before the change), now only for exits walked onto (Co-op's own rule since Dec 14, CoopTogether.cs). Run:
     Station Alpha's elevator, its answer "Level 1", with Mira 20 tiles from the host's character: both arrive side
     by side in the other zone.
  3. Scripts that write a character's position directly (273 places, mostly NPCs and props). No common call:
     `CoopGame.Teleported` compares each member's place with the update before (more than 3 tiles, or another
     area), which catches 1 and 3 alike. Not seen in a test (no such script in the test zone).
  - A move within one area goes to the joiners as JUMP (their copy puts the character there with its walk called
    off, 14-20 ms after the host's move in the test; their view goes to their own character). A move into another
    area sends them the world again (a copy shows one area; a JUMP there named tiles the copy's area doesn't have
    and failed in the game's placement).
  - A walk ordered with `Character.WalkTo` came back after a teleport (Works orders it again when it stops short):
    `TeleportTo` ends it now.
- **When a fight starts** (crp.ahn; `coop-together.sh`): the game rolls the turn order inside the call that starts
  the fight (each fighter's Initiative + 1..15, plus a bonus for the player's side and, in some states, +100 for the
  one that started it), before
  Works' `Combat.Started`, and where anyone stands plays no part in it. The first turn starts after: 1-170 ms later
  in the test, sometimes in the same frame. Co-op gathers inside `Combat.Started`, so always before the first turn.
  The game names only who started the fight (`CoopGame.CombatInitiator`: the NPC that noticed someone, or the attacker);
  for an NPC, who it started on is its target or whoever it has noticed.
  - **A downed player at a fight's start** stays in the game's turn order (incapacitated, their turns pass, enemies
    leave them alone) and gets up when the fight ends. Co-op brings them along like anyone: left behind they would
    get up alone, far from the group. Dead ones aren't moved.
- **Still open:** see TODO.md.
- **Test trap:** a test game's mouse parked at the screen edge scrolls its camera (`inp.sh move 640 300` first).
- **Test trap:** `wt.put Mira x y` moved nobody from Dec 9 to Dec 10 (a second command of that name, for
  Inventory.Put, was the one that ran; the scripts didn't check the answer). One command does both now.
- **A joiner's copy is put where the host has each character once it stops walking** (#5, `coop-sync.sh`). A POS
  that comes while the copy walks is left to the walk (only a different path, more than 3 tiles off, is set), and the
  host sends a place only when it changes: two characters sent to one tile, the host's stopped short of it, the copy
  walked onto it and stayed there. The last POS (or JUMP) is kept and applied once the copy stops.
- **Each player's action bar is their own** (#3): the game writes the HUD's bar into the save and puts the save's bar
  on the HUD at a load, so every world the host sends brought the host's bar. A joiner's is kept in
  `bars/<character>.bar` (the game's own serializer, the `bau` holder) before a world loads and put back once their
  character is the player again (by name: the body may have just been made again from a new sheet).
- **The game speed is the host's** (#7): Speed Up / Slow Down (d6f.aq6) is local and not saved; a joiner's copy at
  its own speed ran the walks it copies faster than the host's. SPEED sets the copy's; its own keys are refused with
  a word ("the host sets the game speed").
- **An attack's approach stops between tiles, and the game leaves the attacker there** (#4; the player too: measured
  in single player, unarmed, from 20,3 to Waylon: stood at 19.5,2.0 after the blow). Works' settling of controlled
  characters moved the joined character to a tile 0.6 s later: a jump of most of a tile after the blow. Works now
  settles only after a plain walk.
- **A copy runs no actions but walks, so their animation comes as POSE** (#6): a strike, and an attack's approach (a
  walk inside the attack, not a WALK), are drawn through the character's fixed pose (amc's `ap`/`aq`), put back after.
- **A joiner's copy stays frozen while a new world arrives** (#9): WORLD used to unfreeze it for the transfer, and
  the old world's AI ran for those seconds (thousands of errors from security cameras copied there). Between the
  host's zone load and the world being sent, a seat is out of the world (`InWorld` false): nothing of the new zone
  goes to it (its POS made copies of the new zone's cameras in the old world), and its world orders (GO, ATTACK,
  USE, EXIT...) are refused with "wait": a walk clicked in the old zone ran in the new one (#15).
- **What a copy doesn't run, the host sends** (`coop-play.sh`): a door's state comes quietly (DOOR), so the copy plays
  the door's own open/close sound (b0e, key "open_close") (#9); a security camera's signal (e5v: light colour and
  "camera" sound, its behaviour ezj never runs on a copy) comes as CAMSND from a postfix on the entity sound player
  (aru.a); the zone's lights (lantern definitions, ah7 Enabled) come as LIGHTS: a light switch's power and state were
  alike already, but it lights the room through a map job (bzm, queued as a4s) that waits forever in the copy's
  frozen action queue (#10); a player's XP comes as XP at once, in a fight too, where the whole sheet waits (#14).
- **Doors a copy's walk opened by itself** (#5, `coop-sync.sh` 2b). A walk opens a closed door on its way (dnf, a walk
  step a frozen copy runs). Whether a way may lead through closed doors is set when the path is asked for (em1.a: the
  request's p and q, door tiles marked 512 and 4194304): for the player the game's option "Automatically open doors",
  for anyone else the character's own flag and true. On the joiner's copy the host's character isn't the player, so
  its copy took a closed door on a shorter way while the host's own walked around or stood still (measured: the copy
  walked through the closed door at 21,22, was put back where the host had it, and the door stayed open on the copy
  for good: DOOR is only sent when the host's door changes). Three things now: each joiner's game tells the host its
  own option when it arrives and when it changes (DOORS) and the host sets a joined character's path requests up with
  it, as the game does a player's (a postfix on em1.a, `CoopGame.OpensDoorsFor`; before Dec 14 a joined character
  opened doors on its way whatever anyone's option said: on the host it is no player); the host sends every player's
  character with its player's option (PATHS: its own by its option, the joined ones as told) and each joiner's copy
  sets their requests up the same way, its own character's included; and the joiner keeps what DOOR said
  (`hostDoors`) and sets a door back that is otherwise for a second (`SettleDoors`; a walk's own opening comes a
  moment before the host's DOOR, hence the second). A joiner who hasn't said yet counts as "on".
- **The host's menus and the pause** (`CoopPause.cs`, `coop-sync.sh` 2b, 4, 5). How the game pauses (read in the
  game): the in-game screen dka counts pause requests (amh/ami, field aa) and after each change sets the zone running
  or stopped (dka.l: c1a.State, and the zone's sounds); a stopped zone's update skips its clock and everything in it.
  Requests come from the Escape menu (e26; Save, Load and Options open over it), the character sheet and level-up
  (agw), the help screen (ebm), the split popup (dkk), a conversation (zq), the death screen and the save and
  end-of-game workflows (e55/ash). Zone changes and loading stop the game through their workflow, not the count; the
  game's message boxes (bnr) and its other windows (inventory, map, journal...) don't pause at all; dka's own pause
  flag (ab) is set by nothing. Before Dec 14 the host's menus stopped the world for everyone (measured: a joiner's
  walk ordered meanwhile started when the menu closed). Now Co-op notes which requests are a menu's (made inside the
  menu's own open/close call, read off the count before and after: a Harmony patch on amh/ami never ran, the
  runtime inlines them into their callers) and, hosting with a joiner in the world, leaves the zone running while only menus hold
  the count; any other request stops it as always. The game's own "paused" answer (`GameClock.Paused`) stays true
  with a menu open: it is what keeps keys out of the world then; `CoopGame.WorldStopped` is the truth about the
  world. The host's menu is closed (the game's own close) when a conversation starts or the zone is about to change:
  both need the host's screen (the conversation's window is then given the keyboard again: the character sheet's
  close handler hands it to the in-game screen, and the answer keys were dead). Joiners are told "the host's game is paused: the world waits" only when the world has
  really stood still for 1.5 s outside a conversation (the death screen, a long save).
- **A trap copied during play can be clicked** (`coop-objects.sh`): the copy had only its look and its trap aspect, so
  it was no target for the cursor: a click on it was a walk onto its tile (measured: Mira walked onto the host's bear
  trap, 36 damage), and it wasn't shown through what stands in front of it as the host's is (the game draws usable
  things again at 30% over everything: a trap behind a wall's edge was a faint ring on the host's screen and nothing
  on the joiner's). The copy now gets the usable aspect the game gives a laid trap (bim with k set, c11), and a
  joiner's click on a trap (a copy or one from the save: the order's target is a trap) goes to the host as DISARM
  (id and place): `Trap.Disarm` as their character, the game's walk, check and time. ABILITY couldn't carry it: its
  target is resolved as a character.
- **A click on the host's tile walks the joiner next to it** (#12): the game walked the joined character onto the
  occupied tile (measured: both at 31,24), its next walk didn't start from there, and Unstick jumped it a tile. GO
  onto another character's tile now goes to the free tile next to it nearest the walker, and Unstick only moves a
  character off a tile made solid under it or shared with another character (else logged, left where it stands).
- **A joined player into another area of the zone** (a blue exit, b0j) brings everyone along and the world is sent
  again, as the host's own move does (#11). Works' teleport check counts an area change through an exit tile too.
- **A downed player doesn't block anyone's way** (#16). Two things block a tile: what each tile keeps of the
  entities on it (ak1.l, filled by ak1.a(entity, bool); path finding asks it), and a character's footprint (b0b.z;
  walking keeps clear of it). Measured: with only the first left out, the path step on a downed player's tile was
  free but an NPC walking through the doorway she lay in still waited at its edge; with her footprint off too
  (as the game's own scripts make a character walkable through, z = null) it walked over her and on. Both are off
  while a player is down, in memory only: back when it gets up, and the footprint around every save
  (GameEvents.Saving/Saved) so no save has a character without one.
- **The game over ended in an enemy's action left the death screen dead** (#17): the fight holds the game screen's
  input (dka's counter, the wait cursor) while someone else acts and gives it back on its next update, which the
  frozen world after `Session.EndGame` never has (measured: the counter at 1 and a real click on Load doing nothing;
  at 0 when the last player went down from a bleeding tick, and the click worked). Works' EndGame gives it back.
- **Exporting the player's sheet during a zone change** (a tester's host: "can't export chi: ... Failed to retrieve
  method element name for method 'Void a(System.Object, by0)' declared in type 'dvx'"). dvx is the HUD's weapon
  button: while the in-game screen's controls are attached (euz.am: every control added is attached at once) it holds
  handlers on the player's gear (acd ItemEquipped/ItemUnequipped), and the game writes a sheet's event handlers only
  when they are its data-model methods (di7.WriteEvent throws otherwise). The game's own exports and saves detach the
  HUD first (ps.amy, unconditionally: d6f.arg, arr, arv), so the stock game never hits it. Works' `Character.ExportTo`
  detached it only for a body with the player flag, which the game clears while the body is out of an area (amc's
  detach, between the old zone's unloading and the new one's loading); Co-op's HOSTSHEET export ran in that window.
  Fixed in Works (the game's player sheet decides). Measured (`coop-play.sh`, the elevator): the host's gear holds
  dvx's handlers with the flag off; the export works now. What a failure cost: the host's sheet to joiners waits 5 s
  (it's retried); a joined character's record keeps its last good sheet (Remember), so a failed export at the last
  save before they leave would lose what changed since (not seen: joined characters never carry the HUD's handlers).
- **Only the host's area goes to joiners** (POS, walks, statuses). A copy shows one area; `World.CharactersNear` is the
  whole zone, so other areas' characters (an area's turrets and cameras) came as POS, were made as copies in the
  joiner's area and couldn't be put on its tiles ("not put at ...: not a tile of this area", `coop-play.sh` after a
  blue exit). The tester's "message POS: NullReferenceException" (dev.27, 7 times) was the earlier case: the new zone's
  POS reaching a joiner still in the old one, before #9's `InWorld` fix; each came right after the host's zone load.
- **Trigger tiles on a copy**: stepping onto a trigger's tile queues the game's bookkeeping (np, em5) on the zone's
  action queue, which a frozen copy didn't run; walking off was noted at once, so the game logged "Trigger proxy ...
  was notified of an entity exiting ... not being tracked" (GuardedSGS in Station Alpha, `coop-items.sh`; GoNorth on a
  tester's copy) and the queue grew. Works runs that bookkeeping in a copy now; the triggers themselves are still
  refused there (Party's prefix on ya.e/f/g/h), so nothing fires on a joiner's copy. One case is left to the game's
  order: a character built again from its sheet (SHEET) is made on a tile and put at its exact place in the same
  frame, before the arrival is noted (measured: Mira, [17,3], every sheet in `coop-items.sh`); in a copy Works skips
  the proxy's "exiting, not tracked" (bqt.c), which only logs.
- **A plain click on a locked container** (`coop-locks.sh`): the joined character walks there and uses it (USE); the
  game's use (b9t) tries the lock (d2b.a: a key opens it) and tells only its own player: "Locked (lockpicking 90)." (or
  the lock's own words) in the log and over the lock with its sound, "Unlocked." when a key opened it, "No power".
  The host passes it on (LOCKED, `CoopGame.LockedUse`) and the joiner's game says it the same way.
- **A joiner's character sent again mid-conversation** (SHEET: the host gave them an item, `wt.giveto`): making it the
  player rebuilds the HUD and the conversation's window goes with the old one while the game's conversation still
  holds the keys. The window is closed and shown again, as after a new world (`coop-locks.sh`, the terminal).
- **Where a body can stand is the game's path step, not the tile's kind** (#20): `ale.p3(ee4(area, cell), null).b`
  per quarter-tile cell (a blocked, b outside, c passable); a body is 3x3 cells from its place x 4. Works'
  `Area.KindAt` says Floor for Station Alpha's elevator tiles (arrivals at y=0: 2,0, 24,0...) whose every cell is
  blocked: a joined character put there couldn't walk off ("0 steps: False") and the joiner's copy was put back
  every frame. Placements (`SpawnFor`, FOLLOW, `TilesBeside`) keep to tiles the host's character's walk reaches
  (`CoopGame.ReachableTiles`, a flood over 3x3-passable places), and a copy put back 3 times at one place is left.
- **Two worlds a moment apart** (#21: the host changed zone or area twice within a few seconds): the second WORLD
  cleared the folder the first load was reading ("Failed to load bulk storage ... coop-join"), or its load found the
  folder deleted by the first one's arrival ("Save game not found"). A world that comes while one loads is kept in
  memory and loaded after; the host sends one world at a time per joiner and skips one a newer send overtook.
- **A body's look comes from the sheet it's made with** (#24): the game builds a player body (`d6f.a(au2)`) with its
  own player's sheet, so `amc.at()` picked the host's gender (host made Female: Mira "sheet Male, body player_female"). Works'
  `SpawnFromCharacterFile` runs `at()` again once the character's own sheet is linked.
- **The world's sounds** (#18): everything played at a place goes through the zone's audio `dst.apt` (entities' `aru`,
  attacks, scripts, conversations: the elevator's ElevatorPickFloor), interface clicks past it (`e4z`). The copy runs
  none of their sources, so the host passes one-shot sounds on (SFX) and the copy plays them on its entity; the
  same sound on the same entity within 1.5 s plays once (what the copy plays itself too: doors, cameras, deaths).
- **No AI runs on a copy, so nobody there has noticed anyone** (#13): an attack on a target whose AI hasn't noticed
  the attacker is a sneak attack (awq.a: cmn.f), which ignores the target's defence, so every melee attack on a
  joiner's screen showed 95% (measured: Mira's fists on Waylon, host 10%, copy 95%). The host sends who has noticed
  each joined character (AWARE) and the copy's attack terms use it (`CoopGame.AttackTerms`). The host's own rolls were
  right all along; a target that really hasn't noticed the attacker is a 95% sneak attack there too.
- **Cooldowns don't count down on a copy** (#23): a character's cooldowns tick in its own update, which a copy never
  runs, and the game gives a 5 s Stealth cooldown at every placement (a0l.a, so at every POS/JUMP put): Stealth stayed
  greyed on the joiner's hotbar. The host sends its joined character's cooldowns (COOLDOWNS) and the copy keeps them.
- **A conversation of one line without answers opens no window** (#22): the game's barks (dka.amu in bark mode) say
  it over the speaker's head (zq.n1 returns false: no Started, no Ended). Works reported it as a shown line and left
  `Dialogs.IsShown` true, and Co-op sent it to joiners as a conversation that never ended (their clicks then waited
  for it). Works now holds the first line until the window opens; Co-op sends what characters say over their heads
  (SAY) and the copy runs those speakers' speech itself (`CoopGame.TickSpeech`).
- **A container closed by a joined character** (#25): their loot window is the joiner's own, the host cancels the
  game's opening, so the container's "closed" jobs (b0e.af5: a dropped-items bag's d3y takes an empty bag away) never
  ran. The joiner tells the host when its loot window closes (LOOTCLOSED) and the host runs af5 as that character.
- **A copy put on a taken tile** (#12): the game's placement moves a character to a free tile next to a taken one; the
  copy's settle then put it back every frame (a tester's log: 6889 times between 2,0 and 2,1), seen as sliding. One try
  per host place now.
- **A walk Works orders again cuts off the next order** (#19): `Character.WalkTo` orders a walk that stopped short
  again every 0.3 s for about 2 s. A joiner's click on the floor behind a closed door (their "open doors" option off:
  the walk stops at the door) and then on the door: the door's use started (OperateShort) and the walk ordered again
  replaced it, so the door never opened (measured on the host with coop.watch). Every other world order calls the
  walk off first (`Act`).
- **Test trap:** clicking a world object needs where it is drawn, not its map position (`wt.objscreen` gives the
  map position on screen: about its foot; the picture is above it). Hover first and read the label, or the cursor
  with a tool armed (a crossed circle: not a target).

## Testing

- Co-op tests start the host with `coophost <run>` (tools/smoketest/gamecopy.sh): Mira's export is cached in
  `CACHE_PREP` (default `$HOME/.cache/underrail-test/prepared`; keyed by the save, `SAVE`, and WorksTest), and `stop.sh` kills a test game at once:
  a co-op test went from ~200 s to ~80 s. Wait for log lines (`waitfor`), not fixed sleeps.

- `tools/smoketest/coop-fightgear.sh`: weapon changes in a fight (refused off turn, the game's AP cost on it, full AP
  and MP the next turn, attacks still spend AP).
- `tools/smoketest/coop-items.sh`: equip by dragging, a hypo from the inventory (it stays open), a joiner's drop
  and taking it back, the host's drop reaching the joiner.

`tools/smoketest/coop*.sh` (each runs two or three headless games; run them one at a time: they share ports and
copies). `coop-intro.sh` covers Rules -> lobby -> start -> intro -> votes -> Skip intro -> the next conversation;
`SHOTS=<folder>` saves screenshots of both games on the way. `coop-loot.sh` covers a joiner looting in the game's loot window, `coop-down.sh` downed players and the game over, `coop-locks.sh` a joiner's lockpick, Haxxor and a terminal with real clicks, `coop-together.sh` forced movement and gathering on combat, `coop-objects.sh` objects' state, traps laid during play and scripted scenery, `coop-traps.sh` traps and mines set off by walking onto them, `coop-play.sh` what a joiner sees and hears of the host's world (doors, cameras, lights, hit chance, XP in a fight, clicks by the host's character, a blue exit). `coop.ui <window>` opens any Co-op window (tests).
