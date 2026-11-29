// Example: patching the game's code by stable name (GameCode) instead of its scrambled names. T08069 is the game's
// main class (scrambled "tb" in 1.3.1.2: works.gamecode of tb), Draw its frame; after a game update the same stable
// names find the moved code once Works ships that build's map. Prefer Works' API where it has what you need.
using System;
using HarmonyLib;
using UnderRailWorks;

public static class StableNames
{
    static int frames;
    static Action<string> say;
    public static void OnLoad(Harmony harmony, Action<string> log)
    {
        say = log;
        var draw = GameCode.Method("T08069", "Draw");
        if (draw == null) { log("no T08069.Draw in this game's map: nothing patched"); return; }
        harmony.Patch(draw, postfix: new HarmonyMethod(typeof(StableNames).GetMethod("AfterDraw", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
        log("patched " + GameCode.NameOf(draw) + " (" + draw.DeclaringType.FullName + "." + draw.Name + " in this build)");
    }
    static void AfterDraw() { if (++frames == 300) say("300 frames drawn (postfix on T08069.Draw)"); }
}
