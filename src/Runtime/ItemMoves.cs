// UnderRailWorks: moving items in a character's inventory window (bag, gear and quick slots) the game's way, for the
// player or for any character with a player sheet. The game's side (measured with a trace of c69.a):
// - Every drag-and-drop ends in c69.a(from, to, item): from is the drag's source (a cell's yh(): a bag cell gives a
//   dkk.b, which takes the item out of the bag view when the move goes ahead; a gear or quick slot gives itself), to is
//   the drop target (a cell's anr(): a bag cell gives a dkk.a; the bag view b3w itself for empty space; a slot itself).
//   Before it the drop handler (cqy.ag6) asks the target's anq(item) and a bag source's bxd.aoz(item).
// - The rules are the target's own (FreeItemSlotControl.ye/yb: weapon/armour fit, no armour change near enemies on
//   Hard, AP for a weapon or quick slot in a fight) and read "the player" from the game state (cnk.aqu().v()).
// - The inventory window (evh) is made for a character (evh(efk)): its bag view (b3w over the bag) and gear panel (bts:
//   PlayerGearItemSlotControl per gear slot, named weaponSlot / armorSuitSlot..., then the quick slots) bind to that
//   character's data. Made off screen for another character, its controls are that character's.
// So MoveAs makes the window for the character, finds the same places, makes them the game state's player for the
// call, and runs the drop as the handler does: the game's own code and rules, with that character's AP and gear.
// Places: "bag:<code|value|stacks>" (a bag item), "bag" (the bag's empty space), "slot:<n>" (the n-th gear or quick
// slot in the window, in its layout order: the same for any character's window).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // The player moving one of their own items between their bag, gear and quick slots (a drag in the inventory window).
    // Cancel: it stays where it was. From, To: places as Inventory.MoveAs takes them.
    [Preview("multiplayer: built for Co-op so far")]
    public sealed class ItemMove : Cancellable
    {
        internal ItemMove() { }
        public Character Character { get; internal set; }
        public Item Item { get; internal set; }
        public string From { get; internal set; }
        public string To { get; internal set; }
    }

    public static partial class GameEvents
    {
        [Preview("multiplayer: built for Co-op so far")] public static readonly Hook<Action<ItemMove>> ItemMoving = new Hook<Action<ItemMove>>("ItemMoving");
    }

    public static class ItemMoves
    {
        // The key a place names a bag item by (the same items are interchangeable).
        public static string KeyOf(Item i) { return i == null ? "" : i.Code + "|" + i.Value + "|" + i.Stacks; }

        // Moves an item of who's between two places of who's inventory window, as the player's drag would: the game's
        // checks and costs, who's AP in a fight. Null: done; else why not (the game refused, or a place isn't there).
        [Preview("multiplayer: built for Co-op so far")]
        public static string MoveAs(Character who, string from, string to)
        {
            if (Simulation.Refuses("ItemMoves.MoveAs")) return "not in a copy";
            var body = who == null ? null : who.Entity as c5x; var aspect = body == null ? null : body.GetAspect<amc>();
            var sheet = aspect == null ? null : aspect.aa() as au2;
            var state = bpo.GetService<cnk>() == null ? null : bpo.GetService<cnk>().aqu();
            if (sheet == null || state == null) return "no such character";
            var window = new evh(sheet);
            var player = state.v();
            try
            {
                var cells = Cells(window);
                object src; coh item;
                if (!Source(cells, from, out src, out item)) return "that isn't there any more";
                var dst = Target(window, cells, to);
                if (dst == null) return "no such place";
                state.a(sheet);     // the game's rules read "the player"
                var target = dst as cqy;
                if (target != null && !(bool)Anq.Invoke(target, new object[] { item })) return "it doesn't go there";
                var check = src as bxd;
                if (check != null && !check.aoz(item)) return "it can't be taken from there";
                return c69.a((ebk)src, (ebk)dst, item, false) ? null : "not now";
            }
            catch (Exception ex) { Log.Write("moves: " + (ex.InnerException ?? ex).Message); return "failed"; }
            finally { state.a(player); Detach(window); }
        }

        // The window's controls let go of the character's data (euz.bn(): each control's i1). Kept attached, its bag view
        // stays subscribed to the bag's events and the character can't be saved or exported (measured: "Failed to
        // retrieve method element name ... b3w").
        static void Detach(euz window) { try { window.am(); window.bn(); } catch (Exception ex) { Log.Write("moves: detaching: " + ex.Message); } }

        // Every place of who's inventory window with what's there now (null: empty): the gear and quick slots as
        // "slot:<n>" (with the game's name for the slot, e.g. "slot:3 weaponSlot"), the bag's items as "bag:<key>".
        [Preview("multiplayer: built for Co-op so far")]
        public static IList<KeyValuePair<string, Item>> Places(Character who)
        {
            var list = new List<KeyValuePair<string, Item>>();
            var body = who == null ? null : who.Entity as c5x; var aspect = body == null ? null : body.GetAspect<amc>();
            var sheet = aspect == null ? null : aspect.aa() as au2;
            if (sheet == null) return list;
            var window = new evh(sheet);
            try
            {
                var cells = Cells(window);
                var slots = Slots(cells);
                for (int n = 0; n < slots.Count; n++) list.Add(new KeyValuePair<string, Item>("slot:" + n + " " + slots[n].Name, slots[n].x6() == null ? null : new Item(slots[n].x6())));
                foreach (var d in cells.OfType<dkk>().Where(c => c.x6() != null)) list.Add(new KeyValuePair<string, Item>("bag:" + KeyOf(new Item(d.x6())), new Item(d.x6())));
            }
            finally { Detach(window); }
            return list;
        }

        // ------------------------------------------------------------------------------------------------------------
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly MethodInfo Yh = typeof(cqy).GetMethod("yh", Inst, null, Type.EmptyTypes, null);
        static readonly MethodInfo Anr = typeof(cqy).GetMethod("anr", Inst, null, Type.EmptyTypes, null);
        static readonly MethodInfo Anq = typeof(cqy).GetMethod("anq", Inst, null, new[] { typeof(coh) }, null);
        static readonly Type BagSource = typeof(dkk).GetNestedType("b", BindingFlags.NonPublic);
        static readonly Type BagTarget = typeof(dkk).GetNestedType("a", BindingFlags.NonPublic);
        static readonly FieldInfo SourceCell = BagSource == null ? null : BagSource.GetFields(Inst).FirstOrDefault(f => f.FieldType == typeof(dkk));
        static readonly FieldInfo TargetCell = BagTarget == null ? null : BagTarget.GetFields(Inst).FirstOrDefault(f => f.FieldType == typeof(dkk));

        // Every item cell of a window, in layout order (tree order).
        static List<cqy> Cells(euz window)
        {
            var list = new List<cqy>();
            Walk(window, list);
            return list;
        }
        static void Walk(euz c, List<cqy> into)
        {
            var cell = c as cqy; if (cell != null) into.Add(cell);
            foreach (var child in c.Controls) Walk(child, into);
        }
        static List<cqy> Slots(List<cqy> cells) { return cells.Where(c => !(c is dkk)).ToList(); }

        static bool Source(List<cqy> cells, string place, out object src, out coh item)
        {
            src = null; item = null;
            cqy cell = null;
            if (place.StartsWith("bag:")) cell = cells.OfType<dkk>().FirstOrDefault(c => c.x6() != null && KeyOf(new Item(c.x6())) == place.Substring(4));
            else if (place.StartsWith("slot:")) { int n; var slots = Slots(cells); if (int.TryParse(place.Substring(5), out n) && n >= 0 && n < slots.Count) cell = slots[n]; }
            if (cell == null || cell.x6() == null) return false;
            item = cell.x6();
            src = Yh.Invoke(cell, null);
            return src is ebk;
        }

        static object Target(euz window, List<cqy> cells, string place)
        {
            if (place == "bag") return cells.OfType<dkk>().Select(d => FindBagView(d)).FirstOrDefault(b => b != null);
            cqy cell = null;
            if (place.StartsWith("bag:")) cell = cells.OfType<dkk>().FirstOrDefault(c => c.x6() != null && KeyOf(new Item(c.x6())) == place.Substring(4));
            else if (place.StartsWith("slot:")) { int n; var slots = Slots(cells); if (int.TryParse(place.Substring(5), out n) && n >= 0 && n < slots.Count) cell = slots[n]; }
            return cell == null ? null : Anr.Invoke(cell, null);
        }
        static b3w FindBagView(euz c) { while (c != null && !(c is b3w)) c = c.Parent; return c as b3w; }

        // The place of one end of a move the game is making (for ItemMoving): null when it isn't the player's own bag,
        // gear or quick slot in an inventory window.
        internal static string PlaceOf(ebk e)
        {
            if (e == null) return null;
            if (BagSource != null && BagSource.IsInstanceOfType(e)) { var cell = SourceCell.GetValue(e) as dkk; return cell == null || cell.x6() == null ? null : InWindow(cell) ? "bag:" + KeyOf(new Item(cell.x6())) : null; }
            if (BagTarget != null && BagTarget.IsInstanceOfType(e)) { var cell = TargetCell.GetValue(e) as dkk; if (cell == null || !InWindow(cell)) return null; return cell.x6() == null ? "bag" : "bag:" + KeyOf(new Item(cell.x6())); }
            var bag = e as b3w; if (bag != null) return InWindow(bag) ? "bag" : null;
            var slot = e as cqy;
            if (slot != null && !(slot is dkk))
            {
                var window = WindowOf(slot); if (window == null) return null;
                int n = Slots(Cells(window)).IndexOf(slot);
                return n < 0 ? null : "slot:" + n;
            }
            return null;
        }
        static evh WindowOf(euz c) { while (c != null && !(c is evh)) c = c.Parent; return c as evh; }
        static bool InWindow(euz c) { return WindowOf(c) != null; }
    }
}

namespace UnderRailWorks.Internal
{
    static class ItemMoveHooks
    {
        // From Cancellable.Move (the prefix on c69.a): the player's moves inside their inventory window.
        internal static bool Allow(ebk from, ebk to, coh item)
        {
            if (!GameEvents.ItemMoving.Any || item == null || World.Player == null) return true;
            var a = ItemMoves.PlaceOf(from); var b = ItemMoves.PlaceOf(to);
            if (a == null || b == null) return true;
            var e = new ItemMove { Character = World.Player, Item = new Item(item), From = a, To = b };
            GameEvents.ItemMoving.Run(h => h(e));
            return !e.Cancel;
        }
    }
}
