// Copies of map objects and scenery state (WorldObject.Snapshot, World.SpawnCopy, WorldObject.SceneryState /
// SetSceneryState, World.AllObjects, WorldObject.Trap): what co-op's joiners need of things made or changed during play.
//   wt.scenery mark|diff: every object's SceneryState (World.AllObjects), timed; diff: those changed since mark.
//   wt.snap <id start>: an object's Snapshot.
//   wt.recopy <id start>: Snapshot, Remove, SpawnCopy (the same id back, as a passive copy); both snapshots logged.
//   wt.stfm <id start> <codes|none>: the game's own map job "set tile formation modifiers" (bcy, "STFM", run by
//     the game's map scripts: gates, rubble, barriers) on that object, by GameCode; its SceneryState after.
//   wt.objstate <id start> [state]: an object's SceneryState (with state: SetSceneryState first).
//   wt.freefrom <x> <y>: a free floor tile 2 or 3 tiles from there (World.FreeTilesNear), as "free x y".
//   wt.walkto <name> <x> <y>: that character walks to a tile (Character.WalkTo); wt.at <name>: where it stands.
//   wt.despawnnpc: the nearest character to the player that isn't in the party taken away (World.Despawn), as a
//     script sends one off.
//   wt.trapobjs [names]: the zone's traps (WorldObject.Trap): id, name, place, discovered, known to each character named.
// coop-objects.sh runs them.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnderRailWorks;

public sealed partial class WorksTest
{
    Dictionary<string, string> sceneryMark;

    static WorldObject ObjectStarting(string start)
    {
        var id = start == null ? null : World.ObjectIds.FirstOrDefault(x => x.StartsWith(start));
        return id == null ? null : World.ObjectById(id);
    }

    void CopyTest()
    {
        Commands.Add(this, "wt.scenery", "wt.scenery mark|diff: every object's SceneryState, timed; diff: those changed since mark (CopyTest.cs)", a =>
        {
            var sw = Stopwatch.StartNew();
            var all = World.AllObjects;
            var states = new Dictionary<string, string>();
            foreach (var o in all) states[o.EntityId] = o.SceneryState;
            sw.Stop();
            var line = "scenery: " + states.Count + " objects in " + sw.ElapsedMilliseconds + " ms";
            if (a.Count > 0 && a[0] == "diff" && sceneryMark != null)
            {
                var changed = states.Where(kv => { string had; return sceneryMark.TryGetValue(kv.Key, out had) && had != kv.Value; }).ToList();
                var added = states.Keys.Count(k => !sceneryMark.ContainsKey(k)); var gone = sceneryMark.Keys.Count(k => !states.ContainsKey(k));
                line += ", changed " + changed.Count + ", new " + added + ", gone " + gone + ": " + string.Join("; ", changed.Take(12).Select(kv => kv.Key.Substring(0, 8) + " " + World.ObjectById(kv.Key).Name + " " + sceneryMark[kv.Key] + " -> " + kv.Value).ToArray());
            }
            else sceneryMark = states;
            Log.Info(line);
            return line;
        });
        Commands.Add(this, "wt.snap", "wt.snap <id start>: an object's Snapshot (CopyTest.cs)", a =>
        {
            var o = ObjectStarting(a.Count > 0 ? a[0] : null);
            var s = o == null ? "none" : o.Snapshot();
            Log.Info("snap: " + s);
            return s;
        });
        Commands.Add(this, "wt.recopy", "wt.recopy <id start>: Snapshot, Remove, SpawnCopy: the same id back as a passive copy (CopyTest.cs)", a =>
        {
            var o = ObjectStarting(a.Count > 0 ? a[0] : null);
            if (o == null) return "none";
            var before = o.Snapshot(); var id = o.EntityId;
            bool removed = o.Remove();
            var c = World.SpawnCopy(before);
            var after = c == null ? null : c.Snapshot();
            var t = c == null ? null : c.Trap;
            var line = "recopy " + id.Substring(0, 8) + ": removed " + removed + ", copy " + (c == null ? "none" : c.EntityId == id ? "same id" : "other id " + c.EntityId) + ", found " + (World.ObjectById(id) != null)
                + ", trap " + (t == null ? "none" : "discovered " + t.IsDiscovered + " detect " + t.DetectDifficulty + " disarm " + t.DisarmDifficulty) + ", snapshot " + (after == before ? "equal" : "differs");
            Log.Info(line);
            if (after != before) { Log.Info("recopy before: " + before); Log.Info("recopy after: " + after); }
            return line;
        });
        Commands.Add(this, "wt.stfm", "wt.stfm <id start> <codes|none>: the game's \"set tile formation modifiers\" map job on that object (CopyTest.cs)", a =>
        {
            var o = ObjectStarting(a.Count > 0 ? a[0] : null);
            if (o == null || a.Count < 2) return "none";
            var job = GameCode.Type("T02055"); var codes = GameCode.Type("T02333");
            if (job == null || codes == null) return "no game code";
            var bytes = a[1] == "none" ? new byte[0] : a[1].Split(',').Select(byte.Parse).ToArray();
            var j = Activator.CreateInstance(job, true);
            GameCode.Field("T02055", "F1").SetValue(j, Activator.CreateInstance(codes, new object[] { (IEnumerable<byte>)bytes }));
            GameCode.Field("T02055", "F2").SetValue(j, (Guid?)new Guid(o.EntityId));
            GameCode.Field("T02055", "F3").SetValue(j, o.Area.Name);     // the job finds the object in the zone's area by this name
            var before = o.SceneryState;
            GameCode.Method("T02055", "M7").Invoke(j, new object[] { null, null, null });
            var line = "stfm " + o.EntityId.Substring(0, 8) + " " + o.Name + " @" + o.Position.X + "," + o.Position.Y + ": " + before + " -> " + o.SceneryState;
            Log.Info(line);
            return line;
        });
        Commands.Add(this, "wt.objstate", "wt.objstate <id start> [state]: an object's SceneryState (with state: SetSceneryState first) (CopyTest.cs)", a =>
        {
            var o = ObjectStarting(a.Count > 0 ? a[0] : null);
            if (o == null) return "none";
            string set = a.Count > 1 ? " set " + o.SetSceneryState(a[1]) : "";
            var line = "objstate " + o.EntityId.Substring(0, 8) + " " + o.Name + set + ": " + o.SceneryState;
            Log.Info(line);
            return line;
        });
        Commands.Add(this, "wt.freefrom", "wt.freefrom <x> <y>: a free floor tile 2 or 3 tiles from there (CopyTest.cs)", a =>
        {
            int x = int.Parse(a[0]), y = int.Parse(a[1]);
            var t = World.FreeTilesNear(x, y, 3).Where(p => Math.Max(Math.Abs(p.X - x), Math.Abs(p.Y - y)) >= 2).Cast<Microsoft.Xna.Framework.Point?>().FirstOrDefault();
            var line = t == null ? "free none" : "free " + t.Value.X + " " + t.Value.Y;
            Log.Info("freefrom " + x + "," + y + ": " + line);
            return line;
        });
        Commands.Add(this, "wt.walkto", "wt.walkto <name> <x> <y>: that character walks to a tile (Character.WalkTo) (CopyTest.cs)", a =>
        {
            var c = a.Count > 2 ? World.Characters.FirstOrDefault(x => x.Name == a[0]) : null;
            if (c == null) return "none";
            var line = "walkto " + c.Name + " from " + c.Position.X.ToString("0.00") + "," + c.Position.Y.ToString("0.00") + " to " + a[1] + "," + a[2] + ": " + c.WalkTo(int.Parse(a[1]), int.Parse(a[2]));
            Log.Info(line);
            return line;
        });
        Commands.Add(this, "wt.at", "wt.at <name>: where that character stands, and whether it is walking (CopyTest.cs)", a =>
        {
            var c = a.Count > 0 ? World.Characters.FirstOrDefault(x => x.Name == a[0]) : null;
            var line = c == null ? "none" : "at " + c.Name + " " + c.Position.X.ToString("0.00") + "," + c.Position.Y.ToString("0.00") + (c.IsWalking ? " walking" : " still");
            Log.Info(line);
            return line;
        });
        Commands.Add(this, "wt.despawnnpc", "wt.despawnnpc: the nearest character outside the party taken away, as a script sends one off (CopyTest.cs)", a =>
        {
            var p = World.Player;
            var c = p == null ? null : World.CharactersNear(p.Position, 60).FirstOrDefault(x => !x.IsPlayer && !Party.Contains(x) && x.Name != "Mira");
            var line = c == null ? "despawnnpc: none" : "despawnnpc " + c.Name + " " + c.EntityId.Substring(0, 8) + ": " + World.Despawn(c);
            Log.Info(line);
            return line;
        });
        Commands.Add(this, "wt.hp", "wt.hp [heal] <name>,<name>...: each character's health, attitude, faction, place and whether it is in combat or dead; heal: full health first (CopyTest.cs)", a =>
        {
            bool heal = a.Count > 0 && a[0] == "heal";
            var line = "hp: " + string.Join("; ", string.Join(" ", a.Skip(heal ? 1 : 0).ToArray()).Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).Select(n =>
            {
                var c = World.Characters.FirstOrDefault(x => x.Name == n);
                if (c != null && heal && !c.IsDead) c.Health = c.MaxHealth;
                return c == null ? n + " gone" : n + " " + (int)c.Health + "/" + (int)c.MaxHealth + " " + c.Attitude + " f=" + c.Faction + (c.IsInCombat ? " combat" : "") + (c.IsDead ? " dead" : "") + " @" + c.Position.X.ToString("0.0") + "," + c.Position.Y.ToString("0.0");
            }).ToArray()) + (Combat.InCombat ? " [in combat]" : "");
            Log.Info(line);
            return line;
        });
        Commands.Add(this, "wt.trapobjs", "wt.trapobjs [names]: the zone's traps: id, name, place, discovered, known to each character named (CopyTest.cs)", a =>
        {
            var line = "traps: " + string.Join("; ", World.AllObjects.Where(o => o.Trap != null).Select(o =>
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
