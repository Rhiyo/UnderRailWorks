// UnderRailWorks: characters, items and placed characters for mods, in Works' own types. What the game does, measured
// from its code (UnderRailWorks.md, "Characters and items"):
// - A character is an entity (c5x) with the character aspect (amc), whose data (efk) holds name, level, faction,
//   health (Defense), base abilities (bn2), skills (ech), feats (an2), the bag (dcw); the player's (e3q) also XP.
//   The game edits stats like its console commands do: set the base value, then recalculate (efk.bl()).
// - Items: definitions in data/Rules/Items/<path>.item (ez2), instances (coh) with stacks; the game checks and takes
//   items by code (e.g. "currency.sc" = charons) and creates them by path ("currency\\StygianCoin").
// - Placed characters: the game's spawn helper (vq.a: blueprint, zone, location), as its spawnEntity command.
//   Works' placements are never saved: Works spawns them whenever their zone loads and takes them out right before
//   the game stores the zone (Saves.cs), so the stock game never sees them.
//   World.Place(this, new Placement { Id = "mymod.stranger", Zone = "...", Area = "...", X = 10, Y = 12,
//       Blueprint = "creatures\\generichumans\\foundryworker", Name = "Stranger", Dialog = "mymod/stranger",
//       When = Condition.Not(Condition.Quest("mymod.crate", QuestState.Completed)) });
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// Arguments of Inventory.ItemAdded: the item that went into a bag, and whose bag.
public sealed class ItemAdd
{
    internal ItemAdd() { }
    // The item added (the bag's stack it went into).
    public Item Item { get; internal set; }
    // The character whose bag it is: the player, or the party member (World.Player while the handlers run).
    public Character Character { get; internal set; }
}

// A character's bag: its items and money, adding, counting and taking items.
public sealed partial class Inventory
{
    // An item went into the player's bag (any way: loot, trade, reward), or a party member's (World.Player is that
    // member while the handlers run): ItemAdd.Item and Character. Not raised for Works' own moves of mod-slot items.
    public static readonly Hook<Action<ItemAdd>> ItemAdded = new Hook<Action<ItemAdd>>("Inventory.ItemAdded");

    readonly Func<efk> owner;
    internal Inventory(Func<efk> owner) { this.owner = owner; }

    internal efk Owner { get { var o = owner(); if (o == null) throw new InvalidOperationException("the character is gone"); return o; } }
    bool IsPlayer { get { return owner() is e3q; } }
    // The game's current player (the "item received / lost" lines are theirs): not any character with a player sheet
    // (measured: items given to a co-op character showed "Item acquired" on the host's screen).
    bool IsThePlayer { get { var o = owner(); var g = bpo.GetService<cnk>(); var st = g == null ? null : g.aqu(); return o != null && st != null && ReferenceEquals(o, st.v()); } }

    // Puts an item that exists (taken out of a container or another bag: its condition, ammo and stacks kept) into the
    // bag, and returns the bag's item that holds it now. merge true (as the game's drags): a stackable item (ammo,
    // medicine, components) joins the bag's stacks of its kind and the game keeps copies, not the object given, so the
    // one returned is the stack it joined or was copied into (the first that took any of it: more than one stack can
    // hold is spread over several, Inventory.Items lists them), and the Item passed in is in no bag. merge false, or an
    // item that doesn't stack: the item itself goes in, whole, and is returned. Null: no item, or refused (Simulation).
    public Item Put(Item item, bool merge = true)
    {
        if (item == null || Simulation.Refuses("Inventory.Put")) return null;
        var held = PutInto(Owner.Bag, item.Game, merge);
        return held == null ? null : new Item(held);
    }
    // dbi.z3 (a bag's or a container's add) for an existing item; returns the item in the bag that holds it (Put).
    internal static coh PutInto(dbi bag, coh item, bool merge)
    {
        var def = item.Definition;
        bool stacks = merge && def != null && !string.IsNullOrEmpty(def.a5()) && def.be() > 1;
        if (!stacks) { bag.z3(item, false); return item; }
        var before = bag.z2().Select(i => new KeyValuePair<coh, int>(i, i.Stacks)).ToList();
        bag.z3(item, true);
        var after = bag.z2();
        foreach (var kv in before) if (kv.Key.Stacks > kv.Value && after.Any(i => ReferenceEquals(i, kv.Key))) return kv.Key;
        return after.FirstOrDefault(i => !before.Any(kv => ReferenceEquals(kv.Key, i)) && i.Definition != null && i.Definition.a5() == def.a5());
    }
    // Takes this very item (its whole stack) out of the bag, e.g. to Put it into another character's bag: its condition,
    // ammo and stacks kept. False: it isn't in this bag (equipped items aren't).
    public bool Remove(Item item) { if (item == null || Simulation.Refuses("Inventory.Remove")) return false; return Owner.Bag.z5(item.Game); }

    // Items in the bag (not equipped ones).
    public IList<Item> Items { get { return Owner.Bag.z2().Select(i => new Item(i)).ToList(); } }

    // How many of an item the character has, bag and (optionally) gear. item: its code ("currency.sc") or its path
    // ("currency\\StygianCoin", as Add takes; changed to its code with Items.Code).
    public int Count(string item, bool includeGear = false) { var code = CodeOf(item); return code == null ? 0 : Owner.b(code, int.MaxValue, includeGear).Sum(p => p.StackPortion); }
    // Whether the character has at least stacks of an item (its code or its path, as Count), in the bag and
    // (optionally) gear.
    public bool Has(string item, int stacks = 1, bool includeGear = false) { return Count(item, includeGear) >= stacks; }
    // An item's code from a code or a path (a path has a backslash; null: no such item at that path).
    static string CodeOf(string item) { return item == null ? null : item.IndexOf('\\') >= 0 || item.IndexOf('/') >= 0 ? UnderRailWorks.Items.Code(item.Replace('/', '\\')) : item; }

    // Adds stacks of an item, by path ("currency\\StygianCoin", "armor\\gasMask"), as the game's GiveItemsJob does
    // (for the player: lootable, and the "item received" line). False if the path is unknown (a code, "currency.sc", is
    // logged as such) or stacks isn't above 0.
    public bool Add(string path, int stacks = 1, bool notify = true)
    {
        if (stacks <= 0 || Simulation.Refuses("Inventory.Add")) return false;     // no empty or negative stacks into a save
        var item = ez2.a(path);
        if (item == null)
        {
            if (path != null && path.IndexOf('\\') < 0 && path.IndexOf('.') >= 0) Log.Write("items: Inventory.Add(\"" + path + "\"): that looks like an item code; Add takes a path (\"currency\\\\StygianCoin\", not \"currency.sc\")");
            return false;
        }
        item.Stacks = stacks;
        if (IsPlayer) { item.Lootable = true; item.Stealable = true; }
        Owner.Bag.z3(item);
        if (IsThePlayer && notify) a7v.a(new bou(item));
        return true;
    }

    // Takes stacks of an item, by its code or its path (as Count), bag first, then gear, as the game's
    // RemoveItemFromPlayerAction does. Returns how many were taken: fewer than asked if the character has fewer (those
    // are still taken).
    public int Take(string item, int stacks = 1, bool notify = true)
    {
        var code = CodeOf(item);
        if (code == null || stacks <= 0 || Simulation.Refuses("Inventory.Take")) return 0;
        var taken = Owner.a(code, stacks, true);
        if (taken == null) return 0;
        if (IsThePlayer && notify) a7v.a(new aub(taken));
        return taken.Stacks;
    }

    // Charons (Stygian coins) in the bag.
    public int Money { get { return Count(ItemCodes.Charons); } }
    // Adds Charons to the bag (as Add); false for an amount not above 0.
    public bool AddMoney(int amount, bool notify = true) { return Add("currency\\StygianCoin", amount, notify); }
    // False (nothing taken) for an amount not above 0, or more than the character has.
    public bool TakeMoney(int amount, bool notify = true) { if (amount <= 0 || Money < amount) return false; return Take(ItemCodes.Charons, amount, notify) == amount; }
}

// Item codes the game uses often (Charons: the currency).
public static class ItemCodes
{
    // Charons, the game's money.
    public const string Charons = "currency.sc";
}

// Item definitions by path (data/Rules/Items/<path>.item, e.g. "consumables\\medicine\\bandage"): the code the game
// counts and takes items by, and the shown name.
public static partial class Items
{
    // The game's class for an item and its quick-slot flag (for tests).
    // It is the game's scrambled type name, which can change with a game update.
    public static string DebugKind(Item item) { return item == null ? "" : item.DebugKind; }
    // Whether an item definition exists at path (the game's or a mod's, Items.Add).
    public static bool Exists(string path) { return RawDefinition(path) != null; }
    // The code of the items made from path ("currency.sc" for "currency\\StygianCoin"); null: no such item.
    public static string Code(string path) { var d = RawDefinition(path); return d == null ? null : d.a5(); }
    // The shown name of the items made from path; null if there's no such item.
    public static string Name(string path) { var d = RawDefinition(path); return d == null ? null : d.az(); }
    static readonly Dictionary<string, bk3> cache = new Dictionary<string, bk3>(StringComparer.OrdinalIgnoreCase);
    static bk3 RawDefinition(string path)
    {
        bk3 d;
        if (path == null) return null;
        if (!cache.TryGetValue(path, out d))
        {
            // Only found ones are remembered: a lookup before the game's data is ready (or before Items.Add defined
            // the path) fails, and would otherwise stay failed for the session.
            try { d = ez2.b(path, false); if (d != null) cache[path] = d; }
            catch { d = null; }
        }
        return d;
    }
}

// An item in a bag, gear or container: its code, kind, condition, stacks and definition.
public sealed partial class Item
{
    internal readonly coh Game;
    // Two wrappers of the same game object are equal (Works makes a new one on each call): fine as dictionary keys.
    public override bool Equals(object obj) { var o = obj as Item; return o != null && ReferenceEquals(o.Game, Game); }
    public override int GetHashCode() { return Game == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Game); }
    public static bool operator ==(Item a, Item b) { return ReferenceEquals(a, b) || (!ReferenceEquals(a, null) && a.Equals(b)); }
    public static bool operator !=(Item a, Item b) { return !(a == b); }
    internal Item(coh item) { Game = item; }
    // The code the game counts and takes it by (e.g. "currency.sc"); "" without a definition.
    public string Code { get { return Game.Definition == null ? "" : Game.Definition.a5(); } }
    // Rounds loaded in a firearm; -1 for anything else.
    public int LoadedRounds { get { var w = Game as cd1; return w == null || w.LoadedAmmo == null ? -1 : w.LoadedAmmo.Count; } }
    // Splits stacks off into a new item (the game's own copy: same condition and details, a new id); this one
    // keeps the rest. Null if stacks isn't above 0, or isn't less than this item's stacks (take the whole item instead).
    public Item Split(int stacks)
    {
        if (stacks <= 0 || stacks >= Game.Stacks) return null;
        var part = Game.fy(); part.Stacks = stacks; Game.Stacks -= stacks;
        return new Item(part);
    }
    // A quest ("plot") item: its definition's category is the one the game's own scripts keep safe (never
    // stolen from the player's house, moved off corpses to safety, never deleted), or its code starts "plot.".
    public bool IsQuestItem { get { var d = Game.Definition; return d != null && (d.bi() == a0.c || (d.a5() ?? "").StartsWith("plot.", StringComparison.OrdinalIgnoreCase)); } }
    // The shown name; "" without a definition.
    public string Name { get { return Game.Definition == null ? "" : Game.Definition.az(); } }
    public int Stacks { get { return Game.Stacks; } set { Game.Stacks = Math.Max(1, value); } }     // at least 1: take an item away with Inventory.Take / Remove
    // Value of one item (the game's SingleItemValue; merchants multiply it by their markup): the definition's value,
    // scaled by condition (to 15% at no durability; less for some broken weapons) unless the definition is exempt
    // (most items); at least 1 then. 0 without a definition.
    public int Value { get { return Game.SingleItemValue; } }
    // Value of the whole stack (the game's ItemValue): Value x Stacks.
    public int StackValue { get { return Game.ItemValue; } }
    // Weight of the whole stack (the definition's weight x Stacks); 0 without a definition.
    public double Weight { get { return Game.Weight; } }
    internal string DebugKind { get { return Game.GetType().Name + (Game.Definition != null && Game.Definition.v ? " quickslot" : ""); } }
    public override string ToString() { return Name + (Stacks > 1 ? " x" + Stacks : ""); }
    // Its use as an ability (Character.UseAbility's id: its first capability's type name), null if it has none.
    // It is the game's scrambled type name, which can change with a game update.
    public string AbilityId { get { var u = Game.Definition == null ? null : Game.Definition.a2(); return u == null || u.Count == 0 || u[0].Value == null ? null : u[0].Value.GetType().FullName; } }
    // Its id in its owner's bag or gear (the game's item id, as text).
    public string Id { get { return Game.Id.ToString(); } }
}

// Whose side a character is on (World.Spawn, Placement.Side, Character.SetSide): Neutral (neutral and passive),
// Hostile (to the player and the player's allies), PlayerOnly (hostile to the player, neutral to everyone else), Ally
// (faction playerNativeAlly).
public enum Side { Neutral = 0, Hostile = 1, PlayerOnly = 2, Ally = 3 }

// A character (or object: OnUse) placed by a mod with World.Place: re-created each time its zone loads, while When
// holds; never saved.
public sealed partial class Placement
{
    public string Id { get; set; }                // unique (prefix with the mod id)
    public string Zone { get; set; }              // zone id (World.ZoneId shows the current one)
    public string Area { get; set; }              // area name in the zone (Area.Name)
    // The tile's column (map units); Y its row.
    public int X { get; set; }
    public int Y { get; set; }                 // tile (X, Y)
    // Entity blueprint path, e.g. creatures\generichumans\foundryworker (required).
    public string Blueprint { get; set; }         // entity blueprint, e.g. "creatures\\generichumans\\foundryworker"
    public string Name { get; set; }              // shown name (null: the blueprint's)
    public string Dialog { get; set; }            // dialog Talk opens: a mod's full name (Dialogs.Add's "<mod id>/<name>") or a game dialog's path (null: the blueprint's)
    public bool Friendly { get; set; } = true;     // neutral and passive towards the player (else as the blueprint's faction)
    // Its side, by Character.SetSide's rules, each time it is placed (and put back after a save); null: Friendly decides.
    public Side? Side { get; set; }
    // Which way it faces when placed: 0 north, 1 north-east ... 7 north-west, as Character.Facing (-1, the default: the
    // way the game places it). Only when it is created, not when it is put back after a save.
    public int Facing { get; set; } = -1;
    public Condition When { get; set; }           // present only while this holds (checked when the zone loads)
    // Makes it a merchant with this game store (data/Rules/Stores/<name>.store, e.g. bigbret); null: none.
    public string Store { get; set; }             // makes it a merchant with this game store (data/Rules/Stores, e.g. "bigbret")
    public Action<Character> Setup { get; set; }  // anything else, after it's placed
    internal bool Temporary;         // World.Spawn: once only, forgotten when the zone goes
    internal Vector3? At;            // World.SpawnObject: the exact map position (else the tile X, Y)
}

public static partial class World
{
    static readonly ConstructorInfo LocationCtor = typeof(bt4).GetConstructors().First(c => c.GetParameters().Length == 2 && c.GetParameters()[0].ParameterType == typeof(string));
    static readonly MethodInfo AddToArea = typeof(aud).GetMethod("a", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(b0b) }, null);
    static readonly List<Placement> placements = new List<Placement>();
    // Placed entities currently in the world, by placement id.
    static readonly Dictionary<string, c5x> placed = new Dictionary<string, c5x>();

    // Every living character in the current zone (all its areas), the player included.
    public static IList<Character> Characters
    {
        get
        {
            var list = new List<Character>();
            var zone = Areas.CurrentZone();
            if (zone == null || zone.Areas == null) return list;
            foreach (var area in zone.Areas)
                if (area != null && area.Entities != null) foreach (var e in area.Entities)
                    if (e is c5x && ((c5x)e).GetAspect<amc>() != null) { var c = Character.Of(e); if (!c.IsDead) list.Add(c); }
            return list;
        }
    }

    // Living characters in the current zone within radius tiles of a point (distance on the map, levels ignored),
    // nearest first (the player included if in range; filter with Where). at: e.g. World.Player.Position.
    public static IList<Character> CharactersNear(Vector3 at, float radius)
    {
        return Characters.Select(c => new { c, d = Vector2.Distance(new Vector2(c.Position.X, c.Position.Y), new Vector2(at.X, at.Y)) }).Where(x => x.d <= radius).OrderBy(x => x.d).Select(x => x.c).ToList();
    }

    // The character under the mouse in the world (null: none, or not a character): the one the game outlines white.
    public static Character Hovered
    {
        get
        {
            var view = Hud.Current == null ? null : WorldViewField.GetValue(Hud.Current) as dnn;
            var e = view == null ? null : view.an2();
            if (!(e is c5x) || ((c5x)e).GetAspect<amc>() == null) return null;
            var c = Character.Of(e);
            return c.IsDead ? null : c;
        }
    }
    // When the current zone finished loading (UTC).
    public static DateTime ZoneLoadedAt { get; internal set; }

    // The areas of the current zone (a building's floors, a station's levels...), in the zone's order.
    public static IList<Area> ZoneAreas
    {
        get
        {
            var zone = Areas.CurrentZone();
            return zone == null || zone.Areas == null ? new List<Area>() : zone.Areas.Select(Area.Of).Where(a => a != null).ToList();
        }
    }

    // The map tile under the mouse (null: the mouse is over the interface, or no world): what a click would walk to.
    public static Point? HoveredTile
    {
        get
        {
            var view = Hud.Current == null ? null : WorldViewField.GetValue(Hud.Current) as dnn;
            var tile = view == null ? null : view.an1();
            return tile == null ? (Point?)null : tile.Location;
        }
    }
    static readonly System.Reflection.FieldInfo WorldViewField = typeof(ci3).GetField("m_t", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) ?? typeof(ci3).GetField("t", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    // Every container in the current zone (crates, lockers, corpses...).
    public static IList<Container> Containers
    {
        get
        {
            var list = new List<Container>();
            var zone = Areas.CurrentZone();
            if (zone == null || zone.Areas == null) return list;
            foreach (var area in zone.Areas)
                if (area != null && area.Entities != null) foreach (var e in area.Entities)
                {
                    var c = e is c5x ? ((c5x)e).GetAspect<bim>() as c7j : null;
                    if (c != null) list.Add(new Container(c));
                }
            return list;
        }
    }

    // The current zone's id, for Placement.Zone (null outside a game).
    public static string ZoneId { get { var game = bpo.GetService<cnk>(); return game == null || game.aqu() == null || game.aqu().c() == null ? null : game.aqu().c().b(); } }

    static readonly Dictionary<string, string> placementOwners = new Dictionary<string, string>();
    // A mod switched off, reloaded or failed: its placements go (a reloaded mod's Load places them again). One already in
    // the world stays as it is until the zone loads again.
    internal static void ForgetPlacements(string mod)
    {
        var ids = placementOwners.Where(kv => string.Equals(kv.Value, mod, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList();
        foreach (var id in ids) placementOwners.Remove(id);
        lock (placements) placements.RemoveAll(p => ids.Contains(p.Id));
    }
    // Adds mod's placement, replacing mod's own with the same Id: placed now if the player is in its zone and When
    // holds, and each time that zone loads while When holds. It belongs to mod: it goes when mod is switched off,
    // reloaded (its Load places it again) or fails to load. One already in the world stays as it is until the zone
    // loads again. Ids are shared by all mods (World.Placed, World.Use find them): prefix them with the mod's id; an
    // Id another mod placed is refused (an error on this mod's card, naming both; False). Throws
    // ArgumentNullException without a mod, ArgumentException without Id, Zone or Blueprint; does nothing (false) in a
    // copy of another game (Simulation.IsMirror) outside Simulation.Apply.
    public static bool Place(WorksMod mod, Placement p)
    {
        if (mod == null) throw new ArgumentNullException("mod");
        return Place(mod.Id, p);
    }
    internal static bool Place(string owner, Placement p)
    {
        if (Simulation.Refuses("World.Place")) return false;
        if (p == null || p.Id == null || p.Zone == null || p.Blueprint == null) throw new ArgumentException("a placement needs Id, Zone and Blueprint");
        owner = owner ?? "";
        string had;
        if (placementOwners.TryGetValue(p.Id, out had) && !string.Equals(had, owner, StringComparison.OrdinalIgnoreCase))
        {
            ModProblems.ContentError(owner, "placement " + p.Id + ": " + (had.Length == 0 ? "another mod" : had) + " placed one with that id (prefix ids with the mod's id): " + (had.Length == 0 ? "its" : had + "'s") + " stays");
            return false;
        }
        placementOwners[p.Id] = owner;
        lock (placements) { placements.RemoveAll(x => x.Id == p.Id); placements.Add(p); }
        despawned.Remove(p.Id);     // placed again on purpose
        if (string.Equals(ZoneId, p.Zone, StringComparison.OrdinalIgnoreCase)) SpawnPlacements(Areas.CurrentZone(), p.Zone);
        return true;
    }

    // --- Temporary characters (arena waves, ambushes, summons) ------------------------------------------------------
    // hostile: Side.Hostile, else Neutral.
    internal static Character Spawn(string blueprint, int x, int y, bool hostile) { return Spawn(blueprint, x, y, hostile ? Side.Hostile : Side.Neutral); }
    // A character from a blueprint, now, in the player's area at a tile (see FreeTilesNear): World.Spawn with the
    // player's area. Null: no player in a game, or as that.
    public static Character Spawn(string blueprint, int x, int y, Side side)
    {
        var player = Player;
        return player == null || player.Area == null ? null : Spawn(blueprint, player.Area, x, y, side);
    }
    // A character from a blueprint, now, in any area of the current zone (World.ZoneAreas: another floor of a building,
    // not only the player's) at a tile, facing that way (0-7 as Character.Facing; -1: as the game places it). Unlike a
    // placement it is created once: never saved (taken out around saves like placements), gone when the zone is left
    // or another game loaded, never re-created. side: as Character.SetSide (Placement.Side). Null: no game, area isn't
    // one of the current zone's, the blueprint wasn't found, or in a copy of another game (Simulation.IsMirror)
    // outside Simulation.Apply.
    public static Character Spawn(string blueprint, Area area, int x, int y, Side side, int facing = -1)
    {
        if (Simulation.Refuses("World.Spawn")) return null;
        var zone = ZoneId;
        var current = Areas.CurrentZone();
        if (zone == null || area == null || current == null || area.Game.Zone != current) return null;
        var id = "spawn:" + (++spawned);
        var p = new Placement { Id = id, Zone = zone, Area = area.Name, X = x, Y = y, Blueprint = blueprint, Friendly = side == Side.Neutral, Side = side, Facing = facing, Temporary = true };
        Place(ModScope.Current, p);
        p.When = Condition.Code(() => false);     // created: never again
        return Placed(id);
    }
    static int spawned;

    // Low-level: an object (any non-character entity blueprint, World.Blueprints: a prop such as
    // "objects\\items\\bucket") put on the map now, in an area of the current zone, at a map position (tiles, with
    // fractions: the entity's own Location, its corner nearest the map's origin; Z its height). Like World.Spawn it is
    // created once: never saved (taken out around saves, as placements are, and put back after), gone when the zone is
    // left or another game loaded, never re-created. WorldObject.Remove takes it away earlier. For a character use
    // World.Spawn. blocking: true keeps what the blueprint blocks (its tile formation codes, which the game's walking,
    // sight and shot checks read from the tiles under it); false clears them (an empty set, as the game's scripts do
    // when they switch a blocking object off; switching it on sets codes 0, 1, 2), so characters walk, see
    // and shoot through it. Its footprint (the space a character takes) isn't changed.
    // objects\\explosives\\tnt-active (the game's armed charge) has no codes and no footprint: the player walks onto it
    // either way. Nothing already on the spot is moved or checked: it may overlap characters, loot bags and
    // other objects (a character, a bag, a second one on the same tile). Null: no game, the area isn't one
    // of the current zone's, the blueprint wasn't found or makes a character (it is taken away again), or in a copy
    // of another game (Simulation.IsMirror) outside Simulation.Apply.
    public static WorldObject SpawnObject(string blueprint, Area area, Vector3 at, bool blocking = true)
    {
        if (string.IsNullOrEmpty(blueprint) || Simulation.Refuses("World.SpawnObject")) return null;
        var zone = ZoneId;
        var current = Areas.CurrentZone();
        if (zone == null || area == null || current == null || area.Game.Zone != current) return null;
        var id = "object:" + (++spawned);
        var p = new Placement { Id = id, Zone = zone, Area = area.Name, X = (int)Math.Floor(at.X), Y = (int)Math.Floor(at.Y), At = at, Blueprint = blueprint, Friendly = false, Temporary = true };
        Place(ModScope.Current, p);
        p.When = Condition.Code(() => false);     // created: never again
        c5x e;
        if (!placed.TryGetValue(id, out e) || e.Area == null) return null;
        if (e.GetAspect<amc>() != null) { bool gone; DespawnPlaced(e, out gone); Log.Write("world: SpawnObject: " + blueprint + " is a character (World.Spawn places those)"); return null; }
        if (!blocking) e.TileFormationModifiers = new bjp();     // no codes: as a field that is switched off (a42); the setter refreshes the tile (z())
        return new WorldObject(e);
    }

    // Intent-level: an object from a blueprint (as World.SpawnObject(blueprint, area, at)) on a tile of the player's
    // area, Works choosing where on the tile and how it stands there: today in its middle (the entity centred on the
    // tile by its size, on the floor), blocking nothing (blocking: false). Null as SpawnObject, or with no player.
    public static WorldObject SpawnObject(string blueprint, Point tile)
    {
        var player = Player;
        var area = player == null ? null : player.Area;
        if (area == null) return null;
        var o = SpawnObject(blueprint, area, new Vector3(tile.X, tile.Y, 0), false);
        if (o != null)
        {
            var size = o.Entity.Size;
            o.Entity.Location = new Vector3(tile.X + 0.5f - size.X / 2, tile.Y + 0.5f - size.Y / 2, o.Entity.Location.Z);     // b0b.Location's setter tells the area (as a creature's step does)
        }
        return o;
    }

    // A character made in code (not from a blueprint) treated as a Spawn: taken out around saves, forgotten with the zone.
    internal static void Adopt(Character c, string name)
    {
        var e = c.Entity as c5x;
        var zone = ZoneId; var area = c.Area;
        if (e == null || zone == null || area == null) return;
        var id = "spawn:" + (++spawned);
        // Friendly false: put back after a save (Apply), it's left as it is (the default made it passive and neutral).
        var p = new Placement { Id = id, Zone = zone, Area = area.Name, X = (int)c.Position.X, Y = (int)c.Position.Y, Blueprint = name, Temporary = true, Friendly = false };
        p.When = Condition.Code(() => false);
        lock (placements) placements.Add(p);
        placed[id] = e;
    }

    // An object made in code (World.SpawnCopy) treated as a SpawnObject: taken out around saves, forgotten with the zone,
    // WorldObject.Remove takes it for good. Its placement is never re-created (no blueprint: When never holds).
    internal static void AdoptObject(c5x e)
    {
        var zone = ZoneId; var area = e == null ? null : e.Area;
        if (zone == null || area == null) return;
        var id = "copy:" + (++spawned);
        var p = new Placement { Id = id, Zone = zone, Area = area.y8(), X = (int)e.Location.X, Y = (int)e.Location.Y, Blueprint = "copy", Temporary = true, Friendly = false };
        p.When = Condition.Code(() => false);
        lock (placements) placements.Add(p);
        placed[id] = e;
    }

    // --- Followers -----------------------------------------------------------------------------------------------
    // Out of combat, a follower that falls more than distance tiles behind is sent (the game's own move order, as its
    // AI moves: ale.a(tile)) to a free tile near its leader; in combat its AI fights as it would. Spawned characters
    // stay in their zone (they are never saved), so a follower is left behind at an exit.
    sealed class Follow { public Character Who, Leader; public int Distance; public bool Travels; public double Wait; public Vector3? OrderedFor; public Vector3 LastSeen; public int Still; }
    // Travelling followers of the player, taken along at a zone change (spawns stay in their zone otherwise).
    sealed class Traveller { public Placement From; public string Name; public float Health; public int Distance; public Character Old; }
    static readonly List<Traveller> travelling = new List<Traveller>();

    // The player leaves the zone (Zones.Leaving went through): note the travelling followers.
    internal static void PackFollowers()
    {
        travelling.Clear();
        foreach (var f in followers.Values.ToList())
        {
            if (!f.Travels || f.Who.IsDead || f.Leader == null || !f.Leader.IsPlayer) continue;
            var p = PlacementOf(f.Who.Entity);
            if (p == null) continue;     // only Works' spawns can be re-created
            travelling.Add(new Traveller { From = p, Name = f.Who.Name, Health = f.Who.Health, Distance = f.Distance, Old = f.Who });
        }
        if (travelling.Count > 0) Log.Write("follow: " + travelling.Count + " follower(s) come along");
    }

    // The new zone is ready: the followers next to the player again.
    internal static void UnpackFollowers()
    {
        var list = travelling.ToList(); travelling.Clear();
        var p = Player;
        if (p == null || list.Count == 0) return;
        var at = p.Position;
        var tiles = FreeTilesNear((int)Math.Round(at.X), (int)Math.Round(at.Y), 3).OrderBy(t => Math.Abs(t.X - at.X) + Math.Abs(t.Y - at.Y)).Skip(1).ToList();
        for (int i = 0; i < list.Count && i < tiles.Count; i++)
        {
            var t = list[i];
            var id = "spawn:" + (++spawned);
            var np = new Placement { Id = id, Zone = ZoneId, Area = p.Area.Name, X = tiles[i].X, Y = tiles[i].Y, Blueprint = t.From.Blueprint, Name = t.From.Name,
                Friendly = t.From.Friendly, Side = t.From.Side, Setup = t.From.Setup, Dialog = t.From.Dialog, Store = t.From.Store, OnUse = t.From.OnUse, Temporary = true };
            Place(ModScope.Current, np);
            np.When = Condition.Code(() => false);
            var c = Placed(id);
            if (c == null) continue;
            try { c.Health = Math.Min(c.MaxHealth, t.Health); } catch { }
            SetFollow(c, p, t.Distance, true);
            Log.Write("follow: " + t.Name + " arrived with the player");
            if (Party.FollowerArrived.Any) { var e = new FollowerArrival { Follower = c, Old = t.Old }; Party.FollowerArrived.Run(h => h(e)); }
        }
    }
    static readonly Dictionary<b0b, Follow> followers = PerGame.Track(new Dictionary<b0b, Follow>(), "followers");     // by entity
    internal static void SetFollow(Character who, Character leader, int distance, bool travels = false)
    {
        if (who == null || who.Entity == null) return;
        if (leader == null) followers.Remove(who.Entity); else followers[who.Entity] = new Follow { Who = who, Leader = leader, Distance = Math.Max(1, distance), Travels = travels };
    }
    internal static bool IsFollowing(Character who) { return who != null && who.Entity != null && followers.ContainsKey(who.Entity); }

    internal static void FollowTick(double seconds)
    {
        if (followers.Count == 0) return;
        foreach (var kv in followers.ToList())
        {
            var f = kv.Value; var who = f.Who;
            if (who.IsDead || who.Area == null || f.Leader.IsDead) { followers.Remove(kv.Key); continue; }
            if (Combat.InCombat || (f.Wait -= seconds) > 0) continue;
            f.Wait = 0.5;
            var a = who.Position; var b = f.Leader.Position;
            if (who.Area.Game != f.Leader.Area?.Game) continue;
            double far = Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
            bool moving = (a - f.LastSeen).Length() > 0.05f;
            f.LastSeen = a;
            f.Still = moving ? 0 : f.Still + 1;
            if (far <= f.Distance + 1) { f.OrderedFor = null; continue; }
            // An order is a new path (and replaces whatever it was doing): only when the leader has moved on since the
            // last one, or the follower stopped short (blocked, or arrived where the leader was).
            if (f.OrderedFor != null && (b - f.OrderedFor.Value).Length() < 2 && f.Still < 2) continue;
            f.OrderedFor = b;
            var to = FreeTilesNear((int)Math.Round(b.X), (int)Math.Round(b.Y), f.Distance)
                .OrderBy(t => (t.X - b.X) * (t.X - b.X) + (t.Y - b.Y) * (t.Y - b.Y) + 0.1 * ((t.X - a.X) * (t.X - a.X) + (t.Y - a.Y) * (t.Y - a.Y))).Cast<Point?>().FirstOrDefault();
            var c = who.Entity as c5x;
            var move = c == null ? null : c.GetAspect<ale>();
            if (to == null || move == null) continue;
            try { move.a(Areas.Tile(who.Area.Game, to.Value.X, to.Value.Y), 0.0, 1, 0, true); }
            catch (Exception ex) { Log.Warn("follow: " + ex.Message); followers.Remove(kv.Key); }
        }
    }

    // Takes a character out of the world now. One from World.Spawn or SpawnFromCharacterFile is gone for good; one
    // from World.Place keeps its placement: it stays away for the rest of this visit and is placed again the next
    // time its zone loads while When holds (or at once when World.Place is called for it again). Any other is
    // removed as the game removes one. Never the player. False: nothing was removed (no such
    // character in the world, the player, or refused on a copy of another game for a character Works didn't place).
    public static bool Despawn(Character c)
    {
        if (c == null) return false;
        bool removed;
        if (DespawnPlaced(c.Entity, out removed)) return removed;
        var e = c.Entity as c5x;
        if (e == null || e.IsPlayer || e.Area == null || Simulation.Refuses("Despawn")) return false;
        e.w(); e.an();
        return true;
    }

    // A placed or spawned entity (World.Place, World.Spawn, World.SpawnObject) taken out for the rest of this visit:
    // false when it isn't one (removed: it was on the map and is now off it).
    internal static bool DespawnPlaced(b0b entity, out bool removed)
    {
        removed = false;
        var kv = placed.FirstOrDefault(x => x.Value == entity);
        if (kv.Key == null) return false;
        placed.Remove(kv.Key);
        lock (placements) placements.RemoveAll(x => x.Id == kv.Key && x.Temporary);
        despawned.Add(kv.Key);     // not back with the next Place in this zone (SpawnPlacements), only on a new visit
        if (kv.Value.Area == null) return true;
        kv.Value.an();
        removed = true;
        return true;
    }

    // Floor tiles in the player's area within radius, nearest first, not taken by a character or a solid object:
    // FreeTilesNear(World.Player.Area, ...); empty with no player.
    public static IList<Point> FreeTilesNear(int x, int y, int radius) { var player = Player; return FreeTilesNear(player == null ? null : player.Area, x, y, radius); }
    // Floor tiles in an area of the current zone within radius, nearest first, not taken by a living character of the
    // zone or a solid object (for World.Spawn into that area). Empty for no area.
    public static IList<Point> FreeTilesNear(Area area, int x, int y, int radius)
    {
        var result = new List<Point>();
        if (area == null) return result;
        var taken = new HashSet<Point>(Characters.Where(c => c.Area != null && c.Area.Name == area.Name).Select(c => new Point((int)Math.Round(c.Position.X), (int)Math.Round(c.Position.Y))));
        for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                int tx = x + dx, ty = y + dy;
                if (tx < 0 || ty < 0 || tx >= area.Width || ty >= area.Height || dx * dx + dy * dy > radius * radius) continue;
                var at = new Point(tx, ty);
                if (!taken.Contains(at) && area.KindAt(tx, ty, false) == TileKind.Floor) result.Add(at);
            }
        return result.OrderBy(t => (t.X - x) * (t.X - x) + (t.Y - y) * (t.Y - y)).ToList();
    }

    // The character a placement put in the world (null if it isn't there now).
    public static Character Placed(string id) { c5x e; return placed.TryGetValue(id, out e) && e.Area != null ? Character.Of(e) : null; }

    internal static bool IsPlaced(b0b e) { return e is c5x && placed.ContainsValue((c5x)e); }
    internal static b0b PlacedEntity(string id) { c5x e; return placed.TryGetValue(id, out e) && e.Area != null ? e : null; }
    internal static Placement PlacementOf(b0b e)
    {
        if (!(e is c5x)) return null;
        var kv = placed.FirstOrDefault(x => x.Value == e);
        if (kv.Key == null) return null;
        lock (placements) return placements.FirstOrDefault(p => p.Id == kv.Key);
    }

    // The zone was loaded (also when loading a save): spawn its placements whose condition holds.
    // Placements despawned during this visit of their zone (World.Despawn): SpawnPlacements leaves them out until the
    // zone loads again.
    static readonly HashSet<string> despawned = new HashSet<string>();
    internal static void SpawnPlacements(c1a zone, string zoneId, bool zoneLoaded = false)
    {
        if (zone == null || zoneId == null) return;
        if (zoneLoaded) despawned.Clear();
        if (Simulation.IsMirror && !Simulation.Applying) return;     // a copy of another game: its placed characters come from there (the copy's own mirroring places them)
        foreach (var p in placements.Where(x => string.Equals(x.Zone, zoneId, StringComparison.OrdinalIgnoreCase)).ToList())
        {
            c5x existing;
            if (placed.TryGetValue(p.Id, out existing) && existing.Area != null && existing.Area.Zone == zone) continue;
            if (despawned.Contains(p.Id)) continue;
            bool wanted;
            try { wanted = p.When == null || p.When.Test(); } catch (Exception ex) { Log.Warn("world: " + p.Id + ": condition failed: " + ex.Message); continue; }
            if (!wanted) continue;
            try
            {
                var at = (bt4)LocationCtor.Invoke(new object[] { p.Area, p.At ?? new Vector3(p.X, p.Y, 0) });     // bt4(area, Vector3): XNA in its signature
                var e = vq.a(p.Blueprint, zone, at);
                if (e == null) { Log.Write("world: " + p.Id + ": no blueprint " + p.Blueprint + " or no area " + p.Area); continue; }
                placed[p.Id] = e;
                if (p.Facing >= 0 && p.Facing <= 7) e.VisualDirection = (Ouroboros.Playfield.Space.HorizontalDirection)p.Facing;
                Apply(p, e);
                Log.Write("world: placed " + p.Id + " in " + zoneId + "/" + p.Area + " at " + p.X + "," + p.Y);
            }
            catch (Exception ex) { Log.Warn("world: " + p.Id + ": spawn failed: " + ex); }
        }
    }

    // The placement's name, dialog, attitude and setup. Again after Works puts the character back after a save:
    // deploying it again can reload its data from the blueprint's template (AutoUpdate).
    static void Apply(Placement p, c5x e)
    {
                var c = Character.Of(e);
                if (c.HasStats)
                {
                    if (p.Name != null) c.Name = p.Name;
                    if (p.Dialog != null)
                    {
                        // As the game's scripts give a character a dialog (a8): the dialog aspect, then its name. Only on
                        // placed characters, which are never saved; game characters use Dialogs.Override.
                        var talk = e.GetAspect<j7>() as bn5;
                        if (talk == null) { talk = new bn5(e); e.SetAspect((j7)talk); }
                        talk.b(p.Dialog);
                    }
                    if (p.Side.HasValue) c.SetSide(p.Side.Value);
                    else if (p.Friendly) { c.Passive = true; c.SetAttitudeToPlayer(Attitude.Neutral); }
                }
                else if (p.Name != null) e.q(p.Name);     // an object: its hover label
                if (p.Store != null && c.Merchant == null) c.MakeMerchant(p.Store);
                // An object with a mod use but none of its own: a plain use aspect (never saved: placed entities aren't).
                if (p.OnUse != null && e.GetAspect<bim>() == null) e.SetAspect(new bim(e));
                if (p.Setup != null) p.Setup(c);
    }

    // Before the game stores a zone (saving, or leaving it): take the placed entities out. Returns them with their
    // area, to put back after a save.
    internal static List<KeyValuePair<c5x, aud>> RemovePlaced(c1a zone)
    {
        var removed = new List<KeyValuePair<c5x, aud>>();
        foreach (var kv in placed.ToList())
        {
            var e = kv.Value;
            var area = e.Area;
            if (area == null || area.Zone != zone) continue;
            e.an();     // undeploy and remove from the area, as the game does when it stores a zone
            removed.Add(new KeyValuePair<c5x, aud>(e, area));
        }
        return removed;
    }

    internal static void PutBack(List<KeyValuePair<c5x, aud>> removed)
    {
        foreach (var kv in removed)
        {
            try
            {
                AddToArea.Invoke(kv.Value, new object[] { kv.Key });
                var id = placed.First(x => x.Value == kv.Key).Key;
                var p = placements.FirstOrDefault(x => x.Id == id);
                if (p != null) Apply(p, kv.Key);
            } catch (Exception ex) { Log.Warn("world: putting back a placed character failed: " + ex.Message); } }
    }

    // After a save: the game redeploys the zone at its end (d6f.arg's finally), which can reload placed characters'
    // data from their templates again.
    internal static void ReapplyAll()
    {
        foreach (var kv in placed.ToList())
        {
            var p = placements.FirstOrDefault(x => x.Id == kv.Key);
            if (p != null && kv.Value.Area != null) { try { Apply(p, kv.Value); } catch (Exception ex) { Log.Warn("world: " + p.Id + ": " + ex.Message); } }
        }
    }

    // A game is loading or starting: the placed entities belong to the game state being replaced.
    internal static void ForgetAll() { PerGame.Reset("a new game or a load"); placed.Clear(); travelling.Clear(); followers.Clear(); lock (placements) placements.RemoveAll(p => p.Temporary); Party.ForgetMembers(); World.ForgetDrawn(); }

    internal static void Forget(c1a zone)
    {
        foreach (var kv in placed.ToList()) if (kv.Value.Area == null) placed.Remove(kv.Key);
        lock (placements) placements.RemoveAll(p => p.Temporary && !placed.ContainsKey(p.Id));     // spawns don't follow the player out
    }
}
}
