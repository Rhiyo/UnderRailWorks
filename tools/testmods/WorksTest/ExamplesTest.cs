// Commands for tools/smoketest/examples.sh (the example mods and the released mods against the current Works):
//   wt.modreg <mod id>: what that mod registered: the kinds of content it left (quests, items...) and the hooks holding
//     one of its handlers (reflection into Works' plumbing, for counts only, as HooksTest does).
//   wt.windows: the open game windows (Windows.OpenWindows: Kind, Element's place and size, TitleHeight, StaysOpen).
//   wt.hudparts: the HUD's parts, the game's (Hud.Get) and mods' (Hud.ModParts), with place and size.
//   wt.markup <name>: that merchant's price factor (Merchant.Markup, which runs Prices.ModifyBuying).
//   wt.fxon <status code> <name...>: a status on the character of that name (names with spaces), then its statuses.
//   wt.queststart <quest id>: Quests.Start (announced), then its state.
//   wt.kill <name...>: 1000 damage to the living character of exactly that name (wt.hurt takes the first word only).
//   wt.outlines [frames]: over the next frames (default 30) the creature outlines the game draws (Outlines.All, not
//     hidden) and the frames Highlight.IsOn was true, then "outlines: frames F, shown S, hidden H, highlight on N"
//     (HighlightToggle: drawn with no key held while its toggle is on).
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnderRailWorks;

public sealed partial class WorksTest
{
    // An element's place on screen (Bounds) as "x,y wxh".
    static string B(UiElement e) { var b = e.Bounds; return b.X + "," + b.Y + " " + b.Width + "x" + b.Height; }

    void ExamplesTest()
    {
        Commands.Add(this, "wt.modreg", "wt.modreg <mod id>: (tests) what that mod registered: content kinds and hooks with its handlers (ExamplesTest.cs)", a =>
        {
            if (a.Length < 1) return "usage: wt.modreg <mod id>";
            string id = a[0];
            const BindingFlags st = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var scope = typeof(WorksApi).Assembly.GetType("UnderRailWorks.Internal.ModScope");
            var left = (string[])scope.GetMethod("LeftBy", st).Invoke(null, new object[] { id });
            var hooks = (IList)scope.GetField("Hooks", st).GetValue(null);
            var held = new System.Collections.Generic.List<string>();
            object[] list; lock (hooks) list = hooks.Cast<object>().ToArray();
            foreach (var h in list)
            {
                var has = h.GetType().GetMethod("HasOwner", inst);
                FieldInfo name = null;     // HookBase's private field: looked up on the base class itself
                for (var t = h.GetType(); t != null && name == null; t = t.BaseType) name = t.GetField("name", inst | BindingFlags.DeclaredOnly);
                if (has == null || name == null) continue;
                if ((bool)has.Invoke(h, new object[] { id })) held.Add((string)name.GetValue(h));
            }
            held.Sort(StringComparer.Ordinal);
            var r = "modreg " + id + ": loaded " + ModLoader.IsLoaded(id) + "; leaves " + (left.Length == 0 ? "-" : string.Join(",", left))
                + "; hooks " + (held.Count == 0 ? "-" : string.Join(",", held.Distinct()));
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.windows", "wt.windows: (tests) the open game windows: kind, place, size, title bar, StaysOpen (ExamplesTest.cs)", a =>
        {
            var r = "windows: " + (Windows.OpenWindows.Count == 0 ? "none" : string.Join("; ", Windows.OpenWindows.Select(w =>
                w.Kind + " at " + B(w.Element) + " title " + w.TitleHeight + " stays " + w.StaysOpen)));
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.hudparts", "wt.hudparts: (tests) the HUD's parts (the game's and mods') with place and size (ExamplesTest.cs)", a =>
        {
            if (!Hud.Exists) return "hudparts: no HUD";
            var parts = ((HudPart[])Enum.GetValues(typeof(HudPart))).Select(p => new { Name = p.ToString(), E = Hud.Get(p) }).Where(p => p.E != null)
                .Concat(Hud.ModParts.Select(p => new { Name = "mod:" + p.Name, E = p.Element })).Where(p => p.E != null);
            var r = "hudparts: hud " + Hud.Root.Width + "x" + Hud.Root.Height + "; " + string.Join("; ", parts.Select(p => p.Name + " at " + B(p.E) + (p.E.Visible ? "" : " hidden")));
            Log.Info(r);
            return r;
        });
    
        Commands.Add(this, "wt.markup", "wt.markup <name>: (tests) that merchant's price factor (Merchant.Markup) (ExamplesTest.cs)", a =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == string.Join(" ", a) && x.Merchant != null);
            var r = "markup " + string.Join(" ", a) + ": " + (c == null ? "no such merchant" : c.Merchant.Markup.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.fxon", "wt.fxon <status code> <name...>: (tests) a status on that character for 3 turns, then its statuses (ExamplesTest.cs)", a =>
        {
            if (a.Length < 2) return "usage: wt.fxon <status code> <name...>";
            var name = string.Join(" ", a.Skip(1));
            var c = World.Characters.FirstOrDefault(x => x.Name == name && !x.IsDead);
            if (c == null) return "none";
            var ok = StatusEffects.Apply(c, a[0], 3);
            var r = "fxon " + name + ": applied " + ok + "; " + string.Join(",", c.StatusEffects.Select(e => e.Code).ToArray());
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.queststart", "wt.queststart <quest id>: (tests) Quests.Start, then its state (ExamplesTest.cs)", a =>
        {
            if (a.Length < 1) return "usage: wt.queststart <quest id>";
            var r = "queststart " + a[0] + ": " + Quests.Start(a[0]) + ", " + Quests.State(a[0]);
            Log.Info(r);
            return r;
        });
            Commands.Add(this, "wt.kill", "wt.kill <name...>: (tests) 1000 damage to the living character of exactly that name (ExamplesTest.cs)", a =>
        {
            var name = string.Join(" ", a);
            var c = World.Characters.FirstOrDefault(x => x.Name == name && !x.IsDead && !x.IsPlayer);
            if (c == null) return "kill " + name + ": none";
            var r = "kill " + name + ": dealt " + Combat.Damage(c, 1000) + ", dead " + c.IsDead;
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.outlines", "wt.outlines [frames]: (tests) creature outlines drawn and Highlight.IsOn over the next frames (ExamplesTest.cs)", a =>
        {
            int frames = a.Length > 0 ? int.Parse(a[0]) : 30, seen = 0, shown = 0, hidden = 0, on = 0;
            Action<WorldStep> count = null;
            count = e =>
            {
                if (seen >= frames) return;
                seen++;
                foreach (var kv in Outlines.All(e.View)) { if (kv.Value) hidden++; else shown++; }
                if (Highlight.IsOn) on++;
                if (seen < frames) return;
                Log.Info("outlines: frames " + seen + ", shown " + shown + ", hidden " + hidden + ", highlight on " + on);
                WorldDraw.ShaderPassStarting.Remove(count);
            };
            WorldDraw.ShaderPassStarting.Add(this, count);
            return "outlines: counting " + frames + " frames";
        });
    }
}
