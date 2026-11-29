// UnderRailWorks: mods' buttons in the game's Escape menu (in a game: Resume, Save, Load, Export Character, Options,
// Quit). Each mod action is a row of its own between Options and Quit, shown only while it applies:
//   EscapeMenu.AddModAction(this, "Co-op", OpenWindow, "Players, Give, Leave", () => Hosting || Joined);
// Call it once, in Load. The last argument says when the button shows (null: always in a game); it's asked each time
// the menu opens. Buttons are in the mods' load order; clicking one closes the menu and runs it.
// Where things go: Main menu -> Mods (which mods are on), Options -> Works (each mod's settings), Escape menu (what to
// do in the game being played).
// The game's side: the menu is cef; its rows are cef.a(slot, text) at a fixed pitch, slots 0-4 and 6 used, 5 free, the
// menu sized for 7. The first button takes slot 5; each further one moves Quit down a row and the menu grows by one.
// A row another mod put there itself (Harmony mods use the free slot too, e.g. VaultVox) stays first, ours after it.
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
            // The button's text; a change shows the next time the menu opens.
            public string Text { get; set; }
            // Its tooltip (null: none of the mod's own; "From <mod>" is always added); read each time the menu opens.
            public string Tooltip { get; set; }
            internal ModAction() { }
        }
        static readonly List<ModAction> actions = new List<ModAction>();

        // A button for the mod between Options and Quit, shown while availableWhen says so (null: always in a game;
        // asked each time the menu opens). Clicking it closes the menu and runs onClick. Adding the same text again
        // replaces it. Returns it, to change its text or tooltip later. Throws ArgumentNullException without a mod.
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

        // One open menu: the game's own rows (as cef.a() built them), Works' mod rows, and where Quit, the menu and its
        // size were before anything moved.
        sealed class Layout { public List<euz> Game; public List<euz> Ours = new List<euz>(); public Point QuitAt, MenuAt; public esj Size; public int Pitch; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<cef, Layout> layouts = new System.Runtime.CompilerServices.ConditionalWeakTable<cef, Layout>();

        // After the menu built its rows: the mods' buttons that apply, from the free slot on.
        static void Built(cef __instance)
        {
            try
            {
                if (Row == null) return;
                var menu = __instance;
                layouts.Remove(menu);
                var rows = menu.Controls.Cast<euz>().OfType<zt>().Cast<euz>().OrderBy(r => At(r).Y).ToList();     // the game's six
                if (rows.Count < 2) return;
                var l = new Layout { Game = rows, QuitAt = At(rows.Last()), MenuAt = At(menu), Size = menu.Size, Pitch = At(rows[1]).Y - At(rows[0]).Y };
                layouts.Add(menu, l);
                foreach (var action in EscapeMenu.Available())
                {
                    var a = action;
                    var row = (zt)Row.Invoke(menu, new object[] { FreeSlot, a.Text });
                    row.c(new EventHandler<b25>((sender, e) =>
                    {
                        try { menu.z(); } catch (Exception ex) { Log.Write("escape menu: closing: " + ex.Message); }
                        try { ModScope.As(a.Mod, a.Click, a.Click); } catch (Exception ex) { ModErrors.Report(a.Mod, "its Escape menu action", ex); }
                    }));
                    var mod = ModLoader.Find(a.Mod);
                    Ui.Tooltip(UiElement.Of(row), (string.IsNullOrEmpty(a.Tooltip) ? "" : a.Tooltip + "\n") + "From " + (mod == null ? a.Mod : mod.Name));
                    l.Ours.Add(row);
                }
                Arrange(menu);
            }
            catch (Exception ex) { Log.Write("escape menu: " + ex.Message); }
        }

        // After the menu's constructor, last of everyone's patches: rows other code added (a Harmony mod that puts its
        // button in the free slot, as the game's spare row invites) stay, ours go after them, Quit below all.
        static void Constructed(cef __instance) { try { Arrange(__instance); } catch (Exception ex) { Log.Write("escape menu: " + ex.Message); } }

        static void Arrange(cef menu)
        {
            Layout l;
            if (!layouts.TryGetValue(menu, out l)) return;
            var quit = l.Game.Last();
            var others = menu.Controls.Cast<euz>().OfType<zt>().Cast<euz>().Where(r => !l.Game.Contains(r) && !l.Ours.Contains(r)).OrderBy(r => At(r).Y).ToList();
            var extra = others.Concat(l.Ours).ToList();
            if (extra.Count == 0) return;
            int free = l.QuitAt.Y - l.Pitch;      // the free slot, between Options and Quit
            for (int i = 0; i < extra.Count; i++) Put(extra[i], new Point(At(extra[i]).X, free + i * l.Pitch));
            Put(quit, new Point(l.QuitAt.X, free + extra.Count * l.Pitch));
            int was = UnderrailDropdownScroll.H(l.Size), h = was + (extra.Count - 1) * l.Pitch;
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
            if (others.Count > 0) Log.Write("escape menu: " + others.Count + " row(s) another mod added kept above the mods' buttons");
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
