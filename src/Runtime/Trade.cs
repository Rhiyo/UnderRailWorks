// UnderRailWorks: items as bytes (to send them elsewhere, keep them aside), merchants' stock, opening a trade.
//   var bytes = Item.Pack(c.Merchant.Stock);  ...  c.Merchant.SetStock(Item.Unpack(bytes));
//   Trade.Open(c);                              // the game's barter screen with the player
// Items are written with the game's own serializer and binder (eoq, dds: as its saves and .char exports), so every
// detail (condition, components, ammo, stacks) survives, and nothing in them is a Works type.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    public sealed partial class Item
    {
        // The items written as bytes with the game's own serializer (every detail kept; see the file's header), to send
        // or keep aside; the items themselves stay where they are. Null: no items (an empty list is written).
        public static byte[] Pack(IEnumerable<Item> items)
        {
            var list = (items ?? Enumerable.Empty<Item>()).Select(i => i.Game).ToList();
            var path = Path.GetTempFileName();
            try { eoq.SerializeToBinaryFileCompressed(path, list, dds.a(), eh9.c, embedDataModelVersion: true); return File.ReadAllBytes(path); }
            finally { try { File.Delete(path); } catch { } }
        }
        // New items read back from Pack's bytes (copies, in no bag or container yet: put them somewhere, e.g.
        // Inventory.Put). Bytes the game can't read throw.
        public static IList<Item> Unpack(byte[] bytes)
        {
            var path = Path.GetTempFileName();
            try { File.WriteAllBytes(path, bytes); var list = eoq.DeserializeFromBinaryFileCompressed<List<coh>>(path, dds.a(), tryToRetrieveDataModelVersion: true); return list == null ? new List<Item>() : list.Select(i => new Item(i)).ToList(); }
            finally { try { File.Delete(path); } catch { } }
        }
    }

    // A character's shop (Character.Merchant; null when it doesn't trade): the game store it runs, its stock (what the
    // barter screen lists on its side) and its markup. Made by Character.Merchant and Character.MakeMerchant; each
    // member reads the character's merchant aspect when called, so one kept after the character stopped trading
    // answers as for no merchant (null, empty, 1, false).
    public sealed class Merchant
    {
        internal Merchant(Character character) { Character = character; }
        // The character that runs this shop.
        public Character Character { get; private set; }
        dvp Aspect { get { var c = Character.Entity as c5x; return c == null ? null : c.GetAspect<dvp>(); } }
        dbi StockBag { get { var m = Aspect; return m == null ? null : m.ap7(); } }

        // The game store it runs ("bigbret": data/rules/stores/<name>.store); null if it no longer trades.
        public string StoreName { get { var m = Aspect; return m == null ? null : m.g(); } }
        // Its stock (what the barter screen lists on its side), a new list each time; empty if it no longer trades.
        public IList<Item> Stock { get { var bag = StockBag; return bag == null ? new List<Item>() : bag.z2().Select(i => new Item(i)).ToList(); } }
        // What it charges the player per item value, as a factor (the game's markup for the player, after
        // Prices.ModifyBuying); 1 if it no longer trades or there is no player.
        public float Markup { get { var m = Aspect; var p = World.Player; var pd = p == null ? null : ((c5x)p.Entity).GetAspect<amc>().aa(); return m == null || pd == null ? 1 : m.aqd(pd); } }

        // Replaces its stock with these items (an open barter window keeps showing the old ones: RemoveFromStock and
        // AddToStock change one item as a deal does). False: it no longer trades, or items is null.
        public bool SetStock(IEnumerable<Item> items)
        {
            var bag = StockBag;
            if (bag == null || items == null) return false;
            foreach (var i in bag.z2().ToList()) bag.z5(i);
            foreach (var i in items) bag.z3(i.Game, true);
            return true;
        }
        // One item out of its stock, as a deal does (an open barter window follows: SetStock, which replaces everything,
        // leaves one showing items that are gone). False: it no longer trades, or the item isn't in its stock.
        public bool RemoveFromStock(Item item) { var bag = StockBag; return bag != null && item != null && bag.z5(item.Game); }
        // One item into its stock, as a deal does (an open barter window follows). False: it no longer trades, or item
        // is null.
        public bool AddToStock(Item item) { var bag = StockBag; if (bag == null || item == null) return false; bag.z3(item.Game, false); return true; }
    }
}
