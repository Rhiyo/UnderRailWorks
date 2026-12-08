// WorksTest: the hooks' contract (Dec 1 2026 review, REPORT.md 3.3 and 3.4; tools/smoketest/hooks.sh runs them):
//   wt.sticky: a veto sticks. Two handlers on Commands.Running for a probe line: the first (HookOrder.First) calls
//     Cancel(); the last (HookOrder.Last) still runs, sees Cancelled and has no way to take it back (Cancelled has no
//     public setter, Cancel takes no argument): the probe command doesn't run. Logs "sticky: ...".
//   wt.hookfail <name>: a hook of WorksTest's own ("WorksTest.<name>") with one handler that throws when given -1:
//     9 failures, a success, 9 failures: still there (failures in a row only); one more: the 10th in a row switches it
//     off (the Mods screen, the main menu's notice or, in a game, the game's log). Logs "hookfail: ...".
//   wt.removes: each callback registration that is asked again and again can be taken back: Items.EditTooltip /
//     RemoveTooltipEdit, Music.Choosing.Add / Remove, Lights.GameLighting / RemoveGameLighting, Loot.Add / Remove,
//     Outlines.Request / RemoveRequest, PickThrough / RemovePickThrough (counted in Works' lists by reflection: a
//     test). Logs "removes: ...".
//   wt.requestfail: Lights.GameLighting and Outlines.Request follow the hooks' rule: a request that throws stays after
//     one failure (it used to drop all of the mod's requests at the first), 9 failures, a success and 9 more: still
//     there; the 10th in a row switches it off. Asked through Works' own per-frame code (by reflection). Logs
//     "requestfail: ...".
//   wt.pairs: (in a game) the "-ing" events are asked on the code paths too: Equipment.Equip and ToQuickSlot ask
//     Equipping, Container.TakeAs asks Containers.ItemTaking, Crafting.CraftAs asks Crafting.Attempting and raises
//     Crafted; each refused once (nothing changes), then allowed. Logs "pairs: ...".
using System;
using System.Linq;
using UnderRailWorks;

public sealed partial class WorksTest
{
    void HooksTest()
    {
        Commands.Add(this, "wt.removes", "wt.removes: (tests) callback registrations taken back with their Remove", a =>
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var works = typeof(WorksApi).Assembly;
            Func<string, string, object> field = (type, name) => works.GetType(type).GetField(name, any).GetValue(null);
            Func<object, int> handlers = hook => ((Array)hook.GetType().GetField("handlers", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).GetValue(hook)).Length;
            Func<object, int> asks = o => handlers(o.GetType().GetField("hook", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(o));
            Func<int[]> counts = () => new[] {
                handlers(field("UnderRailWorks.Internal.ItemHooks", "Tooltips")), handlers(field("UnderRailWorks.Music", "Choosing")),
                handlers(field("UnderRailWorks.Lights", "requests")), ((System.Collections.ICollection)field("UnderRailWorks.Internal.LootHooks", "Rules")).Count,
                asks(field("UnderRailWorks.Outlines", "Requests")), asks(field("UnderRailWorks.Outlines", "PickRequests")) };
            var before = counts();
            Action<ItemTooltip> tip = t => { }; Action<SongChoice> song = c => { }; Func<float> light = () => 1f;
            Func<LootRoll, bool> where = roll => false; Func<bool> want = () => false, pick = () => false;
            Items.EditTooltip(this, tip); Music.Choosing.Add(this, song); Lights.GameLighting(this, light);
            Loot.Add(this, where, "consumables\\medicine\\bandage", 0.0); Outlines.Request(this, want); Outlines.PickThrough(this, pick);
            var added = counts();
            Items.RemoveTooltipEdit(this, tip); Music.Choosing.Remove(song); Lights.RemoveGameLighting(this, light);
            Loot.Remove(this, where); Outlines.RemoveRequest(this, want); Outlines.RemovePickThrough(this, pick);
            var removed = counts();
            bool up = Enumerable.Range(0, 6).All(i => added[i] == before[i] + 1), back = Enumerable.Range(0, 6).All(i => removed[i] == before[i]);
            var r = "removes: each added " + up + ", each taken back " + back + " (" + string.Join(",", before.Select(x => x.ToString()).ToArray()) + " / " + string.Join(",", added.Select(x => x.ToString()).ToArray()) + " / " + string.Join(",", removed.Select(x => x.ToString()).ToArray()) + ")";
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.requestfail", "wt.requestfail: (tests) Lights.GameLighting / Outlines.Request asks that throw: 10 in a row switch one off", a =>
        {
            const System.Reflection.BindingFlags st = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic, inst = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var frame = typeof(Lights).GetMethod("Frame", st);
            var lightHook = typeof(Lights).GetField("requests", st).GetValue(null);
            var asks = typeof(Outlines).GetField("Requests", st).GetValue(null);
            var any = asks.GetType().GetMethod("Any", inst);
            var outlineHook = asks.GetType().GetField("hook", inst).GetValue(asks);
            Func<object, Delegate, bool> has = (hook, d) => Array.IndexOf((Array)hook.GetType().GetField("handlers", inst | System.Reflection.BindingFlags.Public).GetValue(hook), d) >= 0;
            bool fail = true; int lightAsked = 0, outlineAsked = 0;
            Func<float> light = () => { lightAsked++; if (fail) throw new InvalidOperationException("a light request fails on purpose"); return 1f; };
            Func<bool> want = () => { outlineAsked++; if (fail) throw new InvalidOperationException("an outline request fails on purpose"); return false; };
            Lights.GameLighting(this, light); Outlines.Request(this, want);
            Action step = () => { frame.Invoke(null, null); any.Invoke(asks, null); };
            try
            {
                step();
                bool l1 = has(lightHook, light), o1 = has(outlineHook, want);
                for (int i = 1; i < 9; i++) step();
                fail = false; step(); fail = true;
                for (int i = 0; i < 9; i++) step();
                bool l19 = has(lightHook, light), o19 = has(outlineHook, want);
                step();
                var r = "requestfail: light: after 1 failure present " + l1 + ", after 9, a success and 9 more present " + l19 + ", after the 10th in a row present " + has(lightHook, light) + " (asked " + lightAsked + ")"
                    + "; outline: after 1 failure present " + o1 + ", after 9, a success and 9 more present " + o19 + ", after the 10th in a row present " + has(outlineHook, want) + " (asked " + outlineAsked + ")";
                Log.Info(r);
                return r;
            }
            finally { Lights.RemoveGameLighting(this, light); Outlines.RemoveRequest(this, want); frame.Invoke(null, null); }
        });
        Commands.Add(this, "wt.pairs", "wt.pairs: (tests, in a game) Equip/ToQuickSlot/TakeAs/CraftAs ask their -ing events", a =>
        {
            var p = World.Player; if (p == null) return "no player";
            bool refuse = true; var asked = new System.Collections.Generic.List<string>();
            Action<EquipAttempt> eq = e => { asked.Add("equipping " + e.Item.Code + " by " + (e.Character == null ? "?" : e.Character.Name)); if (refuse) e.Cancel(); };
            Action<ItemTake> take = e => { asked.Add("taking " + e.Item.Code); if (refuse) e.Cancel(); };
            Action<CraftAttempt> craft = e => { asked.Add("crafting " + (e.Recipe == null ? "?" : e.Recipe.Id) + " by " + (e.Character == null ? "?" : e.Character.Name)); if (refuse) e.Cancel(); };
            Action<Crafted> crafted = e => asked.Add("crafted " + e.Items.Count + " by " + (e.Character == null ? "?" : e.Character.Name));
            Equipment.Equipping.Add(this, eq); Containers.ItemTaking.Add(this, take); Crafting.Attempting.Add(this, craft); Crafting.Crafted.Add(this, crafted);
            var r = new System.Collections.Generic.List<string>();
            try
            {
                p.Inventory.Add("armor\\jkktacticalvest", 1, false);
                var vest = p.Inventory.Items.FirstOrDefault(i => i.Code == "jkkTacticalVest");
                bool v1 = vest != null && p.Equipment.Equip(vest); bool vIn = vest != null && p.Inventory.Items.Any(i => i.Code == "jkkTacticalVest");
                refuse = false; bool v2 = vest != null && p.Equipment.Equip(vest); refuse = true;
                r.Add("equip refused " + !v1 + " (still in bag " + vIn + "), then allowed " + v2);
                p.Inventory.Add("consumables\\medicine\\bandage", 3, false);
                var bandage = p.Inventory.Items.FirstOrDefault(i => i.Code == "med.bandage");
                bool q1 = bandage != null && p.Equipment.ToQuickSlot(bandage);
                refuse = false; bool q2 = bandage != null && p.Equipment.ToQuickSlot(bandage); refuse = true;
                r.Add("quick slot refused " + !q1 + ", then allowed " + q2);
                var box = World.Containers.FirstOrDefault(c => c.Items.Count > 0);
                if (box == null) r.Add("no container with items");
                else
                {
                    var item = box.Items[0]; int had = box.Items.Count;
                    bool t1 = box.TakeAs(p, item); int still = box.Items.Count;
                    refuse = false; bool t2 = box.TakeAs(p, item); refuse = true;
                    if (t2) p.Inventory.Put(item);
                    r.Add("take refused " + !t1 + " (still " + (still == had) + "), then allowed " + t2);
                }
                p.Inventory.Add("consumables\\medicine\\bandage", 2, false);
                var b2 = p.Inventory.Items.FirstOrDefault(i => i.Code == "med.bandage");
                var comps = new System.Collections.Generic.Dictionary<string, string> { { "Bandages", b2 == null ? "" : ItemMoves.KeyOf(b2) } };
                int before = p.Inventory.Count("med.bandage");
                var c1 = Crafting.CraftAs(p, "works_workstest_c1tonic", comps); int after1 = p.Inventory.Count("med.bandage");
                refuse = false; var c2 = Crafting.CraftAs(p, "works_workstest_c1tonic", comps); refuse = true;
                r.Add("craft refused \"" + c1 + "\" (bandages kept " + (after1 == before) + "), then " + (c2 ?? "crafted"));
            }
            finally { Equipment.Equipping.Remove(eq); Containers.ItemTaking.Remove(take); Crafting.Attempting.Remove(craft); Crafting.Crafted.Remove(crafted); }
            var line = "pairs: " + string.Join("; ", r.ToArray()) + "; asked: " + string.Join(", ", asked.ToArray());
            Log.Info(line);
            return line;
        });
        bool probeRan = false;
        Commands.Add(this, "wt.stickyprobe", "wt.stickyprobe: (tests) wt.sticky's probe line; logs when it runs", a => { probeRan = true; Log.Info("sticky: the probe ran"); return "probe ran"; });
        Commands.Add(this, "wt.sticky", "wt.sticky: (tests) one handler cancels, a later one can't take it back", a =>
        {
            bool lastSaw = false, lastRan = false; string by = null;
            Action<ConsoleLine> first = e => { if (e.Line == "wt.stickyprobe") e.Cancel(); };
            Action<ConsoleLine> last = e =>
            {
                if (e.Line != "wt.stickyprobe") return;
                lastRan = true; lastSaw = e.Cancelled; by = e.CancelledBy;
            };
            Commands.Running.Add(this, first, HookOrder.First);
            Commands.Running.Add(this, last, HookOrder.Last);
            probeRan = false;
            try { Commands.Execute("wt.stickyprobe"); }
            finally { Commands.Running.Remove(first); Commands.Running.Remove(last); }
            var prop = typeof(Cancellable).GetProperty("Cancelled");
            bool setter = prop != null && prop.GetSetMethod() != null;
            bool takesArg = typeof(Cancellable).GetMethods().Any(m => m.Name == "Cancel" && m.GetParameters().Length > 0);
            // A mod-made hook with Works' argument classes: a veto and a changed value come back to the mod running it.
            var veto = new Hook<Action<CancellableHookValue<int>>>(this, "WorksTest.Veto");
            veto.Add(this, e => { e.Value += 1; e.Cancel(); });
            veto.Add(this, e => { e.Value *= 10; });
            var v = new CancellableHookValue<int>("probe", 1);
            veto.Run(this, h => h(v));
            var mine = new Hook<Action<StickyProbe>>(this, "WorksTest.Own");
            mine.Add(this, e => e.Cancel());
            var o = new StickyProbe();
            mine.Run(this, h => h(o));
            var r = "sticky: later handler ran " + lastRan + ", saw Cancelled " + lastSaw + ", public setter " + setter + ", Cancel takes a value " + takesArg + ", probe ran " + probeRan
                + ", cancelled by " + (by ?? "null") + "; mod hook: value " + v.Value + ", cancelled " + v.Cancelled + " by " + (v.CancelledBy ?? "null") + ", own class cancelled " + o.Cancelled;
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.hookfail", "wt.hookfail <name>: (tests) a handler failing: 10 in a row switch it off, a success starts the count again", a =>
        {
            var name = a.Count > 0 ? a[0] : "Flaky";
            var hook = new Hook<Action<int>>(this, "WorksTest." + name);
            int good = 0;
            hook.Add(this, x => { if (x < 0) throw new InvalidOperationException(name + " fails on purpose"); good++; });
            for (int i = 0; i < 9; i++) hook.Run(this, h => h(-1));
            hook.Run(this, h => h(1));
            for (int i = 0; i < 9; i++) hook.Run(this, h => h(-1));
            bool after19 = hook.Any;
            hook.Run(this, h => h(-1));
            var r = "hookfail: " + name + ": after 9 failures, a success and 9 more: present " + after19 + " (ran " + good + " fine); after the 10th in a row: present " + hook.Any;
            Log.Info(r);
            return r;
        });
    }
}

// A mod's own argument class with a veto (Cancellable's protected constructor): wt.sticky.
public sealed class StickyProbe : Cancellable { }
