// Co-op's overrides of Works' own members: Harmony patches on Works' methods (Co-op's Harmony id "mod.Coop", which Works
// removes with the mod), so other mods using those members work in co-op (the owner, Dec 11 2026: "It can override
// Works APIs too to make them function better in co-op"). Each was Works code until Dec 14 2026, moved here before it
// was ever released (Works keeps general building blocks; multiplayer plumbing is Co-op's). What each was in Works is
// named beside it:
//   RefusedBy, the Ui.Button wrap, ButtonNeedsTheRealGame   Simulation.ButtonNeedsTheRealGame, Ui.Button's tracking
//   KeybindsOf (with Coop.LoadKeys)                          Simulation.KeyNeedsTheRealGame, Keybinds.Tick / After
//   ReplayKey, PressButton                                   Keybinds.Replay, Ui.PressButton
//   Popup, PopupOn / MessageOn / IsRemote, the prefixes on    PlayerScreens, IPlayerScreens, RemotePopup, PopupKind,
//   Ui.Ask / AskNumber / Choose / Window and Notify.Log       and their routing in those members
//   RaiseLevelUp                                             Party.RaiseLevelUp
// Works internals reached by reflection (none is an API; Install logs each one missing, and its piece is then off):
//   ModScope.Current (the mod whose code is running), Simulation.Refuses (a world change refused on a copy),
//   Keybinds.OfId (a mod's active keybinds), HookBase.RunFor (one mod's handlers of a hook), GameUpdate's constructor,
//   UiElement.Control (the game's control behind an element), Hook.Run(call) (Works running its own hook) and
//   LevelUp's constructor and setters.
// Order against Works' own code on the same members: Works has no patch on them; each patch here wraps or follows
// Works' own body (Ui.Button: Co-op's prefix wraps the click handler before Works' body stores it; Keybind.Pressed:
// Co-op's postfix only turns the answer true for the key being replayed; Simulation.Refuses: Co-op's postfix notes
// the mod after Works decided; the popups, Ui.Window and Notify.Log: Co-op's prefix runs before Works' body and skips
// it only when the popup, window or line is for a joiner, as Works' own routing did at the top of each).
// Ui.Confirm is Ui.Choose with two buttons: Choose's prefix covers it.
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
    static readonly MethodInfo LeveledUpRun = Progression.LeveledUp.GetType().GetMethod("Run", InstAny, null, new[] { typeof(Action<Action<LevelUp>>) }, null);
    static readonly ConstructorInfo NewLevelUp = typeof(LevelUp).GetConstructor(InstAny, null, Type.EmptyTypes, null);

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(CoopWorks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
        foreach (var missing in new object[] { ScopeCurrent, Refuses, OfId, RunFor, NewUpdate, ElementControl }.Select((x, i) => x == null ? new[] { "ModScope.Current", "Simulation.Refuses", "Keybinds.OfId", "HookBase.RunFor", "GameUpdate()", "UiElement.Control" }[i] : null).Where(x => x != null))
            Log.Warn("works: " + missing + " wasn't found: mod keys and buttons on a joiner's machine stay there");
        if (LeveledUpRun == null || NewLevelUp == null) Log.Warn("works: Progression.LeveledUp's Run or LevelUp() wasn't found: other mods don't hear a joiner's level-up");
        if (Refuses != null) harmony.Patch(Refuses, postfix: m("Refused"));
        var pressed = typeof(Keybind).GetProperty("Pressed").GetGetMethod();
        harmony.Patch(pressed, postfix: m("PressedAnswer"));
        var button = typeof(Ui).GetMethod("Button", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string), typeof(Action) }, null);
        if (button != null) harmony.Patch(button, prefix: m("ButtonMaking"), postfix: m("ButtonMade"));
        else Log.Warn("works: Ui.Button(string, Action) wasn't found: mod buttons on a joiner's machine stay there");
        Action<MethodInfo, string, string> patch = (method, what, prefix) => { if (method != null) harmony.Patch(method, prefix: m(prefix)); else Log.Warn("works: " + what + " wasn't found: it opens on the host's screen for a joiner too"); };
        patch(typeof(Ui).GetMethod("Ask", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(WorksMod), typeof(string), typeof(string), typeof(Action<string>), typeof(string), typeof(string) }, null), "Ui.Ask", "Asking");
        patch(typeof(Ui).GetMethod("AskNumber", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(WorksMod), typeof(string), typeof(int), typeof(int), typeof(int), typeof(Action<int>), typeof(string) }, null), "Ui.AskNumber", "AskingNumber");
        patch(typeof(Ui).GetMethod("Choose", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(WorksMod), typeof(string), typeof(string), typeof(Action<int>), typeof(string[]) }, null), "Ui.Choose", "Choosing");
        patch(typeof(Ui).GetMethod("Window", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(WorksMod), typeof(string), typeof(string), typeof(int), typeof(int) }, null), "Ui.Window", "WindowOpening");
        patch(typeof(Notify).GetMethod("Log", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string), typeof(Microsoft.Xna.Framework.Color?) }, null), "Notify.Log", "Logging");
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

    // --- A joiner's level-up -------------------------------------------------------------------------------------------
    // Raises Works' Progression.LeveledUp here for who reaching level (with who as World.Player meanwhile): a joined
    // player levelled up on their machine, so other mods here hear it as for the player. It changes nothing itself: the
    // level is already in who's sheet.
    internal static void RaiseLevelUp(Character who, int level)
    {
        if (!Progression.LeveledUp.Any || LeveledUpRun == null || NewLevelUp == null) return;
        var e = (LevelUp)NewLevelUp.Invoke(null);
        typeof(LevelUp).GetProperty("Character").GetSetMethod(true).Invoke(e, new object[] { who });
        typeof(LevelUp).GetProperty("Level").GetSetMethod(true).Invoke(e, new object[] { level });
        Action<Action<LevelUp>> call = h => h(e);
        Party.As(who, () => LeveledUpRun.Invoke(Progression.LeveledUp, new object[] { call }));
    }

    // --- Popups, windows and messages for a joiner ----------------------------------------------------------------------
    // What a mod shows one player (Ui.Ask, AskNumber, Confirm, Choose; Notify.Log) while a joined player acts
    // (Party.Acting: the one whose action is running, or one named with Party.As(player, () => Ui.Confirm(...))) goes to
    // that player's screen; the answer comes back here and the mod's callback runs with that player as World.Player. A
    // mod's window (Ui.Window) for them isn't opened here (null). With Co-op not hosting, or for the host's own
    // character, Works' own code runs as it is. Set by Coop.LoadScreens (null: off).
    internal sealed class Popup
    {
        public string Kind;        // "Ask" (text), "AskNumber" or "Choose" (Ui.Confirm comes as a Choose with two buttons)
        public string Title;       // Choose
        public string Text;        // the question
        public string Initial;     // Ask: the text; AskNumber: the number
        public int Min, Max;       // AskNumber, as the mod passed them (Max >= Min)
        public string[] Buttons;   // Choose; Ask / AskNumber: [0] the OK button's text
        public string AlsoAllow;   // Ask
    }
    // A popup on who's screen: true if it's shown there (the answer comes later: Ask the text, AskNumber the number as
    // text, Choose the button's index as text; cancelled: never). False: not a joiner's, show it here.
    internal static Func<Character, Popup, Action<string>, bool> PopupOn;
    // A line in who's message log: true if sent there.
    internal static Func<Character, string, bool> MessageOn;
    // who is played on another machine.
    internal static Func<Character, bool> IsRemote;

    static bool Route(Popup p, Action<string> answer)
    {
        var who = Party.Acting; var on = PopupOn;
        if (who == null || on == null) return false;
        try { return on(who, p, text => Party.As(who, () => answer(text))); }
        catch (Exception ex) { Log.Warn("works: a popup for " + who.Name + ": " + ex.Message); return false; }
    }
    static bool Asking(string question, string initial, Action<string> onAnswer, string okText, string alsoAllow, ref bool __result)
    {
        if (!Route(new Popup { Kind = "Ask", Text = question, Initial = initial, Buttons = new[] { okText }, AlsoAllow = alsoAllow }, t => { if (onAnswer != null && !string.IsNullOrEmpty(t)) onAnswer(t); })) return true;
        __result = true; return false;
    }
    static bool AskingNumber(string question, ref int min, ref int max, int initial, Action<int> onAnswer, string okText, ref bool __result)
    {
        if (max < min) { var t = min; min = max; max = t; }     // as Works' own body does: here and on the joiner's screen alike
        if (!Route(new Popup { Kind = "AskNumber", Text = question, Min = min, Max = max, Initial = initial.ToString(), Buttons = new[] { okText } }, t => { int n; if (onAnswer != null && int.TryParse(t, out n)) onAnswer(n); })) return true;
        __result = true; return false;
    }
    static bool Choosing(string title, string text, Action<int> onChoice, string[] buttons, ref bool __result)
    {
        if (!Route(new Popup { Kind = "Choose", Title = title, Text = text, Buttons = buttons }, t => { int n; if (onChoice != null && int.TryParse(t, out n)) onChoice(n); })) return true;
        __result = true; return false;
    }
    static bool WindowOpening(WorksMod mod, string title, ref UiWindow __result)
    {
        var who = Party.Acting; var remote = IsRemote;
        bool away; try { away = mod != null && who != null && remote != null && remote(who); } catch { away = false; }
        if (!away) return true;
        Log.Info("works: " + mod.Id + ": a window (" + title + ") for " + who.Name + ", a player on another machine: not opened here");
        __result = null; return false;
    }
    static bool Logging(string text)
    {
        var who = Party.Acting; var on = MessageOn;
        if (who == null || on == null) return true;
        try { return !on(who, text); }
        catch (Exception ex) { Log.Warn("works: a message for " + who.Name + ": " + ex.Message); return true; }
    }
}
