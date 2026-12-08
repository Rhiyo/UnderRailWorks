// UnderRailWorks: the Works tab in the game's Options: settings only. A folding section for Works' own settings (built
// on SettingsPage over UnderRailWorks.ini, Options.cs), then one per loaded mod with settings. Switching mods on and off,
// their order and profiles are on the main menu's Mods screen (ModManager.cs). A mod describes its settings with a
// ModConfig class, or row by row with SettingsPage (toggles, choices, sliders, text fields, buttons, subsections,
// folding sections, rows of its own UiElements); ModConfig builds its rows on SettingsPage. Accept writes changed values to its settings file and calls its accepted callback.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// A mod's settings rows in Options -> Works, built row by row: the low-level way to a settings page. Add one with
// SettingsPage.Add; its build callback gets the page each time the Options window is built and adds rows in order.
// Rows with a key show that key's value in the mod's settings file (ModSettings) and write it back on Accept (Cancel
// drops the edits). A ModConfig class is the intent-level way (fields and attributes, no UI code): Works builds its rows
// on this page, so the two look alike. A mod can have both; the config's rows come first, in the same section.
//   SettingsPage.Add(this, p =>
//   {
//       p.Heading("Look");
//       p.Toggle("glow", "Glow", true);
//       p.Slider("size", "Size", 1, 10, 1, 4);
//       p.When("size", enabled: () => p.Get("glow") == "1", shown: null);
//       p.Section("Advanced", a => a.TextField("name", "Name", "Bob"));
//   }, accepted: () => Reread());
public sealed class SettingsPage
{
    internal readonly t1 Options;
    internal readonly cvh Page;
    // Where the rows' values come from and Accept writes them: the mod's settings file, or UnderRailWorks.ini for Works'
    // own section (Options.cs). Values are in the store's text form ("1"/"0", a choice's value, a number, text).
    readonly Func<string, string> read;
    readonly Action<string, string> write;
    readonly string mod;
    // Works' own section: its sliders show their value with "%" (a mod's show the plain number).
    internal bool PercentSliders;
    int subsectionFrom = -1;

    // Adds a settings page for mod in Options -> Works, in the mod's section (titled with its name, closed until
    // clicked). build adds the rows; it runs each time the Options window is built, as that mod (an exception is
    // reported as the mod's and leaves the rows built so far). accepted runs after Accept wrote changed values to
    // the settings file (also after Button's click called MarkChanged); edited(key, edit) runs while the player edits,
    // before Accept, for each key they just changed (not for values set through Set or SettingsEdit.Set). A mod can add
    // several pages: they show in the order added, after its ModConfig's rows. Pages go when the mod is reloaded or
    // switched off. Throws ArgumentNullException without a mod or build.
    public static void Add(WorksMod mod, Action<SettingsPage> build, Action accepted = null, Action<string, SettingsEdit> edited = null)
    {
        if (mod == null) throw new ArgumentNullException("mod");
        if (build == null) throw new ArgumentNullException("build");
        ModOptions.Register(mod.Id, build, accepted, edited, false);
    }

    abstract class Binding
    {
        public string Key;
        public abstract string Value { get; }
        public string Was;
        public abstract void Show(string value);
    }
    sealed class Tick : Binding
    {
        public cao Box;
        public override string Value { get { return Box.Checked ? "1" : "0"; } }
        public override void Show(string v) { Box.Checked = v == "1"; }
    }
    sealed class Pick : Binding
    {
        public aw9 Combo; public List<FixChoice> Items;
        public override string Value { get { var c = Combo.l() as FixChoice; return c == null ? Was : c.Value; } }
        public override void Show(string v) { var c = Items.FirstOrDefault(i => i.Value == v); if (c != null) Combo.b(c); }
    }
    sealed class Slide : Binding
    {
        public oz Slider;
        public double Scale = 1;     // a decimal setting: the game's slider holds value / Scale as whole numbers
        public override string Value { get { return UnderrailOptions.Moved(Slider) ? (Scale == 1 ? Slider.l().ToString(System.Globalization.CultureInfo.InvariantCulture) : Math.Round(Slider.l() * Scale, 10).ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture)) : Was; } }
        public override void Show(string v)
        {
            double n;
            if (double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out n)) Slider.e((int)Math.Round(n / Scale));
        }
    }
    readonly List<Binding> bindings = new List<Binding>();

    // Each row as built (its controls and its y range), for EnabledIf / ShowIf.
    sealed class Built
    {
        public string Key; public List<euz> Controls; public int Start, End;
        public Func<bool> Enabled, Shown; public TabScroll.Fold Fold; public bool? WasEnabled;
        public Dictionary<avo, Microsoft.Xna.Framework.Color> Colours = new Dictionary<avo, Microsoft.Xna.Framework.Color>();
    }
    readonly List<Built> rows = new List<Built>();
    int rowFrom, rowY;
    void BeginRow() { rowFrom = Page.Controls.Count; rowY = UnderrailOptions.RowY(Options); }
    void EndRow(string key, euz alsoMine)
    {
        var mine = Page.Controls.Cast<euz>().Skip(rowFrom).ToList();
        if (alsoMine != null && !mine.Contains(alsoMine)) mine.Add(alsoMine);     // a dropdown joins the page at the end
        rows.Add(new Built { Key = key, Controls = mine, Start = rowY, End = UnderrailOptions.RowY(Options) });
    }
    // Conditions on the last row built for key (a setting's key; for Text and Row, the label), checked live while the
    // Options page is open: while enabled returns false the row is greyed out (its labels) and its controls don't
    // take input; while shown returns false the row is hidden and the rows below move up. null: no condition of that
    // kind. Read other rows with Get, so a condition follows the player's edits before Accept. A condition that throws
    // is reported as the mod's and dropped. False when no row was built for key (yet).
    public bool When(string key, Func<bool> enabled = null, Func<bool> shown = null)
    {
        var r = rows.LastOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
        if (r == null) return false;
        r.Enabled = enabled; r.Shown = shown;
        if (shown != null && r.Fold == null) r.Fold = TabScroll.AddFold(Page, r.Start, r.End, false);
        return true;
    }

    // Hover text for the last row built for key (a setting's key; for Text and Row, the label): shown next to the
    // mouse once it rests on the row's label (on the row's control when it has no label of its own) for half a
    // second, as Ui.Tooltip. null: none. False when no row was built for key (yet). [Tooltip] on a ModConfig field
    // does this for its row.
    public bool Tooltip(string key, string text)
    {
        var r = rows.LastOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
        if (r == null) return false;
        var labels = r.Controls.Where(c => c is avo || c is d7w).ToList();     // the game's text labels
        foreach (var c in labels.Count > 0 ? labels : r.Controls) Widgets.SetTooltip(UiElement.Of(c), text);
        return true;
    }

    // A setting as the Options page shows it now, in the settings file's form ("1"/"0", a choice's value, a number, text):
    // this page's rows, then the mod's other pages, else the value saved in the settings file; null when there's none.
    public string Get(string key) { return Value(key) ?? ModOptions.Value(mod, key); }

    // The value a row shows now (the settings file's form), and setting it (shown at once, saved on Accept).
    internal string Value(string key) { var b = bindings.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase)); return b == null ? null : b.Value; }
    readonly Dictionary<string, string> seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    internal bool SetValue(string key, string value)
    {
        var b = bindings.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (b == null || value == null) return false;
        b.Show(value);
        seen[b.Key] = b.Value;     // not an edit of the player's: OnEdit isn't called for it
        return true;
    }
    // The keys the player changed since the last call.
    internal List<string> Edited()
    {
        var list = new List<string>();
        foreach (var b in bindings)
        {
            string v = b.Value, last;
            if (!seen.TryGetValue(b.Key, out last)) last = b.Was;
            if (v == last) continue;
            seen[b.Key] = v;
            list.Add(b.Key);
        }
        return list;
    }
    static readonly System.Reflection.PropertyInfo LabelColour = typeof(avo).GetProperty("Color");
    static readonly Microsoft.Xna.Framework.Color Greyed = new Microsoft.Xna.Framework.Color(110, 105, 95);
    // Applies the rows' conditions; true when a row was hidden or shown (the page must be laid out again).
    internal bool ApplyRules()
    {
        bool moved = false;
        foreach (var r in rows)
        {
            if (r.Enabled != null)
            {
                bool on = true;
                try { var test = r.Enabled; ModScope.As(mod, test, () => on = test()); } catch (Exception ex) { ModErrors.Report(mod, "a setting's EnabledIf", ex); r.Enabled = null; }
                if (r.WasEnabled != on)
                {
                    r.WasEnabled = on;
                    foreach (var c in r.Controls)
                    {
                        var label = c as avo;
                        if (label != null && LabelColour != null)
                        {
                            if (!r.Colours.ContainsKey(label)) r.Colours[label] = (Microsoft.Xna.Framework.Color)LabelColour.GetValue(label, null);
                            LabelColour.SetValue(label, on ? r.Colours[label] : Greyed, null);
                        }
                        else c.Enabled = on;
                    }
                }
            }
            if (r.Shown != null && r.Fold != null)
            {
                bool show = true;
                try { var test = r.Shown; ModScope.As(mod, test, () => show = test()); } catch (Exception ex) { ModErrors.Report(mod, "a setting's ShowIf", ex); r.Shown = null; }
                if (r.Fold.Closed == show) { r.Fold.Closed = !show; moved = true; }
            }
        }
        return moved;
    }

    internal SettingsPage(t1 options, cvh page, ModSettings settings, string mod)
        : this(options, page, mod, settings.Get, (k, v) => { settings.Set(k, v); Log.Write("mods: " + mod + ": " + k + "=" + v); }) { }
    internal SettingsPage(t1 options, cvh page, string owner, Func<string, string> read, Action<string, string> write)
    {
        Options = options; Page = page; mod = owner; this.read = read; this.write = write;
    }

    void EndSubsection()
    {
        if (subsectionFrom >= 0) UnderrailOptions.Indent(Page, subsectionFrom);
        subsectionFrom = -1;
    }
    internal void Finish() { EndSubsection(); }

    // A heading inside the mod's section (the game's options heading).
    public void Heading(string text) { EndSubsection(); UnderrailOptions.HeadingRow(Options, text); }

    // An indented subsection: its heading and the rows after it, up to the next heading, subsection or Section (or the
    // end of the Section it is in).
    public void Subsection(string text)
    {
        EndSubsection();
        subsectionFrom = Page.Controls.Count;
        UnderrailOptions.HeadingRow(Options, text);
    }

    // A tick box for an on/off setting: ticked when the settings file's key is on ("1", "true" or "on"), fallback when it's
    // missing; Accept writes "1" or "0".
    public void Toggle(string key, string label, bool fallback)
    {
        bool v = ModSettings.ParseBool(read(key), fallback);
        BeginRow();
        var box = UnderrailOptions.TickBox(Options, label, v);
        bindings.Add(new Tick { Key = key, Was = v ? "1" : "0", Box = box });
        EndRow(key, box);
    }

    // A dropdown: texts are what the player sees, values what the settings file holds (the same length; compared in any case).
    // Shows key's value, or fallback when it is missing or not one of values (the first item when fallback isn't one
    // either). Nothing is added when texts is empty. Throws ArgumentException when values isn't one per text (as
    // NewGamePage.Choice).
    public void Choice(string key, string label, string[] texts, string[] values, string fallback)
    {
        if (texts == null || texts.Length == 0) return;
        if (values == null || values.Length != texts.Length) throw new ArgumentException("a value for each text", "values");
        var items = texts.Select((t, i) => new FixChoice(t, values[i])).ToList();
        string v = read(key);
        if (v == null || !items.Any(i => i.Value.Equals(v, StringComparison.OrdinalIgnoreCase))) v = fallback;
        if (items.Count == 0) return;
        var current = items.FirstOrDefault(i => i.Value.Equals(v, StringComparison.OrdinalIgnoreCase)) ?? items[0];     // a default that isn't one of them (an enum field left at 0)
        BeginRow();
        var combo = UnderrailOptions.Add(Options, label, items, current, current);
        bindings.Add(new Pick { Key = key, Was = current.Value, Combo = combo, Items = items });
        EndRow(key, combo);
    }

    // The game's slider for a whole number from min to max, moving in step; shows key's value (kept inside the range),
    // fallback when missing. Accept writes it only when the slider was moved.
    public void Slider(string key, string label, int min, int max, int step, int fallback)
    {
        int v = ModSettings.ParseInt(read(key), fallback, min, max);
        BeginRow();
        var slider = UnderrailOptions.SliderRow(Options, Page, "works." + mod + "." + key, label, v, min, max, step, PercentSliders);
        if (slider != null) bindings.Add(new Slide { Key = key, Was = v.ToString(System.Globalization.CultureInfo.InvariantCulture), Slider = slider });
        EndRow(key, slider);
    }

    // The game's slider for a decimal number from min to max in steps of step (0 or less: 0.1), showing the value with
    // up to four decimals; key's value is kept inside the range, fallback when missing. Accept writes it only when the
    // slider was moved.
    public void Slider(string key, string label, double min, double max, double step, double fallback)
    {
        if (step <= 0) step = 0.1;
        double v = fallback; double parsed;
        var raw = read(key);
        if (raw != null && double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsed)) v = Math.Max(min, Math.Min(max, parsed));
        BeginRow();
        var slider = UnderrailOptions.SliderRow(Options, Page, "works." + mod + "." + key, label, (int)Math.Round(v / step), (int)Math.Round(min / step), (int)Math.Round(max / step), 1,
            false, i => Math.Round(i * step, 4).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
        if (slider != null) bindings.Add(new Slide { Key = key, Was = v.ToString(System.Globalization.CultureInfo.InvariantCulture), Slider = slider, Scale = step });
        EndRow(key, slider);
    }

    // A button on its own row (label at the left, the game's button with text); click runs on the options screen, as
    // the mod, with this page (e.g. to put rows back with Set, then MarkChanged). It isn't a setting: no key, and When
    // can't grey or hide its row.
    public void Button(string label, string text, Action<SettingsPage> click)
    {
        var button = UnderrailOptions.NewButton(Options, text, () => { try { ModScope.As(mod, click, () => click(this)); } catch (Exception ex) { ModErrors.Report(mod, "a settings button", ex); } });
        UnderrailOptions.ControlRow(Options, label, button);
    }

    // A one-line text field for a text setting (the game's own field, Ui.TextBox, in a frame): shows key's value
    // (fallback when missing), up to maxLength characters; the player clicks it and types (each key typed is an edit).
    // Accept writes what it holds.
    public void TextField(string key, string label, string fallback, int maxLength = 100)
    {
        string v = read(key) ?? fallback ?? "";
        var box = Ui.TextBox(360, maxLength);
        box.Text = v;
        bindings.Add(new Typed { Key = key, Was = box.Text, Box = box });
        // The game's field shows its box only under the mouse or while typing; a frame shows there is one.
        var frame = Ui.Panel(box.Width + 2, box.Height + 2);
        Ui.Add(frame, box, 1, 1);
        Row(label, frame, key);
    }
    sealed class Typed : Binding
    {
        public UiTextBox Box;
        public override string Value { get { return Box.Text; } }
        public override void Show(string v) { Box.Text = v; }
    }

    // The game's key-capture field (as a row of Options -> Controls has) for one of the mod's keybinds: shows its key
    // now; the player clicks it and presses a key (Delete: unbound; Escape: left as it was; as in the Controls tab).
    // Accept binds it (as Keybind.Rebind; Keybinds.Changed runs with InOptions) when it differs. Unlike the Controls tab
    // it doesn't ask about a key another action uses: both act, and the clash is logged. Its key for When is "key.<id>" (the
    // keybind's key in the settings file). Throws ArgumentNullException without a keybind.
    public void KeyField(Keybind keybind, string label)
    {
        if (keybind == null) throw new ArgumentNullException("keybind");
        var field = UnderrailOptions.NewKeyField(keybind.Slot);
        bindings.Add(new Capture { Key = keybind.SettingKey, Was = keybind.Key.ToString(), Field = field, Bind = keybind });
        Row(label, UiElement.Of(field), keybind.SettingKey);
    }
    sealed class Capture : Binding
    {
        public clf Field; public Keybind Bind;
        public override string Value { get { return Field.s().ToString(); } }
        public override void Show(string v) { Microsoft.Xna.Framework.Input.Keys k; if (Enum.TryParse(v, true, out k)) Field.a(k); }
    }

    // A row of text instead of a control (label at the left, text in grey where a control would be): a value shown
    // but not edited here, or a note. When takes its label as the key.
    public void Text(string label, string text)
    {
        var note = Ui.Label(text, 360);
        Ui.SetColor(note, new Microsoft.Xna.Framework.Color(160, 160, 150));
        Row(label, note);
    }

    // A row with the mod's own element where a control would be (label at the left): a Ui.TextBox, Ui.Custom,
    // Ui.Choice, a panel of several... Its size is the element's; what it does and saving it are up to the mod (read
    // and write ModSettings itself, e.g. in accepted). When takes its label as the key.
    public void Row(string label, UiElement control) { Row(label, control, label); }
    void Row(string label, UiElement control, string key)
    {
        if (control == null) throw new ArgumentNullException("control");
        BeginRow();
        UnderrailOptions.ControlRow(Options, label, control.Control);
        // The game's row builder centres a control taller than its label on the label, so its top lands above the
        // row's start: inside the row before's range, and folded away with it when that row is hidden (measured: a
        // text field after a ShowIf row never showed). The whole row moves down to start at the row's start.
        int lift = rowY - UnderrailDropdownScroll.Y(UnderrailDropdownScroll.LocationOf(control.Control));
        if (lift > 0)
        {
            foreach (var c in Page.Controls.Cast<euz>().Skip(rowFrom).Concat(new[] { control.Control }).Distinct().ToList())
            {
                var at = UnderrailDropdownScroll.LocationOf(c);
                UnderrailDropdownScroll.Move(c, UnderrailDropdownScroll.X(at), UnderrailDropdownScroll.Y(at) + lift);
            }
            UnderrailOptions.SetRowY(Options, UnderrailOptions.RowY(Options) + lift);
        }
        EndRow(key, control.Control);
    }

    // A folding section inside the page: a header row the width of the page (Works' accordion, as each mod's own
    // section) and the rows build adds to this page, shown while it is open. A click on the header opens or closes it;
    // it stays as the player left it while the game runs, open at first when open is true. Sections can hold sections.
    // If build throws, the rows it added before that still fold under the header (the error goes where the page's
    // own build errors go).
    public void Section(string title, Action<SettingsPage> build, bool open = false)
    {
        if (build == null) throw new ArgumentNullException("build");
        EndSubsection();
        ModOptions.Section(Options, Page, title, null, mod + ":" + title, () => { build(this); EndSubsection(); }, open);
    }

    // Shows value in key's row now (in the settings file's form; saved on Accept, dropped on Cancel), e.g. for a reset
    // button. It doesn't call edited (the row's new value counts as already seen). Nothing happens when this page has
    // no row for key, or value is null.
    public void Set(string key, string value) { SetValue(key, value); }

    // Counts as changed on Accept even if no row's value differs, so accepted runs (Restore defaults on values that
    // were defaults already: the mod still hears of it).
    internal bool Touched;
    // Makes the next Accept run this page's accepted callback even if no row's value changed (e.g. from a reset
    // Button whose values were defaults already).
    public void MarkChanged() { Touched = true; }

    // A line across the page under the rows before it (the game's options separator, as between its own groups of
    // options). It ends an open Subsection: the rows after it aren't indented.
    public void Separator() { EndSubsection(); UnderrailOptions.SeparatorRow(Options); }
    // Grey text across the page's width, wrapped onto as many lines as it needs (an explanation under a row or a
    // group). It isn't a setting: no key, and When can't grey or hide it.
    public void Note(string text) { ModOptions.Paragraph(Options, Page, text, ModOptions.Quiet); }

    // Accept: the changed values into the store (the mod's settings file).
    internal bool Save()
    {
        bool changed = false;
        foreach (var b in bindings)
        {
            string v = b.Value;
            if (v == null || v == b.Was) continue;
            var capture = b as Capture;
            if (capture != null) { Keybinds.Set(capture.Bind, capture.Field.s(), true); changed = true; continue; }
            write(b.Key, v);
            changed = true;
        }
        return changed;
    }
}

// The Works tab of the game's Options window (Options -> Works), where each mod's settings pages (SettingsPage) are
// shown.
static class ModOptions
{
    sealed class Entry { public Action<SettingsPage> Build; public Action Changed; public Action<string, SettingsEdit> Edited; public bool Config; }
    // A mod's pages, in order: its ModConfig's first, then its own (SettingsPage.Add) in the order added. A list, not
    // one entry: a mod may have both (one replacing the other lost the config's rows).
    static readonly Dictionary<string, List<Entry>> Pages = new Dictionary<string, List<Entry>>(StringComparer.OrdinalIgnoreCase);

    sealed class Built { public string Mod; public Entry Entry; public SettingsPage Page; }
    sealed class Tab
    {
        public List<Built> Pages = new List<Built>();
        public List<ModInfo> WithSettings = new List<ModInfo>();
        public cvh Page;
    }
    static readonly ConditionalWeakTable<t1, Tab> Tabs = new ConditionalWeakTable<t1, Tab>();

    // From a mod's Load (SettingsPage.Add, ModConfig): a page of settings rows in the Works tab. changed runs after
    // Accept wrote new values. config: a ModConfig's page, placed before the mod's own.
    internal static void Forget(string mod) { Pages.Remove(mod); }
    internal static bool HasPage(string mod) { List<Entry> l; return Pages.TryGetValue(mod, out l) && l.Count > 0; }
    internal static void Register(string mod, Action<SettingsPage> build, Action changed, Action<string, SettingsEdit> edited, bool config)
    {
        List<Entry> list;
        if (!Pages.TryGetValue(mod, out list)) Pages[mod] = list = new List<Entry>();
        var e = new Entry { Build = build, Changed = changed, Edited = edited, Config = config };
        if (config) list.Insert(list.Count(x => x.Config), e); else list.Add(e);
    }

    // --- Settings that depend on others (ModConfig's EnabledIf / ShowIf / OnEdit), live on the open Options page ---

    static Tab Live { get { var o = UiHooks.CurrentOptions; Tab t; return o != null && Tabs.TryGetValue(o, out t) ? t : null; } }

    // A setting as the page shows it now (the open Options page), else as saved (the settings file); null: no such mod or key.
    internal static string Value(string mod, string key)
    {
        var tab = Live;
        if (tab != null) foreach (var p in tab.Pages) if (p.Mod.Equals(mod, StringComparison.OrdinalIgnoreCase)) { var v = p.Page.Value(key); if (v != null) return v; }
        var m = ModLoader.Find(mod);
        if (m == null || !m.Loaded || !HasPage(m.Id)) return null;
        return ModSettings.For(m.Id).Get(key);
    }
    internal static bool SetValue(string mod, string key, string value)
    {
        var tab = Live;
        if (tab == null) return false;
        foreach (var p in tab.Pages) if (p.Mod.Equals(mod, StringComparison.OrdinalIgnoreCase) && p.Page.SetValue(key, value)) return true;
        return false;
    }
    internal static bool Truthy(string v) { return v != null && (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("on", StringComparison.OrdinalIgnoreCase)); }
    // want: null = on; "x" = equals x (any case; numbers by value); "!x" = anything but x.
    internal static bool Matches(string actual, string want)
    {
        if (want == null) return Truthy(actual);
        bool not = want.StartsWith("!");
        if (not) want = want.Substring(1);
        bool same;
        double a, b;
        if (actual != null && double.TryParse(actual, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a)
            && double.TryParse(want, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out b)) same = a == b;
        else if (want.Equals("true", StringComparison.OrdinalIgnoreCase) || want.Equals("false", StringComparison.OrdinalIgnoreCase)) same = Truthy(actual) == want.Equals("true", StringComparison.OrdinalIgnoreCase);
        else same = string.Equals(actual, want, StringComparison.OrdinalIgnoreCase);
        return not ? !same : same;
    }

    // Every update while an Options page with mod settings exists: the player's edits go to their mod's OnEdit, then
    // every row's conditions are applied (greyed / hidden), across mods.
    static Tab ticked;
    internal static void Tick()
    {
        var tab = Live;
        if (tab == null) return;
        bool first = ticked != tab; ticked = tab;
        bool edited = false;
        foreach (var p in tab.Pages)
        {
            var keys = p.Page.Edited();
            if (keys.Count == 0) continue;
            edited = true;
            var e = p.Entry;
            if (e.Edited == null) continue;
            foreach (var k in keys)
            {
                var key = k; var edit = new SettingsEdit(p.Mod);
                try { ModScope.As(p.Mod, e.Edited, () => e.Edited(key, edit)); } catch (Exception ex) { ModErrors.Report(p.Mod, "OnEdit", ex); }
            }
        }
        if (!first && !edited) return;
        bool moved = false;
        foreach (var p in tab.Pages) moved |= p.Page.ApplyRules();
        if (moved) TabScroll.Refold(tab.Page);
    }

    internal static readonly Color Bad = new Color(225, 90, 70), Quiet = new Color(150, 140, 125);
    const int TopMargin = 10;

    // A line of text at the left column, as wide as the page allows.
    internal static avo Text(t1 options, cvh page, string text, Color? color = null)
    {
        int width = UnderrailDropdownScroll.W(page.Size) - 2 * UnderrailOptions.Left(options) - 40;
        var label = UnderrailOptions.Label(options, width);
        label.a(cab.a);     // left-aligned
        label.Text = text;
        if (color.HasValue) Paint(label, color.Value);
        UnderrailOptions.PlaceRow(options, label);
        return label;
    }

    // Text over as many lines as the page's width needs, each a Text line.
    internal static void Paragraph(t1 options, cvh page, string text, Color? color = null)
    {
        int width = UnderrailDropdownScroll.W(page.Size) - 2 * UnderrailOptions.Left(options) - 40;
        // Ui.Wrap measures in Works' interface font; the options page's labels use a wider one (measured: a line Ui.Wrap
        // fitted was cut off at about 90% of the width), so it wraps with room to spare.
        foreach (var line in Ui.Wrap(text, width * 3 / 4)) Text(options, page, line, color);
    }

    // avo.Color is typed with the game's XNA reference (CS0012 here), so it is set by reflection.
    static readonly System.Reflection.PropertyInfo ColorProperty = typeof(avo).GetProperty("Color");
    static void Paint(avo label, Color color) { ColorProperty.SetValue(label, color, null); }

    static void Gap(t1 options, int px) { UnderrailOptions.SetRowY(options, UnderrailOptions.RowY(options) + px); }

    // The owner name of Works' own section's page (its rows' slider keys, errors, the Tick lists).
    internal const string WorksOwner = "UnderRailWorks";
    // The whole tab: Works' own settings in a Works settings section under its heading (works: their rows, from
    // Options.AddTab, on a SettingsPage over worksRead / worksWrite, worksAccepted after Accept wrote them; null: no
    // section), then a Mod settings heading and a section per loaded mod with settings, in load order, closed until its
    // title is clicked (sections stay as the player left them while the game runs).
    internal static void ListView(t1 options, cvh page, Action<SettingsPage> works, Func<string, string> worksRead, Action<string, string> worksWrite, Action worksAccepted)
    {
        var tab = new Tab { Page = page };
        Tabs.Remove(options);
        Tabs.Add(options, tab);
        Gap(options, TopMargin);
        tab.WithSettings = ModLoader.Mods.Where(m => m.Loaded && HasPage(m.Id)).OrderBy(m => m.LoadIndex).ToList();

        // Works' own settings fold away as a section too (Nov 30 2026: both parts matter, so both show at the top).
        UnderrailOptions.HeadingRow(options, "UnderRailWorks " + FixVersion.Shown);
        if (works != null) Section(options, page, "Works settings", null, "works:engine", () =>
        {
            // Built on SettingsPage as a mod's section is, on UnderRailWorks.ini instead of a mod's settings file.
            var worksPage = new SettingsPage(options, page, WorksOwner, worksRead, worksWrite) { PercentSliders = true };
            try { works(worksPage); }
            catch (Exception ex) { Log.Warn("options: Works settings rows failed: " + ex); }
            worksPage.Finish();
            tab.Pages.Add(new Built { Mod = WorksOwner, Entry = new Entry { Changed = worksAccepted, Config = true }, Page = worksPage });
        });
        Gap(options, 6);
        UnderrailOptions.SeparatorRow(options);
        UnderrailOptions.HeadingRow(options, "Mod settings");
        Text(options, page, "Switch mods on and off, and change their order, with the main menu's Mods button.", Quiet);
        var troubled = ModLoader.Mods.Where(m => m.Loaded && m.Failures > 0).ToList();
        if (troubled.Count > 0) Text(options, page, "Errors this session: " + string.Join(", ", troubled.Select(m => m.Name + " (" + m.Failures + ")").ToArray()) + "; see UnderRailWorks.log", Bad);
        if (tab.WithSettings.Count == 0) Text(options, page, ModLoader.Mods.Any(m => m.Loaded) ? "None of the loaded mods has settings." : "No mods are loaded.", Quiet);
        Gap(options, 4);
        foreach (var mod in tab.WithSettings)
        {
            var m = mod;
            Section(options, page, m.Name, m.Version != null ? m.VersionText : null, m.Id, () =>
            {
                foreach (var entry in Pages[m.Id].ToList())
                {
                    var modPage = new SettingsPage(options, page, ModSettings.For(m.Id), m.Id);
                    var e = entry;
                    try { ModScope.As(m.Id, e.Build, () => e.Build(modPage)); }
                    catch (Exception ex) { if (e.Config) Log.Write("mods: " + m.Id + ": settings rows failed: " + ex); else ModErrors.Report(m.Id, "its settings page", ex); }
                    modPage.Finish();
                    tab.Pages.Add(new Built { Mod = m.Id, Entry = e, Page = modPage });     // the rows built before a failure still save
                }
            });
        }
    }

    // Open sections, by key (a mod's id; "mod:title" for SettingsPage.Section), for this run of the game; Seen: keys
    // whose first state (open or closed) was already given.
    static readonly HashSet<string> Open = new HashSet<string>(StringComparer.OrdinalIgnoreCase), Seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    // An accordion row (as web frameworks' disclosure headers): the whole width is the title, a chevron at its left
    // (pointing right when closed, down when open), the version at its right in grey, a thin rule under it in the
    // interface's orange, a faint highlight under the mouse; a click anywhere on it opens or closes the rows build adds,
    // which are folded away (TabScroll) while closed.
    static readonly Color Title = new Color(222, 132, 40), TitleHot = new Color(250, 180, 90), Rule = new Color(120, 66, 12), HotFill = new Color(70, 40, 10, 110), Meta = new Color(150, 140, 125);
    internal static void Section(t1 options, cvh page, string title, string meta, string key, Action build, bool openAtFirst = false)
    {
        if (Seen.Add(key) && openAtFirst) Open.Add(key);
        bool open = Open.Contains(key);
        TabScroll.Fold fold = null;
        int width = UnderrailDropdownScroll.W(page.Size) - 2 * UnderrailOptions.Left(options) - 40;
        UiElement header = null;
        // The click comes in an update (Ui.Custom's click): checking the press while drawing missed it whenever two
        // updates ran between frames (measured Nov 30 2026).
        header = Ui.Custom(width, Ui.LineHeight + Ui.S(10), c =>
        {
            var b = c.Bounds;
            bool hot = Ui.IsHot(header);
            bool closed = fold == null || fold.Closed;
            if (hot) c.Fill(b, HotFill);
            var color = hot ? TitleHot : Title;
            int s = Math.Max(4, Ui.S(5)), cx = b.X + Ui.S(8) + s / 2, cy = b.Y + (b.Height - 1) / 2;
            if (closed) for (int i = 0; i <= s; i++) c.Fill(new Rectangle(cx - s / 2 + i, cy - (s - i), 1, 2 * (s - i) + 1), color);     // pointing right
            else for (int j = 0; j <= s; j++) c.Fill(new Rectangle(cx - (s - j), cy - s / 2 + j, 2 * (s - j) + 1, 1), color);           // pointing down
            int textY = b.Y + (b.Height - Ui.LineHeight) / 2;
            c.Text(title, b.X + Ui.S(8) + s + Ui.S(12), textY, color);
            if (meta != null) c.Text(meta, b.Right - Ui.S(8) - Ui.TextWidth(meta), textY, Meta);
            c.Fill(new Rectangle(b.X, b.Bottom - 1, b.Width, 1), Rule);
        }, at =>
        {
            if (fold == null) return;
            fold.Closed = !fold.Closed;
            if (fold.Closed) Open.Remove(key); else Open.Add(key);
            Log.Write("options: section " + key + (fold.Closed ? " closed" : " opened"));
            TabScroll.Refold(page);
        });
        UnderrailOptions.PlaceRow(options, header.Control);
        int start = UnderrailOptions.RowY(options);
        try
        {
            Gap(options, 4);
            build();
        }
        finally
        {
            // Also when build threw: the header must still open and close what it did add.
            Gap(options, 10);
            fold = TabScroll.AddFold(page, start, UnderrailOptions.RowY(options), !open);
        }
    }

    internal static void Save(t1 options)
    {
        Tab tab;
        if (!Tabs.TryGetValue(options, out tab)) return;
        foreach (var p in tab.Pages)
        {
            try
            {
                var changed = p.Entry.Changed;
                if ((p.Page.Save() | p.Page.Touched) && changed != null) ModScope.As(p.Mod, changed, changed);
            }
            catch (Exception ex) { if (p.Entry.Config) Log.Write("mods: " + p.Mod + ": saving options failed: " + ex); else ModErrors.Report(p.Mod, "its settings page's accepted", ex); }
        }
    }
}
}
