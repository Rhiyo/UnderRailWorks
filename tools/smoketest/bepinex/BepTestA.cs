// tools/smoketest/bepinex.sh's first test plugin (BepInEx 6, built like a plugin for the stock game: 32-bit only, against
// BepInEx and HarmonyX). Two plugin classes in one DLL (each its own mod), Config.Bind, HarmonyInstance + PatchAll(Type),
// Harmony.CreateAndPatchAll / UnpatchSelf (HarmonyX only), Assembly.Location of itself and of the game, a log
// listener, a method using .NET Framework only (AppDomainManager: left out and noted), a constructor and an iterator
// using it (they throw, noted as probably not working).
using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.NET.Common;
using HarmonyLib;

namespace BepTest
{
    [BepInPlugin("works.test.bepa", "Bep Test A", "1.2.0")]
    public class PluginA : BasePlugin
    {
        public static PluginA Instance;
        public static int Target() { return 1; }
        public static int Target2() { return 10; }
        public static int Target3() { return 100; }
        class Listener : ILogListener
        {
            public LogLevel LogLevelFilter { get { return LogLevel.All; } }
            public string Got;
            public void LogEvent(object sender, LogEventArgs e) { if (Got == null && e.Source != null && sender == e.Source) Got = e.Source.SourceName; }
            public void Dispose() { }
        }
        static string Framework() { return typeof(System.AppDomainManager).Name; }
        // Shapes that can't be left out quietly (ModCompat): they throw, and the Mods screen says "Probably won't work".
        class Half { public object Manager = typeof(System.AppDomainManager); }
        static System.Collections.Generic.IEnumerable<int> Iterator() { yield return typeof(System.AppDomainManager).Name.Length; }
        static string Throws(Action a) { try { a(); return "ran"; } catch (PlatformNotSupportedException) { return "throws"; } }
        public override void Load()
        {
            Instance = this;
            var count = Config.Bind("General", "Count", 3, "A number (test)");
            int changed = 0;
            Config.SettingChanged += (s, e) => changed++;
            count.Value = 5;
            var listener = new Listener();
            BepInEx.Logging.Logger.Listeners.Add(listener);
            Log.LogInfo("bepa: config Count=" + count.Value + " changed=" + changed + " file=" + File.Exists(Config.ConfigFilePath));
            BepInEx.Logging.Logger.Listeners.Remove(listener);
            Log.LogInfo("bepa: listener source=" + listener.Got);
            Log.LogInfo("bepa: harmony id=" + HarmonyInstance.Id);
            HarmonyInstance.PatchAll(typeof(PatchesA));
            var made = Harmony.CreateAndPatchAll(typeof(PatchesB), "works.test.bepa.cap");
            var gone = Harmony.CreateAndPatchAll(typeof(PatchesC), "works.test.bepa.gone");
            int before = Target3();
            gone.UnpatchSelf();
            Log.LogInfo("bepa: patched " + Target() + " " + Target2() + " " + made.Id + " unpatchself " + before + "->" + Target3());
            string mine = typeof(PluginA).Assembly.Location;
            var game = Type.GetType("tb, underrail");
            string theirs = game == null ? "?" : game.Assembly.Location;
            Log.LogInfo("bepa: location " + Path.GetFileName(mine) + " exists=" + File.Exists(mine) + "; game " + Path.GetFileName(theirs) + " data=" + Directory.Exists(Path.Combine(Path.GetDirectoryName(theirs), "data")));
            Log.LogInfo("bepa: framework-only method returned " + (Framework() ?? "null"));
            Log.LogInfo("bepa: constructor " + Throws(() => new Half()) + ", iterator " + Throws(() => { foreach (var i in Iterator()) { } }));
        }
    }

    // A second plugin class in the same DLL: its own mod.
    [BepInPlugin("works.test.bepa2", "Bep Test A2", "0.1.0")]
    public class PluginA2 : BasePlugin
    {
        public static bool Loaded;
        public override void Load() { Loaded = true; Log.LogInfo("bepa2: loaded"); }
    }

    [HarmonyPatch(typeof(PluginA), "Target")]
    static class PatchesA { [HarmonyPostfix] static void Post(ref int __result) { __result = 2; } }
    static class PatchesB { [HarmonyPatch(typeof(PluginA), "Target2"), HarmonyPostfix] static void Post(ref int __result) { __result = 20; } }
    static class PatchesC { [HarmonyPatch(typeof(PluginA), "Target3"), HarmonyPostfix] static void Post(ref int __result) { __result = 200; } }
}
