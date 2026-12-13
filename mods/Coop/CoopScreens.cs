// Other mods' popups, messages, keys and buttons for joiners (Co-op's overrides of Works' members: CoopWorks.cs): a
// mod's popup or message meant for a joined player (the acting player, or named with Party.As) is shown on that
// player's machine, and their answer comes back to run the mod's callback on the host; a joiner's mod key or button
// that needs the real game is done again on the host.
// Messages, host to joiner: POPUP <id> <kind> <title> <text> <initial> <min> <max> <alsoAllow> <buttons...>,
// SAID <text>. Joiner to host: POPUPANS <id> <answer>.
using System;
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks;

public sealed partial class Coop
{
    readonly Dictionary<int, Action<string>> popupAnswers = new Dictionary<int, Action<string>>();
    int nextPopup;

    // --- Host ---------------------------------------------------------------------------------------------------
    bool Popup(Character who, CoopWorks.Popup p, Action<string> answer)
    {
        var seat = listener == null ? null : seats.Values.FirstOrDefault(s => s.Character == who && s.Peer != null && !s.Peer.Closed);
        if (seat == null) return false;
        int id = ++nextPopup;
        popupAnswers[id] = answer;
        seat.Peer.Send(new object[] { "POPUP", id, p.Kind, p.Title ?? "", p.Text ?? "", p.Initial ?? "", p.Min, p.Max, p.AlsoAllow ?? "" }.Concat((p.Buttons ?? new string[0]).Cast<object>()).ToArray());
        return true;
    }

    bool Message(Character who, string text)
    {
        var seat = listener == null ? null : seats.Values.FirstOrDefault(s => s.Character == who && s.Peer != null && !s.Peer.Closed);
        if (seat == null) return false;
        seat.Peer.Send("SAID", text);
        return true;
    }

    bool IsRemote(Character who) { return listener != null && seats.Values.Any(s => s.Character == who); }

    // A joiner's mod keys: the key works on their machine (a window it opens shows there, from the mirrored world); one
    // whose mod tried to change the world in the update the key went down (refused there: a copy; Works'
    // Simulation.Refused names the mod) is sent to the host, where the mod's handlers run again with the key pressed,
    // as that player, and its changes happen in the real game (Keybind.Press in KeyFrom). The refusal itself is the
    // moment: it doesn't matter where Co-op's handlers stand among the mods' (HookOrder), and nothing is looked at per
    // frame while nothing is refused. A key goes once per press (keysSent, emptied of keys no longer pressed).
    readonly Dictionary<string, Keybind[]> keysOf = new Dictionary<string, Keybind[]>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<Keybind> keysSent = new HashSet<Keybind>();
    // A mod's keys (Works' Keybinds.All, kept per mod; asked again after any mod is reloaded or switched on and in
    // every new zone, for keys a mod adds late).
    Keybind[] KeysOf(string mod)
    {
        Keybind[] keys;
        if (!keysOf.TryGetValue(mod, out keys)) keysOf[mod] = keys = Keybinds.All.Where(k => string.Equals(k.Mod, mod, StringComparison.OrdinalIgnoreCase)).ToArray();
        return keys;
    }
    void LoadKeys()
    {
        Simulation.Refused.Add(this, e =>
        {
            var mod = e.Mod;
            if (mod == null || mod == Id) return;
            if (CoopWorks.ClickRefused(mod)) return;     // inside that mod's button: the click goes to the host instead
            if (host == null || host.Closed || !inWorld) return;
            foreach (var k in KeysOf(mod)) if (k.Pressed && keysSent.Add(k)) host.Send("KEY", k.Mod, k.Id);
        });
        GameEvents.Update.Add(this, e => { if (keysSent.Count > 0) keysSent.RemoveWhere(k => !k.Pressed); });
        Mods.Reloaded.Add(this, e => keysOf.Clear());
        GameEvents.ZoneLoaded.Add(this, e => keysOf.Clear());
    }

    // A joiner's click on a mod's button whose handler was refused a world change (CoopWorks' wrap of Ui.Button): the
    // host clicks it as that player.
    void LoadButtons()
    {
        CoopWorks.ButtonNeedsTheRealGame = (mod, text) => { if (host != null && !host.Closed && inWorld && mod != Id) host.Send("BUTTON", mod, text); };
    }

    void ButtonFrom(Seat seat, string[] w)
    {
        if (w.Length < 3 || seat.Character == null) return;
        if (CoopWorks.PressButton(w[1], w[2], seat.Character)) Log.Info(seat.Peer.Name + " clicked " + w[1] + "/" + w[2]);
        else { Log.Info(seat.Peer.Name + "'s click on " + w[1] + "/" + w[2] + ": no such button on screen here, nothing ran"); seat.Peer.Send("SAID", "that button (" + w[2] + ") can't be pressed from your machine"); }
    }

    // KEY <mod> <key id>: the joiner's mod key, done here as their character (Works' Keybind.Press: the mod's
    // GameEvents.Update handlers run once with that keybind pressed). Logged as pressed only when a handler read the
    // key; otherwise what was missing.
    void KeyFrom(Seat seat, string[] w)
    {
        if (w.Length < 3 || seat.Character == null) return;
        var k = Keybinds.All.FirstOrDefault(x => string.Equals(x.Mod, w[1], StringComparison.OrdinalIgnoreCase) && string.Equals(x.Id, w[2], StringComparison.OrdinalIgnoreCase));
        if (k == null) { Log.Info(seat.Peer.Name + "'s key " + w[1] + "/" + w[2] + ": no such key here, nothing ran"); return; }
        bool ran = false;
        Party.As(seat.Character, () => ran = k.Press());
        Log.Info(ran ? seat.Peer.Name + " pressed " + w[1] + "/" + w[2] : seat.Peer.Name + "'s key " + w[1] + "/" + w[2] + ": no handler of the mod read it, nothing ran");
    }

    void PopupAnswered(string[] w)
    {
        int id; Action<string> a;
        if (w.Length < 3 || !int.TryParse(w[1], out id) || !popupAnswers.TryGetValue(id, out a)) return;
        popupAnswers.Remove(id);
        try { a(w[2]); } catch (Exception ex) { Log.Error("popup answer: " + ex.Message); }
    }

    // --- Joiner -------------------------------------------------------------------------------------------------
    void ShowPopup(string[] w)
    {
        if (w.Length < 9) return;
        var id = w[1]; var kind = w[2]; var title = w[3]; var text = w[4]; var initial = w[5];
        int min, max; int.TryParse(w[6], out min); int.TryParse(w[7], out max);
        var also = w[8]; var buttons = w.Skip(9).ToArray();
        Action<string> reply = a => { if (host != null && !host.Closed) host.Send("POPUPANS", id, a); };
        switch (kind)
        {
            case "Ask": Ui.Ask(this, text, initial, t => reply(t), buttons.Length > 0 ? buttons[0] : "OK", also.Length > 0 ? also : null); break;
            case "AskNumber": { int n; int.TryParse(initial, out n); Ui.AskNumber(this, text, min, max, n, v => reply(v.ToString()), buttons.Length > 0 ? buttons[0] : "OK"); break; }
            case "Choose": Ui.Choose(this, title, text, i => reply(i.ToString()), buttons); break;
        }
    }

    void LoadScreens()
    {
        CoopWorks.PopupOn = Popup; CoopWorks.MessageOn = Message; CoopWorks.IsRemote = IsRemote;
        LoadKeys(); LoadButtons();
    }
}
