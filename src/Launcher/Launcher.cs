// UnderRailWorks' launcher, in Works' folder (<game>\UnderRailWorks, or a mod manager's profile folder given with
// --works-root), started by the start files (src/Start) with the game folder in UNDERRAILWORKS_GAME_DIR. On .NET 10:
// makes sure the patched game in UnderRailWorks.cache is up to date (EnsureCache in UnderRailWorks.Patching.dll, src/Installer:
// rebuilt from the game's underrail.exe when the game or Works changed, e.g. after a game update), loads it (the 64-bit FNA build) into the default load
// context and runs its Main. The game's references resolve from the cache first (the patched sfmlnet-*.dll), then Works'
// folder (FNA, NVorbis, 0Harmony...), then the game folder ("underrail" is the game itself; GalaxyCSharp...). Anything
// that goes wrong before the game's own logging starts is written to UnderRailLauncher.log in Works' folder; a crash or
// a failed start is also shown in a message box naming the log.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

static class Launcher
{
    static string dir, works;
    static string LogPath { get { return Path.Combine(works, "UnderRailLauncher.log"); } }
    static string OldLogPath { get { return Path.Combine(works, "UnderRailLauncher.old.log"); } }
    static void Note(string line)
    {
        try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss ") + line + Environment.NewLine); } catch { }
    }

    // The player is told (a message box; none in tests: UNDERRAILWORKS_TEST_NOBOX=1) and the log has the text too.
    static void Tell(string text, bool warning)
    {
        Note("told the player: " + text.Replace("\n\n", " | "));
        try
        {
            if (Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_UNPATCHABLE") != "1" && Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_NOBOX") != "1")
                System.Windows.Forms.MessageBox.Show(text, "UnderRailWorks", System.Windows.Forms.MessageBoxButtons.OK,
                    warning ? System.Windows.Forms.MessageBoxIcon.Warning : System.Windows.Forms.MessageBoxIcon.Information);
        }
        catch { }
    }

    // The game stopped with an exception: the player sees it and where the details are (Works' log has the game's
    // last lines; this launcher's log the exception).
    static int Crashed(object ex)
    {
        Note("failed: " + ex);
        var e = ex as Exception;
        string what = e != null ? e.GetType().Name + ": " + e.Message : "" + ex;
        // From a mod's code (its own Harmony patch, a callback): Works names the mod (ModErrors.Crash, by reflection: the
        // launcher doesn't reference Works), in UnderRailWorks.log and here.
        try
        {
            var works = e == null ? null : AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "UnderRailWorks");
            var crash = works?.GetType("UnderRailWorks.Internal.ModErrors")?.GetMethod("Crash", BindingFlags.Static | BindingFlags.NonPublic);
            if (crash != null && crash.Invoke(null, new object[] { e }) is string from && from.Length > 0) { what += from; Note("the error came from a mod's code:" + from); }
        }
        catch (Exception x) { Note("couldn't tell which mod's code it came from: " + x.Message); }
        Tell("UnderRail stopped with an error: " + what + "\n\nYour saves are fine. Details are in " + LogPath + " and "
            + Path.Combine(works, "UnderRailWorks.log") + " (please include both when reporting it).", true);
        return 1;
    }

    // The cache's stamp (Patcher.Stamp) starts with the MD5s of what the patched game was made from: the underrail.exe,
    // Works' UnderRailWorks.dll and the patching library. All three the same: only the mods' patchers (the rest of the
    // stamp) differ, so the last patched game is still right for this game and this Works.
    static bool SameGameAndWorks(string cache, string dir)
    {
        try
        {
            var stamp = File.ReadAllText(Path.Combine(cache, "stamp.txt")).Split(' ');
            Func<string, string> md5 = p => { using (var h = System.Security.Cryptography.MD5.Create()) using (var f = File.OpenRead(p)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", ""); };
            return stamp.Length >= 3 && stamp[0] == md5(Path.Combine(dir, "underrail.exe")) && stamp[1] == md5(Path.Combine(works, "UnderRailWorks.dll"))
                && stamp[2] == md5(Path.Combine(works, "UnderRailWorks.Patching.dll"));
        }
        catch { return false; }
    }

    // The Mods folder, as Works finds it (ModLoader.ModsFolder): --mods-path <folder> (a Linux path under Proton is
    // Wine's Z: drive), else the game folder's Mods.
    static string ModsFolder(string[] args)
    {
        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                string v = null;
                if (args[i] == "--mods-path" && i + 1 < args.Length) v = args[i + 1];
                else if (args[i].StartsWith("--mods-path=")) v = args[i].Substring("--mods-path=".Length);
                if (string.IsNullOrEmpty(v)) continue;
                v = v.Trim('"');
                if (v.StartsWith("/") && Path.DirectorySeparatorChar == '\\') v = "Z:" + v.Replace('/', '\\');
                return Path.GetFullPath(v);
            }
        }
        catch { }
        return Path.Combine(dir, "Mods");
    }

    // The patched game couldn't be built. Never the last patched game after a game update: that's the old game version,
    // which mustn't run on the new game's data. Two cases, told apart (and a third: UnderRailFixes still installed, below):
    // - a game version Works can't patch (after a game update, until Works is updated): the build's "this game version
    //   isn't supported (...)": a game build not in GameBuilds whose version isn't supported either, a game name compiled
    //   into UnderRailWorks.dll missing from the exe (GameRefs), an Expect count or another patch point. The player is
    //   told, with where to get the newest Works (ReleasesPage: the update check lives in the runtime, which doesn't
    //   load here), once per game version and Works build (after a Works update that still doesn't support it, told
    //   again) and again every week while it lasts (ToldAgainAfter), remembered with the date in Works' folder
    //   (UnderRailWorks.unsupported.txt: "game <version> works <dll md5>\t<yyyy-MM-dd>" per line), logged every time;
    //   then the stock game starts:
    //   this launcher exits with StockGame and the start files run the unmodded game as Steam would without Works
    //   (Windows: the app-domain manager returns and the game's own Main runs in that process; Wine: the stand-in
    //   mscoree.dll starts underrail.exe again with Wine's own mscoree, as for --vanilla). Nothing else on disk changes,
    //   so the first start after a Works update that supports the version runs modded again. As in-game loaders
    //   (BepInEx), unlike separate launchers (SMAPI): Steam's Play always goes through the start files.
    // - anything else: the cache couldn't be written (a read-only folder, a full disk, a file locked or quarantined by
    //   an antivirus) or another failure: the reason and where the log is, and the game doesn't start. Kept so: it's a
    //   problem on this computer the player can fix (the message says how), the stock game in its place would hide it at
    //   every start, and "told once" couldn't be remembered in a folder that can't be written.
    // The start files' exit code for "run the stock game" (src/Start: Start.cs, mscoree.c).
    const int StockGame = 0x5753;
    // Where players get the newest Works (GitHub's latest release: always Works, never a mod or a dev build).
    const string ReleasesPage = "https://github.com/Rhiyo/UnderRailWorks/releases/latest";
    // The unsupported-version message is shown again when it was last shown this long ago.
    static readonly TimeSpan ToldAgainAfter = TimeSpan.FromDays(7);
    static int CantPatch(Exception ex, string cache)
    {
        var inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
        string why = inner.Message;
        bool version = false;
        for (var e = inner; e != null; e = e.InnerException) if (e.Message.Contains("isn't supported")) version = true;
        string log = LogPath;
        // UnderRailFixes still installed (it patched underrail.exe in place; Patcher.FixesMessage): told at every start
        // (it is for the player to fix), then the game starts as it is installed, with UnderRailFixes.
        string fixes = null;
        try { fixes = PatcherType().GetField("FixesMessage", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as string; } catch { }
        if (fixes != null && inner.Message == fixes)
        {
            Note("not patching: UnderRailFixes is still installed (underrail.exe references UnderrailFix): starting the game as it is, without Works and mods");
            Tell(fixes + ".\n\nStarting the game as it is installed, without UnderRailWorks and mods.", true);
            return StockGame;
        }
        if (version)
        {
            const string prefix = "this game version isn't supported (";
            if (why.StartsWith(prefix) && why.EndsWith(")")) why = why.Substring(prefix.Length, why.Length - prefix.Length - 1);
            Note("this game version can't be patched: starting the stock game, without Works and mods");
            string game = null;
            try { game = PatcherType().GetField("LastGameVersion", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as string; } catch { }
            string told = Path.Combine(works, "UnderRailWorks.unsupported.txt"), key = null;
            try
            {
                using (var h = System.Security.Cryptography.MD5.Create()) using (var f = File.OpenRead(Path.Combine(works, "UnderRailWorks.dll")))
                    key = "game " + (game ?? "?") + " works " + BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
            }
            catch (Exception x) { Note("couldn't read UnderRailWorks.dll to remember the message: " + x.Message); }
            // The lines of other game versions and Works builds stay; this one's date says when the player was last told.
            var lines = new List<string>(); DateTime? last = null;
            try
            {
                if (File.Exists(told))
                    foreach (var line in File.ReadAllLines(told))
                    {
                        int tab = line.IndexOf('\t');
                        if (key == null || (tab < 0 ? line : line.Substring(0, tab)) != key) { if (line.Trim().Length > 0) lines.Add(line); continue; }
                        DateTime d;
                        if (tab > 0 && DateTime.TryParseExact(line.Substring(tab + 1).Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out d)) last = d;
                    }
            }
            catch { }
            if (last != null && DateTime.UtcNow - last.Value < ToldAgainAfter)
                Note("the player was told about game version " + (game ?? "?") + " with this Works on " + last.Value.ToString("yyyy-MM-dd") + " (" + Path.GetFileName(told) + "): not shown again before " + (last.Value + ToldAgainAfter).ToString("yyyy-MM-dd"));
            else
            {
                Tell("UnderRailWorks doesn't support this version of UnderRail yet (" + why + ").\n\n"
                    + "Starting the game without Works and mods; your saves are fine. Mods come back once Works is updated: get the newest at " + ReleasesPage
                    + "\n\n(This is said again in a week if Works still doesn't support this version.)", false);
                try { if (key != null) { lines.Add(key + "\t" + DateTime.UtcNow.ToString("yyyy-MM-dd")); File.WriteAllLines(told, lines); } }
                catch (Exception x) { Note("couldn't remember that the player was told: " + x.Message); }
            }
            return StockGame;
        }
        const string without = "To play without Works meanwhile, move underrail.exe.config, UnderRailWorks.Start.dll and mscoree.dll out of the game folder (put them back to play with Works again).";
        Note("not starting: couldn't build the patched game: " + Reason(inner));
        Tell("UnderRailWorks couldn't build its patched copy of the game in " + cache + ": " + Reason(inner).TrimEnd('.') + ".\n\n"
            + "Your game and saves are untouched. Check that the folder can be written (not read-only, enough free disk space, not blocked by an antivirus), then start the game again. Details: " + log + "\n\n" + without, true);
        return 1;
    }

    // Updating by extracting a release over the old one leaves the old release's .NET runtime: each patch version is a
    // folder of its own (dotnet\shared\Microsoft.NETCore.App\10.0.14, the same under Microsoft.WindowsDesktop.App and
    // host\fxr), over 100 MB each. Version folders there that files.txt (this release's every file) doesn't name are
    // removed, only when files.txt names one for that folder and the runtime this launcher runs on is Works' own and
    // listed (so the list describes this install). Nothing outside those three folders is touched.
    static void RemoveOldRuntimes()
    {
        try
        {
            string list = Path.Combine(works, "files.txt");
            if (!File.Exists(list)) return;
            var shipped = File.ReadAllLines(list).Select(l => l.Trim().Replace('\\', '/')).Where(l => l.Length > 0).ToList();
            string core = Path.GetDirectoryName(typeof(object).Assembly.Location) ?? "";
            string coreParent = Path.GetFullPath(Path.Combine(works, "dotnet", "shared", "Microsoft.NETCore.App"));
            if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(core)), coreParent, StringComparison.OrdinalIgnoreCase)) return;     // not on Works' own runtime
            foreach (var parent in new[] { "dotnet/shared/Microsoft.NETCore.App", "dotnet/shared/Microsoft.WindowsDesktop.App", "dotnet/host/fxr" })
            {
                string prefix = "UnderRailWorks/" + parent + "/";
                var listed = new HashSet<string>(shipped.Where(l => l.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Select(l => l.Substring(prefix.Length).Split('/')[0]), StringComparer.OrdinalIgnoreCase);
                string folder = Path.Combine(works, parent.Replace('/', Path.DirectorySeparatorChar));
                if (listed.Count == 0 || !Directory.Exists(folder)) continue;
                if (parent.EndsWith("NETCore.App") && !listed.Contains(Path.GetFileName(core))) return;     // the list isn't this install's
                foreach (var d in Directory.GetDirectories(folder))
                {
                    if (listed.Contains(Path.GetFileName(d))) continue;
                    try { Directory.Delete(d, true); Note("removed " + parent + "/" + Path.GetFileName(d) + ": an older release's runtime (not in files.txt)"); }
                    catch (Exception ex) { Note("couldn't remove " + d + ": " + ex.Message); }
                }
            }
        }
        catch (Exception ex) { Note("old runtimes not checked: " + ex.Message); }
    }

    // Why writing the cache failed, in a player's words, with .NET's message.
    static string Reason(Exception ex)
    {
        for (var e = ex; e != null; e = e.InnerException)
        {
            if (e is UnauthorizedAccessException) return "no permission to write there (a read-only folder, or blocked by an antivirus): " + e.Message;
            if (e is IOException)
            {
                int code = e.HResult & 0xFFFF;
                if (code == 112 || code == 39) return "the disk is full: " + e.Message;     // ERROR_DISK_FULL, ERROR_HANDLE_DISK_FULL
                if (code == 32 || code == 33) return "a file is in use by another program (an antivirus scanning it, or the game still running): " + e.Message;     // sharing / lock violation
                return e.Message;
            }
        }
        return ex.GetType().Name + ": " + ex.Message;
    }

    // Which globalization the runtime uses: "NLS" (Windows' own; UseNls in UnderRailLauncher.csproj), "ICU" or
    // "invariant" (no culture data). Read from the runtime's own GlobalizationMode, else from the switches.
    static string Globalization()
    {
        try
        {
            var mode = typeof(object).Assembly.GetType("System.Globalization.GlobalizationMode");
            const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            if (mode?.GetProperty("Invariant", any)?.GetValue(null) is bool inv && inv) return "invariant";
            if (mode?.GetProperty("UseNls", any)?.GetValue(null) is bool nls) return nls ? "NLS" : "ICU";
        }
        catch { }
        bool b;
        if (AppContext.TryGetSwitch("System.Globalization.Invariant", out b) && b) return "invariant";
        return AppContext.TryGetSwitch("System.Globalization.UseNls", out b) && b ? "NLS (switch)" : "ICU or NLS (switch not set)";
    }

    // The patching code (UnderRailWorks.Patching.dll in Works' folder, src/Installer), loaded once.
    static Type patcherType;
    static Type PatcherType() { return patcherType ?? (patcherType = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(works, "UnderRailWorks.Patching.dll")).GetType("Patcher")); }

    [STAThread]
    static int Main(string[] args)
    {
        // Works' folder (this launcher's: <game>\UnderRailWorks, or a mod manager's profile, --works-root) and the game's
        // (UNDERRAILWORKS_GAME_DIR, from the start files; without it, the folder above when that has the game).
        works = AppContext.BaseDirectory;
        var given = Environment.GetEnvironmentVariable("UNDERRAILWORKS_GAME_DIR");
        var above = Path.GetDirectoryName(Path.GetFullPath(works).TrimEnd('\\', '/'));
        dir = !string.IsNullOrEmpty(given) && Directory.Exists(given) ? Path.GetFullPath(given)
            : above != null && File.Exists(Path.Combine(above, "underrail.exe")) ? above : works;
        bool separate = !string.Equals(Path.GetFullPath(dir).TrimEnd('\\', '/'), Path.GetFullPath(works).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        if (separate)
        {
            // The game and Works see the game folder as their base (data\, saves); Works finds its own files.
            AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", dir.TrimEnd('\\', '/') + Path.DirectorySeparatorChar);
            Environment.SetEnvironmentVariable("UNDERRAILWORKS_HOME", works);
        }
        Assembly game = null;
        string cache = Path.Combine(works, "UnderRailWorks.cache");
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            if (name.Name == "underrail") return game;
            // Works' stand-in for BepInEx (bepinex\) before the game folder, where a BepInEx plugin's zip may have put BepInEx's own.
            string shims = Path.Combine(works, "bepinex");
            foreach (string folder in separate ? new[] { cache, works, shims, dir } : new[] { cache, shims, dir })
                foreach (string ext in new[] { ".dll", ".exe" })
                {
                    string path = Path.Combine(folder, name.Name + ext);
                    if (File.Exists(path)) { Note("load " + name.Name + " from " + (folder == cache ? "UnderRailWorks.cache\\" : "") + Path.GetFileName(path)); return context.LoadFromAssemblyPath(path); }
                }
            Note("not found: " + name);
            return null;
        };
        // The last start's log kept as UnderRailLauncher.old.log (the crash a player restarts after is in it), as
        // UnderRailWorks.log keeps its .old.log.
        try { if (File.Exists(LogPath)) File.Copy(LogPath, OldLogPath, true); File.WriteAllText(LogPath, ""); } catch { }
        // Which Works this is (version.txt, written by build.sh) and which start file started this launcher
        // (UNDERRAILWORKS_START: src/Start/Start.cs on Windows, mscoree.c under Wine); unset when it was run directly.
        string version = null;
        try { version = File.ReadAllText(Path.Combine(works, "version.txt")).Trim(); } catch { }
        var start = Environment.GetEnvironmentVariable("UNDERRAILWORKS_START");
        Note("UnderRailWorks " + (version ?? "(no version.txt)") + ", started by " + (string.IsNullOrEmpty(start) ? "no start file (UNDERRAILWORKS_START unset: the launcher was run directly)" : start));
        if (separate) Note("Works from " + works + ", the game in " + dir);
        Note(".NET " + Environment.Version + " (" + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription + "), " + (Environment.Is64BitProcess ? "64" : "32") + "-bit, globalization " + Globalization());
        Environment.CurrentDirectory = dir;
        RemoveOldRuntimes();
        // Another thread's exception ends the process: told as a crash too.
        AppDomain.CurrentDomain.UnhandledException += (s, e) => { Note("unhandled (another thread):"); Crashed(e.ExceptionObject); };
        try
        {
            // The patched game, rebuilt when the game or Works changed.
            var t0 = DateTime.UtcNow;
            // With the Mods folder: the switched-on mods' preloader patchers run too (src/Installer/ModPatchers.cs).
            var type = PatcherType();
            var ensure = type.GetMethod("EnsureCache", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(string), typeof(string) }, null);
            bool upToDate = (bool)ensure.Invoke(null, new object[] { dir, works, ModsFolder(Environment.GetCommandLineArgs()) });
            Note(upToDate ? "patched game up to date" : "patched the game into UnderRailWorks.cache (" + (int)(DateTime.UtcNow - t0).TotalMilliseconds + " ms)");
            if (type.GetField("LastBuildNotes", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) is System.Collections.Generic.List<string> notes)
                foreach (var line in notes) Note(line);
        }
        catch (Exception ex)
        {
            string why = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException.Message : ex.Message;
            Note("couldn't patch the game: " + why);
            // The last patched game is only right for the same game and the same Works: after a game update it's the old
            // version, which mustn't run on the new game's data, and after a Works update it was patched by the old
            // Works (which the new one refuses at start, hiding this reason). Only a mods' patcher problem keeps it.
            if (File.Exists(Path.Combine(cache, "UnderRail.Game.exe")) && SameGameAndWorks(cache, dir)) Note("running the last patched game (the game and Works haven't changed)");
            else return CantPatch(ex, cache);
        }
        bool told = false;
        try
        {
            game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(cache, "UnderRail.Game.exe"));
            Note("game: " + game.FullName);
            var main = game.EntryPoint;
            int code = 0;
            // Called directly, not with MethodInfo.Invoke: Invoke catches the exception inside, and so ran the game's
            // finally (its Main disposes the game) before this launcher saw it.
            if (main.GetParameters().Length == 0 && main.ReturnType == typeof(void)) main.CreateDelegate<Action>()();
            else if (main.GetParameters().Length == 0) code = main.CreateDelegate<Func<int>>()();
            else if (main.ReturnType == typeof(void)) main.CreateDelegate<Action<string[]>>()(args);
            else code = main.CreateDelegate<Func<string[], int>>()(args);
            Note("game exited");
            return code;
        }
        // A filter runs before the game's finally blocks: the player is told and the logs have it before the game is
        // disposed. Disposing it can end the process with no exception to catch: a crash early in the start (a mod's
        // patch throwing about 30 frames in) ended in the GPU driver's vkDeviceWaitIdle (DXVK's device teardown under
        // Proton, exit code 3) about 1 run in 25, and the player was never told (measured Dec 2 2026).
        catch (Exception ex) when (told = Crashed(ex) != 0)
        {
            return 1;
        }
        catch (Exception ex)
        {
            return told ? 1 : Crashed(ex);
        }
    }
}
