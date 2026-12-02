// UnderRailWorks patcher. Works starts from the start files next to the game's own, untouched underrail.exe
// (underrail.exe.config + UnderRailWorks.Start.dll on Windows, mscoree.dll under Wine/Proton: src/Start), which run the
// launcher in the UnderRailWorks folder; so installing is copying the start files and that folder into the game folder
// (no launch options); the launcher builds the patched game into UnderRailWorks\UnderRailWorks.cache at the first start
// (EnsureCache, again when the game or Works changed). This program is the same install done for you, plus the switch
// from UnderRailFixes 1.x:
//   UnderRailWorks-Patcher [game folder]               copy the start files and the UnderRailWorks folder in, put the
//                                                      original underrail.exe back if an older install (UnderRailFixes
//                                                      1.x, which patched it) replaced it, build the patched game
//   UnderRailWorks-Patcher [game folder] --uninstall   the start files and the UnderRailWorks folder out (with the logs
//                                                      and config\, Works' and the mods' settings), the original back;
//                                                      the Mods folder is kept (--remove-mods: removed too)
// The game folder defaults to the folder above the patcher's UnderRailWorks folder, then the patcher's own, then the
// current folder.
//
// The game folder after installing (the release zip has the same layout, to extract into the game folder):
//   underrail.exe            the original game, as Steam keeps it
//   underrail.exe.config, UnderRailWorks.Start.dll, mscoree.dll   the start files: start UnderRailWorks\UnderRailLauncher.exe,
//                            which runs UnderRail.Game.exe on .NET 10 from UnderRailWorks\dotnet\ (no launcher there:
//                            the game runs as it is). They must be beside underrail.exe: .NET Framework reads the
//                            exe's .config there and loads the app-domain manager from the exe's folder; Wine loads
//                            the game folder's mscoree.dll.
//   Mods\                    the mods (mods.ini: which are switched on), the player's to fill
//   UnderRailWorks\          everything else of Works': UnderRailWorks.dll, the launcher and dotnet\, FNA.dll, x64\,
//                            NVorbis.dll, 0Harmony.dll, UnderrailSteamHost.exe (the 32-bit Steam/GOG helper: here, away
//                            from the stand-in mscoree.dll, which Wine would give it too), the patchers, the name map,
//                            README/licences; and what Works writes: the logs, config\ (UnderRailWorks.ini and mods'
//                            settings), UnderRailWorks.cache\ (the patched game, the game's sfmlnet-*.dll with the
//                            32-bit flag cleared, Works' own 0Harmony.dll and Mono.Cecil.dll (KeepLibraries), stamp.txt)
// A mod manager keeps the UnderRailWorks folder in its profile instead (--works-root) and copies the start files in.
// UnderRailFixes 1.x (underrail.exe patched in place to call UnderrailFix.dll / UnderrailFix64.dll) is recognised and
// replaced; its settings file UnderrailFix.ini (game folder) is read by UnderRailWorks on its first start.
//
// Patches:
//   the Game subclass's constructor (enu, created first in Main) -> FrameRate.Apply, WindowIcon.Apply
//   Main -> FixStartup.Run(version) (DLL version check, DPI awareness on Windows, the engine fixes' hooks, mods)
//   the 64-bit mode (Patch64): XNA -> FNA, SFML music, Steam and GOG calls, the WinForms window
// Every other hook (the engine fixes: resolution, dropdowns, interface scale and insets, zoom, the world drawing
// points, the Options tab, save screenshots; each switched by UnderRailWorks.ini at run time) is a Harmony patch made
// at the start (src/Runtime/EngineFixHooks.cs, which has why these few stay here and the measurement that small
// methods are safe to patch there).
// Then the mods' preloader patchers (ModPatchers.cs; launcher builds only), and the write keeps every stock metadata
// token (Tokens.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static partial class Patcher
{
    const string Exe = "underrail.exe", Backup = "underrail.exe.backup", Game = "UnderRail.Game.exe", Runtime = "UnderRailWorks.dll";
    const string LauncherExe = "UnderRailLauncher.exe", WorksFolder = "UnderRailWorks";
    static readonly string[] OldRuntimes = { "UnderrailFix", "UnderrailFix64", "UnderRailWorks" };

    static int Main(string[] args)
    {
        bool uninstall = args.Any(a => a == "--uninstall" || a == "-u"), removeMods = args.Any(a => a == "--remove-mods");
        string dir = args.FirstOrDefault(a => !a.StartsWith("-")) ?? FindGame();
        int code;
        try
        {
            if (dir == null || !File.Exists(Path.Combine(dir, Exe)))
                throw new Exception("Couldn't find " + Exe + ". Extract UnderRailWorks into the UnderRail folder (so the patcher is in UnderRail\\UnderRailWorks), or pass the game folder as an argument.");
            if (args.Any(a => a == "--32bit" || a == "--32")) throw new Exception("UnderRailWorks only has the 64-bit mode; for a 32-bit install use UnderRailFixes 1.x.");
            code = uninstall ? Uninstall(dir, removeMods) : Install(dir);
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error: " + (Environment.GetEnvironmentVariable("UNDERRAILWORKS_DEBUG") == "1" ? ex.ToString() : ex.Message));
            code = 1;
        }
        if (args.Length == 0 && !Console.IsInputRedirected)
        {
            Console.WriteLine("Press Enter to close.");
            Console.ReadLine();
        }
        return code;
    }

    // The patcher's own folder. The bundled Linux patcher's BaseDirectory is the current directory, not the binary's:
    // run from elsewhere it found the game's installed copies as "its" files and reinstalled them over themselves.
    static string Here()
    {
        var dir = Environment.GetEnvironmentVariable("UNDERRAILWORKS_PATCHER_DIR");     // set by the Linux launch script
        return string.IsNullOrEmpty(dir) ? AppDomain.CurrentDomain.BaseDirectory : Path.Combine(dir, "linux");
    }

    // The folder with Works' files this patcher came with: its own (Windows), or the one above linux\ (the Linux
    // patcher's binary). An older layout had them loose in the game folder.
    static string Bundle()
    {
        string here = Here();
        foreach (string d in new[] { here, Path.Combine(here, "..") })
            if (File.Exists(Path.Combine(d, Runtime))) return Path.GetFullPath(d);
        return Path.GetFullPath(here);
    }

    // The game folder: above the patcher's UnderRailWorks folder (extracted into the game folder), else the patcher's
    // own or the current folder (the older loose layout).
    static string FindGame()
    {
        foreach (string d in new[] { Path.Combine(Bundle(), ".."), Bundle(), Here(), Environment.CurrentDirectory })
            if (File.Exists(Path.Combine(d, Exe))) return Path.GetFullPath(d);
        return null;
    }

    static string Version(ModuleDefinition fix)
    {
        return (string)fix.GetType("FixVersion").Fields.Single(f => f.Name == "Value").Constant;
    }

    enum Kind { Stock, Patched, Launcher }

    // What a file named underrail.exe is: the original game, a game patched by 1.x or Works, or our launcher (a native
    // program, no .NET metadata).
    static Kind KindOf(string path)
    {
        try
        {
            using (var m = ModuleDefinition.ReadModule(path))
                return m.AssemblyReferences.Any(r => OldRuntimes.Contains(r.Name)) ? Kind.Patched : Kind.Stock;
        }
        catch (BadImageFormatException) { return Kind.Launcher; }
    }

    // The 64-bit mode: a 64-bit process on our FNA.dll instead of XNA (Microsoft XNA is 32-bit only), on Windows and under
    // Proton. The game is pointed at FNA (ToFna) and at UnderRailWorks.dll (made by the build, src/Build/Retarget.cs --fna);
    // SFML music and the Steam calls go to managed replacements (Music.cs, SteamBridge.cs); the 32-bit flags are cleared on
    // the game and its sfmlnet-*.dll (those get .backup copies). FNA's native libraries go to x64\.
    static readonly string[] SfmlNet = { "sfmlnet-audio-2.dll", "sfmlnet-window-2.dll" };
    static readonly string[] Files = { Runtime, "NVorbis.dll", "UnderrailSteamHost.exe", "FNA.dll", "0Harmony.dll",
        Path.Combine("x64", "FNA3D.dll"), Path.Combine("x64", "FAudio.dll"), Path.Combine("x64", "SDL3.dll"),
        LauncherExe, "UnderRailLauncher.dll", "UnderRailLauncher.runtimeconfig.json", "UnderRailLauncher.deps.json",
        "System.Runtime.Serialization.Formatters.dll", "UnderRailWorks-Patcher.exe", "Mono.Cecil.dll", "UnderRailWorks-names.tsv",
        "UnderRailWorks.xml", "README.md", "logo.png" };     // UnderRailWorks.xml: the API's descriptions for a modder's IDE (IntelliSense); logo.png: the Mods screen's logo for mods without one
    // Copied when the download has them (a release zip has the licences; the Linux patcher only in the Linux layout).
    static readonly string[] OptionalFiles = { "LICENSE.txt", "THIRD-PARTY-NOTICES.txt", "underrailworks-patcher" };
    // The start files (src/Start): what starts Works with the original underrail.exe.
    static readonly string[] StartFiles = { "underrail.exe.config", "UnderRailWorks.Start.dll", "mscoree.dll" };
    // Into the UnderRailWorks folder, copied whole: linux (the Linux patcher) and sdk (the mod template) when there.
    static readonly string[] Folders = { "dotnet", "linux", "sdk" };

    static int Install(string dir)
    {
        string exe = Path.Combine(dir, Exe), backup = Path.Combine(dir, Backup), game = Path.Combine(dir, Game);
        string works = Path.Combine(dir, WorksFolder);
        // Works' files as downloaded (the UnderRailWorks folder of the extracted zip: often this very folder already),
        // the start files in the folder above it.
        string from = Bundle(), fromRoot = Path.GetFullPath(Path.Combine(from, ".."));
        Func<string, string, string> bundled = (folder, name) => File.Exists(Path.Combine(folder, name)) || Directory.Exists(Path.Combine(folder, name)) ? Path.Combine(folder, name) : null;

        // underrail.exe stays the original game. An older install replaced it (with Works' launcher, or patched it, as
        // UnderRailFixes 1.x did): the original comes back from its backup.
        var kind = KindOf(exe);
        if (kind != Kind.Stock)
        {
            if (!File.Exists(backup) || KindOf(backup) != Kind.Stock) throw new Exception(Exe + " isn't the original game and there is no original " + Backup + " to put back. Use Steam's \"Verify integrity of game files\", then run the patcher again.");
            File.Copy(backup, exe, true);
            File.Delete(backup);
            Console.WriteLine(kind == Kind.Patched ? "Put back the original " + Exe + " (UnderRailFixes 1.x had patched it)." : "Put back the original " + Exe + " (an earlier Works install had replaced it; Works now starts from the start files).");
        }

        // The UnderRailWorks folder and the start files (the patcher normally is in that folder in the game folder already).
        Directory.CreateDirectory(works);
        foreach (string name in Files.Concat(OptionalFiles))
        {
            string source = bundled(from, name);
            if (source == null) { if (Files.Contains(name)) throw new Exception(name + " is missing: extract all of UnderRailWorks into the game folder (its UnderRailWorks folder and three start files)."); continue; }
            string to = Path.Combine(works, name);
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (!Same(source, to)) File.Copy(source, to, true);
        }
        foreach (string folder in Folders)
        {
            string source = bundled(from, folder);
            if (source == null) { if (folder == "dotnet") throw new Exception("dotnet\\ is missing: extract all of UnderRailWorks into the game folder."); continue; }
            if (!Same(source, Path.Combine(works, folder))) CopyTree(source, Path.Combine(works, folder));
        }
        // Another program's underrail.exe.config (a mod for the stock game) is kept beside it, not overwritten silently.
        foreach (string line in KeepOtherConfig(dir)) Console.WriteLine(line);
        foreach (string name in StartFiles)
        {
            string source = bundled(fromRoot, name) ?? bundled(from, name);
            if (source == null) throw new Exception(name + " is missing: extract all of UnderRailWorks into the game folder (its UnderRailWorks folder and three start files).");
            if (!Same(source, Path.Combine(dir, name))) File.Copy(source, Path.Combine(dir, name), true);
        }
        // The download's config was the game folder's own (the zip extracted there, then another mod's copied over it):
        // Works' from inside the patcher.
        if (OtherConfigManager(Path.Combine(dir, Config)) != null) WriteWorksConfig(dir);

        // The patched game into UnderRailWorks\UnderRailWorks.cache now (the launcher keeps it up to date from then on,
        // and would make it at the first start anyway). The game's own files stay as they are: the patched
        // sfmlnet-*.dll live in the cache, and an older install's in-place copies (and UnderRail.Game.exe) are put back
        // / removed.
        EnsureCache(dir, works);
        foreach (string lib in SfmlNet)
        {
            string path = Path.Combine(dir, lib), libBackup = path + ".backup";
            if (File.Exists(libBackup)) { File.Copy(libBackup, path, true); File.Delete(libBackup); }
        }
        if (File.Exists(game)) File.Delete(game);
        foreach (string old in new[] { "UnderrailFix.dll", "UnderrailFix64.dll" })     // 1.x's runtime, unused now
            if (File.Exists(Path.Combine(dir, old))) { File.Delete(Path.Combine(dir, old)); Console.WriteLine("Removed 1.x's " + old + "."); }

        string version;
        using (var m = ModuleDefinition.ReadModule(Path.Combine(works, Runtime))) version = Version(m);
        Console.WriteLine("Installed UnderRailWorks " + version + " into " + works + ": the game runs 64-bit on .NET 10 and FNA.");
        Console.WriteLine("Settings: UnderRailWorks\\config\\UnderRailWorks.ini (created on the next launch); mods: the Mods folder, the main menu's Mods button, and Options -> Works in game.");
        Console.WriteLine("To undo: run the patcher with --uninstall, or delete the UnderRailWorks folder and underrail.exe.config, UnderRailWorks.Start.dll and mscoree.dll.");
        return 0;
    }

    // Launch-time patching (the launcher calls this by reflection, src/Launcher): the patched game and the game's
    // sfmlnet-*.dll with the 32-bit flag cleared, written into outDir, from the original game (underrail.exe while it's
    // the stock one, else underrail.exe.backup). The game folder isn't touched. Returns what was patched from.
    const string Cache = "UnderRailWorks.cache", StampFile = "stamp.txt";
    // What the patched game is made from: the game (underrail.exe and its backup), Works' runtime and this patcher.
    // The launcher rebuilds the cache when it differs (a game update, a Works update).
    static string Stamp(string dir) { return Stamp(dir, dir); }
    static string Stamp(string dir, string works)
    {
        Func<string, string> md5 = p => { if (!File.Exists(p)) return "-"; using (var h = System.Security.Cryptography.MD5.Create()) using (var f = File.OpenRead(p)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", ""); };
        // The patcher by its copy next to the game (the bundled Linux patcher has no file of its own to read).
        return string.Join(" ", new[] { md5(Path.Combine(dir, Exe)), md5(Path.Combine(dir, Backup)), md5(Path.Combine(works, Runtime)), md5(Path.Combine(works, "UnderRailWorks-Patcher.exe")) });
    }
    // Up to date: true; else rebuilt (BuildInto into <dir>\UnderRailWorks.cache, then the stamp).
    static bool EnsureCache(string dir) { return EnsureCache(dir, dir, null); }
    // works: where Works' files are (a mod manager's profile, --works-root); the cache goes there.
    static bool EnsureCache(string dir, string works) { return EnsureCache(dir, works, null); }
    // mods: the Mods folder whose switched-on mods' patchers run (ModPatchers.cs; the launcher passes it, the installer
    // doesn't). Their DLLs are part of the stamp. LastBuildNotes says what happened, for the launcher's log.
    static bool EnsureCache(string dir, string works, string mods)
    {
        LastBuildNotes = new List<string>();
        LastGameVersion = null;
        var patchers = FindModPatchers(mods, works);
        string cache = Path.Combine(works, Cache), stampPath = Path.Combine(cache, StampFile), stamp = Stamp(dir, works) + PatchersStamp(patchers);
        if (File.Exists(Path.Combine(cache, Game)) && File.Exists(stampPath) && File.ReadAllText(stampPath) == stamp) return true;
        BuildInto(dir, works, cache, patchers);
        File.WriteAllText(stampPath, stamp);
        foreach (var p in patchers)
            LastBuildNotes.Add("patcher " + p.Id + " (" + p.Type + "): " + (p.Failed != null ? "failed, left out (the game starts without it, and the mod isn't loaded): " + p.Failed : p.Warning != null ? "ran; warning: " + p.Warning : "ran"));
        if (TokenReport != null) LastBuildNotes.Add("stock metadata tokens not all kept: " + TokenReport);
        return false;
    }

    static string BuildInto(string dir, string outDir) { return BuildInto(dir, dir, outDir, new List<ModPatcher>()); }
    static string BuildInto(string dir, string works, string outDir) { return BuildInto(dir, works, outDir, new List<ModPatcher>()); }
    static string BuildInto(string dir, string works, string outDir, List<ModPatcher> patchers)
    {
        string exe = Path.Combine(dir, Exe), backup = Path.Combine(dir, Backup);
        string source = KindOf(exe) == Kind.Stock ? exe : backup;
        if (!File.Exists(source) || KindOf(source) != Kind.Stock) throw new Exception("no original " + Exe + " to patch from (Steam's \"Verify integrity of game files\" puts it back)");
        CheckGame(source, Path.Combine(works, Runtime), works);
        Directory.CreateDirectory(outDir);
        WriteSafely(Path.Combine(outDir, Game), Patch(source, Path.Combine(works, Runtime), patchers));
        WritePatchersReport(outDir, patchers);
        foreach (string lib in SfmlNet)
        {
            string orig = File.Exists(Path.Combine(dir, lib) + ".backup") ? Path.Combine(dir, lib) + ".backup" : Path.Combine(dir, lib);
            byte[] b = File.ReadAllBytes(orig);
            ClearClr32Bit(b);
            File.WriteAllBytes(Path.Combine(outDir, lib), b);
        }
        KeepLibraries(works, outDir);
        return Path.GetFileName(source);
    }

    // Before anything is built: the game build is one Works supports (GameBuilds: a known exe, or an exe of a supported
    // version), and every game name compiled into UnderRailWorks.dll exists in it (GameRefs). Either failing is "this
    // game version isn't supported (...)": the launcher tells the player (once per game version) and starts the stock game
    // (CantPatch).
    // Tests only (tools/smoketest/unpatchable.sh): UNDERRAILWORKS_TEST_UNPATCHABLE=1 as an exe of a version Works
    // doesn't support, UNDERRAILWORKS_TEST_UNKNOWNBUILD=1 as an exe not in the known list (its version supported),
    // UNDERRAILWORKS_TEST_MISSINGNAME=<name> as an exe lacking that name.
    // The game version CheckGame read from the exe ("1.3.1.2"; its MD5 when the version isn't found), for the launcher:
    // it tells the player once per game version that Works doesn't support it (Launcher.cs, CantPatch).
    internal static string LastGameVersion;
    static void CheckGame(string source, string runtime, string works)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        string md5;
        using (var h = System.Security.Cryptography.MD5.Create()) using (var f = File.OpenRead(source)) md5 = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
        using (var game = ModuleDefinition.ReadModule(source, new ReaderParameters { ReadingMode = ReadingMode.Deferred }))
        {
            string version = GameRefs.VersionOf(game);
            LastGameVersion = version ?? "md5 " + md5;
            var known = new Dictionary<string, string>(GameBuilds.Known, StringComparer.OrdinalIgnoreCase);
            var versions = GameBuilds.Versions.ToList();
            if (Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_UNPATCHABLE") == "1") { known.Clear(); versions = new List<string> { "0.0.0.1" }; }
            if (Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_UNKNOWNBUILD") == "1") known.Clear();
            var verdict = GameBuilds.Decide(md5, version, known, versions);
            if (!verdict.Ok) throw new Exception("this game version isn't supported (" + verdict.Why + ")");
            if (LastBuildNotes != null) LastBuildNotes.Add(verdict.Note);
            if (!File.Exists(runtime)) return;
            int refs;
            var missing = GameRefs.Missing(game, runtime, new[] { works }, out refs);
            var fake = Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_MISSINGNAME");
            if (!string.IsNullOrEmpty(fake)) missing.Add(fake + " (test)");
            if (missing.Count > 0)
            {
                Console.WriteLine("game names UnderRailWorks.dll uses that " + Path.GetFileName(source) + " doesn't have (" + missing.Count + " of " + refs + "):");
                foreach (var m in missing) Console.WriteLine("  " + m);
                throw new Exception("this game version isn't supported (" + missing.Count + " of the game's names Works uses are missing: "
                    + string.Join(", ", missing.Take(12).ToArray()) + (missing.Count > 12 ? ", and " + (missing.Count - 12) + " more" : "") + ")");
            }
            if (LastBuildNotes != null) LastBuildNotes.Add("game names: all " + refs + " UnderRailWorks.dll uses resolved in " + Path.GetFileName(source) + " (" + watch.ElapsedMilliseconds + " ms)");
        }
    }

    // Works' copies of the libraries Harmony mods also ship (0Harmony.dll, Mono.Cecil.dll), in the cache, which the
    // launcher searches before the game folder: a mod's zip extracted into the game folder (as many tell players to
    // do) replaces the game folder's copy with its own, often older (VaultVox: Harmony 2.2.2 over Works' 2.4.3, and
    // every Works patch failed). Copied only when at least the version UnderRailWorks.dll was built against, so a
    // copy already replaced isn't taken over; an older one in the cache is then left as it was.
    static readonly string[] SharedLibraries = { "0Harmony", "Mono.Cecil" };
    static void KeepLibraries(string works, string outDir)
    {
        var runtime = Mono.Cecil.ModuleDefinition.ReadModule(Path.Combine(works, Runtime));
        try
        {
            foreach (string name in SharedLibraries)
            {
                var wanted = runtime.AssemblyReferences.FirstOrDefault(r => r.Name == name);
                string from = Path.Combine(works, name + ".dll");
                if (wanted == null || !File.Exists(from)) continue;
                Version have;
                try { have = System.Reflection.AssemblyName.GetAssemblyName(from).Version; } catch { continue; }
                if (have < wanted.Version) { Console.WriteLine(name + ".dll in " + works + " is " + have + " (another mod's?); Works needs " + wanted.Version + ": reinstall Works to put its own back."); continue; }
                // The launcher runs this patcher on the cache's copy (loaded, so locked on Windows and under Wine): the
                // same file isn't copied again (measured: every rebuild with a cache already there failed on it).
                string to = Path.Combine(outDir, name + ".dll");
                if (File.Exists(to) && File.ReadAllBytes(to).SequenceEqual(File.ReadAllBytes(from))) continue;
                try { File.Copy(from, to, true); }
                catch (IOException ex) when (File.Exists(to)) { Console.WriteLine(name + ".dll in the cache is in use (" + ex.Message + "): kept until the next start"); }
            }
        }
        finally { runtime.Dispose(); }
    }

    static int Uninstall(string dir, bool removeMods)
    {
        string exe = Path.Combine(dir, Exe), backup = Path.Combine(dir, Backup), works = Path.Combine(dir, WorksFolder);
        if (KindOf(exe) == Kind.Stock)
        {
            // Steam (an update or "Verify files") already put the original back.
            if (File.Exists(backup)) File.Delete(backup);
            Console.WriteLine(Exe + " is already the original.");
        }
        else
        {
            if (!File.Exists(backup) || KindOf(backup) != Kind.Stock) throw new Exception("No original " + Backup + " to restore. Use Steam's \"Verify integrity of game files\" (or reinstall) instead.");
            File.Copy(backup, exe, true);
            File.Delete(backup);
            Console.WriteLine("Restored the original " + Exe + ".");
        }
        foreach (string lib in SfmlNet)
        {
            string libBackup = Path.Combine(dir, lib + ".backup");
            if (File.Exists(libBackup)) { File.Copy(libBackup, Path.Combine(dir, lib), true); File.Delete(libBackup); }
        }
        // The start files first: without them the game starts as it is, whatever else is left.
        // underrail.exe.config only when it is Works' (another mod's stays; one Works kept comes back: OtherConfig.cs).
        foreach (string line in RemoveConfig(dir)) Console.WriteLine(line);
        foreach (string f in StartFiles.Where(f => f != Config).Concat(new[] { Game, LauncherExe })) if (File.Exists(Path.Combine(dir, f))) File.Delete(Path.Combine(dir, f));
        // The UnderRailWorks folder.
        foreach (string folder in new[] { "dotnet", Cache }) if (Directory.Exists(Path.Combine(dir, folder))) Directory.Delete(Path.Combine(dir, folder), true);
        var left = new List<string>();
        if (Directory.Exists(works)) RemoveTree(works, left);
        if (removeMods && Directory.Exists(Path.Combine(dir, "Mods"))) RemoveTree(Path.Combine(dir, "Mods"), left);
        Console.WriteLine("Removed UnderRailWorks: the start files and the UnderRailWorks folder, with its settings (UnderRailWorks\\config: Works' and the mods').");
        if (left.Count > 0) Console.WriteLine("Still there (in use, e.g. this patcher): " + string.Join(", ", left.Take(5)) + (left.Count > 5 ? "..." : "") + ". Delete the UnderRailWorks folder once this window is closed.");
        Console.WriteLine(removeMods ? "The Mods folder was removed too." : "The Mods folder and saves are kept (--remove-mods also removes Mods).");
        return 0;
    }

    // Deletes a folder, leaving what can't be deleted (a running patcher's own files on Windows) in left.
    static void RemoveTree(string folder, List<string> left)
    {
        foreach (string f in Directory.GetFiles(folder)) try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { left.Add(f); }
        foreach (string d in Directory.GetDirectories(folder)) RemoveTree(d, left);
        try { Directory.Delete(folder); } catch { }
    }

    static bool Same(string a, string b) { return string.Equals(Path.GetFullPath(a).TrimEnd('/', '\\'), Path.GetFullPath(b).TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase); }

    static void CopyTree(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (string d in Directory.GetDirectories(from)) CopyTree(d, Path.Combine(to, Path.GetFileName(d)));
    }

    // Via a temporary file, so a failed write never leaves half a file.
    static void WriteSafely(string path, byte[] data)
    {
        string temp = path + ".new";
        File.WriteAllBytes(temp, data);
        File.Copy(temp, path, true);
        File.Delete(temp);
    }

    // Every type reference into an XNA 4.0 assembly now refers to the same type in FNA (FNA has all of XNA's types,
    // with the same names, in one assembly).
    static void ToFna(ModuleDefinition module, AssemblyNameReference fna)
    {
        var reference = module.AssemblyReferences.FirstOrDefault(r => r.Name == fna.Name);
        if (reference == null) { reference = new AssemblyNameReference(fna.Name, fna.Version) { PublicKeyToken = fna.PublicKeyToken, Culture = fna.Culture }; module.AssemblyReferences.Add(reference); }
        foreach (var t in module.GetTypeReferences())
            if (t.Scope is AssemblyNameReference a && a.Name.StartsWith("Microsoft.Xna.Framework")) t.Scope = reference;
        foreach (var r in module.AssemblyReferences.Where(r => r.Name.StartsWith("Microsoft.Xna.Framework")).ToList()) module.AssemblyReferences.Remove(r);
    }

    static byte[] Patch(string exe, string runtime) { return Patch(exe, runtime, new List<ModPatcher>()); }
    // Works' patches, then the mods' patchers; a patcher that fails is left out and the game patched again from the
    // original (so nothing it changed stays).
    static byte[] Patch(string exe, string runtime, List<ModPatcher> patchers)
    {
        while (true)
        {
            byte[] image = PatchOnce(exe, runtime, patchers);
            if (image != null) return image;
        }
    }

    // Null: a patcher failed (marked in patchers): again without it.
    static byte[] PatchOnce(string exe, string runtime, List<ModPatcher> patchers)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(exe));
        if (!Same(Path.GetDirectoryName(exe), Path.GetDirectoryName(runtime))) resolver.AddSearchDirectory(Path.GetDirectoryName(runtime));
        byte[] original = File.ReadAllBytes(exe);
        var asm = AssemblyDefinition.ReadAssembly(new MemoryStream(original), new ReaderParameters { AssemblyResolver = resolver });
        var module = asm.MainModule;
        var stockTokens = StockTokens(module);
        var fix = ModuleDefinition.ReadModule(runtime, new ReaderParameters { AssemblyResolver = resolver });
        Func<string, string, MethodReference> hook = (type, name) => module.ImportReference(RuntimeType(fix, type).Methods.Single(m => m.Name == name));

        // The game object's constructor (enu, the Game subclass): timing, before the loop starts.
        var gameType = module.EntryPoint.Body.Instructions.Where(i => i.OpCode == OpCodes.Newobj).Select(i => ((MethodReference)i.Operand).DeclaringType.Resolve()).First(t => t != null);
        AppendCall(gameType, ".ctor", hook("FrameRate", "Apply"));
        AppendCall(gameType, ".ctor", hook("WindowIcon", "Apply"));     // the window's icon (WindowIcon.cs)

        // FixStartup.Run(version) runs before anything else in Main: version check against the DLL, DPI awareness.
        var main = module.EntryPoint;
        var mainIl = main.Body.GetILProcessor();
        var first = main.Body.Instructions[0];
        mainIl.InsertBefore(first, Instruction.Create(OpCodes.Ldstr, Version(fix)));
        mainIl.InsertBefore(first, Instruction.Create(OpCodes.Call, hook("FixStartup", "Run")));
        // Every other engine-fix hook (resolution, interface scale and zoom, dropdowns, the world drawing points, the
        // Options tab, save screenshots) is a Harmony patch made in FixStartup.Run (src/Runtime/EngineFixHooks.cs, which
        // has the measurement that small methods are safe to patch there).

        Patch64(module, hook, fix);

        // The mods' preloader patchers (ModPatchers.cs), after Works' own patches.
        var running = patchers.Where(p => p.Failed == null).ToList();
        if (!RunModPatchers(asm, patchers, stockTokens)) return null;
        byte[] image;
        try { image = WriteKeepingTokens(asm, stockTokens); }
        catch (Exception ex)
        {
            if (running.Count == 0) throw;
            // Which one made the game unwritable isn't known: all of them are left out.
            foreach (var p in running) p.Failed = "the patched game couldn't be written after " + string.Join(", ", running.Select(r => r.Id).ToArray()) + " patched it: " + ex.Message;
            return null;
        }
        // Cecil drops IMAGE_FILE_LARGE_ADDRESS_AWARE and friends; keep the original COFF characteristics.
        Array.Copy(original, Coff(original), image, Coff(image), 2);
        return image;
    }

    // Each patch must find exactly what this version of the game has, or nothing is written.
    static void Expect(string what, int found, int expected)
    {
        if (found != expected) throw new Exception("this game version isn't supported (" + what + ": found " + found + ", expected " + expected + ")");
    }

    static void Patch64(ModuleDefinition module, Func<string, string, MethodReference> hook, ModuleDefinition fix)
    {
        // SFML music: every use of an SFML type becomes an object handled by FixMusic.
        var music = new Dictionary<string, string> {
            { ".ctor", "Create" }, { "get_Status", "Status" }, { "set_Loop", "SetLoop" }, { "set_Volume", "SetVolume" },
            { "set_Pitch", "SetPitch" }, { "Play", "Play" }, { "Stop", "Stop" }, { "Dispose", "Dispose" } };
        Func<TypeReference, bool> sfml = t => t != null && t.Scope != null && t.Scope.Name.StartsWith("sfmlnet");
        int calls = 0, steam = 0;
        foreach (var type in module.GetTypes())
        {
            foreach (var f in type.Fields.Where(f => sfml(f.FieldType))) f.FieldType = module.TypeSystem.Object;
            foreach (var m in type.Methods.Where(m => m.HasBody))
            {
                foreach (var v in m.Body.Variables.Where(v => sfml(v.VariableType))) v.VariableType = module.TypeSystem.Object;
                foreach (var i in m.Body.Instructions)
                {
                    var r = i.Operand as MethodReference;
                    if (r == null) continue;
                    if (sfml(r.DeclaringType))
                    {
                        string target;
                        if (!music.TryGetValue(r.Name, out target)) throw new Exception("this game version isn't supported (SFML " + r.DeclaringType.Name + "." + r.Name + ")");
                        i.OpCode = OpCodes.Call; i.Operand = hook("FixMusic", target); calls++;
                    }
                    else if (r.Name.StartsWith("SteamHelper_") && r.DeclaringType.Name == "efl")
                    {
                        i.OpCode = OpCodes.Call; i.Operand = hook("SteamBridge", r.Name.Substring("SteamHelper_".Length)); steam++;
                    }
                }
            }
        }
        Expect("SFML music calls", calls, 10);
        if (steam == 0) throw new Exception("this game version isn't supported (no Steam calls found)");

        // GOG Galaxy (enu creates the Galaxy manager axn when Galaxy.dll is there): GalaxyBridge instead, which runs Galaxy
        // in the 32-bit helper (GalaxyCSharp's natives are 32-bit only).
        var galaxy = module.GetType("enu").Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions
            .Where(i => i.OpCode == OpCodes.Newobj && ((MethodReference)i.Operand).DeclaringType.Name == "axn")).ToList();
        Expect("Galaxy manager", galaxy.Count, 1);
        foreach (var i in galaxy) i.Operand = module.ImportReference(RuntimeType(fix, "GalaxyBridge").Methods.Single(m => m.IsConstructor && !m.IsStatic));

        // tb uses the game window as a WinForms Form: (Form)Control.FromHandle(Window.Handle), then Form members. The
        // handle read is dropped and the GameWindow goes to FnaWindow.Form; the Form members to FnaWindow.
        var tb = module.GetType("tb");
        var formMembers = new Dictionary<string, string> {
            { "set_StartPosition", "SetStartPosition" }, { "get_FormBorderStyle", "GetBorderStyle" }, { "set_FormBorderStyle", "SetBorderStyle" },
            { "get_Location", "GetLocation" }, { "set_Location", "SetLocation" }, { "get_Width", "GetWidth" }, { "get_Height", "GetHeight" } };
        int forms = 0;
        foreach (var m in tb.Methods.Where(m => m.HasBody))
        {
            var lookups = m.Body.Instructions.Where(i => i.Operand is MethodReference r && r.Name == "FromHandle" && r.DeclaringType.FullName == "System.Windows.Forms.Control").ToList();
            if (lookups.Count == 0) continue;
            foreach (var i in lookups)
            {
                var handle = i.Previous;
                var cast = i.Next;
                if (!(handle.Operand is MethodReference h && h.Name == "get_Handle" && h.DeclaringType.Name == "GameWindow") || cast.OpCode != OpCodes.Castclass)
                    throw new Exception("this game version isn't supported (window form in tb." + m.Name + ")");
                handle.OpCode = OpCodes.Nop; handle.Operand = null;
                cast.OpCode = OpCodes.Nop; cast.Operand = null;
                i.OpCode = OpCodes.Call; i.Operand = hook("FnaWindow", "Form");
                forms++;
            }
            foreach (var v in m.Body.Variables.Where(v => v.VariableType.FullName == "System.Windows.Forms.Form")) v.VariableType = module.TypeSystem.Object;
            foreach (var i in m.Body.Instructions)
            {
                var r = i.Operand as MethodReference;
                if (r == null || r.DeclaringType.Namespace != "System.Windows.Forms" || (r.DeclaringType.Name != "Form" && r.DeclaringType.Name != "Control")) continue;
                string target;
                if (!formMembers.TryGetValue(r.Name, out target)) throw new Exception("this game version isn't supported (window Form." + r.Name + " in tb." + m.Name + ")");
                i.OpCode = OpCodes.Call; i.Operand = hook("FnaWindow", target);
            }
        }
        Expect("window form lookups", forms, 4);
        // tb.lg(): the window handle bso passes to ClientToScreen (cursor warps); FNA's is an SDL window, not an HWND.
        var lg = tb.Methods.Single(m => m.Name == "lg" && m.Parameters.Count == 0 && m.ReturnType.MetadataType == MetadataType.IntPtr);
        foreach (var ret in lg.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
            lg.Body.GetILProcessor().InsertBefore(ret, Instruction.Create(OpCodes.Call, hook("FnaWindow", "Hwnd")));

        // Saves name XNA types with the assembly that wrote them; e6e.av3(typeName, assembly, throw) resolves them.
        var resolve = module.GetType("e6e").Methods.Single(m => m.Name == "av3" && m.Parameters.Count == 3 && m.Parameters[0].ParameterType.MetadataType == MetadataType.String);
        var resolveIl = resolve.Body.GetILProcessor();
        var resolveStart = resolve.Body.Instructions[0];
        foreach (var p in resolve.Parameters.Take(2))
        {
            resolveIl.InsertBefore(resolveStart, Instruction.Create(OpCodes.Ldarg, p));
            resolveIl.InsertBefore(resolveStart, Instruction.Create(OpCodes.Call, hook("FnaMode", "SaveTypeName")));
            resolveIl.InsertBefore(resolveStart, Instruction.Create(OpCodes.Starg, p));
        }

        // ...and e6e.av5(type, out typeName, out assembly, bool) names them when saving: written as XNA names (SavedName).
        var name = module.GetType("e6e").Methods.Single(m => m.Name == "av5" && m.Parameters.Count == 4 && m.Parameters[1].ParameterType.IsByReference && m.Parameters[2].ParameterType.IsByReference);
        var nameIl = name.Body.GetILProcessor();
        foreach (var ret in name.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
        {
            // As in AppendCall: the first inserted instruction takes the ret's place, so branches to it run the hook.
            nameIl.InsertAfter(ret, Instruction.Create(OpCodes.Ret));
            nameIl.InsertAfter(ret, Instruction.Create(OpCodes.Call, hook("FnaMode", "SavedName")));
            nameIl.InsertAfter(ret, Instruction.Create(OpCodes.Ldarg_3));
            nameIl.InsertAfter(ret, Instruction.Create(OpCodes.Ldarg_2));
            ret.OpCode = OpCodes.Ldarg_1; ret.Operand = null;
        }

        // be3 (the game's formatter) names types the binder leaves unnamed itself: type.Assembly.FullName, type.FullName.
        var writer = module.GetType("be3").Methods.Single(m => m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "BindToName"));
        int assemblies = 0, typeNames = 0;
        foreach (var i in writer.Body.Instructions)
        {
            var r = i.Operand as MethodReference;
            if (r == null) continue;
            if (r.Name == "get_FullName" && r.DeclaringType.FullName == "System.Reflection.Assembly" && i.Previous.Operand is MethodReference g && g.Name == "get_Assembly")
            {
                i.Previous.OpCode = OpCodes.Nop; i.Previous.Operand = null;
                i.OpCode = OpCodes.Call; i.Operand = hook("FnaMode", "WrittenAssembly"); assemblies++;
            }
            else if (r.Name == "get_FullName" && r.DeclaringType.FullName == "System.Type")
            {
                i.OpCode = OpCodes.Call; i.Operand = hook("FnaMode", "WrittenTypeName"); typeNames++;
            }
        }
        Expect("formatter assembly names", assemblies, 1);
        Expect("formatter type names", typeNames, 1);

        module.Attributes &= ~(ModuleAttributes.Required32Bit | ModuleAttributes.Preferred32Bit);
        ToFna(module, fix.AssemblyReferences.Single(r => r.Name == "FNA"));
    }

    // COMIMAGE_FLAGS_32BITREQUIRED / 32BITPREFERRED in a .NET PE's CLI header, cleared in place (no rewrite, so a
    // strong-name signature stays byte-identical otherwise; Mono doesn't check it, .NET skips it for full trust).
    static void ClearClr32Bit(byte[] pe)
    {
        int h = BitConverter.ToInt32(pe, 0x3C);
        int dirs = h + 24 + (BitConverter.ToUInt16(pe, h + 24) == 0x10b ? 96 : 112);
        int cliRva = BitConverter.ToInt32(pe, dirs + 14 * 8);
        int sections = BitConverter.ToUInt16(pe, h + 6), table = h + 24 + BitConverter.ToUInt16(pe, h + 20);
        for (int i = 0; i < sections; i++)
        {
            int s = table + i * 40, va = BitConverter.ToInt32(pe, s + 12), size = Math.Max(BitConverter.ToInt32(pe, s + 8), 1), raw = BitConverter.ToInt32(pe, s + 20);
            if (cliRva >= va && cliRva < va + size)
            {
                int flags = cliRva - va + raw + 16;
                Array.Copy(BitConverter.GetBytes(BitConverter.ToInt32(pe, flags) & ~0x20002), 0, pe, flags, 4);
                return;
            }
        }
        throw new Exception("no CLI header");
    }

    static int Coff(byte[] pe) { return BitConverter.ToInt32(pe, 0x3C) + 4 + 18; }

    // The runtime's types the patch calls: Works' plumbing is in UnderRailWorks.Internal (FixStartup and FixVersion
    // stay global: older patched exes call FixStartup.Run by that name).
    static TypeDefinition RuntimeType(ModuleDefinition fix, string name)
    {
        return fix.GetType(name) ?? fix.GetType("UnderRailWorks.Internal." + name) ?? fix.GetType("UnderRailWorks." + name);
    }

    // Calls hook(this) just before every return of type.name(), the instance void method without parameters.
    static void AppendCall(TypeDefinition type, string name, MethodReference hook)
    {
        var method = type.Methods.Single(m => m.Name == name && m.Parameters.Count == 0 && m.ReturnType.MetadataType == MetadataType.Void && !m.IsStatic);
        var il = method.Body.GetILProcessor();
        foreach (var ret in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
        {
            // Branches into the old ret now land on the inserted call, since it takes the ret's place.
            il.InsertAfter(ret, Instruction.Create(OpCodes.Ret));
            il.InsertAfter(ret, Instruction.Create(OpCodes.Call, hook));
            ret.OpCode = OpCodes.Ldarg_0; ret.Operand = null;
        }
    }
}
