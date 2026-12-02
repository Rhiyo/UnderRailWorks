// Test mod (smoke.sh): a plain Harmony mod with the least mod.json (its "id" and "works") and the OnLoad(Harmony,
// Action<string> log) form, as a mod written for a Harmony loader would be: two patches on the game's scrambled names (the version text, the game's
// Draw). It checks that such a mod still loads, that the player's load order puts it where asked, and that Works notes
// its Harmony use. Not an example: mods use Works' API (docs/ModdingGuide.md).
using System;
using System.Diagnostics;
using HarmonyLib;

public static class HarmonyOnly
{
    static Action<string> log;
    static int frames;
    static readonly Stopwatch clock = Stopwatch.StartNew();
    static int reported;

    public static void OnLoad(Harmony harmony, Action<string> logger)
    {
        log = logger;
        // qv.b(string): the game's localized text lookup. The main menu shows qv.b("ui/MainMenu_Version") + ": 1.3.1.2".
        harmony.Patch(AccessTools.Method("qv:b", new[] { typeof(string) }), postfix: new HarmonyMethod(typeof(HarmonyOnly), "Text"));
        // tb.Draw(GameTime): the game's Draw. GameTime is an XNA type; the postfix takes no parameters, so it needn't name it.
        harmony.Patch(AccessTools.Method("tb:Draw"), postfix: new HarmonyMethod(typeof(HarmonyOnly), "Drawn"));
        log("hello from HarmonyOnly");
    }

    static void Text(string __0, ref string __result)
    {
        if (__0 == "ui/MainMenu_Version") __result = "UnderRailWorks | " + __result;
    }

    static void Drawn()
    {
        frames++;
        int second = (int)clock.Elapsed.TotalSeconds;
        if (second >= 5 && second % 5 == 0 && second != reported)
        {
            reported = second;
            log(frames + " frames drawn in " + second + " s");
        }
    }
}
