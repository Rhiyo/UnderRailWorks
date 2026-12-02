// Co-op: quest items always go to the host (MoveQuestItems), and players give each other items and charons (the Co-op window's Give..., host and joiners alike). Conversations
// and payments use only the host's bag (as in single player), so this is how a group pools what a deal needs: by hand,
// nothing taken from anyone without them choosing it. An item goes as its whole stack (its condition, ammo and stacks
// kept: Works' Inventory.Remove / Put); charons by any amount. Only bag items, not what's worn. It all happens on the
// host; both characters' changed sheets reach their players as any change does.
// Messages, joiner to host: GIVE <to> <item code>, GIVEMONEY <to> <amount>. Console: coop.give <to> <item code>,
// coop.give <to> charons <amount> ("to" is a character's name).
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class Coop
{
    // --- Host ---------------------------------------------------------------------------------------------------
    // A player's character by its name (the host's own, or a joined one).
    Character PlayerCharacter(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var me = World.Player;
        if (me != null && me.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return me;
        return seats.Values.Select(s => s.Character).FirstOrDefault(c => c != null && c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    // from gives to: an item (whole stack, by code) or money (> 0).
    string Give(Character from, string to, string code, int money)
    {
        var target = PlayerCharacter(to);
        if (from == null || target == null) return "no player called " + to;
        if (target == from) return "that's you";
        if (target.IsDead || target.Area == null) return to + " can't take anything now";
        string what;
        if (money > 0)
        {
            if (from.Inventory.Money < money) return "you have " + from.Inventory.Money + " charons";
            if (!from.Inventory.TakeMoney(money, false)) return "couldn't take the charons";
            target.Inventory.AddMoney(money, false);
            what = money + " charons";
        }
        else
        {
            var item = from.Inventory.Items.FirstOrDefault(i => i.Code == code);
            if (item == null) return "you don't have that in your bag (worn items can't be given)";
            what = item.Name + (item.Stacks > 1 ? " x" + item.Stacks : "");
            if (!from.Inventory.Remove(item)) return "couldn't take " + item.Name + " out of your bag";
            quietItems++; try { target.Inventory.Put(item); } finally { quietItems--; }
        }
        Log.Info(from.Name + " gave " + what + " to " + target.Name);
        var line = from.Name + " gave " + what + " to " + target.Name;
        foreach (var s in seats.Values.Where(x => x.Peer != null && (x.Character == from || x.Character == target))) s.Peer.Send("SAID", line);
        if (from.IsPlayer || target.IsPlayer) Notify.Log("Co-op: " + line, Say);
        return "";
    }

    string GiveFrom(Character c, string[] w)
    {
        if (w.Length < 3) return "give what to whom?";
        if (w[0] == "GIVEMONEY") { int n; return int.TryParse(w[2], out n) && n > 0 ? Give(c, w[1], null, n) : "how many charons?"; }
        return Give(c, w[1], w[2], 0);
    }

    // --- Both: the Give window ----------------------------------------------------------------------------------
    UiWindow giveWindow;
    void OpenGive()
    {
        if (giveWindow != null && giveWindow.IsOpen) { giveWindow.Close(); return; }
        var me = World.Player;
        if (me == null) return;
        // Who can be given to: the other players' characters (the host's list, or the party a joiner was sent).
        var names = new List<string>();
        if (listener != null) names.AddRange(seats.Values.Where(s => s.Character != null && !s.Character.IsDead).Select(s => s.Character.Name));
        else if (party != null) for (int i = 0; i + 3 < party.Length; i += 4) if (party[i] != me.Name && party[i + 3] != "1") names.Add(party[i]);
        if (names.Count == 0) { Tell("nobody to give to"); return; }
        var items = me.Inventory.Items.OrderBy(i => i.Name).ToList();
        int pad = Ui.S(10), w = Ui.S(520), h = Ui.S(420);
        giveWindow = Ui.Window(this, "give", "Give", w, h);
        if (giveWindow == null) return;
        giveWindow.Closed.Add(this, e => giveWindow = null);
        w = giveWindow.Width; h = giveWindow.Height;
        int y = giveWindow.Top + Ui.S(4);
        Ui.Add(giveWindow, Ui.Label("To:", Ui.S(40)), pad, y + Ui.S(4));
        var to = Ui.Choice(w - 2 * pad - Ui.S(46), names, 0);
        Ui.Add(giveWindow, to.View, pad + Ui.S(46), y);
        y += Math.Max(to.View.Height, Ui.LineHeight) + Ui.S(8);
        var rows = new List<string> { "Charons (" + me.Inventory.Money + ")..." };
        rows.AddRange(items.Select(i => i.Name + (i.Stacks > 1 ? "  x" + i.Stacks : "")));
        int chosen = -1;
        var go = Ui.Button("Give", () =>
        {
            var who = names[Math.Max(0, Math.Min(names.Count - 1, to.Index))];
            if (chosen == 0)
            {
                Ui.AskNumber(this, "Charons to give " + who, 1, Math.Max(1, me.Inventory.Money), Math.Min(10, Math.Max(1, me.Inventory.Money)), n => SendGive(who, null, n), "Give");
                return;
            }
            if (chosen < 1 || chosen > items.Count) { Tell("choose what to give"); return; }
            SendGive(who, items[chosen - 1].Code, 0);
            if (giveWindow != null) giveWindow.Close();
        });
        var cancel = Ui.Button("Close", () => { if (giveWindow != null) giveWindow.Close(); });
        int by = Ui.AddButtons(giveWindow, new[] { go, cancel });
        var list = Ui.List(w - 2 * pad, by - Ui.S(8) - y);
        list.Items = rows;
        list.Selected.Add(this, e => chosen = e.Selection);
        Ui.Add(giveWindow, list.View, pad, y);
    }

    void SendGive(string to, string code, int money)
    {
        if (listener != null)
        {
            var r = Give(World.Player, to, code, money);
            if (!string.IsNullOrEmpty(r)) Notify.Log("Co-op: " + r, Grey);
            return;
        }
        if (host == null || host.Closed || !playing) return;
        if (money > 0) host.Send("GIVEMONEY", to, money); else host.Send("GIVE", to, code);
    }

    // Quest items always go to the host: the game's quests, conversations and scripts look in the host's bag (as in single
    // player), so one a joiner picks up (looting, a reward, a trade) moves there at once, and a story moment can't fail
    // because it sat with another player. Checked every second on the host.
    double questTimer;
    void MoveQuestItems(double dt)
    {
        if (listener == null || (questTimer -= dt) > 0) return;
        questTimer = 1;
        var me = World.Player;
        if (me == null || me.IsDead || Simulation.IsMirror) return;
        foreach (var s in seats.Values.Concat(orphans).Where(x => x.Character != null && !x.Character.IsDead && x.Character.Area != null).ToList())
            foreach (var item in s.Character.Inventory.Items.Where(i => i.IsQuestItem).ToList())
            {
                var what = item.Name + (item.Stacks > 1 ? " x" + item.Stacks : "");
                if (!s.Character.Inventory.Remove(item)) continue;
                quietItems++; try { me.Inventory.Put(item); } finally { quietItems--; }
                Log.Info("quest item " + item.Code + " moved from " + s.Character.Name + " to " + me.Name);
                var line = s.Character.Name + "'s " + what + " went to " + me.Name + " (quest items stay with the host)";
                Notify.Log("Co-op: " + line, Say);
                if (s.Peer != null) s.Peer.Send("SAID", line);
            }
    }

    // "Item acquired" lines for every player, as the game's own (green label, the item's name; the Chat and Combat
    // feeds): each game shows the game's line for its own player's items; the host tells everyone what any player got
    // (GOT <key> <name> <item>) and each shows it with who got it ("Item acquired by Mira: ...") or, for their own
    // character, as their own line (their copy's bag is set from the host's without the game's line).
    static readonly Color Acquired = new Color(0, 255, 0), ItemName = new Color(90, 150, 255);
    readonly List<string> gotLines = new List<string>();
    void AcquiredLine(string who, string item)
    {
        var line = new FeedLine { Feeds = new[] { "Chat", "Combat" } };
        line.Rows.Add(new List<FeedRun> { new FeedRun(who == null ? "Item acquired: " : "Item acquired by " + who + ": ", Acquired), new FeedRun(item, ItemName) });
        Notify.AddFeedLine(line);
        Log.Info("feed line: " + line.Rows[0][0].Text + item);
    }
    // Co-op's own item work (a joiner's move, loot, drop, deal; a gift has its own line): not shown as acquired.
    int quietItems;
    void ItemGot(Item item)
    {
        if (listener == null || item == null || quietItems > 0) return;
        var who = World.Player;     // the one whose bag it went into (Works runs the event as that party member)
        if (who == null || Party.Acting == null) return;     // the host's own: its game's own line says it (HostLine)
        var seat = seats.Values.FirstOrDefault(s => s.Character == who);
        if (seat == null) return;
        var key = "c:" + who.Name;
        var text = item.Name + (item.Stacks > 1 ? " (" + item.Stacks + ")" : "");
        // The event runs as that member (Party.As): shown now, it would go to their screen (Works sends a member's
        // notices to their player). The host's line waits for the next update.
        if (seat != null) gotLines.Add(who.Name + "\t" + text);
        foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null)) s.Peer.Send("GOT", key, who.Name, text);
    }
    bool GotMessage(string[] w)
    {
        if (w[0] != "GOT") return false;
        if (w.Length > 3 && inWorld) AcquiredLine(w[1] == myKey ? null : w[2], w[3]);
        return true;
    }

    void LoadGive()
    {
        GameEvents.Update.Add(this, e => MoveQuestItems(e.Seconds));
        Inventory.ItemAdded.Add(this, e => ItemGot(e.Item));
        // The host's own items: the game's own line (only real gains: rewards, gifts; not gear changes or loot), told
        // to the joiners with the host's name.
        Notify.FeedLineAdded.Add(this, e =>
        {
            if (listener == null || World.Player == null) return;
            var t = e.Line.Text ?? "";
            if (!t.StartsWith("Item acquired: ")) return;
            foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null)) s.Peer.Send("GOT", "host", World.Player.Name, t.Substring("Item acquired: ".Length));
        });
        GameEvents.Update.Add(this, e => { if (gotLines.Count == 0) return; foreach (var l in gotLines) { var p = l.Split('\t'); AcquiredLine(p[0], p[1]); } gotLines.Clear(); });
        Commands.Add(this, "coop.give", "coop.give <to> <item code> | coop.give <to> charons <amount>: give a player an item from your bag, or charons", a =>
        {
            if (a.Length < 2) return "coop.give <to> <item code> | coop.give <to> charons <amount>";
            int n = 0;
            if (a[1].Equals("charons", StringComparison.OrdinalIgnoreCase) && (a.Length < 3 || !int.TryParse(a[2], out n) || n <= 0)) return "coop.give <to> charons <amount>";
            SendGive(a[0], n > 0 ? null : a[1], n);
            return "giving";
        });
    }
}
