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
    // Cancel: it stays where it was. From, To: places as ItemMoves.MoveAs takes them.
    [Preview("multiplayer: built for Co-op so far")]
    public sealed class ItemMove : Cancellable
    {
        internal ItemMove() { }
        // Who moves it: World.Player (during ItemMoves.MoveAs, its character).
        public Character Character { get; internal set; }
        // The item being moved.
        public Item Item { get; internal set; }
        // Where it comes from, a place as MoveAs takes them ("bag:<key>", "slot:<n>").
        public string From { get; internal set; }
        // Where it goes: "bag:<key>" (onto a bag item), "bag" (the bag's empty space), "slot:<n>".
        public string To { get; internal set; }
    }

    // The player splitting a stack in their inventory window (Shift-click, the amount chosen): Stacks go into a new
    // stack. Cancel: nothing splits.
    [Preview("multiplayer: built for Co-op so far")]
    public sealed class ItemSplit : Cancellable
    {
        internal ItemSplit() { }
        // Who splits it: World.Player.
        public Character Character { get; internal set; }
        // The stack being split.
        public Item Item { get; internal set; }
        // Its place, "bag:<key>" (as SplitAs takes it).
        public string From { get; internal set; }
        // How many go into the new stack (the amount chosen in the popup).
        public int Stacks { get; internal set; }
    }

    // Places in a character's inventory window (gear and quick slots, bag items), and moving or splitting items between
    // them.
    public static class ItemMoves
    {
        // The player is about to split a stack in their bag in an inventory window (Cancel: nothing happens). See
        // ItemSplit.
        [Preview("multiplayer: built for Co-op so far")] public static readonly Hook<Action<ItemSplit>> Splitting = new Hook<Action<ItemSplit>>("ItemMoves.Splitting");
        // The player is about to move an item between bag, gear and quick slots of an inventory window (Cancel: nothing
        // happens). Also raised for MoveAs's own move, with its character as World.Player. See ItemMove.
        [Preview("multiplayer: built for Co-op so far")] public static readonly Hook<Action<ItemMove>> Moving = new Hook<Action<ItemMove>>("ItemMoves.Moving");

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
            var handlers = new Handlers(sheet);
            var window = new evh(sheet);
            var player = state.v();
            try
            {
                var cells = Cells(window);
                object src; coh item;
                if (!Source(cells, from, out src, out item)) return "that isn't there any more";
                var dst = Target(window, cells, to);
                if (dst == null) return "no such place";
                handlers.Restore();     // before the move: windows showing the character see it
                state.a(sheet);     // the game's rules read "the player"
                var target = dst as cqy;
                if (target != null && !(bool)Anq.Invoke(target, new object[] { item })) return "it doesn't go there";
                var check = src as bxd;
                if (check != null && !check.aoz(item)) return "it can't be taken from there";
                return c69.a((ebk)src, (ebk)dst, item, false) ? null : "not now";
            }
            catch (Exception ex) { Log.Write("moves: " + (ex.InnerException ?? ex).Message); return "failed"; }
            finally { state.a(player); handlers.Restore(); }
        }

        // A game window made for a character subscribes to its data's events (the bag view to the bag's, slots to
        // theirs), and those hold one handler or listener, not a list (measured: an off-screen window made for the player left their
        // open inventory deaf to the bag; one left subscribed kept a character from being saved or exported). So the
        // fields of the character's data (sheet, bag, gear, slots) are noted before the window is made and put back
        // before anything changes: whatever it did
        // to them is undone, and windows already showing the character keep theirs.
        sealed class Handlers
        {
            readonly List<KeyValuePair<KeyValuePair<object, FieldInfo>, object>> kept = new List<KeyValuePair<KeyValuePair<object, FieldInfo>, object>>();
            readonly HashSet<object> seen = new HashSet<object>(ReferenceComparer.Instance);
            internal Handlers(au2 sheet) { Note(sheet, 3); }
            void Note(object o, int depth)
            {
                if (o == null || depth < 0 || !seen.Add(o)) return;
                for (var t = o.GetType(); t != null && t != typeof(object); t = t.BaseType)
                    foreach (var f in t.GetFields(Inst | BindingFlags.DeclaredOnly))
                    {
                        // Every field as it was (handlers, listener objects such as the bag's m_d): put back before
                        // anything changes, so only what making the window did is undone.
                        kept.Add(new KeyValuePair<KeyValuePair<object, FieldInfo>, object>(new KeyValuePair<object, FieldInfo>(o, f), f.GetValue(o)));
                        if (typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
                        if (depth == 0 || f.FieldType.IsValueType || f.FieldType == typeof(string)) continue;
                        // The bag, the gear and its slots (and what they hold their slots in), not the whole game.
                        var name = f.FieldType.FullName ?? "";
                        if (!(typeof(dbi).IsAssignableFrom(f.FieldType) || f.FieldType == typeof(acd) || name.Contains("ItemSlot") || f.FieldType.IsArray || f.FieldType.IsGenericType)) continue;
                        var v = f.GetValue(o);
                        if (v is System.Collections.IEnumerable && !(v is dbi)) { foreach (var x in (System.Collections.IEnumerable)v) { if (x == null) continue; var xv = x.GetType().IsGenericType && x.GetType().GetGenericTypeDefinition() == typeof(KeyValuePair<,>) ? x.GetType().GetProperty("Value").GetValue(x, null) : x; if (xv != null && !(xv is coh)) Note(xv, depth - 1); } }
                        else Note(v, depth - 1);
                    }
            }
            bool restored;
            // Once only, and before any change (a second time would undo the change itself).
            internal void Restore() { if (restored) return; restored = true; foreach (var k in kept) try { k.Key.Value.SetValue(k.Key.Key, k.Value); } catch { } }
        }
        sealed class ReferenceComparer : IEqualityComparer<object> { internal static readonly ReferenceComparer Instance = new ReferenceComparer(); public new bool Equals(object a, object b) { return ReferenceEquals(a, b); } public int GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); } }

        // Splits stacks off a bag item of who's into a new stack in the bag, as the player's Shift-click does (dkk: a copy,
        // fy(), with the stacks split off; the bag takes it as its own stack). Null: done; else why not.
        [Preview("multiplayer: built for Co-op so far")]
        public static string SplitAs(Character who, string from, int stacks)
        {
            if (Simulation.Refuses("ItemMoves.SplitAs")) return "not in a copy";
            var body = who == null ? null : who.Entity as c5x; var aspect = body == null ? null : body.GetAspect<amc>();
            var sheet = aspect == null ? null : aspect.aa();
            if (sheet == null || from == null || !from.StartsWith("bag:")) return "no such place";
            var item = sheet.Bag.z2().FirstOrDefault(i => KeyOf(new Item(i)) == from.Substring(4));
            if (item == null) return "that isn't there any more";
            if (stacks <= 0 || stacks >= item.Stacks) return "can't split that many";
            var part = item.fy();
            part.Stacks = stacks;
            item.Stacks -= stacks;
            part.Stealable = true; part.Lootable = true;
            sheet.Bag.z3(part, false);
            return null;
        }

        // Every place of who's inventory window with what's there now (null: empty): the gear and quick slots as
        // "slot:<n>" (with the game's name for the slot, e.g. "slot:3 weaponSlot"), the bag's items as "bag:<key>".
        // Empty for a character without a player sheet.
        [Preview("multiplayer: built for Co-op so far")]
        public static IList<KeyValuePair<string, Item>> Places(Character who)
        {
            var list = new List<KeyValuePair<string, Item>>();
            var body = who == null ? null : who.Entity as c5x; var aspect = body == null ? null : body.GetAspect<amc>();
            var sheet = aspect == null ? null : aspect.aa() as au2;
            if (sheet == null) return list;
            var handlers = new Handlers(sheet);
            var window = new evh(sheet);
            try
            {
                var cells = Cells(window);
                var slots = Slots(cells);
                for (int n = 0; n < slots.Count; n++) list.Add(new KeyValuePair<string, Item>("slot:" + n + " " + slots[n].Name, slots[n].x6() == null ? null : new Item(slots[n].x6())));
                foreach (var d in cells.OfType<dkk>().Where(c => c.x6() != null)) list.Add(new KeyValuePair<string, Item>("bag:" + KeyOf(new Item(d.x6())), new Item(d.x6())));
            }
            finally { handlers.Restore(); }
            return list;
        }

        // Puts these items in who's places as they are (an item already there with the same key stays, the bag keeps its
        // order), without the game's rules (a copy of another game's character:
        // Simulation.Apply): the bag's items, and per slot ("slot:<n>" as Places numbers them) its item or nothing. The
        // windows showing them follow (the game's own bag and slot events), and the character's stats are rebuilt
        // (efk.bl). False: refused (Simulation), no such character, or it failed (logged).
        [Preview("multiplayer: built for Co-op so far")]
        public static bool SetPlaces(Character who, IList<Item> bag, IDictionary<int, Item> slots)
        {
            if (Simulation.Refuses("ItemMoves.SetPlaces")) return false;
            var body = who == null ? null : who.Entity as c5x; var aspect = body == null ? null : body.GetAspect<amc>();
            var sheet = aspect == null ? null : aspect.aa() as au2;
            if (sheet == null) return false;
            var handlers = new Handlers(sheet);
            var window = new evh(sheet);
            List<cqy> list;
            try { list = Slots(Cells(window)); }
            finally { handlers.Restore(); }     // before the changes: the windows showing the character see them
            try
            {
                for (int n = 0; n < list.Count; n++)
                {
                    Item now; slots.TryGetValue(n, out now);
                    var holder = SlotOf(list[n]);
                    if (holder == null) continue;
                    var prop = holder.GetType().GetProperty("Item");
                    var had = prop.GetValue(holder, null) as coh;
                    if (had == null && now == null) continue;
                    if (had != null && now != null && KeyOf(new Item(had)) == KeyOf(now)) continue;     // the same item: left as it is
                    prop.SetValue(holder, now == null ? null : now.Game, null);
                }
                // The bag keeps its order: items still there stay where they are; a new one takes the place of one that
                // went (as the game puts an item swapped out of a slot where the other one was); the rest come last.
                var items = sheet.Bag;
                var incoming = bag.ToList();
                var old = items.z2().ToList();
                var keep = new bool[old.Count];
                for (int i = 0; i < old.Count; i++)
                {
                    var key = KeyOf(new Item(old[i]));
                    var same = incoming.FirstOrDefault(x => KeyOf(x) == key);
                    if (same != null) { incoming.Remove(same); keep[i] = true; }
                }
                int at = 0, next = 0;
                for (int i = 0; i < old.Count; i++)
                {
                    if (keep[i]) { at++; continue; }
                    items.z5(old[i]);
                    if (next < incoming.Count) { items.z4(at, incoming[next++].Game); at++; }
                }
                for (; next < incoming.Count; next++) items.z3(incoming[next].Game, false);
                sheet.bl();
                return true;
            }
            catch (Exception ex) { Log.Write("moves: setting places: " + (ex.InnerException ?? ex).Message); return false; }
        }
        static object SlotOf(cqy cell)
        {
            for (var t = cell.GetType(); t != null; t = t.BaseType)
            {
                if (!t.IsGenericType || t.GetGenericTypeDefinition() != typeof(TimelapseVertigo.UI.Controls.FreeItemSlotControl<>)) continue;
                var f = t.GetFields(Inst | BindingFlags.DeclaredOnly).FirstOrDefault(x => x.FieldType.IsGenericType && x.FieldType.GetGenericTypeDefinition() == typeof(TimelapseVertigo.Rules.Items.ItemSlot<>));
                return f == null ? null : f.GetValue(cell);
            }
            return null;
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

        // The place of one end of a move the game is making (for ItemMoves.Moving): null when it isn't the player's own
        // bag, gear or quick slot in an inventory window.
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
        // The split popup's OK on a bag cell (dkk's handler (object tg, EventArgs)): asked first.
        internal static void Install(HarmonyLib.Harmony h)
        {
            var m = typeof(dkk).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(object), typeof(EventArgs) }, null);
            if (m != null) h.Patch(m, prefix: new HarmonyLib.HarmonyMethod(typeof(ItemMoveHooks).GetMethod("Split", BindingFlags.Static | BindingFlags.NonPublic)));
            else Log.Write("moves: no split handler found");
        }
        static bool Split(dkk __instance, object __0)
        {
            try
            {
                var popup = __0 as tg; var item = __instance.x6();
                if (popup == null || item == null || !ItemMoves.Splitting.Any || World.Player == null) return true;
                var place = ItemMoves.PlaceOf(Bag(__instance));
                if (place == null) return true;
                var e = new ItemSplit { Character = World.Player, Item = new Item(item), From = "bag:" + ItemMoves.KeyOf(new Item(item)), Stacks = popup.f() };
                ItemMoves.Splitting.Run(h => h(e));
                return !e.Cancel;
            }
            catch (Exception ex) { Log.Write("moves: split: " + ex.Message); return true; }
        }
        static b3w Bag(euz c) { while (c != null && !(c is b3w)) c = c.Parent; return c as b3w; }

        // From Cancellable.Move (the prefix on c69.a): the player's moves inside their inventory window.
        internal static bool Allow(ebk from, ebk to, coh item)
        {
            if (!ItemMoves.Moving.Any || item == null || World.Player == null) return true;
            var a = ItemMoves.PlaceOf(from); var b = ItemMoves.PlaceOf(to);
            if (a == null || b == null) return true;
            var e = new ItemMove { Character = World.Player, Item = new Item(item), From = a, To = b };
            ItemMoves.Moving.Run(h => h(e));
            return !e.Cancel;
        }
    }
}
