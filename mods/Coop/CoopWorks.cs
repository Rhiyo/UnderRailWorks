// Co-op's overrides of Works' own members, so other mods using those members work in co-op (the owner, Dec 11 2026:
// "It can override Works APIs too to make them function better in co-op"). Each was Works code until Dec 14 2026, moved
// here before it was ever released (Works keeps general building blocks; multiplayer plumbing is Co-op's). What each
// was in Works is named beside it:
//   the Ui.Button wrap, ButtonNeedsTheRealGame, ClickRefused  Simulation.ButtonNeedsTheRealGame, Ui.Button's tracking
//   PressButton (keys: Coop.LoadKeys / KeyFrom)               Ui.PressButton (Simulation.KeyNeedsTheRealGame, Keybinds.Replay)
//   Popup, PopupOn / MessageOn / IsRemote, the prefixes on     PlayerScreens, IPlayerScreens, RemotePopup, PopupKind,
//   Ui.Ask / AskNumber / Choose / Window and Notify.Log        and their routing in those members
// Only Works' public API is used, nothing of Works by reflection: Mods.Current (the mod whose code is running),
// Simulation.Refused (a world change refused on a copy, and for which mod), Keybinds.All and Keybind.Press (a mod's key
// done again on the host), Ui.Click and Ui.IsShown (a mod's button clicked on the host). A joined character's
// level-up is told by Works itself (Progression.LeveledUp from Character.GainLevel / ReplaceSheet).
// The Harmony patches left (Co-op's id "mod.Coop", which Works removes with the mod) are prefixes on Works' public
// methods, each looked up by its full signature and warned about when missing ("works: ... wasn't found", which the
// co-op tests fail on). Works has no patch on them; each prefix runs before Works' body and skips it only when the
// popup, window or line is for a joiner (as Works' own routing did at the top of each); Ui.Button's prefix wraps the
// click handler before Works' body stores it. Ui.Confirm is Ui.Choose with two buttons: Choose's prefix covers it.
// Co-op switched on in mid-session: the hooks (Simulation.Refused) and Keybind.Press / Ui.Click need no patch, so they
// work at once. The patched methods are either too big to be inlined into callers compiled earlier (Ui.Button, Ask,
// AskNumber, Choose) or marked NoInlining in Works (Ui.Window, Notify.Log); what stays: a button a mod made before
// Co-op was switched on isn't known here (its click isn't wrapped), until the mod builds it again.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks;

static class CoopWorks
{
    internal static ModLog Log;

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(CoopWorks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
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

    // --- Buttons ---------------------------------------------------------------------------------------------------------
    // A joiner's click on a mod's button whose handler was refused a world change: (mod, button text), for Co-op to
    // send to the host (set by Coop.LoadButtons).
    internal static Action<string, string> ButtonNeedsTheRealGame;
    sealed class ModButton { public string Mod, Text; public WeakReference Element; }
    static readonly List<ModButton> buttons = new List<ModButton>();
    // The mod button whose click is running now (the game's thread), and whether a world change was refused in it.
    static ModButton clicking; static bool clickRefused;
    // A world change by mod was just refused on this copy (Coop's handler of Simulation.Refused): true when that
    // happened inside a click of one of that mod's buttons, which then goes to the host as a whole (not its keys).
    internal static bool ClickRefused(string mod)
    {
        if (clicking == null || clicking.Mod != mod) return false;
        clickRefused = true;
        return true;
    }
    // Ui.Button(text, onClick), before Works builds it: the click handler is wrapped (on a copy, a click whose handler
    // was refused a world change goes to the host) and the button noted, to be clicked for a joiner (PressButton).
    static void ButtonMaking(string text, ref Action onClick, out ModButton __state)
    {
        __state = null;
        var owner = Mods.Current; var click = onClick;
        if (owner == null || click == null) return;
        var b = new ModButton { Mod = owner, Text = text };
        onClick = () =>
        {
            var outer = clicking; bool outerRefused = clickRefused;
            clicking = b; clickRefused = false;
            try { click(); }
            finally
            {
                bool refused = clickRefused;
                clicking = outer; clickRefused = outerRefused;
                if (refused && Simulation.IsMirror && ButtonNeedsTheRealGame != null) ButtonNeedsTheRealGame(owner, text);
            }
        };
        __state = b;
    }
    static void ButtonMade(UiElement __result, ModButton __state)
    {
        if (__state == null || __result == null) return;
        __state.Element = new WeakReference(__result);
        lock (buttons) { buttons.RemoveAll(b => !b.Element.IsAlive); buttons.Add(__state); }
    }
    // Clicks that mod's button with that text (one on screen now: Ui.IsShown) with who as the player (World.Player): a
    // joiner's click on their machine, done here through Works' own click (Ui.Click: as the button's mod, an error in
    // it logged by Works). False: no such button on screen here.
    internal static bool PressButton(string mod, string text, Character who)
    {
        UiElement element = null;
        lock (buttons)
            for (int i = buttons.Count - 1; i >= 0 && element == null; i--)
            {
                var b = buttons[i];
                if (b.Mod != mod || b.Text != text) continue;
                var e = b.Element.Target as UiElement;
                if (e != null && Ui.IsShown(e)) element = e;
            }
        if (element == null) return false;
        bool clicked = false;
        Party.As(who, () => clicked = Ui.Click(element));
        return clicked;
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
