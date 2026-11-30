// underrail.exe on .NET 10: makes sure the patched game in UnderRailWorks.cache is up to date (the patcher's
// EnsureCache: rebuilt from the original game when the game or Works changed, e.g. after a game update), loads it (the
// 64-bit FNA build) into the default load context and runs its Main. The game's references resolve from the cache
// first (the patched sfmlnet-*.dll), then the game folder: "underrail" is the game itself, everything else (FNA,
// NVorbis, 0Harmony, GalaxyCSharp...) a DLL next to it. Anything that goes wrong before the game's own logging starts
// is written to UnderRailLauncher.log.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

static class Launcher
{
    static string dir;
    static void Note(string line)
    {
        try { File.AppendAllText(Path.Combine(dir, "UnderRailLauncher.log"), DateTime.Now.ToString("HH:mm:ss ") + line + Environment.NewLine); } catch { }
    }

    // The cache's stamp (Patcher.Stamp) starts with the MD5 of the underrail.exe it was made from.
    static bool SameGame(string cache, string dir)
    {
        try
        {
            var stamp = File.ReadAllText(Path.Combine(cache, "stamp.txt")).Split(' ');
            using (var h = System.Security.Cryptography.MD5.Create()) using (var f = File.OpenRead(Path.Combine(dir, "underrail.exe")))
                return stamp.Length > 0 && stamp[0] == BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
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

    // A game version Works can't patch (after a game update, until Works is updated): the player is told, and how to
    // play without Works meanwhile; the game doesn't start (as SMAPI does). Never the last patched game: that's the
    // old game version, which mustn't run on the new game's data.
    static int CantPatch(string why)
    {
        Note("not starting: this game version can't be patched");
        try
        {
            if (Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_UNPATCHABLE") != "1")     // tests: no one to press OK
                System.Windows.Forms.MessageBox.Show("UnderRailWorks doesn't support this version of UnderRail yet (" + why + "): a Works update is needed. Your saves are fine.\n\n"
                    + "To play without Works until then, move underrail.exe.config, UnderRailWorks.Start.dll and mscoree.dll out of the game folder (put them back to play with Works again).",
                    "UnderRailWorks", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Information);
        }
        catch { }
        return 1;
    }

    [STAThread]
    static int Main(string[] args)
    {
        // Works' folder (this launcher's) and the game's: the same for a normal install; a mod manager's profile can hold
        // Works (--works-root, read by the start files, which pass the game folder as UNDERRAILWORKS_GAME_DIR).
        string works = AppContext.BaseDirectory;
        var given = Environment.GetEnvironmentVariable("UNDERRAILWORKS_GAME_DIR");
        dir = !string.IsNullOrEmpty(given) && Directory.Exists(given) ? Path.GetFullPath(given) : works;
        bool separate = !string.Equals(Path.GetFullPath(dir).TrimEnd('\\', '/'), Path.GetFullPath(works).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        if (separate)
        {
            // The game and Works see the game folder as their base (data\, saves, settings); Works finds its own files.
            AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", dir.TrimEnd('\\', '/') + Path.DirectorySeparatorChar);
            Environment.SetEnvironmentVariable("UNDERRAILWORKS_HOME", works);
        }
        try { File.WriteAllText(Path.Combine(dir, "UnderRailLauncher.log"), ""); } catch { }
        if (separate) Note("Works from " + works + ", the game in " + dir);
        Note(".NET " + Environment.Version + " (" + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription + "), " + (Environment.Is64BitProcess ? "64" : "32") + "-bit");
        Environment.CurrentDirectory = dir;
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Note("unhandled: " + e.ExceptionObject);
        Assembly game = null;
        string cache = Path.Combine(works, "UnderRailWorks.cache");
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            if (name.Name == "underrail") return game;
            foreach (string folder in separate ? new[] { cache, works, dir } : new[] { cache, dir })
                foreach (string ext in new[] { ".dll", ".exe" })
                {
                    string path = Path.Combine(folder, name.Name + ext);
                    if (File.Exists(path)) { Note("load " + name.Name + " from " + (folder == cache ? "UnderRailWorks.cache\\" : "") + Path.GetFileName(path)); return context.LoadFromAssemblyPath(path); }
                }
            Note("not found: " + name);
            return null;
        };
        try
        {
            // The patched game, rebuilt when the game or Works changed (the patcher's code, so both patch the same way).
            var t0 = DateTime.UtcNow;
            var patcher = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(works, "UnderRailWorks-Patcher.exe"));
            // With the Mods folder: the switched-on mods' preloader patchers run too (src/Installer/ModPatchers.cs).
            var type = patcher.GetType("Patcher");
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
            // The last patched game is only right for the same game: after a game update it's the old version, which
            // mustn't run on the new game's data. Then the original game runs, without Works, until Works is updated.
            if (File.Exists(Path.Combine(cache, "UnderRail.Game.exe")) && SameGame(cache, dir)) Note("running the last patched game (the game itself hasn't changed)");
            else return CantPatch(why);
        }
        try
        {
            game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(cache, "UnderRail.Game.exe"));
            Note("game: " + game.FullName);
            var main = game.EntryPoint;
            object result = main.Invoke(null, main.GetParameters().Length == 0 ? null : new object[] { args });
            Note("game exited");
            return result is int code ? code : 0;
        }
        catch (Exception ex)
        {
            Note("failed: " + (ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex));
            return 1;
        }
    }
}
