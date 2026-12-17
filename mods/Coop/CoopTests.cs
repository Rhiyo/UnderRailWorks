// Co-op: console commands and log lines for the test scripts (tools/smoketest/coop-*.sh), only in a test run
// (UNDERRAILWORKS_TEST=1, which the run-underrail skill's launch.sh sets; as Works' own test commands): players never
// meet them. They test Co-op's own game code (CoopGame.cs, CoopCopies.cs), so they live here, not in WorksTest.
//   coop.scenery mark|diff: every object's SceneryState (CoopCopies.AllObjects), timed; diff: those changed since mark.
//   coop.snap <id start>: an object's Snapshot.
//   coop.recopy <id start>: Snapshot, Remove, SpawnCopy (the same id back, as a passive copy); both snapshots logged.
//   coop.stfm <id start> <codes|none>: the game's own map job "set tile formation modifiers" (bcy, "STFM", run by
//     the game's map scripts: gates, rubble, barriers) on that object; its SceneryState after.
//   coop.objstate <id start> [state]: an object's SceneryState (with state: SetSceneryState first).
//   coop.trapobjs [names]: the zone's traps: id, name, place, discovered, known to each character named.
//   coop.reactions, coop.armorcheck: Co-op's own party rules (CoopParty.cs), as they stand and answer now.
//   coop.pauses: the game's pause as it stands (CoopGame.PauseText, CoopPause.cs).
//   coop.autodoors [0|1]: this machine's game option "Automatically open doors" (CoopGame.PlayerOpensDoors).
//   coop.scene <name>: CoopGame.PlayScene (one of the game's scripted scenes, e.g. Dc_ElevatorAscends).
//   coop.teleport <name> <x> <y> <area>: CoopGame.TeleportTo, into that area of the zone.
//   coop.look <name>: a character's sheet gender and its body's look; coop.gender <name> Male|Female: its sheet's gender.
//   coop.nonames <x> <y> <r>: objects near there whose name is null.
//   coop.map: the player's area as text rows (tiles, what is discovered, who stands where); coop.seen <id start>: how
//     the world view has an object (discovered, seen now, hidden, opacity, its sprites and tiles); coop.drawwatch
//     [id start]: follows an object through the world view's drawing (visited, layers built, how its last layer was
//     drawn and where on screen: "fade True" is the game's second, see-through draw of something usable).
// Log lines: "teleported: ..." (CoopGame.Teleported) and "combat started by ...; order: ...; first: ..."
// (CoopGame.CombatInitiator, with the turn order the game has rolled by then); on the host, "export while travelling:
// ..." (the host's sheet exported once per zone change while its body is out of an area; CoopGame.GearHandlersText).
// coop-objects.sh, coop-traps.sh, coop-lift.sh and coop-together.sh run them.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnderRailWorks;

public sealed partial class Coop
{
    static readonly bool TestRun = Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST") == "1";
    Dictionary<string, string> sceneryMark;
    string watchName, watchLast; double watchLeft; Dictionary<string, bool> watchDoors;

    static CoopObject ObjectStarting(string start)
    {
        var id = start == null ? null : World.ObjectIds.FirstOrDefault(x => x.StartsWith(start));
        return id == null ? null : CoopCopies.ById(id);
    }

    void LoadTests()
    {
        if (!TestRun) return;
        CoopGame.Teleported += e => Log.Info("teleported: " + e.Character.Name + " from " + (int)Math.Round(e.From.X) + "," + (int)Math.Round(e.From.Y) + " (" + (e.FromArea == null ? "?" : e.FromArea.Name) + ") to " + (int)Math.Round(e.Character.Position.X) + "," + (int)Math.Round(e.Character.Position.Y) + " (" + (e.Character.Area == null ? "?" : e.Character.Area.Name) + ")");
        // After LoadTogether's handler: "a fight started" (the gathering) comes first, then this line.
        Combat.Started.Add(this, e =>
        {
            var v = Combat.View(); var by = CoopGame.CombatInitiator();
            Log.Info("combat started by " + (by == null ? "nobody named" : by.Name) + "; order: " + (v == null ? "?" : string.Join(", ", v.Fighters.Select(f => f.Character == null ? "?" : f.Character.Name + " " + f.Character.Initiative).ToArray()))
                + "; first: " + (Combat.Current == null ? "nobody" : Combat.Current.Name));
        });
        Commands.Add(this, "coop.reactions", "coop.reactions: (tests) NPC AI steps that look at the player, and how often they reacted to another player's character (Co-op's rule, CoopParty.cs)", a => CoopGame.ReactionReport());
        Commands.Add(this, "coop.armorcheck", "coop.armorcheck: (tests) the game's faction-armour conditions (CAU, Tchortist, not Gray Army) as they answer now, and for the host's character alone", a => CoopGame.ArmorReport());
        Commands.Add(this, "coop.pauses", "coop.pauses: (tests) the game's pause as it stands: what the game says, whether the world runs, the pause requests (and how many are menus'), the world clock", a => { var t = "pauses: " + CoopGame.PauseText(); Log.Info(t); return t; });
        Commands.Add(this, "coop.autodoors", "coop.autodoors [0|1]: (tests) this machine's game option \"Automatically open doors\" (set for this run with 0 or 1; nothing is written)", a => { if (a.Count > 0) CoopGame.SetPlayerOpensDoors(a[0] == "1"); var t = "autodoors: " + (CoopGame.PlayerOpensDoors ? "on" : "off"); Log.Info(t); return t; });
        Commands.Add(this, "coop.scene", "coop.scene <name>: (tests) one of the game's scripted scenes, e.g. Dc_ElevatorAscends", a => { Commands.CloseConsole(); return a.Count < 1 ? "usage" : "scene " + a[0] + ": " + CoopGame.PlayScene(a[0]); });
        Commands.Add(this, "coop.teleport", "coop.teleport <name> <x> <y> <area>: (tests) that character put on a tile of that area of the zone", a =>
        {
            if (a.Count < 4) return "usage";
            var who = World.Characters.FirstOrDefault(x => x.Name == a[0]); var area = World.ZoneAreas.FirstOrDefault(x => x.Name == a[3]);
            return who == null || area == null ? "none" : "put: " + CoopGame.TeleportTo(who, area, int.Parse(a[1]), int.Parse(a[2])) + " in " + area.Name;
        });
        Commands.Add(this, "coop.scenery", "coop.scenery mark|diff: (tests) every object's SceneryState, timed; diff: those changed since mark", a =>
        {
            var sw = Stopwatch.StartNew();
            var all = CoopCopies.AllObjects();
            var states = new Dictionary<string, string>();
            foreach (var o in all) states[o.EntityId] = o.SceneryState;
            sw.Stop();
            var line = "scenery: " + states.Count + " objects in " + sw.ElapsedMilliseconds + " ms";
            if (a.Count > 0 && a[0] == "diff" && sceneryMark != null)
            {
                var changed = states.Where(kv => { string had; return sceneryMark.TryGetValue(kv.Key, out had) && had != kv.Value; }).ToList();
                var added = states.Keys.Count(k => !sceneryMark.ContainsKey(k)); var gone = sceneryMark.Keys.Count(k => !states.ContainsKey(k));
                line += ", changed " + changed.Count + ", new " + added + ", gone " + gone + ": " + string.Join("; ", changed.Take(12).Select(kv => kv.Key.Substring(0, 8) + " " + CoopCopies.ById(kv.Key).Name + " " + sceneryMark[kv.Key] + " -> " + kv.Value).ToArray());
            }
            else sceneryMark = states;
            Log.Info(line);
            return line;
        });
        Commands.Add(this, "coop.snap", "coop.snap <id start>: (tests) an object's Snapshot", a =>
        {
            var o = ObjectStarting(a.Count > 0 ? a[0] : null);
            var s = o == null ? "none" : o.Snapshot();
            Log.Info("snap: " + s);
            return s;
        });
        Commands.Add(this, "coop.recopy", "coop.recopy <id start>: (tests) Snapshot, Remove, SpawnCopy: the same id back as a passive copy", a =>
        {
            var o = ObjectStarting(a.Count > 0 ? a[0] : null);
            if (o == null) return "none";
            var before = o.Snapshot(); var id = o.EntityId;
            var w = World.ObjectById(id);
            bool removed = w != null && w.Remove();
            var c = CoopCopies.SpawnCopy(before);
            var after = c == null ? null : c.Snapshot();
            var t = c == null ? null : c.Trap;
            var line = "recopy " + id.Substring(0, 8) + ": removed " + removed + ", copy " + (c == null ? "none" : c.EntityId == id ? "same id" : "other id " + c.EntityId) + ", found " + (World.ObjectById(id) != null)
                + ", trap " + (t == null ? "none" : "discovered " + t.IsDiscovered + " detect " + t.DetectDifficulty + " disarm " + t.DisarmDifficulty) + ", snapshot " + (after == before ? "equal" : "differs");
            Log.Info(line);
            if (after != before) { Log.Info("recopy before: " + before); Log.Info("recopy after: " + after); }
            return line;
        });
        Commands.Add(this, "coop.stfm", "coop.stfm <id start> <codes|none>: (tests) the game's \"set tile formation modifiers\" map job on that object", a =>
        {
            var o = ObjectStarting(a.Count > 0 ? a[0] : null);
            if (o == null || a.Count < 2) return "none";
            var job = GameCode.Type("T02055"); var codes = GameCode.Type("T02333");
            if (job == null || codes == null) return "no game code";
            var bytes = a[1] == "none" ? new byte[0] : a[1].Split(',').Select(byte.Parse).ToArray();
            var j = Activator.CreateInstance(job, true);
            GameCode.Field("T02055", "F1").SetValue(j, Activator.CreateInstance(codes, new object[] { (IEnumerable<byte>)bytes }));
            GameCode.Field("T02055", "F2").SetValue(j, (Guid?)new Guid(o.EntityId));
            GameCode.Field("T02055", "F3").SetValue(j, o.AreaName);     // the job finds the object in the zone's area by this name
            var before = o.SceneryState;
            GameCode.Method("T02055", "M7").Invoke(j, new object[] { null, null, null });
            var line = "stfm " + o.EntityId.Substring(0, 8) + " " + o.Name + " @" + o.Position.X + "," + o.Position.Y + ": " + before + " -> " + o.SceneryState;
            Log.Info(line);
            return line;
        });
        Commands.Add(this, "coop.objstate", "coop.objstate <id start> [state]: (tests) an object's SceneryState (with state: SetSceneryState first)", a =>
        {
            var o = ObjectStarting(a.Count > 0 ? a[0] : null);
            if (o == null) return "none";
            string set = a.Count > 1 ? " set " + o.SetSceneryState(a[1]) : "";
            var line = "objstate " + o.EntityId.Substring(0, 8) + " " + o.Name + set + ": " + o.SceneryState;
            Log.Info(line);
            return line;
        });
        Commands.Add(this, "coop.watch", "coop.watch <name> <seconds>: (tests) every frame, that character's place, walking and the pose drawn, and every door's open/closed, into the log when they change", a =>
        {
            watchName = a.Count > 0 ? a[0] : null; watchLeft = a.Count > 1 ? double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) : 5; watchLast = null; watchDoors = null;
            return "watching " + watchName;
        });
        GameEvents.Update.Add(this, e =>
        {
            if (watchName == null) return;
            if ((watchLeft -= e.Seconds) < 0) { watchName = null; Log.Info("watch: done"); return; }
            var c = World.Characters.FirstOrDefault(x => x.Name == watchName);
            if (c != null)
            {
                var at = c.Position;
                var line = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1:0.00},{2:0.00} {3} {4}", c.Name, at.X, at.Y, c.IsWalking ? "walking" : "still", CoopGame.DrawnPose(c) + " " + CoopGame.CurrentAction(c));
                if (line != watchLast) { watchLast = line; Log.Info("watch: " + line); }
            }
            var doors = World.Doors.ToDictionary(d => d.EntityId.Substring(0, 8), d => d.IsOpen);
            if (watchDoors != null) foreach (var kv in doors) { bool was; if (watchDoors.TryGetValue(kv.Key, out was) && was != kv.Value) Log.Info("watch: door " + kv.Key + (kv.Value ? " open" : " closed")); }
            watchDoors = doors;
        });
        // The host's own sheet exported while its body is out of an area (a zone change, between unloading and loading:
        // the game's player flag is off then), once per zone change: Character.ExportTo took the flag to mean "not the
        // player" and left the HUD's handlers on the sheet (a tester's "can't export ...: Failed to retrieve method
        // element name ... dvx"). Logged: the handlers the game can't write that are on the sheet, and the export.
        bool travelExported = false;
        GameEvents.Update.Add(this, e =>
        {
            var p = World.Player;
            if (p == null || listener == null) return;
            if (p.IsPlayer) { travelExported = false; return; }
            if (travelExported) return;
            travelExported = true;
            var handlers = CoopGame.GearHandlersText(p);
            var sheet = SheetOf(p);
            Log.Info("export while travelling: " + p.Name + "'s gear: " + handlers + "; export " + (sheet != null ? "ok" : "failed"));
        });
        Commands.Add(this, "coop.bar", "coop.bar [slot item code]: (tests) the action bar's slots (no modifier key); with a slot and an item code: the player's item of that code put there first", a =>
        {
            string set = "";
            if (a.Count > 1)
            {
                var it = World.Player == null ? null : World.Player.Inventory.Items.FirstOrDefault(i => i.Code == a[1]);
                set = "bind " + a[1] + " to " + a[0] + ": " + (it != null && CoopGame.BindItem(int.Parse(a[0]), it.Id)) + "; ";
            }
            var mine = World.Player == null ? "" : string.Join(",", World.Player.Inventory.Items.Select(i => i.Id.Substring(0, 8) + "=" + i.Code).ToArray());
            var line = "bar: " + set + CoopGame.ActionBarText();
            Log.Info(line + " (player " + (World.Player == null ? "none" : World.Player.Name) + "; items " + mine + ")");
            return line;
        });
        Commands.Add(this, "coop.speed", "coop.speed: (tests) the game speed (0 normal, +25% a level)", a => { var line = "speed: " + CoopGame.Speed; Log.Info(line); return line; });
        Commands.Add(this, "coop.sounds", "coop.sounds <seconds>: (tests) every sound an entity plays (doors, cameras, switches...) into the log for that long", a =>
        {
            CoopGame.ListenSounds(a.Count > 0 ? double.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture) : 10, line => Log.Info("sound: " + line));
            return "listening";
        });
        Commands.Add(this, "coop.nonames", "coop.nonames <x> <y> <r>: (tests) objects within r tiles whose name is null (the game gives some none), by id", a =>
        {
            float x = float.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture), y = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture), r = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
            var ids = CoopCopies.AllObjects().Where(o => o.Name == null && Math.Abs(o.Position.X - x) <= r && Math.Abs(o.Position.Y - y) <= r).Select(o => o.EntityId.Substring(0, 8)).ToArray();
            var line = "nonames: " + ids.Length + (ids.Length > 0 ? ": " + string.Join(" ", ids) : "");
            Log.Info(line); return line;
        });
        Commands.Add(this, "coop.look", "coop.look <name>: (tests) that character's sheet gender and its body's look (player, player_female...)", a => { var c = a.Count < 1 ? null : World.Characters.FirstOrDefault(x => x.Name == a[0]); var line = "look: " + CoopGame.LookText(c); Log.Info(line); return line; });
        Commands.Add(this, "coop.gender", "coop.gender <name> Male|Female: (tests) that character's sheet gender set (its body isn't made again)", a => { var c = a.Count < 2 ? null : World.Characters.FirstOrDefault(x => x.Name == a[0]); var line = "gender: " + CoopGame.SetGender(c, a[1]); Log.Info(line); return line; });
        Commands.Add(this, "coop.queue", "coop.queue: (tests) the zone's queued actions by kind (a copy runs only walks: the rest wait)", a => { var line = "queue: " + CoopGame.QueueText(); Log.Info(line); return line; });
        Commands.Add(this, "coop.switches", "coop.switches: (tests) light switches here: id, name, on, lit, the map jobs they run", a => { var line = "switches: " + CoopGame.SwitchesText(); Log.Info(line); return line; });
        Commands.Add(this, "coop.camera", "coop.camera <id start>|any warning|reset: (tests) that security camera (any: the first one) gives the signal (its light and sound)", a => { var line = a.Count < 2 ? "usage" : CoopGame.CameraTest(a[0], a[1]); Log.Info("camera: " + line); return line; });
        Commands.Add(this, "coop.lights", "coop.lights: (tests) the zone's lights that are on (its lantern definitions), by name", a => { var on = CoopGame.Lights().Where(kv => kv.Value).Select(kv => kv.Key).OrderBy(n => n, StringComparer.Ordinal).ToArray(); var line = "lights on: " + on.Length + ": " + string.Join(" ", on); Log.Info(line); return line; });
        Commands.Add(this, "coop.step", "coop.step <name> <x> <y>: (tests) that character's path step on a tile: passable or not, its cost", a => { var c = a.Count < 3 ? null : World.Characters.FirstOrDefault(x => x.Name == a[0]); var line = "step: " + (c == null ? "none" : CoopGame.StepText(c, int.Parse(a[1]), int.Parse(a[2]))); Log.Info(line); return line; });
        Commands.Add(this, "coop.input", "coop.input: (tests) whether the game takes input, and the in-game screen's counters that switch parts of it off", a => { var line = "input: " + CoopGame.InputText(); Log.Info(line); return line; });
        Commands.Add(this, "coop.map", "coop.map: (tests) the player's area into the log, a row of text per map row: . floor # wall + door o prop, undiscovered floor , and other ?, @ the player, other characters by their first letter", a => { var rows = CoopGame.MapRows(); for (int y = 0; y < rows.Count; y++) Log.Info("map: " + y.ToString("00") + " " + rows[y]); return "map: " + rows.Count + " rows, " + rows.Sum(r => r.Count(ch => ch == ',' || ch == '?')) + " tiles undiscovered"; });
        Commands.Add(this, "coop.seen", "coop.seen <id start>: (tests) how the world view has that object: discovered, seen now, hidden flag, opacity", a => { var id = a.Count == 0 ? null : World.ObjectIds.FirstOrDefault(x => x.StartsWith(a[0])); var line = "seen: " + (id == null ? "none" : CoopGame.SeenText(id)); Log.Info(line); return line; });
        Commands.Add(this, "coop.drawwatch", "coop.drawwatch [id start]: (tests) follow that object through the world view's drawing; without an id, what was counted since", a => { string line; if (a.Count == 0) line = "drawwatch: " + CoopGame.DrawWatchText(); else { var id = World.ObjectIds.FirstOrDefault(x => x.StartsWith(a[0])); line = "drawwatch: " + (id == null ? "none" : CoopGame.DrawWatch(id)); } Log.Info(line); return line; });
        Commands.Add(this, "coop.devices", "coop.devices: (tests) powered devices here (lights...): powered or not", a => { var line = "devices: " + CoopGame.DevicesText(); Log.Info(line); return line; });
        Commands.Add(this, "coop.chance", "coop.chance <attacker> <target>: (tests) the attacker's chance to hit the target with the weapon in hand, as the game previews it (Combat.ShotBreakdown)", a =>
        {
            if (a.Count < 2) return "usage";
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var at = World.Characters.FirstOrDefault(x => x.Name == a[0]); var to = World.Characters.FirstOrDefault(x => x.Name == a[1] && !x.IsDead);
            var s = at == null || to == null ? null : Combat.ShotBreakdown(at, to);
            var line = "chance: " + a[0] + " -> " + a[1] + ": " + (s == null ? "none" : (s.Chance * 100).ToString("0.0", ci) + "% at " + s.Distance.ToString("0.0", ci) + " tiles" + (s.Ranged ? " ranged" : " melee") + ", close " + (s.IfClose * 100).ToString("0.0", ci) + "%, lit " + (s.IfLit * 100).ToString("0.0", ci) + "%");
            Log.Info(line); return line;
        });
        Commands.Add(this, "coop.melee", "coop.melee <attacker> <target>: (tests) the attacker's melee hit chance on the target as the game's builders make it: weapon, sneak flag (the target's AI doesn't know the attacker), the parts", a =>
        {
            if (a.Count < 2) return "usage";
            var at = World.Characters.FirstOrDefault(x => x.Name == a[0]); var to = World.Characters.FirstOrDefault(x => x.Name == a[1] && !x.IsDead);
            var line = "melee: " + a[0] + " -> " + a[1] + ": " + (at == null || to == null ? "none" : CoopGame.MeleeText(at, to));
            Log.Info(line); return line;
        });
        Commands.Add(this, "coop.memory", "coop.memory <name>: (tests) whom that character's AI tracks: awareness, in sight, attitude", a =>
        {
            var c = a.Count < 1 ? null : World.Characters.FirstOrDefault(x => x.Name == a[0]);
            var line = "memory: " + (c == null ? "nobody" : c.Name + " " + CoopGame.MemoryText(c));
            Log.Info(line); return line;
        });
        Commands.Add(this, "coop.cooldowns", "coop.cooldowns <name>: (tests) that character's cooldowns (code=ms left/ms/flags)", a =>
        {
            var c = a.Count < 1 ? World.Player : World.Characters.FirstOrDefault(x => x.Name == a[0]);
            var line = "cooldowns: " + (c == null ? "?" : c.Name) + ": " + (c == null ? "none" : CoopGame.CooldownsText(c));
            Log.Info(line); return line;
        });
        Commands.Add(this, "coop.setlock", "coop.setlock <id start> <0|1>: (tests) that object's lock unlocked (0) or locked (1) at once (ObjectLock.SetLocked)", a =>
        {
            var id = a.Count < 2 ? null : World.ObjectIds.FirstOrDefault(x => x.StartsWith(a[0]));
            var o = id == null ? null : World.ObjectById(id); var l = o == null ? null : o.Lock;
            if (l == null) return "no lock";
            l.SetLocked(a[1] == "1");
            var line = "setlock: " + o.Name + " " + (l.IsLocked ? "locked" : "unlocked"); Log.Info(line); return line;
        });
        // A conversation of one line without answers: the game shows it over the speaker's head (zq.n1's floating text,
        // as a guard's "If you see any Lurkers, run."), not in the conversation window.
        string barkDialog = null;
        Commands.Add(this, "coop.bark", "coop.bark <name>: (tests) that character's one-line conversation (the game shows it as floating text)", a =>
        {
            var npc = a.Count < 1 ? null : World.Characters.FirstOrDefault(x => x.Name == a[0]);
            if (npc == null) return "nobody";
            if (barkDialog == null) barkDialog = Dialogs.Add(this, "bark", d => d.Line("l", "If you see any Lurkers, run."));
            bool ok = CoopGame.Bark(npc, barkDialog);
            var line = "bark: " + npc.Name + " " + ok + ", a conversation window up: " + Dialogs.IsShown; Log.Info(line); return line;
        });
        Commands.Add(this, "coop.trapobjs", "coop.trapobjs [names]: (tests) the zone's traps: id, name, place, discovered, known to each character named", a =>
        {
            var line = "traps: " + string.Join("; ", CoopCopies.AllObjects().Where(o => o.Trap != null).Select(o =>
            {
                var t = o.Trap;
                return o.EntityId.Substring(0, 8) + " " + o.Name + " @" + (int)o.Position.X + "," + (int)o.Position.Y + (t.IsDiscovered ? " discovered" : " hidden")
                    + string.Concat(a.Select(n => { var c = World.Characters.FirstOrDefault(x => x.Name == n); return c == null ? "" : " " + n + ":" + (t.KnownTo(c) ? "knows" : "no"); }).ToArray());
            }).ToArray());
            Log.Info(line);
            return line;
        });
    }
}
