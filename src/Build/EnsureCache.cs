// Build tool (not shipped): builds the patched game into a game copy's UnderRailWorks\UnderRailWorks.cache the way the
// launcher does at a start (Patcher.EnsureCache in UnderRailWorks.Patching.dll, called by reflection as the launcher
// calls it), for checks that need the patched game without starting it: tools/check-release.sh,
// tools/savecheck/check-saves.sh, tools/smoketest/msnet.sh. Runs on Mono (MONO_PATH = the folder of Mono.Cecil.dll).
// No mods' patchers (no Mods folder is passed): with a mod that has one, the launcher rebuilds the cache at the start.
//   mono EnsureCache.exe <game folder> [<Works' folder>, default <game folder>/UnderRailWorks]
// Prints "up to date" or "built", then the build's notes; exit 1 with the reason when the build refused or failed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

static class EnsureCacheTool
{
    static int Main(string[] args)
    {
        if (args.Length < 1) { Console.Error.WriteLine("usage: EnsureCache.exe <game folder> [<Works' folder>]"); return 2; }
        string dir = Path.GetFullPath(args[0]), works = Path.GetFullPath(args.Length > 1 ? args[1] : Path.Combine(dir, "UnderRailWorks"));
        var type = Assembly.LoadFrom(Path.Combine(works, "UnderRailWorks.Patching.dll")).GetType("Patcher", true);
        var ensure = type.GetMethod("EnsureCache", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(string) }, null);
        int code = 0;
        try { Console.WriteLine((bool)ensure.Invoke(null, new object[] { dir, works }) ? "up to date" : "built"); }
        catch (TargetInvocationException ex) { Console.WriteLine("failed: " + ex.InnerException.Message); code = 1; }
        var notes = type.GetField("LastBuildNotes", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) as List<string>;
        if (notes != null) foreach (var line in notes) Console.WriteLine(line);
        return code;
    }
}
