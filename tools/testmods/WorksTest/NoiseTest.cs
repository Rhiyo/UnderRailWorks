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

    void NoiseTest()
    {
        Func<string, Character> named = n => World.Characters.FirstOrDefault(c => c.Name == n);
        Func<Character, string> where = c => { var t = Ai.InvestigatingAt(c); return t == null ? "none" : t.Value.X + "," + t.Value.Y; };
        Func<Character, double> dist = c => Vector2.Distance(new Vector2(c.Position.X, c.Position.Y), new Vector2(jTile.X, jTile.Y));
        string[] names = { "JNear", "JNear2", "JFar", "JHound", "JFoe" };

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
            if (near.Count > 0) n1 = World.Spawn("creatures\\generichumans\\ironheadgunner", p.Area, near[0].X, near[0].Y, SpawnSide.Neutral, 6);
            var second = near.Skip(1).OrderByDescending(t => Vector2.Distance(new Vector2(t.X, t.Y), new Vector2(near[0].X, near[0].Y))).FirstOrDefault();
            if (near.Count > 1) n2 = World.Spawn("creatures\\generichumans\\ironheadgunner", p.Area, second.X, second.Y, SpawnSide.Neutral, 2);
            if (far != default(Point)) f = World.Spawn("creatures\\generichumans\\ironheadgunner", p.Area, far.X, far.Y, SpawnSide.Neutral, 6);
            var hound = around.Where(x => x.d >= 3 && x.d <= 5).Select(x => x.t).FirstOrDefault();
            if (hound != default(Point)) h = World.Spawn("creatures\\rathound", p.Area, hound.X, hound.Y, SpawnSide.Neutral, 6);
            if (n1 != null) n1.Name = "JNear"; if (n2 != null) n2.Name = "JNear2"; if (f != null) f.Name = "JFar"; if (h != null) h.Name = "JHound";
            // "hostile": a hostile gunner too (facing away; the player at Stealth 250).
            if (a.Length > 0 && a[0] == "hostile")
            {
                p.SetBaseSkill("Stealth", 250);
                Log.Info("j: stealth " + p.Skill("Stealth"));
                // Out of the player's sight: 10+ tiles from them (behind the room's walls in the test save).
                var spot = around.Where(x => x.d >= 5 && x.d <= 9 && x.fromPlayer >= 10).OrderBy(x => x.d).Select(x => x.t).FirstOrDefault();
                if (spot != default(Point)) foe = World.Spawn("creatures\\generichumans\\ironheadgunner", p.Area, spot.X, spot.Y, SpawnSide.Hostile, 6);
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
        GameEvents.Update.Add(this, dt =>
        {
            if (jTrackLeft < 0) return;
            jTrackLeft -= dt; jTrackTick -= dt;
            if (jTrackTick > 0) return;
            jTrackTick = 1;
            Log.Info("j: track " + string.Join("; ", names.Select(n => named(n)).Where(c => c != null).Select(c => c.Name + " " + dist(c).ToString("0.0") + (c.IsWalking ? " walking" : "") + " -> " + where(c) + (c.IsHostile ? (c.HasNoticed(World.Player) ? " noticed" : " unaware") : "")).ToArray()) + (Combat.InCombat ? "; COMBAT" : ""));
            if (jTrackLeft < 0) Log.Info("j: track done");
        });

        Items.Using.Add(this, u =>
        {
            if (u.Tile == null && !jCancel) return;
            Log.Info("j: using " + (u.Item == null ? "?" : u.Item.Code) + " by " + (u.Character == null ? "?" : u.Character.Name) + ", action " + u.Action + ", tile " + (u.Tile == null ? "none" : u.Tile.Value.X + "," + u.Tile.Value.Y) + ", target " + (u.Target ?? "null"));
            if (jCancel && u.Item != null && u.Item.Code == "flare") u.Cancel = true;
        });

        Func<Character, string> ap = c => Combat.InCombat ? Combat.ActionPoints(c).ToString() : "none (not in combat)";
        Action<string> started = code => { jAimed = jTile; jCode = code; jSince = System.Diagnostics.Stopwatch.StartNew(); jObjects = World.ObjectIds; };
        Items.Landing.Add(this, u =>
        {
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
            var r = World.Spawn("creatures\\rathound", p.Area, spot.X, spot.Y, SpawnSide.Hostile, 1);
            if (r != null) r.Name = "JBiter";
            jCombat = true;
            Log.Info("j: combat: rathound " + (r != null) + " at " + spot.X + "," + spot.Y);
            Commands.CloseConsole();
            return "combat";
        });
        // The throw a second into the player's turn (right at TurnStarted the game refused it once: UseAt False).
        double jCombatIn = -1;
        Combat.TurnStarted.Add(this, c => { if (jCombat && c != null && c.IsPlayer) { jCombat = false; jCombatIn = 1; } });
        GameEvents.Update.Add(this, dt =>
        {
            if (jCombatIn < 0) return;
            jCombatIn -= dt;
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

        Commands.Add(this, "wt.jsounds", "wt.jsounds <text>: the game's sound ids containing text (NoiseTest.cs)", a =>
        {
            var t = a.Length > 0 ? a[0] : "";
            var ids = Sound.Ids.Where(i => i.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            Log.Info("j: sounds '" + t + "' " + ids.Count + ": " + string.Join(" ", ids.ToArray()));
            return ids.Count + " sounds";
        });
    }
}
