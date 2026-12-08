// UnderRailWorks: options on the game's own new-game screen (Game Rules: c9v, shown between New Game and character
// creation; the new game already exists then: StartNewGame = create (GameEvents.NewGame), this screen, character
// creation), in a "Mods" tab beside the game's Rules and Custom tabs, built with the screen's own row builders. What
// the player sets is kept with the new game (the mod's SaveData, "newgame.<key>": a whole number, or a dropdown's value
// string) and read back with Get; a save from before the option existed gives the fallback. Not changeable later: as the game's own difficulty.
// Two ways in:
//   NewGameOptions.AddChoice(this, "challenge", "Challenge", new[] { "Off", "Tough", "Brutal" }, 0);
//   NewGameOptions.AddSlider(this, "taken", "Damage you take", 100, 300, 10, 100, percent: true);
// leave the look to Works (today both are the screen's slider rows, as its Custom tab's). Row by row, the low-level way
// (AddSlider and AddChoice are built on it):
//   NewGamePage.Add(this, p => { p.Heading("Gauntlet"); p.Toggle("ironman", "Ironman", false);
//                                p.Choice("foes", "Foes", new[] { "Fewer", "Usual", "More" }, new[] { "few", "usual", "many" }, "usual"); });
// Reading the values:
//   NewGameOptions.Applied.Add(this, e => Use(NewGameOptions.Get(this, "challenge", 0)));   // the player pressed Accept
//   var foes = NewGameOptions.Get(this, "foes", "usual");                                     // a dropdown's value
//   GameEvents.GameLoaded.Add(this, g => Use(NewGameOptions.Get(this, "challenge", 0)));    // a saved game
// The game's side: c9v builds rows with a(key, label, control, extra, centre, wide, offset, hover) at the next row's y
// (field ai), starting a new column (ah) when a row would pass the page's bottom; its sliders with an 11-argument a(...)
// (label, slider, value text); a separator line with b(bool); dropdowns are added to the page last (d()), so they open
// over the rows below. It has no heading or tick box builder of its own: headings are its row label in the font of the
// Rules tab's headings, tick boxes the Options window's (t1.b(bool), as Ui.TickBox).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Arguments of NewGameOptions.Applied: where the new game's option values came from.
    public sealed class NewGameChoices
    {
        internal NewGameChoices() { }
        // True: the player accepted the new-game screen; false: rules chosen ahead (Session.StartNewGameAs).
        public bool OnScreen { get; internal set; }
    }

    // Mods' options on the game's new-game screen (a Mods tab), and the values chosen for the current game. AddSlider and
    // AddChoice leave the look to Works; NewGamePage builds the rows one by one.
    public static class NewGameOptions
    {
        // What builds a mod's rows: a NewGamePage's build, or one AddSlider / AddChoice row (Key: replaced by key).
        internal sealed class Entry { public WorksMod Mod; public string Key; public Action<NewGamePage> Build; }
        internal static readonly List<Entry> Entries = new List<Entry>();
        // A row shown now: its mod and key, reading and setting its value.
        internal sealed class Shown { public WorksMod Mod; public string Key; public Func<object> Read; public Action<object> Write; }
        internal static readonly List<Shown> Rows = new List<Shown>();

        internal static void Register(WorksMod mod, string key, Action<NewGamePage> build)
        {
            lock (Entries)
            {
                if (key != null) Entries.RemoveAll(e => e.Mod == mod && e.Key == key);
                Entries.Add(new Entry { Mod = mod, Key = key, Build = build });
            }
        }

        // A slider on the new-game screen's Mods tab, from min to max (step: its small step, 5 x step the large one),
        // starting at fallback, shown as a number or a percentage. The same key again replaces it. Read the choice with
        // Get. Works chooses how it looks (today the screen's slider row: NewGamePage.Slider); built on NewGamePage.
        // The numbers are in the order of every slider of the API (NewGamePage.Slider, SettingsPage.Slider).
        public static void AddSlider(WorksMod mod, string key, string label, int min, int max, int step, int fallback, bool percent = false)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            Register(mod, key, p => p.Slider(key, label, min, max, step, fallback, percent));
        }

        // A choice between names. Its value is the index, starting at fallback. Throws ArgumentException with fewer
        // than two names. The same key again replaces it. Works chooses how it looks (today a slider over the names, showing the chosen one:
        // NewGamePage.Slider with names); built on NewGamePage. For a dropdown, see NewGamePage.Choice.
        public static void AddChoice(WorksMod mod, string key, string label, string[] names, int fallback = 0)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            if (names == null || names.Length < 2) throw new ArgumentException("a choice needs two or more names");
            var copy = names.ToArray();
            Register(mod, key, p => p.Slider(key, label, copy, fallback));
        }

        internal static void Forget(string mod)
        {
            lock (Entries) { Entries.RemoveAll(e => e.Mod.Id == mod); Rows.RemoveAll(r => r.Mod.Id == mod); }
        }

        // The whole number chosen for the current game: a slider's value, a toggle's 1 or 0, AddChoice's index
        // (fallback: a game started without it, or no game, or a value that isn't a number).
        public static int Get(WorksMod mod, string key, int fallback)
        {
            var d = SaveData.Of(mod);
            return d.Has("newgame." + key) ? d.Get("newgame." + key, fallback) : fallback;
        }
        // The value chosen for the current game as text: a NewGamePage.Choice dropdown's value (one of its values, as
        // SettingsPage.Choice keeps one in the settings file); a number is given as its digits. Fallback: a game started
        // without it, or no game.
        public static string Get(WorksMod mod, string key, string fallback)
        {
            var v = SaveData.Of(mod).Get("newgame." + key);
            return v == null ? fallback : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        }
        // True when the current game holds a value for key from the new-game screen; false for a game started before
        // the option existed.
        public static bool Chosen(WorksMod mod, string key) { return SaveData.Of(mod).Has("newgame." + key); }

        // The player accepted the new-game screen (NewGameChoices.OnScreen true), or a new game started with rules
        // chosen ahead (Session.StartNewGameAs; OnScreen false): the values are in each mod's data (Get) for the new game.
        // Not run when no mod added options, nor when the screen was Session.ChooseNewGameRules' (no game starts; the
        // values are in NewGameRules.ModValues).
        public static readonly Hook<Action<NewGameChoices>> Applied = new Hook<Action<NewGameChoices>>("NewGameOptions.Applied");

        // The values shown on the screen now ("<mod>/<key>" -> value), and the same put into a new game later (rules chosen
        // ahead: Session.ChooseNewGameRules / StartNewGameAs).
        internal static List<KeyValuePair<string, object>> Values() { lock (Entries) return Rows.Select(r => new KeyValuePair<string, object>(r.Mod.Id + "/" + r.Key, r.Read())).ToList(); }
        // The screen's rows set to these values (rules chosen before, shown again).
        internal static void Show(List<KeyValuePair<string, object>> values)
        {
            if (values == null) return;
            lock (Entries)
                foreach (var r in Rows)
                {
                    var v = values.FirstOrDefault(x => x.Key == r.Mod.Id + "/" + r.Key);
                    if (v.Key != null) r.Write(v.Value);
                }
        }
        internal static void Apply(List<KeyValuePair<string, object>> values)
        {
            if (values == null || values.Count == 0) return;
            foreach (var kv in values)
            {
                int at = kv.Key.IndexOf('/');
                var mod = at < 0 ? null : ModLoader.Find(kv.Key.Substring(0, at));
                if (mod == null || mod.Instance == null) continue;
                SaveData.Of(mod.Instance).SetOwn("newgame." + kv.Key.Substring(at + 1), kv.Value);
                Log.Write("new game: " + kv.Key + " = " + kv.Value);
            }
            if (Applied.Any) { var e = new NewGameChoices { OnScreen = false }; Applied.Run(h => h(e)); }
        }

        // Accept on the new-game screen: the values shown go into each mod's data for the game being created.
        internal static void Accepted()
        {
            if (Session.RulesTaken)
            {
                // The screen came from Session.ChooseNewGameRules: its values went to that callback (NewGameRules.ModValues);
                // no game starts, so nothing is written and NewGameOptions.Applied doesn't run.
                Session.RulesTaken = false;
                lock (Entries) Rows.Clear();
                return;
            }
            List<KeyValuePair<Shown, object>> values;
            lock (Entries) { values = Rows.Select(r => new KeyValuePair<Shown, object>(r, r.Read())).ToList(); Rows.Clear(); }
            foreach (var kv in values)
            {
                SaveData.Of(kv.Key.Mod).SetOwn("newgame." + kv.Key.Key, kv.Value);
                Log.Write("new game: " + kv.Key.Mod.Id + " " + kv.Key.Key + " = " + kv.Value);
            }
            if (values.Count > 0 && Applied.Any) { var e = new NewGameChoices { OnScreen = true }; Applied.Run(h => h(e)); }
        }
    }

    // A mod's rows on the new-game screen's Mods tab, built row by row: the low-level way to new-game options (Add one
    // with NewGamePage.Add). NewGameOptions.AddSlider / AddChoice are the intent-level way, built on it. Each row with a
    // key puts its value into the new game on Accept (the mod's SaveData, "newgame.<key>"), read back with
    // NewGameOptions.Get: a toggle's is 1 or 0, a slider's a whole number, a dropdown's (Choice) the value string of
    // the text chosen. Rows are in the screen's layout: one column after
    // another, top to bottom, in the order mods added them.
    public sealed class NewGamePage
    {
        readonly c9v screen;
        readonly WorksMod mod;
        internal NewGamePage(c9v screen, WorksMod mod) { this.screen = screen; this.mod = mod; }

        // Adds rows for mod to the new-game screen's Mods tab: build runs each time the screen is built (from New
        // Game), as that mod (an exception is reported as the mod's and leaves the rows built so far), after the rows
        // of mods that added theirs earlier. Pages go when the mod is reloaded or switched off. Throws
        // ArgumentNullException without a mod or build.
        public static void Add(WorksMod mod, Action<NewGamePage> build)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            if (build == null) throw new ArgumentNullException("build");
            NewGameOptions.Register(mod, null, build);
        }

        // A heading (in the font of the Rules tab's headings), on its own row.
        public void Heading(string text) { NewGameScreenHooks.Heading(screen, text); }

        // The screen's separator line (as between groups of its Custom tab's sliders).
        public void Separator() { NewGameScreenHooks.Separator(screen); }

        // A tick box (the game's, as in its Options), ticked at first when fallback is true; its value is 1 or 0.
        public void Toggle(string key, string label, bool fallback)
        {
            var box = Ui.TickBox(fallback);
            NewGameScreenHooks.Row(screen, label, box.Control);
            Bind(key, () => box.Checked ? 1 : 0, v => box.Checked = Convert.ToInt32(v) != 0);
        }

        // The screen's slider for a whole number from min to max, moving in step (5 x step with the large steps),
        // starting at fallback (kept inside the range); its value is shown as a number, or with "%" when percent is
        // true.
        public void Slider(string key, string label, int min, int max, int step, int fallback, bool percent = false)
        {
            Slider(key, label, min, max, step, fallback, percent, null);
        }

        // The screen's slider over names (as NewGameOptions.AddChoice): the value is the index, starting at fallback,
        // and the chosen name is shown beside it. Nothing is added when names is empty.
        public void Slider(string key, string label, string[] names, int fallback)
        {
            if (names == null || names.Length == 0) return;
            var copy = names.ToArray();
            Slider(key, label, 0, copy.Length - 1, 1, fallback, false, v => copy[Math.Max(0, Math.Min(copy.Length - 1, v))]);
        }

        void Slider(string key, string label, int min, int max, int step, int fallback, bool percent, Func<int, string> show)
        {
            step = Math.Max(1, step);
            var slider = NewGameScreenHooks.SliderRow(screen, mod.Id + "." + key, label, Math.Max(min, Math.Min(max, fallback)), min, max, step, percent, show);
            if (slider != null) Bind(key, () => slider.l(), v => slider.e(Convert.ToInt32(v)));
        }

        // A dropdown (styled as the game's), as SettingsPage.Choice: texts are what the player sees, values what is kept
        // (the same length; compared in any case). It starts at fallback (the first item when fallback isn't one of
        // values); the value of the text chosen goes into the new game, read with NewGameOptions.Get(mod, key, string
        // fallback). Nothing is added when texts is empty. Throws ArgumentException when values isn't one per text.
        public void Choice(string key, string label, string[] texts, string[] values, string fallback)
        {
            if (texts == null || texts.Length == 0) return;
            if (values == null || values.Length != texts.Length) throw new ArgumentException("a value for each text", "values");
            var vals = values.ToArray();
            int start = Array.FindIndex(vals, v => string.Equals(v, fallback, StringComparison.OrdinalIgnoreCase));
            var combo = NewGameScreenHooks.Dropdown(screen, label, texts, vals, Math.Max(0, start));
            if (combo == null) return;
            Bind(key, () => { var c = combo.l() as FixChoice; return c != null ? c.Value : vals[Math.Max(0, start)]; },
                v =>
                {
                    int i = Array.FindIndex(vals, x => string.Equals(x, Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase));
                    if (i >= 0) combo.b(new FixChoice(texts[i], vals[i]));
                });
        }

        // A row with the mod's own element where a control would be (label at the left): Ui.Custom, Ui.Label, a panel
        // of several... It puts nothing into the new game: what it does is up to the mod (e.g. keep a value and store it
        // in NewGameOptions.Applied with SaveData). Throws ArgumentNullException without a control.
        public void Row(string label, UiElement control)
        {
            if (control == null) throw new ArgumentNullException("control");
            NewGameScreenHooks.Row(screen, label, control.Control);
        }

        void Bind(string key, Func<object> read, Action<object> write)
        {
            lock (NewGameOptions.Entries) { NewGameOptions.Rows.RemoveAll(r => r.Mod == mod && r.Key == key); NewGameOptions.Rows.Add(new NewGameOptions.Shown { Mod = mod, Key = key, Read = read, Write = write }); }
        }
    }
}

namespace UnderRailWorks.Internal
{
    static class NewGameScreenHooks
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
        static FieldInfo F(string name) { return typeof(c9v).GetField(name, Any); }
        // The row builder's state: the tab control (b), the page rows go on (aj), the y of the next row (ai), the column
        // (ah), dropdowns to add last (ak), the first row's y (aa: a field that shares its name with a method).
        static readonly FieldInfo Tabs = F("b"), Page = F("aj"), Y = F("ai"), Column = F("ah"), Dropdowns = F("ak"), FirstY = F("aa");
        static readonly MethodInfo SliderMethod = typeof(c9v).GetMethods(Any).FirstOrDefault(m => m.Name == "a" && m.ReturnType == typeof(oz) && m.GetParameters().Length == 11);
        static readonly MethodInfo Hover = typeof(c9v).GetMethod("s", Any, null, new[] { typeof(object), typeof(b25) }, null);

        static readonly MethodInfo RowMethod = typeof(c9v).GetMethods(Any).FirstOrDefault(m => m.Name == "a" && m.GetParameters().Length == 8 && m.GetParameters()[2].ParameterType == typeof(euz));
        static readonly MethodInfo SeparatorMethod = typeof(c9v).GetMethod("b", Any, null, new[] { typeof(bool) }, null);
        static readonly MethodInfo DropdownsLast = typeof(c9v).GetMethod("d", Any, null, Type.EmptyTypes, null);
        static readonly MethodInfo RowFont = typeof(c9v).GetMethod("j", Any, null, Type.EmptyTypes, null), RowHeight = typeof(c9v).GetMethod("l", Any, null, Type.EmptyTypes, null);
        // The row builder's layout: the left margin (ac), the column pitch (ae), a row's label offset (z), the bottom
        // margin (ab), the gap after a row (ad).
        static readonly FieldInfo Left = F("ac"), ColumnWidth = F("ae"), LabelY = F("z"), Bottom = F("ab"), Gap = F("ad");
        static readonly MethodInfo NextColumn = typeof(c9v).GetMethod("c", Any, null, Type.EmptyTypes, null);
        static int I(FieldInfo f, c9v s) { return (int)f.GetValue(s); }

        // A row: label at the left (the slider rows' label width), control after it.
        internal static void Row(c9v screen, string label, euz control)
        {
            RowMethod.Invoke(screen, new object[] { null, label, control, null, false, false, 0, false });
        }
        internal static void Separator(c9v screen) { SeparatorMethod.Invoke(screen, new object[] { false }); }
        // The slider row (its Custom tab's): the value text beside it, shown with show (null: the number, "%" if percent).
        internal static oz SliderRow(c9v screen, string key, string label, int value, int min, int max, int step, bool percent, Func<int, string> show)
        {
            return (oz)SliderMethod.Invoke(screen, new object[] { key, label, value, min, max, step, step * 5, percent, null, show, true });
        }
        // A heading: a label in the Rules tab's heading font (Classic: its text font) at the next row's place, a row gap
        // below the row before.
        internal static void Heading(c9v screen, string text)
        {
            var theme = wj.a();
            var label = new d7w();
            var font = theme.c() ? egg.e : theme.hc;
            label.a(font);
            label.Color = adi.a;
            label.a(cab.a);
            label.Text = text;
            var face = dr3.a() == null ? null : dr3.a().GetResource<Microsoft.Xna.Framework.Graphics.SpriteFont>(font);
            int h = face == null ? (int)RowHeight.Invoke(screen, null) : face.LineSpacing;
            int w = I(ColumnWidth, screen) - I(Left, screen);
            label.Size = new esj(w, h);
            var page = (euz)Page.GetValue(screen);
            int y = (int)Y.GetValue(screen);
            if (y != (int)FirstY.GetValue(screen)) y += I(Gap, screen);     // a gap above it, except at a column's top
            if (y + h > UnderrailDropdownScroll.H(page.Size) - I(Bottom, screen)) { NextColumn.Invoke(screen, null); y = (int)Y.GetValue(screen); }
            UnderrailDropdownScroll.Move(label, I(Left, screen) + (int)Column.GetValue(screen) * I(ColumnWidth, screen), y + I(LabelY, screen));
            page.aox(label);
            Y.SetValue(screen, y + h + I(Gap, screen));
        }
        // A dropdown styled as the Options window's (t1.CreateComboBoxFromEnum: its size, the row font), added to the
        // page last (with the screen's own dropdowns) so its list opens over the rows below.
        internal static aw9 Dropdown(c9v screen, string label, string[] texts, string[] values, int current)
        {
            var items = texts.Select((t, i) => new FixChoice(t, values[i])).ToList();
            // As t1 makes one (size and font first), then the items: rows made before the font is set show no text.
            var combo = new aw9(Enum.GetValues(typeof(StyleOnly)), null, null);
            var theme = wj.a();
            combo.Size = new esj(theme.c() ? 265 : theme.hp, theme.c() ? 25 : theme.hs);     // t1's (m_i, l): lower, its rows show nothing
            combo.a((string)RowFont.Invoke(screen, null));
            combo.Gravity = axy.c;
            combo.a(items, null);
            combo.b(items[current]);
            Row(screen, label, combo);
            return combo;
        }

        // End of c9v's constructor: after its Rules and Custom tabs, a Mods tab with each mod's rows.
        static void Built(c9v __instance)
        {
            List<NewGameOptions.Entry> entries;
            lock (NewGameOptions.Entries) { entries = NewGameOptions.Entries.ToList(); NewGameOptions.Rows.Clear(); }
            if (entries.Count == 0) return;
            try
            {
                var tabs = Tabs.GetValue(__instance);
                var page = new cvh();
                page.Text = "Mods";
                if (Hover != null) { var h = (EventHandler<b25>)Delegate.CreateDelegate(typeof(EventHandler<b25>), __instance, Hover); page.j(h); page.g(h); }
                var pages = tabs.GetType().GetMethod("n", Type.EmptyTypes).Invoke(tabs, null) as System.Collections.IList;
                pages.Add(page);
                Column.SetValue(__instance, 0);
                Y.SetValue(__instance, FirstY.GetValue(__instance));
                Dropdowns.SetValue(__instance, new List<aw9>());
                Page.SetValue(__instance, page);
                foreach (var e in entries)
                {
                    var p = new NewGamePage(__instance, e.Mod);
                    var build = e.Build;
                    try { ModScope.As(e.Mod.Id, build, () => build(p)); }
                    catch (Exception ex) { ModErrors.Report(e.Mod.Id, "its new-game options", ex); }
                }
                DropdownsLast.Invoke(__instance, null);
                int rows; lock (NewGameOptions.Entries) rows = NewGameOptions.Rows.Count;
                Log.Write("new game: a Mods tab with " + rows + " option(s)");
            }
            catch (Exception ex) { Log.Warn("new game: the Mods tab failed: " + ex); }
        }

        // c9v.a(bool): Accept (it reads the difficulty and experience system and goes on to character creation).
        static void Accepted() { try { NewGameOptions.Accepted(); } catch (Exception ex) { Log.Warn("new game: " + ex.Message); } }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            harmony.Patch(typeof(c9v).GetMethod("a", Any, null, new[] { typeof(bool) }, null), postfix: new HarmonyLib.HarmonyMethod(typeof(NewGameScreenHooks).GetMethod("Accepted", BindingFlags.Static | BindingFlags.NonPublic)));
            harmony.Patch(typeof(c9v).GetConstructor(new[] { typeof(bool), typeof(bool) }), postfix: new HarmonyLib.HarmonyMethod(typeof(NewGameScreenHooks).GetMethod("Built", BindingFlags.Static | BindingFlags.NonPublic)));
        }
    }
}
