// UnderRailWorks: more UI pieces built on Works' own drawing (Ui.Custom): pictures, tooltips on any element, scrolling
// lists, sliders and choice buttons, in the game's orange-on-black look. They live in any panel or window like the
// game's controls.
//   Ui.Add(win, Ui.Image(Assets.Texture(this, "art/map.png"), 200, 120), 10, win.Top);
//   Ui.Tooltip(button, "Saves what you wear.");
//   var list = Ui.List(300, 200, 20); list.Items = names; list.Selected += i => ...;
//   var s = Ui.Slider(200, 0, 100, 50); s.Changed += v => ...;
//   var c = Ui.Choice(160, new[] { "Easy", "Normal", "Hard" }, 1); c.Changed += i => ...;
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
        public void Add(string text, Color? colour = null, params RowButton[] buttons)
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
            Ui.SetColor(label, colour ?? Look.Text);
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
        // The player clicked a row: its index.
        public event Action<int> Selected;
        internal void Select(int i) { Selection = i; Widgets.Raise(Selected, i); }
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
        // The player moved it to a new value (kept in Min..Max, on a step).
        public event Action<double> Changed;
        internal bool Dragging;
        internal Rectangle Track;     // where the handle moves, as last drawn (the value's text is right of it)
        internal void Set(double v)
        {
            v = Math.Max(Min, Math.Min(Max, Step > 0 ? Math.Round((v - Min) / Step) * Step + Min : v));
            if (v == Value) return;
            Value = v; Widgets.Raise(Changed, v);
        }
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
        // The player clicked it to another option: the new Index.
        public event Action<int> Changed;
        internal void Next(int step) { if (Options.Count == 0) return; Index = ((Index + step) % Options.Count + Options.Count) % Options.Count; Widgets.Raise(Changed, Index); }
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
                    if (index == l.Selection) c.Fill(r, Look.Orange * 0.6f);
                    else if (Ui.IsHot(l.Element) && r.Contains(m)) c.Fill(r, Look.Hot);
                    c.Text(Fit(l.Items[index], r.Width - 8), r.X + 4, r.Y + Math.Max(0, (l.RowHeight - Ui.LineHeight) / 2), l.ItemColors != null && index < l.ItemColors.Count ? l.ItemColors[index] : Look.Text);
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

        // A button that steps through options on click (right-click: back).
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
        internal static readonly List<WeakReference> Lists = new List<WeakReference>(), Sliders = new List<WeakReference>(), Choices = new List<WeakReference>();
        // Elements that take clicks (Ui.Custom with a click), held weakly; code: the mod's own delegate, which tells
        // whose code runs and whose error it is.
        sealed class Click { public WeakReference Element; public Action<Point> Run; public Delegate Code; }
        static readonly List<Click> Clicks = new List<Click>();
        internal static void AddClick(UiElement e, Action<Point> run, Delegate code) { Clicks.Add(new Click { Element = new WeakReference(e), Run = run, Code = code }); }
        static UiElement tipFor, tipPanel;
        static double hovered;

        static bool Live(UiElement e) { return e != null && Ui.IsShown(e); }

        // A mod's handler failing doesn't stop the other widgets (or repeat every frame unnoticed).
        internal static void Raise<T>(Action<T> handler, T value)
        {
            if (handler == null) return;
            foreach (Action<T> h in handler.GetInvocationList())
                try { ModScope.As(null, h, () => h(value)); } catch (Exception ex) { var mod = ModErrors.ModOf(h.Method.DeclaringType); if (mod != null) ModErrors.Report(mod, "a widget's handler", ex); else Log.Write("ui: widget handler: " + ex.Message); }
        }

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
            var root = UnderRailWorks.Hud.Root ?? (UiHooks.CurrentOptions == null ? null : UiElement.Of(UiHooks.CurrentOptions));
            if (root == null) return;
            Tip tip; if (!Tips.TryGetValue(over, out tip) || tip.Text == null) return;
            var lines = Ui.Wrap(tip.Text, Ui.S(320));
            int lh = Ui.LineHeight, w = Math.Min(Ui.S(340), lines.Max(l => Ui.TextWidth(l)) + 16), h = 8 + lines.Count * lh;
            tipPanel = Ui.Custom(w, h, c => { c.Fill(c.Bounds, new Color(8, 8, 8, 235)); c.Frame(c.Bounds, Look.Orange); for (int i = 0; i < lines.Count; i++) c.Text(lines[i], c.Bounds.X + 8, c.Bounds.Y + 4 + i * lh, Look.Text); });
            int x = Math.Min(root.Width - w - 4, m.X + 16), y = Math.Min(root.Height - h - 4, m.Y + 20);
            Ui.Add(root, tipPanel, Math.Max(0, x), Math.Max(0, y));
        }

        static bool Attached(UiElement e)
        {
            for (euz c = e.Control; c != null; c = c.Parent) { if (c == (euz)Hud.Current || c == (euz)UiHooks.CurrentOptions) return true; if (c.Parent == null) return Ui.IsScreen(c); }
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
            for (euz c = e == null ? null : e.Control; c != null; c = c.Parent) parts.Add(c.GetType().Name + (c.Visible ? "" : "(hidden)") + (c.Parent == null ? (Ui.IsScreen(c) ? "[screen]" : "[detached]") : ""));
            return string.Join(" < ", parts.ToArray());
        }
    }
}
