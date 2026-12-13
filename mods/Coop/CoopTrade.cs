// The joiner's own changes to their character, and merchants' stock on the joiner's side (the shared shop itself:
// CoopShop.cs). MYSHEET goes whenever the joiner changes their character themselves (equipping, using, dropping: its
// level, XP, bag or gear changed since the host's last sheet), checked every 3 s; the host takes it.
// Messages, host to joiner: STOCK <key> <items> (packed with the game's own serializer: every item detail kept).
// Joiner to host: MYSHEET <sheet>; LEVELUP <abilities> <skills> <feats> (totals chosen on the character screen).
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class Coop
{
    // What a change worth a new sheet looks like (the sheet's bytes change all the time: its fog of war, clocks). The
    // items whole (packed with the game's serializer: rounds loaded, condition, charges, values kept on them), not just
    // their names: a change inside an item on the host (a shot fired) once went unseen, and a joiner's sheet taken
    // after it brought the rounds back.
    static string SignOf(Character c)
    {
        if (c == null) return "";
        return c.Level + "|" + c.Xp + "|" + string.Join(",", c.Inventory.Items.Select(i => i.Name + "x" + i.Stacks).OrderBy(x => x).ToArray())
            + "|" + string.Join(",", c.Equipment.All.Select(kv => kv.Key + "=" + kv.Value.Name).OrderBy(x => x).ToArray())
            + "|" + ItemsPrint(c);
    }
    static string ItemsPrint(Character c)
    {
        var items = c.Inventory.Items.Concat(c.Equipment.All.OrderBy(kv => kv.Key.ToString()).Select(kv => kv.Value)).ToList();
        using (var sha = System.Security.Cryptography.SHA1.Create()) return Convert.ToBase64String(sha.ComputeHash(Item.Pack(items)));
    }

    // --- Host ---------------------------------------------------------------------------------------------------
    void LoadTrade()
    {
        LoadShop();
        // Joiner: points spent on the character screen are the host's to spend (its rules, its copy): the totals
        // chosen go as LEVELUP when the screen is accepted.
        Progression.LevelUpAccepted.Add(this, e =>
        {
            var me = e.Character;
            if (host == null || !inWorld || me == null || me != followed) return;
            var abilities = string.Join(";", me.AbilityNames.Select(n => n + "=" + me.BaseAbility(n)).ToArray());
            var skills = string.Join(";", me.SkillNames.Where(n => me.BaseSkill(n) > 0).Select(n => n + "=" + me.BaseSkill(n)).ToArray());
            var feats = string.Join(";", me.Feats.ToArray());
            lastSign = SignOf(me);
            host.Send("LEVELUP", abilities, skills, feats, me.Level);
        });
        GameEvents.Update.Add(this, e => { if (host != null && inWorld) Simulation.Apply(() => JoinerTick(e.Seconds)); });
    }

    // The joiner's own sheet: their character is built again from it where it stands (its health kept: the host's).
    void TakeSheet(Seat seat, string sheet)
    {
        var old = seat.Character;
        if (old == null || old.Area == null || seat.Record == null) return;
        // In place (Works' ReplaceSheet: the same body), else a new body from it.
        int before = old.Level;
        bool swapped = false;
        // In a fight, what the game charges the player: an item from the bag into a weapon or quick slot costs AP
        // (Combat.GearSwapCost each), only on their turn with the AP for it. Their copy isn't in the fight and charged
        // nothing (measured: the host paid 50 AP for a knife, the joiner 0).
        bool fighting = Combat.IsFighting(old);
        var gearBefore = fighting ? GearIds(old) : null;
        string mineBefore = fighting ? SheetOf(old) : null;
        int apBefore = fighting ? Combat.ActionPoints(old) : 0;
        try { swapped = old.ReplaceSheet(WriteSheet(seat.Record.Name, sheet)); } catch (Exception ex) { Log.Warn("sheet in place: " + ex.Message); }
        if (swapped && fighting)
        {
            int filled = SlotIds(old).Count(id => id != null && !gearBefore.Contains(id));
            int cost = filled * Combat.GearSwapCost(old);
            string why = cost == 0 ? null : Combat.Current != old ? "wait for your turn" : apBefore < cost ? "not enough AP (" + cost + " needed)" : null;
            if (why != null && mineBefore != null)
            {
                try { old.ReplaceSheet(WriteSheet(seat.Record.Name, mineBefore)); } catch (Exception ex) { Log.Warn("sheet back: " + ex.Message); }
                Log.Info(seat.Record.Name + ": gear change refused: " + why);
                seat.Peer.Send("SAID", "can't change weapons now: " + why);
                PushSheet(seat);
                return;
            }
            if (cost > 0) { Combat.SetActionPoints(old, apBefore - cost); Log.Info(seat.Record.Name + ": " + filled + " weapon/quick slot(s) from the bag: " + cost + " AP"); }
        }
        if (swapped)
        {
            seat.LastSign = SignOf(old);
            Log.Info(seat.Record.Name + ": sheet from " + seat.Peer.Name + " (in place)");
            if (old.Level > before) CoopWorks.RaiseLevelUp(old, old.Level);
            SendSheet(seat, sheet, seat);
            return;
        }
        Character c = null;
        try { c = World.SpawnFromCharacterFile(WriteSheet(seat.Record.Name, sheet), (int)Math.Round(old.Position.X), (int)Math.Round(old.Position.Y)); }
        catch (Exception ex) { Log.Error("can't build " + seat.Record.Name + ": " + ex.Message); }
        if (c == null) return;
        float health = old.Health; int levelBefore = old.Level;
        c.Name = seat.Record.Name;
        c.PlaceAt(old.Position, old.Facing);
        c.Health = Math.Min(health, c.MaxHealth);
        CharacterControl.Take(this, c);
        Party.Add(this, c);
        if (fighting) Combat.Join(c);
        seat.Character = c;
        seat.LastSign = SignOf(c);
        World.Despawn(old);
        Log.Info(seat.Record.Name + ": sheet from " + seat.Peer.Name);
        if (c.Level > levelBefore) CoopWorks.RaiseLevelUp(c, c.Level);     // levelled up on their machine: mods here hear it
        SendSheet(seat, sheet, seat);
    }

    // Item ids in the weapon and quick slots, and in any gear slot (moving between gear slots is free in a fight).
    static List<string> SlotIds(Character c)
    {
        var e = c.Equipment;
        return new[] { e[EquipSlot.PrimaryWeapon], e[EquipSlot.SecondaryWeapon] }.Concat(e.QuickSlots).Select(i => i == null ? null : i.Id).ToList();
    }
    static HashSet<string> GearIds(Character c)
    {
        var e = c.Equipment;
        return new HashSet<string>(e.All.Values.Concat(e.QuickSlots).Where(i => i != null).Select(i => i.Id));
    }

    // A joiner's level-up choices (LEVELUP <Name=total;...> <skills> <feats>), spent here a point at a time with the
    // character screen's rules (Works' RaiseAbility / RaiseSkill / TakeFeat). Anything refused: their character goes
    // back as it is here.
    string LevelUp(Character c, string abilities, string skills, string feats, int level)
    {
        var seat = seats.Values.FirstOrDefault(s => s.Character == c);
        if (seat == null) return "";
        // The level itself: the joiner's game took it when their level-up screen opened (e3q.k); here, where their
        // character isn't the player, nothing did. Taken now, once (the XP is spent with it).
        // Up to the level their screen was for (their sheet may have brought it already; more XP may allow more).
        int levelBefore = c.Level;
        while (c.Level < level && c.CanLevelUp) { c.GainLevel(); Log.Info(c.Name + ": level " + c.Level + " taken for " + seat.Peer.Name + "'s level-up"); }
        if (c.Level > levelBefore) CoopWorks.RaiseLevelUp(c, c.Level);     // mods here hear it, as for a level their sheet brought
        string why = null;
        Func<string, Func<string, int>, Func<string, bool>, string> reach = (list, now, raise) =>
        {
            foreach (var part in list.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('='); int want;
                if (kv.Length != 2 || !int.TryParse(kv[1], out want)) continue;
                while (now(kv[0]) < want) if (!raise(kv[0])) return kv[0] + " can't go to " + want;
            }
            return null;
        };
        why = reach(abilities, c.BaseAbility, c.RaiseAbility) ?? reach(skills, c.BaseSkill, c.RaiseSkill);
        if (why == null)
            foreach (var f in feats.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                if (!c.Feats.Contains(f) && !c.TakeFeat(f)) { why = "the feat " + f + " can't be taken"; break; }
        Log.Info(c.Name + ": level-up from " + seat.Peer.Name + ": " + (why ?? "done") + " (left " + c.AbilityPoints + "/" + c.SkillPoints + "/" + c.FeatPoints + ")");
        if (why != null) { PushSheet(seat); return "level-up not taken: " + why; }
        var sheet = SheetOf(c);
        if (sheet == null) { PushSheet(seat); return ""; }
        seat.LastSign = SignOf(c);
        SendSheet(seat, sheet, seat);     // they have it already: only the version
        return "";
    }

    // --- Joiner -------------------------------------------------------------------------------------------------
    string lastSign;     // my character as the host last sent it (or as I last sent it)
    int mySheetVersion;  // the version of my character's sheet my changes start from (the host's numbering)

    // --- Sheet versions (both sides) --------------------------------------------------------------------------------
    // Both machines change a joined character: the host (items given, quest items moved, deals, its game's own effects)
    // and its player (equipping, using). Each host-side copy has a version, raised with every sheet the host sends or
    // takes; a joiner's sheet (MYSHEET, DEALT) says the version it was made from. One made from an older version than
    // the host's has crossed a change on the host: it isn't taken (the host's copy is sent back), so a change can be
    // undone on the joiner's side but nothing is lost or doubled. Host to joiner: SHEET <key> <sheet> <version>,
    // SHEETVER <version> (a sheet of theirs taken).
    // Also stale: the host's copy changed since it was last sent or taken (a change on the host not sent yet: the host
    // notices its own changes every few seconds, a joiner's sheet can arrive first).
    bool Stale(Seat seat, string version)
    {
        int v;
        if (!int.TryParse(version, out v) || v != seat.SheetVersion) return true;
        return seat.Character != null && seat.LastSign != null && SignOf(seat.Character) != seat.LastSign;
    }
    // A new version of seat's character to everyone; except: the one whose sheet it is (it has it: only the version).
    void SendSheet(Seat seat, string sheet, Seat except)
    {
        seat.SheetVersion++;
        seat.LootFrom = -1;
        seat.Record.Sheet = sheet;
        foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null))
            if (s == except) s.Peer.Send("SHEETVER", seat.SheetVersion); else s.Peer.Send("SHEET", "c:" + seat.Record.Name, sheet, seat.SheetVersion);
    }
    double signTimer;
    readonly Dictionary<string, string> stocks = new Dictionary<string, string>();

    bool TradeMessage(string[] w)
    {
        switch (w[0])
        {
            case "STOCK":
                if (w.Length > 2)
                {
                    // The open shop: closed first (the offers go back where they came from, as the game's Close does),
                    // so nothing offered from the old stock outlives it; reopened by the SHOP that follows. The open
                    // shop's new stock: the merchant's side of the offer goes (it was picked from the old stock; left
                    // there, it could be bought twice). This player's own offer stays.
                    if (w[1] == shopOpen && Trade.IsOpen) Trade.ClearMerchantOffer();
                    stocks[w[1]] = w[2]; ApplyStock(w[1]);
                }
                return true;
            case "SHOP": case "TRADE": if (w.Length > 1) ShopArrived(w[1]); return true;
            case "SHEETVER":
            {
                int v; if (w.Length > 1 && int.TryParse(w[1], out v)) mySheetVersion = v;
                // Our loot window's takes and puts done on the host: our character as it is now is the host's.
                if (lootPending > 0) { lootPending = 0; var me = World.Player; if (me != null && me == followed) lastSign = SignOf(me); }
                return true;
            }
            case "SHOPEND": if (shopOpen != null && Trade.IsOpen) Trade.Close(); shopOpen = null; return true;
        }
        return false;
    }

    Character Local(string key) { Character c; if (spawned.TryGetValue(key, out c)) return c; return key.StartsWith("c:") ? null : World.ByEntityId(key); }

    void ApplyStock(string key)
    {
        string items; var m = Local(key);
        if (m == null || !stocks.TryGetValue(key, out items)) return;
        var shop = m.Merchant;
        if (shop == null) return;
        try { shop.SetStock(Item.Unpack(Convert.FromBase64String(items))); } catch (Exception ex) { Log.Error("stock: " + ex.Message); }
    }

    void JoinerTick(double dt)
    {
        if (shopOpen != null) { JoinerShopTick(); return; }
        if ((signTimer -= dt) > 0) return;
        signTimer = 3;
        var me = World.Player;
        if (me == null || followed == null || me != followed || lastSign == null || lootPending > 0) return;
        if (Windows.OpenWindows.Any(w => w.Kind == Window.Crafting)) return;     // its slots hold items out of the bag
        var sign = SignOf(me);
        if (sign == lastSign) return;
        // The host enacts everything a joiner does (MOVE, SPLIT, CRAFT, LEVELUP, orders...): the whole character isn't
        // sent back any more (MYSHEET; measured Nov 28 2026: the whole co-op suite passes without it). A change made
        // here without a request is logged: something still to move to the host. The host's next SHEET puts it back.
        Log.Info("my character changed here without the host (not sent): " + SignDiff(lastSign, sign));
        lastSign = sign;
    }

    // Which parts of two SignOf strings differ (level, XP, bag, gear, items).
    static string SignDiff(string was, string now)
    {
        var names = new[] { "level", "XP", "bag", "gear", "items" };
        var a = (was ?? "").Split('|'); var b = (now ?? "").Split('|');
        var parts = new List<string>();
        for (int i = 0; i < names.Length; i++) if ((i < a.Length ? a[i] : "") != (i < b.Length ? b[i] : "")) parts.Add(names[i] + (i < 2 && i < a.Length && i < b.Length ? " " + a[i] + " -> " + b[i] : ""));
        return parts.Count == 0 ? "?" : string.Join(", ", parts.ToArray());
    }

}
