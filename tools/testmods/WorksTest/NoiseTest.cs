// WorksTest: noises and investigations (Nov 30 2026, group J: Ai.CanInvestigate / Investigate / InvestigatingAt,
// Stealth.MakeNoise, ItemUse.Tile, Items.UseAt; the Noisemaker example). Lines start "j: ".
//   wt.jsetup [hostile]: a noise tile 5 tiles from the player; neutral Ironhead gunners "JNear" and "JNear2" 6-9 tiles
//     from it on discovered floor (the game's AI stops within 5), "JFar" 14+ tiles from it; a rathound "JHound"; with "hostile" also a
//     hostile gunner "JFoe" 5-9 tiles from it and 10+ from the player (the player at Stealth 250); then every character here with
//     CanInvestigate.
//   wt.jrefuse: Investigate refused for the player, a tile outside the area, no character, the rathound (then removed:
//     rathounds fight the gunners); InvestigatingAt before.
//   wt.jnoise [radius]: Stealth.MakeNoise at the tile (radius 10): who was sent; InvestigatingAt for each J character.
//   wt.jtrack [seconds]: every second, each J character's distance to the tile and InvestigatingAt (default 20 s).
//   wt.jflare [live]: the player throws a stock flare at the tile with Items.UseAt; Items.Using logs ItemUse.Tile and
//     cancels it ("live": not cancelled, thrown for real at a tile 3 tiles from the player, for comparing with the
//     Noisemaker: the flare left burning there).
//   wt.jthrow: the player gets a Noisemaker (if the example is installed) and throws it at the tile (Items.UseAt): the
//     example's Items.Landing makes the noise where it lands (its log line). Every Items.Landing is logged ("j: landing
//     ..."): the item, thrower, tile, ms since the last jthrow/jflare/jslot, AP and the item's count then.
//   wt.jafter: ms since the throw, the thrown item's count and the player's AP now, and how many new non-character
//     objects the zone has since the throw (World.ObjectIds; a burning flare is one).
//   wt.jslot: the Noisemaker into quick slot 0, and the tile's place on screen (for a real click: noise.sh).
//   wt.jcombat: a hostile rathound next to the player (god mode on); on the player's first turn a Noisemaker is thrown
//     at the tile with Items.UseAt (AP logged before; Items.Landing logs it after).
//   wt.jcodes: the item codes of the recipe's components.
//   wt.jsounds <text>: the game's sound ids containing text.
//   wt.jeffects <text>: VisualEffects.Names containing text.
//   wt.jobject <blueprint> [dx dy [blocking]]: World.SpawnObject(blueprint, tile) at the tile (+ dx, dy) (with
//     "blocking": the low-level SpawnObject(blueprint, area, at, true) at the tile's corner); its name, place, KindAt.
//   wt.jclear: the J characters despawned; a neutral Ironhead gunner "JWalker" 3-5 tiles from the tile (no noise sent
//     it anywhere yet: it only walks where it's told); the player's Throwing at 250.
//   wt.jtarget <landed|player|near|bag|prop|x y>: the tile for jthrow/jwalk/jpos: where the last throw landed, the
//     player's tile, discovered floor about 2.5 tiles from the player with floor all round (throws go wide),
//     wt.jbag's bag, a solid prop 2-5 tiles away; what stands on it (characters, objects) is remembered.
//   wt.jbag: the player drops an item (a loot bag where it stands; Containers.DropOnGround).
//   wt.jdevices: the Noisemakers' devices on the map (objects named Noisemaker), and whether what was on the target
//     tile is still there, unmoved (the bag too).
//   wt.jwalk <player|name> [dx dy | off]: the player or a J character walks to the tile (Character.WalkTo); "off": to
//     free floor 2+ steps from it.
//   wt.jpos <player|name> [dx dy]: where it stands and its distance to the tile.
//   wt.jremove: WorldObject.Remove on the last jobject (twice: the second is false).
//   wt.jeffect <name> [dx dy [seconds]]: VisualEffects.PlayAt at the tile (+ dx, dy); with seconds, VisualEffects.Play
//     looping it that long.
//   wt.jgone: how many of the effects the last wt.jlow / wt.jeffect played are still on the map.
//   wt.jtileat <x> <y>: the tile for jobject/jeffect: the free floor tile nearest that screen point.
//   wt.jlow: the low-level members and their refusals: SpawnObject(blueprint, area, at) at a fractional place, a
//     character blueprint, an area of no zone; VisualEffects.Play with loops/seconds, loops and seconds 0, no name, an
//     unknown one.
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class WorksTest
{
    Point jTile, jAimed;
    double jTrackLeft = -1, jTrackTick;
    bool jCancel, jCombat;
    System.Diagnostics.Stopwatch jSince;
    string jCode;
    System.Collections.Generic.ICollection<string> jObjects;
    WorldObject jObject;
    Point jLanded;
    Container jBag;
    Vector3 jBagAt;
    System.Collections.Generic.Dictionary<string, Vector3> jNearby;
    System.Collections.Generic.List<string> jEffectIds;

    void NoiseTest()
    {
        Func<string, Character> named = n => World.Characters.FirstOrDefault(c => c.Name == n);
        Func<Character, string> where = c => { var t = Ai.InvestigatingAt(c); return t == null ? "none" : t.Value.X + "," + t.Value.Y; };
        Func<Character, double> dist = c => Vector2.Distance(new Vector2(c.Position.X, c.Position.Y), new Vector2(jTile.X, jTile.Y));
        string[] names = { "JNear", "JNear2", "JFar", "JHound", "JFoe", "JWalker" };

        Commands.Add(this, "wt.jsetup", "wt.jsetup: a noise tile, gunners near and far from it, a hostile one, a rathound (NoiseTest.cs)", a =>
        {
            var p = World.Player; var at = p.Position;
            var pt = new Vector2(at.X, at.Y);
            jTile = World.FreeTilesNear((int)at.X, (int)at.Y, 6).OrderBy(t => Math.Abs(Vector2.Distance(new Vector2(t.X, t.Y), pt) - 5)).First();
            var tv = new Vector2(jTile.X, jTile.Y);
            var around = World.FreeTilesNear(jTile.X, jTile.Y, 22).Select(t => new { t, d = Vector2.Distance(new Vector2(t.X, t.Y), tv), fromPlayer = Vector2.Distance(new Vector2(t.X, t.Y), pt), seen = p.Area.KindAt(t.X, t.Y, true) == TileKind.Floor }).ToList();
            // Near ones 6-9 tiles from the tile (the game's AI stops within 5 of it) on discovered floor (drawn: in the
            // screenshots), away from the player.
            var near = around.Where(x => x.seen && x.d >= 6 && x.d <= 9 && x.fromPlayer > x.d - 1).OrderByDescending(x => x.d).Select(x => x.t).ToList();
            var far = around.Where(x => x.d >= 14).OrderBy(x => x.d).Select(x => x.t).FirstOrDefault();
            Log.Info("j: tile " + jTile.X + "," + jTile.Y + " in " + p.Area.Name + ", player at " + (int)at.X + "," + (int)at.Y + "; near tiles " + near.Count + ", far " + far.X + "," + far.Y);
            Character n1 = null, n2 = null, f = null, h = null, foe = null;
            if (near.Count > 0) n1 = World.Spawn("creatures\\generichumans\\ironheadgunner", p.Area, near[0].X, near[0].Y, Side.Neutral, 6);
            var second = near.Skip(1).OrderByDescending(t => Vector2.Distance(new Vector2(t.X, t.Y), new Vector2(near[0].X, near[0].Y))).FirstOrDefault();
            if (near.Count > 1) n2 = World.Spawn("creatures\\generichumans\\ironheadgunner", p.Area, second.X, second.Y, Side.Neutral, 2);
            if (far != default(Point)) f = World.Spawn("creatures\\generichumans\\ironheadgunner", p.Area, far.X, far.Y, Side.Neutral, 6);
            var hound = around.Where(x => x.d >= 3 && x.d <= 5).Select(x => x.t).FirstOrDefault();
            if (hound != default(Point)) h = World.Spawn("creatures\\rathound", p.Area, hound.X, hound.Y, Side.Neutral, 6);
            if (n1 != null) n1.Name = "JNear"; if (n2 != null) n2.Name = "JNear2"; if (f != null) f.Name = "JFar"; if (h != null) h.Name = "JHound";
            // "hostile": a hostile gunner too (facing away; the player at Stealth 250).
            if (a.Length > 0 && a[0] == "hostile")
            {
                p.SetBaseSkill("Stealth", 250);
                Log.Info("j: stealth " + p.Skill("Stealth"));
                // Out of the player's sight: 10+ tiles from them (behind the room's walls in the test save).
                var spot = around.Where(x => x.d >= 5 && x.d <= 9 && x.fromPlayer >= 10).OrderBy(x => x.d).Select(x => x.t).FirstOrDefault();
                if (spot != default(Point)) foe = World.Spawn("creatures\\generichumans\\ironheadgunner", p.Area, spot.X, spot.Y, Side.Hostile, 6);
                if (foe != null) foe.Name = "JFoe";
            }
            foreach (var c in new[] { n1, n2, f, h, foe }.Where(c => c != null))
                Log.Info("j: spawned " + c.Name + " at " + (int)c.Position.X + "," + (int)c.Position.Y + ", " + dist(c).ToString("0.0") + " from the tile, attitude " + c.Attitude + ", can investigate " + Ai.CanInvestigate(c));
            Log.Info("j: here: " + string.Join("; ", World.Characters.Select(c => c.Name + " (" + c.Attitude + ", " + (c.IsPlayer ? "player" : Ai.CanInvestigate(c) ? "investigates" : "no") + ")").ToArray()));
            Commands.CloseConsole();
            return "setup";
        });

        Commands.Add(this, "wt.jcodes", "wt.jcodes: item codes of the Noisemaker's recipe components (NoiseTest.cs)", a =>
        {
            foreach (var path in new[] { "components\\devices\\digitaltimer", "components\\scraps\\electronicscraps", "devices\\flare" }) Log.Info("j: code " + path + " = " + Items.Code(path) + " (" + Items.Name(path) + ")");
            return "codes";
        });

        Commands.Add(this, "wt.jrefuse", "wt.jrefuse: Investigate refusals, InvestigatingAt before any (NoiseTest.cs)", a =>
        {
            var p = World.Player; var n = named("JNear"); var h = named("JHound");
            Log.Info("j: refuse: player " + Ai.Investigate(p, jTile) + " (can " + Ai.CanInvestigate(p) + "), outside the area " + (n != null && Ai.Investigate(n, new Point(-1, 5)))
                + ", " + (n == null ? "-" : (n.Area.Width + 3) + " across " + Ai.Investigate(n, new Point(n.Area.Width + 3, 5))) + ", null " + Ai.Investigate(null, jTile) + " / " + Ai.CanInvestigate(null)
                + ", rathound " + (h == null ? "-" : Ai.Investigate(h, jTile) + " (can " + Ai.CanInvestigate(h) + ")")
                + "; JNear investigating " + (n == null ? "-" : where(n)));
            if (h != null) Log.Info("j: rathound despawned " + World.Despawn(h));     // rathounds fight the gunners
            return "refuse";
        });

        Commands.Add(this, "wt.jnoise", "wt.jnoise [radius]: Stealth.MakeNoise at the tile (NoiseTest.cs)", a =>
        {
            int radius = a.Length > 0 ? int.Parse(a[0]) : 10;
            var sent = Stealth.MakeNoise(jTile, radius);
            Log.Info("j: noise at " + jTile.X + "," + jTile.Y + " radius " + radius + ": sent " + sent.Count + " [" + string.Join(", ", sent.Select(c => c.Name).ToArray()) + "]");
            foreach (var n in names) { var c = named(n); if (c != null) Log.Info("j: " + n + " " + dist(c).ToString("0.0") + " from it, investigating " + where(c)); }
            Commands.CloseConsole();
            return "noise";
        });

        Commands.Add(this, "wt.jtrack", "wt.jtrack [seconds]: the J characters' distance to the tile every second (NoiseTest.cs)", a =>
        {
            jTrackLeft = a.Length > 0 ? double.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture) : 20; jTrackTick = 0;
            return "tracking";
        });
        GameEvents.Update.Add(this, e =>
        {
            if (jTrackLeft < 0) return;
            jTrackLeft -= e.Seconds; jTrackTick -= e.Seconds;
            if (jTrackLeft < 0) { Log.Info("j: track done"); return; }
            if (jTrackTick > 0) return;
            jTrackTick = 1;
            Log.Info("j: track " + string.Join("; ", names.Select(n => named(n)).Where(c => c != null).Select(c => c.Name + " " + dist(c).ToString("0.0") + (c.IsWalking ? " walking" : "") + " -> " + where(c) + (c.IsHostile ? (c.HasNoticed(World.Player) ? " noticed" : " unaware") : "")).ToArray()) + (Combat.InCombat ? "; COMBAT" : ""));
        });

        Items.Using.Add(this, u =>
        {
            if (u.Tile == null && !jCancel) return;
            Log.Info("j: using " + (u.Item == null ? "?" : u.Item.Code) + " by " + (u.Character == null ? "?" : u.Character.Name) + ", action " + u.Action + ", tile " + (u.Tile == null ? "none" : u.Tile.Value.X + "," + u.Tile.Value.Y) + ", target " + (u.Target ?? "null"));
            if (jCancel && u.Item != null && u.Item.Code == "flare") u.Cancel();
        });

        Func<Character, string> ap = c => Combat.InCombat ? Combat.ActionPoints(c).ToString() : "none (not in combat)";
        Action<string> started = code => { jAimed = jTile; jCode = code; jSince = System.Diagnostics.Stopwatch.StartNew(); jObjects = World.ObjectIds; };
        Items.Landing.Add(this, u =>
        {
            if (u.Tile != null) jLanded = u.Tile.Value;
            Log.Info("j: landing " + (u.Item == null ? "?" : u.Item.Code) + " by " + (u.Character == null ? "?" : u.Character.Name) + " at " + (u.Tile == null ? "none" : u.Tile.Value.X + "," + u.Tile.Value.Y)
                + " (aimed " + jAimed.X + "," + jAimed.Y + "), " + (jSince == null ? "-" : jSince.ElapsedMilliseconds.ToString()) + " ms after the use, AP " + (u.Character == null ? "-" : ap(u.Character))
                + ", count " + (u.Character == null || u.Item == null ? "-" : u.Character.Inventory.Count(u.Item.Code).ToString()));
        });
        Commands.Add(this, "wt.jafter", "wt.jafter: after a throw: time, count, AP, new objects (NoiseTest.cs)", a =>
        {
            var p = World.Player;
            var fresh = jObjects == null ? new string[0] : World.ObjectIds.Where(i => !jObjects.Contains(i)).ToArray();
            Log.Info("j: after " + (jSince == null ? "-" : jSince.ElapsedMilliseconds.ToString()) + " ms: " + jCode + " count " + (jCode == null ? "-" : p.Inventory.Count(jCode).ToString()) + ", AP " + ap(p) + ", new objects " + fresh.Length
                + string.Concat(fresh.Select(World.ObjectById).Where(o => o != null).Select(o => " [" + o.Name + " at " + (int)Math.Floor(o.Position.X) + "," + (int)Math.Floor(o.Position.Y) + "]").ToArray()));
            return "after";
        });
        Commands.Add(this, "wt.jflare", "wt.jflare [live]: a stock flare thrown at the tile with Items.UseAt, cancelled (NoiseTest.cs)", a =>
        {
            var p = World.Player;
            if (p.Inventory.Count("flare") < 1) p.Inventory.Add("devices\\flare", 1, false);
            var flare = p.Inventory.Items.FirstOrDefault(i => i.Code == "flare");
            if (a.Length > 0 && a[0] == "live")
            {
                var pp = new Vector2(p.Position.X, p.Position.Y);
                var spot = World.FreeTilesNear((int)pp.X, (int)pp.Y, 4).OrderBy(t => Math.Abs(Vector2.Distance(new Vector2(t.X, t.Y), pp) - 3)).First();
                int had = p.Inventory.Count("flare");
                started("flare");
                bool thrown = Items.UseAt(p, flare, spot);
                jAimed = spot;
                Log.Info("j: live flare at " + spot.X + "," + spot.Y + " UseAt " + thrown + ", flares " + had + " -> " + p.Inventory.Count("flare") + ", AP " + ap(p));
                Commands.CloseConsole();
                return "live flare";
            }
            jCancel = true;
            bool used = Items.UseAt(p, flare, jTile);
            bool outside = Items.UseAt(p, flare, new Point(-4, -4));
            jCancel = false;
            Log.Info("j: flare UseAt " + used + " (cancelled: Use's result is the queued action); outside the area " + outside + "; flares left " + p.Inventory.Count("flare"));
            Commands.CloseConsole();
            return "flare";
        });

        Commands.Add(this, "wt.jthrow", "wt.jthrow: a Noisemaker thrown at the tile with Items.UseAt (NoiseTest.cs)", a =>
        {
            var p = World.Player;
            const string path = "works\\Noisemaker\\noisemaker";
            if (!Items.Exists(path)) return "no Noisemaker";
            var code = Items.Code(path);
            if (p.Inventory.Count(code) < 2) p.Inventory.Add(path, 2, false);
            int before = p.Inventory.Count(code);
            var item = p.Inventory.Items.First(i => i.Code == code);
            started(code);
            bool used = Items.UseAt(p, item, jTile);
            Log.Info("j: noisemaker [" + code + "] " + item.Name + ", icon " + item.Definition.Icon + ", UseAt " + used + ", count " + before + " -> " + p.Inventory.Count(code));
            Commands.CloseConsole();
            return "thrown";
        });

        Commands.Add(this, "wt.jslot", "wt.jslot: a Noisemaker into quick slot 0, the tile's place on screen (NoiseTest.cs)", a =>
        {
            var p = World.Player;
            const string path = "works\\Noisemaker\\noisemaker";
            if (!Items.Exists(path)) return "no Noisemaker";
            var code = Items.Code(path);
            if (p.Inventory.Count(code) < 2) p.Inventory.Add(path, 2, false);
            var item = p.Inventory.Items.First(i => i.Code == code);
            bool slotted = p.Equipment.ToQuickSlot(item, 0);
            var at = World.ToScreen(new Vector3(jTile.X, jTile.Y, 0));
            started(code);
            Log.Info("j: slot " + slotted + ", count " + p.Inventory.Count(code) + ", quick slots [" + string.Join(", ", p.Equipment.QuickSlots.Select(i => i == null ? "-" : i.Code).ToArray()) + "], tile on screen " + (at == null ? "none" : (int)at.Value.X + " " + (int)at.Value.Y));
            Commands.CloseConsole();
            return "slotted";
        });

        Commands.Add(this, "wt.jcombat", "wt.jcombat: a fight; the Noisemaker thrown on the player's first turn (NoiseTest.cs)", a =>
        {
            var p = World.Player;
            Variables.Global.Set("wt_god", true);
            var pp = new Vector2(p.Position.X, p.Position.Y);
            var spot = World.FreeTilesNear((int)pp.X, (int)pp.Y, 4).OrderBy(t => Math.Abs(Vector2.Distance(new Vector2(t.X, t.Y), pp) - 2)).First();
            var r = World.Spawn("creatures\\rathound", p.Area, spot.X, spot.Y, Side.Hostile, 1);
            if (r != null) r.Name = "JBiter";
            jCombat = true;
            Log.Info("j: combat: rathound " + (r != null) + " at " + spot.X + "," + spot.Y);
            Commands.CloseConsole();
            return "combat";
        });
        // The throw a second into the player's turn (right at TurnStarted the game refused it once: UseAt False).
        double jCombatIn = -1;
        Combat.TurnStarted.Add(this, e => { if (jCombat && e.Character != null && e.Character.IsPlayer) { jCombat = false; jCombatIn = 1; } });
        GameEvents.Update.Add(this, e =>
        {
            if (jCombatIn < 0) return;
            jCombatIn -= e.Seconds;
            if (jCombatIn >= 0) return;
            var c = World.Player;
            if (c == null || !Combat.InCombat) return;
            const string path = "works\\Noisemaker\\noisemaker";
            if (!Items.Exists(path)) return;
            var code = Items.Code(path);
            if (c.Inventory.Count(code) < 1) c.Inventory.Add(path, 1, false);
            int before = c.Inventory.Count(code), apBefore = Combat.ActionPoints(c);
            started(code);
            bool used = Items.UseAt(c, c.Inventory.Items.First(i => i.Code == code), jTile);
            Log.Info("j: combat throw: AP " + apBefore + " -> " + Combat.ActionPoints(c) + " at once, UseAt " + used + ", count " + before + " -> " + c.Inventory.Count(code));
        });

        Func<string[], int, Point> jAt = (a, i) => { int dx = 0, dy = 0; if (a.Length > i + 1) { int.TryParse(a[i], out dx); int.TryParse(a[i + 1], out dy); } return new Point(jTile.X + dx, jTile.Y + dy); };
        Func<Vector3, string> jScreen = v => { var at = World.ToScreen(v); return at == null ? "none" : (int)at.Value.X + " " + (int)at.Value.Y; };
        Func<WorldObject, string> jDescribe = o => o == null ? "null" : o.Name + " at " + o.Position.X.ToString("0.00") + "," + o.Position.Y.ToString("0.00") + "," + o.Position.Z.ToString("0.00");
        Commands.Add(this, "wt.jeffects", "wt.jeffects <text>: the game's visual effect names containing text (NoiseTest.cs)", a =>
        {
            var t = a.Length > 0 ? a[0] : "";
            var all = VisualEffects.Names;
            var found = all.Where(i => i.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            Log.Info("j: effects '" + t + "' " + found.Count + " of " + all.Count + ": " + string.Join(" ", found.ToArray()));
            return found.Count + " effects";
        });
        Commands.Add(this, "wt.jobject", "wt.jobject <blueprint> [dx dy [blocking]]: World.SpawnObject at the tile (NoiseTest.cs)", a =>
        {
            if (a.Length < 1) return "blueprint?";
            if (jTile == Point.Zero) { var pp = World.Player.Position; jTile = new Point((int)pp.X + 2, (int)pp.Y + 2); }
            var t = jAt(a, 1);
            bool blocking = a.Length > 3 && a[3] == "blocking";
            jObject = blocking ? World.SpawnObject(a[0], World.Player.Area, new Vector3(t.X, t.Y, 0), true) : World.SpawnObject(a[0], t);
            Log.Info("j: object " + a[0] + (blocking ? " (low-level, blocking)" : "") + " on " + t.X + "," + t.Y + ": " + "kind " + World.Player.Area.KindAt(t.X, t.Y, false) + ", " + jDescribe(jObject) + (jObject == null ? "" : ", id " + jObject.EntityId + ", listed " + World.ObjectIds.Contains(jObject.EntityId)) + ", on screen " + jScreen(jObject == null ? new Vector3(t.X + 0.5f, t.Y + 0.5f, 0) : jObject.Position));
            Commands.CloseConsole();
            return jObject == null ? "none" : "placed";
        });
        // Walking onto the device's tile: the player or a J character ordered there (Character.MoveTo), then wt.jpos.
        Commands.Add(this, "wt.jwalk", "wt.jwalk <player|name> [dx dy | off]: WalkTo the tile, or off it (NoiseTest.cs)", a =>
        {
            var c = a.Length < 1 || a[0] == "player" ? World.Player : named(a[0]);
            if (c == null) return "who?";
            var t = a.Length > 1 && a[1] == "off"
                ? World.FreeTilesNear(jTile.X, jTile.Y, 4).Where(f => Math.Abs(f.X - jTile.X) + Math.Abs(f.Y - jTile.Y) >= 2).FirstOrDefault()
                : jAt(a, 1);
            bool ordered = c.WalkTo(t.X, t.Y);
            Log.Info("j: walk " + c.Name + " from " + c.Position.X.ToString("0.00") + "," + c.Position.Y.ToString("0.00") + " to " + t.X + "," + t.Y + " (kind " + c.Area.KindAt(t.X, t.Y, false) + "): ordered " + ordered);
            Commands.CloseConsole();
            return ordered ? "walking" : "refused";
        });
        Commands.Add(this, "wt.jpos", "wt.jpos <player|name> [dx dy]: where it stands, and how far from the tile (NoiseTest.cs)", a =>
        {
            var c = a.Length < 1 || a[0] == "player" ? World.Player : named(a[0]);
            if (c == null) return "who?";
            var t = jAt(a, 1);
            Log.Info("j: pos " + c.Name + " " + c.Position.X.ToString("0.00") + "," + c.Position.Y.ToString("0.00") + ", " + Vector2.Distance(new Vector2(c.Position.X, c.Position.Y), new Vector2(t.X, t.Y)).ToString("0.00") + " from " + t.X + "," + t.Y + (c.IsWalking ? ", walking" : ""));
            return "pos";
        });
        // Occupied tiles: what's on a tile (characters, objects) and where each stands, to see nothing was moved.
        Func<Point, System.Collections.Generic.Dictionary<string, Vector3>> onTile = t =>
        {
            var d = new System.Collections.Generic.Dictionary<string, Vector3>();
            foreach (var c in World.Characters.Where(c => c.Area == World.Player.Area && (int)Math.Round(c.Position.X) == t.X && (int)Math.Round(c.Position.Y) == t.Y)) d[c.Name] = c.Position;
            foreach (var o in World.ObjectIds.Select(World.ObjectById).Where(o => o != null && o.Name != "Noisemaker" && Vector2.Distance(new Vector2(o.Position.X, o.Position.Y), new Vector2(t.X + 0.5f, t.Y + 0.5f)) < 1.2f)) d[o.EntityId.Substring(0, 8) + (string.IsNullOrEmpty(o.Name) ? "" : " " + o.Name)] = o.Position;
            return d;
        };
        Func<System.Collections.Generic.Dictionary<string, Vector3>, string> listed = d => string.Join("; ", d.Select(kv => kv.Key + " " + kv.Value.X.ToString("0.00") + "," + kv.Value.Y.ToString("0.00")).ToArray());
        Commands.Add(this, "wt.jclear", "wt.jclear: the J characters despawned; a neutral gunner JWalker 3-5 tiles from the tile (NoiseTest.cs)", a =>
        {
            int gone = 0;
            foreach (var n in names) { var c = named(n); if (c != null && World.Despawn(c)) gone++; }
            var p = World.Player; var tv = new Vector2(jTile.X, jTile.Y);
            var spot = World.FreeTilesNear(jTile.X, jTile.Y, 6).Where(t => { var d = Vector2.Distance(new Vector2(t.X, t.Y), tv); return d >= 3 && d <= 5 && p.Area.KindAt(t.X, t.Y, true) == TileKind.Floor; }).FirstOrDefault();
            var w = spot == default(Point) ? null : World.Spawn("creatures\\generichumans\\ironheadgunner", p.Area, spot.X, spot.Y, Side.Neutral, 6);
            if (w != null) w.Name = "JWalker";
            p.SetBaseSkill("Throwing", 250);     // throws that land where they're aimed (two on one tile)
            Log.Info("j: clear: throwing " + p.Skill("Throwing") + ", " + gone + " despawned; JWalker " + (w == null ? "none" : "at " + spot.X + "," + spot.Y + ", can investigate " + Ai.CanInvestigate(w)));
            return "clear";
        });
        Commands.Add(this, "wt.jtarget", "wt.jtarget <landed|player|near|bag|prop|x y>: the tile for jthrow/jwalk/jpos (NoiseTest.cs)", a =>
        {
            var p = World.Player; var pp = new Vector2(p.Position.X, p.Position.Y);
            var w = a.Length > 0 ? a[0] : "landed";
            if (w == "landed") jTile = jLanded;
            else if (w == "player") jTile = new Point((int)Math.Round(p.Position.X), (int)Math.Round(p.Position.Y));
            else if (w == "near")
            {
                // A floor tile next to the player (1.5 tiles or less: the game's throw always lands on the tile aimed at
                // there; further out it scatters, 10% even at the best skill: ekm -> euf.b), with floor all round it if
                // there is such a spot, so the device steps (the same tile again, walking onto it) are deterministic.
                Func<Point, int, bool> open = (t, r) => { for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) if (p.Area.KindAt(t.X + dx, t.Y + dy, false) != TileKind.Floor) return false; return true; };
                var floor = World.FreeTilesNear((int)Math.Round(pp.X), (int)Math.Round(pp.Y), 3)
                    .Where(t => p.Area.KindAt(t.X, t.Y, true) == TileKind.Floor && Vector2.Distance(new Vector2(t.X, t.Y), pp) > 0.5f && Vector2.Distance(new Vector2(t.X, t.Y), pp) <= 1.45f)
                    .OrderBy(t => Vector2.Distance(new Vector2(t.X, t.Y), pp)).ToList();
                if (floor.Count == 0) return "no floor next to the player";
                jTile = floor.Where(t => open(t, 1)).Concat(floor).First();
            }
            else if (w == "bag" && jBag != null) jTile = new Point((int)Math.Floor(jBagAt.X), (int)Math.Floor(jBagAt.Y));
            else if (w == "prop")
            {
                // A solid prop (a locker, a table) 2-5 tiles away, discovered.
                var props = new System.Collections.Generic.List<Point>();
                for (int dy = -6; dy <= 6; dy++) for (int dx = -6; dx <= 6; dx++)
                {
                    var t = new Point((int)pp.X + dx, (int)pp.Y + dy); var d = Vector2.Distance(new Vector2(t.X, t.Y), pp);
                    if (d >= 2 && d <= 5 && p.Area.KindAt(t.X, t.Y, true) == TileKind.Prop) props.Add(t);
                }
                if (props.Count == 0) return "no prop";
                jTile = props.OrderBy(t => Math.Abs(Vector2.Distance(new Vector2(t.X, t.Y), pp) - 3)).First();
            }
            else if (a.Length > 1) jTile = new Point(int.Parse(a[0]), int.Parse(a[1]));
            jNearby = onTile(jTile);
            Log.Info("j: target " + w + " " + jTile.X + "," + jTile.Y + " (kind " + p.Area.KindAt(jTile.X, jTile.Y, false) + ", " + Vector2.Distance(new Vector2(jTile.X, jTile.Y), pp).ToString("0.0") + " from the player): on it " + listed(jNearby));
            return "target";
        });
        Commands.Add(this, "wt.jbag", "wt.jbag: the player drops an item where it stands (a loot bag) (NoiseTest.cs)", a =>
        {
            var p = World.Player;
            p.Inventory.Add("components\\scraps\\electronicscraps", 1, false);
            var item = p.Inventory.Items.FirstOrDefault(i => i.Code == "electronicScraps");
            bool out_ = item != null && p.Inventory.Remove(item);
            jBag = out_ ? Containers.DropOnGround(p, item) : null;
            if (jBag != null) jBagAt = jBag.Position;
            Log.Info("j: bag " + (jBag == null ? "none" : jBag.EntityId.Substring(0, 8) + " at " + jBagAt.X.ToString("0.00") + "," + jBagAt.Y.ToString("0.00") + ", items " + jBag.Items.Count));
            return "bag";
        });
        // The Noisemakers' devices on the map now, and whether what was on the target tile (wt.jtarget) is still where it was.
        Commands.Add(this, "wt.jdevices", "wt.jdevices: Noisemaker devices on the map; the target tile's things unmoved (NoiseTest.cs)", a =>
        {
            var devices = World.ObjectIds.Select(World.ObjectById).Where(o => o != null && o.Name == "Noisemaker").ToList();
            var now = onTile(jTile);
            // (a burning flare from an earlier throw goes out by itself: not counted)
            int moved = jNearby == null ? 0 : jNearby.Count(kv => !kv.Key.EndsWith(" Flare") && (!now.ContainsKey(kv.Key) || Vector3.Distance(now[kv.Key], kv.Value) > 0.05f));
            Log.Info("j: devices " + devices.Count + (devices.Count > 0 ? " [" + string.Join(" ", devices.Select(o => o.Position.X.ToString("0.00") + "," + o.Position.Y.ToString("0.00")).ToArray()) + "]" : "")
                + "; on " + jTile.X + "," + jTile.Y + ": " + (jNearby == null ? "-" : jNearby.Count + " before, " + moved + " moved or gone") + (jBag != null ? "; bag listed " + World.ObjectIds.Contains(jBag.EntityId) + " at " + jBag.Position.X.ToString("0.00") + "," + jBag.Position.Y.ToString("0.00") + " (was " + jBagAt.X.ToString("0.00") + "," + jBagAt.Y.ToString("0.00") + ")" : "")
                + " | now " + listed(now));
            return devices.Count + " devices";
        });
        Commands.Add(this, "wt.jtileat", "wt.jtileat <x> <y>: the tile for jobject/jeffect: the free floor tile nearest that screen point (NoiseTest.cs)", a =>
        {
            int sx = int.Parse(a[0]), sy = int.Parse(a[1]); var pp = World.Player.Position;
            jTile = World.FreeTilesNear((int)pp.X, (int)pp.Y, 12).OrderBy(t => { var v = World.ToScreen(new Vector3(t.X + 0.5f, t.Y + 0.5f, 0)); return v == null ? 1e9 : Vector2.Distance(v.Value, new Vector2(sx, sy)); }).First();
            Log.Info("j: tile " + jTile.X + "," + jTile.Y + " on screen " + jScreen(new Vector3(jTile.X + 0.5f, jTile.Y + 0.5f, 0)));
            return "tile";
        });
        Commands.Add(this, "wt.jremove", "wt.jremove: the last jobject removed (NoiseTest.cs)", a =>
        {
            if (jObject == null) return "no object";
            var id = jObject.EntityId;
            bool first = jObject.Remove(), second = jObject.Remove();
            Log.Info("j: remove " + first + ", again " + second + ", listed " + World.ObjectIds.Contains(id));
            return "removed";
        });
        Commands.Add(this, "wt.jeffect", "wt.jeffect <name> [dx dy]: VisualEffects.PlayAt at the tile (NoiseTest.cs)", a =>
        {
            if (a.Length < 1) return "name?";
            if (jTile == Point.Zero) { var pp = World.Player.Position; jTile = new Point((int)pp.X + 2, (int)pp.Y + 2); }
            var t = jAt(a, 1);
            var before = World.ObjectIds;
            double secs = 0;
            bool played = a.Length > 3 && double.TryParse(a[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out secs) && secs > 0
                ? VisualEffects.Play(a[0], World.Player.Area, new Vector3(t.X + 0.5f, t.Y + 0.5f, 0), 0, secs)
                : VisualEffects.PlayAt(a[0], t);
            jEffectIds = World.ObjectIds.Where(i => !before.Contains(i)).ToList();
            Log.Info("j: effect " + a[0] + " on " + t.X + "," + t.Y + " (screen " + jScreen(new Vector3(t.X + 0.5f, t.Y + 0.5f, 0)) + "): " + played + ", new objects " + World.ObjectIds.Count(i => !before.Contains(i)));
            Commands.CloseConsole();
            return played ? "played" : "not played";
        });
        Commands.Add(this, "wt.jlow", "wt.jlow: SpawnObject / VisualEffects.Play low-level members and refusals (NoiseTest.cs)", a =>
        {
            var p = World.Player; var area = p.Area;
            if (jTile == Point.Zero) { var pp = p.Position; jTile = new Point((int)pp.X + 2, (int)pp.Y + 2); }
            var at = new Vector3(jTile.X + 0.3f, jTile.Y + 0.6f, 0);
            var o = World.SpawnObject("objects\\items\\bucket", area, at);
            var c = World.SpawnObject("creatures\\rathound", area, new Vector3(jTile.X, jTile.Y, 0));
            var none = World.SpawnObject("objects\\items\\nosuchthing", area, at);
            bool removed = o != null && o.Remove();
            var before = World.ObjectIds;
            bool looped = VisualEffects.Play("smallspark", area, new Vector3(jTile.X + 0.5f, jTile.Y + 0.5f, 0), 3, 0);
            var afterLooped = World.ObjectIds;
            bool timed = VisualEffects.Play("electricity", area, new Vector3(jTile.X + 0.5f, jTile.Y + 0.5f, 0), 0, 1.5);
            Log.Info("j: low effects: looped " + string.Join(" ", afterLooped.Where(i => !before.Contains(i)).Select(i => i.Substring(0, 8)).ToArray()) + ", timed " + string.Join(" ", World.ObjectIds.Where(i => !afterLooped.Contains(i)).Select(i => i.Substring(0, 8)).ToArray()));
            int fresh = World.ObjectIds.Count(i => !before.Contains(i));
            bool both0 = VisualEffects.Play("smallspark", area, at, 0, 0), noAnimation = VisualEffects.Play("spark", area, at), noName = VisualEffects.Play("", area, at), unknown = VisualEffects.Play("nosucheffect", area, at), noArea = VisualEffects.Play("spark", null, at);
            Log.Info("j: low object " + jDescribe(o) + " (asked " + at.X.ToString("0.00") + "," + at.Y.ToString("0.00") + (o == null ? "" : ", its middle " + (o.Position.X - at.X).ToString("0.00") + "," + (o.Position.Y - at.Y).ToString("0.00") + " further") + "), removed " + removed + "; character " + (c == null ? "null" : "placed") + ", unknown " + (none == null ? "null" : "placed")
                + "; effects looped " + looped + ", timed " + timed + ", new objects " + fresh + "; refused: both 0 " + both0 + ", no animation " + noAnimation + ", no name " + noName + ", unknown " + unknown + ", no area " + noArea);
            jEffectIds = World.ObjectIds.Where(i => !before.Contains(i)).ToList();
            return "low";
        });
        Commands.Add(this, "wt.jgone", "wt.jgone: are the effects from wt.jlow / wt.jeffect still on the map (NoiseTest.cs)", a =>
        {
            var ids = World.ObjectIds;
            Log.Info("j: gone: " + (jEffectIds == null ? "-" : jEffectIds.Count(i => ids.Contains(i)) + " of " + jEffectIds.Count + " left") + (jEffectIds == null ? "" : string.Concat(jEffectIds.Where(i => ids.Contains(i)).Select(i => " [" + i.Substring(0, 8) + "]").ToArray())));
            return "gone";
        });

        Commands.Add(this, "wt.jsounds", "wt.jsounds <text>: the game's sound ids containing text (NoiseTest.cs)", a =>
        {
            var t = a.Length > 0 ? a[0] : "";
            var ids = Sound.Ids.Where(i => i.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            Log.Info("j: sounds '" + t + "' " + ids.Count + ": " + string.Join(" ", ids.ToArray()));
            return ids.Count + " sounds";
        });
    }
}
