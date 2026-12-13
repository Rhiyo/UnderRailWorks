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
    // whose handler tried to change the world (refused there: a copy) is sent to the host, where the mod's handler runs
    // again as that player and its changes happen in the real game (CoopWorks.ReplayKey). The keys pressed are noted
    // before every mod's GameEvents.Update handlers (HookOrder.First) and the refusals read after them (Last).
    readonly List<Keybind> keysPressed = new List<Keybind>();
    void LoadKeys()
    {
        GameEvents.Update.Add(this, e =>
        {
            keysPressed.Clear();
            if (!Simulation.IsMirror || Input.Typing) return;
            foreach (var mod in Mods.Running()) foreach (var k in CoopWorks.KeybindsOf(mod.Substring(0, Math.Max(0, mod.LastIndexOf('@')))))
                if (k.Key != Microsoft.Xna.Framework.Input.Keys.None && Input.Pressed(k.Key)) keysPressed.Add(k);
            if (keysPressed.Count > 0) CoopWorks.RefusedBy.Clear();
        }, HookOrder.First);
        GameEvents.Update.Add(this, e =>
        {
            if (keysPressed.Count == 0) return;
            foreach (var k in keysPressed.ToList())
                if (CoopWorks.RefusedBy.Contains(k.Mod) && host != null && !host.Closed && inWorld && k.Mod != Id) host.Send("KEY", k.Mod, k.Id);
            keysPressed.Clear();
        }, HookOrder.Last);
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
        else seat.Peer.Send("SAID", "that button (" + w[2] + ") can't be pressed from your machine");
    }

    void KeyFrom(Seat seat, string[] w)
    {
        if (w.Length < 3 || seat.Character == null) return;
        if (CoopWorks.ReplayKey(w[1], w[2], seat.Character)) Log.Info(seat.Peer.Name + " pressed " + w[1] + "/" + w[2]);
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
