// UnderRailWorks: more UI pieces built on Works' own drawing (Ui.Custom): pictures, tooltips on any element, scrolling
// lists, sliders and choice buttons, in the game's orange-on-black look. They live in any panel or window like the
// game's controls.
//   Ui.Add(win, Ui.Image(Assets.Texture(this, "art/map.png"), 200, 120), 10, win.Top);
//   Ui.Tooltip(button, "Saves what you wear.");
//   var list = Ui.List(300, 200, 20); list.Items = names; list.Selected.Add(this, e => ... e.Selection ...);
//   var s = Ui.Slider(200, 0, 100, 50); s.Changed.Add(this, e => ... e.Value ...);
//   var c = Ui.Choice(160, new[] { "Easy", "Normal", "Hard" }, 1); c.Changed.Add(this, e => ... e.Index ...);
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Rows of text with buttons at their right end, in an area of a panel or window (a list of sets, merchants...):
    // Clear and Add again whenever the content changes; the panel itself stays (rebuilding a window mid-click loses
    // the click).
    //   rows = UiRows.In(win, 10, win.Top + 4, 440, 28);
    //   rows.Clear(); foreach (var m in merchants) rows.Add(m.Name, null, UiRows.Button("Trade", () => Trade.Open(m)));
    public sealed class UiRows
    {
        readonly UiElement parent; readonly int x, y, width, height;
        readonly List<UiElement> made = new List<UiElement>();
        // The rows added since the last Clear.
        public int Count { get; private set; }
        UiRows(UiElement parent, int x, int y, int width, int height) { this.parent = parent; this.x = x; this.y = y; this.width = width; this.height = height; Bottom = y; }
        // Rows in parent from x, y down, width wide (interface units), each at least rowHeight high. Nothing is added
        // until Add.
        public static UiRows In(UiElement parent, int x, int y, int width, int rowHeight) { return new UiRows(parent, x, y, width, rowHeight); }

        // A button at the end of a UiRows row, made with UiRows.Button.
        public sealed class RowButton { internal RowButton() { } internal string Text; internal Action Click; }
        // A button for Add: the game's button (Ui.Button) with that text, running click.
        public static RowButton Button(string text, Action click) { return new RowButton { Text = text, Click = click }; }

        // Removes every row it added; the next row goes at the top again.
        public void Clear() { foreach (var e in made) Ui.Remove(e); made.Clear(); Count = 0; Bottom = y; }

        // Where the next row goes (rows are at least rowHeight high, taller when a button or the text needs it: the
        // game's buttons grow with the interface size).
        public int Bottom { get; private set; }

        // A row: its text (cut to what's left of the buttons) in colour (null: the body colour), buttons right-aligned.
        public void Add(string text, Color? color = null, params RowButton[] buttons)
        {
            if (Count == 0) Bottom = y;
            int top = Bottom, right = x + width, tallest = Ui.LineHeight + 4;
            var added = new List<UiElement>();
            foreach (var b in (buttons ?? new RowButton[0]).Reverse())
            {
                if (b == null) continue;
                var button = Ui.Button(b.Text, b.Click);
                right -= button.Width;
                Ui.Add(parent, button, right, top);
                made.Add(button); added.Add(button);
                tallest = Math.Max(tallest, button.Height);
                right -= 8;
            }
            int rowHeight = Math.Max(height, tallest + 4);
            var label = Ui.Label(text ?? "", Math.Max(20, right - x));
            Ui.SetColor(label, color ?? Look.Text);
            Ui.Add(parent, label, x, top + (rowHeight - label.Height) / 2);
            foreach (var bt in added) Ui.Move(bt, bt.X, top + (rowHeight - bt.Height) / 2);
            made.Add(label);
            Count++;
            Bottom = top + rowHeight;
        }
    }

    static class Look
    {
        internal static readonly Color Orange = new Color(181, 92, 0), Light = new Color(230, 160, 60), Text = new Color(215, 215, 205), Dark = new Color(12, 12, 12, 225), Hot = new Color(90, 50, 10);
    }

    // A scrolling list of text rows (Ui.List): the wheel scrolls, a click selects.
    public sealed class UiList
    { internal UiList() { }
        internal UiElement Element;
        // The list's element, to add to a panel (Ui.Add) or give a tooltip.
        public UiElement View { get { return Element; } }
        // The rows' texts (a row too wide ends in "..."); set a new list or change this one, drawn from the next frame.
        public IList<string> Items { get; set; } = new List<string>();
        // Optional: each row's text colour (same order as Items; missing ones in the usual colour).
        public IList<Color> ItemColors { get; set; }
        // The selected row's index, -1 for none; setting it doesn't raise Selected.
        public int Selection { get; set; } = -1;
        // The index of the top row shown (the wheel scrolls it 3 rows a notch; kept so the last row ends the list).
        public int First { get; set; }
        internal int RowHeight;
        // Internal: draws a row's contents itself (index, the row's rectangle, its colour) instead of its text; the list still draws the highlight, scrolls and selects.
        internal Action<UiCanvas, int, Rectangle, Color> DrawRow;
        internal bool Separators;     // a thin line between consecutive rows
        // The player clicked a row: ListSelect.Selection is the row's index (List: this list). Add handlers with
        // Selected.Add(this, ...).
        public Hook<Action<ListSelect>> Selected { get { return selected ?? (selected = new Hook<Action<ListSelect>>("UiList.Selected", null, false)); } }
        Hook<Action<ListSelect>> selected;
        internal void Select(int i) { Selection = i; if (selected != null && selected.Any) { var e = new ListSelect { List = this, Selection = i }; selected.Run(h => h(e)); } }
    }

    // Arguments of UiList.Selected: the row the player clicked.
    public sealed class ListSelect
    {
        internal ListSelect() { }
        // The list.
        public UiList List { get; internal set; }
        // The clicked row's index (the list's Selection when the handlers started).
        public int Selection { get; internal set; }
    }

    // A slider for a number between Min and Max, in steps (Ui.Slider).
    public sealed class UiSlider
    { internal UiSlider() { }
        internal UiElement Element;
        // The slider's element, to add to a panel (Ui.Add) or give a tooltip.
        public UiElement View { get { return Element; } }
        // The lowest value.
        public double Min { get; internal set; }
        // The highest value.
        public double Max { get; internal set; }
        // The values the player can pick are Min + whole steps (default 1; 0: any); a Step of 1 or more shows the value
        // without decimals (else up to 2).
        public double Step { get; set; } = 1;
        // The value shown. Setting it isn't checked against Min, Max or Step and doesn't raise Changed.
        public double Value { get; set; }
        // The player moved it to a new value (kept in Min..Max, on a step): SliderChange.Value (Slider: this slider).
        public Hook<Action<SliderChange>> Changed { get { return changed ?? (changed = new Hook<Action<SliderChange>>("UiSlider.Changed", null, false)); } }
        Hook<Action<SliderChange>> changed;
        internal bool Dragging;
        internal Rectangle Track;     // where the handle moves, as last drawn (the value's text is right of it)
        internal void Set(double v)
        {
            v = Math.Max(Min, Math.Min(Max, Step > 0 ? Math.Round((v - Min) / Step) * Step + Min : v));
            if (v == Value) return;
            Value = v; if (changed != null && changed.Any) { var e = new SliderChange { Slider = this, Value = v }; changed.Run(h => h(e)); }
        }
    }

    // Arguments of UiSlider.Changed: the value the player moved the slider to.
    public sealed class SliderChange
    {
        internal SliderChange() { }
        // The slider.
        public UiSlider Slider { get; internal set; }
        // Its new value (the slider's Value when the handlers started).
        public double Value { get; internal set; }
    }

    // An element (a window or panel) the player can move by dragging a part of it (Ui.Draggable): the intent-level
    // way; UiDrag is the low-level one it is built on, for a drag a mod starts and updates itself. A mod's UiWindow
    // drags by its title bar without it; made Draggable, its UiDraggable takes over (Handle, Keep, Moved), and where
    // the player leaves it is still remembered.
    public sealed class UiDraggable
    { internal UiDraggable() { }
        // The element that moves.
        public UiElement Element { get; internal set; }
        // The part to grab, in the element's own coordinates. null (the default): a window's title bar (UiWindow, or a
        // game window from Windows.OpenWindows given its TitleHeight with TitleBar) less the close button's square at
        // its right end; anything else is grabbed anywhere.
        public Rectangle? Handle { get; set; }
        // Where the element may go: gets it and the wanted top-left (in its parent), returns the allowed one. null
        // (the default): at least Ui.S(60) pixels of its width and all of its handle's height stay inside its parent.
        public Func<UiElement, Point, Point> Keep { get; set; }
        // A left or right press anywhere on the element brings it in front of the elements beside it (default true).
        public bool ToFront { get; set; } = true;
        // False: it can't be dragged for now (it still comes to the front when ToFront).
        public bool Enabled { get; set; } = true;
        // True while the player drags it.
        public bool Dragging { get { return drag != null; } }
        // A drag that moved it has ended (the left button is up): PanelMove.From, To (its top-left in its parent before
        // and after), Draggable (this). Runs for the player's drags only, not for Ui.Move.
        public Hook<Action<PanelMove>> Moved { get { return moved ?? (moved = new Hook<Action<PanelMove>>("UiDraggable.Moved", null, false)); } }
        // Sets Handle to the top titleHeight units of the element less a square of that size at its right end (where a
        // window's close button is): the title bar of a game window (OpenWindow.TitleHeight). Returns this.
        public UiDraggable TitleBar(int titleHeight) { Handle = new Rectangle(0, 0, Math.Max(0, Element.Width - titleHeight), titleHeight); return this; }
        Hook<Action<PanelMove>> moved;
        internal UiDrag drag;
        internal Point from;
        internal Rectangle HandleNow()
        {
            if (Handle.HasValue) return Handle.Value;
            var w = Element as UiWindow;
            if (w != null) return new Rectangle(0, 0, Math.Max(0, Element.Width - w.TitleHeight), w.TitleHeight);
            return new Rectangle(0, 0, Element.Width, Element.Height);
        }
        internal Point DefaultKeep(UiElement e, Point at)
        {
            var parent = e.Control.Parent;
            if (parent == null) return at;
            int pw = UnderRailWorks.Internal.UnderrailDropdownScroll.W(parent.Size), ph = UnderRailWorks.Internal.UnderrailDropdownScroll.H(parent.Size);
            int reach = Math.Min(e.Width, Ui.S(60)), handle = Math.Max(1, HandleNow().Bottom);
            return new Point(Math.Max(reach - e.Width, Math.Min(pw - reach, at.X)), Math.Max(0, Math.Min(ph - handle, at.Y)));
        }
        internal void Ended()
        {
            bool movedNow = drag != null && drag.Moved;
            drag = null;
            var to = new Point(Element.X, Element.Y);
            var window = Element as UiWindow;
            if (movedNow && window != null) UiWindows.Remember(window);     // a mod window opens where it was left, as when Works drags it
            if (!movedNow || to == from || moved == null || !moved.Any) return;
            var e = new PanelMove { Draggable = this, From = from, To = to };
            moved.Run(h => h(e));
        }
    }

    // Arguments of UiDraggable.Moved: where the player dragged the element from and to.
    public sealed class PanelMove
    {
        internal PanelMove() { }
        // The draggable element.
        public UiDraggable Draggable { get; internal set; }
        // Its top-left (in its parent) before the drag.
        public Point From { get; internal set; }
        // Its top-left after it (the element's position when the handlers started).
        public Point To { get; internal set; }
    }

    // A button that steps through options on click (Ui.Choice); Index is the one shown.
    public sealed class UiChoice
    { internal UiChoice() { }
        internal UiElement Element;
        // The choice's element, to add to a panel (Ui.Add) or give a tooltip.
        public UiElement View { get { return Element; } }
        // The options it steps through.
        public IList<string> Options { get; internal set; }
        // The option shown; setting it doesn't raise Changed.
        public int Index { get; set; }
        // The player clicked it to another option: ChoiceChange.Index, the new one (Choice: this choice).
        public Hook<Action<ChoiceChange>> Changed { get { return changed ?? (changed = new Hook<Action<ChoiceChange>>("UiChoice.Changed", null, false)); } }
        Hook<Action<ChoiceChange>> changed;
        internal void Next(int step) { if (Options.Count == 0) return; Index = ((Index + step) % Options.Count + Options.Count) % Options.Count; if (changed != null && changed.Any) { var e = new ChoiceChange { Choice = this, Index = Index }; changed.Run(h => h(e)); } }
    }

    // Arguments of UiChoice.Changed: the option the player clicked to.
    public sealed class ChoiceChange
    {
        internal ChoiceChange() { }
        // The choice.
        public UiChoice Choice { get; internal set; }
        // The option now shown (the choice's Index when the handlers started).
        public int Index { get; internal set; }
    }

    public static partial class Ui
    {
        // A picture scaled into width x height (null texture: nothing drawn).
        public static UiElement Image(Texture2D texture, int width, int height)
        {
            return Custom(width, height, c => { if (texture != null && !texture.IsDisposed) c.DrawTexture(texture, c.Bounds, Color.White); });
        }

        // Text shown next to the mouse once it has rested on element for half a second; set again to change it, null
        // for none.
        public static void Tooltip(UiElement element, string text) { Widgets.SetTooltip(element, text); }

        // A scrolling list of text rows: the mouse wheel scrolls, a click selects.
        // rowHeight 0: a line of text and a little room (Ui.LineHeight + 4).
        public static UiList List(int width, int height, int rowHeight = 0)
        {
            var l = new UiList { RowHeight = rowHeight > 0 ? rowHeight : Ui.LineHeight + 4 };
            l.Element = Custom(width, height, c =>
            {
                var b = c.Bounds;
                c.Fill(b, Look.Dark); c.Frame(b, Look.Orange);
                int rows = Math.Max(1, (b.Height - 4) / l.RowHeight);
                l.First = Math.Max(0, Math.Min(l.First, Math.Max(0, l.Items.Count - rows)));
                var m = Input.Mouse;
                for (int i = 0; i < rows && l.First + i < l.Items.Count; i++)
                {
                    var r = new Rectangle(b.X + 2, b.Y + 2 + i * l.RowHeight, b.Width - 10, l.RowHeight);
                    int index = l.First + i;
                    if (l.Separators && index < l.Items.Count - 1)     // under the highlight, at the row's bottom edge
                        c.Fill(new Rectangle(r.X + Ui.S(6), r.Bottom - Math.Max(1, Ui.S(1)), r.Width - 2 * Ui.S(6), Math.Max(1, Ui.S(1))), Look.Orange * 0.3f);
                    if (index == l.Selection) c.Fill(r, Look.Orange * 0.6f);
                    else if (Ui.IsHot(l.Element) && r.Contains(m)) c.Fill(r, Look.Hot);
                    var rowColor = l.ItemColors != null && index < l.ItemColors.Count ? l.ItemColors[index] : Look.Text;
                    if (l.DrawRow != null) l.DrawRow(c, index, r, rowColor);
                    else c.Text(Fit(l.Items[index], r.Width - 8), r.X + 4, r.Y + Math.Max(0, (l.RowHeight - Ui.LineHeight) / 2), rowColor);
                }
                if (l.Items.Count > rows)
                {
                    int track = b.Height - 4, thumb = Math.Max(10, track * rows / l.Items.Count);
                    int y = b.Y + 2 + (track - thumb) * l.First / Math.Max(1, l.Items.Count - rows);
                    c.Fill(new Rectangle(b.Right - 6, y, 4, thumb), Look.Light);
                }
            });
            Widgets.Lists.Add(new WeakReference(l));
            return l;
        }

        // Text cut to fit a width, ending in "..." (a list row never draws past its list).
        static readonly Dictionary<string, string> fitted = new Dictionary<string, string>();
        static string Fit(string text, int width)
        {
            if (string.IsNullOrEmpty(text) || Ui.TextWidth(text) <= width) return text;
            string key = width + "|" + text, cut;
            if (fitted.TryGetValue(key, out cut)) return cut;
            int n = text.Length;
            while (n > 0 && Ui.TextWidth(text.Substring(0, n) + "...") > width) n--;
            cut = text.Substring(0, n).TrimEnd() + "...";
            if (fitted.Count > 2000) fitted.Clear();
            return fitted[key] = cut;
        }

        // A slider from min to max (drag or click; the value is drawn on it).
        public static UiSlider Slider(int width, double min, double max, double value)
        {
            var s = new UiSlider { Min = min, Max = max, Value = value };
            // Sized for the interface (a line of text high at least); the value is written inside, right of the track.
            s.Element = Custom(width, Math.Max(Ui.S(22), Ui.LineHeight + 4), c =>
            {
                var b = c.Bounds;
                string fmt = s.Step >= 1 ? "0" : "0.##";
                var t = s.Value.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);
                int textW = Math.Max(Ui.TextWidth(s.Max.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)), Ui.TextWidth(s.Min.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)));
                int hw = Math.Max(6, Ui.S(10)), th = Math.Max(2, Ui.S(4));
                var track = new Rectangle(b.X, b.Y, Math.Max(hw + 2, b.Width - textW - Ui.S(8)), b.Height);
                s.Track = track;
                c.Fill(new Rectangle(track.X, track.Center.Y - th / 2, track.Width, th), Look.Hot);
                double f = s.Max > s.Min ? (s.Value - s.Min) / (s.Max - s.Min) : 0;
                int x = track.X + (int)Math.Round(f * (track.Width - hw));
                c.Fill(new Rectangle(track.X, track.Center.Y - th / 2, x - track.X + hw / 2, th), Look.Orange);
                c.Fill(new Rectangle(x, b.Y + 2, hw, b.Height - 4), Ui.IsHot(s.Element) || s.Dragging ? Look.Light : Look.Orange);
                c.Text(t, b.Right - Ui.TextWidth(t), b.Y + (b.Height - Ui.LineHeight) / 2, Look.Text);
            });
            Widgets.Sliders.Add(new WeakReference(s));
            return s;
        }

        // A small button of any size drawn in the game's colours (Ui.Button is the game's own, at its own sizes); click
        // runs when the left button goes down on it. Built on Ui.Custom with a click.
        public static UiElement SmallButton(string text, int width, int height, Action click)
        {
            UiElement e = null;
            e = Custom(width, height, c =>
            {
                var b = c.Bounds; bool hot = Ui.IsHot(e);
                c.Fill(b, hot ? Look.Hot : Look.Dark); c.Frame(b, hot ? Look.Light : Look.Orange);
                c.Text(text, b.X + (b.Width - Ui.TextWidth(text)) / 2, b.Y + (b.Height - Ui.LineHeight) / 2, Look.Light);
            });
            if (click != null) Widgets.AddClick(e, at => click(), click);
            return e;
        }

        // A button that steps through options on click (right-click: back): the low-level pick-one widget, in Works'
        // own look, for a mod's own window or a page row (SettingsPage.Row). The settings and new-game pages' Choice
        // rows (SettingsPage.Choice, NewGamePage.Choice) are the game's styled dropdown instead, and keep a value string.
        public static UiChoice Choice(int width, IList<string> options, int index = 0)
        {
            var ch = new UiChoice { Options = options ?? new List<string>(), Index = index };
            ch.Element = Custom(width, Ui.LineHeight + 8, c =>
            {
                var b = c.Bounds; bool hot = Ui.IsHot(ch.Element);
                c.Fill(b, hot ? Look.Hot : Look.Dark); c.Frame(b, Look.Orange);
                var t = ch.Options.Count == 0 ? "" : "< " + ch.Options[Math.Max(0, Math.Min(ch.Index, ch.Options.Count - 1))] + " >";
                c.Text(t, b.X + (b.Width - Ui.TextWidth(t)) / 2, b.Y + (b.Height - Ui.LineHeight) / 2, Look.Light);
            });
            Widgets.Choices.Add(new WeakReference(ch));
            return ch;
        }

        // Lets the player move element (a mod's window or panel, or one of the game's) by dragging it: by a window's title
        // bar, anything else anywhere (UiDraggable.Handle to change it), kept reachable inside its parent
        // (UiDraggable.Keep), brought to the front when pressed (UiDraggable.ToFront); UiDraggable.Moved after each
        // drag. The same element asked again gets the same UiDraggable. Held as long as the element is: nothing to
        // remove (Enabled = false stops it).
        public static UiDraggable Draggable(UiElement element)
        {
            if (element == null) throw new ArgumentNullException("element");
            foreach (var w in Widgets.Draggables) { var d = w.Target as UiDraggable; if (d != null && d.Element == element) return d; }
            var made = new UiDraggable { Element = element };
            Widgets.Draggables.Add(new WeakReference(made));
            Widgets.Keep(element, made);
            return made;
        }
    }
}

namespace UnderRailWorks.Internal
{
    static class Widgets
    {
        // Tooltips by element, held weakly: an element off screen for now (built ahead, a scrolled-away row) keeps its
        // tooltip; one nothing refers to any more goes with it.
        sealed class Tip { public string Text; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UiElement, Tip> Tips = new System.Runtime.CompilerServices.ConditionalWeakTable<UiElement, Tip>();
        static readonly List<WeakReference> TipElements = new List<WeakReference>();
        internal static void SetTooltip(UiElement e, string text)
        {
            if (e == null) return;
            Tip t;
            if (Tips.TryGetValue(e, out t)) { t.Text = text; return; }
            Tips.Add(e, new Tip { Text = text });
            TipElements.Add(new WeakReference(e));
        }
        internal static readonly List<WeakReference> Lists = new List<WeakReference>(), Sliders = new List<WeakReference>(), Choices = new List<WeakReference>(), Draggables = new List<WeakReference>();
        // A draggable lives as long as its element (the mod keeps the element, not necessarily the UiDraggable).
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UiElement, UiDraggable> DraggableOf = new System.Runtime.CompilerServices.ConditionalWeakTable<UiElement, UiDraggable>();
        internal static void Keep(UiElement e, UiDraggable d) { DraggableOf.Remove(e); DraggableOf.Add(e, d); }
        internal static bool IsDraggable(UiElement e) { UiDraggable d; return e != null && DraggableOf.TryGetValue(e, out d); }

        // The press goes to a draggable only when nothing shown beside it, in front of it, takes the mouse there (a game
        // window over it, say), by the game's own test (euz.iz: Works' overlays and other pass-through elements don't).
        static bool InFront(UiElement e, Point m)
        {
            var state = new Microsoft.Xna.Framework.Input.MouseState(m.X, m.Y, 0, Microsoft.Xna.Framework.Input.ButtonState.Released, Microsoft.Xna.Framework.Input.ButtonState.Released,
                Microsoft.Xna.Framework.Input.ButtonState.Released, Microsoft.Xna.Framework.Input.ButtonState.Released, Microsoft.Xna.Framework.Input.ButtonState.Released);
            for (euz c = e.Control; c != null && c.Parent != null; c = c.Parent)
            {
                var siblings = c.Parent.Controls.Cast<euz>().ToList();
                for (int i = siblings.IndexOf(c) + 1; i > 0 && i < siblings.Count; i++)
                    if (siblings[i].Visible && siblings[i].iz(state)) return false;
            }
            return true;
        }

        static void TickDraggables(Point m)
        {
            bool left = Input.MousePressed(MouseButton.Left), right = Input.MousePressed(MouseButton.Right);
            foreach (var w in Draggables.ToList())
            {
                var d = w.Target as UiDraggable;
                if (d == null) { Draggables.Remove(w); continue; }
                if (!Live(d.Element)) { if (d.drag != null) d.drag = null; continue; }
                if (d.drag != null)
                {
                    bool held;
                    try { held = d.drag.Update(); } catch (Exception ex) { Log.Write("ui: drag: " + ex.Message); held = false; }
                    if (!held) d.Ended();
                    continue;
                }
                if ((!left && !right) || !d.Element.Bounds.Contains(m) || !InFront(d.Element, m)) continue;
                if (d.ToFront) Ui.ToFront(d.Element);
                if (!left || !d.Enabled) continue;
                var b = d.Element.Bounds; var h = d.HandleNow();
                if (!new Rectangle(b.X + h.X, b.Y + h.Y, h.Width, h.Height).Contains(m)) continue;
                d.from = new Point(d.Element.X, d.Element.Y);
                d.drag = UiDrag.Begin(d.Element);
                var keep = d.Keep;
                d.drag.Keep = keep ?? d.DefaultKeep;
            }
        }
        // Elements that take clicks (Ui.Custom with a click), held weakly; code: the mod's own delegate, which tells
        // whose code runs and whose error it is.
        sealed class Click { public WeakReference Element; public Action<Point> Run; public Delegate Code; }
        static readonly List<Click> Clicks = new List<Click>();
        internal static void AddClick(UiElement e, Action<Point> run, Delegate code) { Clicks.Add(new Click { Element = new WeakReference(e), Run = run, Code = code }); }
        static UiElement tipFor, tipPanel;
        static double hovered;

        static bool Live(UiElement e) { return e != null && Ui.IsShown(e); }

        internal static void Tick(double seconds)
        {
            var m = Input.Mouse;
            foreach (var w in Lists.ToList()) { var l = w.Target as UiList; if (l == null) { Lists.Remove(w); continue; } if (!Ui.IsHot(l.Element)) continue; var b = l.Element.Bounds;
                if (Input.Wheel != 0) l.First = Math.Max(0, l.First - Input.Wheel * 3);
                if (Input.MousePressed(MouseButton.Left)) { int row = (m.Y - b.Y - 2) / l.RowHeight, i = l.First + row; if (row >= 0 && row < Math.Max(1, (b.Height - 4) / l.RowHeight) && i < l.Items.Count) l.Select(i); } }     // only rows that are drawn
            foreach (var w in Sliders.ToList()) { var s = w.Target as UiSlider; if (s == null) { Sliders.Remove(w); continue; } if (!Live(s.Element)) { s.Dragging = false; continue; } var b = s.Element.Bounds;
                if (Input.MousePressed(MouseButton.Left) && Ui.IsHot(s.Element)) s.Dragging = true;
                if (s.Dragging) { var tr = s.Track.Width > 0 ? s.Track : b; int hw = Math.Max(6, Ui.S(10));
                    s.Set(s.Min + (s.Max - s.Min) * Math.Max(0, Math.Min(1, (m.X - tr.X - hw / 2) / (double)Math.Max(1, tr.Width - hw)))); if (!Input.MouseDown(MouseButton.Left)) s.Dragging = false; } }
            TickDraggables(m);
            foreach (var w in Choices.ToList()) { var c = w.Target as UiChoice; if (c == null) { Choices.Remove(w); continue; } if (!Ui.IsHot(c.Element)) continue;
                if (Input.MousePressed(MouseButton.Left)) c.Next(1); else if (Input.MousePressed(MouseButton.Right)) c.Next(-1); }
            if (Input.MousePressed(MouseButton.Left))
                foreach (var k in Clicks.ToList())
                {
                    var b = k.Element.Target as UiElement;
                    if (b == null) { Clicks.Remove(k); continue; }
                    if (!Ui.IsHot(b)) continue;
                    var bounds = b.Bounds; var at = new Point(m.X - bounds.X, m.Y - bounds.Y);
                    try { ModScope.As(null, k.Code, () => k.Run(at)); } catch (Exception ex) { var mod = ModErrors.ModOf(k.Code.Method.DeclaringType); if (mod != null) ModErrors.Report(mod, "a click", ex); else Log.Write("ui: click: " + ex.Message); }
                    break;     // one element per press: a click that moves rows (a section folding open) mustn't reach the one now under the mouse
                }
            Tooltip(seconds, m);
        }

        static void Tooltip(double seconds, Point m)
        {
            UiElement over = null;
            // Elements no longer under a live screen are dropped (closed windows, old HUDs): nothing keeps them alive.
            TipElements.RemoveAll(r => !r.IsAlive);
            foreach (var r in TipElements.ToList()) { var e = r.Target as UiElement; if (e == null || !Attached(e)) continue; Tip t; if (Tips.TryGetValue(e, out t) && t.Text != null && Ui.IsHot(e)) over = e; }
            if (over != tipFor) { tipFor = over; hovered = 0; Hide(); }
            if (over == null) return;
            hovered += seconds;
            if (hovered < 0.5 || tipPanel != null) return;
            var root = TipRoot(over);
            if (root == null) return;
            Tip tip; if (!Tips.TryGetValue(over, out tip) || tip.Text == null) return;
            var lines = Ui.Wrap(tip.Text, Ui.S(320));
            int lh = Ui.LineHeight, w = Math.Min(Ui.S(340), lines.Max(l => Ui.TextWidth(l)) + 16), h = 8 + lines.Count * lh;
            tipPanel = Ui.Custom(w, h, c => { c.Fill(c.Bounds, new Color(8, 8, 8, 235)); c.Frame(c.Bounds, Look.Orange); for (int i = 0; i < lines.Count; i++) c.Text(lines[i], c.Bounds.X + 8, c.Bounds.Y + 4 + i * lh, Look.Text); });
            int x = Math.Min(root.Width - w - 4, m.X + 16), y = Math.Min(root.Height - h - 4, m.Y + 20);
            Ui.Add(root, tipPanel, Math.Max(0, x), Math.Max(0, y));
            // The element is showing (it's hot): so is its tip, also while the game hides the HUD's parts (the Escape
            // menu's rows are on the in-game screen with them, and Ui.Add hides what goes there while the HUD is hidden).
            tipPanel.Control.Visible = true;
        }

        // Where an element's tooltip goes: the in-game screen for its elements (the HUD's, the Escape menu's rows), the
        // Options window for its own, else the screen the element is on (the main menu's buttons).
        static UiElement TipRoot(UiElement e)
        {
            euz top = null;
            for (euz c = e.Control; c != null; c = c.Parent)
            {
                if (c == (euz)Hud.Current) return UnderRailWorks.Hud.Root;
                if (c == (euz)UiHooks.CurrentOptions) return UiElement.Of(UiHooks.CurrentOptions);
                top = c;
            }
            return top != null && Ui.IsScreen(top) ? UiElement.Of(top) : UnderRailWorks.Hud.Root;
        }

        static bool Attached(UiElement e)
        {
            for (euz c = e.Control; c != null; c = c.Parent) { if (c == (euz)Hud.Current || c == (euz)UiHooks.CurrentOptions) return true; if (c.Parent == null) return Ui.IsScreen(c); if (!Ui.InParent(c)) return false; }
            return false;
        }

        static void Hide() { if (tipPanel != null) Ui.Remove(tipPanel); tipPanel = null; }
        // Tests: the tooltip showing now.
        internal static string TipState()
        {
            Tip t; var text = tipFor != null && Tips.TryGetValue(tipFor, out t) ? t.Text : null;
            return (tipPanel == null ? "none shown" : "shown") + "; for " + (tipFor == null ? "nothing" : "\"" + (text ?? "").Replace("\n", " ") + "\" (shown " + Ui.IsShown(tipFor) + ", hot " + Ui.IsHot(tipFor) + ")") + (tipPanel != null ? "; panel shown " + Ui.IsShown(tipPanel) : "") + "; chain " + Chain(tipFor) + "; windows " + string.Join(", ", UiWindows.Open.Select(w => (w.Id ?? "?") + (w.IsOpen ? "" : "(closed)") + (tipFor != null && tipFor.Control.Parent == w.Control ? "*" : "")).ToArray());
        }
        static string Chain(UiElement e)
        {
            var parts = new List<string>();
            for (euz c = e == null ? null : e.Control; c != null; c = c.Parent) parts.Add(c.GetType().Name + (c.Visible ? "" : "(hidden)") + (c.Parent == null ? (Ui.IsScreen(c) ? "[screen]" : "[detached]") : Ui.InParent(c) ? "" : "(removed)"));
            return string.Join(" < ", parts.ToArray());
        }
    }
}
