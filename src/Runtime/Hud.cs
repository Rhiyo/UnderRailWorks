// UnderRailWorks: the game's HUD, windows, trade, prices and status effects for mods, in Works' own types. What the
// game does, measured from its code (UnderRailWorks.md, "HUD, windows, trade, effects"):
// - The in-game screen (ci3) builds its HUD parts once, in its constructor (ci3.c()); a resolution or interface size
//   change builds a new ci3. So a mod moves or hides parts on Hud.Created, every time. The HUD toggle resets
//   every part's visibility: Hud.VisibilityChanged is where hidden parts get hidden again.
// - Windows are opened and closed through the screen service (ps: alv inventory, alx notes, ...), as the HUD's
//   buttons and hotkeys do; the game skips them while something modal runs (ps.alg()).
// - Trade: ps.amw(player, merchant) opens barter with a character that has the merchant aspect (dvp). The buy markup
//   is dvp.aqd(buyer), the sell factor b6o.d(): both computed when the barter window opens.
// - Status effects (els) live in the character's br5; durations in ms, a turn is 5000 ms, 0 = permanent. Their types
//   are obfuscated and there is no registry by code: Works builds one from the types it can construct.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Point = Microsoft.Xna.Framework.Point;
using Rectangle = Microsoft.Xna.Framework.Rectangle;
using Color = Microsoft.Xna.Framework.Color;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// The game's own HUD parts (portraits, action bar, feed, combat panel...), for Hud.Get and moving them.
public enum HudPart
{
    PlayerPortrait = 0, TargetPortrait = 1, SystemBar = 2, ZoneSecurity = 3, ActionBar = 4, ExperienceBar = 5,
    AmmoBar = 6, Feed = 7, Alert = 8, CombatPanel = 9, SpeedIndicator = 10, ZoomIndicator = 11, SlowDownButton = 12,
    SpeedUpButton = 13, ZoomOutButton = 14, ZoomInButton = 15,
}

// Which edge or corner (or the centre) of the HUD a part keeps its distance from when the HUD changes size.
public enum HudAnchor { TopLeft = 0, Top = 1, TopRight = 2, Left = 3, Center = 4, Right = 5, BottomLeft = 6, Bottom = 7, BottomRight = 8 }

// Arguments of Hud.VisibilityChanged: whether the game now shows the HUD.
public sealed class HudVisibility
{
    internal HudVisibility() { }
    // True: shown; false: hidden (the HUD toggle).
    public bool Visible { get; internal set; }
}

// The in-game HUD: its parts, mods' own parts, and showing or hiding it.
public static partial class Hud
{
    // Where the game itself anchors each of its parts (its own layout: the portrait at 10,10, the system bar 10 from the
    // top right, the action bar centred 10 above the bottom, the feed at the left above the XP bar...).
    public static HudAnchor AnchorOf(HudPart part)
    {
        switch (part)
        {
            case HudPart.PlayerPortrait: case HudPart.TargetPortrait: return HudAnchor.TopLeft;
            case HudPart.SystemBar: case HudPart.ZoneSecurity: case HudPart.Alert: return HudAnchor.TopRight;
            case HudPart.ActionBar: case HudPart.ExperienceBar: case HudPart.AmmoBar: case HudPart.SpeedIndicator: return HudAnchor.Bottom;
            case HudPart.CombatPanel: return HudAnchor.BottomRight;
            case HudPart.ZoomIndicator: return HudAnchor.Center;
            default: return HudAnchor.BottomLeft;     // Feed, the speed and zoom buttons
        }
    }

    // Where element would sit at offset (dx, dy) from anchor in the HUD: dx/dy count inwards from the anchored
    // edges (from the centre, rightwards/downwards, for Top/Bottom/Left/Right/Center's free axis).
    public static Microsoft.Xna.Framework.Point At(HudAnchor anchor, UiElement element, int dx, int dy)
    {
        var root = Root;
        int w = root == null ? 0 : root.Width, h = root == null ? 0 : root.Height;
        int col = (int)anchor % 3, row = (int)anchor / 3;
        int x = col == 0 ? dx : col == 2 ? w - element.Width - dx : (w - element.Width) / 2 + dx;
        int y = row == 0 ? dy : row == 2 ? h - element.Height - dy : (h - element.Height) / 2 + dy;
        return new Microsoft.Xna.Framework.Point(x, y);
    }

    // ci3's fields per part (ci3.c(), in this order).
    static readonly string[] Fields = { "m_g", "m_h", "m_i", "m_p", "m_j", "m_k", "m_l", "m_m", "m_n", "m_o", "m_q", "m_r", "m_v", "m_u", "w", "x" };
    // (The decompiler shows a field as m_x when a method is also named x; the real field is x.)
    static readonly FieldInfo[] PartFields = Fields.Select(f => typeof(ci3).GetField(f, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
        ?? typeof(ci3).GetField(f.StartsWith("m_") ? f.Substring(2) : f, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)).ToArray();
    internal static ci3 Current;

    // There is an in-game screen (a game is loaded).
    public static bool Exists { get { return Current != null; } }
    // Runs build now if the in-game screen exists, and every time the game builds it anew (loads, resolution changes):
    // Hud.Created alone misses the HUD that is already there when a mod subscribes late (after Load).
    public static void WhenReady(WorksMod mod, Action<UiElement> build)
    {
        Hud.Created.Add(mod, e => build(e.Root));
        var root = Root;
        // (A reload runs Hud.Created for the mod afterwards.)
        if (root != null && ModScope.Reloading != mod.Id) try { build(root); } catch (Exception ex) { ModErrors.Report(mod.Id, "Hud.WhenReady", ex); }
    }

    // The in-game screen: mods add their own elements to it (they draw above the HUD).
    public static UiElement Root { get { return UiElement.Of(Current); } }

    // A part of the game's HUD (null when the game didn't make it: zoom buttons are optional). Move it or hide it
    // with Ui.Move / Ui.Show, from Hud.Created (the game builds the HUD anew on loads and resolution changes).
    // Resizing isn't supported: the parts are drawn at fixed sizes.
    public static UiElement Get(HudPart part)
    {
        var f = PartFields[(int)part];
        return Current == null || f == null ? null : UiElement.Of(f.GetValue(Current) as euz);
    }

    // The whole HUD shown (the game's HUD toggle).
    public static bool Visible
    {
        get { return Current != null && Current.r(); }
        set { var screen = bpo.GetService<ps>(); if (screen != null && Current != null && Current.r() != value) screen.amj(); }
    }

    // After the game showed or hid the HUD (its toggle sets every part's visibility; HudVisibility.Visible): re-hide
    // parts a mod hides.
    public static readonly Hook<Action<HudVisibility>> VisibilityChanged = new Hook<Action<HudVisibility>>("Hud.VisibilityChanged");

    // --- Parts mods add: listed with the game's, so layout tools can move them too ---------------------------------
    static readonly List<HudModPart> modParts = new List<HudModPart>();
    // Reloading a mod: its parts come off the HUD (the new code adds them again).
    internal static void Forget(string mod)
    {
        foreach (var p in modParts.Where(p => p.Mod == mod).ToList()) { Ui.Remove(p.Element); modParts.Remove(p); }
    }

    // Adds a mod's element to the HUD as a part at its default place, and announces it (PartAdded), so a layout mod can
    // move it where the player put it. id: the part's lasting name within the mod (letters, digits, '_', '-';
    // ArgumentException otherwise): layout mods save the player's place under it, so never change it; name: what
    // players see (e.g. "Minimap"), free to change or translate. Call it again with the same id when the element is
    // rebuilt. x, y: interface units from the HUD's top-left (not stacked with other parts). Nothing without a HUD or
    // element.
    public static void AddPart(WorksMod mod, string id, string name, UiElement element, int x, int y) { AddPart(mod, id, name, element, null, x, y); }
    // Anchored: (dx, dy) from anchor (see At), so it sits right on any HUD size and layout mods know its anchor. Mod
    // parts on the same anchor stack instead of covering each other or the game's parts (below).
    public static void AddPart(WorksMod mod, string id, string name, UiElement element, HudAnchor anchor, int dx, int dy)
    {
        ModIds.CheckContentId("HUD part", id);
        var at = At(anchor, element, dx, dy);
        AddPart(mod, id, name, element, (HudAnchor?)anchor, at.X, at.Y);
    }
    static void AddPart(WorksMod mod, string id, string name, UiElement element, HudAnchor? anchor, int x, int y)
    {
        ModIds.CheckContentId("HUD part", id);
        if (Current == null || element == null) return;
        var part = new HudModPart { Id = id, Name = name ?? id, Mod = mod == null ? "" : mod.Id, Element = element, DefaultX = x, DefaultY = y, Anchor = anchor };
        modParts.RemoveAll(p => p.Key == part.Key || p.Element.Control.Parent == null);
        if (anchor != null)
        {
            // Keeps its place in the stack when rebuilt (first-add order), with the position it asks for now.
            int at = asked.FindIndex(a => a.Key == part.Key);
            var entry = new KeyValuePair<string, Point>(part.Key, new Point(x, y));
            if (at >= 0) asked[at] = entry; else asked.Add(entry);
        }
        Ui.Add(Root, element, x, y);
        part.AutoX = x; part.AutoY = y;
        modParts.Add(part);
        if (anchor != null) Flow(anchor.Value);
        if (PartAdded.Any) { var e = new HudPartAdd { Part = part }; PartAdded.Run(h => h(e)); }
        // A handler may have put it (or another part) where the player saved it (HUD Layout): the stack again, so parts
        // that asked for the same spot don't end up under it.
        if (anchor != null && PartAdded.Any) Flow(anchor.Value);
    }

    // --- Stacking: anchored mod parts sharing an anchor don't cover each other ------------------------------------
    // In the order they were first added (kept across HUD rebuilds, so a part rebuilt with new text keeps its place in
    // the stack), each visible part goes where it asked, or just past the earlier ones it would overlap (downwards for
    // top and middle anchors, upwards for bottom ones). A part the player moved (HUD Layout) isn't moved, but is still
    // in the way where it is.
    static readonly List<KeyValuePair<string, Point>> asked = new List<KeyValuePair<string, Point>>();     // first-add order, the position each asked for
    static string flowState;
    const int StackGap = 6;

    // The game's own parts are in the way too: their sizes change with the interface scale (the game has a layout per
    // size tier), so an offset that clears them at one resolution can cover them at another. Only the ones showing now
    // count (so a part can move when the combat panel or the target portrait comes or goes).
    static List<Rectangle> GameObstacles()
    {
        var list = new List<Rectangle>();
        var sb = new System.Text.StringBuilder();
        foreach (HudPart part in Enum.GetValues(typeof(HudPart)))
        {
            var e = Get(part);
            if (e == null || !e.Visible) continue;
            var r = Content(e.Control, e.X, e.Y);
            if (r.Width <= 0 || r.Height <= 0) continue;
            list.Add(r);
            sb.Append(part + "=" + r.X + "," + r.Y + " " + r.Width + "x" + r.Height + "; ");
        }
        var text = sb.ToString();
        if (text != lastObstacles && FixSettings.Raw("HudDebug") == "1") { lastObstacles = text; Log.Write("hud: drawn parts " + (Root == null ? "" : Root.Width + "x" + Root.Height + ": ") + text); }
        return list;
    }

    // What a control actually shows: the union of its visible children (recursively), or itself if it has none. The
    // game's part controls are much larger than what they draw (the portrait's is 737x474 at 3584x1440, the combat
    // panel's a strip down the whole right edge).
    static Rectangle Content(euz c, int x, int y)
    {
        var kids = c.Controls;
        if (kids == null || kids.Count == 0) return new Rectangle(x, y, UnderrailDropdownScroll.W(c.Size), UnderrailDropdownScroll.H(c.Size));
        Rectangle? all = null;
        foreach (euz k in kids)
        {
            if (!k.Visible) continue;
            var at = UnderrailDropdownScroll.LocationOf(k);
            var r = Content(k, x + UnderrailDropdownScroll.X(at), y + UnderrailDropdownScroll.Y(at));
            if (r.Width <= 0 || r.Height <= 0) continue;
            all = all == null ? r : Rectangle.Union(all.Value, r);
        }
        return all ?? new Rectangle(x, y, UnderrailDropdownScroll.W(c.Size), UnderrailDropdownScroll.H(c.Size));     // draws itself (its children are hidden)
    }
    static string lastObstacles;

    internal static bool FlowDebug;     // a line per part and decision in the log
    static void Flow(HudAnchor anchor)
    {
        var parts = modParts.Where(p => p.Anchor == anchor && p.Element.Control.Parent != null)
            .OrderBy(p => asked.FindIndex(a => a.Key == p.Key)).ToList();
        var root = Root;
        int rw = root == null ? 0 : root.Width, rh = root == null ? 0 : root.Height;
        int col = (int)anchor % 3;
        bool up = (int)anchor / 3 == 2;
        var placed = GameObstacles();
        // Other anchors' mod parts where they are now.
        foreach (var other in modParts.Where(p => p.Anchor != anchor && p.Element.Control.Parent != null && p.Element.Visible))
            placed.Add(new Rectangle(other.Element.X, other.Element.Y, other.Element.Width, other.Element.Height));
        // Parts the player put somewhere stay there: their places are taken before the others stack (whatever their
        // order: a part placed by the player after this one in the stack used to be overlapped).
        foreach (var p in parts)
            if (p.Element.Visible && (p.Element.X != p.AutoX || p.Element.Y != p.AutoY)) placed.Add(new Rectangle(p.Element.X, p.Element.Y, p.Element.Width, p.Element.Height));
        foreach (var p in parts)
        {
            var e = p.Element;
            bool moved = e.X != p.AutoX || e.Y != p.AutoY;     // the player put it somewhere
            if (!e.Visible || moved) continue;
            var a = asked.FirstOrDefault(k => k.Key == p.Key).Value;
            var r = Clear(new Rectangle(a.X, a.Y, e.Width, e.Height), placed, up, col, rw, rh);
            if (FlowDebug) Log.Write("hud flow: " + p.Key + " asked " + a.X + "," + a.Y + " " + e.Width + "x" + e.Height + " -> " + r.X + "," + r.Y + "; taken: " + string.Join(" ", placed.Select(q => q.X + "," + q.Y + "," + q.Width + "x" + q.Height).ToArray()));
            if (r.X != e.X || r.Y != e.Y) Ui.Move(e, r.X, r.Y);
            p.AutoX = r.X; p.AutoY = r.Y; p.DefaultX = r.X; p.DefaultY = r.Y;
            placed.Add(r);
        }
    }

    // Out of whatever it overlaps, one obstacle at a time: past it along the anchored axis (down for top/middle
    // anchors, up for bottom ones) or sideways (away from the anchored side; either way for centred ones), whichever
    // moves it least and stays on screen. E.g. a top-right part goes under the system bar, then left of the combat
    // panel's strip down the right edge.
    static Rectangle Clear(Rectangle want, List<Rectangle> taken, bool up, int col, int rw, int rh)
    {
        var r = want;
        for (int guard = 0; guard < 40; guard++)
        {
            var hits = taken.Where(q => q.Intersects(r)).ToList();
            if (hits.Count == 0) return r;
            var h = hits.OrderByDescending(q => Rectangle.Intersect(q, r).Width * Rectangle.Intersect(q, r).Height).First();
            var options = new List<Rectangle>();
            var v = r; v.Y = up ? h.Top - StackGap - r.Height : h.Bottom + StackGap; options.Add(v);
            if (col != 0) { var left = r; left.X = h.Left - StackGap - r.Width; options.Add(left); }
            if (col != 2) { var right = r; right.X = h.Right + StackGap; options.Add(right); }
            var fit = options.Where(o => rw <= 0 || (o.X >= 0 && o.Right <= rw && o.Y >= 0 && o.Bottom <= rh))
                .OrderBy(o => Math.Abs(o.X - r.X) + Math.Abs(o.Y - r.Y)).ToList();
            if (fit.Count == 0) return want;     // nowhere clear: where it asked
            r = fit[0];
        }
        return taken.Any(q => q.Intersects(r)) ? want : r;
    }

    // Each frame: re-stack when a part was shown, hidden or resized.
    internal static void FlowTick()
    {
        if (Current == null || modParts.Count == 0) return;
        var state = string.Join("|", modParts.Where(p => p.Anchor != null).Select(p => p.Key + (p.Element.Visible ? "+" : "-") + p.Element.Width + "x" + p.Element.Height))
            + "#" + string.Join("|", ((HudPart[])Enum.GetValues(typeof(HudPart))).Select(h => { var e = Get(h); return e == null ? "" : (e.Visible ? "+" : "-") + e.X + "," + e.Y; }));     // the game's parts shown, hidden or laid out
        if (state == flowState) return;
        flowState = state;
        foreach (var a in modParts.Where(p => p.Anchor != null).Select(p => p.Anchor.Value).Distinct().ToList()) Flow(a);
    }

    // The mod parts on the HUD now.
    public static IList<HudModPart> ModParts { get { modParts.RemoveAll(p => p.Element.Control.Parent == null); return modParts.ToList(); } }

    // A mod added (or re-added) a HUD part with AddPart (HudPartAdd.Part): a layout mod can move it where the player
    // put it.
    public static readonly Hook<Action<HudPartAdd>> PartAdded = new Hook<Action<HudPartAdd>>("Hud.PartAdded");

    internal static void Built(ci3 screen) { DeathHooks.NewWorld(); UiWindows.HudGone(); Current = screen; modParts.Clear(); tracked.Clear(); }
    internal static void Gone() { UiWindows.HudGone(); Current = null; modParts.Clear(); tracked.Clear(); }

    // --- Mod elements on the HUD hide with the game's HUD --------------------------------------------------------
    // The game hides its HUD (ci3.a(false): dka.j() while the game menu, Options or the character sheet is open, or the
    // HUD toggle is off) part by part; every element a mod puts directly on the HUD (Ui.Add to the root, AddPart) is
    // tracked and hidden with it, and shown again as the mod last wanted it (a mod's own show/hide while hidden is
    // remembered, not applied).
    static readonly Dictionary<UiElement, bool> tracked = new Dictionary<UiElement, bool>();     // element -> visible as the mod wants
    internal static bool Hidden { get { return Current != null && !Current.r(); } }

    internal static void Track(UiElement element)
    {
        if (tracked.ContainsKey(element)) return;
        tracked[element] = element.Control.Visible;
        if (Hidden) element.Control.Visible = false;
    }

    // UiElement.Visible's setter: a tracked element while the HUD is hidden keeps the wish for later.
    internal static bool Defer(UiElement element, bool visible)
    {
        if (!tracked.ContainsKey(element)) return false;
        tracked[element] = visible;
        return Hidden;
    }

    internal static void Toggled(bool shown)
    {
        foreach (var e in tracked.Keys.ToList())
        {
            if (e.Control.Parent == null) { tracked.Remove(e); continue; }     // removed by its mod
            e.Control.Visible = shown && tracked[e];
        }
        if (VisibilityChanged.Any) { var e = new HudVisibility { Visible = shown }; VisibilityChanged.Run(h => h(e)); }
    }
}

// A mod's element on the HUD as a named part (Hud.AddPart), passed by Hud.PartAdded.
public sealed class HudModPart
{ internal HudModPart() { }
    // Its id within the mod (Hud.AddPart's id): what layout mods save places under.
    public string Id { get; internal set; }
    // What players see (Hud.AddPart's name, e.g. "Minimap"); may change between versions or languages.
    public string Name { get; internal set; }
    // The mod's id.
    public string Mod { get; internal set; }
    // Unique across mods ("Minimap/minimap", "BountyHunter/abilities"): two mods may use the same part id.
    public string Key { get { return Mod + "/" + Id; } }
    // The part's element on the HUD.
    public UiElement Element { get; internal set; }
    // Where the mod put it, across (interface units; for an anchored part, after stacking).
    public int DefaultX { get; internal set; }
    // Where the mod put it, down (interface units; for an anchored part, after stacking).
    public int DefaultY { get; internal set; }
    // The anchor the mod gave (null: added at a pixel position).
    public HudAnchor? Anchor { get; internal set; }
    internal int AutoX, AutoY;     // where Works last put it (stacking): elsewhere means the player moved it
}

// Lines of text for a HudText (each with its colour).
public sealed class HudLines
{
    internal readonly List<KeyValuePair<string, Color>> Items = new List<KeyValuePair<string, Color>>();
    // The usual text colour (light grey), for lines added without one.
    public static readonly Color Body = new Color(215, 215, 205);
    // Adds a line in the Body colour; returns these lines (to chain Adds).
    public HudLines Add(string text) { return Add(text, Body); }
    // Adds a line in colour (null text: nothing added); returns these lines.
    public HudLines Add(string text, Color color) { if (text != null) Items.Add(new KeyValuePair<string, Color>(text, color)); return this; }
    // How many lines there are.
    public int Count { get { return Items.Count; } }
}

// A HUD part showing lines of text (a status readout, a tracker): create it once in Load, then Show the current lines
// whenever they may have changed. It is rebuilt only when the text or colours change, removed while there are no
// lines, and comes back by itself after the game rebuilds its HUD (loads, resolution changes). Players can move it
// like any HUD part.
//   board = HudText.Add(this, "board", "Status Board", HudAnchor.Top, 0, 10);
//   board.Show(new HudLines().Add("Health " + hp, Color.Red).Add("AP " + ap));
public sealed class HudText
{
    readonly WorksMod mod; readonly string id, name; readonly HudAnchor anchor; readonly int dx, dy;
    UiPanel panel; string shown; HudLines last;
    // The panel's narrowest width, in Small's units (Ui.S scales it); default 160. Applies from the next change shown.
    public int MinWidth { get; set; } = 160;
    // The panel's fill (default near-black, 80% opaque). Applies from the next change shown.
    public Color Background { get; set; } = new Color(8, 8, 8) * 0.8f;
    // The panel's frame colour; null: the panel's own (orange). Applies from the next change shown.
    public Color? Border { get; set; }
    // A line's height: the mod text font's (Ui.LineHeight), so it follows the interface size.
    internal static int LineHeight { get { return Ui.LineHeight; } }

    HudText(WorksMod mod, string id, string name, HudAnchor anchor, int dx, int dy) { this.mod = mod; this.id = id; this.name = name; this.anchor = anchor; this.dx = dx; this.dy = dy; }

    // A text part for the mod, at (dx, dy) from anchor (Hud.AddPart's anchored form; id and name as there: id is kept,
    // name shown). Nothing shows until Show; then it follows every HUD the game builds. Throws ArgumentException for
    // an id Hud.AddPart refuses.
    public static HudText Add(WorksMod mod, string id, string name, HudAnchor anchor, int dx, int dy)
    {
        ModIds.CheckContentId("HUD part", id);
        var t = new HudText(mod, id, name, anchor, dx, dy);
        Hud.Created.Add(mod, root => { t.panel = null; t.shown = null; if (t.last != null) t.Show(t.last); });
        Hud.Destroyed.Add(mod, g => { t.panel = null; t.shown = null; });
        return t;
    }

    // It is on the HUD now (it has lines, and there is a HUD).
    public bool Visible { get { return panel != null; } }

    // Shows these lines (rebuilt only if they changed); null or none: removed. Without a HUD they are kept and shown
    // when one is built.
    public void Show(HudLines lines)
    {
        last = lines;
        if (!Hud.Exists) return;
        var items = lines == null ? new List<KeyValuePair<string, Color>>() : lines.Items;
        var key = string.Join("\n", items.Select(l => l.Key + "\u0001" + l.Value.PackedValue));
        if (key == shown) return;
        shown = key;
        if (panel != null) Ui.Remove(panel);
        panel = null;
        if (items.Count == 0) return;
        int w = Math.Max(Ui.S(MinWidth), items.Max(l => Ui.TextWidth(l.Key)) + 24), h = 10 + items.Count * LineHeight;
        panel = Ui.Panel(w, h);
        panel.Background = Background;
        if (Border.HasValue) panel.Border = Border.Value;
        for (int i = 0; i < items.Count; i++)
        {
            var label = Ui.Label(items[i].Key, w - 16);
            Ui.SetColor(label, items[i].Value);
            Ui.Add(panel, label, 8, 4 + i * LineHeight);
        }
        Hud.AddPart(mod, id, name, panel, anchor, dx, dy);
    }

    // Removes it from the HUD until the next Show (it doesn't come back with a rebuilt HUD either).
    public void Hide() { Show(null); }
}

// The game's windows Windows.Open and Close take (inventory, character sheet, map...).
public enum Window
{
    Inventory = 0, CharacterSheet = 1, CombatStats = 2, Crafting = 3, Notes = 4, Oddities = 5, Psi = 6, Map = 7,
    QuickInvoker = 8, GameMenu = 9, Barter = 10, Container = 11,
}

// An open window of the game with a title bar (the title, the close button at the right): inventory, notes...
public sealed class OpenWindow
{ internal OpenWindow() { }
    // Which window it is.
    public Window Kind { get; internal set; }
    // The window itself: add a mod's elements to it (Ui.Add), below TitleHeight.
    public UiElement Element { get; internal set; }
    // The title bar's height (interface units): the strip at the top, the close button at its right end.
    public int TitleHeight { get; internal set; }
    // Opening a window closes the others on its side of the screen (inventory, map, psi on the left; crafting, notes,
    // oddities, combat stats on the right). While true, this one stays open then; it still closes with its own button
    // or key. Until the window closes (each opening is a new window).
    public bool StaysOpen
    {
        get { object x; return WindowSideHooks.Kept.TryGetValue(Element.Control, out x); }
        set { WindowSideHooks.Kept.Remove(Element.Control); if (value) WindowSideHooks.Kept.Add(Element.Control, null); }
    }
}

// The game's windows: which are open, opening and closing them.
public static partial class Windows
{
    // ps open / close methods per window (the HUD's buttons and hotkeys call these).
    static readonly string[,] Methods = { { "alv", "alw" }, { "al3", null }, { "al4", "al5" }, { "al6", "al7" }, { "alx", "aly" }, { "alz", "al0" }, { "al1", "al2" }, { "al8", "al9" }, { "als", "alt" }, { "alq", "alr" } };
    static readonly MethodInfo CharacterSheetClose = typeof(dka).GetMethod("z", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);

    // The game's titled windows open now, in drawing order (the last one is on top). Each opening builds a new window
    // (a child of the in-game screen) at the game's place for it.
    public static IList<OpenWindow> OpenWindows
    {
        get
        {
            var list = new List<OpenWindow>();
            if (Hud.Current == null) return list;
            foreach (var c in Hud.Current.Controls.Cast<euz>())
            {
                var w = c as a9t;
                Window kind;
                if (w == null || !c.Visible || !Kinds.TryGetValue(c.GetType(), out kind)) continue;
                list.Add(new OpenWindow { Kind = kind, Element = UiElement.Of(c), TitleHeight = (int)TitleHeightField.GetValue(w) });
            }
            return list;
        }
    }
    // Windows.Opened: each window (a new control every opening) once, the frame it's first seen open.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<euz, object> seen = new System.Runtime.CompilerServices.ConditionalWeakTable<euz, object>();
    internal static void Tick()
    {
        if (!Windows.Opened.Any || Hud.Current == null) return;
        foreach (var w in OpenWindows)
        {
            object x;
            if (seen.TryGetValue(w.Element.Control, out x)) continue;
            seen.Add(w.Element.Control, null);
            var e = new WindowOpen { Window = w };
            Windows.Opened.Run(h => h(e));
        }
    }
    // The window classes (the factories in ci3) by kind.
    static readonly Dictionary<Type, Window> Kinds = new Dictionary<Type, Window>
    {
        { typeof(evh), Window.Inventory }, { typeof(dhn), Window.Notes }, { typeof(eed), Window.Crafting }, { typeof(ckj), Window.Oddities },
        { typeof(ax3), Window.Psi }, { typeof(a5r), Window.Map }, { typeof(dm1), Window.CombatStats }, { typeof(b6o), Window.Barter },
        { typeof(c15), Window.Container },
    };
    static readonly FieldInfo TitleHeightField = typeof(a9t).GetField("i", BindingFlags.Instance | BindingFlags.Public);     // a9t.i: also a method name

    // Opens a window as its HUD button would; false while the game is busy with something modal, or without a game.
    // False for Barter and Container: they open by their own actions (Trade.Open, a container's use).
    public static bool Open(Window w)
    {
        var screen = bpo.GetService<ps>();
        if (screen == null || !Hud.Exists || screen.alg() || (int)w >= Methods.GetLength(0)) return false;     // barter, containers: opened by their own actions
        Call(screen, Methods[(int)w, 0]);
        return true;
    }

    // Closes a window as its HUD button or key would (nothing without a game, or for Barter and Container).
    public static void Close(Window w)
    {
        var screen = bpo.GetService<ps>();
        if (screen == null || !Hud.Exists) return;
        if (w == Window.CharacterSheet) { if (CharacterSheetClose != null) CharacterSheetClose.Invoke(screen, null); return; }
        if ((int)w >= Methods.GetLength(0)) return;
        Call(screen, Methods[(int)w, 1]);
    }

    static void Call(ps screen, string name) { typeof(ps).GetMethod(name, Type.EmptyTypes).Invoke(screen, null); }
}

// dka.c() / dka.d(): the game closing the windows on the left / right before opening one there. While they run, the
// controller of a window that StaysOpen (LocaleSubInterfaceController: m_b its state, y5.c = open; c its window) reads
// as closed, so its close does nothing; the state is put back afterwards. The per-window close methods they call
// (dka.ad, al5, am9, alt...: one-liners) can be hooked: measured Dec 2 2026, prefixes on all 12, patched before c() and
// d(), saw every call from them (140 for 6 c() and 11 d()). Hooking them wouldn't make this simpler: Hud.Close and
// the HUD's buttons call the same methods, so their hooks would still need c() and d() patched to know the call came
// from there, and a map of method to controller.
static class WindowSideHooks
{
    internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<euz, object> Kept = new System.Runtime.CompilerServices.ConditionalWeakTable<euz, object>();
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly Type ControllerType = typeof(TimelapseVertigo.Game.Controllers.LocaleSubInterfaceController<,>);
    // dka's window controllers, and their state / window fields (declared on the generic base, per instantiation).
    static readonly List<FieldInfo> Controllers = typeof(dka).GetFields(Inst).Where(f => Controller(f.FieldType) != null).ToList();
    static readonly Dictionary<Type, FieldInfo[]> StateAndWindow = new Dictionary<Type, FieldInfo[]>();

    static Type Controller(Type t)
    {
        for (; t != null; t = t.BaseType) if (t.IsGenericType && t.GetGenericTypeDefinition() == ControllerType) return t;
        return null;
    }
    static FieldInfo[] Fields(Type t)
    {
        FieldInfo[] f;
        if (!StateAndWindow.TryGetValue(t, out f))
        {
            var b = Controller(t);
            const BindingFlags d = Inst | BindingFlags.DeclaredOnly;
            f = StateAndWindow[t] = new[] { b.GetField("m_b", d) ?? b.GetField("b", d), b.GetField("c", d) };
        }
        return f;
    }

    // Other callers of c() / d() close everything as the game does: the HUD rebuild (anc) and the five others (dialogs
    // and full-screen interactions; their signatures below).
    static int closingAll;
    static void ClosingAll() { closingAll++; }
    static Exception ClosedAll(Exception __exception) { closingAll--; return __exception; }

    static void Clearing(dka __instance, ref List<object> __state)
    {
        __state = null;
        if (closingAll > 0) return;
        try
        {
            foreach (var cf in Controllers)
            {
                var controller = cf.GetValue(__instance);
                if (controller == null) continue;
                var f = Fields(controller.GetType());
                var window = f[1].GetValue(controller) as euz;
                object x;
                if (window == null || !Kept.TryGetValue(window, out x) || (y5)f[0].GetValue(controller) != y5.c) continue;
                f[0].SetValue(controller, y5.a);
                (__state ?? (__state = new List<object>())).Add(controller);
            }
        }
        catch (Exception ex) { Log.Warn("windows: " + ex.Message); }
    }

    static Exception Cleared(List<object> __state, Exception __exception)
    {
        if (__state != null) foreach (var c in __state) try { Fields(c.GetType())[0].SetValue(c, y5.c); } catch (Exception ex) { Log.Warn("windows: " + ex.Message); }
        return __exception;
    }

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(WindowSideHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
        foreach (var side in new[] { "c", "d" })
            harmony.Patch(typeof(dka).GetMethod(side, Inst, null, Type.EmptyTypes, null), prefix: m("Clearing"), finalizer: m("Cleared"));
        var all = new[] {
            typeof(dka).GetMethod("anc", Inst, null, Type.EmptyTypes, null),
            typeof(dka).GetMethod("am3", Inst, null, new[] { typeof(string) }, null),
            typeof(dka).GetMethod("am8", Inst, null, new[] { typeof(b0b), typeof(object), typeof(csy) }, null),
            typeof(dka).GetMethod("a", Inst, null, new[] { typeof(c5x), typeof(c7j) }, null),
            typeof(dka).GetMethod("a", Inst, null, new[] { typeof(c5x), typeof(wv) }, null),
            typeof(dka).GetMethod("a", Inst, null, new[] { typeof(c5x), typeof(object), typeof(b14), typeof(int), typeof(Microsoft.Xna.Framework.Point?), typeof(string) }, null) };
        foreach (var x in all)
            if (x == null) Log.Write("windows: a close-everything method is missing"); else harmony.Patch(x, prefix: m("ClosingAll"), finalizer: m("ClosedAll"));
        Log.Write("windows: " + Controllers.Count + " window controllers");
    }
}

// Arguments of Hud.PartAdded: the HUD part a mod just added.
public sealed class HudPartAdd
{
    internal HudPartAdd() { }
    // The part (its mod, name, element and the place it asked for).
    public HudModPart Part { get; internal set; }
}

// Arguments of Trade.Opened: the merchant whose barter window opened.
public sealed class TradeOpened
{
    internal TradeOpened() { }
    // The merchant the player is bartering with.
    public Character Merchant { get; internal set; }
}

// The barter window: whether it is open, its merchant and offers, and the deal events.
public static partial class Trade
{
    // The barter screen is about to open with a merchant (Cancel: it doesn't).
    public static readonly Hook<Action<TradeStart>> Opening = new Hook<Action<TradeStart>>("Trade.Opening");
    // The barter screen opened (not after a cancelled Opening): TradeOpened.Merchant.
    public static readonly Hook<Action<TradeOpened>> Opened = new Hook<Action<TradeOpened>>("Trade.Opened");

    // Opens barter between the player and a merchant (a character with a store), through the game's own opening
    // (Trade.Opening may cancel it). False: no player or screen, not a merchant, or the game didn't open it.
    public static bool Open(Character merchant)
    {
        var screen = bpo.GetService<ps>();
        var player = World.Player;
        if (screen == null || player == null || merchant == null || merchant.Merchant == null) return false;
        return screen.amw(player.Entity, merchant.Entity);
    }
}

// What a merchant charges: Markup is the multiplier so far (the game's: about 1.15-3.5, lower with Mercantile).
public sealed class BuyPrice
{
    internal BuyPrice() { }
    // The merchant the player is buying from.
    public Character Merchant { get; internal set; }
    // The price multiplier on an item's value so far (set it to change what the merchant charges).
    public float Markup { get; set; }
}
// What the player gets for selling: Factor is the multiplier so far (the difficulty's sold item value).
public sealed class SellPrice
{
    internal SellPrice() { }
    // The multiplier on an item's value the player gets so far (set it to change it).
    public float Factor { get; set; }
}

// Merchants' prices: what they charge (ModifyBuying) and what they pay (ModifySelling).
public static class Prices
{
    // Change what merchants charge (each handler sees the markup the earlier ones left; below 0.01 counts as
    // 0.01). Asked each time the game reads a merchant's markup, and when a mod reads Merchant.Markup.
    //   Prices.ModifyBuying.Add(this, p => p.Markup *= 0.9f);
    public static readonly Hook<Action<BuyPrice>> ModifyBuying = new Hook<Action<BuyPrice>>("Prices.ModifyBuying");
    // Change what the player gets for selling (each handler sees the factor the earlier ones left; below 0 counts
    // as 0).
    public static readonly Hook<Action<SellPrice>> ModifySelling = new Hook<Action<SellPrice>>("Prices.ModifySelling");

    internal static float Buy(dvp merchant, float markup)
    {
        if (!ModifyBuying.Any) return markup;
        var p = new BuyPrice { Merchant = Character.Of(merchant.a8()), Markup = markup };
        ModifyBuying.Run(h => h(p));
        return Math.Max(0.01f, p.Markup);
    }

    internal static float Sell(float factor)
    {
        if (!ModifySelling.Any) return factor;
        var p = new SellPrice { Factor = factor };
        ModifySelling.Run(h => h(p));
        return Math.Max(0f, p.Factor);
    }
}

// What StatusEffects.Apply did: Applied; WeakerThanExisting (a stronger one is on: kept); AppliedAtMaxStacks (applied,
// stacks capped at the effect's maximum); Refused (a dead character, the effect is on already and can't be refreshed,
// or a StatusEffects.Applying handler cancelled it); UnknownCode (no such code, stock or ModStatus); NotACharacter
// (null, or a Character without stats: Character.HasStats).
public enum ApplyResult { Applied = 0, WeakerThanExisting = 1, AppliedAtMaxStacks = 2, Refused = 3, UnknownCode = 4, NotACharacter = 5 }

// A status effect on a character: its code, name, stacks and turns left. Stacks and TurnsLeft can be set while it is
// on (StatusEffects.Ticked hands one over each tick).
public sealed class StatusEffect
{
    internal readonly els Game;
    readonly br5 owner;
    internal StatusEffect(els e, br5 owner) { Game = e; this.owner = owner; }
    // Its code (as StatusEffects.Apply and Character.HasStatusEffect take it; "mod:<mod id>:<id>", the mod id lower-cased, for a ModStatus).
    public string Code { get { return Game.Code; } }
    // Its shown name (translated if the game has a translation).
    public string Name { get { return Game.LocalizedName ?? Game.Name; } }
    // How many stacks of it are on. Setting it (while it is on the character) changes the count in place, capped to
    // 1..MaxStacks: the effect recomputes its stack-dependent bonuses (the game's own setter) and the character's stats
    // are rebuilt with them, as when the game applies it; no StatusEffects.Applying/Applied/Removed run. Nothing once
    // it is off the character.
    public int Stacks { get { return Game.Stacks; } set { StatusEdit.SetStacks(Game, owner, value); } }
    // The most stacks the game lets it have (1: it doesn't stack). A ModStatus has its ModStatus.MaxStacks.
    public int MaxStacks { get { return Game.MaxStacks; } }
    // Turns left (a turn is 5 s outside combat); 0 for permanent effects. Setting it (while it is on the character)
    // sets the time left the game counts down (0 or less: it ends at its next tick); nothing for a permanent effect
    // or once it is off. The effect's duration (what a stack restarts from when the game drops one) stays.
    public double TurnsLeft
    {
        get { return Game.Duration == 0 ? 0 : Game.TimeLeft / 5000.0; }
        set { if (Game.Duration != 0 && owner.d().Contains(Game)) Game.TimeLeft = Math.Max(0, value) * 5000.0; }
    }
    // It has no duration (it stays until removed).
    public bool Permanent { get { return Game.Duration == 0; } }
    // Takes it off the character, as the game removes one (StatusEffects.Removed runs); nothing if it is off already.
    // Called while the game ticks the character's effects (a StatusEffects.Ticked handler, ModStatus ticks), it comes
    // off right after that round of ticks, so every other effect still ticks.
    public void Remove() { StatusEdit.Remove(Game, owner); }
    // Name, " xN" for stacks, and the turns left rounded up ("Poisoned x2 (3)").
    public override string ToString() { return Name + (Stacks > 1 ? " x" + Stacks : "") + (Permanent ? "" : " (" + Math.Ceiling(TurnsLeft) + ")"); }
}

// Status effects: every code, mods' own effects, and applying one to a character.
public static class StatusEffects
{
    // A status effect is about to be applied (the game's own and StatusEffects.Apply). Cancel refuses it
    // (Refused); Turns and Stacks change this application.
    public static readonly Hook<Action<StatusApply>> Applying = new Hook<Action<StatusApply>>("StatusEffects.Applying");
    // A status effect was applied (also capped at its maximum stacks); not when refused or kept out by a stronger one.
    public static readonly Hook<Action<StatusChange>> Applied = new Hook<Action<StatusChange>>("StatusEffects.Applied");
    // A status effect came off a character: removed, expired, or replaced by a new application of it.
    public static readonly Hook<Action<StatusChange>> Removed = new Hook<Action<StatusChange>>("StatusEffects.Removed");
    // A status effect on a character ticked, stock or a ModStatus (whose ModStatus.Ticked runs from Works' handler
    // here): on its owner's combat turn (every effect on it; the game counts its time down first, so a last turn shows
    // 0 left) and, outside combat, each time its own tick period passes (effects without one don't tick there). The
    // game's own per-tick effects (damage, healing) have run. StatusTick.Effect can change its stacks and turns left;
    // removing an effect here (StatusEffect.Remove, ModStatus.Remove) takes it off after the game has ticked them all.
    public static readonly Hook<Action<StatusTick>> Ticked = new Hook<Action<StatusTick>>("StatusEffects.Ticked");

    // A status effect of the mod's own (ModStatus: its stat bonuses, ticks, removal), with the code "mod:<mod id>:<id>"
    // (ModStatus.Code). icon: an icon name the game knows ("Status.Poison", "Status.PsiBoost", "Status.5"..., or one
    // from Icons.Add). Throws ArgumentException for an id that is empty or has '.', ':', '\', '/' or spaces.
    public static ModStatus Add(WorksMod mod, string id, string name, string description, string icon, params StatBonus[] bonuses)
    {
        UnderRailWorks.Internal.ModIds.CheckContentId("status", id);
        ModScope.Leaves(mod.Id, "status effects");
        var s = new ModStatus { Owner = mod, Mod = mod.Id, Id = id, Name = name, Description = description, Icon = icon, Bonuses = bonuses ?? new StatBonus[0] };
        UnderRailWorks.Internal.ModStatusStore.Types[s.Code] = s;
        UnderRailWorks.Internal.ModStatusStore.Use();
        return s;
    }

    static Dictionary<string, ConstructorInfo> registry;

    // Every status effect code Works can create (built on first use, from the game's effect types), then the codes of
    // the ModStatuses mods added.
    public static IList<string> Codes { get { return Registry.Keys.OrderBy(c => c).Concat(UnderRailWorks.Internal.ModStatusStore.Types.Keys.OrderBy(c => c, StringComparer.Ordinal)).ToList(); } }
    // Works can create an effect with this code (one of Codes; a stock code in any case, a ModStatus's exactly).
    public static bool Exists(string code) { return code != null && (Registry.ContainsKey(code) || UnderRailWorks.Internal.ModStatusStore.Types.ContainsKey(code)); }

    // Applies a fresh instance of an effect (by code) as the game's own effect application does, with the
    // effect's own stacks. turns: its duration (0: the effect's own; for a ModStatus, permanent). refresh: also
    // re-apply over one already on that the game wouldn't refresh. Stock effects are saved with the character; a
    // ModStatus code works too (see the overload with stacks).
    public static ApplyResult Apply(Character c, string code, double turns = 0, bool refresh = false) { return Apply(c, code, turns, 0, refresh); }

    // The same with stacks: the stacks this application brings (0 or less: the effect's own, 1 for a ModStatus). The
    // game's stacking rules apply, by the effect's kind of stacking. Most effects (one per code, or one per
    // code and origin) replace the one already on: it must be refreshable, or refresh given (else Refused); a stronger
    // one on stays (WeakerThanExisting); a stackable one adds the old stacks on to these; the stacks are capped at the
    // effect's maximum (AppliedAtMaxStacks); and it keeps the longer of the two times left, or the old time left for
    // an effect that doesn't refresh its duration. Effects of the game's third kind are added beside the ones on, as
    // they are, with no check and no cap. code may be a ModStatus's
    // code ("mod:<mod id>:<id>"; ModStatus.Code): turns 0 makes it permanent, its stacks are capped at ModStatus.MaxStacks,
    // and it never reaches the save file (Works keeps it, as for ModStatus.Apply). StatusEffects.Applying can change
    // or refuse it. UnknownCode: no such code; NotACharacter: c is null or has no stats. ModStatus.Apply is the intent-level way for a
    // mod's own status (it replaces the one on instead of stacking).
    public static ApplyResult Apply(Character c, string code, double turns, int stacks, bool refresh = false)
    {
        if (c == null || !c.HasStats) return ApplyResult.NotACharacter;
        if (code == null) return ApplyResult.UnknownCode;
        ModStatus mod;
        if (UnderRailWorks.Internal.ModStatusStore.Types.TryGetValue(code, out mod))
            return Result(UnderRailWorks.Internal.ModStatusStore.Apply(mod, c, Math.Max(0, turns) * 5000.0, Math.Max(1, stacks), refresh));
        ConstructorInfo ctor;
        if (!Registry.TryGetValue(code, out ctor)) return ApplyResult.UnknownCode;
        var effect = (els)ctor.Invoke(ctor.GetParameters().Length == 0 ? new object[0] : new object[] { (int)(turns * 5000) });
        if (turns > 0) SetDuration(effect, (int)(turns * 5000));
        if (stacks > 0) effect.Stacks = stacks;
        return Result(c.Effects.a(effect, refresh, false, false));
    }

    internal static ApplyResult Result(ea4? r) { return r == null ? ApplyResult.UnknownCode : r == ea4.a ? ApplyResult.Applied : r == ea4.c ? ApplyResult.AppliedAtMaxStacks : r == ea4.b ? ApplyResult.WeakerThanExisting : ApplyResult.Refused; }

    static readonly PropertyInfo DurationProperty = typeof(els).GetProperty("Duration");
    static void SetDuration(els e, int ms) { var set = DurationProperty.GetSetMethod(true); if (set != null) set.Invoke(e, new object[] { ms }); }

    static Dictionary<string, ConstructorInfo> Registry
    {
        get
        {
            if (registry != null) return registry;
            var found = new Dictionary<string, ConstructorInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in typeof(els).Assembly.GetTypes().Where(t => typeof(els).IsAssignableFrom(t) && !t.IsAbstract))
            {
                var ctor = t.GetConstructor(Type.EmptyTypes) ?? t.GetConstructor(new[] { typeof(int) });
                if (ctor == null) continue;
                try
                {
                    var e = (els)ctor.Invoke(ctor.GetParameters().Length == 0 ? new object[0] : new object[] { 5000 });
                    if (!string.IsNullOrEmpty(e.Code) && !found.ContainsKey(e.Code)) found[e.Code] = ctor;
                }
                catch { }
            }
            Log.Write("effects: " + found.Count + " status effect codes");
            return registry = found;
        }
    }
}

// The Harmony hooks behind this file.
static class HudHooks
{
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(HudHooks).GetMethod(n, any));
        harmony.Patch(typeof(ci3).GetMethod("a", any, null, new[] { typeof(bool) }, null), postfix: m("Toggled"));
        harmony.Patch(typeof(dvp).GetMethod("aqd", any, null, new[] { typeof(efk) }, null), postfix: m("Markup"));
        harmony.Patch(typeof(b6o).GetMethod("d", any, null, Type.EmptyTypes, null), postfix: m("SellFactorHook"));
        harmony.Patch(typeof(b6o).GetMethod("h", any, null, new[] { typeof(object), typeof(b25) }, null), prefix: m("DealStarting"), postfix: m("DealDone"));
    }
    // b6o.h: the Trade button, before the deal (Trade.Dealing may cancel it).
    static bool DealStarting(b6o __instance, ref bool __state) { try { __state = Trade.RaiseDealing(__instance); } catch (Exception ex) { Log.Warn("trade: " + ex.Message); __state = true; } return __state; }
    // b6o.h: the Trade button's deal, done (offers moved).
    static void DealDone(bool __state) { if (!__state) return; try { Trade.RaiseDealt(); } catch (Exception ex) { Log.Warn("trade: " + ex.Message); } }

    static void Toggled(bool __0) { try { Hud.Toggled(__0); } catch (Exception ex) { Log.Warn("hud: " + ex.Message); } }
    static void Markup(dvp __instance, ref float __result) { try { __result = Prices.Buy(__instance, __result); } catch (Exception ex) { Log.Warn("prices: " + ex.Message); } }
    static void SellFactorHook(ref float __result) { try { __result = Prices.Sell(__result); } catch (Exception ex) { Log.Warn("prices: " + ex.Message); } }
}
}
