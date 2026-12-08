// WorksTest: node-level patches of a stock dialog and a recipe whose result the mod's code makes (Nov 30 2026, group
// C). Lines start "c1: ".
//   wt.c1patch: from then on interfacing\sgs_medicalcomputer is patched (DialogPatch.StockLines) each time it opens:
//     on the first line with at least 3 options, the text gets "[C1] " in front, option 0 is hidden (HideWhen, a
//     condition that always holds), option 1 removed, the last one moved first (Index), its text marked "[moved] ",
//     one inserted at 1 ("[C1] Inserted", to a patch line leading back "@") and one greyed (GrayWhen, after the moved
//     one: "[C1] Greyed"); plus an AddOption on the same line by its text (intent-level, after the game's options)
//     and one on the "Welcome" line before it, which has no options and goes on to it (so it lands on it too).
//     Logs the line before and after. Every line the conversation then shows is logged with its answers
//     (Dialogs.LineShown).
//   wt.c1craft: the player gets 2 bandages and crafts "C1 Tonic" (Crafting.AddRecipe with a make function: a health
//     hypo made unique, named "C1 Tonic", code works.c1tonic, value 777, "c1_by" = the crafter's name, "c1_parts" = the components),
//     then logs it from the bag (wt.c1bag logs it again, e.g. after a load). Each make call is logged.
using System;
using System.Linq;
using UnderRailWorks;

public sealed partial class WorksTest
{
    bool c1Patch;
    int c1Makes;

    void DialogCraftTest()
    {
        Dialogs.Patch(this, "interfacing\\sgs_medicalcomputer", p =>
        {
            if (!c1Patch) return;
            var line = p.StockLines.FirstOrDefault(l => l.Options.Count >= 3);
            if (line == null) { Log.Info("c1: no line with 3 options"); return; }
            Func<string> list = () => string.Join(" | ", line.Options.Select(o => o.Index + ":" + o.Text));
            Log.Info("c1: line " + line.Name + " \"" + line.Text + "\" options before: " + list());
            var before = line.Options;
            line.Text = "[C1] " + line.Text;
            before[0].HideWhen(Condition.Code(() => true));
            bool removed = before[1].Remove();
            var last = before[before.Count - 1];
            last.Index = 0;
            last.Text = "[moved] " + last.Text;
            var ins = line.InsertOption(1, "[C1] Inserted", "c1back");
            var grey = line.InsertOption(int.MaxValue, "[C1] Greyed", Dialog.End);
            grey.GrayWhen(Condition.Code(() => true));
            p.Line("c1back", "[C1] A patch line.").Option("[C1] Back", "@");
            p.AddOption(line.Text, "[C1] Added by text", Dialog.End);
            // A line without options that goes on to this one: AddOption puts its option on its OptionLines.
            var welcome = p.StockLines.First(l => l.Text.Contains("Welcome to South Gate"));
            Log.Info("c1: welcome has " + welcome.Options.Count + " options, OptionLines " + string.Join(",", welcome.OptionLines.Select(l => l.Name == line.Name ? "the patched line" : l.Name)));
            p.AddOption("Welcome to South Gate", "[C1] Added on the line before", Dialog.End);
            Log.Info("c1: removed " + removed + ", again " + before[1].Remove() + ", removed index " + before[1].Index + ", inserted at " + ins.Index + ", greyed at " + grey.Index
                + ", OptionLines " + line.OptionLines.Count + "; after: \"" + line.Text + "\" " + list());
        });
        Dialogs.LineShown.Add(this, l =>
        {
            if (!c1Patch) return;
            Log.Info("c1: shown \"" + (l.Text ?? "").Replace("\r", "").Replace("\n", "/") + "\" answers: " + string.Join(" | ", l.Options.Select(c => c.Index + ":" + c.Text + (c.Enabled ? "" : " (greyed)"))));
        });
        Commands.Add(this, "wt.c1patch", "wt.c1patch: patch interfacing\\sgs_medicalcomputer's lines and options from now on (DialogCraftTest.cs)", a => { c1Patch = true; return "c1patch on"; });

        // Only the game's eight category names: not the crafting window's All filter, not numbers.
        foreach (var bad in new[] { "All", "3", "99" })
            try { Crafting.AddRecipe(this, "c1bad", "C1 Bad", bad, c => null); Log.Info("c1: category " + bad + " accepted"); }
            catch (ArgumentException ex) { Log.Info("c1: category " + bad + " refused: " + ex.Message); }
        Crafting.AddRecipe(this, "c1tonic", "C1 Tonic", "Medicine", c =>
        {
            c1Makes++;
            var item = Items.Create("consumables\\medicine\\healthhypo", 2);
            item.MakeUnique();
            item.Definition.Name = "C1 Tonic";
            item.Definition.Code = "works.c1tonic";     // items stack by code: with the hypo's own it merged into stock hypos
            item.Definition.Value = 777;
            item.SetValue(this, "c1_by", c.Crafter == null ? "?" : c.Crafter.Name);
            item.SetValue(this, "c1_parts", string.Join(",", c.Components.Select(kv => kv.Key + "=" + kv.Value.Code + "x" + kv.Value.Stacks)));
            Log.Info("c1: make #" + c1Makes + " " + c.Recipe.Id + " by " + (c.Crafter == null ? "?" : c.Crafter.Name) + " from " + item.GetValue(this, "c1_parts") + ", Result " + (c.Recipe.Result ?? "null"));
            return item;
        }, RecipeSlot.Item("Bandages", "med.bandage", 0, 2));
        Commands.Add(this, "wt.c1craft", "wt.c1craft: craft C1 Tonic (a code-made result) from 2 bandages, then log it (DialogCraftTest.cs)", a =>
        {
            var p = World.Player;
            p.Inventory.Add("consumables\\medicine\\bandage", 2, false);
            var bandage = p.Inventory.Items.FirstOrDefault(i => i.Code == "med.bandage");
            int makes = c1Makes;
            var why = bandage == null ? "no bandage" : Crafting.CraftAs(p, "works_workstest_c1tonic", new System.Collections.Generic.Dictionary<string, string> { { "Bandages", ItemMoves.KeyOf(bandage) } });
            Log.Info("c1: craft " + (why ?? "done") + ", make calls " + (c1Makes - makes) + ", bandages left " + p.Inventory.Count("med.bandage"));
            return "c1craft: " + C1Bag();
        });
        Commands.Add(this, "wt.c1bag", "wt.c1bag: the C1 Tonic in the bag (DialogCraftTest.cs)", a => "c1bag: " + C1Bag());
    }

    string C1Bag()
    {
        var t = World.Player.Inventory.Items.FirstOrDefault(i => i.Name == "C1 Tonic");
        var s = t == null ? "no C1 Tonic" : "C1 Tonic " + t.Code + " x" + t.Stacks + ", value " + t.Value + ", by " + t.GetValue(this, "c1_by") + ", parts " + t.GetValue(this, "c1_parts") + ", kind " + t.Kind + ", stock hypos named " + string.Join("/", World.Player.Inventory.Items.Where(i => i.Code == (t == null ? "" : t.Code) && i != t).Select(i => i.Name));
        Log.Info("c1: bag " + s);
        return s;
    }
}
