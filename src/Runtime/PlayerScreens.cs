// UnderRailWorks: a player's screen, when the game has more than one player (co-op). What a mod shows one player (its
// popups: Ui.Ask, AskNumber, Confirm, Choose; Notify.Log) goes to the screen of the player it's for: the acting
// player (Party.Acting: the one whose action is running), or one named with Party.As(player, () => Ui.Confirm(...)).
// The answer comes back to this game and the mod's callback runs with that player as World.Player. With no multiplayer
// mod, or for the local player, everything is as before.
// A multiplayer mod provides the screens (PlayerScreens.Provider): Works asks it to show a popup or a message on
// another player's machine; it calls the answer back.
using System;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Which popup a RemotePopup is: Ask (text), AskNumber or Choose.
    public enum PopupKind { Ask = 0, AskNumber = 1, Choose = 2 }

    // A popup meant for another player's screen: its kind, text, buttons and limits.
    public sealed class RemotePopup
    {
        // Which popup it is: Ask, AskNumber or Choose (Ui.Confirm comes as a Choose with its two buttons).
        public PopupKind Kind { get; internal set; }
        public string Title { get; internal set; }       // Choose
        public string Text { get; internal set; }        // the question
        public string Initial { get; internal set; }     // Ask: the text; AskNumber: the number
        // AskNumber: the lowest number allowed, as the mod passed it (not put in order with Max); 0 otherwise.
        public int Min { get; internal set; }
        // AskNumber: the highest number allowed, as the mod passed it; 0 otherwise.
        public int Max { get; internal set; }
        public string[] Buttons { get; internal set; }   // Choose; Ask / AskNumber: [0] the OK button's text
        public string AlsoAllow { get; internal set; }   // Ask
    }

    // What a co-op mod provides so popups and messages meant for another player reach that player's screen.
    public interface IPlayerScreens
    {
        // A popup on who's screen: true if it's shown there (the answer comes later: Ask text, AskNumber the number as
        // text, Choose the button's index as text; cancelled: never). False: not a remote player, show it here.
        bool Popup(Character who, RemotePopup popup, Action<string> answer);
        // A line in who's message log (Notify.Log; colour white when the mod gave none). False: show it here.
        bool Message(Character who, string text, Color color);
        // who is played on another machine: Works then doesn't open a mod's window for them here.
        bool IsRemote(Character who);
    }

    // Where popups and messages for other players go: a co-op mod sets the provider (SetProvider).
    public static class PlayerScreens
    {
        // The co-op mod's screens, or null (the default: everything is shown here). Works asks it for the acting player
        // (Party.Acting); a provider that throws counts as false (shown here; a throwing Popup or Message is logged).
        public static IPlayerScreens Provider { get { return provider; } }
        // Sets Provider for mod (null: mod's goes, if it is the one set). It goes when mod is switched off or reloaded.
        // A later call by another mod replaces it (logged). Throws ArgumentNullException without a mod.
        public static void SetProvider(WorksMod mod, IPlayerScreens screens)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            if (screens == null) { if (providerBy != null && string.Equals(providerBy, mod.Id, StringComparison.OrdinalIgnoreCase)) { provider = null; providerBy = null; } return; }
            if (providerBy != null && !string.Equals(providerBy, mod.Id, StringComparison.OrdinalIgnoreCase)) Log.Write("player screens: " + mod.Id + " replaces " + providerBy + "'s");
            provider = screens; providerBy = mod.Id;
        }
        static volatile IPlayerScreens provider;
        static string providerBy;
        internal static void Forget(string mod) { if (providerBy != null && string.Equals(providerBy, mod, StringComparison.OrdinalIgnoreCase)) { provider = null; providerBy = null; } }

        // Shown elsewhere (true), or here (false).
        internal static bool Route(RemotePopup popup, Action<string> answer)
        {
            var who = Party.Acting; var p = Provider;
            if (who == null || p == null) return false;
            try { return p.Popup(who, popup, text => Party.As(who, () => answer(text))); }
            catch (Exception ex) { Log.Warn("player screens: " + ex.Message); return false; }
        }
        // The acting player is on another machine: a mod's live window for them isn't opened here.
        internal static bool ActingIsRemote { get { var who = Party.Acting; var p = Provider; try { return who != null && p != null && p.IsRemote(who); } catch { return false; } } }

        internal static bool RouteMessage(string text, Color color)
        {
            var who = Party.Acting; var p = Provider;
            if (who == null || p == null) return false;
            try { return p.Message(who, text, color); }
            catch (Exception ex) { Log.Warn("player screens: " + ex.Message); return false; }
        }
    }
}
