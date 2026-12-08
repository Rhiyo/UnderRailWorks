// Called first thing in the game's Main, before the window exists.
// Run(string) is the one hook every version of the patch calls, so its signature must never change; that is also why
// FixStartup is public and stays in the global namespace (a patched game built by an earlier Works calls it by this
// name). Not part of Works' API: mods never call it.
using System;
using System.Runtime.InteropServices;
using UnderRailWorks;
using UnderRailWorks.Internal;

public static class FixStartup
{
    // patched = the FixVersion of the UnderRailWorks.dll the patched game was built with (src/Installer).
    public static void Run(string patched)
    {
        Log.Start();     // the header: Works, the game, the system, .NET
        // Tests only (tools/smoketest/unpatchable.sh): the game stops with an error here, as a crash would.
        if (Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_CRASH") == "1") throw new InvalidOperationException("test: a crash at the game's start");
        if (patched != FixVersion.Value)
        {
            // Another version's hooks may not exist in this DLL; stop with a clear message instead of a crash later.
            string message = "UnderRailWorks.dll is version " + FixVersion.Value + ", but the game was patched by version " + patched
                + ".\n\nStart the game again: Works rebuilds its patched game when Works changes. If this stays, reinstall UnderRailWorks.";
            Log.Error(message.Replace("\n\n", " "));
            try { MessageBox(IntPtr.Zero, message, "UnderRailWorks", 0x10); } catch { }
            Environment.Exit(1);
        }
        try { FnaMode.Startup(); }
        catch (Exception ex) { Log.Warn("startup (FNA mode): " + ex.Message); }
        try { GameTrace.Install(); }     // after FnaMode's diagnostics settings: the first Trace use loads them
        catch (Exception ex) { Log.Warn("log: the game's trace output can't be read: " + ex.Message); }
        try
        {
            if (FixSettings.DpiAware) DpiAware(); else DpiUnaware();
        }
        catch (Exception ex) { Log.Warn("startup: " + ex.Message); }
        CoreCompat.Startup();
        try { EngineFixHooks.Install(); }     // the engine fixes' Harmony hooks, before the mods (EngineFixHooks.cs)
        catch (Exception ex) { Log.Error("UnderRailWorks: engine fix hooks: " + ex); }
        try { ModLoader.Init(); }
        catch (Exception ex) { Log.Warn("mods: " + ex); }
    }

    // XNA games aren't marked DPI-aware, so with display scaling Windows stretches the window and reports a smaller
    // screen. Per-monitor v2 awareness (Windows 10 1703+), falling back to the older calls. Not needed under Wine,
    // which doesn't virtualise DPI for games, so it's skipped there.
    static void DpiAware()
    {
        if (Environment.OSVersion.Platform != PlatformID.Win32NT || IsWine()) return;
        string how;
        // Already so from the launcher's manifest (src/Launcher/app.manifest): the calls below would then fail.
        try { if (AreDpiAwarenessContextsEqual(GetThreadDpiAwarenessContext(), new IntPtr(-4))) { Log.Write("DPI awareness: per-monitor v2 (the launcher's manifest)"); return; } }
        catch (EntryPointNotFoundException) { }
        try { how = SetProcessDpiAwarenessContext(new IntPtr(-4)) ? "per-monitor v2" : null; } catch (EntryPointNotFoundException) { how = null; }
        if (how == null) try { how = SetProcessDpiAwareness(2) == 0 ? "per-monitor" : null; } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        if (how == null) how = SetProcessDPIAware() ? "system" : "unchanged (already set?)";
        Log.Write("DPI awareness: " + how);
    }

    // DpiAware=0: the launcher's manifest (src/Launcher/app.manifest) makes the process per-monitor aware before any
    // code runs, and a process can't take that back; a thread can, for the windows it creates from then on (Windows 10
    // 1607+). This is the game's main thread, before its window exists, so the game's window gets Windows' own scaling
    // as the setting promises. (Not measured on Windows itself yet: TODO.md.)
    static void DpiUnaware()
    {
        if (Environment.OSVersion.Platform != PlatformID.Win32NT || IsWine()) return;
        string how;
        try { how = SetThreadDpiAwarenessContext(new IntPtr(-1)) != IntPtr.Zero ? "unaware for the game's window (DpiAware=0)" : "unchanged (DpiAware=0 couldn't be applied)"; }
        catch (EntryPointNotFoundException) { how = "unchanged (DpiAware=0 needs Windows 10 1607 or later)"; }
        Log.Write("DPI awareness: " + how);
    }

    static bool IsWine()
    {
        IntPtr ntdll = GetModuleHandle("ntdll.dll");
        return ntdll != IntPtr.Zero && GetProcAddress(ntdll, "wine_get_version") != IntPtr.Zero;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBox(IntPtr owner, string text, string caption, uint type);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern IntPtr GetThreadDpiAwarenessContext();
    [DllImport("user32.dll")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
    [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int value);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module, string name);
}
