// Co-op, step 3: the joiner is in the host's world. When a joiner's character enters (and whenever the host changes
// zone), the host saves the game ("coop-host" in its saves, deleted once read) and sends the save; the joiner's game loads it ("coop-join", deleted once loaded)
// and freezes it (Works' Simulation.Frozen: nothing there moves or acts by itself). From then on the host sends where
// every character is, which way it faces, its health and whether it's dead (10 times a second, only what changed), and
// the joiner's game puts them there; a copy still walking when the last one came is put there once it stops. The joiner's clicks don't move anything locally: a walk or an attack goes to the
// host as GO / ATTACKID, and the joiner's camera follows their own character.
// Characters are matched by the game's own id (kept in the save). Co-op characters are spawned by the mod, so they
// aren't in the save: they go by "c:<name>" and the joiner's game spawns its own copy.
// Messages, host to joiner: WORLD, FILE <path> <base64>..., WORLDEND, YOU <key>,
// POS <key> <x> <y> <z> <facing> <health> <dead>, WALK <key> <x> <y> (walking there: the joiner's copy walks too),
// DOOR <id> <0|1> (kept: a door the copy has otherwise for a second is set back), PATHS <a player's character> <0|1>
// (it opens closed doors on its way: its own player's option), DEAD <key>, GONE <key> <zone> (a map character gone here too), OBJNEW <id> <zone> <snapshot> (an object
// made during play: a passive copy), OBJSTATE <id> <zone> <scenery> (scenery a script changed), OBJTRAP <id> <zone> (a
// trap shown), SHEET <key> <.char base64> (a co-op character's sheet: its body is built from
// it, and the joiner's own becomes the player there), SPAWN <key> <blueprint> <hostile> <name> <store> (before a character's first POS).
// SPEED <level> (the host's game speed: a joiner's copy runs at it, its own Speed Up/Slow Down refused), POSE <key>
// [<state> <frame>] (a character's action pose the copy can't run itself: a strike, an attack's approach; none: its own).
// COOLDOWNS <key> <code=ms left/ms/flags;...> (a joined character's cooldowns, for its own player's hotbar).
// AWARE <key> <entity ids|-> (who has noticed a joined character: their copy's attack terms).
// Joiner to host: LOADED, ATTACKID <key>, USE <id>, EXIT <x> <y> (and GO x y), DOORS <0|1> (their option "Automatically
// open doors": their character walks by it on the host).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class Coop
{
    const string HostSave = "coop-host", JoinSave = "coop-join";

    // --- Host ---------------------------------------------------------------------------------------------------
    string KeyOf(Character c)
    {
        if (c == null) return null;
        if (seats.Values.Any(s => s.Character == c) || orphans.Any(o => o.Character == c) || c == partner) return "c:" + c.Name;
        return c.EntityId;
    }

    // The code of one of this player's own items by its id ("": not theirs).
    static string ItemCode(string id)
    {
        var me = World.Player;
        var it = me == null ? null : me.Inventory.Items.Concat(me.Equipment.All.Values.Where(i => i != null)).FirstOrDefault(i => i.Id == id);
        return it == null ? "" : it.Code;
    }

    Character Resolve(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (key.StartsWith("c:")) { var name = key.Substring(2); return seats.Values.Select(s => s.Character).Concat(orphans.Select(o => o.Character)).FirstOrDefault(c => c != null && c.Name == name); }
        return World.ByEntityId(key);
    }

    // Saves now and sends the save; in combat (the game doesn't save then) as soon as it ends.
    DateTime worldSendAt, settleBy;
    bool triggersBack;     // Party.TriggersCountMembers goes back on with the world's sending
    void SendWorld(Seat seat)
    {
        if (seat.Peer == null || seat.Peer.Closed) return;
        seat.InWorld = false; seat.Sent.Clear();
        // The game's own "may save now" says no in a fight (a rule for the player's saves); this save is only for sending,
        // so in a fight it's written anyway (cnk.arg works then), and only if that fails does the joiner wait.
        // In a conversation (a new game's intro too) it's written anyway: saving then leaves the conversation as it is.
        if (!SaveGames.CanSave && !Combat.InCombat && !hostTalking) { if (!seat.WorldPending) seat.Peer.Send("SAID", "you'll see the world when the host can save"); seat.WorldPending = true; return; }
        seat.WorldPending = false;
        if (!SaveGames.SaveNow(HostSave))
        {
            if (Combat.InCombat) { if (!seat.WorldPending) seat.Peer.Send("SAID", "you'll see the world after this fight"); seat.WorldPending = true; return; }
            seat.Peer.Send("SAID", "the host couldn't save the game to send it"); Log.Warn("couldn't save " + HostSave); return;
        }
        // What the joiner's copy will have of the map's objects: as the save has them (HostObjects sends what changes
        // after this, also what changed while the save travelled and loaded).
        seat.SavedZone = World.ZoneId; seat.SavedIds = new HashSet<string>(World.ObjectIds);
        seat.SavedScenery = new Dictionary<string, string>(); seat.SavedTraps = new HashSet<string>();
        foreach (var o in CoopCopies.AllObjects()) { seat.SavedScenery[o.EntityId] = o.SceneryState; var t = o.Trap; if (t != null && t.IsDiscovered) seat.SavedTraps.Add(o.EntityId); }
        var folder = SaveGames.Folder(HostSave);
        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => new KeyValuePair<string, byte[]>(f.Substring(folder.Length).TrimStart('\\', '/').Replace('\\', '/'), File.ReadAllBytes(f))).ToList();
        // Only for sending: gone from the host's saves (Load Game) once read.
        if (!SaveGames.Delete(HostSave)) Log.Warn("couldn't delete " + HostSave + " after reading it");
        Log.Info("sending the world to " + seat.Peer.Name + ": " + files.Count + " files, " + files.Sum(f => f.Value.Length) / 1024 + " KB");
        var peer = seat.Peer; int send = ++seat.WorldSends;
        // Sent from another thread (it can be megabytes); lines from the game's thread go in between, whole. One world at
        // a time to a joiner (two zone changes a moment apart started two sends, whose lines could mix on a slow link),
        // and one that a newer send has overtaken before it started isn't sent at all (#21).
        System.Threading.ThreadPool.QueueUserWorkItem(_ =>
        {
            lock (peer)
            {
                if (send != seat.WorldSends) { Log.Info("the world for " + peer.Name + " not sent: a newer one follows"); return; }
                peer.Send("WORLD");
                foreach (var f in files) peer.Send("FILE", f.Key, Convert.ToBase64String(f.Value));
                peer.Send("WORLDEND");
            }
        });
    }

    double mirrorTimer, sheetTimer;

    // Each joined character's sheet, sent again when it changed (XP, items, skills...), checked every 5 s out of combat.
    // The host's own character too (HOSTSHEET): a joiner's copy has it as the save had it (its gear, its look).
    string hostSign;
    void HostSheets(double dt)
    {
        if ((sheetTimer -= dt) > 0 || Combat.InCombat) return;
        sheetTimer = 5;
        // Exporting the player's sheet closes the host's open game windows (the shop it's trading in...): only while
        // none is open and no conversation is going.
        var me = World.Player;
        if (me != null && !hostTalking && !talkActive && !Windows.OpenWindows.Any())
        {
            var sign = SignOf(me);
            if (hostSign == null) hostSign = sign;
            else if (sign != hostSign)
            {
                var sheet = SheetOf(me); var key = KeyOf(me);
                if (sheet != null && key != null)
                {
                    hostSign = sign;
                    foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null)) s.Peer.Send("HOSTSHEET", key, sheet);
                }
            }
        }
        foreach (var seat in seats.Values.Concat(orphans).Where(x => x.Character != null && x.Record != null && x.Record.Sheet != null).ToList())
        {
            // What a change worth a new sheet looks like (the sheet's bytes change all the time: its fog of war, clocks).
            var c = seat.Character;
            var sign = SignOf(c);
            if (seat.LastSign == null) { seat.LastSign = sign; continue; }
            if (sign == seat.LastSign) continue;
            var sheet = SheetOf(c);
            if (sheet == null) continue;     // not sent: still a change a joiner's sheet must not cross (Stale)
            seat.LastSign = sign;
            SendSheet(seat, sheet, null);
        }
    }
    // Each player's XP as the host has it, at once (XP <key> <xp>): in a fight too, where their whole sheet waits until
    // it's over (a new sheet rebuilds a character; #14: shared XP showed only after the fight). Checked twice a second.
    double xpTimer;
    void HostXp(double dt)
    {
        if ((xpTimer -= dt) > 0) return;
        xpTimer = 0.5;
        var players = seats.Values.Concat(orphans).Select(x => x.Character).Where(c => c != null && !c.IsDead && c.Area != null && c.HasPlayerSheet).ToList();
        if (players.Count == 0) return;
        foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null && !x.Peer.Closed))
            foreach (var c in players)
            {
                var key = KeyOf(c); if (key == null) continue;
                int xp = c.Xp, had;
                if (s.Xps.TryGetValue(key, out had) && had == xp) continue;
                s.Xps[key] = xp;
                s.Peer.Send("XP", key, xp);
            }
    }

    // Objects' state a player can change, as the host has it, twice a second: switches (a light switch and what it
    // lights follow) and locks (OBJ <id> <switch 1/0/-> <locked 1/0/->), and objects gone (OBJGONE <id>: destroyed, set
    // off). A joiner's copy has them as the save had them; each change goes once. Doors' open/closed: DOOR.
    double objectTimer;
    void HostObjects(double dt)
    {
        if ((objectTimer -= dt) > 0) return;
        objectTimer = 0.5;
        var watching = seats.Values.Where(s => s.InWorld && s.Peer != null && !s.Peer.Closed).ToList();
        if (watching.Count == 0) return;
        var states = new Dictionary<string, string>();
        foreach (var o in World.Objects)
        {
            var l = o.Lock;
            states[o.EntityId] = (o.HasSwitch ? (o.SwitchOn ? "1" : "0") : "-") + " " + (l == null ? "-" : l.IsLocked ? "1" : "0");
        }
        // Each joined character's cooldowns (COOLDOWNS <key> <code=ms left/ms/flags;...>), when they change: its
        // player's hotbar shows them from their copy, which counts nothing down (a copy runs no character's update)
        // and gets a 5 s Stealth cooldown from the game at every placement (a0l.a): #23, a Stealth that never came back.
        foreach (var s in watching)
        {
            if (s.Character == null) continue;
            var key = KeyOf(s.Character); var cd = CoopGame.CooldownsText(s.Character);
            if (key == null || cd == s.Cooldowns) continue;
            s.Cooldowns = cd; s.Peer.Send("COOLDOWNS", key, cd);
        }
        // Who has noticed each joined character (AWARE <key> <entity ids, or ->), when it changes: the attack terms on
        // their copy (whose AI never runs) use it, else every melee attack there showed as a sneak attack (#13).
        foreach (var s in watching)
        {
            if (s.Character == null) continue;
            var key = KeyOf(s.Character); var aware = CoopGame.AwareOf(s.Character);
            if (key == null || aware == null || aware == s.Aware) continue;
            s.Aware = aware; s.Peer.Send("AWARE", key, aware.Length == 0 ? "-" : aware);
        }
        var ids = World.ObjectIds; var zone = World.ZoneId;
        if (zone == null || ids.Count == 0) return;
        // The zone's lights (a switch's, a script's): LIGHTS <zone> <name> <0|1>..., what changed (the first time: all).
        var lights = CoopGame.Lights();
        foreach (var s in watching)
        {
            var changed = new List<object> { "LIGHTS", zone };
            foreach (var kv in lights)
            {
                bool had;
                if (s.Lights.TryGetValue(kv.Key, out had) && had == kv.Value) continue;
                s.Lights[kv.Key] = kv.Value; changed.Add(kv.Key); changed.Add(kv.Value ? "1" : "0");
            }
            if (changed.Count > 2) s.Peer.Send(changed.ToArray());
        }
        // Every object's scenery (what the map's scripts change in place: place, what it blocks, opacity, frames), and
        // traps: one a joined character knows (laid it, spotted it) is shown to the host's character too, as one the
        // host's character spotted (Party.TrapsCountMembers does that for members' scans, not for traps they lay).
        var all = CoopCopies.AllObjects();
        var scenery = new Dictionary<string, string>(all.Count);
        var traps = new HashSet<string>();
        var players = seats.Values.Concat(orphans).Select(x => x.Character).Where(c => c != null && !c.IsDead).ToList();
        foreach (var o in all)
        {
            scenery[o.EntityId] = o.SceneryState;
            var t = o.Trap;
            if (t == null) continue;
            if (!t.IsDiscovered && World.Player != null && players.Any(t.KnownTo)) { t.Reveal(World.Player); Log.Info(o.Name + " at " + (int)o.Position.X + "," + (int)o.Position.Y + ": shown to everyone (a joined character knows it)"); }
            if (t.IsDiscovered) traps.Add(o.EntityId);
        }
        var bags = new HashSet<string>(World.Containers.Where(b => b.IsLootBag).Select(b => b.EntityId));     // BAG's
        var byId = all.ToDictionary(o => o.EntityId);
        foreach (var s in watching)
        {
            // Another zone (the host moved on, the joiner may still be in the last one): a new baseline; objects of the
            // zone left aren't "gone".
            bool first = false;     // OBJ: the copy's switches and locks are what they are now
            if (s.ObjectsZone != zone)
            {
                first = true;
                s.ObjectsZone = zone; s.Objects.Clear(); s.ObjectIds = null;
                // The world the joiner was sent is this zone's: what it holds is the save's (anything since is sent);
                // otherwise (not sent this zone yet) what there is now.
                bool saved = s.SavedZone == zone && s.SavedIds != null;
                s.ObjectIds = saved ? new HashSet<string>(s.SavedIds) : null;
                s.Copied = new HashSet<string>(saved ? s.SavedIds : ids);
                s.Scenery = saved ? new Dictionary<string, string>(s.SavedScenery) : new Dictionary<string, string>(scenery);
                s.TrapsShown = saved ? new HashSet<string>(s.SavedTraps) : new HashSet<string>(traps);
            }
            // Objects made since (a trap or mine laid, scenery a script added): a passive copy with the same id on the
            // joiner's (CoopCopies.SpawnCopy: no trigger, the host decides when it goes off). Loot bags go as BAG.
            foreach (var id in ids)
            {
                if (s.Copied.Contains(id) || bags.Contains(id)) continue;
                s.Copied.Add(id);
                CoopObject o; if (!byId.TryGetValue(id, out o)) continue;
                var snap = o.Snapshot();
                if (snap == null) continue;
                s.Peer.Send("OBJNEW", id, zone, snap);
                string st; if (scenery.TryGetValue(id, out st)) s.Scenery[id] = st;
                if (traps.Contains(id)) s.TrapsShown.Add(id);
                Log.Info("object made here, sent to " + s.Peer.Name + ": " + o.Name + " at " + o.Position.X + "," + o.Position.Y);
            }
            foreach (var kv in scenery)
            {
                string had;
                if (s.Scenery.TryGetValue(kv.Key, out had) && had == kv.Value) continue;
                bool known = had != null;
                s.Scenery[kv.Key] = kv.Value;
                if (known) s.Peer.Send("OBJSTATE", kv.Key, zone, kv.Value);
            }
            foreach (var id in traps) if (s.TrapsShown.Add(id)) s.Peer.Send("OBJTRAP", id, zone);
            foreach (var kv in states)
            {
                string had;
                if (s.Objects.TryGetValue(kv.Key, out had) && had == kv.Value) continue;
                s.Objects[kv.Key] = kv.Value;
                if (first) continue;     // what the joiner's copy loaded: the same
                var p = kv.Value.Split(' ');
                s.Peer.Send("OBJ", kv.Key, p[0], p[1], zone);
            }
            if (s.ObjectIds != null) foreach (var id in s.ObjectIds.Where(x => !ids.Contains(x)).ToList()) { s.ObjectIds.Remove(id); s.Objects.Remove(id); s.Scenery.Remove(id); s.Peer.Send("OBJGONE", id, zone); }
            s.ObjectIds = new HashSet<string>(ids);
        }
    }

    // The host's menus (the Escape menu with Save, Load and Options, the character sheet, the help screen, the split
    // popup) don't stop the world while a joiner is in it (CoopPause.cs; the owner's decision of Dec 14 2026). What still
    // stops it for everyone: a conversation (its own word, "wait: a conversation is going"), the host's death screen, a
    // save being written. Joiners are told once the world has stood still for a moment, and when it goes on; an order
    // made meanwhile is taken and runs then (measured before the decision: a walk ordered with the host's Escape menu
    // open started when it closed).
    double pausedFor; bool pauseTold, talkMenusClosed;
    bool JoinersInWorld { get { return listener != null && seats.Values.Any(x => x.InWorld && x.Character != null && x.Peer != null && !x.Peer.Closed); } }
    bool HostPaused { get { return CoopGame.WorldStopped && !hostTalking && World.Player != null; } }
    void HostPause(double dt)
    {
        // A conversation needs the host's screen: a menu the host had open over the running world is closed, once.
        if (!hostTalking) talkMenusClosed = false;
        else if (!talkMenusClosed) { talkMenusClosed = true; if (JoinersInWorld && CoopGame.CloseMenus()) Log.Info("a conversation started: the host's menu closed"); }
        if (!HostPaused)
        {
            pausedFor = 0;
            if (!pauseTold) return;
            pauseTold = false;
            Log.Info("the host's world goes on: joiners told");
            foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null && !x.Peer.Closed)) s.Peer.Send("SAID", "the host's game goes on");
            return;
        }
        if (pauseTold || (pausedFor += dt) < 1.5) return;
        pauseTold = true;
        Log.Info("the host's world stands still: joiners told");
        foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null && !x.Peer.Closed)) s.Peer.Send("SAID", "the host's game is paused: the world waits");
    }

    readonly Dictionary<string, Character> known = new Dictionary<string, Character>();     // what each key was, to tell dead from gone
    void HostMirror(double dt)
    {
        // Joiners waiting for the world: after a new zone's first moments (worldSendAt), or when the host can save again
        // (a fight's save failed).
        if (worldSendAt == DateTime.MaxValue && DateTime.UtcNow >= settleBy) { worldSendAt = DateTime.UtcNow; Log.Warn("the zone didn't settle in 10 s: sending the world anyway"); }
        if (triggersBack && DateTime.UtcNow >= worldSendAt) { triggersBack = false; if (listener != null) Party.SetRule(this, PartyRule.TriggersCountMembers, true); }
        if (DateTime.UtcNow >= worldSendAt)
            foreach (var s in seats.Values.Where(s => s.WorldPending && s.Character != null).ToList())
                if (s.WorldWaiting || SaveGames.CanSave) { s.WorldWaiting = false; SendWorld(s); }
        if ((mirrorTimer -= dt) > 0) return;
        mirrorTimer = 0.1;
        SendCamera();
        var watching = seats.Values.Where(s => s.InWorld && s.Peer != null && !s.Peer.Closed).ToList();
        if (watching.Count == 0) return;
        // The game speed (Speed Up / Slow Down): the host's is everyone's; a joiner's copy refuses its own (#7).
        var speed = CoopGame.Speed;
        foreach (var s in watching) if (s.Speed != speed) { s.Speed = speed; s.Peer.Send("SPEED", speed); }
        var p = World.Player;
        if (p == null) return;
        // Whether each player's character opens closed doors on its way: the host's by the host's option "Automatically
        // open doors", a joined one by its own player's (DOORS). Every copy paths them alike (PATHS; #5).
        var opens = new List<KeyValuePair<string, bool>> { new KeyValuePair<string, bool>(p.EntityId, CoopGame.PlayerOpensDoors) };
        foreach (var s in seats.Values.Concat(orphans)) if (s.Character != null) opens.Add(new KeyValuePair<string, bool>("c:" + s.Character.Name, s.OpensDoors));
        var paths = string.Join(" ", opens.Select(o => o.Key + "=" + (o.Value ? "1" : "0")).ToArray());
        foreach (var s in watching) if (s.Paths != paths) { s.Paths = paths; foreach (var o in opens) s.Peer.Send("PATHS", o.Key, o.Value ? "1" : "0"); }
        // The host's area only: a joiner's copy shows one area, the host's (a blue exit brings everyone along). The zone's
        // other areas' characters (an area's turrets and cameras) were sent too: the copy didn't have them there, made
        // copies of them in its own area and failed to put them on tiles it hasn't ("not put at ...").
        var area = p.Area;
        var everyone = World.CharactersNear(p.Position, 400).Where(c => c.Area == area).ToList();
        var lines = new List<KeyValuePair<string, object[]>>(); var who = new Dictionary<string, Character>();
        foreach (var c in everyone)
        {
            var key = KeyOf(c);
            if (key == null) continue;
            var at = c.Position;
            who[key] = c;
            lines.Add(new KeyValuePair<string, object[]>(key, new object[] { "POS", key, F(at.X), F(at.Y), F(at.Z), c.Facing, (int)Math.Round(c.Health), c.IsDead ? 1 : 0, c.IsPlayer || key.StartsWith("c:") ? "" : c.IsHostile ? "h" : "n" }));
        }
        var walks = new Dictionary<string, string>();
        foreach (var c in everyone) { var key = KeyOf(c); var t = c.WalkTarget; if (key != null) walks[key] = t == null ? "" : t.Value.X + " " + t.Value.Y; }
        var doors = World.Doors.ToDictionary(d => d.EntityId, d => d.IsOpen ? "1" : "0");
        // Bags of items on the ground (drops): a joiner's copy has those its save had; new ones go as BAG with their items
        // (made there with the same id, where the host's is; an empty bag isn't drawn), again when the items change, gone
        // ones as BAGGONE.
        var bagList = World.Containers.Where(b => b.IsLootBag).ToList();
        var bags = bagList.ToDictionary(b => b.EntityId, b => (int)b.Position.X + " " + (int)b.Position.Y + " " + string.Join(",", b.Items.Select(LootKey).ToArray()));
        var statuses = new Dictionary<string, string>();
        // Everyone's, the players' too (a joiner sees their own poison or stun, and the host's): a status alone doesn't
        // make a new sheet.
        foreach (var c in everyone) { var key = KeyOf(c); if (key == null) continue; statuses[key] = string.Join(",", c.StatusEffects.Select(e => e.Code).Distinct().OrderBy(x => x).ToArray()); }
        foreach (var s in watching)
        {
            foreach (var kv in walks)
            {
                string old;
                if (s.Walks.TryGetValue(kv.Key, out old) && old == kv.Value) continue;
                s.Walks[kv.Key] = kv.Value;
                if (kv.Value.Length > 0 && s.Sent.ContainsKey(kv.Key)) { var xy = kv.Value.Split(' '); s.Peer.Send("WALK", kv.Key, xy[0], xy[1]); }
            }
            foreach (var kv in statuses)
            {
                string old;
                if (s.Statuses.TryGetValue(kv.Key, out old) ? old == kv.Value : kv.Value.Length == 0) continue;
                s.Statuses[kv.Key] = kv.Value;
                s.Peer.Send("FX", kv.Key, kv.Value);
            }
            foreach (var kv in doors)
            {
                string old;
                if (s.Doors.TryGetValue(kv.Key, out old) && old == kv.Value) continue;
                s.Doors[kv.Key] = kv.Value;
                s.Peer.Send("DOOR", kv.Key, kv.Value);
            }
            foreach (var kv in bags)
            {
                string old;
                if (s.Bags.TryGetValue(kv.Key, out old) && old == kv.Value) continue;
                s.Bags[kv.Key] = kv.Value;
                var xy = kv.Value.Split(' ');
                var bag = bagList.First(b => b.EntityId == kv.Key);
                s.Peer.Send("BAG", kv.Key, xy[0], xy[1], Convert.ToBase64String(Item.Pack(bag.Items)));
            }
            foreach (var id in s.Bags.Keys.Where(k => !bags.ContainsKey(k)).ToList()) { s.Bags.Remove(id); s.Peer.Send("BAGGONE", id); }
        }
        // Characters no longer listed: dead (World's lists skip the dead), or gone from the area.
        foreach (var s in watching)
            foreach (var key in s.Sent.Keys.Where(k => !who.ContainsKey(k)).ToList())
            {
                Character was; known.TryGetValue(key, out was);
                s.Peer.Send(was != null && was.IsDead ? "DEAD" : "GONE", key, World.ZoneId);
                s.Sent.Remove(key); s.Walks.Remove(key);
            }
        foreach (var kv in who) known[kv.Key] = kv.Value;
        mirrored = who;
        foreach (var s in watching)
            foreach (var l in lines)
            {
                var text = string.Join(" ", l.Value.Skip(2).Select(o => Convert.ToString(o, CultureInfo.InvariantCulture)).ToArray());
                string old;
                if (s.Sent.TryGetValue(l.Key, out old) && old == text) continue;
                if (old == null && l.Key.StartsWith("c:")) { var r = records.FirstOrDefault(x => x.Name == l.Key.Substring(2)); if (r != null && r.Sheet != null) { var owner = seats.Values.FirstOrDefault(x => x.Record == r); s.Peer.Send("SHEET", l.Key, r.Sheet, owner == null ? 0 : owner.SheetVersion); } }
                if (old == null) { var c = who[l.Key]; s.Peer.Send("SPAWN", l.Key, l.Key.StartsWith("c:") ? BlueprintOf(c.Name) : c.Blueprint ?? "", c.IsHostile ? 1 : 0, c.Name, c.Merchant == null ? "" : c.Merchant.StoreName ?? ""); }
                s.Sent[l.Key] = text;
                s.Peer.Send(l.Value);
            }
    }

    // Each character's pose while an action of its own is drawn (an attack's strike, a throw, raising a weapon), every
    // frame it changes: POSE <key> <state> <frame>, POSE <key> when it's over. A joiner's copy runs no actions of its own
    // (frozen: only walks), so without this the copy stood idle through every attack, the joiner's own too (#6).
    Dictionary<string, Character> mirrored = new Dictionary<string, Character>();     // the characters of HostMirror's last pass
    void HostPoses()
    {
        if (mirrored.Count == 0) return;
        var watching = seats.Values.Where(s => s.InWorld && s.Peer != null && !s.Peer.Closed).ToList();
        if (watching.Count == 0) return;
        foreach (var kv in mirrored)
        {
            string pose;
            try { pose = kv.Value.Area == null ? "" : CoopGame.ActionPose(kv.Value) ?? ""; } catch { pose = ""; }
            foreach (var s in watching)
            {
                string old;
                if (s.Poses.TryGetValue(kv.Key, out old) ? old == pose : pose.Length == 0) continue;
                s.Poses[kv.Key] = pose;
                if (!s.Sent.ContainsKey(kv.Key)) continue;
                if (pose.Length == 0) s.Peer.Send("POSE", kv.Key);
                else { var w = pose.Split(' '); s.Peer.Send("POSE", kv.Key, w[0], w[1]); }
            }
        }
    }

    string BlueprintOf(string name) { var r = records.FirstOrDefault(x => x.Name == name); return r == null || r.Blueprint == null ? DefaultBlueprint : r.Blueprint; }
    static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

    void HostMirrorMessage(Seat seat, string[] w)
    {
        if (w[0] == "LOADED")
        {
            seat.InWorld = true; seat.Sent.Clear(); seat.Walks.Clear(); seat.Doors.Clear(); seat.Bags.Clear(); seat.Objects.Clear(); seat.ObjectIds = null; seat.ObjectsZone = null; seat.Statuses.Clear(); seat.Poses.Clear(); seat.Xps.Clear(); seat.Lights.Clear(); seat.Speed = -1; seat.Paths = null; seat.Peer.Send("YOU", "c:" + (seat.Character == null ? "" : seat.Character.Name)); Log.Info(seat.Peer.Name + " is in the world");
            // A conversation already going (a new game's intro starts before anyone is in): its current line.
            if (hostTalking && lastLine.Count > 0) { foreach (var l in lastLine) seat.Peer.Send(l); lastCam = null; }     // and the camera with the next tick
        }
    }

    // --- Joiner -------------------------------------------------------------------------------------------------
    bool receiving, loading, inWorld, creating, reopenOnMenu, inCreation, leftForCreation;
    string myKey;
    readonly Dictionary<string, Character> spawned = new Dictionary<string, Character>();
    readonly Dictionary<string, string[]> spawnInfo = new Dictionary<string, string[]>();
    readonly List<string[]> early = new List<string[]>();     // positions that came before the world was loaded

    void MirrorMessage(string[] w)
    {
        switch (w[0])
        {
            case "WORLD":
            {
                // A world that comes while the last one is still loading (the host changed zone twice in a few seconds,
                // #21): kept in memory and loaded once that load is over. Clearing the folder the game was about to read
                // failed its load ("Failed to load bulk storage from ... coop-join", chunk0.map or global.dat not there),
                // or the second load found the folder gone after the first one ("Save game not found", the game's
                // screens half made, measured in coop-elevator.sh).
                if (loading) { nextWorld = new List<KeyValuePair<string, byte[]>>(); nextWorldDone = false; receiving = false; Log.Info("mirror: a newer world comes while one loads: it loads next"); return; }
                if (inWorld) SaveMyBar();     // the host's save brings the host's action bar: ours is put back after (#3)
                // Still frozen: the old world doesn't come to life while the new one arrives (its AI ran for the seconds
                // of the transfer: thousands of errors from security cameras copied there, #9).
                receiving = true; inWorld = false;
                var folder = SaveGames.Folder(JoinSave);
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); Directory.CreateDirectory(folder); } catch (Exception ex) { Log.Error("can't clear " + folder + ": " + ex.Message); }
                Tell("receiving the host's world...");
                return;
            }
            case "FILE":
            {
                bool next = nextWorld != null && !nextWorldDone;
                if ((!receiving && !next) || w.Length < 3) return;
                var rel = w[1].Replace('\\', '/');
                if (rel.Length == 0 || rel.Contains("..") || Path.IsPathRooted(rel) || rel.Contains(":")) { Log.Warn("refused file " + rel); return; }
                if (next) nextWorld.Add(new KeyValuePair<string, byte[]>(rel, Convert.FromBase64String(w[2])));
                else WriteWorldFile(rel, Convert.FromBase64String(w[2]));
                return;
            }
            case "WORLDEND":
                if (nextWorld != null && !nextWorldDone) { nextWorldDone = true; if (!loading) LoadNextWorld(); return; }
                receiving = false;
                LoadWorld();
                return;
            case "JUMP": JumpArrived(w); return;
            case "PATHS":
            {
                // A player's character (the host's by its id, a joined one by its key) and whether it opens closed
                // doors on its way: its own player's option (CoopGame.OpensDoorsFor).
                if (w.Length < 3) return;
                bool on = w[2] == "1", had;
                if (!pathOptions.TryGetValue(w[1], out had) || had != on) Log.Info("mirror: " + (w[1].StartsWith("c:") ? w[1].Substring(2) : "the host's character") + " " + (on ? "opens closed doors on its way" : "doesn't walk through closed doors") + " (its player's option)");
                pathOptions[w[1]] = on;
                return;
            }
            case "SPEED":
            {
                // The host's game speed: this copy runs at it (its own Speed Up / Slow Down are refused while joined).
                int v;
                if (w.Length > 1 && int.TryParse(w[1], out v) && v != CoopGame.Speed) { CoopGame.SetSpeed(v); Log.Info("mirror: game speed " + v + ", as the host's"); }
                return;
            }
            case "POSE":
            {
                // A character drawn in its action's pose on the host (an attack, a throw): the same here; none: its own again.
                if (!inWorld || w.Length < 2) return;
                var c = Local(w[1]);
                if (c == null || c.IsDead) return;
                int frame = 0; if (w.Length > 3) int.TryParse(w[3], out frame);
                CoopGame.ShowPose(c, w.Length > 2 ? w[2] : null, frame);
                return;
            }
            case "WALK":
            {
                if (!inWorld || w.Length < 4) return;
                Character c; int x, y;
                if (!spawned.TryGetValue(w[1], out c)) c = w[1].StartsWith("c:") ? null : World.ByEntityId(w[1]);
                if (c != null && int.TryParse(w[2], out x) && int.TryParse(w[3], out y)) c.WalkTo(x, y);
                return;
            }
            case "FX":
            {
                // A character's status effects on the host (stunned, burning...): the same here, for what they show.
                if (!inWorld || w.Length < 3) return;
                var c = Local(w[1]);
                if (c == null || c.IsDead) return;
                var want = new HashSet<string>(w[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                foreach (var e in c.StatusEffects.Where(e => !want.Contains(e.Code)).ToList()) e.Remove();
                foreach (var code in want.Where(x => !c.HasStatusEffect(x))) StatusEffects.Apply(c, code, 0, true);
                return;
            }
            case "DOOR":
            {
                if (!inWorld || w.Length < 3) return;
                var d = World.Doors.FirstOrDefault(x => x.EntityId == w[1]);
                bool open = w[2] == "1";
                hostDoors[w[1]] = open; doorsOff.Remove(w[1]);
                // Set quietly (no scripts on a copy), with the door's own sound as the use plays it (#9).
                if (d != null && d.IsOpen != open) { d.IsOpen = open; CoopGame.DoorSound(d.EntityId, open); }
                return;
            }
            case "LIGHTS":
            {
                // The host's zone's lights, those that changed: a switch's job doesn't run here (#10).
                if (!inWorld || w.Length < 4 || w[1] != World.ZoneId) return;
                int set = 0, missing = 0;
                Simulation.Apply(() => { for (int i = 2; i + 1 < w.Length; i += 2) if (CoopGame.SetLight(w[i], w[i + 1] == "1")) set++; else missing++; });
                if (w.Length <= 12) Log.Info("mirror: lights " + string.Join(" ", w.Skip(2).ToArray()) + (missing > 0 ? " (" + missing + " not here)" : ""));
                else Log.Info("mirror: " + set + " lights as on the host" + (missing > 0 ? " (" + missing + " not here)" : ""));
                return;
            }
            case "SFX":
            {
                // A one-shot sound the host's world played on that entity: played here on its copy (CoopGame.PlayWorldSound).
                if (!inWorld || w.Length < 6 || w[5] != World.ZoneId) return;
                b0b e;
                if (w[1].StartsWith("c:")) { var c = w[1] == myKey ? World.Player : Local(w[1]); e = c == null ? null : c.GameObject as b0b; }
                else e = CoopGame.AnyEntityById(w[1]);
                int kind; int.TryParse(w[4], out kind);
                if (e != null) CoopGame.PlayWorldSound(e, w[2], P(w[3]), (c9z)kind);
                return;
            }
            case "COOLDOWNS":
            {
                // Our character's cooldowns as the host has them: kept so here (SettleCooldowns), whatever the copy does.
                if (w.Length < 3 || w[1] != myKey) return;
                hostCooldowns = w[2];
                return;
            }
            case "AWARE":
            {
                // Who on the host has noticed our character (entity ids): our copy's attack terms (CoopGame.AttackTerms).
                if (w.Length < 3 || w[1] != myKey) return;
                pendingAware = w[2]; ApplyAware();
                return;
            }
            case "SAY":
            {
                // A line a character said over its head on the host (a bark, a conversation of one line): said here too
                // (CoopGame.SayHere: the copy runs no speech of its own).
                if (!inWorld || w.Length < 4) return;
                var c = w[1] == myKey ? World.Player : Local(w[1]);
                bool ok = c != null && CoopGame.SayHere(c, Unlines(w[2]), w[3] == "1");
                Log.Info("mirror: " + (c == null ? "someone" : c.Name) + " says \"" + Unlines(w[2]) + "\"" + (ok ? " (as on the host)" : ": not shown"));
                return;
            }
            case "CAMSND":
            {
                // A security camera's signal on the host (its light and sound): the same here, where cameras don't run.
                if (!inWorld || w.Length < 4 || w[3] != World.ZoneId) return;
                bool ok = false;
                Simulation.Apply(() => ok = CoopGame.CameraSignal(w[1], w[2]));
                Log.Info("mirror: camera " + w[1].Substring(0, Math.Min(8, w[1].Length)) + " " + w[2] + (ok ? " (as on the host)" : ": not shown"));
                return;
            }
            case "DEAD":
            case "GONE":
            {
                if (!inWorld || w.Length < 2) return;
                Character c;
                bool ours = spawned.TryGetValue(w[1], out c);
                if (!ours && !w[1].StartsWith("c:")) c = World.ByEntityId(w[1]);
                if (c == null) return;
                if (w[0] == "DEAD") { if (!c.IsDead) c.Kill(); }
                else if (ours) { World.Despawn(c); spawned.Remove(w[1]); }
                // One of the map's own characters a script took away on the host (sent off, parked): gone here too, in
                // the host's zone only.
                else if (w.Length > 2 && w[2] == World.ZoneId && !c.IsPlayer) { bool gone = false; Simulation.Apply(() => gone = World.Despawn(c)); Log.Info("mirror: " + c.Name + " gone (as on the host): " + gone); }
                return;
            }
            case "BAG":
            {
                // A bag of items on the host's ground: the same here (same id, same tile).
                if (!inWorld || w.Length < 5) return;
                int x, y;
                if (!int.TryParse(w[2], out x) || !int.TryParse(w[3], out y)) return;
                Simulation.Apply(() =>
                {
                    var bag = World.Containers.FirstOrDefault(b => b.EntityId == w[1]) ?? Containers.LootBagAt(x, y, w[1]);
                    if (bag == null) { Log.Warn("mirror: no bag at " + x + "," + y); return; }
                    try { bag.SetItems(Item.Unpack(Convert.FromBase64String(w[4]))); } catch (Exception ex) { Log.Error("bag: " + ex.Message); }
                });
                return;
            }
            case "OBJ":
            {
                if (!inWorld || w.Length < 5 || w[4] != World.ZoneId) return;     // the host's zone, not (yet) ours: nothing
                Simulation.Apply(() =>
                {
                    var o = World.ObjectById(w[1]);
                    if (o == null) return;
                    if (w[2] != "-") o.SetSwitch(w[2] == "1");
                    var l = o.Lock;
                    if (w[3] != "-" && l != null && l.IsLocked != (w[3] == "1")) l.SetLocked(w[3] == "1");
                });
                return;
            }
            case "OBJGONE":
            {
                if (!inWorld || w.Length < 3 || w[2] != World.ZoneId) return;
                Simulation.Apply(() => { var o = World.ObjectById(w[1]); if (o != null) { Log.Info("mirror: " + o.Name + " gone (as on the host)"); o.Remove(); } });
                return;
            }
            case "OBJNEW":
            {
                // Something the host's game made during play (a trap or mine laid, scenery a script added): a passive copy
                // here with the host's id (it does nothing: a trap never goes off here; the host's goes off and its
                // OBJGONE takes this one).
                if (!inWorld || w.Length < 4 || w[2] != World.ZoneId) return;
                Simulation.Apply(() =>
                {
                    var o = CoopCopies.SpawnCopy(w[3]);
                    Log.Info("mirror: " + (o == null ? "couldn't copy " + w[1] : o.Name + " made at " + o.Position.X + "," + o.Position.Y + " (as on the host)"));
                });
                return;
            }
            case "OBJSTATE":
            {
                // A scripted change of scenery on the host (a gate opened, rubble cleared, a barrier gone: what it
                // blocks, its opacity, its frame, its place): the same here.
                if (!inWorld || w.Length < 4 || w[2] != World.ZoneId) return;
                Simulation.Apply(() =>
                {
                    var o = CoopCopies.ById(w[1]);
                    if (o == null) return;
                    var was = o.SceneryState;
                    if (o.SetSceneryState(w[3])) Log.Info("mirror: " + (string.IsNullOrEmpty(o.Name) ? "scenery" : o.Name) + " " + w[1].Substring(0, 8) + " changed as on the host: " + was + " -> " + o.SceneryState);
                });
                return;
            }
            case "OBJTRAP":
            {
                // A trap shown on the host (spotted, or laid by a player): shown here too.
                if (!inWorld || w.Length < 3 || w[2] != World.ZoneId) return;
                Simulation.Apply(() =>
                {
                    var o = CoopCopies.ById(w[1]); var t = o == null ? null : o.Trap;
                    if (t != null && World.Player != null && t.Reveal(World.Player)) Log.Info("mirror: " + o.Name + " shown (as on the host)");
                });
                return;
            }
            case "BAGGONE":
            {
                if (!inWorld || w.Length < 2) return;
                var bag = World.Containers.FirstOrDefault(b => b.EntityId == w[1]);
                if (bag != null) Simulation.Apply(() => bag.SetItems(new Item[0]));
                return;
            }
            case "XP":
            {
                // A player's XP on the host (shared XP during a fight): ours shows it at once.
                int xp;
                if (!inWorld || w.Length < 3 || !int.TryParse(w[2], out xp)) return;
                var c = w[1] == myKey ? World.Player : Local(w[1]);
                if (c == null || c.Xp == xp) return;
                var was = c.Xp;
                if (CoopGame.SetXp(c, xp)) Log.Info("mirror: " + c.Name + "'s XP " + was + " -> " + xp + " (as on the host)");
                return;
            }
            case "YOU": myKey = w.Length > 1 ? w[1] : null; FollowMe(); return;
            case "SPAWN": if (w.Length > 2) spawnInfo[w[1]] = w; return;
            case "HOSTSHEET":
            {
                // The host's character as the host has it now: swapped in place on our copy of it (its gear, its look).
                if (!inWorld || w.Length < 3) return;
                var c = World.ByEntityId(w[1]);
                if (c == null || c.IsPlayer) return;
                bool ok = false;
                Simulation.Apply(() => { try { ok = c.ReplaceSheet(WriteSheet("mirror-host", w[2])); } catch (Exception ex) { Log.Warn("host sheet: " + ex.Message); } });
                Log.Info("mirror: " + c.Name + "'s sheet from the host" + (ok ? "" : ": not taken"));
                return;
            }
            case "SHEET":
            {
                if (w.Length < 3) return;
                sheets[w[1]] = w[2];
                int v; if (w[1] == myKey && w.Length > 3 && int.TryParse(w[3], out v)) mySheetVersion = v;
                // Our own, while our shop window is open: kept until it closes (a new body under an open barter window
                // leaves the window holding the old one). The version counts now.
                if (w[1] == myKey) { lootPending = 0; OwnSheetDuringShop(); }
                Character old;
                if (!inWorld || !spawned.TryGetValue(w[1], out old) || old.Area == null) return;
                // A new sheet (XP, items...): swapped in place (the same body), else a new body where the old one stands.
                bool inPlace = false;
                // Another player's character: in place. Our own (this machine's player): a new body, the HUD built for it
                // (swapping the player's sheet in place left the HUD's portrait and the bag view behind).
                if (w[1] != myKey) try { inPlace = old.ReplaceSheet(WriteSheet("mirror-" + w[1].Substring(2), w[2])); } catch (Exception ex) { Log.Warn("sheet in place: " + ex.Message); }
                if (inPlace) { if (w[1] == myKey) { lastSign = SignOf(old); RebuildIfOpen(); } return; }
                var at = old.Position;
                var c = SpawnSheet(w[1], (int)Math.Round(at.X), (int)Math.Round(at.Y));
                if (c == null) return;
                c.PlaceAt(at, old.Facing);
                if (w[1] == myKey)
                {
                    // Making it the player builds the HUD again, closing the game's windows: the ones that were open
                    // (inventory after using an item from it...) open again, as the player left them.
                    var open = Windows.OpenWindows.Select(x => x.Kind).Where(k => k != Window.Container && k != Window.Barter && k != Window.GameMenu).Distinct().ToList();
                    Session.MakePlayer(c); followed = c; lastSign = SignOf(c); RebuildIfOpen();
                    foreach (var k in open) if (!Windows.OpenWindows.Any(x => x.Kind == k)) Windows.Open(k);
                    // The host's conversation went with the old HUD too (its window gone, the game's conversation still
                    // holding the keys): closed and shown again, as after a new world (AfterPlayerChange).
                    if (talkActive) { Log.Info("conversation: shown again (this machine's character was made again)"); ShowConversation(); }
                }
                World.Despawn(old);
                return;
            }
            case "POS":
                if (!inWorld) { if (loading) early.Add(w); return; }
                Place(w);
                return;
        }
    }

    // A world received: the copy loads it (frozen, a mirror: Arrived when it's there).
    void LoadWorld()
    {
        spawned.Clear(); early.Clear(); hostPlaces.Clear(); settleTries.Clear(); hostDoors.Clear(); doorsOff.Clear(); pathOptions.Clear(); CoopGame.ForgetPoses();
        CoopGame.SpeedLocked = true;
        Simulation.SetMirror(this, true);     // already while it loads: other mods' load handlers don't add to the copy
        if (SaveGames.Load(JoinSave)) { loading = true; Tell("loading the host's world"); }
        else { Simulation.SetMirror(this, false); Tell("couldn't load the host's world (a different game version or DLC?)"); }
    }
    static void WriteWorldFile(string rel, byte[] bytes)
    {
        var path = Path.Combine(SaveGames.Folder(JoinSave), rel.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, bytes);
    }
    // The world that came while another one loaded (#21): into the folder now, and loaded.
    List<KeyValuePair<string, byte[]>> nextWorld; bool nextWorldDone;
    void LoadNextWorld()
    {
        var files = nextWorld; nextWorld = null; nextWorldDone = false;
        var folder = SaveGames.Folder(JoinSave);
        try { if (Directory.Exists(folder)) Directory.Delete(folder, true); Directory.CreateDirectory(folder); foreach (var f in files) WriteWorldFile(f.Key, f.Value); }
        catch (Exception ex) { Log.Error("can't write the host's world into " + folder + ": " + ex.Message); }
        Log.Info("mirror: the newer world loads (" + files.Count + " files)");
        LoadWorld();
    }

    // POS key x y z facing health dead
    void Place(string[] w)
    {
        if (w.Length < 8) return;
        var key = w[1];
        Character c;
        // Co-op characters, and anyone who appeared in the host's game after the save was sent: spawned here.
        if (spawned.TryGetValue(key, out c) && c.Area == null) c = null;
        if (c == null && !key.StartsWith("c:")) c = World.ByEntityId(key);
        if (c == null) c = SpawnMirror(key, w);
        if (c == null) return;
        float x = P(w[2]), y = P(w[3]), z = P(w[4]);
        int facing; int.TryParse(w[5], out facing);
        var at = c.Position;
        hostPlaces[key] = new HostPlace { At = new Vector3(x, y, z), Facing = facing }; settleTries.Remove(key);
        // Walking here (the host's WALK): its own walk carries it; set only when it's far off (a different path).
        float off = Math.Abs(at.X - x) + Math.Abs(at.Y - y);
        // Not on a tile of this copy's area (a place in another area of the zone: the game's placement fails there, as in
        // SettleCopies): left where it is until a POS it can take.
        if (c.IsWalking ? off > 3f : (off > 0.001f || Math.Abs(at.Z - z) > 0.001f || c.Facing != facing))
        {
            try { c.PlaceAt(new Vector3(x, y, z), facing); }
            catch (NullReferenceException) { if (offArea.Add(key)) Log.Info("mirror: " + c.Name + " not put at " + F(x) + "," + F(y) + ": not a tile of this area"); return; }
        }
        offArea.Remove(key);
        int hp; if (int.TryParse(w[6], out hp) && !c.IsDead && Math.Abs(c.Health - hp) >= 1) c.Health = hp;
        if (w[7] == "1" && !c.IsDead) c.Kill();
        // Hostile on the host (it turned on the players): the same here, so a click on it attacks rather than talks.
        if (w.Length > 8 && w[8].Length > 0 && !c.IsDead && !c.IsPlayer && (w[8] == "h") != c.IsHostile) c.SetAttitudeToPlayer(w[8] == "h" ? Attitude.Hostile : Attitude.Neutral);
        if (key == myKey) FollowMe();
    }

    // Our own character's cooldowns as the host last sent them (COOLDOWNS), set on it whenever it has others: its
    // hotbar shows them (the game greys an ability that is cooling down), and the copy neither counts them down nor
    // keeps from adding its own (a placement adds 5 s to Stealth).
    string hostCooldowns;
    void SettleCooldowns()
    {
        ApplyAware();
        var me = World.Player;
        if (!inWorld || hostCooldowns == null || me == null || followed == null || me != followed) return;
        if (CoopGame.CooldownsText(me) == hostCooldowns) return;
        if (!CoopGame.SetCooldowns(me, hostCooldowns)) hostCooldowns = null;
    }

    // AWARE for our character, kept until our character is here (it may come before it).
    string pendingAware;
    void ApplyAware()
    {
        Character mine;
        if (pendingAware == null || myKey == null || !spawned.TryGetValue(myKey, out mine) || mine == null) return;
        CoopGame.SetAware(mine.EntityId, pendingAware); pendingAware = null;
    }

    // The host's last place for each character (POS, JUMP). A copy still walking when it came is left to its walk (Place);
    // once it stops it's put there. Before, the host sent a place only when it changed, so a copy whose walk ended
    // elsewhere than the host's stayed there (#5: two characters sent to one tile; on the host one stopped short of it,
    // on the joiner's copy both stood on it).
    readonly HashSet<string> offArea = new HashSet<string>();
    sealed class HostPlace { public Vector3 At; public int Facing; public bool Tried; }
    readonly Dictionary<string, HostPlace> hostPlaces = new Dictionary<string, HostPlace>();
    readonly Dictionary<string, int> settleTries = new Dictionary<string, int>();     // times put at its host place since it was last there
    List<string> unsettled;
    void SettleCopies()
    {
        if (!inWorld || hostPlaces.Count == 0) return;
        foreach (var kv in hostPlaces)
        {
            var c = Local(kv.Key);
            if (c == null || c.Area == null || c.IsDead || c.IsWalking) continue;
            var at = c.Position; var p = kv.Value;
            if (Math.Abs(at.X - p.At.X) + Math.Abs(at.Y - p.At.Y) <= 0.01f) { if (settleTries.Count > 0) settleTries.Remove(kv.Key); continue; }
            if (p.Tried) continue;
            // A place this copy doesn't keep it at (the game moves it off again: a tile shut to walking here): tried a few
            // times, then left until the host's next place for it. A tester's joiner logged this 60 times a second for
            // minutes (#20: the elevator's tile).
            int tries; settleTries.TryGetValue(kv.Key, out tries);
            if (tries >= 3) { (unsettled = unsettled ?? new List<string>()).Add(kv.Key); Log.Info("mirror: " + c.Name + " doesn't stay at " + F(p.At.X) + "," + F(p.At.Y) + " here (put there " + tries + " times): left at " + F(at.X) + "," + F(at.Y) + " until the host's next place"); continue; }
            settleTries[kv.Key] = tries + 1;
            // Not on a tile of this copy's area (the host's next zone or area, before its world arrives: the game's
            // placement fails there): dropped until the next POS.
            try { c.PlaceAt(p.At, p.Facing); }
            catch (Exception ex) { (unsettled = unsettled ?? new List<string>()).Add(kv.Key); Log.Info("mirror: " + c.Name + " not put at " + F(p.At.X) + "," + F(p.At.Y) + ": " + ex.GetType().Name); continue; }
            // The game's placement puts a character on a free tile next to a taken one (another character there on this
            // copy, a tile this copy has blocked): it stays there until the host's next place. Tried again every
            // update, it went back and forth between the two tiles for minutes (a tester's log: 6889 times "stopped at
            // 2,1: put where the host has it, 2,0"), drawn as sliding.
            var now = c.Position;
            if (Math.Abs(now.X - p.At.X) + Math.Abs(now.Y - p.At.Y) > 0.01f) { p.Tried = true; Log.Info("mirror: " + c.Name + " stopped at " + F(at.X) + "," + F(at.Y) + ": the host has it at " + F(p.At.X) + "," + F(p.At.Y) + ", taken here: put at " + F(now.X) + "," + F(now.Y) + " until the host's next place"); continue; }
            Log.Info("mirror: " + c.Name + " stopped at " + F(at.X) + "," + F(at.Y) + ": put where the host has it, " + F(p.At.X) + "," + F(p.At.Y));
        }
        if (unsettled != null) { foreach (var k in unsettled) { hostPlaces.Remove(k); settleTries.Remove(k); } unsettled = null; }
    }

    // The host's doors, open or closed, as DOOR last said. A copy's walks open closed doors by themselves (the game's
    // walk step, which a frozen copy runs): a walk the host's character didn't make, or made another way, left a door
    // open on the copy and closed on the host for good, since the host sends a door only when it changes (measured: the
    // host's character's copy walked through the closed door at 21,22 and it stayed open there, #5). A door that is
    // otherwise here for a second (a walk's own opening comes a moment before the host's DOOR) is set as the host has it.
    readonly Dictionary<string, bool> hostDoors = new Dictionary<string, bool>();
    readonly Dictionary<string, double> doorsOff = new Dictionary<string, double>();
    double doorTimer;
    readonly Dictionary<string, bool> pathOptions = new Dictionary<string, bool>();     // PATHS: each player's character
    void SettleDoors(double dt)
    {
        if (!inWorld || hostDoors.Count == 0 || (doorTimer -= dt) > 0) return;
        doorTimer = 0.25;
        foreach (var d in World.Doors)
        {
            bool open; var id = d.EntityId;
            if (!hostDoors.TryGetValue(id, out open)) continue;
            if (d.IsOpen == open) { if (doorsOff.Count > 0) doorsOff.Remove(id); continue; }
            double off; doorsOff.TryGetValue(id, out off);
            if ((off += 0.25) < 1) { doorsOff[id] = off; continue; }
            doorsOff.Remove(id);
            d.IsOpen = open; CoopGame.DoorSound(id, open);
            Log.Info("mirror: the door at " + F(d.Position.X) + "," + F(d.Position.Y) + " was " + (open ? "closed" : "open") + " here: " + (open ? "open" : "closed") + ", as the host has it");
        }
    }
    // Whether a player's character opens closed doors on its way (CoopGame.OpensDoorsFor; null: not a player's, the
    // game's own rule). The host: a joined character by what its player's game said (DOORS); the host's own is the
    // game's player there and follows the host's option by itself. A joiner: every player's character as the host
    // passed it on (PATHS), their own included, so the copy and the host's original take the same way.
    bool? OpensDoors(string id)
    {
        if (listener != null)
        {
            foreach (var s in seats.Values.Concat(orphans)) if (s.Character != null && s.Character.EntityId == id) return s.OpensDoors;
            return null;
        }
        if (!inWorld || pathOptions.Count == 0) return null;
        bool on;
        if (pathOptions.TryGetValue(id, out on)) return on;
        var me = World.Player;
        if (me != null && myKey != null && me.EntityId == id) return pathOptions.TryGetValue(myKey, out on) ? on : (bool?)null;
        foreach (var kv in spawned) if (kv.Value != null && kv.Value.EntityId == id) return pathOptions.TryGetValue(kv.Key, out on) ? on : (bool?)null;
        return null;
    }
    // A joiner's own option "Automatically open doors" goes to the host when they arrive and whenever it changes
    // (DOORS <0|1>): the host walks their character by it.
    bool? toldOpens;
    void TellDoorOption()
    {
        if (!inWorld || host == null || host.Closed) { toldOpens = null; return; }
        bool on = CoopGame.PlayerOpensDoors;
        if (toldOpens == on) return;
        toldOpens = on;
        host.Send("DOORS", on ? "1" : "0");
        Log.Info("mirror: my option \"Automatically open doors\" is " + (on ? "on" : "off") + ": the host is told");
    }

    Character SpawnMirror(string key, string[] pos)
    {
        string[] info;
        spawnInfo.TryGetValue(key, out info);
        bool coop = key.StartsWith("c:");
        if (coop && sheets.ContainsKey(key)) return SpawnSheet(key, (int)Math.Round(P(pos[2])), (int)Math.Round(P(pos[3])));
        var blueprint = info != null && info[2].Length > 0 ? info[2] : coop ? DefaultBlueprint : null;
        if (blueprint == null) return null;     // not found by name: can't be shown
        bool hostile = info != null && info.Length > 3 && info[3] == "1";
        var c = World.Spawn(blueprint, (int)Math.Round(P(pos[2])), (int)Math.Round(P(pos[3])), coop ? Side.Ally : hostile ? Side.Hostile : Side.Neutral);
        if (c == null) { spawnInfo.Remove(key); return null; }     // once: not every POS
        if (info != null && info.Length > 4) c.Name = info[4]; else if (coop) c.Name = key.Substring(2);
        if (coop) c.Faction = "player";
        if (info != null && info.Length > 5 && info[5].Length > 0) c.MakeMerchant(info[5]);     // a mod's merchant: its stock comes with a trade
        spawned[key] = c;
        Log.Info("mirror: " + c.Name + " placed");
        return c;
    }

    readonly Dictionary<string, string> sheets = new Dictionary<string, string>();
    Character SpawnSheet(string key, int x, int y)
    {
        string sheet;
        if (!sheets.TryGetValue(key, out sheet)) return null;
        Character c = null;
        try { c = World.SpawnFromCharacterFile(WriteSheet("mirror-" + key.Substring(2), sheet), x, y); }
        catch (Exception ex) { Log.Error("can't build " + key + ": " + ex); }
        if (c == null) return null;
        spawned[key] = c;
        Log.Info("mirror: " + c.Name + " placed (own sheet)");
        return c;
    }

    static float P(string s) { float f; return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? f : 0; }

    // This player's own action bar, kept in a file of theirs (per character) while the host's world is loaded again: the
    // host's save carries the host's bar, which the game puts on the HUD at a load (#3). Back as soon as their character
    // is the player again (FollowMe: the HUD is built for it then); also at the next join with that character.
    string MyBarPath() { var name = myKey == null || myKey.Length < 3 ? null : myKey.Substring(2); return name == null ? null : System.IO.Path.Combine(Info.Folder, "bars", new string(name.Where(char.IsLetterOrDigit).ToArray()) + ".bar"); }
    void SaveMyBar()
    {
        var path = MyBarPath();
        // By name: the body can be one made again from a new sheet a moment ago (spawned may still name the old one).
        if (path == null) { Log.Info("my action bar not kept: no character of mine yet"); return; }
        if (World.Player == null || World.Player.Name != myKey.Substring(2)) { Log.Info("my action bar not kept: the player is " + (World.Player == null ? "none" : World.Player.Name)); return; }
        try { Log.Info("my action bar kept: " + CoopGame.SaveActionBar(path)); } catch (Exception ex) { Log.Warn("my action bar: " + ex.Message); }
    }
    void LoadMyBar()
    {
        var path = MyBarPath();
        if (path == null || !System.IO.File.Exists(path)) return;
        try { Log.Info("my action bar back: " + CoopGame.LoadActionBar(path)); } catch (Exception ex) { Log.Warn("my action bar: " + ex.Message); }
    }

    Character followed, centreOn;
    void AfterPlayerChange()
    {
        var c = centreOn;
        if (c == null || !Hud.Exists) return;
        centreOn = null;
        var before = Camera.Center;
        Camera.Follow(c);
        Camera.CenterOn(c);
        Log.Info("mirror: view on " + c.Name + " at " + c.Position.X + "," + c.Position.Y + " (was " + (before.HasValue ? before.Value.X + "," + before.Value.Y : "none") + ", now " + (Camera.Center.HasValue ? Camera.Center.Value.X + "," + Camera.Center.Value.Y : "none") + ")");
        // The host's conversation again: the window went with the old HUD.
        if (talkActive) ShowConversation();     // closes what's left of it, opens it again once the window is free
    }
    void FollowMe()
    {
        Character c;
        if (myKey == null || !spawned.TryGetValue(myKey, out c) || c == followed) return;
        followed = c;
        // A character with its own sheet becomes this machine's player (HUD, inventory, camera); else the camera follows.
        if (c.HasPlayerSheet && Session.MakePlayer(c)) { lastSign = SignOf(c); RebuildIfOpen(); LoadMyBar(); }     // the HUD is built for it at once
        else Camera.Follow(c);
        // The view on the character (the loaded save's camera was wherever the host's was, e.g. an intro's), a frame
        // later when the HUD made for the new player is there; and the host's conversation again (windows go with the
        // old HUD).
        centreOn = c;
    }

    // The host's world is loaded here: frozen, then set from the host.
    void Arrived()
    {
        if (!loading) return;
        loading = false;
        // A newer world came while this one loaded: this one isn't taken (no LOADED: the host waits for the newer one's).
        if (nextWorld != null)
        {
            Simulation.SetFrozen(this, true);
            early.Clear();
            Log.Info("mirror: the world just loaded is older than one that came meanwhile: " + (nextWorldDone ? "that one loads now" : "that one loads once it's all here"));
            if (nextWorldDone) LoadNextWorld();
            return;
        }
        inWorld = true; followed = null; toldOpens = null;
        Simulation.SetFrozen(this, true);
        Simulation.SetMirror(this, true);     // other mods here don't change this copy (Works refuses; Co-op's changes go through Apply)
        foreach (var w in early) Place(w);
        early.Clear();
        if (!SaveGames.Delete(JoinSave)) Log.Warn("couldn't delete " + JoinSave + " after loading it");     // loaded: not one of this player's saves
        host.Send("LOADED");
        Tell("you're in " + (hostName ?? "the host") + "'s world: click to walk, click an enemy to attack");
        // No Co-op window over the game now (it's on the HUD's Co-op button); the host's conversation, if one is going,
        // comes in its own window.
    }

    // Out of the host's game (left, or the connection gone). A copy of the host's world must never go on as a game
    // of its own (its fight ran on: the host's character died on this screen): it stays frozen, still a copy, and the
    // game goes back to the main menu, where it's let go.
    bool quittingWorld;
    string lastCombat;     // host: the combat view last sent
    double combatResend;
    // Joiner: the host's fight into this game's HUD.
    void CombatArrived(string[] w)
    {
        if (!inWorld || w.Length < 4) return;
        var v = new CombatView { Active = w[1] == "1", Current = int.Parse(w[2]), Round = int.Parse(w[3]) };
        for (int i = 4; i + 2 < w.Length; i += 3)
        {
            var c = w[i] == myKey ? World.Player : Local(w[i]);
            int ap, mp; int.TryParse(w[i + 1], out ap); int.TryParse(w[i + 2], out mp);
            v.Fighters.Add(new CombatFighter { Character = c, ActionPoints = ap, MovementPoints = mp });
        }
        CoopGame.ShowCombat(v);
    }
    void LeftWorld()
    {
        bool hadWorld = inWorld || loading || receiving || World.Player != null && Simulation.IsMirror;
        if (inWorld) SaveMyBar();
        receiving = loading = inWorld = false; nextWorld = null; nextWorldDone = false;
        hostPlaces.Clear(); settleTries.Clear(); hostDoors.Clear(); doorsOff.Clear(); pathOptions.Clear(); CoopGame.ForgetPoses(); CoopGame.SpeedLocked = false;
        myKey = null; followed = null; pendingAware = null; spawned.Clear(); early.Clear(); sheets.Clear();
        ForgetHostViews();
        if (hadWorld && World.Player != null)
        {
            Simulation.SetFrozen(this, true);
            quittingWorld = true;
            Session.QuitToMainMenu();
            return;
        }
        Simulation.SetFrozen(this, false);
        Simulation.SetMirror(this, false);
    }
    void BackOnMainMenu()
    {
        if (!quittingWorld) return;
        quittingWorld = false;
        Simulation.SetFrozen(this, false);
        Simulation.SetMirror(this, false);
    }

    DateTime speedToldAt;
    void LoadMirror()
    {
        // Security cameras' signals to the joiners (CAMSND <id> <sound> <zone>): their copies don't run the cameras.
        CoopGame.CameraSound = (id, sound) => { if (listener == null) return; foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null && !x.Peer.Closed)) s.Peer.Send("CAMSND", id, sound, World.ZoneId); };
        CoopGame.WatchCameras();
        // The world's one-shot sounds to the joiners in the host's area (SFX <entity key> <sound> <volume> <kind> <zone>):
        // their copies run none of what plays them (#18: the elevator's, a fight's, robots').
        CoopGame.WorldSound = (e, sound, volume, kind) =>
        {
            if (listener == null || e.Area == null) return;
            var me = World.Player; var mine = me == null ? null : me.GameObject as b0b;
            if (mine == null || mine.Area != e.Area) return;
            var watching = seats.Values.Where(x => x.InWorld && x.Peer != null && !x.Peer.Closed).ToList();
            if (watching.Count == 0) return;
            var player = seats.Values.Concat(orphans).FirstOrDefault(x => x.Character != null && x.Character.GameObject == e);
            var key = player != null ? "c:" + player.Character.Name : e.qe().ToString();
            foreach (var s in watching) s.Peer.Send("SFX", key, sound, F(volume), (int)kind, World.ZoneId);
        };
        CoopGame.OpensDoorsFor = OpensDoors;
        // The host's menus leave the world running while a joiner is in it (CoopPause.cs).
        CoopGame.MenusKeepWorldRunning = () => JoinersInWorld;
        // The zone is about to change: the host's screen goes with it, so a menu open over the running world is closed.
        Zones.Leaving.Add(this, e => { if (!e.Cancelled && JoinersInWorld && CoopGame.CloseMenus()) Log.Info("the zone is changing: the host's menu closed"); }, HookOrder.Last);
        CoopGame.SpeedRefused = () => { if (DateTime.UtcNow < speedToldAt) return; speedToldAt = DateTime.UtcNow.AddSeconds(3); Tell("the host sets the game speed"); };
        MainMenu.Created.Add(this, e => BackOnMainMenu());
        // The fight as the host's HUD shows it (turn order, AP, MP, whose turn): to the joiners whenever it changes, so
        // their HUD shows the game's own turn panel, AP bar and End Turn button.
        GameEvents.Update.Add(this, e =>
        {
            if (listener == null || !seats.Values.Any(x => x.InWorld && x.Peer != null)) { lastCombat = null; return; }
            var v = Combat.View();
            var words = new List<object> { "COMBAT", v.Active ? 1 : 0, v.Current, v.Round };
            foreach (var f in v.Fighters) { words.Add(KeyOf(f.Character)); words.Add(f.ActionPoints); words.Add(f.MovementPoints); }
            var sign = string.Join(" ", words.Select(x => x.ToString()).ToArray());
            combatResend -= e.Seconds;
            if (sign == lastCombat && combatResend > 0) return;     // again every 2 s: a joiner who just arrived gets it too
            lastCombat = sign; combatResend = 2;
            foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null)) s.Peer.Send(words.ToArray());
        });
        // The combat feed (the log at the bottom left) as the host's: its lines go to the joiners in the world, whose
        // copy runs no fight of its own to make them.
        Notify.FeedLineAdded.Add(this, e =>
        {
            var line = e.Line;
            // Not the game's per-player item lines (acquired / lost: in Combat too): each player gets their own (GOT);
            // relayed, the joiners saw the host's items as theirs.
            if (listener == null || !line.In("Combat")) return;
            var t = line.Text ?? "";
            if (t.StartsWith("Item acquired") || t.StartsWith("Item lost")) return;
            string text = null;
            foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null)) s.Peer.Send("FEED", text = text ?? FeedCodec.Encode(line));
        });
        // The joiner's own weapon swap (X): done on the host (the game's swap needs no order: it's direct).
        Combat.WeaponSwitching.Add(this, e =>
        {
            if (!inWorld || host == null || host.Closed || e.Character == null || !e.Character.IsPlayer) return;
            e.Cancel();
            host.Send("SWAP");
        });
        GameEvents.Update.Add(this, e => { CoopGame.SettlePause(); if (listener != null) { CoopGame.MirrorSounds = false; HostPause(e.Seconds); HostMirror(e.Seconds); HostPoses(); HostSheets(e.Seconds); HostXp(e.Seconds); HostObjects(e.Seconds); CheckGoes(e.Seconds); } else { CoopGame.MirrorSounds = inWorld; if (centreOn != null) AfterPlayerChange(); try { SettleCopies(); SettleDoors(e.Seconds); SettleCooldowns(); TellDoorOption(); } catch (Exception ex) { Log.Warn("mirror: settling: " + ex.Message); } } });
        // The zone has settled (its first game update after the arrival): the world can go to the joiners now.
        GameEvents.ZoneSettled.Add(this, e => { if (listener != null && worldSendAt == DateTime.MaxValue) { worldSendAt = DateTime.UtcNow; Log.Info("zone settled: sending the world"); } });
        // A character made in the game's creation for co-op: when creation is accepted it goes to the host, and the
        // game goes back to the main menu (no game of its own starts); the Co-op window opens again there.
        CharacterCreation.Accepting.Add(this, e =>
        {
            if (creatingHost)
            {
                // The host's own character for a new game's lobby: kept as a .char; the game starts with it (Start game).
                creatingHost = false;
                if (listener == null || lobby != "new") return;
                e.Cancel();
                var file = SheetPath("host");
                try { if (e.ExportTo(file)) { hostSheet = file; hostCharacter = e.Name; } }
                catch (Exception ex) { Log.Warn("can't keep the host's character " + e.Name + ": " + ex); }
                if (hostCharacter == null) { Notify.Log("Co-op: couldn't keep your character", Say); return; }
                Log.Info("the host will play " + hostCharacter);
                reopenOnMenu = true;
                LobbyChanged();
                return;
            }
            if (!creating) return;
            creating = false;
            if (host == null || host.Closed) return;
            e.Cancel();
            var path = SheetPath("export");
            string sheet = null;
            try { if (e.ExportTo(path, new DateTime(2026, 1, 1))) sheet = Convert.ToBase64String(System.IO.File.ReadAllBytes(path)); }
            catch (Exception ex) { Log.Warn("can't export " + e.Name + ": " + ex); }
            if (sheet == null) { Tell("couldn't export your character"); return; }
            host.Send("NEW", e.Name, sheet);
            Tell("sending " + e.Name + " to " + (hostName ?? "the host") + "...");
            reopenOnMenu = true;
        });
        // Character creation opened from the lobby (CreateCharacter / CreateHostCharacter): once it has gone and the main
        // menu is back (Accept or Back), the lobby window again.
        GameEvents.Update.Add(this, e =>
        {
            if (inCreation && !MainMenu.IsShowing) { inCreation = false; leftForCreation = true; }
            if ((!reopenOnMenu && !leftForCreation) || !MainMenu.IsShowing) return;
            if (leftForCreation && (creating || creatingHost)) Log.Info("back from character creation: nothing made" + (listener != null ? (hostCharacter != null ? ", still " + hostCharacter : "") : readyAs != null ? ", still " + readyAs : ""));
            if (leftForCreation) { creating = false; creatingHost = false; }     // Back: nothing made, the character before stays
            reopenOnMenu = false; leftForCreation = false;
            if (window == null || !window.IsOpen) Build();
        });
        GameEvents.ZoneLoaded.Add(this, e => { if (loading && host != null) Simulation.Apply(Arrived); });
        // The joiner's orders go to the host: walking and attacking for now.
        Simulation.PlayerOrdering.Add(this, o =>
        {
            if (!inWorld || host == null || host.Closed) return;
            // An end of turn while the host's fight is being set here (CoopGame.ShowCombat, Simulation.Apply) isn't the
            // player's: left alone.
            if (o.Kind == PlayerOrderKind.EndTurn && (Simulation.IsApplying || CoopGame.ShowingCombat)) return;
            o.Cancel();
            // Doing anything else ends looting, as the game's own looting ends when the player moves on (its loot window
            // closes with the opening's activity, which a joiner's game never runs).
            if (o.Kind != PlayerOrderKind.EndTurn && lootId != null) { if (Container.Shown != null) Container.CloseWindow(); lootId = null; }
            // A click on a trap the players see (the game's disarm; a trap is no character, so not an ability's target).
            if (o.TargetEntityId != null && o.Kind != PlayerOrderKind.Walk && o.Kind != PlayerOrderKind.EndTurn)
            {
                var obj = CoopCopies.ById(o.TargetEntityId);
                if (obj != null && obj.Trap != null) { host.Send("DISARM", o.TargetEntityId, F(obj.Position.X), F(obj.Position.Y)); return; }
            }
            switch (o.Kind)
            {
                case PlayerOrderKind.Walk: host.Send("GO", o.X, o.Y); break;
                case PlayerOrderKind.Attack:
                {
                    var key = o.Target == null ? null : spawned.Where(kv => kv.Value == o.Target).Select(kv => kv.Key).FirstOrDefault() ?? o.Target.EntityId;
                    if (key != null) host.Send("ATTACKID", key);
                    break;
                }
                case PlayerOrderKind.Use: if (o.TargetEntityId != null) host.Send("USE", o.TargetEntityId, o.X, o.Y); break;
                case PlayerOrderKind.Travel: host.Send("EXIT", o.X, o.Y); break;
                case PlayerOrderKind.EndTurn: host.Send("END"); break;
                case PlayerOrderKind.Talk:
                {
                    var key = o.Target == null ? o.TargetEntityId : spawned.Where(kv => kv.Value == o.Target).Select(kv => kv.Key).FirstOrDefault() ?? o.Target.EntityId;
                    if (key != null) host.Send("TALK", key);
                    break;
                }
                case PlayerOrderKind.Ability:
                {
                    if (o.AbilityId == null) { Tell("that can't be done in co-op yet"); break; }
                    var onItem = CoopGame.OrderTargetItemId;
                    string at = onItem != null ? "item:" + onItem + ":" + ItemCode(onItem) : o.TargetsTile ? "tile:" + o.X + "," + o.Y : o.Target != null && !o.TargetsSelf ? KeyHere(o.Target) : o.TargetEntityId != null && !o.TargetsSelf ? o.TargetEntityId : "self";
                    host.Send("ABILITY", o.AbilityId, o.ItemId ?? "", at);
                    break;
                }
                default: Tell("that can't be done in co-op yet"); break;
            }
        }, HookOrder.First);
    }
}
