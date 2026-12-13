// Co-op's overrides of Works' own members: Harmony patches on Works' methods (Co-op's Harmony id "mod.Coop", which Works
// removes with the mod), so other mods using those members work in co-op (the owner, Dec 11 2026: "It can override
// Works APIs too to make them function better in co-op"). Each was Works code until Dec 14 2026, moved here before it
// was ever released (Works keeps general building blocks; multiplayer plumbing is Co-op's). What each was in Works is
// named beside it:
//   RefusedBy, the Ui.Button wrap, ButtonNeedsTheRealGame   Simulation.ButtonNeedsTheRealGame, Ui.Button's tracking
//   KeybindsOf (with Coop.LoadKeys)                          Simulation.KeyNeedsTheRealGame, Keybinds.Tick / After
//   ReplayKey, PressButton                                   Keybinds.Replay, Ui.PressButton
// Works internals reached by reflection (none is an API; Install logs each one missing, and its piece is then off):
//   ModScope.Current (the mod whose code is running), Simulation.Refuses (a world change refused on a copy),
//   Keybinds.OfId (a mod's active keybinds), HookBase.RunFor (one mod's handlers of a hook), GameUpdate's constructor,
//   UiElement.Control (the game's control behind an element).
// Order against Works' own code on the same members: Works has no patch on them; each patch here wraps or follows
// Works' own body (Ui.Button: Co-op's prefix wraps the click handler before Works' body stores it; Keybind.Pressed:
// Co-op's postfix only turns the answer true for the key being replayed; Simulation.Refuses: Co-op's postfix notes
// the mod after Works decided).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks;

static class CoopWorks
{
    internal static ModLog Log;
    const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags InstAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    static readonly Assembly Works = typeof(WorksMod).Assembly;
    static readonly Type ScopeType = Works.GetType("UnderRailWorks.Internal.ModScope");
    static readonly FieldInfo ScopeCurrent = ScopeType == null ? null : ScopeType.GetField("Current", StaticAny);
    static readonly MethodInfo Refuses = typeof(Simulation).GetMethod("Refuses", StaticAny, null, new[] { typeof(string) }, null);
    static readonly MethodInfo OfId = typeof(Keybinds).GetMethod("OfId", StaticAny, null, new[] { typeof(string) }, null);
    static readonly MethodInfo RunFor = GameEvents.Update.GetType().GetMethod("RunFor", InstAny, null, new[] { typeof(string), typeof(Action<Action<GameUpdate>>) }, null);
    static readonly ConstructorInfo NewUpdate = typeof(GameUpdate).GetConstructor(InstAny, null, Type.EmptyTypes, null);
    static readonly FieldInfo ElementControl = typeof(UiElement).GetField("Control", InstAny);

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(CoopWorks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
        foreach (var missing in new object[] { ScopeCurrent, Refuses, OfId, RunFor, NewUpdate, ElementControl }.Select((x, i) => x == null ? new[] { "ModScope.Current", "Simulation.Refuses", "Keybinds.OfId", "HookBase.RunFor", "GameUpdate()", "UiElement.Control" }[i] : null).Where(x => x != null))
            Log.Warn("works: " + missing + " wasn't found: mod keys and buttons on a joiner's machine stay there");
        if (Refuses != null) harmony.Patch(Refuses, postfix: m("Refused"));
        var pressed = typeof(Keybind).GetProperty("Pressed").GetGetMethod();
        harmony.Patch(pressed, postfix: m("PressedAnswer"));
        var button = typeof(Ui).GetMethod("Button", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string), typeof(Action) }, null);
        if (button != null) harmony.Patch(button, prefix: m("ButtonMaking"), postfix: m("ButtonMade"));
        else Log.Warn("works: Ui.Button(string, Action) wasn't found: mod buttons on a joiner's machine stay there");
    }

    // The mod whose code is running now (Works' ModScope.Current), or null.
    internal static string CurrentMod { get { return ScopeCurrent == null ? null : ScopeCurrent.GetValue(null) as string; } }
    static void RunAs(string mod, Action a)
    {
        var was = CurrentMod;
        if (ScopeCurrent != null) ScopeCurrent.SetValue(null, mod);
        try { a(); }
        finally { if (ScopeCurrent != null) ScopeCurrent.SetValue(null, was); }
    }

    // --- A copy's refusals ---------------------------------------------------------------------------------------------
    // Mods whose code was refused a world change on this copy (Simulation.IsMirror) since it was last cleared: their key
    // or button needs the real game (the host's).
    internal static readonly HashSet<string> RefusedBy = new HashSet<string>();
    static void Refused(bool __result) { if (!__result) return; var mod = CurrentMod; if (mod != null) RefusedBy.Add(mod); }

    // --- Keys ------------------------------------------------------------------------------------------------------------
    // The mod's active keybinds (Works' Keybinds.OfId; empty if it wasn't found).
    internal static IList<Keybind> KeybindsOf(string mod)
    {
        if (OfId == null || mod == null) return new Keybind[0];
        return OfId.Invoke(null, new object[] { mod }) as IList<Keybind> ?? new Keybind[0];
    }
    static Keybind replaying;
    static void PressedAnswer(Keybind __instance, ref bool __result) { if (replaying != null && ReferenceEquals(replaying, __instance)) __result = true; }
    // Runs the mod's GameEvents.Update handlers once (0 s passed) with that keybind pressed (Keybind.Pressed true) and
    // who as the player (World.Player): a key a joiner pressed on their machine, done here (the real game). False when
    // the mod has no such key.
    internal static bool ReplayKey(string mod, string key, Character who)
    {
        var k = KeybindsOf(mod).FirstOrDefault(x => string.Equals(x.Id, key, StringComparison.OrdinalIgnoreCase));
        if (k == null || RunFor == null || NewUpdate == null) return false;
        replaying = k;
        try
        {
            Action<Action<GameUpdate>> call = h => h((GameUpdate)NewUpdate.Invoke(null));
            Party.As(who, () => RunFor.Invoke(GameEvents.Update, new object[] { mod, call }));
        }
        finally { replaying = null; }
        return true;
    }

    // --- Buttons ---------------------------------------------------------------------------------------------------------
    // A joiner's click on a mod's button whose handler was refused a world change: (mod, button text), for Co-op to
    // send to the host (set by Coop.LoadButtons).
    internal static Action<string, string> ButtonNeedsTheRealGame;
    sealed class ModButton { public string Mod, Text; public Action Click; public WeakReference Element; }
    static readonly List<ModButton> buttons = new List<ModButton>();
    // Ui.Button(text, onClick), before Works builds it: the click handler is wrapped (on a copy, a click whose handler
    // was refused a world change goes to the host) and noted, to be clicked for a joiner (PressButton).
    static void ButtonMaking(string text, ref Action onClick, out ModButton __state)
    {
        __state = null;
        var owner = CurrentMod; var click = onClick;
        if (owner == null || click == null) return;
        onClick = () =>
        {
            if (Simulation.IsMirror) RefusedBy.Remove(owner);
            try { click(); }
            finally { if (Simulation.IsMirror && RefusedBy.Contains(owner) && ButtonNeedsTheRealGame != null) ButtonNeedsTheRealGame(owner, text); }
        };
        __state = new ModButton { Mod = owner, Text = text, Click = click };
    }
    static void ButtonMade(UiElement __result, ModButton __state)
    {
        if (__state == null || __result == null) return;
        __state.Element = new WeakReference(__result);
        lock (buttons) { buttons.RemoveAll(b => !b.Element.IsAlive); buttons.Add(__state); }
    }
    static bool OnScreen(object element) { var c = element == null || ElementControl == null ? null : ElementControl.GetValue(element) as euz; return c != null && c.Parent != null; }
    // Clicks that mod's button with that text (one on screen now) with who as the player (World.Player): a joiner's
    // click on their machine, done here. False: none.
    internal static bool PressButton(string mod, string text, Character who)
    {
        ModButton b;
        lock (buttons) b = buttons.LastOrDefault(x => x.Mod == mod && x.Text == text && x.Element.IsAlive && OnScreen(x.Element.Target));
        if (b == null) return false;
        Party.As(who, () => RunAs(b.Mod, () => { try { b.Click(); } catch (Exception ex) { Log.Warn("works: " + b.Mod + "'s button (" + text + ") failed: " + ex); } }));
        return true;
    }
}
