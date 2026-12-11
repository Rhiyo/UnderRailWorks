// UnderRailWorks: mods' buttons in the game's Escape menu (in a game: Resume, Save, Load, Export Character, Options,
// Quit). Two ways in:
//   EscapeMenu.AddModAction(this, "Co-op", OpenWindow, availableWhen: () => Hosting || Joined);
// is what a mod usually wants: something to do in the game being played. Works decides where mod actions go (today:
// rows between Options and Quit), so moving them later is a change in Works, not in every mod.
//   EscapeMenu.AddButton(this, "Quick save", QuickSave, EscapeMenu.GameButton.Save);
// puts a row at a place of the mod's choosing: right after one of the game's buttons. AddModAction is built on it.
// Call either once, in Load. The last argument says when the row shows (null: always in a game); it's asked each time
// the menu opens. Clicking one closes the menu and runs it.
// Where things go: Main menu -> Mods (which mods are on), Options -> Works (each mod's settings), Escape menu (what to
// do in the game being played).
// The game's side: the menu is cef; its rows are cef.a(slot, text) at a fixed pitch, slots 0-4 and 6 used, 5 free, the
// menu sized for 7 (cef.a(): always those six). With rows of ours, every row is laid out again from the top at the
// same pitch: the first added row fills the free slot's space, each further one grows the menu by a row.
// A row another mod put there itself (Harmony mods use the free slot too, e.g. VaultVox) stays after Options, before
// the mod actions.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // A mod's button in a menu: a row of the Escape menu (EscapeMenu.AddButton) or a button of the main menu's column
    // (MainMenu.AddButton). The same handle for both, so code moved between the two menus reads the same.
    public sealed class MenuButton
    {
        internal string Mod; internal Action Click; internal Func<bool> When; internal int Order;
        // The game button it follows (EscapeMenu.GameButton or MainMenu.GameButton, as a number); ByWorks: Works
        // places it (EscapeMenu.AddModAction, the MainMenu.AddButton without a place).
        internal int After; internal bool ByWorks;
        // Its text; a change shows the next time the menu is built (the Escape menu: each time it opens; the main
        // menu: each time the game shows it).
        public string Text { get; set; }
        // Its tooltip on the main menu (null: none of the mod's own; a "From <mod>" line is always added); read each
        // time the menu is built. The Escape menu's rows show no tooltip (none of the game's rows there has one).
        public string Tooltip { get; set; }
        internal MenuButton() { }
        // availableWhen (null: always), asked as its mod; one that throws is reported as the mod's error (what) and
        // counts as false.
        internal bool IsAvailable(string what)
        {
            if (When == null) return true;
            try { bool ok = false; ModScope.As(Mod, When, () => ok = When()); return ok; }
            catch (Exception ex) { ModErrors.Report(Mod, what, ex); return false; }
        }
    }

    // Mods' own buttons in the game's Escape menu: mod actions (AddModAction, placed by Works) and rows placed after
    // one of the game's buttons (AddButton).
    public static class EscapeMenu
    {
        // The game's own buttons in the Escape menu, top to bottom: where EscapeMenu.AddButton puts a row after.
        public enum GameButton
        {
            // Resume: the first row.
            Resume = 0,
            // Save.
            Save = 1,
            // Load.
            Load = 2,
            // Export Character.
            ExportCharacter = 3,
            // Options.
            Options = 4,
            // Quit: the last of the game's rows (rows after it are the menu's last).
            Quit = 5,
        }

        // A mod's action in the Escape menu (EscapeMenu.AddModAction): its text. Where it shows is Works' choice
        // (today a row between Options and Quit).
        public sealed class ModAction
        {
            internal MenuButton Row;
            // The action's text; a change shows the next time the menu opens.
            public string Text { get { return Row.Text; } set { Row.Text = value; } }
            // Kept, but not shown: the Escape menu's rows have no tooltip (none of the game's rows there has one).
            public string Tooltip { get { return Row.Tooltip; } set { Row.Tooltip = value; } }
            internal ModAction() { }
        }
        static readonly List<MenuButton> rows = new List<MenuButton>();

        // A row for the mod right after the game's button `after` (GameButton.Quit: at the bottom), shown while
        // availableWhen says so (null: always in a game; asked each time the menu opens). Rows after the same button
        // are in the mods' load order, then the order added. Clicking it closes the menu and runs onClick. Adding the
        // same text again replaces it. tooltip is kept (MenuButton.Tooltip) but not shown: the Escape menu's rows have
        // none, like the game's own. For something to do in the game, use EscapeMenu.AddModAction instead: Works
        // places those. Returns the row, to change its text later. Throws ArgumentNullException without a mod.
        public static MenuButton AddButton(WorksMod mod, string text, Action onClick, GameButton after, string tooltip = null, Func<bool> availableWhen = null)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            return Add(mod.Id, text, onClick, after, false, tooltip, availableWhen);
        }

        // Something the mod offers to do in the game being played, shown in the Escape menu while availableWhen says
        // so (null: always in a game; asked each time the menu opens). Works places mod actions: today a row each
        // between Options and Quit, after rows other mods placed after Options, in the mods' load order. Clicking it
        // closes the menu and runs onClick. Adding the same text again replaces it. tooltip is kept (ModAction.Tooltip)
        // but not shown: the Escape menu's rows have none, like the game's own. Returns it, to change its text later.
        // Throws ArgumentNullException without a mod. To choose the place, see EscapeMenu.AddButton.
        public static ModAction AddModAction(WorksMod mod, string text, Action onClick, string tooltip = null, Func<bool> availableWhen = null)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            return new ModAction { Row = Add(mod.Id, text, onClick, GameButton.Options, true, tooltip, availableWhen) };
        }

        static MenuButton Add(string mod, string text, Action onClick, GameButton after, bool isAction, string tooltip, Func<bool> when)
        {
            var b = new MenuButton { Mod = mod, Text = text, Tooltip = tooltip, Click = onClick, When = when, After = (int)after, ByWorks = isAction };
            lock (rows) { rows.RemoveAll(x => x.Mod == mod && x.Text == text && x.ByWorks == isAction); b.Order = rows.Count; rows.Add(b); }
            return b;
        }
        internal static void Forget(string mod) { lock (rows) rows.RemoveAll(x => x.Mod == mod); }

        // The rows that apply now, in load order (then the order added).
        internal static List<MenuButton> Available()
        {
            List<MenuButton> all;
            lock (rows) all = rows.ToList();
            return all.Where(a => a.IsAvailable(a.ByWorks ? "its Escape menu action's condition" : "its Escape menu button's condition")).OrderBy(a => { var m = ModLoader.Find(a.Mod); return m == null ? 0 : m.LoadIndex; }).ThenBy(a => a.Order).ToList();
        }
    }
}

namespace UnderRailWorks.Internal
{
    static class EscapeMenuHooks
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly MethodInfo Row = typeof(cef).GetMethod("a", Any, null, new[] { typeof(int), typeof(string) }, null);
        const int FreeSlot = 5;

        static readonly PropertyInfo Location = typeof(euz).GetProperty("Location");
        static readonly FieldInfo TileField = typeof(wj).GetField("g", BindingFlags.Instance | BindingFlags.Public);     // wj.g: the menu background's tile height
        static Point At(euz c) { return (Point)Location.GetValue(c, null); }
        static void Put(euz c, Point p) { Location.SetValue(c, p, null); }

        // One open menu: the game's own rows (as cef.a() built them, top to bottom), Works' mod rows (each with the row
        // it was added with), and where the first row, the menu and its size were before anything moved.
        sealed class Layout { public List<euz> Game; public List<KeyValuePair<euz, MenuButton>> Ours = new List<KeyValuePair<euz, MenuButton>>(); public Point TopAt, MenuAt; public esj Size; public int Pitch; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<cef, Layout> layouts = new System.Runtime.CompilerServices.ConditionalWeakTable<cef, Layout>();
        // After the menu built its rows: the mods' rows that apply, each made in the free slot, then all laid out.
        static void Built(cef __instance)
        {
            try
            {
                if (Row == null) return;
                var menu = __instance;
                layouts.Remove(menu);
                var rows = menu.Controls.Cast<euz>().OfType<zt>().Cast<euz>().OrderBy(r => At(r).Y).ToList();     // the game's six
                if (rows.Count != 6) { Log.Write("escape menu: " + rows.Count + " rows, not the game's six: no mod buttons"); return; }
                var l = new Layout { Game = rows, TopAt = At(rows[0]), MenuAt = At(menu), Size = menu.Size, Pitch = At(rows[1]).Y - At(rows[0]).Y };
                layouts.Add(menu, l);
                foreach (var action in EscapeMenu.Available())
                {
                    var a = action;
                    var row = (zt)Row.Invoke(menu, new object[] { FreeSlot, a.Text });
                    row.c(new EventHandler<b25>((sender, e) =>
                    {
                        try { menu.z(); } catch (Exception ex) { Log.Warn("escape menu: closing: " + ex.Message); }
                        try { ModScope.As(a.Mod, a.Click, a.Click); } catch (Exception ex) { ModErrors.Report(a.Mod, a.ByWorks ? "its Escape menu action" : "its Escape menu button", ex); }
                    }));
                    l.Ours.Add(new KeyValuePair<euz, MenuButton>(row, a));
                }
                Arrange(menu);
            }
            catch (Exception ex) { Log.Warn("escape menu: " + ex.Message); }
        }

        // After the menu's constructor, last of everyone's patches: rows other code added (a Harmony mod that puts its
        // button in the free slot, as the game's spare row invites) stay after Options, before the mod actions.
        static void Constructed(cef __instance) { try { Arrange(__instance); } catch (Exception ex) { Log.Warn("escape menu: " + ex.Message); } }

        // Every row from the top at the game's pitch: each game button, then the mods' rows added after it (after
        // Options: those, then rows other code added, then the mod actions). The menu grows by a row for each row past
        // the game's seven slots and stays centred. Nothing moves while there are no extra rows.
        static void Arrange(cef menu)
        {
            Layout l;
            if (!layouts.TryGetValue(menu, out l)) return;
            var ours = l.Ours.Select(p => p.Key).ToList();
            var others = menu.Controls.Cast<euz>().OfType<zt>().Cast<euz>().Where(r => !l.Game.Contains(r) && !ours.Contains(r)).OrderBy(r => At(r).Y).ToList();
            int extra = others.Count + ours.Count;
            if (extra == 0) return;
            var order = new List<euz>();
            for (int g = 0; g < l.Game.Count; g++)
            {
                var after = (EscapeMenu.GameButton)g;
                order.Add(l.Game[g]);
                order.AddRange(l.Ours.Where(p => p.Value.After == (int)after && !p.Value.ByWorks).Select(p => p.Key));
                if (after == EscapeMenu.GameButton.Options)
                {
                    order.AddRange(others);
                    order.AddRange(l.Ours.Where(p => p.Value.ByWorks).Select(p => p.Key));
                }
            }
            for (int i = 0; i < order.Count; i++) Put(order[i], new Point(At(order[i]).X, l.TopAt.Y + i * l.Pitch));
            int was = UnderrailDropdownScroll.H(l.Size), h = was + Math.Max(0, order.Count - 7) * l.Pitch;
            if (h != was)
            {
                // As the game sizes it (cef.a: wj.a(ref height)): a whole number of the background's tiles (Classic:
                // even), or the background shows a seam.
                var ui = wj.a();
                var tile = TileField == null ? 0 : (int)TileField.GetValue(ui);
                if (ui.c()) h += h % 2; else if (tile > 0) h += (tile - h % tile) % tile;
            }
            menu.Size = new esj(UnderrailDropdownScroll.W(l.Size), h);
            Put(menu, new Point(l.MenuAt.X, l.MenuAt.Y - (h - was) / 2));     // stays centred where the game put it
            if (others.Count > 0) Log.Write("escape menu: " + others.Count + " row(s) another mod added kept after Options");
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var build = typeof(cef).GetMethod("a", Any, null, Type.EmptyTypes, null);
            if (build == null || Row == null) { Log.Write("escape menu: its rows weren't found: no mod buttons"); return; }
            harmony.Patch(build, postfix: new HarmonyLib.HarmonyMethod(typeof(EscapeMenuHooks).GetMethod("Built", BindingFlags.Static | BindingFlags.NonPublic)));
            var last = new HarmonyLib.HarmonyMethod(typeof(EscapeMenuHooks).GetMethod("Constructed", BindingFlags.Static | BindingFlags.NonPublic)) { priority = HarmonyLib.Priority.Last };
            foreach (var ctor in typeof(cef).GetConstructors(Any)) harmony.Patch(ctor, postfix: last);
        }
    }
}
