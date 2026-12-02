// WorksTest: status stacks and ticks, loot rolls and store restocks (Nov 30 2026, group B1). Lines start "b1: ".
//   wt.stacks: the Works Glow (MaxStacks 5) by StatusEffects.Apply with stacks, re-applied past its maximum, its
//     stacks and turns set; then the stock herculeanWithdrawal (Strength -1 a stack) at 3 stacks, set to 1: Strength
//     each time. Ticks of stock effects are logged from then on (3 per code).
//   wt.b1off: takes herculeanWithdrawal and the glow off the player.
//   wt.b1loot: the next character's loot roll loses its rolled items and gains a boning knife (equipped, Primary) and
//     2 bandages; wt.b1spawn spawns a neutral foundry worker ("B1Guy") next to the player for it; wt.b1gear logs its
//     primary weapon (with its condition) and bag.
//   wt.b1store: every read of store bigbret from then on loses the store's own shipments and gains "b1:coins" (13
//     Stygian Coins); wt.merchant then makes a merchant of it; wt.b1stock logs that merchant's stock.
using System;
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks;

public sealed partial class WorksTest
{
    bool b1Ticks, b1Loot, b1Store;
    readonly Dictionary<string, int> b1Ticked = new Dictionary<string, int>();

    void RollsTest()
    {
        glow.MaxStacks = 5;
        StatusEffects.Ticked.Add(this, t =>
        {
            if (!b1Ticks || t.Code.StartsWith("mod:")) return;
            int n; b1Ticked.TryGetValue(t.Code, out n);
            if (n >= 3) return;
            b1Ticked[t.Code] = n + 1;
            Log.Info("b1: ticked " + t.Code + " on " + (t.Character == null ? "?" : t.Character.Name) + " x" + t.Stacks + ", " + t.TurnsLeft.ToString("0.##") + " turns left, effect " + t.Effect);
        });
        Commands.Add(this, "wt.stacks", "wt.stacks: status stacks and turns, a mod status and a stock one, on the player", a =>
        {
            var p = World.Player;
            Func<string, StatusEffect> fx = c => p.StatusEffects.FirstOrDefault(e => e.Code == c);
            glow.Remove(p);
            var r1 = StatusEffects.Apply(p, glow.Code, 10, 3);
            Log.Info("b1: glow x3 -> " + r1 + ", stacks " + fx(glow.Code).Stacks + " of " + fx(glow.Code).MaxStacks);
            var r2 = StatusEffects.Apply(p, glow.Code, 10, 4);
            Log.Info("b1: glow +4 -> " + r2 + ", stacks " + fx(glow.Code).Stacks);
            var g = fx(glow.Code); g.Stacks = 2; g.TurnsLeft = 4;
            Log.Info("b1: glow set -> stacks " + fx(glow.Code).Stacks + ", turns left " + fx(glow.Code).TurnsLeft);
            var r3 = glow.Apply(p, 6, 9);
            Log.Info("b1: glow intent x9 -> " + r3 + ", stacks " + fx(glow.Code).Stacks + ", turns left " + fx(glow.Code).TurnsLeft);
            var code = "herculeanWithdrawal";
            int before = p.Ability("Strength");
            var r4 = StatusEffects.Apply(p, code, 0, 3);
            int at3 = p.Ability("Strength");
            var h = fx(code);
            Log.Info("b1: " + code + " x3 -> " + r4 + ", stacks " + (h == null ? 0 : h.Stacks) + "; strength " + before + " -> " + at3);
            if (h != null) h.Stacks = 1;
            Log.Info("b1: " + code + " set x1 -> stacks " + (h == null ? 0 : h.Stacks) + "; strength " + p.Ability("Strength"));
            Log.Info("b1: unknown -> " + StatusEffects.Apply(p, "noSuchEffect", 3, 2) + ", exists glow " + StatusEffects.Exists(glow.Code));
            b1Ticks = true;
            Commands.CloseConsole();
            return "stacks";
        });
        Commands.Add(this, "wt.b1off", "wt.b1off: herculeanWithdrawal and the glow off the player", a =>
        {
            var p = World.Player;
            foreach (var e in p.StatusEffects.Where(e => e.Code == "herculeanWithdrawal").ToList()) e.Remove();
            glow.Remove(p);
            Log.Info("b1: off; strength " + p.Ability("Strength"));
            return "off";
        });

        Loot.Rolling.Add(this, r =>
        {
            if (!b1Loot || r.Character == null) return;
            b1Loot = false;
            var rolled = r.Items;
            foreach (var i in rolled) r.Remove(i);
            bool knife = r.Add("weapons\\boningknife", 1, LootEquip.Primary), bandages = r.Add("consumables\\medicine\\bandage", 2);
            Log.Info("b1: rolling for " + r.Character.Name + ": removed " + rolled.Count + " (" + string.Join(", ", rolled.Select(i => i.ToString())) + "), knife " + knife + ", bandages " + bandages + "; now " + string.Join(", ", r.Items.Select(i => i.ToString())));
        });
        Commands.Add(this, "wt.b1loot", "wt.b1loot: the next character's loot roll is replaced (see RollsTest.cs)", a => { b1Loot = true; return "armed"; });
        Commands.Add(this, "wt.b1spawn", "wt.b1spawn: a neutral foundry worker next to the player, named B1Guy", a =>
        {
            var at = World.Player.Position; var t = World.FreeTilesNear((int)at.X, (int)at.Y, 3).Skip(5).FirstOrDefault();
            var c = World.Spawn("creatures\\generichumans\\foundryworker", t.X, t.Y, Side.Neutral);
            if (c == null) return "none";
            c.Name = "B1Guy";
            return "spawned";
        });
        Commands.Add(this, "wt.b1gear", "wt.b1gear: B1Guy's primary weapon and bag", a =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == "B1Guy");
            if (c == null) return "none";
            var w = c.Equipment[EquipSlot.PrimaryWeapon];
            var r = "gear B1Guy: primary " + (w == null ? "-" : w.Code + " condition " + w.Condition.ToString("0.##")) + "; bag " + string.Join(", ", c.Inventory.Items.Select(i => i.Code + " x" + i.Stacks));
            Log.Info("b1: " + r);
            return r;
        });

        Stores.Loading.Add(this, r =>
        {
            if (!b1Store || !string.Equals(r.Store, "bigbret", StringComparison.OrdinalIgnoreCase)) return;
            var all = r.Shipments;
            int removed = 0;
            foreach (var s in all.Where(s => !s.Name.StartsWith("works:"))) if (r.Remove(s)) removed++;
            var added = r.Add("b1:coins", "currency\\StygianCoin", 13);
            Log.Info("b1: store " + r.Store + ": " + all.Count + " shipments (" + string.Join("; ", all.Take(4).Select(s => s.ToString())) + (all.Count > 4 ? "; ..." : "") + "), " + all.Count(s => s.HasRandomItems) + " with random items; removed " + removed + ", added " + added + "; now " + string.Join("; ", r.Shipments.Select(s => s.Name)));
        });
        Commands.Add(this, "wt.b1store", "wt.b1store: store bigbret's own shipments are replaced from now on (see RollsTest.cs)", a => { b1Store = true; return "armed"; });
        Commands.Add(this, "wt.b1stock", "wt.b1stock: the Trader's stock", a =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == "Trader");
            if (c == null || c.Merchant == null) return "none";
            var r = "stock Trader: " + string.Join(", ", c.Merchant.Stock.Select(i => i.Code + " x" + i.Stacks));
            Log.Info("b1: " + r);
            return r;
        });
    }
}
