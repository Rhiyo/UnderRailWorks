// underrail.exe.config belongs to whoever starts the game on Windows: .NET Framework reads one <exe>.config with one
// app-domain manager. Works' names UnderRailWorks.Start; mods for the stock game may ship their own (VaultVox's names
// its UnderrailVaultVox.dll, Dec 2026), and only one of them can start. The patcher keeps another program's config
// beside itself before putting Works' in (underrail.exe.config.<its manager>.backup) and says so; --uninstall deletes
// the config only when it is Works', and puts the kept one back when that program's DLL is still there (VaultVox's
// config without its DLL stops the game from starting). The launcher logs both at each start (Launcher.cs). Mod managers
// copy the start files in themselves: Works can't keep another config there, only log it afterwards
// (docs/internal/install-method.md). Tests: tools/check-release.sh ("another mod's underrail.exe.config").
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

static partial class Patcher
{
    const string Config = "underrail.exe.config";

    // The config at path: null when missing or Works' own; otherwise the app-domain manager's assembly it names ("" when
    // it names none: someone else's settings, still not Works').
    internal static string OtherConfigManager(string path)
    {
        if (!File.Exists(path)) return null;
        string text;
        try { text = File.ReadAllText(path); } catch { return ""; }
        if (text.Contains("UnderRailWorks.Start") || text.Contains("UnderRailWorksStart")) return null;
        var m = Regex.Match(text, "appDomainManagerAssembly\\s+value\\s*=\\s*\"\\s*([^\",]+)");
        return m.Success ? m.Groups[1].Value.Trim() : "";
    }

    static string ConfigBackupName(string manager)
    {
        string safe = new string((manager ?? "").Where(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-').ToArray());
        return Config + "." + (safe.Length > 0 ? safe : "other") + ".backup";
    }

    static string Owner(string manager) { return manager.Length > 0 ? "another mod's (it starts " + manager + ".dll)" : "not Works' (it names no app-domain manager)"; }

    // Before Works' config is copied in: another program's is kept as underrail.exe.config.<manager>.backup.
    static List<string> KeepOtherConfig(string dir)
    {
        var notes = new List<string>();
        string path = Path.Combine(dir, Config), manager = OtherConfigManager(path);
        if (manager == null) return notes;
        string backup = Path.Combine(dir, ConfigBackupName(manager));
        File.Copy(path, backup, true);
        notes.Add("The game folder's " + Config + " was " + Owner(manager) + ". It is kept as " + Path.GetFileName(backup)
            + ": the file starts one program on Windows (only one can own it), so with Works' copy in its place " + (manager.Length > 0 ? manager : "that program")
            + " no longer starts by itself (a mod for the stock game can still be loaded through Works if it has a Works entry). "
            + "Uninstalling Works (--uninstall) puts it back.");
        return notes;
    }

    // Works' own config (src/Start/underrail.exe.config, built into the patcher by build.sh).
    static void WriteWorksConfig(string dir)
    {
        using (var s = typeof(Patcher).Assembly.GetManifestResourceStream(Config))
        {
            if (s == null) throw new Exception("the patcher has no " + Config + " inside (a build problem)");
            using (var to = File.Create(Path.Combine(dir, Config))) s.CopyTo(to);
        }
    }

    // --uninstall: the config goes only when it is Works'; a kept one comes back when its program is still there.
    static List<string> RemoveConfig(string dir)
    {
        var notes = new List<string>();
        string path = Path.Combine(dir, Config), manager = OtherConfigManager(path);
        if (File.Exists(path))
        {
            if (manager == null) File.Delete(path);
            else notes.Add("Kept " + Config + ": it is " + Owner(manager) + ".");
        }
        var kept = Directory.GetFiles(dir, Config + ".*.backup").OrderByDescending(File.GetLastWriteTimeUtc).ToList();
        foreach (string backup in kept)
        {
            string name = Path.GetFileName(backup), owner = OtherConfigManager(backup) ?? "";
            if (File.Exists(path)) { notes.Add("Kept " + name + " (" + Config + " is there already): rename it to " + Config + " to use it instead."); continue; }
            if (owner.Length > 0 && !File.Exists(Path.Combine(dir, owner + ".dll")))
            {
                notes.Add("Kept " + name + " but didn't put it back: it starts " + owner + ".dll, which isn't in the game folder any more (the game wouldn't start). Rename it to " + Config + " if you install that mod again.");
                continue;
            }
            File.Move(backup, path);
            notes.Add("Put back " + Config + " from " + name + (owner.Length > 0 ? ": it starts " + owner + ".dll again." : "."));
        }
        return notes;
    }

    // For the launcher's log at each start (Launcher.cs): the game folder's config when it isn't Works', and kept ones.
    internal static List<string> ConfigNotes(string dir)
    {
        var notes = new List<string>();
        string manager = OtherConfigManager(Path.Combine(dir, Config));
        if (manager != null)
            notes.Add(Config + " in the game folder is " + Owner(manager) + ": on Windows that program starts and Works doesn't (under Wine/Proton the file isn't read). Only one can own the file.");
        foreach (string backup in Directory.GetFiles(dir, Config + ".*.backup"))
            notes.Add("another program's " + Config + " kept as " + Path.GetFileName(backup) + " (the patcher put Works' in its place; --uninstall puts it back)");
        return notes;
    }
}
