// WorksTest: feats, shots, notice, mod abilities, spawning, traps and mod skills for any character (Nov 30 2026, group
// B2). Lines start "b2: ".
//   wt.b2feat: Works Grit given and removed (OnLose, Strength back), taken with a feat point (Character.TakeFeat), its
//     CanTake; nimble (WorksTest's requirements: level 9, Agility 12) refused with the reason; the stock feat nimble
//     given art/feat.png (a red square, yellow circle) as its icon (Feats.SetIcon); "wt.b2feat show" also gives the
//     player nimble, to see the icon on the character sheet.
//   wt.b2spawn: in the player's area a neutral Ironhead gunner facing east (2) "B2Gun" and a PlayerOnly foundry worker
//     facing south (4) "B2Pal" (Facing, faction, passive, attitude logged; then made Neutral); then each other area of the zone gets a
//     neutral foundry worker "B2Far" (its area logged).
//   wt.b2side: B2Pal through every SpawnSide (Character.SetSide): faction, passive, attitude to the player each time.
//   wt.b2look: Combat.ShotBreakdown B2Gun -> player and the player's own at B2Gun; Stealth.Notice / NoticesAt
//     B2Gun -> B2Pal, and the player's.
//   wt.b2ability: Zap used as B2Gun on the player (CanUse, UseAs, its cooldown), CooldownLeft set; Second Wind off
//     Works' bar and its icon (Ui.AbilityIcon) put on the HUD at 20, 200 instead (wt.b2bar puts it back).
//   wt.b2skill: Survival (set to 10 points) for the player and for B2Gun, and what 10 points would give B2Gun.
//   wt.b2trap: the nearest trap the player doesn't know (after wt.b22): Reveal for the player, KnownTo and
//     IsDiscovered before and after; then Reveal for B2Gun if it's here.
using System;
using System.Linq;
using UnderRailWorks;

public sealed partial class WorksTest
{
    UiElement b2Icon;

    void ActorsTest()
    {
        grit.OnLose += who => Log.Info("b2: grit lost by " + who.Name + ", Strength " + who.Ability("Strength"));
        Func<string, Character> named = n => World.Characters.FirstOrDefault(c => c.Name == n);

        Commands.Add(this, "wt.b2feat", "wt.b2feat: a feat given, removed, taken with a point; CanTake; a stock feat's icon (ActorsTest.cs)", a =>
        {
            var p = World.Player;
            Feats.Remove(p, grit.Key);
            int str0 = p.Ability("Strength");
            bool gave = Feats.Give(p, grit.Key);
            int str1 = p.Ability("Strength");
            bool removed = Feats.Remove(p, grit.Key);
            Log.Info("b2: grit give " + gave + " Strength " + str0 + " -> " + str1 + "; remove " + removed + " -> " + p.Ability("Strength") + ", has " + p.HasFeat(grit.Key) + "; remove again " + Feats.Remove(p, grit.Key));
            string why;
            bool can = Feats.CanTake(p, grit.Key, out why);
            int points = p.FeatPoints;
            p.FeatPoints = 1;
            bool took = p.TakeFeat(grit.Name);
            Log.Info("b2: grit can take " + can + " (" + (why ?? "-") + "); took with a point " + took + ", points left " + p.FeatPoints + ", has " + p.HasFeat(grit.Key) + "; can take now " + Feats.CanTake(p, grit.Key, out why) + " (" + why + ")");
            Feats.Remove(p, grit.Key);
            p.FeatPoints = points;
            bool nimble = Feats.CanTake(p, "nimble", out why);
            Log.Info("b2: nimble can take " + nimble + " (" + why + "); no such feat " + Feats.CanTake(p, "noSuchFeat", out why) + " (" + why + ")");
            Log.Info("b2: nimble icon set " + Feats.SetIcon(this, "nimble", "art/feat.png") + ", no such feat " + Feats.SetIcon(this, "noSuchFeat", "art/feat.png"));
            if (a.Length > 0 && a[0] == "show") Log.Info("b2: nimble given to look at its icon: " + Feats.Give(p, "nimble"));
            Commands.CloseConsole();
            return "feat";
        });

        Commands.Add(this, "wt.b2spawn", "wt.b2spawn: B2Gun, B2Pal next to the player, B2Far in each other area (ActorsTest.cs)", a =>
        {
            var p = World.Player; var at = p.Position;
            var tiles = World.FreeTilesNear((int)at.X, (int)at.Y, 4).Skip(6).ToList();
            var gun = World.Spawn("creatures\\generichumans\\ironheadgunner", p.Area, tiles[0].X, tiles[0].Y, SpawnSide.Neutral, 2);
            if (gun != null) gun.Name = "B2Gun";
            var pal = World.Spawn("creatures\\generichumans\\foundryworker", p.Area, tiles[3].X, tiles[3].Y, SpawnSide.PlayerOnly, 4);
            if (pal != null) pal.Name = "B2Pal";
            foreach (var c in new[] { gun, pal }.Where(c => c != null))
                Log.Info("b2: spawned " + c.Name + " in " + c.Area.Name + " facing " + c.Facing + ", faction " + c.Faction + ", passive " + c.Passive + ", attitude " + c.Attitude);
            if (pal != null) pal.SetSide(SpawnSide.Neutral);     // no fight: the later checks want the game out of combat
            var others = World.ZoneAreas.Where(x => x.Name != p.Area.Name).ToList();
            Log.Info("b2: zone " + World.ZoneId + " areas " + string.Join(", ", World.ZoneAreas.Select(x => x.Name)));
            foreach (var area in others)
            {
                Character far = null;
                for (int y = area.Height / 2; y < area.Height && far == null; y += 3)
                    for (int x = area.Width / 2; x < area.Width && far == null; x += 3)
                    {
                        var free = World.FreeTilesNear(area, x, y, 2).FirstOrDefault();
                        if (free == default(Microsoft.Xna.Framework.Point)) continue;
                        far = World.Spawn("creatures\\generichumans\\foundryworker", area, free.X, free.Y, SpawnSide.Neutral, 6);
                    }
                if (far != null) far.Name = "B2Far";
                Log.Info("b2: far spawn into " + area.Name + ": " + (far == null ? "none" : far.Name + " in " + far.Area.Name + " at " + far.Position + " facing " + far.Facing + ", in characters " + World.Characters.Any(c => c.Name == "B2Far")));
            }
            Commands.CloseConsole();
            return "spawned";
        });

        Commands.Add(this, "wt.b2side", "wt.b2side: B2Pal through every SpawnSide (ActorsTest.cs)", a =>
        {
            var pal = named("B2Pal");
            if (pal == null) return "no B2Pal";
            foreach (SpawnSide side in Enum.GetValues(typeof(SpawnSide)))
            {
                pal.SetSide(side);
                Log.Info("b2: side " + side + ": faction " + pal.Faction + ", passive " + pal.Passive + ", attitude " + pal.Attitude);
            }
            pal.SetSide(SpawnSide.Neutral);
            return "sides";
        });

        Commands.Add(this, "wt.b2look", "wt.b2look: shot breakdown and notice for B2Gun (ActorsTest.cs)", a =>
        {
            var p = World.Player; var gun = named("B2Gun"); var pal = named("B2Pal");
            if (gun == null || pal == null) return "no B2Gun / B2Pal";
            Func<Shot, string> shot = s => s == null ? "null" : (s.Ranged ? "ranged" : "melee") + " " + s.Chance.ToString("0.###") + ", distance " + s.Distance.ToString("0.#") + ", close " + s.IfClose.ToString("0.###") + ", lit " + s.IfLit.ToString("0.###");
            Log.Info("b2: shot B2Gun -> player: " + shot(Combat.ShotBreakdown(gun, p)) + "; player -> B2Gun: " + shot(Combat.ShotBreakdown(gun)) + "; same " + (Combat.ShotBreakdown(gun, gun) == null ? "null" : "?"));
            Func<Notice, string> notice = n => n == null ? "null" : "distance " + n.Distance.ToString("0.#") + ", sight " + n.SightRange.ToString("0.#") + ", instant " + n.Instant + ", within " + n.Within + ", noticing " + n.Noticing;
            var palTile = new Microsoft.Xna.Framework.Point((int)pal.Position.X, (int)pal.Position.Y);
            Log.Info("b2: notice B2Gun -> B2Pal: " + notice(Stealth.Notice(gun, pal)) + "; at its tile " + Stealth.NoticesAt(gun, pal, palTile) + "; at 0,0 " + Stealth.NoticesAt(gun, pal, new Microsoft.Xna.Framework.Point(0, 0)));
            Log.Info("b2: notice B2Gun -> player: " + notice(Stealth.Notice(gun)) + "; same " + (Stealth.Notice(gun, gun) == null ? "null" : "?"));
            return "look";
        });

        Commands.Add(this, "wt.b2ability", "wt.b2ability: Zap as B2Gun, cooldowns; Second Wind off the bar onto the HUD (ActorsTest.cs)", a =>
        {
            var p = World.Player; var gun = named("B2Gun");
            var zap = Abilities.Of(this).First(x => x.Id == "zap"); var wind = Abilities.Of(this).First(x => x.Id == "wind");
            if (gun == null) return "no B2Gun";
            zap.CooldownLeft = 0;
            string why;
            bool can = zap.CanUse(gun, p, out why);
            bool noTarget = zap.CanUse(gun, null, out why);
            Log.Info("b2: zap can use as B2Gun " + can + "; without a target " + noTarget + " (" + why + ")");
            float health = p.Health;
            var used = zap.UseAs(gun, p);
            Log.Info("b2: zap used as B2Gun: " + (used ?? "done") + ", player health " + health + " -> " + p.Health + ", cooldown " + zap.CooldownLeft + "; again: " + zap.UseAs(gun, p) + "; CanUse " + zap.CanUse(gun, p));
            zap.CooldownLeft = 0;
            var left0 = zap.CooldownLeft;
            zap.CooldownLeft = 1;
            Log.Info("b2: zap cooldown set 0 -> " + left0 + ", set 1 -> " + zap.CooldownLeft + ", set 9 (max 2) -> " + Set(zap, 9) + "; player Use: " + zap.Use(gun));
            zap.CooldownLeft = 0;
            p.Health = health;
            wind.OnBar = false;
            b2Icon = Ui.AbilityIcon(wind);
            Ui.Add(Hud.Root, b2Icon, 20, 200);
            Log.Info("b2: wind off the bar " + !wind.OnBar + ", its icon on the HUD");
            Commands.CloseConsole();
            return "ability";
        });
        Commands.Add(this, "wt.b2bar", "wt.b2bar: Second Wind back on Works' bar", a =>
        {
            Abilities.Of(this).First(x => x.Id == "wind").OnBar = true;
            if (b2Icon != null) Ui.Remove(b2Icon);
            b2Icon = null;
            return "bar";
        });

        Commands.Add(this, "wt.b2skill", "wt.b2skill: Survival for the player and B2Gun (ActorsTest.cs)", a =>
        {
            var p = World.Player; var gun = named("B2Gun");
            int had = survival.Base;
            survival.Base = 10;
            Log.Info("b2: survival player " + survival.ValueFor(p) + " (Value " + survival.Value + "); B2Gun " + (gun == null ? "-" : survival.ValueFor(gun).ToString()) + ", with 10 points " + (gun == null ? "-" : survival.ValueFor(gun, 10).ToString()) + " (Constitution " + (gun == null ? 0 : gun.Ability("Constitution")) + ", Perception " + (gun == null ? 0 : gun.Ability("Perception")) + "); no one " + survival.ValueFor(null, 10));
            survival.Base = had;
            return "skill";
        });

        Commands.Add(this, "wt.b2trap", "wt.b2trap: reveal the nearest trap the player doesn't know (ActorsTest.cs)", a =>
        {
            var p = World.Player;
            var t = Traps.InZone.Where(x => !x.KnownTo(p)).OrderBy(x => Microsoft.Xna.Framework.Vector2.Distance(new Microsoft.Xna.Framework.Vector2(x.Position.X, x.Position.Y), new Microsoft.Xna.Framework.Vector2(p.Position.X, p.Position.Y))).FirstOrDefault();
            if (t == null) { Log.Info("b2: no unknown trap (" + Traps.InZone.Count + " traps)"); return "none"; }
            Log.Info("b2: trap at " + t.Position + ": known " + t.KnownTo(p) + ", discovered " + t.IsDiscovered + "; reveal " + t.Reveal(p) + " -> known " + t.KnownTo(p) + ", discovered " + t.IsDiscovered + "; again " + t.Reveal(p));
            var gun = named("B2Gun");
            if (gun != null) Log.Info("b2: trap B2Gun known " + t.KnownTo(gun) + "; reveal " + t.Reveal(gun) + " -> " + t.KnownTo(gun));
            Commands.CloseConsole();
            return "trap";
        });
    }

    static double Set(ModAbility a, double turns) { a.CooldownLeft = turns; return a.CooldownLeft; }
}
