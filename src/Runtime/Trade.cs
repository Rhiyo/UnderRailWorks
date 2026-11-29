// UnderRailWorks: items as bytes (to send them elsewhere, keep them aside), merchants' stock, opening a trade.
//   var bytes = Item.Pack(merchant.Stock);  ...  merchant.SetStock(Item.Unpack(bytes));
//   Trade.Open(merchant);                      // the game's barter screen with the player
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
        [Preview("multiplayer: built for Co-op so far")] public static byte[] Pack(IEnumerable<Item> items)
        {
            var list = (items ?? Enumerable.Empty<Item>()).Select(i => i.Game).ToList();
            var path = Path.GetTempFileName();
            try { eoq.SerializeToBinaryFileCompressed(path, list, dds.a(), eh9.c, embedDataModelVersion: true); return File.ReadAllBytes(path); }
            finally { try { File.Delete(path); } catch { } }
        }
        // New items read back from Pack's bytes (copies, in no bag or container yet: put them somewhere, e.g.
        // Inventory.Put). Bytes the game can't read throw.
        [Preview("multiplayer: built for Co-op so far")] public static IList<Item> Unpack(byte[] bytes)
        {
            var path = Path.GetTempFileName();
            try { File.WriteAllBytes(path, bytes); var list = eoq.DeserializeFromBinaryFileCompressed<List<coh>>(path, dds.a(), tryToRetrieveDataModelVersion: true); return list == null ? new List<Item>() : list.Select(i => new Item(i)).ToList(); }
            finally { try { File.Delete(path); } catch { } }
        }
    }

    public sealed partial class Character
    {
        // Replaces a merchant's stock with these items (an open barter window keeps showing the old ones:
        // RemoveFromStock and AddToStock change one item as a deal does). False: not a merchant, or items is null.
        [Preview("multiplayer: built for Co-op so far")] public bool SetStock(IEnumerable<Item> items)
        {
            var bag = StockBag;
            if (bag == null || items == null) return false;
            foreach (var i in bag.z2().ToList()) bag.z5(i);
            foreach (var i in items) bag.z3(i.Game, true);
            return true;
        }
        // One item out of a merchant's stock, as a deal does (an open barter window follows: SetStock, which replaces
        // everything, leaves one showing items that are gone). False: not a merchant, or the item isn't in its stock.
        [Preview("multiplayer: built for Co-op so far")] public bool RemoveFromStock(Item item) { var bag = StockBag; return bag != null && item != null && bag.z5(item.Game); }
        // One item into a merchant's stock, as a deal does (an open barter window follows). False: not a merchant, or
        // item is null.
        [Preview("multiplayer: built for Co-op so far")] public bool AddToStock(Item item) { var bag = StockBag; if (bag == null || item == null) return false; bag.z3(item.Game, false); return true; }
        dbi StockBag { get { var c = Entity as c5x; var m = c == null ? null : c.GetAspect<dvp>(); return m == null ? null : m.ap7(); } }
    }
}
