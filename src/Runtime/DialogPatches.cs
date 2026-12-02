// UnderRailWorks: adding to the game's own conversations (as WeiDU's EXTEND/APPEND do for the Infinity Engine games).
// A patch names a stock dialog (its file name under data/dialogs, e.g. "characters\\abram"; ContentIndex lists them)
// and adds options to its NPC lines, leading into the mod's own lines, which may lead back. The game loads a dialog
// fresh from disk each time it opens (bmz.y3), then fills in its texts (aji.a); Works patches the loaded model right
// after that, so nothing is ever written to the dialog files or the save (dialog models are never saved).
//   Dialogs.Patch("characters\\abram", p =>
//   {
//       p.AddOption("Anything else", "Heard any rumours about the Tchortists?", "rumour");
//       p.Line("rumour", "Only that they pay well and ask little.").Option("Back to business.", "@");
//   });
// Where an option goes: one of the patch's lines; "@" back to the stock line the option was added to; "@text" the
// stock NPC line whose text contains "text"; Dialog.End (null) ends the conversation.
// Low-level, the same patch function can work on the loaded lines themselves (DialogPatch.StockLines):
//       var line = p.StockLines.First(l => l.Text.Contains("Anything else"));
//       line.Text = "Anything else, friend?";
//       line.Options[0].HideWhen(Condition.Flag("asked_once")); line.Options[1].Remove();
//       line.InsertOption(0, "First things first.", "rumour");
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// What a mod does to one of the game's dialogs (Dialogs.Patch), each time it opens: options added to its NPC lines
// (AddOption, by text: Works decides where they go), lines of the mod's own, and (low-level, StockLines) any stock line
// or option changed, hidden, removed, moved or added exactly where the mod says.
public sealed class DialogPatch
{
    internal DialogPatch(azm model) { this.model = model; }
    readonly azm model;
    internal readonly DialogBuilder Builder = new DialogBuilder();
    internal readonly List<KeyValuePair<string, DialogOption>> Added = new List<KeyValuePair<string, DialogOption>>();
    List<StockLine> lines;
    readonly Dictionary<ad7, StockLine> wrapped = new Dictionary<ad7, StockLine>();
    // Options inserted (StockLine.InsertOption, AddOption) whose goTo is linked once the patch function has run, so its
    // lines may be written after the options that lead to them.
    internal sealed class Pending { public atr Node; public string GoTo; public ad7 Back; public StockLine Line; }
    internal readonly List<Pending> ToLink = new List<Pending>();
    readonly Dictionary<ad7, Dialogs.NodeMaker> makers = new Dictionary<ad7, Dialogs.NodeMaker>();

    // A line of the mod's own, reached from an added option.
    public DialogLine Line(string id, string text, params Outcome[] effects) { return Builder.Line(id, text, effects); }
    // A silent choice between lines of the patch, by condition (DialogBuilder.Branch).
    public DialogBranch Branch(string id) { return Builder.Branch(id); }

    // An option on every stock NPC line whose node name is atLine (the dialog file's internal id, any case, or just the
    // GUID at its end: works.dialog's outline and UnderRailWorks-content.txt list them), after the game's own options; only when no line has that name,
    // on every line whose text contains atLine (fragile: a game patch rewording it, a phrase in several lines, the game
    // running translated; logged once with the lines' node names). The text is as loaded: in the game's language when it runs translated. On a line without
    // options that goes on to lines with them, the option goes on those (StockLine.OptionLines; once on a line that
    // several matching lines lead to, "@" then going back to the first). when: shown only while
    // it holds. Intent-level: built on StockLines / StockLine.InsertOption, applied after the patch function returns.
    public DialogPatch AddOption(string atLine, string text, string goTo, Condition when = null, params Outcome[] effects)
    {
        Added.Add(new KeyValuePair<string, DialogOption>(atLine, new DialogOption { Text = text, GoTo = goTo, When = when, Effects = effects }));
        return this;
    }
    // The same, greyed out unless enabledWhen holds (the game's skill-check look; StockOption.GrayWhen).
    public DialogPatch AddOptionGrayed(string atLine, string text, string goTo, Condition enabledWhen, params Outcome[] effects)
    {
        Added.Add(new KeyValuePair<string, DialogOption>(atLine, new DialogOption { Text = text, GoTo = goTo, EnabledWhen = enabledWhen, Effects = effects }));
        return this;
    }

    // Low-level: every NPC line of the stock dialog as it was just loaded (the order Dialogs.StockLines lists their
    // texts), mods' earlier patches included. Changes go into this opening's copy only, never into the dialog's file or
    // a save; the dialog is loaded fresh, and patched again, every time it opens. Valid only inside the patch function.
    public IList<StockLine> StockLines
    {
        get
        {
            if (lines == null) lines = Dialogs.Questions(model).Select(Wrap).ToList();
            return lines.ToList();
        }
    }

    internal StockLine Wrap(ad7 q)
    {
        StockLine l;
        if (!wrapped.TryGetValue(q, out l)) wrapped[q] = l = new StockLine(this, q);
        return l;
    }

    // A new option node in line at index; its goTo is linked after the patch function ("@" = back).
    internal StockOption Insert(StockLine line, int index, DialogOption o, ad7 back)
    {
        Dialogs.NodeMaker maker;
        if (!makers.TryGetValue(back, out maker))
            makers[back] = maker = new Dialogs.NodeMaker(Builder, back.Questioner, back.Answerer, id =>
            {
                if (id == "@") return back;
                if (id.StartsWith("@")) { bool byText; return Dialogs.PickLines(Dialogs.Questions(model), id.Substring(1), out byText).FirstOrDefault(); }
                return null;
            });
        var a = maker.Option(new DialogOption { Text = o.Text, Effects = o.Effects });
        var answers = line.Game.PossibleAnswers;
        answers.Insert(Math.Max(0, Math.Min(index, answers.Count)), a);
        ToLink.Add(new Pending { Node = a, GoTo = o.GoTo, Back = back, Line = line });
        var option = new StockOption(line, a);
        if (o.When != null) option.HideWhen(Condition.Not(o.When));
        if (o.EnabledWhen != null) option.GrayWhen(Condition.Not(o.EnabledWhen));
        return option;
    }

    // After the patch function: each inserted option goes to its goTo. One that names nothing is taken out again
    // (logged), so it can't end the conversation by mistake.
    internal void Link(string mod, string dialog)
    {
        foreach (var p in ToLink)
        {
            if (p.GoTo == null) continue;
            try { p.Node.PossibleNextSteps.Add(makers[p.Back].Node(p.GoTo)); }
            catch (Exception ex)
            {
                p.Line.Game.PossibleAnswers.Remove(p.Node);
                Log.Write("dialogs: " + mod + "'s patch of " + dialog + ": option \"" + p.Node.g() + "\" left out: " + ex.Message);
            }
        }
        ToLink.Clear();
    }
}

// Low-level: an NPC line of a stock dialog being patched (DialogPatch.StockLines), as loaded for this opening. Its
// options are those the game shows after it.
public sealed class StockLine
{
    internal readonly DialogPatch Patch;
    internal readonly ad7 Game;
    internal StockLine(DialogPatch patch, ad7 game) { Patch = patch; Game = game; }

    // The line's node name in the dialog file (AddOption matches it too; not shown in game).
    public string Name { get { return Game.Name; } }
    // What the NPC says, as loaded (in the game's language when it runs translated). Setting it changes this
    // opening's copy only. The game's own text codes (variables in braces) still work in a new text.
    public string Text { get { return Game.g() ?? ""; } set { Game.b(value ?? ""); } }
    // The line's own player options, in the order the game lists them (hidden ones too; a copy). Empty on a line
    // that only goes on (see OptionLines).
    public IList<StockOption> Options { get { return Game.PossibleAnswers.Select(a => new StockOption(this, a)).ToList(); } }
    // The lines whose options the game shows after this one: the line itself when it has options or goes nowhere;
    // otherwise the first lines with options its option-less continuation reaches (through junctions and option-less
    // lines; one per branch). DialogPatch.AddOption puts its options on these: an option on a line that only goes on
    // makes the game show the options instead of going on, so the stock continuation would never show.
    public IList<StockLine> OptionLines { get { return Dialogs.OptionsHolders(Game).Select(Patch.Wrap).ToList(); } }

    // A new player option at index among this line's options (0: first; Options.Count or more: last). goTo: one of
    // the patch's lines (DialogPatch.Line, may be written later in the patch), "@" back to this line, "@text" the first
    // stock line whose text contains text, Dialog.End (null) to close; one naming nothing leaves the option out
    // (logged). when: shown only while it holds (null: always). effects run when it is chosen. Goes exactly here
    // (see OptionLines for a line that only goes on).
    public StockOption InsertOption(int index, string text, string goTo, Condition when = null, params Outcome[] effects)
    {
        return Patch.Insert(this, index, new DialogOption { Text = text, GoTo = goTo, When = when, Effects = effects }, Game);
    }

    // The line's text.
    public override string ToString() { return Text; }
}

// Low-level: a player option of a stock dialog being patched (StockLine.Options, StockLine.InsertOption), on one
// line. Text and conditions belong to the option itself, so they change it wherever the dialog uses it; Remove and
// the Index setter change only this line's list.
public sealed class StockOption
{
    readonly StockLine line;
    internal readonly atr Game;
    internal StockOption(StockLine line, atr game) { this.line = line; Game = game; }

    // The option's node name in the dialog file.
    public string Name { get { return Game.Name; } }
    // What the player says, as loaded (in the game's language when it runs translated). Setting it changes this
    // opening's copy only.
    public string Text { get { return Game.g() ?? ""; } set { Game.b(value ?? ""); } }
    // Its place among its line's options (0 first), -1 once removed. Setting it moves the option there (past the
    // end: last); a removed option stays removed.
    public int Index
    {
        get { return line.Game.PossibleAnswers.IndexOf(Game); }
        set
        {
            var answers = line.Game.PossibleAnswers;
            if (!answers.Remove(Game)) return;
            answers.Insert(Math.Max(0, Math.Min(value, answers.Count)), Game);
        }
    }

    // Hidden while when holds, on top of the game's own condition for it (shown only when that holds and when doesn't).
    // Can be called again: each condition hides it.
    public StockOption HideWhen(Condition when)
    {
        if (when == null) return this;
        var old = Game.CausingCondition;
        Game.CausingCondition = new WorksCondition((c, t) => (old == null || old.cw(c, t)) && !when.Test());
        return this;
    }
    // Greyed out (shown, can't be chosen: the game's failed-check look) while when holds, on top of the game's own
    // greying. Can be called again: each condition greys it.
    public StockOption GrayWhen(Condition when)
    {
        if (when == null) return this;
        var old = Game.b();
        bool greyed = Game.d();
        Game.a(new WorksCondition((c, t) => (old != null ? old.cw(c, t) : greyed) || when.Test()));
        return this;
    }
    // Takes the option off its line. False if it was already off.
    public bool Remove() { return line.Game.PossibleAnswers.Remove(Game); }

    // The option's text.
    public override string ToString() { return Text; }
}

public static partial class Dialogs
{
    static readonly Dictionary<string, List<KeyValuePair<string, Action<DialogPatch>>>> patches = new Dictionary<string, List<KeyValuePair<string, Action<DialogPatch>>>>(StringComparer.OrdinalIgnoreCase);

    // Adds to a stock dialog each time it opens. Several mods may patch the same dialog (in load order).
    public static void Patch(WorksMod mod, string dialog, Action<DialogPatch> patch) { Patch(mod.Id, dialog, patch); }
    internal static void Forget(string mod) { foreach (var l in patches.Values) l.RemoveAll(kv => kv.Key == mod); }
    internal static void Patch(string mod, string dialog, Action<DialogPatch> patch)
    {
        List<KeyValuePair<string, Action<DialogPatch>>> list;
        if (!patches.TryGetValue(Norm(dialog), out list)) patches[Norm(dialog)] = list = new List<KeyValuePair<string, Action<DialogPatch>>>();
        list.Add(new KeyValuePair<string, Action<DialogPatch>>(mod, patch));
    }

    // The NPC lines of a stock dialog (in the game's language, as AddOption matches them), for finding where to patch;
    // empty when there is no such dialog. Loads it from disk, mods' patches included; called from inside a patch
    // function (any dialog's), no patches run on the copy it loads, so it lists the stock lines only (a patch reading
    // its own dialog would otherwise run itself again, without end). Inside a patch, DialogPatch.StockLines gives the
    // lines themselves.
    public static IList<string> StockLines(string dialog)
    {
        var model = bpo.GetServiceOrThrow<eve>().y3(dialog);
        if (model == null) return new List<string>();
        aji.a(model, dialog);
        return Questions(model).Select(q => q.g() ?? "").ToList();
    }

    // Patches running (Patched): a dialog loaded meanwhile (Dialogs.StockLines from a patch function) isn't patched.
    [ThreadStatic] static int patching;

    static string Norm(string name) { return (name ?? "").Replace('/', '\\').Trim('\\'); }

    // Every NPC line reachable from the start.
    internal static List<ad7> Questions(azm model)
    {
        var seen = new HashSet<d55>();
        var result = new List<ad7>();
        var todo = new Stack<d55>();
        if (model.b() != null) todo.Push(model.b());
        while (todo.Count > 0)
        {
            var n = todo.Pop();
            if (n == null || !seen.Add(n)) continue;
            var q = n as ad7;
            if (q != null) { result.Add(q); foreach (var a in q.PossibleAnswers) todo.Push(a); }
            foreach (var next in n.PossibleNextSteps) todo.Push(next);
        }
        return result;
    }

    // The lines whose options are shown after q: q itself if it has options, else the first lines with options that
    // its option-less continuation reaches (through junctions and option-less lines; each branch).
    internal static List<ad7> OptionsHolders(ad7 q)
    {
        if (q.PossibleAnswers.Count > 0 || q.PossibleNextSteps.Count == 0) return new List<ad7> { q };
        var result = new List<ad7>();
        var seen = new HashSet<d55> { q };
        var todo = new Queue<d55>(q.PossibleNextSteps);
        while (todo.Count > 0 && seen.Count < 50)
        {
            var n = todo.Dequeue();
            if (n == null || !seen.Add(n)) continue;
            var next = n as ad7;
            if (next != null && next.PossibleAnswers.Count > 0) { result.Add(next); continue; }
            if (n is atr) continue;
            foreach (var step in n.PossibleNextSteps) todo.Enqueue(step);
        }
        return result.Count > 0 ? result : new List<ad7> { q };
    }

    // What "at" (AddOption's atLine, "@text", content packs' "at" and "option") picks among items: by node name first
    // (the dialog file's internal id, any case, or the GUID in it: works.dialog's outline and UnderRailWorks-content.txt
    // list them), and only
    // when no item has that name, those whose text contains it (fragile: a game patch rewording it, a phrase in several
    // lines, the game running translated). byText: it fell back to the text.
    internal static List<T> Pick<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string> text, string at, out bool byText)
    {
        byText = false;
        if (string.IsNullOrEmpty(at)) return new List<T>();
        var all = items.ToList();
        // The game's node names are made by its editor as "<start of the text> (<GUID>)" (sometimes with a "*" after):
        // the whole name or the GUID alone picks the node.
        var guid = "(" + at + ")";
        var named = all.Where(x => string.Equals(name(x), at, StringComparison.OrdinalIgnoreCase) || (at.Length >= 32 && (name(x) ?? "").IndexOf(guid, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
        if (named.Count > 0) return named;
        byText = true;
        return all.Where(x => (text(x) ?? "").IndexOf(at, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
    }
    internal static List<ad7> PickLines(IEnumerable<ad7> lines, string at, out bool byText) { return Pick(lines, q => q.Name, q => q.g(), at, out byText); }
    // A patch that picked by text is logged once per mod, dialog and text (docs/ContentPacks.md, "Picking lines and
    // characters"), with the node names it found, so the author can switch to them.
    static readonly HashSet<string> toldText = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal static void ToldByText(string mod, string dialog, string at, IEnumerable<string> names)
    {
        lock (toldText) if (!toldText.Add(mod + "|" + dialog + "|" + at)) return;
        var list = names.Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
        Log.Write("dialogs: " + mod + "'s patch of " + dialog + " picked \"" + at + "\" by its text, not a node name (fragile: a game patch rewording it, other languages)"
            + (list.Count > 0 ? "; node name" + (list.Count > 1 ? "s" : "") + ": " + string.Join(", ", list) : "; the line has no node name"));
    }

    // aji.a(model, name): the loaded model's texts are final; apply the patches. Each mod's patch function runs on the
    // model (its StockLines changes happen as it calls them), then its AddOptions go on the matching lines' OptionLines
    // through the same InsertOption, then every inserted option is linked to where it goes.
    internal static void Patched(azm __0, string __1)
    {
        List<KeyValuePair<string, Action<DialogPatch>>> list;
        if (__0 == null || __1 == null || patching > 0 || !patches.TryGetValue(Norm(__1), out list)) return;
        patching++;
        try { foreach (var entry in list.ToList()) Apply(entry, __0, __1); }
        finally { patching--; }
    }

    static void Apply(KeyValuePair<string, Action<DialogPatch>> entry, azm __0, string __1)
    {
        {
            try
            {
                var p = new DialogPatch(__0);
                entry.Value(p);
                if (p.Added.Count > 0)
                {
                    var lines = p.StockLines;
                    foreach (var add in p.Added)
                    {
                        int added = 0;
                        var done = new HashSet<StockLine>();     // two matching lines may lead to one holder: it gets the option once
                        bool byText;
                        var picked = Pick(lines, x => x.Name, x => x.Text, add.Key, out byText);
                        if (byText && picked.Count > 0) ToldByText(entry.Key, __1, add.Key, picked.Select(x => x.Name));
                        foreach (var line in picked)
                            // A line without options of its own that goes on (Continue, or straight on) to the line that
                            // shows them (Jyles' "What room...?" -> an empty line with the rooms): the option goes there,
                            // and "@" still leads back to the line that matched (the first one, for a shared holder).
                            foreach (var holder in line.OptionLines)
                            {
                                if (!done.Add(holder)) continue;
                                p.Insert(holder, int.MaxValue, add.Value, line.Game);
                                added++;
                            }
                        if (added == 0) Log.Write("dialogs: " + entry.Key + "'s patch of " + __1 + " found no line \"" + add.Key + "\" to add to");
                    }
                }
                p.Link(entry.Key, __1);
            }
            catch (Exception ex) { Log.Warn("dialogs: " + entry.Key + "'s patch of " + __1 + " failed: " + ex.Message); }
        }
    }

    internal static void InstallPatches(HarmonyLib.Harmony harmony)
    {
        harmony.Patch(typeof(aji).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(azm), typeof(string) }, null),
            postfix: new HarmonyLib.HarmonyMethod(typeof(Dialogs).GetMethod("Patched", BindingFlags.Static | BindingFlags.NonPublic)));
    }
}
}
