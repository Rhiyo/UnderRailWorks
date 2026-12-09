// UnderRailWorks: buttons mods add to the main menu's column (New Game, Resume, Load Game, Options, Credits, Exit),
// in the game's own button style. Two ways in:
//   MainMenu.AddButton(this, "Join a game", () => ...);
// is what a mod usually wants: Works places it (today: above Exit, in the order mods add them), so moving mods' buttons
// later is a change in Works, not in every mod.
//   MainMenu.AddButton(this, "Quick load", QuickLoad, MainMenu.GameButton.LoadGame, "Loads the last save", () => HasSave());
// puts it right after one of the game's buttons, at a place of the mod's choosing, with a tooltip and a condition, as
// EscapeMenu.AddButton takes them (both return a MenuButton). The first is built on the second.
// Call either from Load: the game builds the main menu anew each time it shows it, and the buttons are added each time.
// A page: one button on the main menu that opens a column of its own in the same place and style, with Back at the
// bottom (Escape too), for a mod with several entries (Co-op: Host New Game, Host Saved Game, Join a Game):
//   var page = MainMenu.AddPage(this, "Co-op");
//   page.AddButton("Host New Game", HostNew);  page.Opened.Add(this, e => ...);  page.Closed.Add(this, e => ...);
// The game's side: a8k.c() builds the column (an ec9 panel) with one zt per entry, 1.5 button heights apart (55 px in
// the Classic interface), the panel's bottom fixed above the screen's; a8k.a(zt) styles a button for the menu theme.
// All six are always built (Resume is greyed while there is no last save: a8k's constructor, cnk.arj() == null).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    public static partial class MainMenu
    {
        // The game's own buttons in the main menu's column, top to bottom: where MainMenu.AddButton puts a button after.
        // All six are always there (Resume greyed while there is no save to resume).
        public enum GameButton
        {
            // New Game: the first button.
            NewGame = 0,
            // Resume Last Saved (greyed while there is none).
            Resume = 1,
            // Load Game.
            LoadGame = 2,
            // Options.
            Options = 3,
            // Credits: the one before Exit (MainMenu.AddButton without a place puts buttons after it).
            Credits = 4,
            // Exit: the last of the game's buttons (buttons after it are the column's last).
            Exit = 5,
        }

        // The mods' buttons: MenuButton.After is the game's button it follows; ByWorks: Works chose the place (the
        // intent-level AddButton: today after Credits, after the placed ones there), else the mod.
        static readonly List<MenuButton> entries = new List<MenuButton>();

        // A button in the main menu's column, placed by Works: today above Exit (after Credits, after buttons mods put
        // after Credits themselves), in the order mods add them, after Works' own Mods button. Once per mod and text:
        // adding it again replaces it. It shows from the next main menu the game builds (call it from Load). To choose
        // the place, see the AddButton that takes a MainMenu.GameButton; this one is built on it.
        public static void AddButton(WorksMod mod, string text, Action onClick)
        {
            Add(mod, text, onClick, GameButton.Credits, true, null, null);
        }

        // A button in the main menu's column right after the game's button `after` (GameButton.Exit: at the bottom),
        // in the game's button style, shown while availableWhen says so (null: always; asked as the mod each time the
        // game builds the main menu, as EscapeMenu.AddButton asks it each time that menu opens; one that throws is
        // reported and counts as false). tooltip: shown on hover, with a "From <mod>" line (always added). Buttons after
        // the same game button are in the order added. Once per mod and text: adding it again replaces it (moves it,
        // when after differs). It shows from the next main menu the game builds (call it from Load). The column grows
        // upwards by a button for each (closer together on a screen too small for that). Returns the button, to change
        // its text or tooltip later. For a button Works places, use the AddButton without a place. Throws
        // ArgumentNullException without a mod.
        public static MenuButton AddButton(WorksMod mod, string text, Action onClick, GameButton after, string tooltip = null, Func<bool> availableWhen = null)
        {
            return Add(mod, text, onClick, after, false, tooltip, availableWhen);
        }

        static MenuButton Add(WorksMod mod, string text, Action onClick, GameButton after, bool byWorks, string tooltip, Func<bool> when)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            var b = new MenuButton { Mod = mod.Id, Text = text, Tooltip = tooltip, Click = onClick, When = when, After = (int)after, ByWorks = byWorks };
            // Once per mod and text (a mod adding it from MainMenu.Created would otherwise get one more each visit).
            lock (entries) { entries.RemoveAll(e => e.Mod == mod.Id && e.Text == text && e.ByWorks == byWorks); b.Order = entries.Count; entries.Add(b); }
            return b;
        }

        // A page of buttons opened from the main menu (see the top of this file). Adding it again returns the same page.
        public static MainMenuPage AddPage(WorksMod mod, string text)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            MainMenuPage page;
            lock (pages)
            {
                page = pages.FirstOrDefault(x => x.Mod == mod.Id && x.Text == text);
                if (page == null) pages.Add(page = new MainMenuPage(mod.Id, text));
            }
            AddButton(mod, text, () => page.Open());
            return page;
        }
        static readonly List<MainMenuPage> pages = new List<MainMenuPage>();
        // The main menu is the screen showing (not a game, not a load or character creation in between).
        public static bool IsShowing { get { return UiPopups.Screen() is a8k; } }
        // The page showing now (null: the main menu's own column).
        public static MainMenuPage OpenPage { get { return MainMenuPage.Current; } }

        internal static void Forget(string mod) { lock (entries) entries.RemoveAll(e => e.Mod == mod); lock (pages) pages.RemoveAll(p => p.Mod == mod); if (MainMenuPage.Current != null && MainMenuPage.Current.Mod == mod) MainMenuPage.Current.Close(); }
        internal static bool HasButtons(string mod) { lock (entries) return entries.Any(e => string.Equals(e.Mod, mod, StringComparison.OrdinalIgnoreCase)); }

        // The main menu built anew (as the game does when it returns to it: a new a8k with the same controller), e.g.
        // after mods that change it were switched on or off: its buttons, its background and what mods add to it.
        static readonly FieldInfo Controller = typeof(a8k).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).FirstOrDefault(f => f.FieldType == typeof(azl));
        internal static bool Rebuild()
        {
            var menu = UiPopups.Screen() as a8k;
            var controller = menu == null || Controller == null ? null : Controller.GetValue(menu) as azl;
            if (controller == null) return false;
            AssetStore.Apply();
            bjn.b().aav(new a8k(controller));
            Log.Write("main menu: built again (mods that change it were switched)");
            return true;
        }

        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
        static readonly MethodInfo Style = typeof(a8k).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(zt) }, null);
        static readonly FieldInfo[] Colours = new[] { "b", "c", "h" }.Select(n => typeof(zt).GetField(n, Fields)).Where(f => f != null).ToArray();
        static readonly PropertyInfo Alignment = typeof(zt).GetProperty("VerticalAlignment");

        // After a8k.c(): the mods' buttons go where Exit was, Exit below them, the panel grows upwards.
        // The main menu's button column (the panel holding New Game ... Exit), shown or hidden (the Mods screen hides it
        // while it's open, as the game's own screens replace the menu).
        internal static void ShowButtons(bool visible)
        {
            var menu = UiPopups.Screen() as a8k;
            if (menu == null) return;
            var button = typeof(a8k).GetFields(Fields).Where(f => f.FieldType == typeof(zt)).Select(f => f.GetValue(menu) as zt).FirstOrDefault(b => b != null);
            var panel = button == null ? null : button.Parent;
            if (panel != null) panel.Visible = visible;
        }

        // A button in the menu's style (as Exit: its colours, size, alignment, sound), running click as mod.
        internal static zt MakeButton(a8k menu, zt like, string text, string mod, Action click)
        {
            var b = new zt();
            if (Style != null) Style.Invoke(menu, new object[] { b });
            foreach (var f in Colours) f.SetValue(b, f.GetValue(like));
            b.HorizontalAlignment = like.HorizontalAlignment;
            if (Alignment != null) Alignment.SetValue(b, Alignment.GetValue(like, null), null);
            b.Text = text;
            b.Size = like.Size;
            e4z.j(b);
            b.c(new EventHandler<b25>((s, a) => { try { ModScope.As(mod, click, click); } catch (Exception ex) { ModErrors.Report(mod, "a main menu button", ex); } }));
            return b;
        }

        // The menu's column: its panel and its buttons, top to bottom.
        internal static bool Column(a8k menu, out euz panel, out List<zt> buttons)
        {
            panel = null; buttons = null;
            var mine = typeof(a8k).GetFields(Fields).Where(f => f.FieldType == typeof(zt)).Select(f => f.GetValue(menu) as zt).FirstOrDefault(b => b != null);
            if (mine == null || mine.Parent == null) return false;
            panel = mine.Parent;
            buttons = panel.Controls.Cast<euz>().OfType<zt>().OrderBy(b => UnderrailDropdownScroll.Y(UnderrailDropdownScroll.LocationOf(b))).ToList();
            return buttons.Count > 0;
        }

        // The game's version line at the main menu's bottom left ("Version: 1.3.1.2", a8k's constructor) also names Works'
        // version ("Version: 1.3.1.2 / UnderRailWorks 0.0.2-dev.14+g638ab07 (dev build)"): which build a screenshot shows.
        internal static void ShowVersion(a8k menu)
        {
            string game = dm9.d == null ? null : dm9.d.ToString();
            if (game == null) return;
            var label = Labels(menu).FirstOrDefault(l => l.Text != null && l.Text.EndsWith(": " + game, StringComparison.Ordinal));
            if (label == null) { Log.Write("main menu: the game's version line wasn't found; Works' version not added"); return; }
            label.Text = label.Text + " / UnderRailWorks " + FixVersion.Shown;
        }
        static IEnumerable<avo> Labels(euz control)
        {
            foreach (euz child in control.Controls)
            {
                var label = child as avo;
                if (label != null) yield return label;
                foreach (var inner in Labels(child)) yield return inner;
            }
        }

        internal static void Built(a8k menu)
        {
            // A new menu shows its own column: a page open on the old one closes (its Closed runs; nothing to restore).
            var open = MainMenuPage.Current;
            if (open != null) { open.menu = null; open.Close(); }
            Session.StartAs = null; Session.CreationOnly = false;     // back on the menu: a New Game left before creation
            List<MenuButton> all;
            lock (entries) all = entries.ToList();
            var hidden = all.Where(e => !e.IsAvailable("its main menu button's condition")).ToList();
            if (hidden.Count > 0) { all = all.Except(hidden).ToList(); Log.Write("main menu: not shown (availableWhen false): " + string.Join(", ", hidden.Select(e => e.Mod + "/" + e.Text).ToArray())); }
            // Works' own first among the buttons it places: the Mods screen (switching mods on and off, their order,
            // profiles). Buttons mods placed after a game button come before Works' ones after the same button.
            // ("Mods" in red when mods failed to load or something in Mods isn't a mod: ModProblems.)
            var works = new MenuButton { Mod = "UnderRailWorks", Text = ModProblems.ButtonText(), Click = ModManager.Open, After = (int)GameButton.Credits, ByWorks = true };
            var list = all.Where(e => !e.ByWorks).Concat(new[] { works }).Concat(all.Where(e => e.ByWorks)).ToList();
            try
            {
                var buttons = typeof(a8k).GetFields(Fields).Where(f => f.FieldType == typeof(zt)).Select(f => (zt)f.GetValue(menu)).Where(b => b != null)
                    .OrderBy(b => UnderrailDropdownScroll.Y(UnderrailDropdownScroll.LocationOf(b))).ToList();
                if (buttons.Count < 2) { Log.Write("main menu: its buttons weren't found; mods' buttons not added"); return; }
                if (buttons.Count != 6) Log.Write("main menu: " + buttons.Count + " buttons, not the game's six: mods' buttons placed by position");
                var panel = buttons[0].Parent;
                if (panel == null) return;
                var ys = buttons.Select(b => UnderrailDropdownScroll.Y(UnderrailDropdownScroll.LocationOf(b))).ToList();
                int pitch = ys[ys.Count - 1] - ys[ys.Count - 2], step = pitch;
                // The panel grows upwards: never past the top of the screen (many mods at 1280x720): closer rows instead,
                // but never closer than a button's height.
                int room = UnderrailDropdownScroll.Y(UnderrailDropdownScroll.LocationOf(panel));
                if (list.Count * step > room) step = Math.Max(UnderrailDropdownScroll.H(buttons[0].Size) + 1, room / Math.Max(1, list.Count));
                // Top to bottom: each game button moved down by the buttons put before it; the first after it one game
                // pitch below it, each further one step below the one before, the next game button step below the last.
                int offset = 0;
                for (int g = 0; g < buttons.Count; g++)
                {
                    UnderrailDropdownScroll.Move(buttons[g], 0, ys[g] + offset);
                    var after = list.Where(e => Math.Min(e.After, buttons.Count - 1) == g).ToList();
                    int y = ys[g] + offset + pitch;
                    foreach (var e in after)
                    {
                        var b = MakeButton(menu, buttons[buttons.Count - 1], e.Text, e.Mod, e.Click);
                        panel.aox(b);
                        if (e == works) { ModProblems.Button = b; ModProblems.Changed(); }     // (red with problems)
                        else
                        {
                            var m = ModLoader.Find(e.Mod);
                            Ui.Tooltip(UiElement.Of(b), (string.IsNullOrEmpty(e.Tooltip) ? "" : e.Tooltip + "\n") + "From " + (m == null ? e.Mod : m.Name));
                        }
                        UnderrailDropdownScroll.Move(b, 0, y);
                        y += step;
                    }
                    offset += after.Count * step;
                }
                int grow = offset;
                var at = UnderrailDropdownScroll.LocationOf(panel);
                panel.Size = new esj(UnderrailDropdownScroll.W(panel.Size), UnderrailDropdownScroll.H(panel.Size) + grow);
                UnderrailDropdownScroll.Move(panel, UnderrailDropdownScroll.X(at), Math.Max(0, UnderrailDropdownScroll.Y(at) - grow));
            }
            catch (Exception ex) { Log.Warn("main menu: mods' buttons: " + ex); }
        }
    }

    // Arguments of MainMenuPage.Opened and Closed: the page that opened or closed.
    public sealed class MenuPageChange
    {
        internal MenuPageChange() { }
        // The page.
        public MainMenuPage Page { get; internal set; }
    }

    // A page of main menu buttons (MainMenu.AddPage): shown in the menu's column in place of its buttons, top-aligned,
    // with Back last; the column's panel shrinks to fit (its bottom stays) and grows back when the page closes.
    public sealed class MainMenuPage
    {
        sealed class Entry { public string Text; public Action Click; }
        internal readonly string Mod;
        // The text of its button on the main menu.
        public string Text { get; private set; }
        readonly List<Entry> entries = new List<Entry>();
        internal static MainMenuPage Current;
        // While open: the column as it was, to put back.
        internal a8k menu; euz panel; List<zt> hidden; List<zt> shown; esj panelSize; object panelAt;

        internal MainMenuPage(string mod, string text) { Mod = mod; Text = text; }
        // A button on the page, in the order added (again with the same text: replaced).
        public void AddButton(string text, Action onClick)
        {
            lock (entries) { entries.RemoveAll(e => e.Text == text); entries.Add(new Entry { Text = text, Click = onClick }); }
        }
        // It is showing now, on the main menu that is showing.
        public bool IsOpen { get { return Current == this && menu != null && UiPopups.Screen() == menu; } }
        // After it opened (MenuPageChange.Page: this page). The hook belongs to the page's mod: it goes, with every
        // handler, when that mod is reloaded.
        public Hook<Action<MenuPageChange>> Opened { get { return opened ?? (opened = new Hook<Action<MenuPageChange>>("MainMenuPage.Opened (" + Text + ")", Mod, true)); } }
        // After it closed (Back, Escape, Close, or the menu going away; MenuPageChange.Page: this page). Belongs to the
        // page's mod, as Opened.
        public Hook<Action<MenuPageChange>> Closed { get { return closed ?? (closed = new Hook<Action<MenuPageChange>>("MainMenuPage.Closed (" + Text + ")", Mod, true)); } }
        Hook<Action<MenuPageChange>> opened, closed;

        // Shows the page in the menu's column (closing another page first), as its button does. Nothing when the main
        // menu isn't showing, or it is open already.
        public void Open()
        {
            var m = UiPopups.Screen() as a8k;
            if (m == null) return;
            if (Current != null && Current != this) Current.Close();
            if (Current == this) return;
            euz p; List<zt> column;
            if (!MainMenu.Column(m, out p, out column)) { Log.Write("main menu: the menu's buttons weren't found; page " + Text + " not opened"); return; }
            List<Entry> list; lock (entries) list = entries.ToList();
            menu = m; panel = p; panelSize = p.Size; panelAt = UnderrailDropdownScroll.LocationOf(p);
            hidden = column.Where(b => b.Visible).ToList();
            var ys = column.Select(b => UnderrailDropdownScroll.Y(UnderrailDropdownScroll.LocationOf(b))).ToList();
            int step = ys.Count > 1 ? ys[1] - ys[0] : UnderrailDropdownScroll.H(column[0].Size) * 3 / 2;
            var like = column[column.Count - 1];
            foreach (var b in hidden) b.Visible = false;
            shown = new List<zt>();
            int y = ys[0], i = 0;
            foreach (var e in list.Concat(new[] { new Entry { Text = "Back", Click = Close } }))
            {
                var click = e.Click; var isBack = i == list.Count;
                var b = MainMenu.MakeButton(m, like, e.Text, isBack ? "UnderRailWorks" : Mod, click);
                p.aox(b); UnderrailDropdownScroll.Move(b, UnderrailDropdownScroll.X(UnderrailDropdownScroll.LocationOf(like)), y);
                shown.Add(b);
                y += step; i++;
            }
            // Shrink the panel to the page (bottom fixed): what's left below the last button stays as it was.
            int lastY = ys[ys.Count - 1], pageLast = y - step, cut = Math.Max(0, lastY - pageLast);
            if (cut > 0)
            {
                p.Size = new esj(UnderrailDropdownScroll.W(panelSize), UnderrailDropdownScroll.H(panelSize) - cut);
                UnderrailDropdownScroll.Move(p, UnderrailDropdownScroll.X(panelAt), UnderrailDropdownScroll.Y(panelAt) + cut);
            }
            Current = this;
            Log.Write("main menu: page " + Text + " (" + Mod + ")");
            if (opened != null && opened.Any) { var e = new MenuPageChange { Page = this }; opened.Run(h => h(e)); }
        }

        // Back to the menu's own column, as Back does; raises Closed. Nothing if it isn't the page open.
        public void Close()
        {
            if (Current != this) return;
            Current = null;
            try
            {
                if (menu != null && panel != null)
                {
                    foreach (var b in shown ?? new List<zt>()) UnderrailDropdownScroll.Remove(panel, b);
                    foreach (var b in hidden ?? new List<zt>()) b.Visible = true;
                    panel.Size = panelSize;
                    UnderrailDropdownScroll.Move(panel, UnderrailDropdownScroll.X(panelAt), UnderrailDropdownScroll.Y(panelAt));
                }
            }
            catch (Exception ex) { Log.Warn("main menu: closing page " + Text + ": " + ex.Message); }
            menu = null; panel = null; hidden = null; shown = null;
            if (closed != null && closed.Any) { var e = new MenuPageChange { Page = this }; closed.Run(h => h(e)); }
        }

        // Every frame: the menu went away (a game started, the menu was built anew): the page with it.
        internal static void Tick()
        {
            var c = Current;
            if (c != null && UiPopups.Screen() != c.menu) { c.menu = null; c.Close(); }
        }
    }
}
