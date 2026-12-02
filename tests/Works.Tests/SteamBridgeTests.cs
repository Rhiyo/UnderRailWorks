// SteamBridge (src/Runtime/SteamBridge.cs) in a game folder without SteamHelper.dll (the GOG version): the game's
// Steam calls are answered false / 0 without starting the helper, logged once; GOG Galaxy's calls still go to the
// helper. SteamBridge's Log and WorksHome are stand-ins here (SteamBridgeTestStubs below): the helper "exe" they name
// doesn't exist, so a call that does try the helper logs "failed" instead of starting a process.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnderRailWorks.Internal;
using Xunit;

public class SteamBridgeTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "works-steambridge-" + Guid.NewGuid().ToString("N"));

    public SteamBridgeTests() { Directory.CreateDirectory(dir); }
    public void Dispose() { try { Directory.Delete(dir, true); } catch { } }

    static void Forget() { typeof(SteamBridge).GetField("steamHelperThere", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, null); }

    // One test: SteamBridge's state is static (ShutdownSteam ends it for good, so it comes last).
    [Fact]
    public void NoSteamHelperMeansNoSteamCallsButGalaxyStill()
    {
        WorksHome.Folder = dir;     // no UnderrailSteamHost.exe there: a call that tries the helper logs "... failed"
        SteamBridge.GameFolder = dir;
        Forget();
        Log.Lines.Clear();

        Assert.False(SteamBridge.InitSteam());
        Assert.False(SteamBridge.SetAchievement("ACH"));
        Assert.False(SteamBridge.ClearAchievement("ACH"));
        Assert.Equal(0, SteamBridge.IncrementStat("STAT"));
        Assert.False(SteamBridge.ResetAllStats(true));
        Assert.False(SteamBridge.IsOnSteamDeck());
        Assert.False(SteamBridge.IsRunningOnWine());
        Assert.False(SteamBridge.ShowKeyboard(0, 0, 1, 1));
        Assert.Single(Log.Lines, l => l.Contains("no SteamHelper.dll"));
        Assert.DoesNotContain(Log.Lines, l => l.Contains("failed") || l.Contains("started process"));     // the helper wasn't asked

        // GOG Galaxy (GalaxyBridge) still goes to the helper.
        Assert.Null(SteamBridge.Call("GalaxyInit id secret", "GalaxyInit"));
        Assert.Contains(Log.Lines, l => l.StartsWith("helper: GalaxyInit failed"));

        // With SteamHelper.dll in the game folder (the Steam version) the Steam calls go to the helper.
        File.WriteAllText(Path.Combine(dir, "SteamHelper.dll"), "");
        Forget();
        Log.Lines.Clear();
        Assert.False(SteamBridge.InitSteam());
        Assert.Contains(Log.Lines, l => l.StartsWith("helper: InitSteam failed"));
        Assert.DoesNotContain(Log.Lines, l => l.Contains("no SteamHelper.dll"));

        // Without it again: ShutdownSteam doesn't ask the helper either.
        File.Delete(Path.Combine(dir, "SteamHelper.dll"));
        Forget();
        Log.Lines.Clear();
        SteamBridge.ShutdownSteam();
        Assert.DoesNotContain(Log.Lines, l => l.Contains("ShutdownSteam"));
    }
}

// Stand-ins for the parts of Works SteamBridge.cs uses (WorksLog.cs and WorksHome.cs touch the game's settings).
namespace UnderRailWorks.Internal
{
    static class Log
    {
        internal static readonly List<string> Lines = new List<string>();
        internal static void Write(string line) { lock (Lines) Lines.Add(line); }
        internal static void Debug(string line) { lock (Lines) Lines.Add(line); }
        internal static void Warn(string line) { lock (Lines) Lines.Add(line); }
        internal static void Error(string line) { lock (Lines) Lines.Add(line); }
    }
    static class WorksHome
    {
        internal static string Folder = Path.GetTempPath();
        internal static string File(string name) { return Path.Combine(Folder, name); }
    }
}
