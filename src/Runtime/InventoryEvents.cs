// UnderRailWorks: items leaving a bag, and stacks in a bag changing (beside Inventory.ItemAdded).
//   Inventory.ItemRemoved.Add(this, e => Log.Info(e.Character.Name + " lost " + e.Item.Name));
//   Inventory.StackChanged.Add(this, e => Log.Info(e.Item.Name + ": " + e.Before + " -> " + e.After));
// The game's side: the bag (dcw) raises its own "removed" in dcw.f(coh): for an item taken out whole (dcw.z5 / z6),
// and for a copy holding a negative count (dcw.aaa, the inventory window's stack changes). A stack's count is a plain
// field (coh.Stacks) that many places change in place (using one of a stack, taking part of it, merging into it), with
// no call of the bag's: so stack changes are found by comparing the bags with their counts at the last update.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    public sealed partial class Inventory
    {
        // An item left the player's bag whole, through the bag's own removal (the game's dcw.z5 / z6; a change that
        // bypasses it isn't seen), or a party member's (World.Player is that member while the
        // handlers run): ItemRemove.Item and Character. Part of a stack going is Inventory.StackChanged. Not raised for
        // Works' own moves of mod-slot items. Measured (smoke.sh, Dec 2 2026): Inventory.Take of a whole stack, and an
        // item equipped from the bag (it goes to the gear).
        public static readonly Hook<Action<ItemRemove>> ItemRemoved = new Hook<Action<ItemRemove>>("Inventory.ItemRemoved");
        // The count of a stack in the player's bag (or a party member's: World.Player is that member meanwhile)
        // changed: StackChange.Item, Before, After. Found by comparing the bags at each update with the last one, so
        // it comes at the next update after the change (within a frame), once per stack however many changes that
        // update had. Items that came or went whole are Inventory.ItemAdded / ItemRemoved instead (a stack that grew by
        // an added item also raises ItemAdded). Measured (smoke.sh): Inventory.Take of part of a stack, reported at
        // the next update.
        public static readonly Hook<Action<StackChange>> StackChanged = new Hook<Action<StackChange>>("Inventory.StackChanged");
    }

    // Arguments of Inventory.ItemRemoved: the item that left a bag, and whose bag.
    public sealed class ItemRemove
    {
        internal ItemRemove() { }
        // The item removed (in no bag now, or in wherever it went).
        public Item Item { get; internal set; }
        // The character whose bag it was: the player, or the party member (World.Player while the handlers run).
        public Character Character { get; internal set; }
    }

    // Arguments of Inventory.StackChanged: a stack in a bag whose count changed.
    public sealed class StackChange
    {
        internal StackChange() { }
        // The stack (still in the bag).
        public Item Item { get; internal set; }
        // The character whose bag it is: the player, or the party member (World.Player while the handlers run).
        public Character Character { get; internal set; }
        // Its count at the last update.
        public int Before { get; internal set; }
        // Its count now.
        public int After { get; internal set; }
    }
}

namespace UnderRailWorks.Internal
{
    static class InventoryEventHooks
    {
        // dcw.f(coh): the bag's "removed". A copy with a count of 0 or less is a stack change (StackChanged has it).
        static void Removed(dcw __instance, coh __0)
        { try {
            if (!Inventory.ItemRemoved.Any || __0 == null || __0.Stacks <= 0 || Saves.QuietItems) return;
            var owner = OwnerOf(__instance);
            if (owner == null) return;
            var e = new ItemRemove { Item = new Item(__0), Character = owner };
            if (owner.IsPlayer) Inventory.ItemRemoved.Run(h => h(e)); else Party.As(owner, () => Inventory.ItemRemoved.Run(h => h(e)));
        } catch (Exception ex_) { PatchGuard.Failed("InventoryEventHooks.Removed", ex_); }
        }

        // The player's bag, or a party member's: whose it is (null: someone else's).
        static Character OwnerOf(dcw bag)
        {
            var player = World.Player;
            if (player != null && player.HasStats && player.GameData.Bag == bag) return player;
            return Party.Members.FirstOrDefault(c => !c.IsPlayer && c.HasStats && c.GameData.Bag == bag);
        }

        // Each update while StackChanged has handlers: every stack in the player's and party members' bags against its
        // count at the last update.
        static Dictionary<coh, int> last;
        internal static void Tick()
        {
            if (!Inventory.StackChanged.Any) { last = null; return; }
            var now = new Dictionary<coh, int>();
            var changes = new List<StackChange>();
            var people = new List<Character>();
            var player = World.Player;
            if (player != null && player.HasStats) people.Add(player);
            foreach (var c in Party.Members) if (!c.IsPlayer && c.HasStats) people.Add(c);
            foreach (var c in people)
                foreach (var item in c.GameData.Bag.z2())
                {
                    if (item == null || now.ContainsKey(item)) continue;
                    now[item] = item.Stacks;
                    int before;
                    if (last != null && last.TryGetValue(item, out before) && before != item.Stacks)
                        changes.Add(new StackChange { Item = new Item(item), Character = c, Before = before, After = item.Stacks });
                }
            last = now;
            foreach (var e in changes)
            {
                var change = e;
                if (change.Character.IsPlayer) Inventory.StackChanged.Run(h => h(change)); else Party.As(change.Character, () => Inventory.StackChanged.Run(h => h(change)));
            }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var removed = typeof(dcw).GetMethod("f", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(coh) }, null);
            if (removed == null) throw new MissingMethodException("dcw.f(coh)");
            harmony.Patch(removed, postfix: new HarmonyLib.HarmonyMethod(typeof(InventoryEventHooks).GetMethod("Removed", BindingFlags.Static | BindingFlags.NonPublic)));
        }
    }
}
