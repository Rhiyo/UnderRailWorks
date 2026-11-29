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
            var ensure = patcher.GetType("Patcher").GetMethod("EnsureCache", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(string) }, null);
            bool upToDate = (bool)ensure.Invoke(null, new object[] { dir, works });
            Note(upToDate ? "patched game up to date" : "patched the game into UnderRailWorks.cache (" + (int)(DateTime.UtcNow - t0).TotalMilliseconds + " ms)");
        }
        catch (Exception ex)
        {
            Note("couldn't patch the game: " + (ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException.Message : ex.Message));
            if (!File.Exists(Path.Combine(cache, "UnderRail.Game.exe"))) return 1;
            Note("running the last patched game");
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
