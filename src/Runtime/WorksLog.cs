// UnderRailWorks.log: written on every run, in Works' folder (<game>\UnderRailWorks, or a mod manager's profile's
// UnderRailWorks folder: the folder players are told to look in, with UnderRailLauncher.log), the run before kept as
// UnderRailWorks.old.log. It starts with a header (Works, the game,
// the system, .NET, the desktop) and the mods list once they're loaded; each line has its time, level and source:
//   19:12:59.123 [Info ] mods: loaded MyMod 1.2.0 (MyMod.dll, MyMod.Main)
// The levels written are UnderRailWorks.ini's Log (error, warn, info (default), debug); errors are always written.
// LogConsole=1 mirrors it to a console window (Windows) or, under Wine/Proton, the process's standard error (the
// terminal the game was started from, or Steam's console log). The game's own Trace output (its logger and the exceptions it catches) comes in as
// source "game". Mods write through their ModLog (WorksMod.Log), or WorksLog.Write; WorksLog.Written hands them the lines.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// How important a line in UnderRailWorks.log is, most important first. UnderRailWorks.ini's Log says down to which
// level lines are written (WorksLog.Level); errors are always written.
public enum LogLevel
{
    // Something failed (a mod's handler threw, a file couldn't be read): always written.
    Error = 0,
    // Something went wrong that the game or the mod carries on from.
    Warn = 1,
    // What happened: mods loaded, settings chosen, zones, saves. Written by default.
    Info = 2,
    // Details for finding a bug, many lines a minute: written only with Log=debug.
    Debug = 3,
}

// One line of UnderRailWorks.log, as WorksLog.Written hands it to mods.
public sealed class LogLine
{
    internal LogLine() { }
    // When it was written (local time).
    public DateTime Time { get; internal set; }
    // Its level.
    public LogLevel Level { get; internal set; }
    // Who wrote it, as the file shows it before the text: a Works area ("saves", "ui"), "mods: <id>" for a mod's
    // ModLog, "game" for the game's own Trace output, or what WorksLog.Write was given (as given; empty when it was
    // given null or empty, its whole text then being Text). Empty for a Works line without an "area: " start.
    public string Source { get; internal set; }
    // The text after the source.
    public string Text { get; internal set; }
    // The line as the file has it ("19:12:59.123 [Info ] source: text").
    public override string ToString() { return Log.Format(Time, Level, Source, Text); }
}

// UnderRailWorks.log, low level: write a line at any level under any source, see the lines as they're written, and
// where the file is. A mod's own lines usually go through its ModLog (WorksMod.Log), which is built on Write with the
// source "mods: <id>".
public static class WorksLog
{
    // The log file: UnderRailWorks.log in Works' folder (the game folder's UnderRailWorks folder, or a mod manager's
    // profile's), rewritten on every run.
    public static string Path { get { return Log.FilePath; } }
    // The previous run's log (UnderRailWorks.old.log next to it): kept when a run starts, the one before it deleted.
    public static string OldPath { get { return Log.OldFilePath; } }
    // The most detailed level written: UnderRailWorks.ini's Log (error, warn, info, debug; Info when it's missing or
    // not one of those; 0 = Error, 1 = Debug as the ini's old on/off). Read once at launch.
    public static LogLevel Level { get { return Log.Level; } }
    // True when lines of this level are written (Error always is): check it before building a costly Debug line.
    public static bool IsWritten(LogLevel level) { return level <= Log.Level || level == LogLevel.Error; }
    // Writes "source: text" at level, from any thread, when the level is written (WorksLog.IsWritten). Each line of a
    // text with line breaks gets the time and level, the lines after the first indented instead of the source. source: a short name (e.g. a mod's id or "mods: <id>"); null or
    // empty writes the text alone.
    public static void Write(LogLevel level, string source, string text)
    {
        Log.Add(level, source ?? "", text ?? "");     // "": no source (LogLine.Source stays empty, the text isn't split)
    }
    // Runs for each line written to the log (any level written, from any thread), on the game's thread once a frame
    // after it was written, in order. A line written by a handler comes on the next frame. Only lines written while a
    // handler is added are kept for it (at most 2000 a frame: more are dropped, and the next line says how many).
    public static readonly Hook<Action<LogLine>> Written = new Hook<Action<LogLine>>("WorksLog.Written");
}
}

namespace UnderRailWorks.Internal
{

// Works' own lines: Write (Info), Debug, Warn, Error; Always writes whatever the level is.
public static class Log
{
    internal static readonly object Gate = new object();
    static bool started;
    static StreamWriter file;
    static TextWriter console;
    static List<string> held;     // lines written while the header is made (reading the ini may log): after it
    static LogLevel? level;

    internal static string FilePath { get { return WorksHome.File("UnderRailWorks.log"); } }
    internal static string OldFilePath { get { return WorksHome.File("UnderRailWorks.old.log"); } }

    // UnderRailWorks.ini's Log, read once (the first line written reads it).
    internal static LogLevel Level
    {
        get
        {
            if (level.HasValue) return level.Value;
            level = LogLevel.Info;     // while the ini is read (it may log)
            level = FixSettings.LogLevel;
            return level.Value;
        }
    }
    // True when Debug lines are written: check before building a costly one.
    public static bool DebugOn { get { return Level >= LogLevel.Debug; } }

    // An Info line ("area: text").
    public static void Write(string line) { if (Level >= LogLevel.Info) Add(LogLevel.Info, null, line); }
    // A Debug line: details only written with Log=debug.
    public static void Debug(string line) { if (Level >= LogLevel.Debug) Add(LogLevel.Debug, null, line); }
    // A Warn line: something went wrong that the game carries on from.
    public static void Warn(string line) { if (Level >= LogLevel.Warn) Add(LogLevel.Warn, null, line); }
    // An Error line, always written.
    public static void Error(string line) { Add(LogLevel.Error, null, line); }
    // Written whatever Log says, as Info: for messages the player must be able to find (the game closes after them).
    public static void Always(string line) { Add(LogLevel.Info, null, line); }

    internal static string Format(DateTime time, LogLevel lv, string source, string text)
    {
        return time.ToString("HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture) + " " + Tag(lv) + " " + (string.IsNullOrEmpty(source) ? text : source + ": " + text);
    }
    static string Tag(LogLevel lv)
    {
        switch (lv) { case LogLevel.Error: return "[Error]"; case LogLevel.Warn: return "[Warn ]"; case LogLevel.Info: return "[Info ]"; default: return "[Debug]"; }
    }

    // Starts the log (FixStartup.Run, first thing): the old one moved aside, the header written.
    internal static void Start() { lock (Gate) Open(); }

    // A line at lv (the caller checked the level, except for WorksLog.Write); several lines for a text with line breaks.
    internal static void Add(LogLevel lv, string source, string text)
    {
        if (lv > Level && lv != LogLevel.Error) return;
        var now = DateTime.Now;
        lock (Gate)
        {
            Open();
            string[] parts = text.IndexOf('\n') < 0 ? new[] { text } : text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            if (!Room(lv, ref parts, now)) { if (WorksLog.Written.Any) Observers.Keep(now, lv, source, text); return; }
            for (int i = 0; i < parts.Length; i++) Put(Format(now, lv, i == 0 ? source : null, i == 0 ? parts[i] : "    " + parts[i]));
            if (WorksLog.Written.Any) Observers.Keep(now, lv, source, text);
        }
    }

    // The file's size cap: past DetailCap only errors are written (their first line, no stack), past FullCap nothing;
    // one line says so each time (a step failing every frame once filled disks with stack traces).
    // (Tests: UNDERRAILWORKS_TEST_LOGCAP=<KB> sets DetailCap, FullCap twice that; tools/smoketest/log.sh.)
    static readonly long DetailCap = TestCap() ?? 64L << 20, FullCap = 2 * (TestCap() ?? 64L << 20);
    static long? TestCap() { long kb; return long.TryParse(Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_LOGCAP"), out kb) && kb > 0 ? kb << 10 : (long?)null; }
    static long written = -1;
    static bool capNoted, fullNoted;
    static bool Room(LogLevel lv, ref string[] parts, DateTime now)
    {
        if (file == null) return true;
        if (written < 0) { try { written = file.BaseStream.Length; } catch { written = 0; } }
        foreach (var p in parts) written += p.Length + 30;
        if (written < DetailCap) return true;
        if (written >= FullCap)
        {
            if (!fullNoted) { fullNoted = true; Put(Format(now, LogLevel.Error, "UnderRailWorks", "this session has logged over " + (FullCap >> 10) + " KB: nothing more is written to the log")); }
            return false;
        }
        if (!capNoted) { capNoted = true; Put(Format(now, LogLevel.Error, "UnderRailWorks", "this session has logged over " + (DetailCap >> 10) + " KB: from now on only errors are written, one line each")); }
        if (lv != LogLevel.Error) return false;
        parts = new[] { parts[0] };
        return true;
    }

    static void Put(string line)
    {
        if (held != null) { held.Add(line); return; }
        if (file != null) { try { file.WriteLine(line); } catch { } }
        if (console != null) { try { console.WriteLine(line); } catch { console = null; } }
    }

    static void Open()
    {
        if (started) return;
        started = true;
        try
        {
            string path = FilePath, old = OldFilePath;
            try { if (File.Exists(path)) UnderRailWorks.Internal.FileRetry.MoveOver(path, old); } catch { }
            var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            file = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
        }
        catch { }     // no log file (another game running from this folder holds it): the console still gets it
        held = new List<string>();
        List<string> header;
        try { console = LogConsole.Open(); } catch { }
        try { header = Header().ToList(); } catch (Exception ex) { header = new List<string> { "header: " + ex.Message }; }
        var early = held; held = null;
        foreach (var line in header) Put(Format(DateTime.Now, LogLevel.Info, null, line));
        foreach (var line in early) Put(line);
    }

    // The first lines: what a bug report needs to know about this run.
    static IEnumerable<string> Header()
    {
        var lines = new List<string>();
        Action<string, Func<string>> add = (label, get) => { string v; try { v = get(); } catch (Exception ex) { v = "? (" + ex.GetType().Name + ")"; } if (v != null) lines.Add(label + v); };
        add("UnderRailWorks ", () => FixVersion.Shown + ", made for UnderRail " + FixVersion.ForGame);
        add("game: UnderRail ", () => WorksApi.GameVersion + SteamBuild());
        add("system: ", SystemText);
        add("runtime: ", () => RuntimeInformation.FrameworkDescription + ", " + (Environment.Is64BitProcess ? "64" : "32") + "-bit process");
        add("desktop: ", () => GetSystemMetrics(0) + "x" + GetSystemMetrics(1) + " (primary monitor)");
        add("game folder: ", () => AppDomain.CurrentDomain.BaseDirectory);
        add("works folder: ", () => WorksHome.Folder + (WorksHome.InGameFolder ? "" : " (--works-root: a mod manager's profile)"));
        add("mods folder: ", () => ModLoader.ModsFolder);
        add("log: ", () => Level.ToString().ToLowerInvariant() + " and above (UnderRailWorks.ini Log=" + (FixSettings.Raw("Log") ?? "") + "), started "
            + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + (LogConsole.How == null ? "" : "; console: " + LogConsole.How));
        return lines;
    }

    // The Steam build of the game from Steam's app manifest (steamapps/appmanifest_250520.acf), when it's a Steam install.
    static string SteamBuild()
    {
        var acf = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "appmanifest_250520.acf"));
        if (!File.Exists(acf)) return "";
        foreach (var l in File.ReadAllLines(acf))
        {
            var t = l.Trim();
            if (t.StartsWith("\"buildid\"", StringComparison.OrdinalIgnoreCase)) return " (Steam build " + t.Substring(9).Trim().Trim('"') + ")";
        }
        return "";
    }

    // Windows' version, and under Wine its version, the host system and the Proton version (the compat prefix's
    // version file, written by Proton).
    static string SystemText()
    {
        string text = Environment.OSVersion.VersionString;
        string wine = Wine.Version;
        if (wine == null) return text;
        text += "; Wine " + wine;
        string host = Wine.Host;
        if (host != null) text += " on " + host;
        var data = Environment.GetEnvironmentVariable("STEAM_COMPAT_DATA_PATH");
        if (!string.IsNullOrEmpty(data))
        {
            string versionFile = "Z:" + data.Replace('/', '\\').TrimEnd('\\') + "\\version";
            try { if (File.Exists(versionFile)) text += "; Proton " + File.ReadAllText(versionFile).Trim(); } catch { }
        }
        return text;
    }

    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
}

// Wine's own exports in ntdll (absent on Windows).
static class Wine
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module, string name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr GetVersion();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void GetHostVersion(out IntPtr sysname, out IntPtr release);

    static IntPtr Export(string name)
    {
        try { IntPtr ntdll = GetModuleHandle("ntdll.dll"); return ntdll == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(ntdll, name); }
        catch { return IntPtr.Zero; }
    }
    // True under Wine (and Proton).
    internal static bool Running { get { return Export("wine_get_version") != IntPtr.Zero; } }
    // Wine's version ("10.0"), null on Windows.
    internal static string Version
    {
        get
        {
            var f = Export("wine_get_version");
            if (f == IntPtr.Zero) return null;
            return Marshal.PtrToStringAnsi(((GetVersion)Marshal.GetDelegateForFunctionPointer(f, typeof(GetVersion)))());
        }
    }
    // The system Wine runs on ("Linux 6.8.0"), null when unknown.
    internal static string Host
    {
        get
        {
            var f = Export("wine_get_host_version");
            if (f == IntPtr.Zero) return null;
            IntPtr sys, rel;
            ((GetHostVersion)Marshal.GetDelegateForFunctionPointer(f, typeof(GetHostVersion)))(out sys, out rel);
            return (Marshal.PtrToStringAnsi(sys) + " " + Marshal.PtrToStringAnsi(rel)).Trim();
        }
    }
}

// LogConsole=1: the log mirrored as it's written. On Windows a console window of its own (its close button removed:
// closing a console window ends the process it belongs to, the game). Under Wine/Proton the process's standard error,
// which is the terminal the game was started from, or Steam's console log (~/.local/share/Steam/logs/console-linux.txt;
// not seen yet). Measured under Proton (GE-Proton 11, Nov 30 2026): the game's standard output is /dev/null (no
// handle), its standard error the terminal or file it was started with, reached as Z:\dev\stderr (opened to append, so
// what's there already stays); AllocConsole succeeds and makes a console window, but nothing showed in gamescope and
// the terminal already has the lines, so it isn't used there.
static class LogConsole
{
    // What the mirror is ("window", "standard output", "standard error"), null when off or none could be opened.
    internal static string How;

    internal static TextWriter Open()
    {
        if (!FixSettings.LogConsole) return null;
        if (Wine.Running)
        {
            How = "standard error";
            return new StreamWriter(new FileStream("Z:\\dev\\stderr", FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false)) { AutoFlush = true };
        }
        if (AllocConsole())
        {
            SetConsoleTitle("UnderRailWorks log");
            try { var menu = GetSystemMenu(GetConsoleWindow(), false); if (menu != IntPtr.Zero) DeleteMenu(menu, 0xF060, 0); } catch { }     // SC_CLOSE
            var handle = CreateFile("CONOUT$", 0x40000000, 2, IntPtr.Zero, 3, 0, IntPtr.Zero);     // GENERIC_WRITE, FILE_SHARE_WRITE, OPEN_EXISTING
            if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return null;
            How = "window";
            return new StreamWriter(new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(handle, true), FileAccess.Write), new UTF8Encoding(false)) { AutoFlush = true };
        }
        // Already has a console, or AllocConsole failed: its standard output, if it has one.
        var std = GetStdHandle(-11);
        if (std == IntPtr.Zero || std == new IntPtr(-1)) return null;
        How = "standard output";
        return new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
    }

    [DllImport("kernel32.dll")] static extern bool AllocConsole();
    [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int which);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool SetConsoleTitle(string title);
    [DllImport("kernel32.dll")] static extern IntPtr GetConsoleWindow();
    [DllImport("user32.dll")] static extern IntPtr GetSystemMenu(IntPtr window, bool revert);
    [DllImport("user32.dll")] static extern bool DeleteMenu(IntPtr menu, uint item, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
}

// WorksLog.Written: lines kept while a handler is added, handed over on the game's thread once a frame (Ui.Updated).
static class Observers
{
    static readonly List<LogLine> waiting = new List<LogLine>();
    static int dropped;
    // Under Log's lock.
    internal static void Keep(DateTime time, LogLevel lv, string source, string text)
    {
        if (waiting.Count >= 2000) { dropped++; return; }
        string src = source, body = text;
        if (src == null) Split(text, out src, out body);
        waiting.Add(new LogLine { Time = time, Level = lv, Source = src, Text = body });
    }
    // "mods: MyMod: text" -> "mods: MyMod", "text"; "saves: text" -> "saves", "text"; no "area: " -> "", the text.
    static void Split(string line, out string source, out string text)
    {
        int c = line.IndexOf(": ", StringComparison.Ordinal);
        if (c <= 0 || c > 40) { source = ""; text = line; return; }
        if (line.StartsWith("mods: ", StringComparison.Ordinal))
        {
            int d = line.IndexOf(": ", c + 2, StringComparison.Ordinal);
            if (d > c + 2 && line.IndexOf(' ', c + 2, d - c - 2) < 0) { source = line.Substring(0, d); text = line.Substring(d + 2); return; }
        }
        source = line.Substring(0, c); text = line.Substring(c + 2);
    }
    internal static void Deliver()
    {
        LogLine[] lines; int lost;
        lock (Log.Gate)
        {
            if (waiting.Count == 0 && dropped == 0) return;
            lines = waiting.ToArray(); waiting.Clear(); lost = dropped; dropped = 0;
        }
        if (lost > 0) Log.Warn("log: " + lost + " lines weren't handed to WorksLog.Written (more than 2000 in a frame)");
        if (!WorksLog.Written.Any) return;
        foreach (var l in lines) { var line = l; WorksLog.Written.Run(h => h(line)); }
    }
}

// The game's Trace output (Trace.WriteLine: its logger, aa5, the exceptions it catches and writes, its load timings)
// into the log as source "game". The logger's lines ("<time> (Ouroboros) - <severity> - <code> : <text>"): Warning =
// Warn, Error/CriticalError = Error, Information and Verbose = Debug (measured Nov 30 2026: ~160 lines in 4 minutes,
// nearly all "[Global Event Aggregator] - New event handler registered" on every zone load; its warnings are rare, e.g.
// a missing sound file at startup). Other text: Warn when it names an exception (a caught one, with its stack), else
// Debug (the load timings, "++ Saved game copied: 00:00:00.0009").
sealed class GameTrace : System.Diagnostics.TraceListener
{
    readonly StringBuilder pending = new StringBuilder();
    internal static void Install()
    {
        System.Diagnostics.Trace.Listeners.Add(new GameTrace { Name = "UnderRailWorks" });
    }
    public override void Write(string message) { lock (pending) pending.Append(message); }
    public override void WriteLine(string message)
    {
        string text;
        lock (pending) { pending.Append(message); text = pending.ToString(); pending.Length = 0; }
        text = text.TrimEnd('\r', '\n');
        if (text.Length == 0) return;
        int eol = text.IndexOf('\n');
        LogLevel lv = (eol < 0 ? text : text.Substring(0, eol)).IndexOf("Exception", StringComparison.Ordinal) >= 0 ? LogLevel.Warn : LogLevel.Debug;
        int at = text.IndexOf(" (Ouroboros) - ", StringComparison.Ordinal);
        if (at >= 0)
        {
            string rest = text.Substring(at + 15);
            int dash = rest.IndexOf(" - ", StringComparison.Ordinal);
            string severity = dash < 0 ? "" : rest.Substring(0, dash);
            lv = severity == "Verbose" || severity == "Information" ? LogLevel.Debug : severity == "Warning" ? LogLevel.Warn : LogLevel.Error;
            text = dash < 0 ? rest : rest.Substring(dash + 3);
        }
        if (lv <= Log.Level || lv == LogLevel.Error) Log.Add(lv, "game", text);
        // An exception the game caught and wrote, from a mod's code (a mod's own Harmony patch): the mod named, its card
        // counts it.
        if (lv <= LogLevel.Warn && text.IndexOf("   at ", StringComparison.Ordinal) >= 0) ModErrors.Attribute(null, "(the game caught it)", text);
    }
}
}
