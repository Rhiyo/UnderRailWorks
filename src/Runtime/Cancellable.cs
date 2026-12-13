// UnderRailWorks: events that can stop what the game is about to do (tModLoader's CanX hooks, sfall's hook return
// values). Each runs before the game's step; a handler calls Cancel() and the game's step doesn't happen, quietly, as
// if it had been refused. A veto sticks: any one handler's Cancel() is final (as tModLoader's "any false wins").
using System;
using System.Collections.Generic;
using System.Linq;
using TimelapseVertigo.Rules.Items;
using TimelapseVertigo.Rules.Characters;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // The base of event arguments with a veto: a handler calls Cancel() and the step the event announces (the game's,
    // or a mod's for a hook a mod made) doesn't happen. The veto sticks: no handler can take it back, whatever its
    // place in the load order. Every handler still runs, also after a veto (in hook order, HookOrder), so read
    // Cancelled before acting as if the step will happen; a handler that must see every other mod's veto adds itself
    // with HookOrder.Last. A mod making a hook of its own derives its argument class from it (the constructor is
    // protected), or uses CancellableHookValue<T>; the mod that runs the hook reads Cancelled once all handlers ran.
    public class Cancellable
    {
        // For argument classes deriving from it (Works' own, and mods' for the hooks they make).
        protected Cancellable() { }
        // Stops the step (each event's comment says what that means for it). Final: nothing undoes it. The first call
        // records the mod whose code is running (CancelledBy).
        public void Cancel()
        {
            if (!Cancelled) CancelledBy = ModScope.Current;
            Cancelled = true;
        }
        // True once any handler so far called Cancel(): the step won't happen.
        public bool Cancelled { get; private set; }
        // The id of the mod whose handler cancelled first (later calls don't change it); null while not cancelled, or
        // when the call came from no mod's code (Works' own). For log lines and messages ("cancelled by MyMod").
        public string CancelledBy { get; private set; }
    }
    // Arguments of Trade.Opening: the merchant whose barter window is about to open (Cancel: it doesn't).
    public sealed class TradeStart : Cancellable
    {
        internal TradeStart() { }
        // The merchant whose barter window is about to open.
        public Character Merchant { get; internal set; }
    }
    // Arguments of Containers.Opening: who is about to open which container (Cancel: it stays shut).
    public sealed class ContainerOpen : Cancellable
    {
        internal ContainerOpen() { }
        // The container about to be opened.
        public Container Container { get; internal set; }
        // Who is opening it (null when the game names nobody).
        public Character Character { get; internal set; }
    }
    // Arguments of Items.Dropping: the player (Character, always World.Player) dropping an item (Item) on the ground
    // (dragged out of a window onto the world). Cancel: it goes back where it came from.
    public sealed class ItemDrop : Cancellable
    {
        internal ItemDrop() { }
        // The item being dropped.
        public Item Item { get; internal set; }
        // Who drops it (the player: World.Player).
        public Character Character { get; internal set; }
    }
    // Arguments of Containers.ItemTaking: who is about to take which item from which container (Cancel: it stays).
    public sealed class ItemTake : Cancellable
    {
        internal ItemTake() { }
        // The container the item is in.
        public Container Container { get; internal set; }
        // The item about to be taken.
        public Item Item { get; internal set; }
        // Who takes it.
        public Character Character { get; internal set; }
    }
    // Arguments of Dialogs.Starting: the conversation about to start and with whom; Name can be changed.
    public sealed class DialogStart : Cancellable
    {
        internal DialogStart() { }
        // The conversation's name, as Dialogs.Start takes it (a mod's as its full name, "<mod id>/<name>", once
        // Dialogs.Resolve found it); set it to open another conversation instead (looked up the same way).
        public string Name { get; set; }
        // The character the player talks to.
        public Character With { get; internal set; }
    }
    // Arguments of Equipment.Equipping: a character (Character) about to put an item (Item) into a gear slot, a quick
    // slot or a mod's slot (Cancel(): it stays where it was). Asked for: the player's drags (and double-clicks) on the
    // inventory screen, ItemMoves.MoveAs's moves (its character as the player), Equipment.Equip and ToQuickSlot. Not
    // asked for: equips by the game's dialogs, scripts and loot generation (NPC loadouts); Equipment.Equipped still
    // runs for those.
    public sealed class EquipAttempt : Cancellable
    {
        internal EquipAttempt() { }
        // Whose slot the item is going into.
        public Character Character { get; internal set; }
        // The item being equipped.
        public Item Item { get; internal set; }
    }
    // Arguments of Zones.Leaving: a character about to leave the zone (the player: an exit, a door between maps, a
    // script, World.Travel; or another character taking an exit). Character: who; IsPlayer; From: the current zone's
    // id; To: the destination zone's id; Entry: the entry point there.
    public sealed class ZoneLeave : Cancellable
    {
        internal ZoneLeave() { }
        // The current zone's id.
        public string From { get; internal set; }
        // The destination zone's id.
        public string To { get; internal set; }
        // The entry point in the destination zone.
        public string Entry { get; internal set; }
        // Who is leaving.
        public Character Character { get; internal set; }
        // True: the player is leaving (the game changes zone with them); false: another character.
        public bool IsPlayer { get; internal set; }
    }
    // Arguments of Combat.WeaponSwitching: a character (the player or an NPC's AI) about to switch between its primary
    // and secondary weapon (Character), to the secondary one (ToSecondary true) or back. Not raised for a switch to the
    // set already in hand.
    public sealed class WeaponSwitch : Cancellable
    {
        internal WeaponSwitch() { }
        // Who is switching.
        public Character Character { get; internal set; }
        // True: to the secondary weapon set; false: back to the primary one.
        public bool ToSecondary { get; internal set; }
    }
    // Arguments of Crafting.Attempting: the recipe about to be crafted and its components (Cancel(): nothing is made).
    public sealed class CraftAttempt : Cancellable
    {
        internal CraftAttempt() { }
        // Who crafts (the player in the crafting window; CraftAs's character).
        public Character Character { get; internal set; }
        // The recipe (its Id and Name as the crafting window shows it); null if the crafting window's recipe couldn't
        // be read.
        public Recipe Recipe { get; internal set; }
        // The items in the window's component slots, by slot name (empty slots left out).
        public IDictionary<string, Item> Components { get; internal set; }
    }
    // A new game's character creation is being accepted (CharacterCreation.Accepting): the character as made, before the game
    // starts. ExportTo writes it as a .char (the game's export format: a new game's Import reads it;
    // World.SpawnFromCharacterFile builds it). Cancel(): the game doesn't start, the main menu comes back (as the
    // screen's Cancel would), e.g. a character made for someone else's game (a co-op mod).
    public sealed class NewCharacter : Cancellable
    {
        internal au2 Sheet;
        internal NewCharacter() { }
        // The character's name as entered in creation.
        public string Name { get; internal set; }
        // Writes the character as a .char file at path (folders made as needed), dated now, with this game's version,
        // expansions and difficulty. False: no game state to take them from. A write error is thrown.
        public bool ExportTo(string path) { return World.WriteSheet(Sheet, path, DateTime.Now); }
        // The same, with the date the file records as made.
        public bool ExportTo(string path, DateTime made) { return World.WriteSheet(Sheet, path, made); }
    }

}

namespace UnderRailWorks.Internal
{
    static class CancelHooks
    {
        internal static readonly FieldInfo CurrentWeapon = typeof(dcu).GetField("m_d", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(dcu).GetField("d", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        // dcu.a(WeaponKey): the switch itself (the player's key, the AI's swap nodes, scripts).
        static bool Switch(dcu __instance, WeaponKey __0)
        {
            if (!Combat.WeaponSwitching.Any) return true;
            try
            {
                if (CurrentWeapon != null && Equals(CurrentWeapon.GetValue(__instance), __0)) return true;     // no change
                var who = Combat.OfData(__instance.a1());
                if (who == null) return true;
                var e = new WeaponSwitch { Character = who, ToSecondary = __0 == WeaponKey.Secondary };
                Combat.WeaponSwitching.Run(h => h(e));
                return !e.Cancelled;
            }
            catch (Exception ex) { Log.Warn("weapon switch: " + ex.Message); return true; }
        }

        // a0l.a(character, destination, ...): queues the game's ChangeZone workflow (exits and scripts alike).
        static bool Leave(c5x __0, c2w __1)
        {
            if (__0 == null || __1 == null) return true;
            bool player = __0.IsPlayer;
            // The party together (Party.NeedTogether): for whoever stepped onto an exit and for any other member; the
            // player sent by a script (a lift's conversation, a ladder, a cutscene) goes whatever the others do.
            bool script = player && !ReferenceEquals(PartyHooks.ExitStepped, __0);
            try { if (!script && !Party.Allows(PartyNeed.EnterZone, __1.b(), Character.Of(__0))) return false; } catch (Exception ex) { Log.Warn("party: " + ex.Message); }
            if (!Zones.Leaving.Any) { if (player) World.PackFollowers(); return true; }
            try
            {
                var e = new ZoneLeave { From = World.ZoneId, To = __1.b(), Entry = __1.c(), Character = Character.Of(__0), IsPlayer = player };
                Zones.Leaving.Run(h => h(e));
                if (player && !e.Cancelled) World.PackFollowers();
                return !e.Cancelled;
            }
            catch (Exception ex) { Log.Warn("zone leave: " + ex.Message); return true; }
        }

        static bool Trade(object __1)
        { try {
            if (!global::UnderRailWorks.Trade.Opening.Any || !(__1 is b0b)) return true;
            var e = new TradeStart { Merchant = Character.Of((b0b)__1) };
            global::UnderRailWorks.Trade.Opening.Run(h => h(e));
            return !e.Cancelled;
        } catch (Exception ex_) { PatchGuard.Failed("Cancellable.Trade", ex_); return true; }
    }

        static bool Open(c7j __instance, c5x __0)
        { try {
            if (!Containers.Opening.Any) return true;
            var e = new ContainerOpen { Container = new Container(__instance), Character = __0 == null ? null : Character.Of(__0) };
            Party.As(e.Character, () => Containers.Opening.Run(h => h(e)));
            return !e.Cancelled;
        } catch (Exception ex_) { PatchGuard.Failed("Cancellable.Open", ex_); return true; }
    }

        // The ground's drop target (b3g.yb: the loot bag on the player's tile). Cancelled: the item itself comes back,
        // and the game's drop (c69.a) puts it back into the window it came from.
        static bool Drop(coh __0, ref coh __result)
        { try {
            if (!Items.Dropping.Any || __0 == null) return true;
            var e = new ItemDrop { Item = new Item(__0), Character = World.Player };
            Items.Dropping.Run(h => h(e));
            if (!e.Cancelled) return true;
            __result = __0;
            return false;
        } catch (Exception ex_) { PatchGuard.Failed("Cancellable.Drop", ex_); return true; }
    }

        static bool Take(c7j __instance, coh __1, object __2, ref bool __result)
        { try {
            if (!Containers.ItemTaking.Any || __1 == null) return true;
            var e = new ItemTake { Container = new Container(__instance), Item = new Item(__1), Character = __2 is amc ? Character.Of(((amc)__2).a8()) : World.Player };
            Party.As(e.Character, () => Containers.ItemTaking.Run(h => h(e)));
            if (!e.Cancelled) return true;
            __result = false;
            return false;
        } catch (Exception ex_) { PatchGuard.Failed("Cancellable.Take", ex_); return true; }
    }

        static readonly FieldInfo Blueprint = typeof(ahu).GetField("m_b", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(ahu).GetField("b", BindingFlags.Instance | BindingFlags.NonPublic);
        static bool Craft(ahu __instance, ref cfe __result)
        { try {
            if (!Crafting.Attempting.Any) return true;
            var bp = Blueprint.GetValue(__instance) as cwp;
            var comps = new Dictionary<string, Item>();
            foreach (var slot in __instance.Controls.OfType<emy>()) if (!string.IsNullOrEmpty(slot.ComponentName) && slot.x6() != null) comps[slot.ComponentName] = new Item(slot.x6());
            var e = new CraftAttempt { Character = World.Player, Recipe = Recipe.Of(bp), Components = comps };
            Crafting.Attempting.Run(h => h(e));
            if (!e.Cancelled) return true;
            craftRefused = true;
            __result = null;
            return false;
        } catch (Exception ex_) { PatchGuard.Failed("Cancellable.Craft", ex_); return true; }
    }

        // "Craft all" (eed.a(object, b25)) loops while its button is enabled, and the window's refresh (eed.b()) enables it
        // again while the components are there: refused, nothing is used up, so it would loop forever. After a refused
        // craft the refresh leaves the button off.
        static bool craftRefused;
        static readonly FieldInfo CraftAllButton = typeof(eed).GetField("m_e", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(eed).GetField("e", BindingFlags.Instance | BindingFlags.NonPublic);
        static void Refreshed(eed __instance)
        { try {
            if (!craftRefused) return;
            craftRefused = false;
            var button = CraftAllButton == null ? null : CraftAllButton.GetValue(__instance) as euz;
            if (button != null) button.Enabled = false;
        } catch (Exception ex_) { PatchGuard.Failed("Cancellable.Refreshed", ex_); }
    }

        // The inventory screen moves an item with c69.a(source, target, item): it takes the item out of the source
        // (A_0.yd(), inside the condition) before it asks the target (A_1.ye), so a refusal anywhere inside the move
        // loses the item (measured: the armour was gone from bag and body). Mods are asked here, before the move starts;
        // refused, nothing moves. Once per move (the item coming back in a swap isn't asked).
        // A gear slot of the inventory screen: the game's PlayerGearItemSlotControl<T> or a control derived from one
        // (the quick slots' b75, mods' slots).
        static bool IsGearSlot(Type t)
        {
            for (; t != null; t = t.BaseType)
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(TimelapseVertigo.UI.Controls.PlayerGearItemSlotControl<>)) return true;
            return false;
        }
        static bool Move(ebk __0, ebk __1, coh __2, ref bool __result)
        {
            if (!ItemMoveHooks.Allow(__0, __1, __2)) { __result = false; return false; }
            if (!Equipment.Equipping.Any || __1 == null || __2 == null || World.Player == null) return true;
            if (!IsGearSlot(__1.GetType())) return true;
            try
            {
                var e = new EquipAttempt { Character = World.Player, Item = new Item(__2) };
                Equipment.Equipping.Run(h => h(e));
                if (!e.Cancelled) return true;
                __result = false;
                return false;
            }
            catch (Exception ex) { Log.Warn("equip: " + ex.Message); return true; }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(CancelHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(dka).GetMethods(any).First(x => x.Name == "amw" && x.GetParameters().Length == 2), prefix: m("Trade"));
            harmony.Patch(typeof(c7j).GetMethod("mz", any, null, new[] { typeof(c5x), typeof(string) }, null), prefix: m("Open"));
            harmony.Patch(typeof(c7j).GetMethod("kj", any, null, new[] { typeof(dbi), typeof(coh), typeof(object) }, null), prefix: m("Take"));
            harmony.Patch(typeof(b3g).GetMethod("yb", any, null, new[] { typeof(coh), typeof(bool) }, null), prefix: m("Drop"));
            harmony.Patch(typeof(c69).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(ebk), typeof(ebk), typeof(coh), typeof(bool) }, null), prefix: m("Move"));
            harmony.Patch(typeof(a0l).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(c5x), typeof(c2w), typeof(int), typeof(Microsoft.Xna.Framework.Point?) }, null), prefix: m("Leave"));
            harmony.Patch(typeof(eed).GetMethod("b", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null), postfix: m("Refreshed"));
            harmony.Patch(typeof(dcu).GetMethod("a", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(WeaponKey) }, null), prefix: m("Switch"));
            harmony.Patch(typeof(ahu).GetMethod("i", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null), prefix: m("Craft"));
        }
    }
}
