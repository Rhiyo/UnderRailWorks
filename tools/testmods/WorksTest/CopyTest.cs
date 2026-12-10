// Co-op's tests' helpers (coop-objects.sh, coop-traps.sh; the copies themselves are tested with Co-op's own coop.*
// test commands, mods/Coop/CoopTests.cs):
//   wt.freefrom <x> <y>: a free floor tile 2 or 3 tiles from there (World.FreeTilesNear), as "free x y".
//   wt.walkto <name> <x> <y>: that character walks to a tile (Character.WalkTo); wt.at <name>: where it stands.
//   wt.despawnnpc: the nearest character to the player that isn't in the party taken away (World.Despawn), as a
//     script sends one off.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnderRailWorks;

public sealed partial class WorksTest
{
    void CopyTest()
    {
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
    }
}
