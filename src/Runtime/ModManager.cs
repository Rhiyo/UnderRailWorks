// UnderRailWorks: the Mods screen, from the main menu's Mods button (as tModLoader's Mods menu): every installed mod
// in a list (the ones that will be on numbered in load order, then the others by name), the selected one's details,
// (its logo, name and author on top: ModIcons), and buttons to switch it on or off, move it in the load order, use profiles and look in the Mods folder again.
// Changes are staged and shown, and only made on Accept (Cancel, Escape or the close button drop them): mods are then
// switched on and off at once (ModReloader.SwitchOn / SwitchOff), the order is written for the next start, and the main
// menu is built again if a mod that changes it was switched. Mod settings stay in Options -> Works. Only on the main
// menu: switching mods in a game would make its saves with other mods than it was played with.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace UnderRailWorks.Internal
{
static class ModManager
{
    static readonly Color Good = new Color(130, 200, 100), Bad = new Color(225, 90, 70), Quiet = new Color(150, 140, 125), Plain = new Color(215, 215, 205),
        White = Color.White, Pending = new Color(235, 190, 80);

    static UiWindow window;
    static UiList list, details;
    static UiElement switchButton, upButton, downButton, topButton, note;
    // The card's header: the selected mod's logo (iconSide units square, iconPixels on screen), its name and author.
    static UiElement icon, nameLabel, authorLabel;
    static Texture2D iconTexture;
    static int iconPixels;
    // The list's rows: two lines tall, the logo (rowIcon units square) on the left, the number and name on the first
    // line, the note ("(off)"...) left and the version right-aligned on the second. Built in Refresh.
    sealed class Row { public string Prefix, Name, Note, Version; public Texture2D Icon; public bool Stray; }
    static List<Row> rows = new List<Row>();
    static int rowIcon, rowIconPixels;
    static List<ModInfo> shown = new List<ModInfo>();
    static ModInfo selected;
    // The staged state: which mods will be on, and the load order of those (top loads first).
    static Dictionary<ModInfo, bool> want = new Dictionary<ModInfo, bool>();
    static List<ModInfo> order = new List<ModInfo>();
    static bool orderChanged, automatic;
    static string profile;     // a profile used: in use (mods.ini @profile) once accepted
    static readonly Dictionary<ModInfo, string> messages = new Dictionary<ModInfo, string>();     // per mod: why it changed, or what went wrong

    // A mod that starts only with the game (ModInfo.NeedsRestart), switched since the start: what the next start does.
    static bool IsOn(ModInfo m) { return m.RestartPending ? m.Enabled : m.Loaded || m.Enabled; }
    static bool Wants(ModInfo m) { bool w; return want.TryGetValue(m, out w) ? w : IsOn(m); }
    static bool Changed(ModInfo m) { return Wants(m) != IsOn(m); }
    // Switched on but it didn't load (an error): not in the load order; switching it off and on again (or Refresh after
    // fixing it) tries again.
    static bool Failed(ModInfo m) { return m.Enabled && !m.Loaded && !Changed(m) && !m.RestartPending; }

    // The Mods screen is up.
    internal static bool IsOpen { get { return window != null && window.IsOpen; } }

    internal static void Open()
    {
        if (window != null && window.IsOpen) return;
        if (Hud.Exists) return;
        var screen = UiPopups.Screen();
        if (!(screen is a8k)) return;
        var root = UiElement.Of(screen);
        int pad = Ui.S(10);
        int w = Math.Min(Ui.S(760), root.Width - Ui.S(40)), h = Math.Min(Ui.S(480), root.Height - Ui.S(40));
        window = Ui.OpenWindow(null, "mods", "Mods", w, h);
        if (window == null) return;
        w = window.Width; h = window.Height;
        window.Closed.Add((string)null, e => { window = null; list = null; details = null; iconTexture = null; rows = new List<Row>(); ModIcons.Release(); ModProblems.Seen(); });     // what it showed isn't told again; the main menu's button follows     // without Accept: nothing changes (the menu's buttons come back by themselves: UiWindows)
        want = ModLoader.Mods.ToDictionary(m => m, IsOn);
        order = ModLoader.Mods.Where(m => m.Loaded).OrderBy(m => m.LoadIndex).ToList();
        orderChanged = false; automatic = false; profile = null;
        messages.Clear();

        // Bottom: profiles, automatic order and refresh on the left; Accept and Cancel on the right; a note above.
        var profiles = Ui.Button("Profiles...", Profiles);
        if (ModLoader.Managed) Ui.Show(profiles, false);     // the mod manager's profiles are the ones in use
        var auto = Ui.Button("Automatic order", AutomaticOrder);
        var rescan = Ui.Button("Refresh", Rescan);
        Ui.Tooltip(rescan, "Looks in the Mods folder again: new mods are listed (on when you accept), removed ones go, changed DLLs are loaded again.");
        var accept = Ui.Button("Accept", Accept);
        var cancel = Ui.Button("Cancel", () => { if (window != null) window.Close(); });
        int bh = new[] { profiles, auto, rescan, accept, cancel }.Max(b => b.Height), gap6 = Ui.S(6);
        int buttonsY = h - pad - bh;
        int acceptX = w - pad - cancel.Width - gap6 - accept.Width;
        Ui.Add(window, cancel, w - pad - cancel.Width, buttonsY);
        Ui.Add(window, accept, acceptX, buttonsY);
        // Profiles / Automatic order / Refresh left of Accept, or in a row of their own above when they don't fit.
        var left = ModLoader.Managed ? new[] { auto, rescan } : new[] { profiles, auto, rescan };
        int leftW = left.Sum(b => b.Width) + gap6 * (left.Length - 1);
        int leftY = pad + leftW + gap6 * 2 <= acceptX ? buttonsY : buttonsY - bh - gap6;
        int x = pad;
        foreach (var b in left) { Ui.Add(window, b, x, leftY); x += b.Width + gap6; }
        note = Ui.Label("", w - 2 * pad);
        int noteY = Math.Min(buttonsY, leftY) - Ui.LineHeight - Ui.S(6);
        Ui.Add(window, note, pad, noteY);
        Ui.SetColor(note, Quiet);

        // Left: the list. Right: the details, the selected mod's buttons under them.
        int top = window.Top + Ui.S(4), listW = (w - 3 * pad) * 2 / 5, bottom = noteY - Ui.S(6);
        rowIcon = 2 * Ui.LineHeight;     // two text lines high
        rowIconPixels = Math.Max(8, (int)Math.Round(rowIcon * UiScaleFix.Scale));
        list = Ui.List(listW, bottom - top, 2 * Ui.LineHeight + Ui.S(6));
        list.DrawRow = DrawRow;
        list.Separators = true;
        Ui.Add(window, list.View, pad, top);
        list.Selected.Add((string)null, e => { int i = e.Selection; if (i >= 0 && i < shown.Count) { selected = shown[i]; ShowDetails(); } });
        switchButton = Ui.Button("Switch off", Switch);
        upButton = Ui.Button("Up", () => Move(-1));
        downButton = Ui.Button("Down", () => Move(1));
        topButton = Ui.Button("To top", ToTop);
        int rightX = pad * 2 + listW, rightW = w - rightX - pad;
        // The buttons in rows as wide as the details (the game's buttons have a minimum width that grows with the
        // interface size: at some sizes four don't fit in one row).
        var buttons = new[] { switchButton, upButton, downButton, topButton };
        int gap = Ui.S(6), rowH = buttons.Max(b => b.Height);
        var rowsOf = new List<List<UiElement>> { new List<UiElement>() };
        int used = 0;
        foreach (var b in buttons)
        {
            if (rowsOf[rowsOf.Count - 1].Count > 0 && used + gap + b.Width > rightW) { rowsOf.Add(new List<UiElement>()); used = 0; }
            used += (rowsOf[rowsOf.Count - 1].Count > 0 ? gap : 0) + b.Width;
            rowsOf[rowsOf.Count - 1].Add(b);
        }
        int actionsY = bottom - rowsOf.Count * rowH - (rowsOf.Count - 1) * gap;
        for (int r = 0; r < rowsOf.Count; r++)
        {
            int bx = rightX;
            foreach (var b in rowsOf[r]) { Ui.Add(window, b, bx, actionsY + r * (rowH + gap)); bx += b.Width + gap; }
        }
        // The card's header: the logo (64 at Small, smaller when the window is short, at least two lines of text), the
        // name and the author beside it; the details under it.
        int iconSide = Math.Min(rightW / 3, Math.Max(2 * (Ui.LineHeight + 4), Math.Min(Ui.S(64), (actionsY - top) / 4)));
        iconPixels = Math.Max(8, (int)Math.Round(iconSide * UiScaleFix.Scale));
        icon = Ui.Custom(iconSide, iconSide, DrawIcon);
        Ui.Add(window, icon, rightX, top);
        int textX = rightX + iconSide + pad, textW = Math.Max(Ui.S(40), rightW - iconSide - pad);
        nameLabel = Ui.Label("", textW); authorLabel = Ui.Label("", textW);
        int labelsY = top + Math.Max(0, (iconSide - 2 * nameLabel.Height) / 2);
        Ui.Add(window, nameLabel, textX, labelsY);
        Ui.Add(window, authorLabel, textX, labelsY + nameLabel.Height);
        Ui.SetColor(nameLabel, White); Ui.SetColor(authorLabel, Quiet);
        int detailsTop = top + iconSide + Ui.S(6);
        details = Ui.List(rightW, actionsY - Ui.S(6) - detailsTop);
        Ui.Add(window, details.View, rightX, detailsTop);
        details.Selected.Add((string)null, e => e.List.Selection = -1);     // text, not choices

        ModIcons.Want(rowIconPixels, iconPixels);     // both sizes are made from one decode
        selected = order.FirstOrDefault() ?? ModLoader.Mods.FirstOrDefault();
        Refresh();
    }

    // The list as staged, the selection kept.
    static void Refresh()
    {
        if (list == null) return;
        foreach (var m in ModLoader.Mods) if (!want.ContainsKey(m)) want[m] = IsOn(m);
        foreach (var m in want.Keys.Where(m => !ModLoader.Mods.Contains(m)).ToList()) want.Remove(m);
        // The order holds the mods that will run: on (or to be switched on), not ones that failed to load (listed after, in red).
        order.RemoveAll(m => !Wants(m) || Failed(m) || !ModLoader.Mods.Contains(m));
        foreach (var m in ModLoader.Mods.Where(m => Wants(m) && !Failed(m) && !order.Contains(m)).OrderBy(m => m.Loaded ? m.LoadIndex : int.MaxValue)) order.Add(m);
        shown = order.Concat(ModLoader.Mods.Where(m => !order.Contains(m)).OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)).Concat(ModLoader.Strays).ToList();
        var items = new List<string>(); var colours = new List<Color>();
        rows = new List<Row>();
        for (int i = 0; i < shown.Count; i++)
        {
            var m = shown[i];
            bool on = Wants(m);
            string no = (i + 1) + ". ", note = null; Color colour;
            if (m.Stray) { no = ""; note = "(not a mod)"; colour = Bad; }
            else if (Changed(m)) { if (!on) no = ""; note = on ? "(on when accepted)" : "(off when accepted)"; colour = Pending; }
            else if (m.RestartPending) { if (!on) no = ""; note = on ? "(on after a restart)" : "(off after a restart)"; colour = Pending; }
            else if (m.Loaded) { colour = m.Failures > 0 || m.Problem != null ? Bad : White; }
            else if (m.ManagedOff) { no = ""; note = "(off in mod manager)"; colour = Quiet; }
            else if (!m.Enabled) { no = ""; note = "(off)"; colour = m.Problem != null ? Bad : Quiet; }
            else { no = ""; note = "(not loaded)"; colour = Bad; }
            rows.Add(new Row { Prefix = no, Name = m.Name, Note = note, Version = !m.Stray && m.Version != null ? m.VersionText : null, Stray = m.Stray, Icon = m.Stray ? null : ModIcons.For(m, rowIconPixels, true) });
            items.Add(no + m.Name + (note != null ? "  " + note : ""));
            colours.Add(colour);
        }
        list.Items = items; list.ItemColors = colours;
        list.Selection = selected == null ? -1 : shown.IndexOf(selected);
        int visible = Math.Max(1, (list.View.Height - 4) / Math.Max(1, list.RowHeight));
        if (list.Selection >= 0 && (list.Selection < list.First || list.Selection >= list.First + visible)) list.First = Math.Max(0, list.Selection - visible / 2);     // keep it in view
        int pending = ModLoader.Mods.Count(Changed);
        Ui.SetColor(note, Quiet);
        if (WorksPatches.Unattributed != null) { Ui.SetText(note, Fit(WorksPatches.Unattributed, note.Width)); Ui.SetColor(note, Bad); Ui.Tooltip(note, WorksPatches.Unattributed); }
        else if (shown.Count == 0) Ui.SetText(note, "No mods installed: each mod is a folder in the game's Mods folder.");
        else if (pending > 0 || orderChanged) Ui.SetText(note, (pending > 0 ? pending + (pending == 1 ? " mod" : " mods") + " to switch" : "Load order changed") + ": Accept makes the changes" + (orderChanged ? " (the order from the next start)" : "") + ".");
        else if (ModLoader.Managed) Ui.SetText(note, "Your mod manager installs and updates these; switch and order them here.");
        else { KeyValuePair<string, string> w; Ui.SetText(note, Updates.Available.TryGetValue("UnderRailWorks", out w) ? "UnderRailWorks " + w.Key + " is out: " + w.Value : "Mods switch on and off when you accept, without a restart. Their settings: Options -> Works."); }
        ShowDetails();
    }

    static void ShowDetails()
    {
        if (details == null) return;
        var lines = new List<KeyValuePair<string, Color>>();
        var m = selected;
        int width = details.View.Width - Ui.S(16);
        Action<string, Color> add = (text, color) => { foreach (var part in Ui.Wrap(text, width)) lines.Add(new KeyValuePair<string, Color>(part, color)); };
        string name = m == null ? "" : m.Stray ? m.Name : m.Name + (m.Version != null ? "  " + m.VersionText : ""), author = m != null && !m.Stray && m.Author != null ? "by " + m.Author : "";
        Header(m, name, author);
        if (m == null) add("No mod selected.", Quiet);
        else if (m.Stray)
        {
            add("In the Mods folder, but not a mod: " + m.Error, Bad);
            add("Fix it in the Mods folder, then press Refresh.", Quiet);
        }
        else
        {
            if (WorksVersion.Parse(m.Works) != null) add("Needs UnderRailWorks " + WorksVersion.Parse(m.Works).Short() + " or newer", ModLoader.WorksTooOld(m) != null ? Bad : Quiet);
            lines.Add(new KeyValuePair<string, Color>("", Plain));
            if (Changed(m)) add(Wants(m) ? "Switched on when you accept" : "Switched off when you accept", Pending);
            string status = m.Loaded ? "Loaded" + (order.Contains(m) && !orderChanged ? ", " + Ordinal(order.IndexOf(m) + 1) + " in the load order" : "")
                : m.ManagedOff ? "Off in your mod manager (switch it on there)" : !m.Enabled ? "Off" : "Not loaded" + (m.Error != null ? ": " + m.Error : "");
            if (m.RestartPending) status = m.Enabled ? "Switched on: it starts when you next start the game" : "Switched off: it keeps running until you restart the game";
            add(status, m.RestartPending ? Pending : m.Loaded ? Good : !m.Enabled || m.ManagedOff ? Quiet : Bad);
            if (m.Problem != null) add("Problem: " + m.Problem, Bad);
            if (m.NeedsRestart) add("It starts only with the game (" + (m.Patcher != null ? "it changes the game's code before the game loads" : "it has no way to stop") + "): switching it on or off needs a restart.", Quiet);
            string message;
            if (messages.TryGetValue(m, out message)) add(message, message.StartsWith("Couldn't") ? Bad : Quiet);
            if (Wants(m))
            {
                var late = m.Requires.Select(d => ModLoader.Find(d.Id)).Where(d => d != null && order.IndexOf(d) > order.IndexOf(m)).ToList();
                if (late.Count > 0) add("Above " + string.Join(", ", late.Select(d => d.Name).ToArray()) + ", which it needs: it will still load after it.", Bad);
            }
            KeyValuePair<string, string> upd;
            if (Updates.Available.TryGetValue(m.Id, out upd)) add("Update: " + upd.Key + " is out (this is " + m.Version + "): " + upd.Value, Good);
            if (m.Loaded)
            {
                if (m.Warning != null) add("Note: " + m.Warning, Quiet);
                List<string> leftOut; lock (m.LeftOut) leftOut = m.LeftOut.ToList();
                if (leftOut.Count > 0) add("Partly supported: left out " + string.Join(", ", leftOut.Take(4).ToArray()) + (leftOut.Count > 4 ? " and " + (leftOut.Count - 4) + " more" : "")
                    + " (.NET Framework only, not in .NET 10). If something in the mod doesn't work, this may be why.", Bad);
                List<string> cantRun; lock (m.CantRun) cantRun = m.CantRun.ToList();
                if (cantRun.Count > 0) add("Probably won't work: " + string.Join(", ", cantRun.Take(3).ToArray()) + (cantRun.Count > 3 ? " and " + (cantRun.Count - 3) + " more" : "")
                    + " use .NET Framework parts .NET 10 doesn't have and can't run (they fail when used).", Bad);
                if (m.Failures > 0) add("Errors this session: " + m.Failures + " (last: " + m.LastFailure + "); see UnderRailWorks.log", Bad);
                List<string> off; lock (m.SwitchedOff) off = m.SwitchedOff.ToList();
                foreach (var s in off) add("Switched off: " + s + ". The rest of the mod still runs; restart the game to try again.", Bad);
                List<string> errs; lock (m.ContentErrors) errs = m.ContentErrors.ToList();
                foreach (var e in errs.Take(6)) add(e, Bad);
                if (errs.Count > 6) add("... and " + (errs.Count - 6) + " more (UnderRailWorks.log)", Bad);
                List<string> warns; lock (m.ContentWarnings) warns = m.ContentWarnings.ToList();
                foreach (var w in warns.Take(4)) add("Note: " + w, Quiet);
                if (warns.Count > 4) add("... and " + (warns.Count - 4) + " more notes (UnderRailWorks.log)", Quiet);
                List<string> shared; lock (m.Overlaps) shared = m.Overlaps.ToList();
                if (shared.Count > 0) add("Patches game code also patched by others (they may skip or change each other's patches): " + string.Join("; ", shared.Take(4).ToArray()) + (shared.Count > 4 ? "; and " + (shared.Count - 4) + " more (UnderRailWorks.log)" : ""), Quiet);
            }
            if (!string.IsNullOrEmpty(m.Description))
            {
                lines.Add(new KeyValuePair<string, Color>("", Plain));
                foreach (var line in m.Description.Split('\n')) add(line.Trim(), Plain);
            }
            lines.Add(new KeyValuePair<string, Color>("", Plain));
            if (m.Requires.Count > 0) add("Requires: " + string.Join(", ", m.Requires.Select(Describe).ToArray()), m.Requires.Any(d => Problem(d) != null) && Wants(m) ? Bad : Quiet);
            if (m.Optional.Count > 0) add("Works with: " + string.Join(", ", m.Optional.Select(Describe).ToArray()), Quiet);
            if (m.Incompatible.Count > 0) add("Not with: " + string.Join(", ", m.Incompatible.Select(d => d.Id).ToArray()), Quiet);
            var needed = Dependents(m).Where(Wants).ToList();
            if (needed.Count > 0) add("Needed by: " + string.Join(", ", needed.Select(d => d.Name).ToArray()), Quiet);
            if (m.Loaded && ModOptions.HasPage(m.Id)) add("Settings: Options -> Works -> " + m.Name, Quiet);
            var links = new[] { m.Homepage, m.License == null ? null : "Licence: " + m.License, m.Game == null ? null : "Made for UnderRail " + m.Game }.Where(l => l != null).ToList();
            if (links.Count > 0) add(string.Join("   ", links), Quiet);
        }
        details.Items = lines.Select(l => l.Key).ToList();
        details.ItemColors = lines.Select(l => l.Value).ToList();
        if (m != null) Log.Debug("mods screen: card " + m.Id + ": " + string.Join(" ", new[] { name, author }.Concat(lines.Select(l => l.Key)).Where(k => k.Length > 0).ToArray()));     // (tests read it)
        details.First = 0; details.Selection = -1;
        bool any = m != null && !m.Stray;
        Ui.Show(switchButton, any && !m.ManagedOff);     // that one is switched on in the mod manager
        if (any) Ui.SetText(switchButton, Wants(m) ? "Switch off" : "Switch on");
        Ui.Show(upButton, any && order.Contains(m) && order.Count > 1);
        Ui.Show(downButton, any && order.Contains(m) && order.Count > 1);
        Ui.Show(topButton, any && order.Contains(m) && order.IndexOf(m) > 0);
    }

    // One row of the list (the list drew its highlight): logo, number and name, then the note left and the version
    // right-aligned, all measured from the line height, each cut to fit.
    static void DrawRow(UiCanvas c, int index, Rectangle r, Color colour)
    {
        if (index < 0 || index >= rows.Count) return;
        var row = rows[index];
        int lh = Ui.LineHeight, side = Math.Min(rowIcon, r.Height - 2), pad = Ui.S(4);
        int textX = r.X + pad + rowIcon + pad, textW = Math.Max(Ui.S(20), r.Right - pad - textX);
        int y1 = r.Y + Math.Max(0, (r.Height - 2 * lh) / 2), y2 = y1 + lh;
        var t = row.Icon;
        if (t != null && !t.IsDisposed)
        {
            int big = Math.Max(t.Width, t.Height), w = side * t.Width / big, h = side * t.Height / big;
            c.DrawTexture(t, new Rectangle(r.X + pad + (rowIcon - w) / 2, r.Y + (r.Height - h) / 2, w, h), Color.White);
        }
        c.Text(Fit(row.Prefix + row.Name, textW), textX, y1, colour);
        string ver = row.Version, note = row.Note;
        int vw = ver == null ? 0 : Ui.TextWidth(ver), gap = Ui.S(8);
        if (note != null && vw > 0 && Ui.TextWidth(note) + gap + vw > textW) { ver = null; vw = 0; }     // no room for both: the note wins
        if (note != null) c.Text(Fit(note, textW - (vw > 0 ? vw + gap : 0)), textX, y2, colour);
        if (ver != null) c.Text(Fit(ver, textW), r.Right - pad - Math.Min(vw, textW), y2, colour == White ? Quiet : colour);
    }

    // The card's header for m (null: none selected): its logo (a mod's own, else the Works logo; none for what isn't a
    // mod), name and author, each cut to fit (the whole name in a tooltip then).
    static void Header(ModInfo m, string name, string author)
    {
        if (icon == null) return;
        bool mod = m != null && !m.Stray;
        Ui.Show(icon, mod);
        iconTexture = mod ? ModIcons.For(m, iconPixels, false) : null;
        string shown = Fit(name, nameLabel.Width - Ui.S(4));
        Ui.SetText(nameLabel, shown);
        Ui.Tooltip(nameLabel, shown != name ? name : null);
        Ui.SetText(authorLabel, Fit(author, authorLabel.Width - Ui.S(4)));
    }

    // The logo, kept to its shape and centred in the square.
    static void DrawIcon(UiCanvas c)
    {
        var t = iconTexture;
        if (t == null || t.IsDisposed) return;
        var b = c.Bounds;
        int big = Math.Max(t.Width, t.Height), w = b.Width * t.Width / big, h = b.Height * t.Height / big;
        c.DrawTexture(t, new Rectangle(b.X + (b.Width - w) / 2, b.Y + (b.Height - h) / 2, w, h), Color.White);
    }

    // Cut to a width, with "..." (a long name ran past the list's edge).
    static string Fit(string text, int width)
    {
        if (Ui.TextWidth(text) <= width) return text;
        while (text.Length > 1 && Ui.TextWidth(text + "...") > width) text = text.Substring(0, text.Length - 1);
        return text.TrimEnd() + "...";
    }

    static string Ordinal(int n) { int t = n % 100; string s = t >= 11 && t <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th"; return n + s; }

    // As staged: a requirement that won't be on is a problem.
    static string Problem(ModDependency d)
    {
        var m = ModLoader.Find(d.Id);
        return m == null ? "not installed" : d.Min != null && (m.Version == null || m.Version < d.Min) ? "version " + (m.Version == null ? "?" : m.VersionText) + " installed"
            : !Wants(m) ? "off" : null;
    }
    static string Describe(ModDependency d)
    {
        var m = ModLoader.Find(d.Id); var p = Problem(d);
        return (m != null ? m.Name : d.Id) + (d.Min != null ? " " + d.Min + "+" : "") + (p == null ? "" : " (" + p + ")");
    }
    static List<ModInfo> Dependents(ModInfo mod) { return ModLoader.Mods.Where(m => m != mod && m.Requires.Any(d => d.Id.Equals(mod.Id, StringComparison.OrdinalIgnoreCase))).ToList(); }

    // Staged: on brings what it requires (and theirs), off takes what requires it (and theirs), each noted.
    static void Switch()
    {
        var m = selected;
        if (m == null) return;
        bool on = !Wants(m);
        want[m] = on;
        messages.Remove(m);
        var queue = new Queue<ModInfo>(new[] { m });
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            var next = on ? cur.Requires.Select(d => ModLoader.Find(d.Id)).Where(d => d != null && !Wants(d)).ToList()
                          : Dependents(cur).Where(Wants).ToList();
            foreach (var d in next)
            {
                want[d] = on;
                messages[d] = on ? "Switched on with " + m.Name + ", which needs it." : "Switched off with " + m.Name + ", which it needs.";
                queue.Enqueue(d);
            }
        }
        Refresh();
    }

    static void Move(int by)
    {
        int i = order.IndexOf(selected), j = i + by;
        if (i < 0 || j < 0 || j >= order.Count) return;
        order[i] = order[j]; order[j] = selected;
        orderChanged = true; automatic = false;
        Refresh();
    }

    static void ToTop()
    {
        int i = order.IndexOf(selected);
        if (i <= 0) return;
        order.RemoveAt(i); order.Insert(0, selected);
        orderChanged = true; automatic = false;
        Refresh();
    }

    // The mods' own order (requirements, sortAfter / sortBefore, then names), without the player's.
    static void AutomaticOrder()
    {
        var keep = ModLoader.PlayerOrder;
        try { ModLoader.PlayerOrder = new List<string>(); order = ModLoader.Order(order.ToList()); }
        finally { ModLoader.PlayerOrder = keep; }
        orderChanged = true; automatic = true;
        Refresh();
    }

    // The Mods folder again: new mods listed (on when accepted, as mods.ini says), removed ones gone, changed DLLs
    // loaded again now (they're already on).
    static void Rescan()
    {
        List<ModInfo> gone;
        var added = ModLoader.Rescan(out gone);
        foreach (var m in added)
        {
            want[m] = m.Enabled && m.Error == null;
            messages[m] = m.Error != null ? "New: can't load: " + m.Error : m.Enabled ? "New: switched on when you accept." : "New (switched off).";
        }
        int reloads = ModReloader.RequestChanged();
        Notify.Log("Mods: " + (added.Count == 0 && gone.Count == 0 && reloads == 0 ? "nothing new in the Mods folder." :
            added.Count + " new, " + gone.Count + " removed" + (reloads > 0 ? ", " + reloads + " changed (loading again)" : "") + "."));
        if (added.Count > 0) selected = added[0];
        Refresh();
    }

    // The staged changes made: off first (what goes may be in the way of what comes), then on in the staged order, then
    // the order written. Closes the window unless something failed (then the reasons are shown).
    static bool HasData(ModInfo m) { return System.IO.Directory.Exists(System.IO.Path.Combine(m.Folder, "data")); }
    const string DataNote = "Its game files (its data folder) are fully in use after a restart: the game reads most of them once, at start.";

    static void Accept()
    {
        bool menu = false, failed = false, restart = false;
        if (profile != null) ModLoader.UseProfile(profile);
        foreach (var m in ModLoader.Mods.Where(m => !Wants(m) && IsOn(m)).ToList())
        {
            if (!IsOn(m)) continue;     // went with a mod switched off before it
            bool touched = TouchesMenu(m);
            var r = ModReloader.SwitchOff(m);
            if (r != null) { messages[m] = "Couldn't switch it off: " + r; failed = true; }
            else if (m.RestartPending) restart = true;
            else { menu |= touched; var left = ModScope.LeftBy(m.Id); if (left.Length > 0) messages[m] = "Its " + string.Join(", ", left) + " stay in the game until you restart it."; else if (HasData(m)) messages[m] = DataNote; }
        }
        Func<ModInfo, bool> off = m => !m.Loaded || (m.RestartPending && !m.Enabled);     // (a NeedsRestart mod switched off for the next start is still loaded)
        foreach (var m in order.Where(m => off(m) && Wants(m)).ToList())
        {
            if (!off(m)) continue;     // came with a mod switched on before it
            var r = ModReloader.SwitchOn(m);
            if (r != null) { messages[m] = "Couldn't switch it on: " + r; failed = true; }
            else { messages.Remove(m); if (HasData(m)) messages[m] = DataNote; menu |= TouchesMenu(m); if (m.RestartPending) restart = true; }
        }
        // Data folders (DataOverlay): what's read from now on follows the switch; what the game read at start (items,
        // characters, textures...) stays as it was until a restart.
        try { DataOverlayFiles.Use(ModLoader.All.Where(m => m.Loaded)); } catch (Exception ex) { Log.Warn("data: " + ex.Message); }
        if (orderChanged) ModLoader.SetPlayerOrder(automatic ? null : order.Where(IsOn).Select(m => m.Id).ToList());
        Log.Write("mods: Mods screen accepted" + (failed ? " (some failed)" : ""));
        if (restart) Notify.Log("Mods: some of these start only with the game: restart it for them to switch.");
        if (menu) rebuildMenu = true;
        if (failed)
        {
            want = ModLoader.Mods.ToDictionary(m => m, IsOn);
            orderChanged = false;
            Refresh();
            Notify.Log("Mods: some mods couldn't be switched; see the Mods screen.");
            return;
        }
        if (window != null) window.Close();
    }

    // Does mod change the main menu (its buttons, a texture, a handler on its creation, music)?
    static bool TouchesMenu(ModInfo m)
    {
        return MainMenu.HasButtons(m.Id) || AssetStore.Replaces(m.Id) || MainMenu.Created.HasOwner(m.Id) || ModScope.LeftBy(m.Id).Contains("music");
    }
    static bool rebuildMenu;
    // Mods were switched from elsewhere (Mods.Match): the main menu is built again (their buttons).
    internal static void MenuChanged() { rebuildMenu = true; }
    // Every update: the main menu built again once the window closed (not from inside a click on it).
    internal static void Tick()
    {
        if (!rebuildMenu || (window != null && window.IsOpen)) return;
        rebuildMenu = false;
        try { MainMenu.Rebuild(); } catch (Exception ex) { Log.Warn("main menu: building it again failed: " + ex.Message); }
    }

    // Profiles: save what's staged; use one (staged too, made on Accept); delete one.
    static void Profiles()
    {
        var names = ModLoader.Profiles().Take(6).ToList();     // the message box holds a few buttons
        var buttons = new List<string> { "Save as profile..." };
        buttons.AddRange(names.Select(n => "Use \"" + n + "\""));
        if (names.Count > 0) buttons.Add("Delete a profile...");
        buttons.Add("Cancel");
        string current = ModLoader.CurrentProfile;
        Ui.Choose(null, "Profiles", "A profile is a saved set of mods and their order." + (current != null ? " In use: " + current + "." : ""), i =>
        {
            if (i == 0)
                Ui.Ask(null, "Profile name:", current ?? "My mods", name =>
                {
                    bool ok = ModLoader.SaveProfile(name, ModLoader.Mods.Select(m => new KeyValuePair<string, bool>(m.Id, Wants(m))), order.Select(m => m.Id).ToList());
                    Notify.Log(ok ? "Mods: profile \"" + ModLoader.ProfileName(name) + "\" saved." : "Mods: couldn't save that profile.");
                }, "Save", " -_'()");
            else if (i >= 1 && i <= names.Count) UseProfile(names[i - 1]);
            else if (names.Count > 0 && i == names.Count + 1)
                Ui.Choose(null, "Delete a profile", "Delete which profile? (The mods themselves stay.)",
                    k => { if (k < names.Count && ModLoader.DeleteProfile(names[k])) Notify.Log("Mods: profile \"" + names[k] + "\" deleted."); }, names.Concat(new[] { "Cancel" }).ToArray());
        }, buttons.ToArray());
    }

    static void UseProfile(string name)
    {
        var p = ModLoader.ReadProfile(name);
        if (p == null) return;
        foreach (var kv in p.Switches)
        {
            var m = ModLoader.Find(kv.Key);
            if (m != null && Wants(m) != kv.Value) { want[m] = kv.Value; messages[m] = "Switched " + (kv.Value ? "on" : "off") + " by the profile \"" + name + "\"."; }
        }
        var wanted = p.Order.ToList();
        Func<ModInfo, int> rank = m => { int r = wanted.FindIndex(id => id.Equals(m.Id, StringComparison.OrdinalIgnoreCase)); return r < 0 ? int.MaxValue : r; };
        order = ModLoader.Mods.Where(Wants).OrderBy(rank).ThenBy(m => m.Loaded ? m.LoadIndex : int.MaxValue).ToList();
        orderChanged = wanted.Count > 0; automatic = false; profile = name;
        Refresh();
    }
}

// The logos on the Mods screen (ModIconPath picks the file: mod.json "icon", else icon.png, else the Works logo,
// UnderRailWorks\logo.png). Loaded when a mod's card is shown, scaled on the CPU to the pixels it is drawn at (the
// interface draws point-sampled: a 256 px picture drawn at 64 would come out jagged), kept while the screen is open
// and released when it closes, so a mod changed, reloaded or switched in between is read again. A file that can't be
// a logo (not a PNG, over 4 MB or 2048 px, doesn't decode) shows the Works logo, with one warning per file per session.
static class ModIcons
{
    sealed class Entry { public Texture2D Texture; public DateTime Stamp; public int Pixels; }
    static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> told = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    // Works' own logo: logo.png beside UnderRailWorks.dll (assets/logo/logo-256.png, shipped by build.sh).
    internal static string WorksLogo
    {
        get
        {
            string dir = null;
            try { dir = System.IO.Path.GetDirectoryName(typeof(ModIcons).Assembly.Location); } catch { }
            var f = string.IsNullOrEmpty(dir) ? null : System.IO.Path.Combine(dir, "logo.png");
            return f != null && System.IO.File.Exists(f) ? f : WorksHome.File("logo.png");
        }
    }

    // The sizes the screen draws a logo at (list rows, the card): a file is decoded once and scaled to each.
    static int[] sizes = new int[0];
    internal static void Want(params int[] pixels) { sizes = pixels.Distinct().ToArray(); }

    // The picture for mod's card (row false) or list row (row true), pixels on its longer side (null: none could be
    // loaded, not even the Works logo). Rows are quiet in the log where the card tells the same.
    internal static Texture2D For(ModInfo mod, int pixels, bool row)
    {
        string problem;
        var path = ModIconPath.Resolve(mod.Folder, mod.IconKey, out problem);
        if (problem != null) Tell(mod.Id + "|" + problem, "mods screen: " + mod.Id + "/mod.json: " + problem + (path != null ? "; its icon.png is shown" : "; the Works logo is shown"));
        Texture2D t = path == null ? null : Load(path, pixels, mod.Id, row);
        if (t != null) return t;
        t = Load(WorksLogo, pixels, null, row);
        if (t != null && !row) Log.Debug("mods screen: icon " + mod.Id + ": the Works logo (" + (path == null ? "it has no icon.png" : "its icon couldn't be used") + ")");
        return t;
    }

    static Texture2D Load(string path, int pixels, string mod, bool row)
    {
        DateTime stamp;
        try { stamp = System.IO.File.GetLastWriteTimeUtc(path); } catch { stamp = DateTime.MinValue; }
        Entry e;
        string key = path + "|" + pixels;
        if (cache.TryGetValue(key, out e))
        {
            if (e.Stamp == stamp && e.Pixels == pixels && e.Texture != null && !e.Texture.IsDisposed)
            {
                if (mod != null && !row) Log.Debug("mods screen: icon " + mod + ": " + System.IO.Path.GetFileName(path) + " " + e.Texture.Width + "x" + e.Texture.Height + " px (cached)");
                return e.Texture;
            }
            if (e.Texture != null) e.Texture.Dispose();
            cache.Remove(key);
        }
        string who = mod ?? "the Works logo";
        int w, h;
        var why = ModIconPath.Check(path, out w, out h);
        if (why != null) { Tell(path + "|" + stamp.Ticks + "|" + why, "mods screen: " + who + ": icon " + path + ": " + why + (mod != null ? "; the Works logo is shown" : "")); return null; }
        var g = AssetStore.Device;
        if (g == null) return null;
        Texture2D source = null;
        try
        {
            using (var s = System.IO.File.OpenRead(path)) source = Texture2D.FromStream(g, s);
            var px = new Color[source.Width * source.Height];
            source.GetData(px);
            int tw, th;
            Texture2D result = null;
            foreach (var size in sizes.Contains(pixels) ? sizes : sizes.Concat(new[] { pixels }).ToArray())     // every size the screen draws, from this one decode
            {
                string k = path + "|" + size;
                Entry old;
                if (cache.TryGetValue(k, out old)) { if (old.Texture != null) old.Texture.Dispose(); cache.Remove(k); }
                var scaled = Scale(px, source.Width, source.Height, size, out tw, out th);
                var t = new Texture2D(g, tw, th);
                t.SetData(scaled);
                cache[k] = new Entry { Texture = t, Stamp = stamp, Pixels = size };
                if (size == pixels) result = t;
                if (mod != null) Log.Debug("mods screen: icon " + mod + ": " + System.IO.Path.GetFileName(path) + " " + source.Width + "x" + source.Height + ", shown at " + tw + "x" + th + " px");
            }
            return result;
        }
        catch (Exception ex) { Tell(path + "|" + stamp.Ticks + "|decode", "mods screen: " + who + ": icon " + path + ": couldn't be read as a picture (" + ex.Message + ")" + (mod != null ? "; the Works logo is shown" : "")); return null; }
        finally { if (source != null) source.Dispose(); }
    }

    // px (w x h, straight alpha as decoded) premultiplied (as the game's textures are) and averaged down to fit
    // pixels x pixels, its shape kept (a smaller picture is enlarged by repeating pixels).
    static Color[] Scale(Color[] px, int w, int h, int pixels, out int tw, out int th)
    {
        int big = Math.Max(w, h);
        tw = Math.Max(1, pixels * w / big); th = Math.Max(1, pixels * h / big);
        var o = new Color[tw * th];
        for (int y = 0; y < th; y++)
        {
            int y0 = (int)((long)y * h / th), y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * h / th));
            for (int x = 0; x < tw; x++)
            {
                int x0 = (int)((long)x * w / tw), x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * w / tw));
                long r = 0, gr = 0, b = 0, a = 0, n = 0;
                for (int sy = y0; sy < y1; sy++)
                    for (int sx = x0; sx < x1; sx++)
                    {
                        var c = px[sy * w + sx];
                        r += c.R * c.A; gr += c.G * c.A; b += c.B * c.A; a += c.A; n++;
                    }
                o[y * tw + x] = new Color((int)(r / 255 / n), (int)(gr / 255 / n), (int)(b / 255 / n), (int)(a / n));
            }
        }
        return o;
    }

    static void Tell(string key, string line) { if (told.Add(key)) Log.Warn(line); }

    // The screen closed: every logo released.
    internal static void Release()
    {
        foreach (var e in cache.Values) if (e.Texture != null && !e.Texture.IsDisposed) e.Texture.Dispose();
        cache.Clear();
    }
}
}
