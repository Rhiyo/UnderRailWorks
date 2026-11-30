// UnderRailWorks: the UI toolkit for mods (as tModLoader exposes Terraria's UIElement family). Mods build interface
// from the game's own controls, so it looks like the game and follows Works' interface scale and insets:
//   Ui.Label("text"), Ui.Button("text", onClick), Ui.TickBox(true), Ui.Panel(w, h) (the game's dark panel with a
//   border; holds other elements), Ui.Add(parent, element, x, y), Ui.Remove, Ui.Move, Ui.Resize, Ui.Show, Ui.SetText,
//   Ui.SetColor.
// Where to put it (the game builds these screens anew, e.g. the in-game screen after a load or a resolution change,
// so mods add their elements each time the event fires):
//   UiEvents.HudCreated(root)       the in-game screen (HUD and windows), root = its top control (ci3)
//   UiEvents.MainMenuCreated(root)  the main menu (a8k)
//   UiEvents.OptionsCreated(root)   the Options window (t1), after its tabs (and the Mods tab) are built
//   GameEvents.Update(seconds)      once per update, the time since the last one
//   Keys: Input.Pressed(Keys.F8)    true on the update the key went down (only while no text box has focus is up to
//                                   the mod; Input.Down for held keys)
//   Ui.Custom(w, h, canvas => ...)  an element the mod draws itself (textures, filled rectangles), clipped to nothing:
//                                   canvas.Bounds is where it is on screen; Ui.Custom(w, h, draw, at => ...) also
//                                   takes left clicks
// Elements are Works' handles (UiElement and subclasses), never the game's controls: a mod compiles without the game.
// Positions and sizes are in interface units (Works scales them to pixels).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

public static partial class Ui
{
    static readonly PropertyInfo ColorProperty = typeof(avo).GetProperty("Color");
    static readonly MethodInfo StyleButton = typeof(t1).GetMethod("a", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(dak), typeof(wj) }, null);
    // Mod text follows the interface size, as the game's own windows' text does (its notes field's font, wj.fo: C12sb on
    // Small, C16sb on Large, C22sb on Huge; Classic egg.am). Lay text out with Ui.LineHeight and Ui.TextWidth, and give
    // fixed sizes in Small's units through Ui.S (UI.md).
    static readonly FieldInfo ClassicTextFont = typeof(egg).GetField("am", BindingFlags.Static | BindingFlags.Public);
    internal static string TextFontName() { var theme = wj.a(); return theme == null || theme.c() ? ClassicTextFont.GetValue(null) as string : theme.fo; }
    // The height of a line of mod text (the text font's line spacing): rows, lists, tooltips.
    public static int LineHeight { get { var f = DefaultFontFace(); return f == null ? 16 : f.LineSpacing; } }
    // How much bigger the interface is than Small: the game's own factor for its sizes (wj.g4: Small 1, Large 1.5,
    // Huge 1.75; Classic 1). Design a mod's layout at Small and pass its sizes through S.
    public static float Scale { get { var theme = wj.a(); return theme == null || theme.c() ? 1f : theme.g4.Y; } }
    // A size given at Small, for the interface size in use: small * Scale, rounded.
    public static int S(int small) { return (int)Math.Round(small * Scale); }

    static readonly MethodInfo LabelFont = typeof(d7w).GetMethod("a", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
    static readonly MethodInfo NewTickBox = typeof(t1).GetMethod("b", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null);
    internal static readonly MethodInfo AbsoluteMethod = typeof(euz).GetMethod("at", Type.EmptyTypes);
    internal static readonly MethodInfo DrawRectMethod = typeof(ob).GetMethods(BindingFlags.Instance | BindingFlags.Public)
        .First(m => m.Name == "xa" && m.GetParameters().Length == 3 && m.GetParameters()[1].ParameterType.Name == "Rectangle");

    // A line of text in the game's interface font (left-aligned).
    public static UiElement Label(string text, int width = 300)
    {
        var label = new avo();
        if (LabelFont != null) LabelFont.Invoke(label, new object[] { TextFontName() });
        label.a(cab.a);     // left
        label.Text = text;
        label.Size = new esj(width, LineHeight + 4);
        return UiElement.Of(label);
    }

    sealed class ModButton { public string Mod, Text; public Action Run; public WeakReference Control; }
    static readonly List<ModButton> Buttons = new List<ModButton>();
    // Clicks that mod's button with that text (one on screen now) with who as the player (World.Player). False: none.
    [Preview("multiplayer: built for Co-op so far")] public static bool PressButton(string mod, string text, Character who)
    {
        ModButton b;
        lock (Buttons) b = Buttons.LastOrDefault(x => x.Mod == mod && x.Text == text && x.Control.IsAlive && ((euz)x.Control.Target).Parent != null);
        if (b == null) return false;
        Party.As(who, b.Run);
        return true;
    }

    // A button styled like the options window's (Accept, Cancel), as wide as its text needs.
    public static UiElement Button(string text, Action onClick)
    {
        var button = new dak();
        button.Text = text;
        StyleButton.Invoke(null, new object[] { button, wj.a() });
        var resources = dr3.a();
        var font = resources == null || button.Font == null ? null : resources.GetResource<Microsoft.Xna.Framework.Graphics.SpriteFont>(button.Font);
        if (font != null) button.Size = new esj(Math.Max(UnderrailDropdownScroll.W(button.Size), (int)font.MeasureString(text).X + 40), UnderrailDropdownScroll.H(button.Size));
        e4z.j(button);     // its click sound
        var owner = ModScope.Current;
        Action run = () => { var was = ModScope.Current; ModScope.Current = owner; try { onClick(); } catch (Exception ex) { Log.Write("mods: a button failed: " + ex); } finally { ModScope.Current = was; } };     // the mod's own code while it runs
        button.c(new EventHandler<b25>((sender, e) =>
        {
            // On a copy of another game: a click whose handler was refused a world change goes to the real game.
            if (Simulation.IsMirror && owner != null) Simulation.RefusedBy.Remove(owner);
            run();
            if (Simulation.IsMirror && owner != null && Simulation.RefusedBy.Contains(owner))
                { var press = new ButtonPress { Mod = owner, Text = text }; Simulation.ButtonNeedsTheRealGame.Run(h => h(press)); }
        }));
        lock (Buttons) { Buttons.RemoveAll(b => !b.Control.IsAlive); Buttons.Add(new ModButton { Mod = owner, Text = text, Run = run, Control = new WeakReference(button) }); }
        return UiElement.Of(button);
    }

    // The game's tick box (as in its options).
    public static UiTickBox TickBox(bool value)
    {
        // t1.b(bool) builds it with the theme's art; it needs no t1 state.
        var options = (t1)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(t1));
        return new UiTickBox((cao)NewTickBox.Invoke(options, new object[] { value }));
    }

    // A text box (the game's own field, c68, as its split-stack dialog sets one up): click it to type; Text reads it.
    // Asking the player for a name or a number? Don't build a window around this: use Ui.Ask (text) or Ui.AskNumber,
    // the game's own popups, right at every interface size (UI.md). This is for a field that stays in your own panel.
    public static UiTextBox TextBox(int width, int maxLength = 40)
    {
        var theme = wj.a();
        var box = new c68();
        box.Size = new esj(width, theme.c() ? 25 : UnderrailDropdownScroll.H(theme.h8));     // the theme's field height (as the save-name popup's)
        var font = TextFontName();
        if (font != null) BoxFont.Invoke(box, new object[] { font });
        if (!theme.c())
        {
            BoxTextureField.SetValue(box, theme.f);                            // the theme's field textures
            BoxOffsetField.SetValue(box, ThemeOffsetField.GetValue(theme));
            BoxSizeField.SetValue(box, ThemeSizeField.GetValue(theme));
        }
        TextOffset.Invoke(box, new object[] { Activator.CreateInstance(TextOffset.GetParameters()[0].ParameterType, 5, font == null ? 4 : egg.b(font)) });
        ((t3)box).b(maxLength);
        var handle = new UiTextBox(box);
        UiTextBox.Live.Add(handle);
        return handle;
    }
    // c68's fields and methods typed with XNA (Point, esj?): by reflection.
    static readonly MethodInfo BoxFont = typeof(c68).GetMethod("a", new[] { typeof(string) });
    static readonly FieldInfo BoxTextureField = typeof(c68).GetField("e"), BoxOffsetField = typeof(c68).GetField("f"), BoxSizeField = typeof(c68).GetField("g"),
        ThemeOffsetField = typeof(wj).GetField("fg"), ThemeSizeField = typeof(wj).GetField("fh");
    static readonly MethodInfo TextOffset = typeof(c68).GetMethods().First(m => m.Name == "a" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "Point");

    // A canvas over the whole HUD that never takes the mouse (clicks reach the world and the windows): for labels at
    // characters (Character.ScreenBounds) and other marks over the world. Draw with the canvas's absolute coordinates.
    // Added to the HUD at once (hidden with it); null without a HUD (main menu).
    public static UiElement Overlay(Action<UiCanvas> draw)
    {
        var root = Hud.Root;
        if (root == null) return null;
        var control = new UiCustomControl(draw) { PassThrough = true, Size = new esj(root.Width, root.Height) };
        var e = UiElement.Of(control);
        Add(root, e, 0, 0);
        return e;
    }

    // A panel in the game's style: dark, with a border in the interface colour. Holds other elements.
    public static UiPanel Panel(int width, int height) { return new UiPanel(new UiPanelControl { Size = new esj(width, height) }); }

    // An element the mod draws itself: draw is called every frame it is visible, with a canvas at its place on screen.
    public static UiElement Custom(int width, int height, Action<UiCanvas> draw)
    {
        return UiElement.Of(new UiCustomControl(draw) { Size = new esj(width, height) });
    }

    // Ui.Custom that also takes clicks: click runs once per left press on it, in the update the press lands in, while
    // it is shown and the topmost element under the mouse (Ui.IsHot), with where in it the press was (interface units
    // from its top-left). Use this rather than checking Input.MousePressed while drawing: a draw callback can run after
    // two or more updates (measured: 2 when the game was slow) and miss the update that held the press. Ui.SmallButton
    // is built on it. At most one element's click runs per press.
    public static UiElement Custom(int width, int height, Action<UiCanvas> draw, Action<Point> click)
    {
        var e = Custom(width, height, draw);
        if (click != null) Widgets.AddClick(e, click, click);
        return e;
    }

    // Puts element into parent at x, y (interface units, from the parent's top-left; see Move). It belongs to the
    // running mod (removed if its code is reloaded); on the HUD's root it is hidden while the game's HUD is.
    public static void Add(UiElement parent, UiElement element, int x, int y)
    {
        Move(element, x, y);
        UnderrailDropdownScroll.Add(parent.Control, element.Control);
        RelayoutWorldViews(element.Control);     // now that it's on screen: a world view's position depends on its parents
        ModScope.Own(element);     // the running mod's: removed if its code is reloaded
        if (parent.Control is ci3 && !(element is UiWindow && ((UiWindow)element).OverScreen)) Hud.Track(element);     // on the HUD: hidden with the game's HUD
    }
    // Takes element off its parent (nothing if it has none or is null).
    // The game's removal (euz.g) leaves the child's Parent set: cleared here, or a removed element still counted as shown
    // (IsShown, IsHot: a closed window's button kept its tooltip up).
    public static void Remove(UiElement element) { if (element != null && element.Control.Parent != null) { UnderrailDropdownScroll.Remove(element.Control.Parent, element.Control); ParentSetter.Invoke(element.Control, new object[] { null }); } }
    static readonly System.Reflection.MethodInfo ParentSetter = typeof(euz).GetProperty("Parent").GetSetMethod(true);
    // Moves element to x, y in its parent (interface units); world views inside it follow (below). The only way to move
    // things (UI.md).
    public static void Move(UiElement element, int x, int y) { UnderrailDropdownScroll.Move(element.Control, x, y); RelayoutWorldViews(element.Control); }

    // A world view (a7m: the game's world, and the map window's map) works out where it is on screen only when it's
    // resized (a7m.f(): its origin m_b from at()); the game never moves the windows holding one. After a move, every
    // world view inside the moved element works it out again, or it keeps drawing (and taking clicks) at the old place.
    static void RelayoutWorldViews(euz control)
    {
        if (control == null) return;
        try
        {
            var view = control as a7m;
            if (view != null) { view.f(); return; }
            foreach (euz child in control.Controls) RelayoutWorldViews(child);
        }
        catch (Exception ex) { Log.Write("ui: relayout after a move: " + ex.Message); }
    }
    // Drawn over its siblings and first to get clicks (the game's euz.d: "always on top" popups and tooltips stay above).
    public static void ToFront(UiElement element) { var p = element == null ? null : element.Control.Parent; if (p != null) p.d(element.Control); }

    // --- Places that survive resolution and interface-scale changes ------------------------------------------------
    // A position saved as pixels is wrong (or off-screen) once the HUD changes size. Place(element) writes where it is
    // relative to the nearest edge or the centre of its parent, on each axis ("R24,B110": 24 from the right edge,
    // 110 from the bottom); Restore puts it back at the same distance from the same edge on any size, kept on screen.
    public static string Place(UiElement element)
    {
        var parent = element.Control.Parent;
        if (parent == null) return null;     // not on screen (removed): no place to keep
        int pw = UnderrailDropdownScroll.W(parent.Size), ph = UnderrailDropdownScroll.H(parent.Size);
        return Axis(element.X, element.Width, pw, 'L', 'C', 'R') + "," + Axis(element.Y, element.Height, ph, 'T', 'M', 'B');
    }

    // The place relative to a chosen anchor (instead of the nearest edge).
    public static string Place(UiElement element, HudAnchor anchor)
    {
        var parent = element.Control.Parent;
        if (parent == null) return null;
        int pw = parent == null ? 0 : UnderrailDropdownScroll.W(parent.Size), ph = parent == null ? 0 : UnderrailDropdownScroll.H(parent.Size);
        int col = (int)anchor % 3, row = (int)anchor / 3;
        string x = col == 0 ? "L" + element.X : col == 2 ? "R" + (pw - element.X - element.Width) : "C" + (element.X + element.Width / 2 - pw / 2);
        string y = row == 0 ? "T" + element.Y : row == 2 ? "B" + (ph - element.Y - element.Height) : "M" + (element.Y + element.Height / 2 - ph / 2);
        return x + "," + y;
    }
    // The anchor a place string uses.
    public static HudAnchor AnchorOfPlace(string place)
    {
        var p = (place ?? "").Split(',');
        int col = p.Length < 1 || p[0].Length == 0 ? 0 : p[0][0] == 'R' ? 2 : p[0][0] == 'C' ? 1 : 0;
        int row = p.Length < 2 || p[1].Length == 0 ? 0 : p[1][0] == 'B' ? 2 : p[1][0] == 'M' ? 1 : 0;
        return (HudAnchor)(row * 3 + col);
    }

    // The same for a rectangle in a parent of the given size (e.g. to convert positions saved as pixels).
    public static string Place(int x, int y, int width, int height, int parentWidth, int parentHeight)
    {
        return Axis(x, width, parentWidth, 'L', 'C', 'R') + "," + Axis(y, height, parentHeight, 'T', 'M', 'B');
    }
    // The position nearest x, y that keeps element inside its parent (at 0 on an axis where it doesn't fit); x, y as
    // they are when it has no parent. Nothing is moved.
    public static Point KeepInside(UiElement element, int x, int y)
    {
        var parent = element.Control.Parent;
        if (parent == null) return new Point(x, y);
        return new Point(Clamp(x, element.Width, UnderrailDropdownScroll.W(parent.Size)), Clamp(y, element.Height, UnderrailDropdownScroll.H(parent.Size)));
    }

    // Moves element to a place from Place (or an old "x,y"), kept inside its parent. False if the text isn't one, or
    // element has no parent.
    public static bool Restore(UiElement element, string place)
    {
        var parent = element.Control.Parent;
        if (parent == null || string.IsNullOrEmpty(place)) return false;
        var parts = place.Split(',');
        if (parts.Length != 2) return false;
        int pw = UnderrailDropdownScroll.W(parent.Size), ph = UnderrailDropdownScroll.H(parent.Size);
        int x, y;
        if (!Axis(parts[0], element.Width, pw, 'L', 'C', 'R', out x) || !Axis(parts[1], element.Height, ph, 'T', 'M', 'B', out y)) return false;
        Move(element, Clamp(x, element.Width, pw), Clamp(y, element.Height, ph));
        return true;
    }

    // Inside the parent when it fits, else its start edge on screen.
    static int Clamp(int at, int size, int room) { return size >= room ? 0 : Math.Max(0, Math.Min(room - size, at)); }

    static string Axis(int at, int size, int room, char start, char mid, char end)
    {
        int centre = at + size / 2;
        if (centre < room / 3) return start + at.ToString();
        if (centre > room * 2 / 3) return end + (room - at - size).ToString();
        return mid + (centre - room / 2).ToString();
    }

    static bool Axis(string text, int size, int room, char start, char mid, char end, out int at)
    {
        at = 0;
        text = text.Trim();
        int n;
        if (text.Length > 1 && !char.IsDigit(text[0]) && text[0] != '-' && int.TryParse(text.Substring(1), out n))
        {
            if (text[0] == start) at = n;
            else if (text[0] == end) at = room - size - n;
            else if (text[0] == mid) at = room / 2 + n - size / 2;
            else return false;
            return true;
        }
        return int.TryParse(text, out at);     // an old pixel position
    }
    // On screen now: it and every parent visible, up to the live HUD or Options screen (a closed window's children
    // are still attached to the window, so their own flags say nothing).
    public static bool IsShown(UiElement element)
    {
        for (euz c = element == null ? null : element.Control; c != null; c = c.Parent)
        {
            if (!c.Visible) return false;
            if (c == (euz)Hud.Current || c == (euz)UiHooks.CurrentOptions) return true;
            if (c.Parent == null) return IsScreen(c);
        }
        return false;
    }

    // A top-level control the game shows now: its current screen (bcm.aau(): the main menu, the character screen at
    // creation, the in-game screen...) or its other layers (aaw / aa0).
    internal static bool IsScreen(euz top)
    {
        var screens = bpo.GetService<bcm>();
        return screens != null && (top == screens.aau() || top == screens.aaw() || top == screens.aa0());
    }
    // The mouse is on it per the game (topmost, shown). Works' own elements (Ui.Custom) know from the game's
    // MouseEnter/Leave; others by their bounds.
    public static bool IsHot(UiElement element)
    {
        if (!IsShown(element)) return false;
        var cc = element.Control as UiCustomControl;
        // MouseOver comes from the game's enter/leave events, which only fire when the mouse moves: an element that moved
        // away from under a still mouse (rows folding open, a list scrolling) kept it. The bounds settle that.
        return cc != null ? cc.MouseOver && element.Bounds.Contains(Input.Mouse) : element.Bounds.Contains(Input.Mouse);
    }

    // Sets element's size (interface units).
    public static void Resize(UiElement element, int width, int height) { element.Control.Size = new esj(width, height); }
    // Shows or hides element (UiElement.Visible).
    public static void Show(UiElement element, bool visible) { element.Visible = visible; }
    // Sets the text of a label, button or other control with text (the game's Text).
    public static void SetText(UiElement element, string text) { element.Control.Text = text; }
    // A label's text colour (Ui.Label's; nothing for other elements).
    public static void SetColor(UiElement label, Color colour) { if (label.Control is avo) ColorProperty.SetValue(label.Control, colour, null); }

    // Splits text into lines that fit a width (interface units) in the game's interface font (Ui.Label's), at spaces.
    public static IList<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        var font = DefaultFontFace();
        foreach (var paragraph in (text ?? "").Replace("\r", "").Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split(' '))
            {
                var next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && (font == null ? next.Length * 7 : font.MeasureString(next).X) > width) { lines.Add(line); line = word; }
                else line = next;
            }
            lines.Add(line);
        }
        return lines;
    }

    // Width of a text in the interface font.
    public static int TextWidth(string text) { var font = DefaultFontFace(); return font == null ? (text ?? "").Length * 7 : (int)Math.Ceiling(font.MeasureString(text ?? "").X); }

    internal static Microsoft.Xna.Framework.Graphics.SpriteFont DefaultFontFace()
    {
        var resources = dr3.a();
        var name = TextFontName();
        try { return resources == null || name == null ? null : resources.GetResource<Microsoft.Xna.Framework.Graphics.SpriteFont>(name); } catch { return null; }
    }

    internal static Rectangle Bounds(euz control)
    {
        object at = AbsoluteMethod.Invoke(control, null);
        return new Rectangle(UnderrailDropdownScroll.X(at), UnderrailDropdownScroll.Y(at), UnderrailDropdownScroll.W(control.Size), UnderrailDropdownScroll.H(control.Size));
    }
}

// A handle on an interface element (one of the game's controls inside).
public class UiElement
{
    internal readonly euz Control;
    internal UiElement(euz control) { Control = control; }
    static readonly ConditionalWeakTable<euz, UiElement> Handles = new ConditionalWeakTable<euz, UiElement>();
    internal static UiElement Of(euz control) { return control == null ? null : Handles.GetValue(control, c => new UiElement(c)); }

    // Shown (its own flag: a parent may still hide it; Ui.IsShown checks all). On the HUD while the game's HUD is
    // hidden, setting it takes effect when the HUD comes back.
    public bool Visible { get { return Control.Visible; } set { if (!Hud.Defer(this, value)) Control.Visible = value; } }
    // False: shown greyed out and not clickable (the game's own disabled look for its buttons).
    public bool Enabled { get { return Control.Enabled; } set { Control.Enabled = value; } }
    // Its position in its parent (interface units), as Ui.Move sets it.
    public int X { get { return UnderrailDropdownScroll.X(UnderrailDropdownScroll.LocationOf(Control)); } }
    // Its position in its parent, down (interface units).
    public int Y { get { return UnderrailDropdownScroll.Y(UnderrailDropdownScroll.LocationOf(Control)); } }
    // Its size (interface units), as Ui.Resize sets it.
    public int Width { get { return UnderrailDropdownScroll.W(Control.Size); } }
    // Its height (interface units).
    public int Height { get { return UnderrailDropdownScroll.H(Control.Size); } }
    // Where it is on screen (interface units).
    public Rectangle Bounds { get { return Ui.Bounds(Control); } }
}

// A text field the player can type in.
public sealed class UiTextBox : UiElement
{
    internal static readonly List<UiTextBox> Live = new List<UiTextBox>();
    string last = "";
    internal UiTextBox(c68 box) : base(box) { }
    // What it holds ("" when empty). Setting it doesn't raise Changed.
    public string Text { get { return Control.Text ?? ""; } set { Control.Text = value ?? ""; last = Text; } }
    // After the player changed the text (checked once per update, while the box is on a screen).
    public event Action<string> Changed;
    // Gives it the keyboard (typing goes in at once). A click elsewhere gives the keyboard back.
    public void Focus() { Input.FocusBox(this); }
    internal static void Poll()
    {
        Live.RemoveAll(b => b.Control.Parent == null);     // taken off (or never put on) a screen: not polled, nothing kept alive
        foreach (var b in Live.ToList())
        {
            var now = b.Text;
            if (now == b.last) continue;
            b.last = now;
            if (b.Changed != null) { try { b.Changed(now); } catch (Exception ex) { Log.Write("ui: a text box handler failed: " + ex.Message); } }
        }
    }
}

// The game's tick box.
public sealed class UiTickBox : UiElement
{
    internal UiTickBox(cao box) : base(box) { }
    // It is ticked; setting it ticks or unticks it.
    public bool Checked { get { return ((cao)Control).Checked; } set { ((cao)Control).Checked = value; } }
}

// Moving an element with the mouse: start it on a press over the element, then call Update every frame until it
// returns false (the button was let go). The element follows the mouse from where it was, kept inside its parent
// (or by Keep: e.g. let a window go partly off screen). Element can be swapped mid-drag (a part rebuilt by its mod).
//   if (drag == null && Input.MousePressed(MouseButton.Left) && Ui.IsHot(panel)) drag = UiDrag.Begin(panel);
//   if (drag != null && !drag.Update()) { Settings.Set("at", Ui.Place(panel)); drag = null; }
public sealed class UiDrag
{
    readonly Point mouseStart, elementStart;
    // The element being moved; set it to swap in another (a part rebuilt by its mod).
    public UiElement Element { get; set; }
    // Where the element may go: gets the element and the wanted position, returns the allowed one.
    public Func<UiElement, Point, Point> Keep { get; set; }
    // How far the mouse has moved since the press.
    public Point Offset { get { var m = Input.Mouse; return new Point(m.X - mouseStart.X, m.Y - mouseStart.Y); } }
    // The element has been moved during this drag (false: a click, not a drag).
    public bool Moved { get; private set; }

    UiDrag(UiElement element) { Element = element; mouseStart = Input.Mouse; elementStart = new Point(element.X, element.Y); }
    // Starts a drag of element from where it is and where the mouse is now; null for null.
    public static UiDrag Begin(UiElement element) { return element == null ? null : new UiDrag(element); }

    // Moves the element to follow the mouse; false once the left button is up (the element stays where it is).
    public bool Update()
    {
        var o = Offset;
        var want = new Point(elementStart.X + o.X, elementStart.Y + o.Y);
        var to = Keep != null ? Keep(Element, want) : Ui.KeepInside(Element, want.X, want.Y);
        if (to.X != Element.X || to.Y != Element.Y) { Ui.Move(Element, to.X, to.Y); Moved = true; }
        return Input.MouseDown(MouseButton.Left);
    }
}

// A panel of the interface (the game's dark panel, or a window) that holds other elements.
public class UiPanel : UiElement
{
    internal UiPanel(euz panel) : base(panel) { }
    // A panel's fill. On a window (the game's frame) only its alpha counts: how see-through the window is.
    public Color Background
    {
        get { var p = Control as UiPanelControl; return p != null ? p.Background : new Color(12, 12, 12, Control.Color.A); }
        set { var p = Control as UiPanelControl; if (p != null) p.Background = value; else Control.Color = Color.White * (value.A / 255f); }
    }
    // A panel's frame colour (windows keep the game's frame).
    public Color Border { get { var p = Control as UiPanelControl; return p != null ? p.Border : Color.Transparent; } set { var p = Control as UiPanelControl; if (p != null) p.Border = value; } }
    // Removes everything added to the panel (to rebuild its contents); a window keeps its title and close button.
    public void Clear() { foreach (var child in Control.Controls.Cast<euz>().Where(c => !c.IsPrivateComponent).ToList()) UnderrailDropdownScroll.Remove(Control, child); }
}

// What a custom element draws with, during its draw: everything in interface units, through the game's interface batch
// (so it follows Works' interface scale and insets).
public sealed class UiCanvas
{
    internal cp9 Context;
    internal UiCanvas() { }
    static Microsoft.Xna.Framework.Graphics.Texture2D white;

    // Where the element is on screen.
    public Rectangle Bounds { get; internal set; }
    // For creating textures (the game's graphics device).
    public Microsoft.Xna.Framework.Graphics.GraphicsDevice Device { get { return DrawContexts.Device(Context); } }

    // Draws texture stretched over area (interface units, screen coordinates as Bounds), tinted by colour (White: as
    // it is).
    public void DrawTexture(Microsoft.Xna.Framework.Graphics.Texture2D texture, Rectangle area, Color colour)
    {
        Ui.DrawRectMethod.Invoke(Context.b(), new object[] { texture, area, colour });
    }

    // Fills area (interface units, screen coordinates as Bounds) with a flat colour (its alpha: see-through).
    public void Fill(Rectangle area, Color colour)
    {
        var g = Device;
        if (white == null || white.IsDisposed || white.GraphicsDevice != g) { white = new Microsoft.Xna.Framework.Graphics.Texture2D(g, 1, 1); white.SetData(new[] { Color.White }); }
        DrawTexture(white, area, colour);
    }

    // Text in mod text's font (Ui.Label's: it follows the interface size), its top left at (x, y). Nothing for empty
    // text.
    public void Text(string text, int x, int y, Color colour)
    {
        var font = Ui.DefaultFontFace();
        if (font == null || string.IsNullOrEmpty(text)) return;
        DrawStringMethod.Invoke(Context.b(), new object[] { font, text, new Vector2(x, y), colour });     // ob.xb: XNA types in its signature
    }
    static readonly System.Reflection.MethodInfo DrawStringMethod = typeof(ob).GetMethod("xb");

    // A one-unit frame around an area.
    public void Frame(Rectangle r, Color colour)
    {
        Fill(new Rectangle(r.X, r.Y, r.Width, 1), colour); Fill(new Rectangle(r.X, r.Bottom - 1, r.Width, 1), colour);
        Fill(new Rectangle(r.X, r.Y, 1, r.Height), colour); Fill(new Rectangle(r.Right - 1, r.Y, 1, r.Height), colour);
    }
}

sealed class UiCustomControl : euz
{
    internal bool PassThrough;     // never takes the mouse (an overlay over the world)
    public override bool iz(Microsoft.Xna.Framework.Input.MouseState A_0) { return !PassThrough && base.iz(A_0); }
    // The game's own hit testing says the mouse is on it (topmost: not through a window above it).
    internal bool MouseOver;
    protected override void ik(object A_0, b25 A_1) { MouseOver = true; base.ik(A_0, A_1); }
    protected override void nr(object A_0, b25 A_1) { MouseOver = false; base.nr(A_0, A_1); }
    readonly Action<UiCanvas> draw;
    readonly UiCanvas canvas = new UiCanvas();
    bool failed;
    internal UiCustomControl(Action<UiCanvas> draw) { this.draw = draw; }

    public override void iv(e6d time, cp9 context)
    {
        if (!failed)
            try { canvas.Context = context; canvas.Bounds = Ui.Bounds(this); draw(canvas); }
            catch (Exception ex) { failed = true; Log.Write("ui: a custom element failed to draw (switched off): " + ex); }
        base.iv(time, context);
    }
}

// A panel: a flat background and a one-unit border, then its children. (The game's own fill, d0p, tints a dark
// texture: fine for dims, but a border tinted orange came out black.)
sealed class UiPanelControl : euz
{
    readonly UiCanvas canvas = new UiCanvas();
    public Microsoft.Xna.Framework.Color Background = new Microsoft.Xna.Framework.Color(12, 12, 12, 225);
    public Microsoft.Xna.Framework.Color Border = new Microsoft.Xna.Framework.Color(181, 92, 0);

    public override void iv(e6d time, cp9 context)
    {
        try
        {
            canvas.Context = context;
            var r = Ui.Bounds(this);
            canvas.Fill(r, Background);
            canvas.Frame(r, Border);
        }
        catch (Exception ex) { Log.Write("ui: panel draw failed: " + ex.Message); }
        base.iv(time, context);
    }
}

public static partial class UiEvents
{
    // The in-game screen (HUD and windows) was built: a new game, a load, a resolution or interface size change. root:
    // its top control (ci3). Add HUD elements here, each time.
    public static readonly Hook<Action<UiElement>> HudCreated = new Hook<Action<UiElement>>("HudCreated");
    // The main menu was built (also again after Options); root: its top control (a8k).
    public static readonly Hook<Action<UiElement>> MainMenuCreated = new Hook<Action<UiElement>>("MainMenuCreated");
    // The in-game HUD is gone (back to the main menu); HudCreated follows when a game starts again. Drop references
    // to HUD elements here.
    public static readonly Hook<Action> HudDestroyed = new Hook<Action>("HudDestroyed");
    // The Options window (t1) was built, after its tabs (and the Mods tab); the argument is the window.
    public static readonly Hook<Action<UiElement>> OptionsCreated = new Hook<Action<UiElement>>("OptionsCreated");
}

public static partial class GameEvents
{
    // Once per game update; the argument is the time since the last one, in seconds.
    public static readonly Hook<Action<double>> Update = new Hook<Action<double>>("Update");
}

// A mouse button, for Input.
public enum MouseButton { Left, Right, Middle }

// The mouse and keyboard in interface units: keys and buttons down or pressed, the wheel, and whether text is being
// typed.
public static class Input
{
    static KeyboardState now, before;
    static WeakReference lastFocus;     // the last focused control that wasn't a mod's text box
    static MouseState mouseNow, mouseBefore;
    // Updates so far: a press is seen once per update, so code that runs more often (drawing) acts on it once.
    internal static long Ticks;
    // The update of the last left press, and where it was: drawing code can miss a press's one update (several updates
    // run between two frames when the game is slow: measured 2 in a test run), so it looks for a press since the
    // update it last drew in.
    internal static long LeftPressTick;
    internal static Point LeftPressAt;
    internal static void Tick()
    {
        Ticks++;
        before = now; now = Keyboard.GetState(); mouseBefore = mouseNow; mouseNow = UiScaleFix.GetMouse();
        if (Pressed(mouseNow, MouseButton.Left) && !Pressed(mouseBefore, MouseButton.Left)) { LeftPressTick = Ticks; LeftPressAt = new Point(mouseNow.X, mouseNow.Y); }
        // A click outside a mod's focused text box takes its focus away (the game's text fields are in modal dialogs; a box
        // on the HUD otherwise kept the keyboard after a click on the world, and no key reached the game).
        // Focus goes back to what had it before the box (the game's hotkeys arrive through the focused control: with none,
        // no key reached the game).
        var focusService = bpo.GetService<d1a>();
        var focusedNow = focusService == null ? null : focusService.aa7();
        var focusedBox = focusedNow == null ? null : UiTextBox.Live.FirstOrDefault(b => b.Control == focusedNow);
        if (focusedBox == null && focusedNow != null) lastFocus = new WeakReference(focusedNow);
        if (focusedBox != null && mouseNow.LeftButton == ButtonState.Pressed && mouseBefore.LeftButton != ButtonState.Pressed && !focusedBox.Bounds.Contains(Mouse))
        {
            var back = lastFocus == null ? null : lastFocus.Target as euz;
            focusService.aa4(back != null && back.Parent != null ? back : null);
            Typing = false;
        }
        if (!now.Equals(before)) Typing = FocusedText(Root());     // only when a key changed: a walk over the interface
    }

    // A text field has the keyboard (a mod's text box, the game's own fields, its console): keys are text, not
    // shortcuts. Keybind.Pressed/Down are false meanwhile, as the game's own hotkeys are.
    public static bool Typing { get; private set; }

    internal static void FocusBox(UiTextBox box)
    {
        var focusService = bpo.GetService<d1a>();
        if (focusService == null || box == null) return;
        var current = focusService.aa7();
        if (current != null && !UiTextBox.Live.Any(b => b.Control == current)) lastFocus = new WeakReference(current);
        focusService.aa4(box.Control);
        Typing = true;
    }

    static euz Root() { var ui = bpo.GetService<bcm>(); return ui == null ? null : ui.aau(); }
    static bool FocusedText(euz c)
    {
        if (c == null || !c.Visible) return false;
        if (c is t3 && c.IsFocus) return true;
        foreach (euz child in c.Controls) if (FocusedText(child)) return true;
        return false;
    }
    // The mouse in interface units (the same coordinates as Ui elements: interface scale and insets applied).
    public static Point Mouse { get { return new Point(mouseNow.X, mouseNow.Y); } }
    // Mouse wheel notches turned since the last update (up is positive).
    public static int Wheel { get { return (mouseNow.ScrollWheelValue - mouseBefore.ScrollWheelValue) / 120; } }
    // The mouse button is held down now.
    public static bool MouseDown(MouseButton b) { return Pressed(mouseNow, b); }
    // The mouse button went down on this update (true for one update per press).
    public static bool MousePressed(MouseButton b) { return Pressed(mouseNow, b) && !Pressed(mouseBefore, b); }
    // The mouse button was let go on this update.
    public static bool MouseReleased(MouseButton b) { return !Pressed(mouseNow, b) && Pressed(mouseBefore, b); }
    static bool Pressed(MouseState m, MouseButton b) { return (b == MouseButton.Left ? m.LeftButton : b == MouseButton.Right ? m.RightButton : m.MiddleButton) == ButtonState.Pressed; }
    // The key is held down now (also while Typing: check it for shortcuts).
    public static bool Down(Keys key) { return now.IsKeyDown(key); }
    // The key went down on this update (true for one update per press; also while Typing).
    public static bool Pressed(Keys key) { return now.IsKeyDown(key) && !before.IsKeyDown(key); }
}

// Where the events come from: Harmony patches Works makes on the game (new hooks are Harmony, not the patcher).
static class UiHooks
{
    static void Group(string what, Action install)
    {
        // Testing: WORKS_FAIL_GROUP=<name> makes that group fail, as a game update that moved it would.
        try { if (what == Environment.GetEnvironmentVariable("WORKS_FAIL_GROUP")) throw new MissingMethodException("WORKS_FAIL_GROUP"); install(); } catch (Exception ex) { WorksHealth.Fail(what); Log.Write("UnderRailWorks: " + what + " hooks failed (mods using them won't see those events): " + ex); }
    }

    internal static void Install()
    {
        var harmony = new HarmonyLib.Harmony("UnderRailWorks.Ui");
        Postfix(harmony, typeof(ci3).GetConstructors(), "Hud");
        Postfix(harmony, typeof(a8k).GetConstructors(), "MainMenu");
        var update = typeof(ci3).Assembly.GetType("tb").GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(GameTime) }, null);     // tb by name: it derives from XNA's Game (CS0012 here)
        if (update != null) harmony.Patch(update, postfix: new HarmonyLib.HarmonyMethod(typeof(UiHooks).GetMethod("Updated", BindingFlags.Static | BindingFlags.NonPublic)));
        // Each group on its own: one that fails (a game update moved its method) leaves the others working.
        Group("data overlay", () => DataOverlayFiles.Install(harmony));
        Group("content", () => ContentHooks.Install(harmony));
        Group("saves", () => Saves.Install(harmony));
        Group("save location", () => SaveLocation.Install(harmony));
        Group("load game warning", () => LoadWarning.Install(harmony));
        Group("HUD", () => HudHooks.Install(harmony));
        Group("combat", () => CombatHooks.Install(harmony));
        Group("keybinds", () => Keybinds.Install(harmony));
        Group("status effects and levels", () => ProgressHooks.Install(harmony));
        Group("equipment", () => EquipmentHooks.Install(harmony));
        Group("mod slots", () => ModSlots.Install(harmony));
        Group("mod zones on the world map", () => ModWorldMap.Install(harmony));
        Group("progression", () => ProgressionHooks.Install(harmony));
        Group("dialog patches", () => Dialogs.InstallPatches(harmony));
        Group("containers, loot and locks", () => ContainerHooks.Install(harmony));
        Group("character creation", () => CreationHooks.Install(harmony));
        Group("item splits", () => ItemMoveHooks.Install(harmony));
        Group("monitors", () => MonitorHooks.Install(harmony));
        Group("stealth", () => StealthHooks.Install(harmony));
        Group("lights", () => LightsHooks.Install(harmony));
        Group("mod windows", () => UiWindows.Install(harmony));
        Group("game windows", () => WindowSideHooks.Install(harmony));
        Group("config defaults", () => ConfigDefaults.Install(harmony));
        Group("traps", () => TrapHooks.Install(harmony));
        Group("reloading", () => ReloadHooks.Install(harmony));
        Group("zones", () => ZoneHooks.Install(harmony));
        Group("new game screen", () => NewGameScreenHooks.Install(harmony));
        Group("control", () => ControlHooks.Install(harmony));
        Group("remote (orders, simulation)", () => RemoteHooks.Install(harmony));
        Group("talking as another character", () => TalkHooks.Install(harmony));
        Group("party and exits", () => PartyHooks.Install(harmony));
        Group("world map marks", () => WorldMapHooks.Install(harmony));
        Group("deaths and game over", () => DeathHooks.Install(harmony));
        Group("text feeds", () => FeedHooks.Install(harmony));
        Group("combat view", () => CombatViewHooks.Install(harmony));
        Group("Escape menu", () => EscapeMenuHooks.Install(harmony));
        Group("assets", () => AssetStore.Install(harmony));
        Group("clock, items, crafting, stealing", () => ActivityHooks.Install(harmony));
        Group("item definitions and tooltips", () => ItemHooks.Install(harmony));
        Group("music and sounds", () => AudioHooks.Install(harmony));
        Group("console commands", () => CommandHooks.Install(harmony));
        Group("stores", () => StoreHooks.Install(harmony));
        Group("loot rules", () => LootHooks.Install(harmony));
        Group("mod statuses", () => ModStatusStore.Install(harmony));
        Group("usable objects", () => UseHooks.Install(harmony));
        Group("AI", () => AiHooks.Install(harmony));
        Group("cancellable events", () => CancelHooks.Install(harmony));
        Group("mod recipes", () => RecipeHooks.Install(harmony));
        Group("exported characters", () => CharacterFiles.Install(harmony));
        Group("stats", () => StatHooks.Install(harmony));
        Group("feat changes", () => FeatRegistry.Install(harmony));
        Group("character rules", () => CharacterRuleHooks.Install(harmony));
        Group("custom stats", () => CustomStatsTab.Install(harmony));
        Log.Write("ui: hooks in place");
    }

    static void Postfix(HarmonyLib.Harmony harmony, ConstructorInfo[] ctors, string what)
    {
        var method = new HarmonyLib.HarmonyMethod(typeof(UiHooks).GetMethod(what, BindingFlags.Static | BindingFlags.NonPublic));
        foreach (var c in ctors) harmony.Patch(c, postfix: method);
    }

    static string loggedSize;
    static void Hud(object __instance) { try { var size = wj.a() == null ? "?" : wj.a().d.ToString(); if (size != loggedSize) { loggedSize = size; Log.Write("ui: interface size " + size + ", text font " + Ui.TextFontName() + ", line " + Ui.LineHeight); } UnderRailWorks.Hud.Created((ci3)__instance); var root = UiElement.Of((euz)__instance); if (UiEvents.HudCreated.Any) UiEvents.HudCreated.Run(h => h(root)); } catch (Exception ex_) { PatchGuard.Failed("Ui.Hud", ex_); }
    }
    static void MainMenu(object __instance)
    { try {
        if (UnderRailWorks.Hud.Exists) { UnderRailWorks.Hud.Gone(); if (UiEvents.HudDestroyed.Any) UiEvents.HudDestroyed.Run(h => h()); }     // back to the main menu: no HUD
        UiWindows.HudGone();     // a main menu built anew (after Options): windows on the old one are gone with it
        UnderRailWorks.MainMenu.Built((a8k)__instance);
        try { ContentPacks.CheckReferences(); } catch (Exception ex) { Log.Write("content: checking references: " + ex.Message); }     // once, when the game's item data is there
        WorksHealth.Tell();
        var root = UiElement.Of((euz)__instance);
        if (UiEvents.MainMenuCreated.Any) UiEvents.MainMenuCreated.Run(h => h(root));
    } catch (Exception ex_) { PatchGuard.Failed("Ui.MainMenu", ex_); }
    }
    internal static t1 CurrentOptions;
    internal static void Options(t1 options) { CurrentOptions = options; if (UiEvents.OptionsCreated.Any) UiEvents.OptionsCreated.Run(h => h(UiElement.Of(options))); }

    static void Updated(GameTime __0)
    {
        WorksHealth.Tick();
        Input.Tick();
        Keybinds.Tick();
        UiWindows.Tick();
        try { Windows.Tick(); } catch (Exception ex) { Log.Write("windows: " + ex.Message); }
        try { FeatsWaiting.Tick(); } catch (Exception ex) { Log.Write("feats: " + ex.Message); }
        try { ModManager.Tick(); } catch (Exception ex) { Log.Write("mods screen: " + ex.Message); }
        try { ModOptions.Tick(); } catch (Exception ex) { Log.Write("options: " + ex.Message); }
        AssetStore.Apply();
        try { World.FollowTick(__0 == null ? 0 : __0.ElapsedGameTime.TotalSeconds); } catch (Exception ex) { Log.Write("follow: " + ex.Message); }
        try { ControlHooks.SettleTick(__0 == null ? 0 : __0.ElapsedGameTime.TotalSeconds); } catch (Exception ex) { Log.Write("settle: " + ex.Message); }
        try { Character.WalkTick(__0 == null ? 0 : __0.ElapsedGameTime.TotalSeconds); } catch (Exception ex) { Log.Write("walk: " + ex.Message); }
        try { TalkHooks.Tick(__0 == null ? 0 : __0.ElapsedGameTime.TotalSeconds); } catch (Exception ex) { Log.Write("talk: " + ex.Message); }
        try { Profiler.Tick(__0 == null ? 0 : __0.ElapsedGameTime.TotalSeconds); } catch (Exception ex) { Log.Write("perf: " + ex.Message); }
        try { Online.Tick(__0 == null ? 0 : __0.ElapsedGameTime.TotalSeconds); } catch (Exception ex) { Log.Write("online: " + ex.Message); }
        try { Keybinds.CheckGameKeys(); } catch (Exception ex) { Log.Write("keys: " + ex.Message); }
        try { AbilityBars.Tick(); } catch (Exception ex) { Log.Write("abilities: " + ex.Message); }
        try { Widgets.Tick(__0 == null ? 0 : __0.ElapsedGameTime.TotalSeconds); } catch (Exception ex) { Log.Write("ui: " + ex.Message); }
        try { Triggers.Tick(__0 == null ? 0 : __0.ElapsedGameTime.TotalSeconds); } catch (Exception ex) { Log.Write("triggers: " + ex.Message); }
        UnderRailWorks.Hud.FlowTick();
        try { UiTextBox.Poll(); } catch (Exception ex) { Log.Write("ui: " + ex.Message); }
        try { Saves.Tick(); } catch (Exception ex) { Log.Write("saves: " + ex); }
        try { ModReloader.Tick(__0 == null ? 0 : __0.ElapsedGameTime.TotalSeconds); } catch (Exception ex) { Log.Write("reload: " + ex); }
        double dt = __0 == null ? 0 : __0.ElapsedGameTime.TotalSeconds;
        if (GameEvents.Update.Any) GameEvents.Update.Run(h => h(dt));
        try { Keybinds.After(); } catch (Exception ex) { Log.Write("keybinds: " + ex.Message); }
    }
}
}
