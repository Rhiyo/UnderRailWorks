// The game's Steam calls (efl's SteamHelper_* P/Invokes into Styg's 32-bit SteamHelper.dll), redirected here by the
// experimental-64bit patch. 32-bit process: straight to SteamHelper.dll, as before. 64-bit: SteamHelper.dll and
// steam_api.dll are 32-bit and can't load, and Valve's steam_api64.dll may not be redistributed, so the calls go to
// UnderrailSteamHost.exe, a 32-bit helper process that loads the game's own SteamHelper.dll, over its stdin/stdout:
// one command per line ("Name arg..."), one result per line.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnderRailWorks;

namespace UnderRailWorks.Internal
{

public static class SteamBridge
{
    static bool Native => IntPtr.Size == 4;
    static Process host;
    static StreamWriter input;
    static StreamReader output;
    static readonly object Gate = new object();
    static bool shutDown;                        // after ShutdownSteam (the game exiting): no new helper
    static int started;                          // helper processes started
    static bool answered;                        // the current helper has answered at least once
    static bool ended;                           // the current helper closed its output (it ended, or is ending)
    static string gaveUp;                        // why there is no helper for the rest of the session (null: there may be one)
    static bool? onWine, onDeck;                 // fixed for the session; asked repeatedly

    // How long the game waits for a reply. The calls come from the game's thread, so a helper that hangs must not hold
    // it: after this the helper is ended and the call returns null (false / 0 to the game, as without Steam).
    // InitSteam and GalaxyInit start the stores' clients and may take longer, and so does a helper's first answer (its
    // process start is in it: ~0.1 s here, unmeasured on slow machines such as the Steam Deck).
    const int ReplyMs = 3000, StartMs = 15000;
    // A helper that ends (or stops answering) is started again only if it had answered before (it worked, then
    // something ended it), and at most this many times in a session. One that never answers isn't started again: every
    // call would otherwise start a new process that dies again (as one did beside the stand-in mscoree.dll, Dec 2026).
    const int MaxStarts = 3;

    internal static string Call(string command) { return Call(command, command); }

    // Also used by GalaxyBridge (GOG Galaxy goes through the same helper). shown: what the log records instead of the
    // command (GalaxyInit carries the game's GOG credentials).
    internal static string Call(string command, string shown)
    {
        lock (Gate)
        {
            if (shutDown || gaveUp != null) return null;
            try
            {
                if (host == null || ended || host.HasExited)
                {
                    if (host != null)
                    {
                        string why = "the helper ended (exit code " + SafeExitCode() + ")" + (answered ? "" : " without answering");
                        if (!answered || started >= MaxStarts) return GiveUp(why + (answered ? "; started " + started + " times" : ""));
                        try { input.Close(); } catch { }
                        Log.Warn("helper: " + why + "; starting it again");
                    }
                    var start = new ProcessStartInfo(WorksHome.File("UnderrailSteamHost.exe"))
                    {
                        UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true,
                        WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory,     // the game folder: its natives (SteamHost.cs)
                    };
                    host = Process.Start(start);
                    input = host.StandardInput; input.AutoFlush = true;
                    output = host.StandardOutput;
                    answered = ended = false;
                    started++;
                    Log.Write("helper: started process " + host.Id + (started > 1 ? " (start " + started + ")" : ""));
                }
                // The write is bounded too: a helper that stops reading its input fills the pipe, and a long line
                // (Online's NetSend parts are ~350 KB) then blocks the writer until the helper reads.
                StreamWriter to = input; StreamReader from = output;
                var io = System.Threading.Tasks.Task.Run(() => { to.WriteLine(command); return from.ReadLine(); });
                int wait = !answered || command.StartsWith("InitSteam") || command.StartsWith("GalaxyInit") ? StartMs : ReplyMs;
                if (!io.Wait(wait))
                {
                    try { host.Kill(); } catch { }
                    return GiveUp(shown.Split(' ')[0] + " got no reply in " + wait / 1000 + " s (the helper was ended)");
                }
                string reply = io.Result;
                if (reply == null)
                {
                    ended = true;
                    // It ended on this call; the next call decides whether to start it again.
                    Log.Warn("helper: " + shown.Split(' ')[0] + ": the helper ended before answering (exit code " + SafeExitCode() + ")");
                    return null;
                }
                answered = true;
                // Online's traffic (every frame, and data) isn't logged; Online logs what happens.
                // NetInfo (asked every few seconds by Online) only at Debug.
                if (!shown.StartsWith("NetPoll") && !shown.StartsWith("NetSend") && !shown.StartsWith("NetMembers") && !shown.StartsWith("NetFriends"))
                {
                    if (shown.StartsWith("NetInfo")) Log.Debug("helper: " + shown + " -> " + reply);
                    else Log.Write("helper: " + shown + " -> " + reply);
                }
                return reply;
            }
            catch (Exception ex) { Log.Warn("helper: " + shown.Split(' ')[0] + " failed: " + ex.GetBaseException().Message); return null; }
        }
    }

    // No helper for the rest of the session: the game goes on as it does without Steam/GOG (achievements aren't sent).
    static string GiveUp(string why)
    {
        gaveUp = why;
        Log.Error("helper: " + why + ": no Steam/GOG helper for the rest of this session (achievements, Steam Deck checks and Steam networking are off). Please report this with this log.");
        try { input?.Close(); } catch { }
        host = null;
        return null;
    }

    static string SafeExitCode() { try { host.WaitForExit(1000); return host.ExitCode.ToString(); } catch { return "?"; } }

    static bool Bool(string command) { return Call(command) == "1"; }

    // The GOG version has no SteamHelper.dll: every Steam call would fail in the helper (DllNotFoundException, which the
    // stock game also gets and takes as false), and the game asks InitSteam again every 5 minutes. Then the game's Steam
    // calls are answered false / 0 here without asking the helper, and the log says so once. The helper still starts
    // for GOG Galaxy (GalaxyBridge calls Call directly). Seen on the GOG copy of 1.3.1.2 on Windows (Nov 30 2026).
    // GameFolder: where the game's SteamHelper.dll is looked for (the unit test points it at a folder of its own).
    internal static string GameFolder = AppDomain.CurrentDomain.BaseDirectory;
    static bool? steamHelperThere;
    static bool NoSteam
    {
        get
        {
            if (steamHelperThere == null)
            {
                steamHelperThere = File.Exists(Path.Combine(GameFolder, "SteamHelper.dll"));
                if (!steamHelperThere.Value) Log.Write("helper: no SteamHelper.dll in the game folder (the GOG version): the game's Steam calls are answered false without the helper");
            }
            return !steamHelperThere.Value;
        }
    }

    // The game has called InitSteam (at its start, then every 5 minutes while it fails): Online asks for the player after it.
    internal static bool InitAsked;
    public static bool InitSteam()
    {
        try { return Native ? SteamHelper_InitSteam() : !NoSteam && Bool("InitSteam"); }
        finally { InitAsked = true; }
    }
    public static void ShutdownSteam()
    {
        if (Native) { SteamHelper_ShutdownSteam(); return; }
        if (!NoSteam) Call("ShutdownSteam");
        lock (Gate) { shutDown = true; try { input?.Close(); host?.WaitForExit(2000); } catch { } host = null; }
    }
    public static bool SetAchievement(string name) { return Native ? SteamHelper_SetAchievement(name) : !NoSteam && Bool("SetAchievement " + name); }
    public static bool ClearAchievement(string name) { return Native ? SteamHelper_ClearAchievement(name) : !NoSteam && Bool("ClearAchievement " + name); }
    public static int IncrementStat(string name)
    {
        if (Native) return SteamHelper_IncrementStat(name);
        if (NoSteam) return 0;
        int v; return int.TryParse(Call("IncrementStat " + name), out v) ? v : 0;
    }
    public static bool ResetAllStats(bool achievements) { return Native ? SteamHelper_ResetAllStats(achievements) : !NoSteam && Bool("ResetAllStats " + (achievements ? 1 : 0)); }
    // The game's SteamHelper.dll doesn't have these two (EntryPointNotFound, which the game treats as false); the helper
    // answers "error ...", i.e. false here too.
    public static bool IsOnSteamDeck() { return Native ? SteamHelper_IsOnSteamDeck() : (onDeck ?? (onDeck = !NoSteam && Bool("IsOnSteamDeck")).Value); }
    public static bool IsRunningOnWine() { return Native ? SteamHelper_IsRunningOnWine() : (onWine ?? (onWine = !NoSteam && Bool("IsRunningOnWine")).Value); }
    public static bool ShowKeyboard(int a, int b, int c, int d) { return Native ? SteamHelper_ShowKeyboard(a, b, c, d) : !NoSteam && Bool("ShowKeyboard " + a + " " + b + " " + c + " " + d); }

    // The same declarations as the game's (efl).
    [DllImport("SteamHelper.dll", CallingConvention = CallingConvention.Cdecl)] static extern bool SteamHelper_InitSteam();
    [DllImport("SteamHelper.dll", CallingConvention = CallingConvention.Cdecl)] static extern void SteamHelper_ShutdownSteam();
    [DllImport("SteamHelper.dll", CallingConvention = CallingConvention.Cdecl)] static extern bool SteamHelper_SetAchievement(string name);
    [DllImport("SteamHelper.dll", CallingConvention = CallingConvention.Cdecl)] static extern bool SteamHelper_ClearAchievement(string name);
    [DllImport("SteamHelper.dll", CallingConvention = CallingConvention.Cdecl)] static extern int SteamHelper_IncrementStat(string name);
    [DllImport("SteamHelper.dll", CallingConvention = CallingConvention.Cdecl)] static extern bool SteamHelper_ResetAllStats(bool achievements);
    [DllImport("SteamHelper.dll", CallingConvention = CallingConvention.Cdecl)] static extern bool SteamHelper_IsOnSteamDeck();
    [DllImport("SteamHelper.dll", CallingConvention = CallingConvention.Cdecl)] static extern bool SteamHelper_IsRunningOnWine();
    [DllImport("SteamHelper.dll", CallingConvention = CallingConvention.Cdecl)] static extern bool SteamHelper_ShowKeyboard(int a, int b, int c, int d);
}
}
