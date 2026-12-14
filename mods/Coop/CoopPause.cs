// Co-op: the host's menus don't stop the world (the owner's decision of Dec 14 2026; mods/Coop/NOTES.md, "Rules from the
// player"). The host's game is the world, so a pause there made every joiner wait.
//
// How the game pauses (read in the game, measured in coop-sync.sh): the in-game screen (dka) counts pause requests (its
// field aa: amh() one more, ami() one less) and after each change sets the zone running or stopped (its l(): c1a.State
// epb.b running / epb.a stopped, and the zone's sounds, ax1.ap1/ap0). A stopped zone's update (c1a.a) skips its clock,
// its jobs and everything in it; nothing else is switched off. Who asks:
//   the Escape menu (e26; Save, Load and Options are opened over it, so it holds the request for them too), the
//   character sheet and the level-up (agw), the help screen (ebm), the split-a-stack popup (dkk)   <- "menus" here
//   a conversation (zq, when its dialog pauses), the death screen (dka, 2 s after the player died), the steps of the
//   save and end-of-game workflows (e55 ... ash)                                                    <- left as they are
// (dka also has a pause flag of its own, ab, with a blinking label: nothing in the game sets it.)
// Zone changes and loading don't use the counter: they stop the game through their workflow. Untouched.
//
// What Co-op does: it notes which requests are a menu's (what the count changes by inside the menu's own open and
// close calls), and
// while MenusKeepWorldRunning says so (hosting, with a joiner in the world) a count that only menus hold leaves the zone
// running. Any other request stops it as always, and with nobody joined (or in single player) nothing is different.
// The game's "paused" answer (ps.ak4, Works' GameClock.Paused) stays the game's: with a menu open it is still true, which
// is what keeps keys and clicks out of the world then; WorldStopped is the truth about the world.
using System;
using System.Reflection;
using UnderRailWorks;

static partial class CoopGame
{
    // Hosting with a joiner in the world: the host's menus leave the world running (the host's game sets it).
    internal static Func<bool> MenusKeepWorldRunning;
    static readonly FieldInfo PauseCount = typeof(dka).GetField("aa", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo PauseFlag = typeof(dka).GetField("ab", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly MethodInfo PauseApply = typeof(dka).GetMethod("l", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
    static WeakReference pauseScreen;     // the in-game screen menuPauses belongs to (a new one per game loaded)
    static int menuPauses;
    static bool pausePatched, keptRunning;

    static void InstallPause(Func<string, HarmonyLib.HarmonyMethod> m, Action<MethodBase, string, Action> patch)
    {
        const BindingFlags own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        if (PauseCount == null || PauseFlag == null || PauseApply == null) { Log.Warn("game: the game's pause wasn't found: the host's menus pause the world for everyone"); return; }
        // The menus' own open and close calls: a pause asked for or given back inside them is a menu's.
        var menus = new[]
        {
            typeof(e26).GetMethod("n1", own), typeof(e26).GetMethod("n2", own),     // the Escape menu
            typeof(agw).GetMethod("n1", own), typeof(agw).GetMethod("n2", own),     // the character sheet, the level-up
            typeof(ebm).GetMethod("n1", own), typeof(ebm).GetMethod("n2", own),     // the help screen
            typeof(dkk).GetMethod("rd", own, null, new[] { typeof(object), typeof(b25) }, null),     // the split popup opens (a click with Shift)
            typeof(dkk).GetMethod("a", own, null, new[] { typeof(object), typeof(el5) }, null),      // ... and closes
        };
        foreach (var x in menus) if (x == null) { Log.Warn("game: one of the menus' open or close calls wasn't found: the host's menus pause the world for everyone"); return; }
        foreach (var x in menus) harmony.Patch(x, prefix: m("MenuCall"), finalizer: m("MenuCalled"));
        harmony.Patch(PauseApply, prefix: m("PauseApplying"));
        // The wait after a fight (crp's k, counted down only while the game says it isn't paused) runs on with the world.
        var fights = typeof(crp).GetMethod("aho", own, null, new[] { typeof(e6d) }, null);
        patch(fights, "the wait after a fight", () => harmony.Patch(fights, prefix: m("FightWaiting")));
        pausePatched = true;
    }

    // Around a menu's open or close call: what the count changed by inside it is the menu's. (Read off the count, not
    // by patching amh/ami: they are small enough for the runtime to inline into their callers, where a patch on them
    // never runs. Measured: the Escape menu's request came without the prefix on amh being called.)
    static void MenuCall(out int __state) { __state = int.MinValue; try { var screen = bpo.GetService<ps>() as dka; if (screen != null) __state = (int)PauseCount.GetValue(screen); } catch (Exception ex) { Log.Warn("game: pause: " + ex.Message); } }
    static Exception MenuCalled(int __state, Exception __exception)
    {
        try
        {
            var screen = bpo.GetService<ps>() as dka;
            if (screen != null && __state != int.MinValue) { MenuPauses(screen); menuPauses = Math.Max(0, menuPauses + (int)PauseCount.GetValue(screen) - __state); SettlePause(); }
        }
        catch (Exception ex) { Log.Warn("game: pause: " + ex.Message); }
        return __exception;
    }
    static int MenuPauses(dka screen)
    {
        if (pauseScreen == null || !ReferenceEquals(pauseScreen.Target, screen)) { pauseScreen = new WeakReference(screen); menuPauses = 0; }
        return menuPauses = Math.Max(0, Math.Min(menuPauses, (int)PauseCount.GetValue(screen)));     // the game sets its count back to 0 by itself
    }

    // Only menus hold the pause, and they don't count now.
    static bool OnlyMenusPause(dka screen)
    {
        var keep = MenusKeepWorldRunning;
        if (screen == null || keep == null || !keep()) return false;
        int menus = MenuPauses(screen), all = (int)PauseCount.GetValue(screen);
        return menus > 0 && all <= menus && !(bool)PauseFlag.GetValue(screen);
    }

    // dka.l(): the zone set running or stopped after the pause count changed. With only menus pausing: running.
    static bool PauseApplying(dka __instance)
    {
        try
        {
            keptRunning = OnlyMenusPause(__instance);
            if (!keptRunning) return true;
            var game = bpo.GetService<cnk>(); var zone = game == null ? null : game.aqw();
            if (zone != null && zone.State == epb.a) { zone.p(); var sounds = zone.GetAddon<ax1>(); if (sounds != null) sounds.ap1(); }
            return false;
        }
        catch (Exception ex) { Log.Warn("game: pause: " + ex.Message); keptRunning = false; return true; }
    }

    static void FightWaiting(crp __instance, e6d __0)
    {
        try
        {
            if (!keptRunning || __0 == null || __instance.ahj() <= 0) return;
            __instance.ahk(Math.Max(0, __instance.ahj() - __0.a().ElapsedGameTime.TotalMilliseconds));
        }
        catch (Exception ex) { Log.Warn("game: the wait after a fight: " + ex.Message); }
    }

    // Every update: a joiner came into the world or left it, or hosting ended, while a menu was open (the game only
    // looks at its count when it changes), so the zone is set again, by the game's own call.
    internal static void SettlePause()
    {
        if (!pausePatched) return;
        try
        {
            var screen = bpo.GetService<ps>() as dka;
            if (screen == null) { keptRunning = false; return; }
            // (Also when the zone was stopped past the prefix on dka.l: a caller it was inlined into.)
            bool keep = OnlyMenusPause(screen);
            if (keep != keptRunning || (keep && WorldStopped)) PauseApply.Invoke(screen, null);
        }
        catch (Exception ex) { Log.Warn("game: pause: " + (ex.InnerException ?? ex).Message); }
    }

    // The world itself stands still (the zone is stopped): a conversation, the death screen, a save being written.
    internal static bool WorldStopped { get { var game = bpo.GetService<cnk>(); var zone = game == null ? null : game.aqw(); return zone != null && zone.State == epb.a; } }
    // A menu of this machine's player is open over a world that runs on (hosting with a joiner in the world).
    internal static bool MenuOverRunningWorld { get { return keptRunning; } }

    // The host's menus are closed by the game's own calls (the Escape menu's as the game's save does it, the character
    // sheet's and the help screen's as their keys do): what is about to happen needs the host's screen.
    internal static bool CloseMenus()
    {
        var screen = bpo.GetService<ps>() as dka;
        if (screen == null) return false;
        bool any = false;
        foreach (var name in new[] { "g", "p", "u" })
        {
            var f = typeof(dka).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic); var menu = f == null ? null : f.GetValue(screen);
            if (menu == null) continue;
            var open = menu.GetType().GetMethod("j", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            var close = menu.GetType().GetMethod("ad", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            if (open == null || close == null || !(bool)open.Invoke(menu, null)) continue;
            close.Invoke(menu, null); any = true;
        }
        // A menu's closing gives the keyboard back to the in-game screen (the character sheet's close handler does):
        // an open conversation's window gets it again, as when it opened (measured: its number keys were dead after).
        if (any)
        {
            var tf = typeof(dka).GetField("j", BindingFlags.Instance | BindingFlags.NonPublic); var talk = tf == null ? null : tf.GetValue(screen) as zq;
            var window = talk != null && talk.j() ? talk.h() : null;
            if (window != null) window.a9();
        }
        return any;
    }

    // (tests) The pause as it stands.
    internal static string PauseText()
    {
        var screen = bpo.GetService<ps>() as dka;
        if (screen == null || !pausePatched) return "no game";
        return "the game says paused " + screen.ak4() + ", the world " + (WorldStopped ? "stopped" : "running") + ", requests " + PauseCount.GetValue(screen) + " (menus " + MenuPauses(screen) + "), clock " + GameClock.WorldTime.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
