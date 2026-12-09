// UnderRailWorks: what's wrong with the mods, told to the player without opening the Mods screen or the log (as SMAPI's
// "skipped mods" and tModLoader's load errors are): mods switched on that didn't load (ModInfo.Error), files and
// folders in Mods that aren't mods (ModLoader.Strays), a mod that removed Works' own patches (ModInfo.Problem,
// WorksPatches.Unattributed), a mod's handler Works switched off after repeated errors (ModInfo.SwitchedOff), content
// of a mod's that couldn't be added (ModInfo.ContentErrors: a clashing quest or feat id, a content pack's error). The main menu's Mods button says how many ("Mods (2 problems)"), and once per start (and
// again for problems found later) the game's message box lists them, with a button to the Mods screen.
using System;
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks;

namespace UnderRailWorks.Internal
{
static class ModProblems
{
    // Switched on, meant to run now, and not running: a load failure, a missing requirement, a refused id...
    // (not one switched off, off in a mod manager, or waiting for a restart).
    internal static bool Failed(ModInfo m) { return m.Enabled && !m.Loaded && !m.ManagedOff && !m.RestartPending && m.Error != null; }

    // One line per problem, "<name>: <why>", in the Mods screen's order (failed mods, then what isn't a mod).
    internal static List<string> Lines()
    {
        var lines = new List<string>();
        foreach (var m in ModLoader.Mods.Where(Failed)) lines.Add(m.Name + ": " + m.Error);
        foreach (var m in ModLoader.Mods.Where(m => m.Problem != null)) lines.Add(m.Name + ": " + m.Problem);
        foreach (var m in ModLoader.Mods) lock (m.SwitchedOff) foreach (var s in m.SwitchedOff) lines.Add(m.Name + ": " + s);
        foreach (var m in ModLoader.Mods.Where(m => m.Loaded)) lock (m.ContentErrors) foreach (var s in m.ContentErrors) lines.Add(m.Name + ": " + s);
        if (WorksPatches.Unattributed != null) lines.Add(WorksPatches.Unattributed);
        foreach (var m in ModLoader.Strays) lines.Add(m.Name + " (not a mod): " + m.Error);
        return lines;
    }

    // Content of mod's Works couldn't add (the rest of the mod runs): logged as an error (log false: the caller logged
    // it), on its card, counted in the
    // main menu's problems and told once (Tell).
    internal static void ContentError(string mod, string what, bool log = true)
    {
        if (log) Log.Error("mods: " + mod + ": " + what);
        var m = ModLoader.Find(mod);
        if (m == null) return;
        lock (m.ContentErrors) { if (m.ContentErrors.Contains(what)) return; m.ContentErrors.Add(what); }
        if (!Hud.Exists) Changed();
    }

    // Something in a mod's content that loaded anyway but is likely a mistake (a content pack's unknown key): on its
    // card only, not counted in the main menu's problems, so a harmless typo doesn't bring up a notice at every start.
    internal static void ContentWarning(string mod, string what)
    {
        var m = ModLoader.Find(mod);
        if (m == null) return;
        lock (m.ContentWarnings) if (!m.ContentWarnings.Contains(what)) m.ContentWarnings.Add(what);
    }

    // The main menu's Mods button: always "Mods" (a count in words, or a sign, didn't fit the game's button font and
    // widths); with problems its text is red (Tint). The count is in the log and the notice; the Mods screen lists them.
    internal static string ButtonText()
    {
        int n = 0;
        try { n = Lines().Count; } catch (Exception ex) { Log.Warn("mods: counting problems: " + ex.Message); }
        problems = n > 0;
        if (n != lastCount) { lastCount = n; Log.Write("mods: the main menu's Mods button " + (n == 0 ? "is plain" : "is red: " + n + (n == 1 ? " problem" : " problems"))); }
        return "Mods";
    }
    static int lastCount = -1;
    static bool problems;
    // The button's text colour when not hovered (zt.a, a field that shares its name with methods): red with problems,
    // else the colour the game gave it.
    static readonly System.Reflection.FieldInfo TextColour = typeof(zt).GetField("a", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
    static readonly Microsoft.Xna.Framework.Color Warning = new Microsoft.Xna.Framework.Color(230, 60, 40);
    static zt tinted; static object normal;
    static void Tint()
    {
        if (Button == null || TextColour == null) return;
        if (tinted != Button) { tinted = Button; normal = TextColour.GetValue(Button); }
        TextColour.SetValue(Button, problems ? (object)Warning : normal);
    }
    static string lastText = "Mods";

    static readonly HashSet<string> told = new HashSet<string>(StringComparer.Ordinal);
    static bool pending, showing, openMods;

    // The button as placed on the menu now (MainMenu.Built), to change its text when problems come or go.
    internal static zt Button;
    // Something changed (the Mods screen's Accept or Refresh, a mod's problem found): the button's text follows.
    internal static void Changed()
    {
        try { if (Button != null) { Button.Text = ButtonText(); Tint(); } } catch (Exception ex) { Log.Warn("mods: the Mods button: " + ex.Message); }
    }
    // The player has seen the Mods screen, which shows every problem: none of those is told again.
    internal static void Seen()
    {
        try { foreach (var l in Lines()) told.Add(l); pending = false; } catch (Exception ex) { Log.Warn("mods: problems: " + ex.Message); }
        Changed();
    }


    // On the main menu: the notice is due when there's a problem not told yet this start.
    internal static void Tell()
    {
        try { if (!Hud.Exists && Lines().Any(l => !told.Contains(l))) pending = true; }
        catch (Exception ex) { Log.Warn("mods: problems: " + ex.Message); }
    }

    // Every update: the notice once a screen is up for it (not over Works' own health notice, not in a game).
    internal static void Tick()
    {
        if (openMods && !showing) { openMods = false; try { ModManager.Open(); } catch (Exception ex) { Log.Warn("mods screen: " + ex.Message); } }
        if (!pending || showing || Hud.Exists || WorksHealth.Showing || UiPopups.Screen() == null || ModManager.IsOpen) return;
        pending = false;
        try
        {
            var lines = Lines().Where(l => !told.Contains(l)).ToList();
            if (lines.Count == 0) return;
            // Names only (the reasons are long: the Mods screen has them), so the box fits any screen.
            Func<IEnumerable<string>, string> names = all => { var l = all.ToList(); return string.Join(", ", l.Take(6).ToArray()) + (l.Count > 6 ? " and " + (l.Count - 6) + " more" : ""); };
            Func<ModInfo, string, bool> untold = (m, why) => !told.Contains(m.Name + ": " + why);
            var failed = ModLoader.Mods.Where(m => Failed(m) && untold(m, m.Error)).Select(m => m.Name).ToList();
            var broke = ModLoader.Mods.Where(m => m.Problem != null && untold(m, m.Problem)).Select(m => m.Name).ToList();
            var off = ModLoader.Mods.Where(m => { lock (m.SwitchedOff) return m.SwitchedOff.Any(s => untold(m, s)); }).Select(m => m.Name).ToList();
            var content = ModLoader.Mods.Where(m => m.Loaded && m.ContentErrors.Any(s => untold(m, s))).Select(m => m.Name).ToList();
            var strays = ModLoader.Strays.Where(m => !told.Contains(m.Name + " (not a mod): " + m.Error)).Select(m => m.Name).ToList();
            var parts = new List<string>();
            if (failed.Count > 0) parts.Add("Not loaded: " + names(failed) + ".");
            if (broke.Count > 0) parts.Add("Removed UnderRailWorks' own patches (put back; other mods' may be gone until a restart): " + names(broke) + ".");
            if (WorksPatches.Unattributed != null && !told.Contains(WorksPatches.Unattributed)) parts.Add("A mod removed UnderRailWorks' own patches (put back).");
            if (content.Count > 0) parts.Add("Some of their content couldn't be added (the rest runs): " + names(content) + ".");
            if (off.Count > 0) parts.Add("Part of it kept failing and was switched off until a restart (the rest still runs): " + names(off) + ".");
            if (strays.Count > 0) parts.Add("In the Mods folder, but not mods: " + names(strays) + ".");
            string text = string.Join("\n", parts.ToArray()) + "\n\nThe Mods screen says why and what to do.";
            if (!Ui.Choose(null, "Mods", text, i => { showing = false; if (i == 0) openMods = true; Log.Write("mods: the notice closed (" + (i == 0 ? "Open Mods" : "OK") + ")"); }, "Open Mods", "OK")) { pending = true; return; }
            showing = true;
            foreach (var l in lines) told.Add(l);
            Log.Always("mods: told the player: " + text.Replace("\n\n", "\n").Replace("\n", " | "));
        }
        catch (Exception ex) { Log.Warn("mods: telling the player: " + ex.Message); }
    }
}
}
