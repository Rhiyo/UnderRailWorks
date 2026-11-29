// UnderRailWorks: mods' buttons in the game's Escape menu (in a game: Resume, Save, Load, Export Character, Options,
// Quit). Each mod action is a row of its own between Options and Quit, shown only while it applies:
//   EscapeMenu.AddModAction(this, "Co-op", OpenWindow, "Players, Give, Leave", () => Hosting || Joined);
// Call it once, in Load. The last argument says when the button shows (null: always in a game); it's asked each time
// the menu opens. Buttons are in the mods' load order; clicking one closes the menu and runs it.
// Where things go: Main menu -> Mods (which mods are on), Options -> Works (each mod's settings), Escape menu (what to
// do in the game being played).
// The game's side: the menu is cef; its rows are cef.a(slot, text) at a fixed pitch, slots 0-4 and 6 used, 5 free, the
// menu sized for 7. The first button takes slot 5; each further one moves Quit down a row and the menu grows by one.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Mods' own buttons in the game's Escape menu, between Options and Quit.
    public static class EscapeMenu
    {
        // A mod's button in the Escape menu (EscapeMenu.AddModAction): its text and tooltip.
        public sealed class ModAction
        {
            internal string Mod; internal Action Click; internal Func<bool> When; internal int Order;
            public string Text { get; set; }
            public string Tooltip { get; set; }
            internal ModAction() { }
        }
        static readonly List<ModAction> actions = new List<ModAction>();

        public static ModAction AddModAction(WorksMod mod, string text, Action onClick, string tooltip = null, Func<bool> availableWhen = null)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            var a = new ModAction { Mod = mod.Id, Text = text, Tooltip = tooltip, Click = onClick, When = availableWhen };
            lock (actions) { actions.RemoveAll(x => x.Mod == mod.Id && x.Text == text); a.Order = actions.Count; actions.Add(a); }
            return a;
        }
        internal static void Forget(string mod) { lock (actions) actions.RemoveAll(x => x.Mod == mod); }

        // The actions that apply now, in load order.
        internal static List<ModAction> Available()
        {
            List<ModAction> all;
            lock (actions) all = actions.ToList();
            return all.Where(a =>
            {
                if (a.When == null) return true;
                try { bool ok = false; ModScope.As(a.Mod, a.When, () => ok = a.When()); return ok; }
                catch (Exception ex) { ModErrors.Report(a.Mod, "its Escape menu action's condition", ex); return false; }
            }).OrderBy(a => { var m = ModLoader.Find(a.Mod); return m == null ? 0 : m.LoadIndex; }).ThenBy(a => a.Order).ToList();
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

        // After the menu built its rows: the mods' buttons that apply, from the free slot on.
        static void Built(cef __instance)
        {
            try
            {
                if (Row == null) return;
                var list = EscapeMenu.Available();
                if (list.Count == 0) return;
                var menu = __instance;
                var rows = menu.Controls.Cast<euz>().OfType<zt>().OrderBy(r => At(r).Y).ToList();     // the game's six
                if (rows.Count < 2) return;
                int pitch = At(rows[1]).Y - At(rows[0]).Y;
                var quit = rows.Last();
                int extra = list.Count - 1;
                if (extra > 0)
                {
                    Put(quit, new Point(At(quit).X, At(quit).Y + extra * pitch));
                    var size = menu.Size;
                    int was = UnderrailDropdownScroll.H(size), h = was + extra * pitch;
                    // As the game sizes it (cef.a: wj.a(ref height)): a whole number of the background's tiles (Classic:
                    // even), or the background shows a seam.
                    var ui = wj.a();
                    var tile = TileField == null ? 0 : (int)TileField.GetValue(ui);
                    if (ui.c()) h += h % 2; else if (tile > 0) h += (tile - h % tile) % tile;
                    menu.Size = new esj(UnderrailDropdownScroll.W(size), h);
                    var at = At(menu);
                    Put(menu, new Point(at.X, at.Y - (h - was) / 2));     // stays centred where the game put it
                }
                for (int i = 0; i < list.Count; i++)
                {
                    var action = list[i];
                    var row = (zt)Row.Invoke(menu, new object[] { FreeSlot + i, action.Text });
                    row.c(new EventHandler<b25>((s, e) =>
                    {
                        try { menu.z(); } catch (Exception ex) { Log.Write("escape menu: closing: " + ex.Message); }
                        try { ModScope.As(action.Mod, action.Click, action.Click); } catch (Exception ex) { ModErrors.Report(action.Mod, "its Escape menu action", ex); }
                    }));
                    var mod = ModLoader.Find(action.Mod);
                    Ui.Tooltip(UiElement.Of(row), (string.IsNullOrEmpty(action.Tooltip) ? "" : action.Tooltip + "\n") + "From " + (mod == null ? action.Mod : mod.Name));
                }
            }
            catch (Exception ex) { Log.Write("escape menu: " + ex.Message); }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var build = typeof(cef).GetMethod("a", Any, null, Type.EmptyTypes, null);
            if (build == null || Row == null) { Log.Write("escape menu: its rows weren't found: no mod buttons"); return; }
            harmony.Patch(build, postfix: new HarmonyLib.HarmonyMethod(typeof(EscapeMenuHooks).GetMethod("Built", BindingFlags.Static | BindingFlags.NonPublic)));
        }
    }
}
