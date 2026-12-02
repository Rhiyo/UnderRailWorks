// Works' own patches never throw into the game: each patch method's body is guarded (an exception is caught here; a
// prefix then lets the game's own code run). Logged once per patch, so a broken one every frame doesn't flood the log.
// When the exception came from a mod's code (on its stack: ModErrors.Attribute), that mod is named and its card counts it.
using System;
using System.Collections.Generic;

namespace UnderRailWorks.Internal
{
static class PatchGuard
{
    static readonly HashSet<string> logged = new HashSet<string>();
    internal static int Count;
    internal static void Failed(string patch, Exception ex)
    {
        Count++;
        var from = ModErrors.Attribute(ex, "inside Works' patch " + patch);     // a mod's code it called (a hook's own catch didn't take it)
        lock (logged) if (!logged.Add(patch)) return;
        Log.Error("UnderRailWorks: patch " + patch + " failed" + from + " (the game carries on as if it weren't there; logged once): " + ex);
    }
}

// Every per-frame entry point from the game (the update tick's steps, the world-drawing points)
// fails through here: the game carries on, the failure is put down to a mod when a mod's code is on its stack
// (ModErrors.Attribute), and the log isn't flooded: the first 3 failures of a step in full, then one line a minute
// with how many more there were.
static class Guard
{
    sealed class Count { public int Times, Unlogged; public DateTime Last; }
    static readonly Dictionary<string, Count> counts = new Dictionary<string, Count>();
    internal static void Failed(string step, Exception ex)
    {
        try
        {
            Count c;
            lock (counts) { if (!counts.TryGetValue(step, out c)) counts[step] = c = new Count(); c.Times++; }
            var from = ModErrors.Attribute(ex, "in Works' " + step);
            if (c.Times <= 3) { Log.Warn(step + ": failed" + from + (c.Times == 3 ? " (3rd time: from now on counted, a line a minute)" : "") + ": " + ex); c.Last = DateTime.UtcNow; return; }
            c.Unlogged++;
            if ((DateTime.UtcNow - c.Last).TotalSeconds < 60) return;
            Log.Warn(step + ": failed " + c.Unlogged + " more time(s) (" + c.Times + " in all; last: " + ex.GetType().Name + ": " + ex.Message + ")" + from);
            c.Unlogged = 0; c.Last = DateTime.UtcNow;
        }
        catch { }
    }
}
}
