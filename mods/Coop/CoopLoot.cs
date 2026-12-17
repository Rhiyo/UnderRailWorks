// Co-op looting, in the game's own loot window on every screen. A joined character opening a container on the host (its
// use, sent by the joiner's click): the host's game doesn't open its window (Works' Containers.Opening, cancelled) and
// sends the container's items instead (packed with the game's serializer: every detail kept). The joiner's game puts
// them in its copy of the container and opens the game's loot window on it (Container.ShowWindow), so taking, Take all
// and dragging items in work as in the real game. Each take or put there already happened on the joiner's screen; it
// goes to the host, which does it for real on its copy (the container's theft check with the joiner's character as the
// taker), then answers with the sheet's new version only (the joiner has that bag already) and the container's items
// again. Refused (gone, too far, the host's copy changed meanwhile): the joiner's character and the container come back
// as the host has them. Dropping on the ground: a joiner's drop goes to the host (DROP), which drops it where their
// character stands; bags on the host's ground reach every joiner's copy with the same id (BAG, Mirror.cs), and are then
// looted as any container. Messages, host to joiner: LOOT <id> <items> <1: open the window>; ITEMS <bag> <slots> (after
// their MOVE); BAG <id> <x> <y> <items>; BAGGONE <id>. Joiner to host: TAKE / PUT <id> <code|value|stacks> <sheet
// version>; LOOTCLOSED <id> (their loot window closed); DROP <code|value|stacks>; MOVE <from> <to> (places in their inventory window, as Works' ItemMoves names
// them).
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class Coop
{
    // --- Host ---------------------------------------------------------------------------------------------------
    void LoadLoot()
    {
        Containers.Opening.Add(this, e =>
        {
            if (listener == null || e.Character == null || e.Character.IsPlayer) return;
            var seat = seats.Values.FirstOrDefault(s => s.Character == e.Character);
            if (seat == null) return;
            e.Cancel();
            seat.LootBox = e.Container.EntityId;
            SendLoot(seat, e.Container, true);
        }, HookOrder.First);
        // Host: a container changed (the host's own loot window, a joiner's take done here): every joiner who opened it
        // gets its items again, once per update (Take all changes it item by item). Joiner: what this player did in the
        // game's loot window on the host's container.
        Containers.ItemTaken.Add(this, e => { if (listener != null) lootChanged.Add(e.Container.EntityId); else LootDone("TAKE", e.Container, e.Item, e.Character); });
        Containers.ItemPut.Add(this, e => { if (listener != null) lootChanged.Add(e.Container.EntityId); else LootDone("PUT", e.Container, e.Item, e.Character); });
        // Joiner: a move between our own bag, gear and quick slots is the host's to make (with the game's rules and our
        // AP there): it doesn't happen here; our character comes back from the host as it made it.
        ItemMoves.Moving.Add(this, e =>
        {
            if (host == null || !inWorld || e.Character == null || e.Character != World.Player) return;
            e.Cancel();
            host.Send("MOVE", e.From, e.To);
        });
        // A joined character's pick or hack: the game tells only its own player how it went (a line in the log, a
        // few words over the lock), so the host passes the outcome on and that player's game says it in the game's
        // words (LOCK <object> <kind> <outcome>). The lock itself reaches every copy with the objects' state (OBJ).
        Locks.Attempted.Add(this, e =>
        {
            if (listener == null || e.Character == null) return;
            var seat = seats.Values.FirstOrDefault(s => s.Character == e.Character && s.InWorld && s.Peer != null);
            if (seat == null) return;
            var on = World.Objects.FirstOrDefault(o => o.Lock == e.Lock);
            Log.Info(e.Character.Name + (e.Kind == LockKind.Mechanical ? " picks " : " hacks ") + (on == null ? "a lock" : on.Name) + " (skill " + (e.Skill + e.ToolBonus + e.Bonus) + ", lock " + e.Lock.Difficulty + "): " + CoopGame.LastLockOutcome + ", told to " + seat.Peer.Name);
            seat.Peer.Send("LOCK", on == null ? "" : on.EntityId, e.Kind.ToString(), CoopGame.LastLockOutcome.ToString());
        });
        // A joined character's plain use of a locked container (or a key opening it, or an electronic lock without
        // power): the game says it only to its own player ("Locked (lockpicking 90)." in the log, over the lock, with
        // its sound), so the host passes it on (LOCKED <object> <outcome> <mechanical> <over> <line>) and their game
        // says and plays it the same way.
        CoopGame.LockedUse = (c, id, outcome, over, line, mech) =>
        {
            if (listener == null) return;
            var seat = seats.Values.FirstOrDefault(s => s.Character == c && s.InWorld && s.Peer != null);
            if (seat == null) return;
            Log.Info(c.Name + " used a lock: " + outcome + " (\"" + over + "\"), told to " + seat.Peer.Name);
            seat.Peer.Send("LOCKED", id, outcome, mech ? 1 : 0, over, line ?? "");
        };
        // Objects that show their user something: a joined character watching a monitor's camera (the game shows its
        // view only to the player): their player sees it (VIEW <monitor> <1/0>).
        Monitors.ViewChanged.Add(this, e =>
        {
            if (listener == null) return;
            var seat = seats.Values.FirstOrDefault(s => s.Character == e.Character && s.InWorld && s.Peer != null);
            Log.Info(e.Character.Name + (e.Started ? " watches " : " stops watching ") + e.Monitor.Name + (seat != null ? ": shown to " + seat.Peer.Name : ""));
            if (seat != null) seat.Peer.Send("VIEW", e.Monitor.EntityId, e.Started ? 1 : 0);
        });
        // Joiner: crafting is the host's (the crafting window here is where the player picks; the host crafts from
        // their real bag with the game's rules). While the window is open its slots hold items out of the bag here: no
        // MYSHEET.
        Crafting.Attempting.Add(this, e =>
        {
            if (host == null || !inWorld || e.Recipe == null || e.Components == null) return;
            e.Cancel();
            host.Send("CRAFT", e.Recipe.Id, string.Join(";", e.Components.Select(kv => kv.Key + "=" + ItemMoves.KeyOf(kv.Value)).ToArray()));
        });
        // Joiner: a stack split (Shift-click) is the host's to make too.
        ItemMoves.Splitting.Add(this, e =>
        {
            if (host == null || !inWorld || e.Character == null || e.Character != World.Player) return;
            e.Cancel();
            host.Send("SPLIT", e.From, e.Stacks);
        });
        // Joiner: an item dragged onto the ground is the host's to drop (where our character stands there): it stays in
        // our bag until the host's answer (our character without it, and the bag on the ground).
        Items.Dropping.Add(this, e =>
        {
            if (host == null || !inWorld || e.Item == null) return;
            e.Cancel();
            host.Send("DROP", LootKey(e.Item));
        });
        // Joiner: our loot window on the host's container closed (by us, Take all, walking away): the host closes it too.
        GameEvents.Update.Add(this, e =>
        {
            if (listener != null || lootId == null) return;
            var shown = Container.Shown;
            if (shown != null && shown.EntityId == lootId) return;
            if (host != null && !host.Closed && inWorld) host.Send("LOOTCLOSED", lootId);
            lootId = null;
        });
        GameEvents.Update.Add(this, e =>
        {
            if (lootChanged.Count == 0) return;
            var ids = lootChanged.ToList(); lootChanged.Clear();
            if (listener == null) return;
            foreach (var id in ids)
            {
                var box = World.Containers.FirstOrDefault(x => x.EntityId == id);
                if (box == null) continue;
                foreach (var s in seats.Values.Where(x => x.Peer != null && x.InWorld && x.LootBox == id)) SendLoot(s, box);
            }
        });
    }
    readonly HashSet<string> lootChanged = new HashSet<string>();     // host: containers whose items changed this update

    // A joiner closed the game's loot window on a container (LOOTCLOSED): closed here as the game closes it for the
    // player, its sound and its map actions for "closed" run with their character (CoopGame.ContainerClosed). A bag of
    // dropped items has one that takes the bag away once it is empty (#25: emptied by a joiner it stayed on the ground
    // until the host opened and closed it).
    string LootClosed(Character c, string id)
    {
        var seat = seats.Values.FirstOrDefault(s => s.Character == c);
        if (seat != null && seat.LootBox == id) seat.LootBox = null;
        var box = World.Containers.FirstOrDefault(x => x.EntityId == id);
        if (box == null) return "";
        bool ok = CoopGame.ContainerClosed(c, id);
        Log.Info(c.Name + " closed " + box.Name + (ok ? "" : ": its closing not run") + (box.IsLootBag ? " (a bag on the ground, " + box.Items.Count + " items)" : ""));
        return "";
    }

    // open: the joiner's character just opened it (their loot window opens); else its items again (a window showing
    // it follows them).
    void SendLoot(Seat seat, Container box, bool open = false)
    {
        seat.Peer.Send("LOOT", box.EntityId, Convert.ToBase64String(Item.Pack(box.Items)), open ? 1 : 0);
    }

    static string LootKey(Item i) { return i.Code + "|" + i.Value + "|" + i.Stacks; }

    // A joiner's take (or put) from the game's loot window on their screen, done here for real.
    string Loot(Character c, bool take, string id, string what, string version)
    {
        var seat = seats.Values.FirstOrDefault(s => s.Character == c);
        if (seat == null) return "";
        var box = World.Containers.FirstOrDefault(x => x.EntityId == id);
        // Take all sends every item before the first answer: they all say the version the batch started from.
        int v; bool batch = int.TryParse(version, out v) && v == seat.LootFrom;
        bool stale = batch ? seat.Character != null && seat.LastSign != null && SignOf(seat.Character) != seat.LastSign : Stale(seat, version);
        string refused = null;
        if (box == null) refused = "that's gone";
        else
        {
            var at = box.Position;
            if (Math.Abs(at.X - c.Position.X) + Math.Abs(at.Y - c.Position.Y) > 3.5f) refused = "you're too far from it";
        }
        Item item = null;
        if (refused == null)
        {
            item = (take ? box.Items : c.Inventory.Items).FirstOrDefault(x => LootKey(x) == what);
            if (item == null) refused = take ? "someone took that first" : "you don't have that any more";
        }
        if (refused == null)
        {
            // As the game's loot window does for the player: the container's theft check, with this character as the taker.
            if (take) { box.TakeAs(c, item); c.Inventory.Put(item); }
            else { c.Inventory.Remove(item); box.Put(item, c); }
            Log.Info(c.Name + (take ? " took " : " put ") + item + (take ? " from " : " in ") + box.Name);
        }
        // The joiner's screen already shows this: only the new version, unless it went otherwise here or their copy
        // of the character is behind the host's (then the whole character, as the host has it).
        if (refused == null && !stale) { var sheet = SheetOf(c); if (sheet != null) { seat.LastSign = SignOf(c); SendSheet(seat, sheet, seat); seat.LootFrom = batch ? v : int.Parse(version); } }
        else PushSheet(seat);
        if (box != null) { SendLoot(seat, box); lootChanged.Add(box.EntityId); }     // and to anyone else looting it
        return refused ?? "";
    }

    // A joiner's move in their inventory window, made here as the game makes the player's (ItemMoves.MoveAs: its
    // checks, its AP cost in a fight). In a fight only on their turn (in the game the player's window can't be used
    // otherwise). Their character goes back to them either way (as it is now here).
    string Move(Character c, string from, string to)
    {
        var seat = seats.Values.FirstOrDefault(s => s.Character == c);
        if (seat == null) return "";
        string why = Combat.IsFighting(c) && Combat.Current != c ? "wait for your turn" : ItemMoves.MoveAs(c, from, to);
        Log.Info(c.Name + ": move " + from + " -> " + to + ": " + (why ?? "done") + Points(c));
        if (why != null) return "can't move that: " + why;     // nothing changed (their copy didn't move it either)
        // Done: everyone else gets the character, its player the new version and its items, set in place (no rebuild:
        // their windows stay as they are).
        var sheet = SheetOf(c);
        if (sheet == null) { PushSheet(seat); return ""; }
        seat.LastSign = SignOf(c);
        SendSheet(seat, sheet, seat);
        SendItems(seat, c);
        return "";
    }

    // A joiner's stack split, made here as the game's (ItemMoves.SplitAs); their items go back as ITEMS.
    string Split(Character c, string from, string stacks)
    {
        var seat = seats.Values.FirstOrDefault(s => s.Character == c);
        int n;
        if (seat == null || !int.TryParse(stacks, out n)) return "";
        var why = ItemMoves.SplitAs(c, from, n);
        Log.Info(c.Name + ": split " + from + " (" + n + "): " + (why ?? "done"));
        if (why != null) return "can't split that: " + why;
        var sheet = SheetOf(c);
        if (sheet == null) { PushSheet(seat); return ""; }
        seat.LastSign = SignOf(c);
        SendSheet(seat, sheet, seat);
        SendItems(seat, c);
        return "";
    }

    // A joiner's craft (CRAFT <recipe id> <slot=item;...>), made here from their bag as the crafting window makes the
    // player's (Works' Crafting.CraftAs). Done: CRAFTED (their window's slots empty: those items were used here), then
    // their items.
    string Craft(Character c, string blueprint, string comps)
    {
        var seat = seats.Values.FirstOrDefault(s => s.Character == c);
        if (seat == null) return "";
        var parts = new Dictionary<string, string>();
        foreach (var p in comps.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) { var i = p.IndexOf('='); if (i > 0) parts[p.Substring(0, i)] = p.Substring(i + 1); }
        var why = Combat.IsFighting(c) ? "not during a fight" : Crafting.CraftAs(c, blueprint, parts);
        Log.Info(c.Name + ": craft " + blueprint + ": " + (why ?? "done"));
        if (why != null) return "can't craft that: " + why;
        var sheet = SheetOf(c);
        seat.Peer.Send("CRAFTED", blueprint);
        if (sheet == null) { PushSheet(seat); return ""; }
        seat.LastSign = SignOf(c);
        SendSheet(seat, sheet, seat);
        SendItems(seat, c);
        return "";
    }

    // ITEMS <bag> <slots>: the joined character's bag (packed) and its gear and quick slots ("n:<packed item>" for each
    // filled one, as Works' ItemMoves.Places numbers them), for its player's copy to set in place.
    void SendItems(Seat seat, Character c)
    {
        var bag = new List<Item>(); var slots = new List<string>();
        foreach (var kv in ItemMoves.Places(c))
        {
            if (kv.Key.StartsWith("bag:")) { if (kv.Value != null) bag.Add(kv.Value); continue; }
            int n; var num = kv.Key.Substring(5).Split(' ')[0];
            if (kv.Value != null && int.TryParse(num, out n)) slots.Add(n + ":" + Convert.ToBase64String(Item.Pack(new[] { kv.Value })));
        }
        seat.Peer.Send("ITEMS", Convert.ToBase64String(Item.Pack(bag)), string.Join(",", slots.ToArray()));
    }

    void SetItems(string bagPacked, string slotsPacked)
    {
        var me = World.Player;
        if (me == null || me != followed) return;
        try
        {
            var bag = Item.Unpack(Convert.FromBase64String(bagPacked));
            var slots = new Dictionary<int, Item>();
            foreach (var part in slotsPacked.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var i = part.IndexOf(':'); int n;
                if (i > 0 && int.TryParse(part.Substring(0, i), out n)) slots[n] = Item.Unpack(Convert.FromBase64String(part.Substring(i + 1))).FirstOrDefault();
            }
            bool ok = false;
            Simulation.Apply(() => ok = ItemMoves.SetPlaces(me, bag, slots));
            if (ok) lastSign = SignOf(me); else Log.Warn("items: not set");
        }
        catch (Exception ex) { Log.Error("items: " + ex.Message); }
    }

    // A joiner's drop on the ground, done here where their character stands (their copy kept the item until now).
    string Drop(Character c, string what)
    {
        var seat = seats.Values.FirstOrDefault(s => s.Character == c);
        if (seat == null) return "";
        var item = c.Inventory.Items.FirstOrDefault(x => LootKey(x) == what);
        if (item == null) { PushSheet(seat); return "you don't have that any more"; }
        if (!c.Inventory.Remove(item)) return "you can't drop that";
        var bag = Containers.DropOnGround(c, item);
        if (bag == null) { c.Inventory.Put(item); return "there's no room to drop it"; }
        Log.Info(c.Name + " dropped " + item + " (" + bag.EntityId.Substring(0, 8) + ")");
        PushSheet(seat);     // their character without it
        return "";
    }

    // A take or put not even tried (the joiner is down, a conversation is going): their character and the container
    // back as the host has them.
    void LootRefused(Seat seat, string[] w)
    {
        PushSheet(seat);
        var box = w.Length > 1 ? World.Containers.FirstOrDefault(x => x.EntityId == w[1]) : null;
        if (box != null) SendLoot(seat, box);
    }

    // --- Joiner -------------------------------------------------------------------------------------------------
    string lootId;     // the host's container our loot window shows
    int lootPending;   // takes and puts the host hasn't answered yet

    bool LootMessage(string[] w)
    {
        if (w[0] == "ITEMS") { if (w.Length > 2) SetItems(w[1], w[2]); return true; }
        if (w[0] == "CRAFTED") { Simulation.Apply(Crafting.ClearSlots); return true; }
        if (w[0] == "LOCK") { if (w.Length > 3 && inWorld) LockTold(w[1], w[2], w[3]); return true; }
        if (w[0] == "LOCKED") { if (w.Length > 5 && inWorld) LockedTold(w[1], w[2], w[3] == "1", w[4], w[5]); return true; }
        if (w[0] == "VIEW")
        {
            if (w.Length > 2 && inWorld) Simulation.Apply(() => { if (w[2] == "1") { var m = World.ObjectById(w[1]); Log.Info("view: " + (m == null ? "no such monitor" : m.Name + " " + Monitors.Show(m))); } else Monitors.Close(); });
            return true;
        }
        if (w[0] != "LOOT") return false;
        if (w.Length > 2) ShowLoot(w[1], w[2], w.Length > 3 && w[3] == "1");
        return true;
    }

    void ShowLoot(string id, string items, bool open)
    {
        Simulation.Apply(() =>
        {
            var box = World.Containers.FirstOrDefault(x => x.EntityId == id);
            if (box == null) { Log.Warn("loot: the host's container " + id + " isn't in this game"); return; }
            try { box.SetItems(Item.Unpack(Convert.FromBase64String(items))); } catch (Exception ex) { Log.Error("loot: " + ex.Message); return; }
            if (open) { lootId = id; if (Container.Shown != box) box.ShowWindow(); }
        });
    }

    void LootDone(string kind, Container box, Item item, Character who)
    {
        if (host == null || lootId == null || box.EntityId != lootId || who == null || who != World.Player) return;
        // Our own change, the host's to make: not one for MYSHEET (the host answers with the version; until then the bag
        // may still be moving: the game puts an item in before taking it out of the bag).
        lootPending++;
        host.Send(kind, lootId, LootKey(item), mySheetVersion);
    }

    // Joiner: how this player's pick or hack went on the host, said as the game says it to its own player: the line in
    // the log and the words over the lock (the game's own texts for each outcome).
    // The host's word on our character's use of a locked object (LOCKED): as the game tells its own player, the line in
    // the Chat and Combat feeds and the words over the lock in dark orange ("No power" in red, no line), and the lock's
    // "locked" sound.
    void LockedTold(string id, string outcome, bool mech, string over, string line)
    {
        var at = id.Length == 0 ? null : World.ByEntityId(id);
        bool sound = outcome == "Locked" && CoopGame.LockedSound(id, mech);
        Log.Info("lock: use " + outcome + (at == null ? "" : " on " + at.Name) + (line.Length > 0 ? ": \"" + line + "\"" : "") + ", over it \"" + over + "\"" + (sound ? ", its sound" : ""));
        if (line.Length > 0)
        {
            var feed = new FeedLine { Feeds = new[] { "Chat", "Combat" } };
            feed.Rows.Add(new List<FeedRun> { new FeedRun(line, Color.DarkOrange) });
            Notify.AddFeedLine(feed);
        }
        if (over.Length > 0 && at != null) Notify.Over(at, over, outcome == "NoPower" ? Color.Red : Color.DarkOrange);
    }

    void LockTold(string id, string kind, string outcome)
    {
        bool pick = kind == "Mechanical";
        string line = null, over = null;
        switch (outcome)
        {
            case "Opened": line = "Lock disabled successfully."; over = "Lock disabled"; break;
            case "TooDifficult": line = "Insufficient skill."; over = "Insufficient skill"; break;
            case "WrongKind": line = "The lock cannot be disabled in this way because it's not " + (pick ? "a mechanical" : "an electronic") + " lock."; over = "Impossible"; break;
            case "NotPickable": line = "This lock cannot be disabled."; over = "Impossible"; break;
            case "NotLocked": line = "It's already unlocked."; break;
            case "NoPower": over = "No power"; break;
        }
        var at = id.Length == 0 ? null : World.ByEntityId(id);
        Log.Info("lock: " + (pick ? "pick" : "hack") + " " + outcome + (at == null ? "" : " on " + at.Name) + (line != null ? ": \"" + line + "\"" : "") + (over != null ? ", over it \"" + over + "\"" : ""));
        // As the game files and colours them: the line in the Chat and Combat feeds in dark orange; over the lock,
        // dark orange for "Lock disabled", light coral for a failure, red for "No power".
        if (line != null)
        {
            var feed = new FeedLine { Feeds = new[] { "Chat", "Combat" } };
            feed.Rows.Add(new List<FeedRun> { new FeedRun(line, Color.DarkOrange) });
            Notify.AddFeedLine(feed);
        }
        if (over != null && at != null) Notify.Over(at, over, outcome == "Opened" ? Color.DarkOrange : outcome == "NoPower" ? Color.Red : Color.LightCoral);
    }
}
