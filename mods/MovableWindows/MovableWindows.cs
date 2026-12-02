// Movable Windows: an UnderRailWorks mod. The game's windows with a title bar (inventory, notes, crafting, map,
// oddities, psi, combat stats, barter, containers) can be dragged by their title bar, and clicking a window brings it
// to the front. Windows open where the game puts them. The game closes the windows on one side of the screen when
// another opens there (they'd overlap); a window you moved is out of the way, so it stays open (OpenWindow.StaysOpen)
// until you close it. Right-click a title bar to put the window back: it then closes with its side again. Built from
// Works' API only (Windows.OpenWindows, Ui.Draggable, Input mouse, Ui).
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

[assembly: System.Reflection.AssemblyVersion("1.2.1")]

public sealed class MovableWindows : WorksMod
{
    readonly HashSet<UiElement> seen = new HashSet<UiElement>(), wired = new HashSet<UiElement>();
    readonly Dictionary<UiElement, Point> gamePlace = new Dictionary<UiElement, Point>();

    public override void Load()
    {
        Hud.Created.Add(this, e => { seen.Clear(); wired.Clear(); gamePlace.Clear(); });
        GameEvents.Update.Add(this, ev =>
        {
            if (!Hud.Exists) return;
            var hud = Hud.Root;
            var open = Windows.OpenWindows;
            // Newly opened windows: where the game put them (for right-click). Each window is draggable by its title bar
            // (Works' Ui.Draggable, which also brings a pressed window to the front), set up once per window.
            seen.RemoveWhere(e => !open.Any(w => w.Element == e));
            foreach (var w in open)
            {
                if (seen.Add(w.Element)) gamePlace[w.Element] = new Point(w.Element.X, w.Element.Y);
                if (!wired.Add(w.Element)) continue;
                int title = w.TitleHeight;
                var drag = Ui.Draggable(w.Element).TitleBar(title);
                drag.Keep = (e, at) => Reachable(e, title, at, hud);
                drag.Moved.Add(this, Moved);
            }
            foreach (var e in gamePlace.Keys.Where(e => !seen.Contains(e)).ToList()) gamePlace.Remove(e);
            if (Input.MousePressed(MouseButton.Right))
            {
                var w = TitleAt(open, Input.Mouse);
                Point o;
                if (w != null && gamePlace.TryGetValue(w.Element, out o)) { Ui.Move(w.Element, o.X, o.Y); w.StaysOpen = false; }
            }
        });
    }

    // Dragged away from the game's place: it stays open when another window opens on its side.
    void Moved(PanelMove m)
    {
        var w = Windows.OpenWindows.FirstOrDefault(x => x.Element == m.Draggable.Element);
        Point o;
        if (w != null && gamePlace.TryGetValue(w.Element, out o) && (m.To.X != o.X || m.To.Y != o.Y)) w.StaysOpen = true;
    }

    // The topmost window whose title bar (not its close button) is under the mouse.
    static OpenWindow TitleAt(IList<OpenWindow> open, Point m)
    {
        for (int i = open.Count - 1; i >= 0; i--)
        {
            var b = open[i].Element.Bounds;
            var title = new Rectangle(b.X, b.Y, b.Width - open[i].TitleHeight, open[i].TitleHeight);
            if (title.Contains(m)) return open[i];
            if (b.Contains(m)) return null;     // over a window in front: not the one behind
        }
        return null;
    }

    // Windows may go partly off screen, but at least 60 px of the title bar stays reachable.
    const int Reach = 60;
    static Point Reachable(UiElement window, int title, Point at, UiElement hud)
    {
        return new Point(Math.Max(Reach - window.Width, Math.Min(hud.Width - Reach, at.X)), Math.Max(0, Math.Min(hud.Height - title, at.Y)));
    }
}
