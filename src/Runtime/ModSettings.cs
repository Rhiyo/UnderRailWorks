// UnderRailWorks: a mod's own settings, in config\<mod id>.ini in Works' folder (WorksHome: <game>\UnderRailWorks, or a
// mod manager's profile, so each profile has its own), readable text like UnderRailWorks.ini. Not in the mod's folder:
// replacing that folder (an update, a mod manager's reinstall) would take the player's settings with it.
// The mod passes its defaults as ini text (with comments) on first use; the file is written from them when missing,
// and later edits keep the file's lines and comments.
// Every file Works writes starts with the reserved line "@version=1" (the file format's version; ModIni has the line
// rules). Lines whose key starts with '@' are Works' own: kept in the file, never among the mod's keys.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// A mod's settings file (config\<id>.ini in Works' folder) as raw keys and values (ModConfig is the typed way).
public sealed class ModSettings
{
    static readonly Dictionary<string, ModSettings> All = new Dictionary<string, ModSettings>(StringComparer.OrdinalIgnoreCase);

    // The mod's id.
    public string Mod { get; private set; }
    // The full path of its settings file: config\<id>.ini in Works' folder (not the mod's folder).
    public string Path { get; private set; }
    readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    // Bumped on every change, so code reading settings per frame can keep its own copy.
    public int Changes { get; private set; }

    // The file's format version (its "@version=" line: ModIni), 0 for a file without one.
    internal int FormatVersion { get; private set; }

    ModSettings(string mod, string defaults)
    {
        Mod = mod;
        Path = FileOf(mod);
        try
        {
            if (!File.Exists(Path) && defaults != null) { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)); File.WriteAllText(Path, ModIni.WithFormat(defaults)); }
            if (File.Exists(Path)) Parse(File.ReadAllLines(Path));
        }
        catch (Exception ex) { Log.Warn("mods: " + mod + ": settings: " + ex.Message); }
    }

    // config\<id>.ini in Works' folder (characters a file name can't have become _).
    internal static string FileOf(string mod)
    {
        var name = new string(mod.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        return WorksHome.File(System.IO.Path.Combine("config", name + ".ini"));
    }

    // The mod's settings (made on first use).
    internal static ModSettings For(string mod, string defaults = null)
    {
        ModSettings s;
        if (!All.TryGetValue(mod, out s)) All[mod] = s = new ModSettings(mod, defaults);
        else if (defaults != null && !File.Exists(s.Path))
        {
            // Made first without defaults (the mod read Settings before GetConfig): the file is written from them now.
            try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(s.Path)); File.WriteAllText(s.Path, ModIni.WithFormat(defaults)); s.ReadAgain(); }
            catch (Exception ex) { Log.Warn("mods: " + mod + ": settings: " + ex.Message); }
        }
        return s;
    }

    // Reads the file again (works.reload: the player edited it). True when it was read.
    internal bool ReadAgain()
    {
        try
        {
            if (!File.Exists(Path)) return false;
            var lines = File.ReadAllLines(Path);
            values.Clear();
            Parse(lines);
            Changes++;
            return true;
        }
        catch (Exception ex) { Log.Warn("mods: " + Mod + ": settings: " + ex.Message); return false; }
    }
    internal static IEnumerable<ModSettings> Every { get { return All.Values.ToList(); } }

    void Parse(IEnumerable<string> lines) { works.Clear(); FormatVersion = ModIni.Parse(lines, values, works); }

    // Works' own "@" lines in the mod's file (e.g. "@window.<id>": where the player left a mod's Ui.Window): never
    // among the mod's keys, so they can't meet a key of the mod's. key without the '@'.
    readonly Dictionary<string, string> works = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    internal string WorksGet(string key) { string v; return works.TryGetValue("@" + key, out v) ? v : null; }
    internal void WorksSet(string key, string value)
    {
        if (ModIni.ValueProblem(value) != null || ModIni.KeyProblem(key) != null) return;
        if (string.Equals(WorksGet(key), value, StringComparison.Ordinal)) return;
        works["@" + key] = value;
        Write(lines => ModIni.Set(lines, "@" + key, value));
    }

    // key's value (any case) as read from the file (trimmed) or as last Set; null when there's no such key. Hand edits
    // to the file while the game runs are seen after works.reload.
    public string Get(string key) { string v; return values.TryGetValue(key, out v) ? v : null; }
    // Every key in the file (e.g. to clear a mod's own saved entries); not Works' own "@" lines.
    public IList<string> Keys { get { return values.Keys.ToList(); } }

    // key as on/off: 1, on, true or 0, off, false (any case); fallback when missing or anything else.
    public bool Bool(string key, bool fallback) { return ParseBool(Get(key), fallback); }
    // Bool's and Int's reading of a value (also for SettingsPage rows on another store).
    internal static bool ParseBool(string value, bool fallback)
    {
        string v = (value ?? "").Trim().ToLowerInvariant();
        if (v == "1" || v == "on" || v == "true") return true;
        if (v == "0" || v == "off" || v == "false") return false;
        return fallback;
    }
    internal static int ParseInt(string value, int fallback, int min, int max) { return ModIni.ParseInt(value, fallback, min, max); }

    // key as a whole number (a trailing % is allowed), kept within min..max; fallback (as given, not kept within them)
    // when missing or not a number.
    public int Int(string key, int fallback, int min, int max) { return ParseInt(Get(key), fallback, min, max); }

    // Changes the value now and in the file (its "key=" line, however spaced, the last one when the key is there twice
    // as that is the one read, or a new line at the end; other lines and comments kept). Nothing happens when the value
    // is the same (a change of case is a change: "Fast" to "fast" is written). A failed write is logged. A ModConfig sees it on Reload. Throws ArgumentException for a
    // key or value that wouldn't read back as written: a key that is empty, has '=' or a line break, or starts with
    // ';', '#', '[' or '@'; a value with a line break.
    public void Set(string key, string value)
    {
        var problem = ModIni.KeyProblem(key);
        if (problem != null) throw new ArgumentException(problem + ": \"" + key + "\"", "key");
        problem = ModIni.ValueProblem(value);
        if (problem != null) throw new ArgumentException(problem + " (" + key + ")", "value");
        if (string.Equals(Get(key), value, StringComparison.Ordinal)) return;
        values[key] = value;
        Changes++;
        Write(lines => ModIni.Set(lines, key, value));
    }

    // Removes the key now and from the file (every "key=" line of it; other lines and comments kept): a ModConfig or
    // a mod reading it with a fallback then gets its default again. False: the key isn't there (nothing changes).
    public bool Remove(string key)
    {
        if (key == null || !values.Remove(key)) return false;
        Changes++;
        Write(lines => lines.Where(l => { int eq = l.IndexOf('='); var t = l.TrimStart(); return !(eq > 0 && !t.StartsWith(";") && !t.StartsWith("#") && string.Equals(l.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase)); }).ToList());
        return true;
    }

    void Write(Func<IEnumerable<string>, List<string>> change)
    {
        try
        {
            var lines = change(File.Exists(Path) ? File.ReadAllLines(Path) : new string[0]);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            string temp = Path + ".tmp";
            File.WriteAllText(temp, string.Join("\n", lines) + "\n");
            UnderRailWorks.Internal.FileRetry.Replace(temp, Path);     // again for a moment when an antivirus or sync tool holds the file
        }
        catch (Exception ex) { Log.Warn("mods: " + Mod + ": could not write settings: " + ex.Message); }
    }
}
}
