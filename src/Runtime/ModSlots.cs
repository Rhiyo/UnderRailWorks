// UnderRailWorks: equipment slots of mods' own. A slot type is logic only (what fits, what's in it per character,
// counting as worn); where it shows is the mod's choice: Ui.ItemSlot gives a slot element (the game's own gear slot
// control: its look, drag and drop, tooltip) to place anywhere, e.g. in the inventory window when it opens
// (Windows.Opened).
//   var implant = EquipmentSlots.Add(this, "implant", "Implant", item => item.Code.StartsWith("works.MyMod."));
//   Windows.Opened.Add(this, e => { if (e.Window.Kind == Window.Inventory) Ui.Add(e.Window.Element, Ui.ItemSlot(implant, World.Player), 20, 300); });
// An item in a mod's slot is worn: the game's list of everything worn includes it, so its bonuses count, Stats.Modify
// sees it (Equipment.Worn), Equipment.Equipped/Unequipped fire. Saves stay the stock game's: while the game writes a
// save, mod-slot items are in the bag, and the save's UnderRailWorks.json says which slot each was in. Without the mod
// (or Works), the item is simply in the bag.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using TimelapseVertigo.Rules.Items;
using TimelapseVertigo.UI.Controls;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// A mod's equipment slot type: what fits, and the item in it on a character.
public sealed class ModSlot
{ internal ModSlot() { }
    // The id of the mod that added it.
    public string Mod { get; internal set; }
    // Its id within the mod (as given to EquipmentSlots.Add).
    public string Id { get; internal set; }
    public string Name { get; internal set; }       // shown as the empty slot's tooltip
    internal Func<Item, bool> Accepts;
    internal string Key { get { return ModIds.SlotKey(Mod, Id); } }

    // Whether an item may go in (the mod's rule; no rule: anything). False for null, or if the rule throws.
    public bool Fits(Item item) { return item != null && ModSlots.Fits(this, item.Game); }
    // The item in it on a character (null: empty, or no such character).
    public Item Get(Character who) { var s = ModSlots.For(who, this, false); return s == null || s.Item == null ? null : new Item(s.Item); }
    // Puts an item from the character's bag into it (what was in it goes into the bag). False: not in the bag, it
    // doesn't fit, the character has no gear, or refused (Simulation).
    public bool Put(Character who, Item item)
    {
        if (who == null || item == null || !Fits(item) || Simulation.Refuses("ModSlot.Put")) return false;
        var s = ModSlots.For(who, this, true);
        if (s == null || !who.Inventory.Remove(item)) return false;
        var old = s.Item;
        s.Item = item.Game;
        if (old != null) who.Inventory.Put(new Item(old));
        return true;
    }
    // Takes its item into the character's bag and returns the bag's item holding it (Inventory.Put: a stackable item
    // joins the bag's stacks, so that may be a stack it merged into). Null: it was empty, or refused (Simulation).
    public Item Take(Character who)
    {
        var s = ModSlots.For(who, this, false);
        if (s == null || s.Item == null || Simulation.Refuses("ModSlot.Take")) return null;
        var item = s.Item; s.Item = null;
        return who.Inventory.Put(new Item(item));
    }
    // "<mod>:<id>".
    public override string ToString() { return Key; }
}

// Equipment slots of mods' own (an implant, a charm): adding a slot type and listing them.
public static class EquipmentSlots
{
    // A slot type of the mod's own. accepts: which items fit (null: any). The type stays until the game restarts; the
    // same id again replaces it. ArgumentException without a mod, or for an id that is empty or has '.', ':', '\', '/'
    // or spaces.
    public static ModSlot Add(WorksMod mod, string id, string name, Func<Item, bool> accepts = null)
    {
        if (mod == null) throw new ArgumentException("a mod and an id");
        ModIds.CheckContentId("equipment slot", id);
        ModScope.Leaves(mod.Id, "equipment slots");
        var s = new ModSlot { Mod = mod.Id, Id = id, Name = name ?? id, Accepts = accepts };
        lock (ModSlots.Types) ModSlots.Types[s.Key] = s;
        return s;
    }
    // Every mod slot type added so far. A copy.
    public static IList<ModSlot> All { get { lock (ModSlots.Types) return ModSlots.Types.Values.ToList(); } }
}

public sealed partial class Equipment
{
    // Everything worn: the game's gear slots, the quick slots' items and mods' slots (what the game counts as worn).
    public IList<Item> Worn { get { return ModSlots.WornList(Owner.Gear).Select(i => new Item(i)).ToList(); } }
}

// The UI toolkit for mods: the game's own controls (labels, buttons, panels, windows, popups), laid out at any
// interface size.
public static partial class Ui
{
    // A slot element for a mod's slot on a character: the game's gear slot (its look at the interface size, drag and
    // drop from and to the bag, the item's tooltip; the slot's name when empty). Place it anywhere (Ui.Add). Throws
    // ArgumentNullException without slot or who, InvalidOperationException for a character with no gear.
    public static UiElement ItemSlot(ModSlot slot, Character who)
    {
        if (slot == null || who == null) throw new ArgumentNullException(slot == null ? "slot" : "who");
        var s = ModSlots.For(who, slot, true);
        if (s == null) throw new InvalidOperationException(who.Name + " has no gear");
        return UiElement.Of(ModSlots.Control(s));
    }
}

public static partial class Windows
{
    // One of the game's windows opened (inventory, notes...; WindowOpen.Window): add to it (Window.Element) here. Each
    // opening builds a new window.
    public static readonly Hook<Action<WindowOpen>> Opened = new Hook<Action<WindowOpen>>("Windows.Opened");
}

// Arguments of Windows.Opened: the game's window that just opened.
public sealed class WindowOpen
{
    internal WindowOpen() { }
    // The window (its Kind, Element and TitleHeight).
    public OpenWindow Window { get; internal set; }
}
}

namespace UnderRailWorks.Internal
{

// The game's ItemSlot with the mod's rule as its "may this go in" (ItemSlot.c), owned by one character's gear.
sealed class WorksItemSlot : ItemSlot<coh>
{
    internal ModSlot Type; internal efk Owner;
    public override bool c(coh A_0) { return A_0 == null || ModSlots.Fits(Type, A_0); }
}

// The game's gear slot control (PlayerGearItemSlotControl, as the inventory's bts builds them) that also refuses a
// drag the slot's rule refuses (the drop itself sets the item without asking: an item refused there would be lost).
sealed class WorksSlotControl : PlayerGearItemSlotControl<coh>
{
    readonly WorksItemSlot slot;
    public WorksSlotControl(WorksItemSlot A_0, string A_1) : base(A_0, A_1) { slot = A_0; }
    public WorksSlotControl(WorksItemSlot A_0, string A_1, esj A_2, esj A_3) : base(A_0, A_1, A_2, A_3) { slot = A_0; }
    public override bool iq(e08 A_0)
    {
        if (!base.iq(A_0)) return false;
        var item = A_0 == null ? null : A_0.c() as coh;
        return item != null && ModSlots.Fits(slot.Type, item);
    }
    // "Would it fit": the glow on the slot while an item is dragged or picked in the bag (stock: yes to anything).
    protected override bool aek(coh A_0) { return ModSlots.Fits(slot.Type, A_0); }
    // Ctrl+click and double-click send the item to the bag, as on the game's gear slots (bts.b / bts.a), with its sound.
    internal void ToBag(object sender, b25 e, bool needsCtrl)
    {
        try
        {
            if (e == null || e.b() != eoo.b || slot.Item == null) return;
            if (needsCtrl) { var k = Microsoft.Xna.Framework.Input.Keyboard.GetState(); if (!k.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftControl) && !k.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightControl)) return; }
            var who = Combat.OfData(slot.Owner);
            if (who != null && slot.Type.Take(who) != null) e4z.c();
        }
        catch (Exception ex) { Log.Warn("slots: " + ex.Message); }
    }
}

static class ModSlots
{
    internal static readonly Dictionary<string, ModSlot> Types = new Dictionary<string, ModSlot>(StringComparer.Ordinal);
    static readonly ConditionalWeakTable<acd, Dictionary<string, WorksItemSlot>> slots = new ConditionalWeakTable<acd, Dictionary<string, WorksItemSlot>>();
    [ThreadStatic] static bool quiet;     // moving items in and out for a save: no events, no stat rebuilds

    internal static bool Fits(ModSlot t, coh item)
    {
        if (t == null || item == null) return false;
        if (t.Accepts == null) return true;
        try { return t.Accepts(new Item(item)); }
        catch (Exception ex) { Log.Warn("slots: " + t.Key + ": its rule failed: " + ex.Message); return false; }
    }

    internal static WorksItemSlot For(Character who, ModSlot t, bool create)
    {
        var data = who == null ? null : who.GameData;
        return data == null || t == null ? null : For(data, t, create);
    }
    static WorksItemSlot For(efk owner, ModSlot t, bool create)
    {
        var gear = owner.Gear;
        if (gear == null) return null;
        var map = slots.GetValue(gear, g => new Dictionary<string, WorksItemSlot>(StringComparer.Ordinal));
        WorksItemSlot s;
        if (!map.TryGetValue(t.Key, out s) && create)
        {
            s = new WorksItemSlot { Type = t, Owner = owner };
            s.pm((sender, e) => Changed(s, e));
            map[t.Key] = s;
        }
        return s;
    }

    // c1: b() the old item, a() the new one (as acd's own slot handler reads them).
    static void Changed(WorksItemSlot s, c1 e)
    {
        if (quiet) return;
        try
        {
            var who = Combat.OfData(s.Owner);
            var old = e.b() as coh; var now = e.a() as coh;
            s.Owner.bl();     // its bonuses in or out (the game does this for its own slots: efk's equip handlers)
            if (who == null) return;
            if (old != null && Equipment.Unequipped.Any) { var x = new EquipChange { Character = who, Item = new Item(old) }; Equipment.Unequipped.Run(h => h(x)); }
            if (now != null && Equipment.Equipped.Any) { var x = new EquipChange { Character = who, Item = new Item(now) }; Equipment.Equipped.Run(h => h(x)); }
        }
        catch (Exception ex) { Log.Warn("slots: " + ex.Message); }
    }

    static IEnumerable<WorksItemSlot> Of(acd gear)
    {
        Dictionary<string, WorksItemSlot> map;
        return gear != null && slots.TryGetValue(gear, out map) ? map.Values.ToList() : Enumerable.Empty<WorksItemSlot>();
    }

    internal static List<coh> WornList(acd gear) { return gear.i(); }

    // acd.i(): everything worn (the stat rebuild, lights, passes and ~20 more read it): mods' slots' items added.
    static void WornPostfix(acd __instance, List<coh> __result)
    {
        try { if (__result != null) foreach (var s in Of(__instance)) if (s.Item != null && !__result.Contains(s.Item)) __result.Add(s.Item); }
        catch (Exception ex_) { PatchGuard.Failed("ModSlots.Worn", ex_); }
    }

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        harmony.Patch(typeof(acd).GetMethod("i", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null),
            postfix: new HarmonyLib.HarmonyMethod(typeof(ModSlots).GetMethod("WornPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
    }

    // --- The slot element: built as bts.CreateGearSlot builds the inventory's gear slots -------------------------
    // Fields that share their names with methods (cqy d/e/h, esj c/d...): set and read by reflection.
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static void Set(object o, Type t, string name, object value) { t.GetField(name, Inst | BindingFlags.DeclaredOnly).SetValue(o, value); }
    static object Get(object o, string name) { return o.GetType().GetField(name, Inst).GetValue(o); }
    internal static euz Control(WorksItemSlot s)
    {
        var ui = wj.a();
        WorksSlotControl c;
        if ((int)Get(ui, "d") == 1) c = new WorksSlotControl(s, s.Type.Name);     // UiSize.Classic (1): the game's plain slot
        else
        {
            c = new WorksSlotControl(s, s.Type.Name, (esj)Get(ui, "cs"), (esj)Get(ui, "o"));
            Set(c, typeof(cqy), "d", Get(ui, "f"));
            Set(c, typeof(cqy), "e", Get(ui, "cr"));
            Set(c, typeof(cqy), "h", Get(ui, "w"));
            Set(c, typeof(cqy), "i", Get(ui, "x"));
            c.a(Color.Black);
            var cp = Get(ui, "cp"); var co = (Point)Get(ui, "co");
            int w = (int)Get(cp, "c"), h = (int)Get(cp, "d");
            Set(c, typeof(FreeItemSlotControl<coh>), "b", new Rectangle(co.X, co.Y, w, h));
            Set(c, typeof(FreeItemSlotControl<coh>), "c", new Rectangle(co.X + 2 * w, co.Y, w, h));
            Set(c, typeof(cqy), "u", true);
            Set(c, typeof(PlayerGearItemSlotControl<coh>), "b", -1);     // no picture of a kind of gear behind it
            Set(c, typeof(cqy), "r", Get(ui, "s"));
        }
        // As every gear slot (bts.CreateGearSlot's end): the gear's colour, name and exchange party, the bag item the
        // player picked (for the fit glow), Ctrl+click and double-click to the bag. Not in the bag's double-click-to-
        // equip (bts.n): any item would fit a slot of the game's base item type.
        c.Color = new Color(0, 74, 37);
        c.Name = "CharacterGearSlot";
        c.x9("PlayerGear");     // ItemExchangeParty.PlayerGear
        ((FreeItemSlotControl<coh>)c).a(PickedInBag);
        var me = c;
        c.p((o, e) => me.ToBag(o, e, true));
        c.i((o, e) => me.ToBag(o, e, false));
        return c;
    }
    // The item control focused in a bag (evh.a does it for its own bag view).
    static coh PickedInBag() { var f = bpo.GetService<d1a>(); var d = f == null ? null : f.aa8() as dkk; return d == null ? null : d.x6(); }

    // --- Saves: out of the game's files, into the bag, while they're written ------------------------------------
    [ThreadStatic] static List<KeyValuePair<WorksItemSlot, coh>> stripped;
    static IEnumerable<WorksItemSlot> Live()
    {
        var people = new List<Character>();
        if (World.Player != null && World.Player.HasStats) people.Add(World.Player);
        try { people.AddRange(World.Characters); } catch { }
        var seen = new HashSet<acd>();
        foreach (var c in people)
        {
            var g = c.GameData == null ? null : c.GameData.Gear;
            if (g == null || !seen.Add(g)) continue;
            foreach (var s in Of(g)) if (s.Item != null) yield return s;
        }
    }
    internal static void Strip()
    {
        var list = new List<KeyValuePair<WorksItemSlot, coh>>();
        quiet = true; Saves.QuietItems = true;
        try
        {
            foreach (var s in Live().ToList())
            {
                var item = s.Item;
                s.a(null, true);
                s.Owner.Bag.z3(item, false);     // false: this very item, never merged into a stack (PutBack and the save's record find it by itself)
                list.Add(new KeyValuePair<WorksItemSlot, coh>(s, item));
            }
        }
        finally { quiet = false; Saves.QuietItems = false; }
        stripped = list;
    }
    internal static void PutBack()
    {
        var list = stripped; stripped = null;
        if (list == null) return;
        quiet = true; Saves.QuietItems = true;     // out of the bag again: not "removed" (Inventory.ItemRemoved)
        try { foreach (var kv in list) if (kv.Key.Owner.Bag.z5(kv.Value)) kv.Key.a(kv.Value, true); }
        finally { quiet = false; Saves.QuietItems = false; }
    }

    // Into the save's UnderRailWorks.json (before it's written), and back after a load.
    const string Entry = "UnderRailWorks.slots";
    internal static void Record()
    {
        var list = new List<object>();
        object old;
        // Slots of mods that aren't installed: kept as they were (their items are in the bag; back in when the mod is).
        if (SaveFiles.Current.TryGetValue(Entry, out old) && old is Dictionary<string, object> && ((Dictionary<string, object>)old).ContainsKey("list"))
            foreach (var e in (((Dictionary<string, object>)old)["list"] as List<object>) ?? new List<object>())
            {
                var d = e as Dictionary<string, object>; object k;
                lock (Types) if (d != null && d.TryGetValue("slot", out k) && k is string && !Types.ContainsKey((string)k)) list.Add(d);
            }
        foreach (var s in Live())
        {
            var who = Combat.OfData(s.Owner);
            if (who == null) continue;
            var entry = new Dictionary<string, object> { { "slot", s.Type.Key }, { "item", s.Item.Id.ToString() }, { "owner", who.IsPlayer ? "player" : who.GameData.Uid.ToString() } };
            list.Add(entry);
        }
        if (list.Count > 0) SaveFiles.Current[Entry] = new Dictionary<string, object> { { "list", list } };
        else SaveFiles.Current.Remove(Entry);
    }

    internal static void Restore()
    {
        object o;
        if (!SaveFiles.Current.TryGetValue(Entry, out o) || !(o is Dictionary<string, object>)) return;
        var list = ((Dictionary<string, object>)o)["list"] as List<object>;
        if (list == null) return;
        int n = 0;
        foreach (var e in list.OfType<Dictionary<string, object>>())
        {
            object slot, item, owner; ModSlot t;
            if (!e.TryGetValue("slot", out slot) || !e.TryGetValue("item", out item) || !e.TryGetValue("owner", out owner)) continue;
            lock (Types) if (!Types.TryGetValue(slot as string ?? "", out t)) continue;
            var who = (owner as string) == "player" ? World.Player : World.Characters.FirstOrDefault(c => c.GameData != null && c.GameData.Uid.ToString() == (string)owner);
            if (who == null || who.GameData == null) continue;
            var thing = who.GameData.Bag.z2().FirstOrDefault(i => i.Id.ToString() == (string)item);
            if (thing == null) continue;     // sold or dropped since (by the stock game, say)
            var s = For(who.GameData, t, true);
            if (s.Item != null) continue;
            quiet = true; Saves.QuietItems = true;
            try { if (who.GameData.Bag.z5(thing)) { s.a(thing, true); n++; } }
            finally { quiet = false; Saves.QuietItems = false; }
            who.GameData.bl();
        }
        if (n > 0) Log.Write("slots: " + n + " item(s) back in mods' slots");
    }
}
}
