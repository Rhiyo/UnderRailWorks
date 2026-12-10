// UnderRailWorks: containers, loot and locks (crates, lockers, corpses, doors). The game's side, measured from its code
// (details: UnderRailWorks.md, "Containers, loot and locks"):
// - A container is the c7j aspect of a map entity; its items are c7j.ItemContainer (dbi). Opening runs c7j.mz(opener);
//   items the player takes go through c7j.kl(container, item, taker).
// - Loot is rolled once per entity, at its first deploy (the first visit of the zone, or a spawn), in ery.mx(), into
//   the container (or an NPC's bag). It is saved with the entity: mods may only add stock items.
// - Locks (doors and containers alike) are the d2b aspect. Lockpicking and hacking are d2b.a(who, kind, bonus): no
//   dice, the effective skill plus the tool's bonus against the lock's difficulty.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TimelapseVertigo.Playfield.Locale;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// A container in the world (crate, locker, corpse, loot bag): its items, lock, name and place.
public sealed class Container
{
    internal readonly c7j Game;
    // Two wrappers of the same game object are equal (Works makes a new one on each call): fine as dictionary keys.
    public override bool Equals(object obj) { var o = obj as Container; return o != null && ReferenceEquals(o.Game, Game); }
    public override int GetHashCode() { return Game == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Game); }
    public static bool operator ==(Container a, Container b) { return ReferenceEquals(a, b) || (!ReferenceEquals(a, null) && a.Equals(b)); }
    public static bool operator !=(Container a, Container b) { return !(a == b); }
    internal Container(c7j c) { Game = c; }
    internal dbi Items_ { get { return Game.ItemContainer; } }
    // The game's id for its object (kept in saves; World.ByEntityId's kind of id).
    public string EntityId { get { return Game.a8().qe().ToString(); } }
    // The map object the container belongs to (the crate, locker or corpse itself).
    public MapObject Entity { get { return new MapObject(Game.a8()); } }
    // A bag of items on the ground (a drop, a creature's remains): what the game made as one (its "IsLootbag"
    // property).
    public bool IsLootBag { get { var a = Game.a8().GetAspect<a3f>(); return a != null && a.a().GetPrimitivePropertyValue<bool>("IsLootbag", false).Value; } }
    // Opened before (the game's Inspected flag).
    public bool Searched { get { return Game.Inspected; } }
    // A copy of the list of items in it now (empty if it has no item store).
    public IList<Item> Items { get { return Items_ == null ? new List<Item>() : Items_.z2().Select(i => new Item(i)).ToList(); } }
    // Adds a stock item by path (it is saved with the container: stock items only), marked lootable and stealable.
    // False: unknown path, stacks below 1, no item store, or a copy of another game (Simulation.IsMirror) outside
    // Simulation.Apply.
    public bool Add(string path, int stacks = 1) { if (Simulation.Refuses("Container.Add")) return false; return Containers.AddTo(Items_, path, stacks); }
    // Takes the item out of it (gone: put it somewhere else if it should stay in the game). No theft check, no events.
    // False: it isn't in the container, or a copy of another game (Simulation.IsMirror) outside Simulation.Apply.
    public bool Remove(Item item) { if (Simulation.Refuses("Container.Remove")) return false; return item != null && Items_ != null && Items_.z5(item.Game); }
    // Takes an item out for who, as the game's loot window does for the player: the container's own "taken" handler
    // runs with who as the taker (an owned container's theft check: witnesses, the owner's reaction). Then Put it into
    // who's bag. False: it isn't in the container, or a Containers.ItemTaking handler refused it (asked with who as the
    // player meanwhile, Party.As). Containers.ItemTaken runs; who null: it is only taken out, nobody asked.
    public bool TakeAs(Character who, Item item)
    {
        if (Simulation.Refuses("Container.TakeAs") || item == null || Items_ == null || !Items_.z2().Contains(item.Game)) return false;
        if (who != null && Containers.ItemTaking.Any)
        {
            var e = new ItemTake { Container = this, Item = item, Character = who };
            Party.As(who, () => Containers.ItemTaking.Run(h => h(e)));
            if (e.Cancelled) return false;
        }
        if (!Items_.z5(item.Game)) return false;
        var body = who == null ? null : who.Entity as c5x;
        var taker = body == null ? null : body.GetAspect<amc>();
        if (taker != null) try { ((csy)Game).kl(Items_, item.Game, taker); } catch (Exception ex) { Log.Warn("containers: taking for " + who.Name + ": " + ex.Message); }
        return true;
    }
    // Puts an item in, as dragging it in from who's bag does (take it out of the bag first): with who, the container's
    // own "put" handler runs with them as the one putting (an owned container's reaction; ItemPut). Returns the
    // container's item that holds it now, as Inventory.Put (merge true: a stackable item joins its stacks there, and
    // the Item passed in is in no container; merge false or an item that doesn't stack: the item itself). Null: no
    // item, no container, or refused (Simulation).
    public Item Put(Item item, Character who = null, bool merge = true)
    {
        if (Simulation.Refuses("Container.Put") || item == null || Items_ == null) return null;
        var held = Inventory.PutInto(Items_, item.Game, merge);
        var body = who == null ? null : who.Entity as c5x;
        var putter = body == null ? null : body.GetAspect<amc>();
        if (putter != null) try { ((csy)Game).kk(Items_, item.Game, putter); } catch (Exception ex) { Log.Warn("containers: putting for " + who.Name + ": " + ex.Message); }
        return held == null ? null : new Item(held);
    }
    // Replaces everything in it with these items (a copy showing another game's container: Simulation.Apply). An open
    // loot window on it follows (its item grid listens to the container's adds and removes).
    public bool SetItems(IEnumerable<Item> items)
    {
        if (Simulation.Refuses("Container.SetItems") || items == null || Items_ == null) return false;
        foreach (var i in Items_.z2().ToList()) Items_.z5(i);
        foreach (var i in items) Items_.z3(i.Game, false);
        return true;
    }
    // The game's loot window on it, for the player, as opening it shows it: the same window, its Take all, dragging
    // items in and out (ItemTaking, ItemTaken, ItemPut). Nothing else of opening happens: no walk, no use, its lock and
    // owners aren't asked, Searched stays as it was. False: no player or HUD, or the game's window call failed (logged).
    public bool ShowWindow()
    {
        var p = World.Player;
        if (p == null || !Hud.Exists) return false;
        if (Shown == this) return true;
        return ContainerWindow.Toggle(Game, (c5x)p.Entity);
    }
    // The container the game's loot window shows now (null: none).
    public static Container Shown { get { var c = ContainerWindow.Current(); return c == null ? null : new Container(c); } }
    // Closes the game's loot window, if it shows a container (nothing happens otherwise).
    public static void CloseWindow() { if (Shown != null) { var screen = bpo.GetService<ps>(); if (screen != null) screen.am9(); } }
    // Where it stands on the map (map coordinates, as MapObject.MapPosition).
    public Microsoft.Xna.Framework.Vector3 Position { get { return Entities.MapPosition(Game.a8()); } }
    // Its shown name (the hover label, e.g. "Locker").
    public string Name { get { return Entities.Name(Game.a8()); } }
    // The area it's in (null if not placed).
    public Area Area { get { return Area.Of(Entities.AreaOf(Game.a8())); } }
    // Opens it for the player now, as a click on it would after walking there (its lock and the game's checks
    // are skipped; owners still notice a theft). Containers.Opening and Opened run. False: no player; true otherwise,
    // even when an Opening handler cancelled it.
    public bool Open() { var p = World.Player; return p != null && Game.a((c5x)p.Entity, null, true, true); }
    // Someone owns it: taking from it (and, for some, opening it) is theft if you aren't an owner (it has owners
    // and a protection mode).
    public bool IsOwned { get { return Game.ContainerProtectionMode != ctz.a && Game.a8().GetAspect<c3g>() != null; } }
    // Whether who counts as one of its owners. True for anyone (even null) when it has no
    // ownership at all; otherwise false for null.
    public bool IsOwner(Character who)
    {
        var o = Game.a8().GetAspect<c3g>();
        var data = who == null ? null : ((c5x)who.Entity).GetAspect<amc>();
        return o == null || (data != null && data.aa() != null && o.a(data.aa()));
    }
    // Who would turn hostile if thief took from it now, by the game's rule: protectors (by id or faction) in the area
    // who can see the thief; for zone- or faction-wide protection, every protector in the zone (seen or not).
    public IList<Character> Witnesses(Character thief) { return IsOwned && !IsOwner(thief) ? Ownership.Witnesses(Game.a8(), thief) : new List<Character>(); }
    // Its lock (null: none).
    public ObjectLock Lock { get { var l = Game.a8().GetAspect<d2b>(); return l == null ? null : new ObjectLock(l); } }
}

// Loot just rolled for a container or a character (once per entity per game). Add or remove stock items.
public sealed class LootTarget
{ internal LootTarget() { }
    internal dbi Bag;
    // The entity's container (null: it has none). When Character is set too, the loot went into the character's bag.
    public Container Container { get; internal set; }
    // The character whose bag was rolled for (null: not a character; the loot went into Container).
    public Character Character { get; internal set; }
    // The items this roll put in (what wasn't there before it).
    public IList<Item> Added { get; internal set; }
    // A copy of the list of everything in the bag or container now, rolled or not.
    public IList<Item> Items { get { return Bag.z2().Select(i => new Item(i)).ToList(); } }
    // Adds a stock item by path, marked lootable and stealable. False: unknown path or stacks below 1.
    public bool Add(string path, int stacks = 1) { return Containers.AddTo(Bag, path, stacks); }
    // Takes an item out of the bag or container. False: it isn't there.
    public bool Remove(Item item) { return item != null && Bag.z5(item.Game); }
}

// What opens a lock: lockpicking (Mechanical) or hacking (Electronic).
public enum LockKind { Mechanical = 0, Electronic = 1 }

// A lock on a door or container: its kind, difficulty, key and whether it is locked or guarded (Container.Lock,
// Door.Lock, WorldObject.Lock). Named ObjectLock: .NET 9+ has System.Threading.Lock, which a mod may import too.
public sealed class ObjectLock
{
    internal readonly d2b Game;
    // Two wrappers of the same game object are equal (Works makes a new one on each call): fine as dictionary keys.
    public override bool Equals(object obj) { var o = obj as ObjectLock; return o != null && ReferenceEquals(o.Game, Game); }
    public override int GetHashCode() { return Game == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Game); }
    public static bool operator ==(ObjectLock a, ObjectLock b) { return ReferenceEquals(a, b) || (!ReferenceEquals(a, null) && a.Equals(b)); }
    public static bool operator !=(ObjectLock a, ObjectLock b) { return !(a == b); }
    internal ObjectLock(d2b l) { Game = l; }
    // Locked now (false: open to anyone).
    public bool IsLocked { get { return Game.n(); } }
    // Locks or unlocks it as it is, without a key or a pick: no sound, no owners asked, none of the map's actions for a
    // key's lock or unlock or for a pick; the map's actions for "the lock's state changed" run, as they do whenever
    // the game changes it. In a copy of another game (Simulation.IsMirror, inside
    // Simulation.Apply: the copy following its original) only the state is set and no action runs: they ran in the
    // real game, and what they changed there reaches the copy as everything else does. False: refused in a copy
    // outside Simulation.Apply.
    public bool SetLocked(bool locked)
    {
        if (Simulation.Refuses("ObjectLock.SetLocked")) return false;
        if (Simulation.IsMirror && LockedField != null) LockedField.SetValue(Game, locked);
        else Game.e(locked);
        return true;
    }
    // d2b's "locked" (its setter e(bool) also runs the lock's state-changed actions, LEA:LPCJ).
    static readonly System.Reflection.FieldInfo LockedField = FindLocked();
    static System.Reflection.FieldInfo FindLocked()
    {
        var f = typeof(d2b).GetField("a", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
        if (f != null && f.FieldType == typeof(bool)) return f;
        Log.Write("locks: the lock's state field wasn't found: a copy's locks are set with the game's setter (its state-changed actions run there too)");
        return null;
    }
    // What opens it: lockpicking (Mechanical) or hacking (Electronic).
    public LockKind Kind { get { return Game.j() == LockType.Mechanical ? LockKind.Mechanical : LockKind.Electronic; } }
    // The skill it needs (lockpicking or hacking).
    public int Difficulty { get { return Game.p(); } }
    // False: only a key opens it.
    public bool Pickable { get { return Game.e(); } }
    // The code of the key item that opens it (null or empty: no key does).
    public string KeyCode { get { return Game.g(); } }
    // The door or container it is on.
    public MapObject Entity { get { return new MapObject(Game.a8()); } }
    // Picking or hacking it provokes its owners (its protection mode isn't none and someone owns the door or
    // container); Witnesses: who would turn hostile now.
    public bool Guarded { get { return Game.o() != d1c.a && Game.a8().GetAspect<c3g>() != null; } }
    // Who would turn hostile if thief picked or hacked it now, by the same rule as Container.Witnesses (empty: not
    // Guarded, or thief is an owner).
    public IList<Character> Witnesses(Character thief) { return Guarded ? Ownership.Witnesses(Game.a8(), thief) : new List<Character>(); }
    // A pick (mechanical) or hack (electronic) attempt by a character with its own skill and no tool, through the
    // game's check (Locks.ModifyAttempt applies). True if it opened, or was not locked. The game's XP and messages
    // for picking with a tool are not given; guards who see it may turn hostile, as with a real pick.
    public bool TryPick(Character who)
    {
        if (who == null || !IsLocked) return !IsLocked;
        var a = ((c5x)who.Entity).GetAspect<amc>();
        return a != null && Game.a(a, Game.j(), 0) == c9b.a;
    }
}

// Arguments of Locks.ModifyAttempt: a pick or hack about to be checked (change the odds with Bonus, or decide with
// Force). Locks.Attempted gets a LockResult instead, which can't be changed.
public sealed class LockAttempt
{ internal LockAttempt() { }
    // The lock being picked or hacked.
    public ObjectLock Lock { get; internal set; }
    // Who is trying (null: the game's attempt had no character).
    public Character Character { get; internal set; }
    // Picking (Mechanical) or hacking (Electronic): what is tried, which may not be the lock's own Kind.
    public LockKind Kind { get; internal set; }
    // The character's lockpicking or hacking, with bonuses (Character.Skill; 0 without a character).
    public int Skill { get; internal set; }
    // The tool's bonus as the game passes it to the check (0 for ObjectLock.TryPick).
    public int ToolBonus { get; internal set; }
    // Added to Skill + ToolBonus for this attempt (the lock itself stays as saved).
    public int Bonus { get; set; }
    // null: the game decides; true: it passes the skill check (the game's earlier refusals still stand: a lock only a
    // key opens, the other kind of attempt, an electronic lock's own check); false: it fails, as for too little skill.
    public bool? Force { get; set; }
}

// Arguments of Locks.Attempted: a pick or hack after the game's check: whether it opened, and what went into it (as
// the ModifyAttempt handlers left it). Read-only: the attempt is over.
public sealed class LockResult
{ internal LockResult() { }
    // The lock that was picked or hacked.
    public ObjectLock Lock { get; internal set; }
    // Who tried (null: the game's attempt had no character).
    public Character Character { get; internal set; }
    // Picking (Mechanical) or hacking (Electronic): what was tried.
    public LockKind Kind { get; internal set; }
    // The character's lockpicking or hacking, with bonuses (0 without a character).
    public int Skill { get; internal set; }
    // The tool's bonus as the game passed it to the check (0 for ObjectLock.TryPick).
    public int ToolBonus { get; internal set; }
    // What the ModifyAttempt handlers added (LockAttempt.Bonus; not applied when Forced decided).
    public int Bonus { get; internal set; }
    // What the ModifyAttempt handlers decided (LockAttempt.Force): null, the game's check decided.
    public bool? Forced { get; internal set; }
    // Whether it opened.
    public bool Success { get; internal set; }
    // How the game's check ended: opened, or why not (the game tells the player each in its own words: "Insufficient
    // skill.", "This lock cannot be disabled."...). Success is Outcome == LockOutcome.Opened.
    public LockOutcome Outcome { get; internal set; }
}

// How a pick or hack ended (LockResult.Outcome), in the order the game checks: the wrong tool for the lock, an
// electronic lock without power, not locked, a lock only a key opens, then the skill check.
public enum LockOutcome
{
    // It opened: the skill (with the tool's bonus) was enough.
    Opened = 0,
    // Too little skill for the lock's difficulty (the game's "Insufficient skill.").
    TooDifficult = 1,
    // A lock only a key opens (ObjectLock.Pickable false; the game's "This lock cannot be disabled.").
    NotPickable = 2,
    // It wasn't locked (the game's "It's already unlocked.").
    NotLocked = 3,
    // A pick on an electronic lock, or a hack on a mechanical one (LockResult.Kind isn't the lock's Kind).
    WrongKind = 4,
    // An electronic lock whose door or container isn't powered (the game's "No power").
    NoPower = 5,
    // The game's attempt had no character with a sheet (LockResult.Character may be null).
    NoCharacter = 6,
}

// Lockpicking and hacking: ModifyAttempt changes the odds or decides an attempt, Attempted reports it.
public static class Locks
{
    // A pick or hack was attempted (after ModifyAttempt and the game's check): LockResult.Success is whether it opened.
    public static readonly Hook<Action<LockResult>> Attempted = new Hook<Action<LockResult>>("Locks.Attempted");

    // Before a pick or hack: change the odds (Bonus) or decide (Force).
    public static readonly Hook<Action<LockAttempt>> ModifyAttempt = new Hook<Action<LockAttempt>>("Locks.ModifyAttempt");
}

// Arguments of Containers.Opened: a container that was opened.
public sealed class ContainerOpened
{
    internal ContainerOpened() { }
    // The container.
    public Container Container { get; internal set; }
    // Who opened it (null: the game named no opener).
    public Character Character { get; internal set; }
    // True the first time it is opened (it wasn't Searched before).
    public bool FirstTime { get; internal set; }
}
// Arguments of Containers.ItemTaken and ItemPut: an item that went out of or into a container.
public sealed class ContainerItem
{
    internal ContainerItem() { }
    // The container.
    public Container Container { get; internal set; }
    // The item.
    public Item Item { get; internal set; }
    // Who took or put it (the player when the game names no character).
    public Character Character { get; internal set; }
}

// Containers: opening them and taking or putting items (the events), loot bags on the ground (dropping an item where
// a character stands, a bag on a tile with a given id).
public static class Containers
{
    // Someone is about to open a container (ContainerOpen: the container, who; Cancel: it stays shut).
    public static readonly Hook<Action<ContainerOpen>> Opening = new Hook<Action<ContainerOpen>>("Containers.Opening");
    // A container was opened: ContainerOpened.Container, Character (null: the game named no opener) and FirstTime.
    public static readonly Hook<Action<ContainerOpened>> Opened = new Hook<Action<ContainerOpened>>("Containers.Opened");
    // An item is about to be taken from a container (ItemTake: the container, the item, who; Cancel(): it stays; in
    // "Take all" the rest stay too). Asked for: the player's loot window (and its Take all), Container.TakeAs.
    public static readonly Hook<Action<ItemTake>> ItemTaking = new Hook<Action<ItemTake>>("Containers.ItemTaking");
    // An item was taken from a container (the loot window, Container.TakeAs): ContainerItem.Container, Item, and
    // Character, who took it (the player when the game names no character).
    public static readonly Hook<Action<ContainerItem>> ItemTaken = new Hook<Action<ContainerItem>>("Containers.ItemTaken");
    // An item was put into a container (dragged in from a bag in its loot window, Container.Put with who): ContainerItem.Container, Item,
    // Character.
    public static readonly Hook<Action<ContainerItem>> ItemPut = new Hook<Action<ContainerItem>>("Containers.ItemPut");

    // Drops an item on the ground where who stands, as dragging it out of the inventory does: into
    // the tile's loot bag, made if there's none ("DroppedItem"; a flotsam crate on water, without its waves). Take it
    // out of the bag first. Null: who or item null, no place for it (who isn't in an area), or a copy of another game
    // (Simulation.IsMirror) outside Simulation.Apply.
    public static Container DropOnGround(Character who, Item item)
    {
        if (Simulation.Refuses("Containers.DropOnGround") || who == null || item == null) return null;
        var tile = TileOf(who);
        if (tile == null) return null;
        var bag = et5.a(tile, aw1.d(tile) ? "FlotsomLootCrateBase" : "DroppedItem", new List<coh> { item.Game }, false, false, false);
        var c = bag == null ? null : bag.GetAspect<bim>() as c7j;
        return c == null ? null : new Container(c);
    }
    // A loot bag on a tile of the player's area with that id: a copy of another game's (Simulation.Apply). One already
    // there is given that id. It looks as a drop there does (a bag; a flotsam crate on water), whatever made the original.
    public static Container LootBagAt(int x, int y, string entityId)
    {
        Guid id;
        if (Simulation.Refuses("Containers.LootBagAt") || !Guid.TryParse(entityId ?? "", out id)) return null;
        var p = World.Player; var body = p == null ? null : p.Entity;
        var tile = body == null || body.Area == null ? null : body.Area.b(x, y);
        if (tile == null) return null;
        var bag = et5.a(tile, aw1.d(tile) ? "FlotsomLootCrateBase" : "DroppedItem", new List<coh>(), false, true, true);
        if (bag == null) return null;
        bag.i(id);
        var c = bag.GetAspect<bim>() as c7j;
        return c == null ? null : new Container(c);
    }
    static ak1 TileOf(Character who)
    {
        var body = who.Entity; if (body == null || body.Area == null) return null;
        var at = body.aj();
        return body.Area.b((int)at.X, (int)at.Y);
    }

    internal static bool AddTo(dbi bag, string path, int stacks)
    {
        if (bag == null || stacks <= 0) return false;
        var item = ez2.a(path);
        if (item == null) return false;
        item.Stacks = stacks;
        item.Lootable = true; item.Stealable = true;
        bag.z3(item);
        return true;
    }
}

// The game's ownership rule (c3g): owners never provoke; protectors by id (g()) or faction (d()) do, in mode c2n.b
// only those in the thief's area whose vision (bm6.b(thief, false)) sees the thief. c3g.a(amc) is not a check (it
// provokes); the owner test is c3g.a(efk).
static class Ownership
{
    internal static IList<Character> Witnesses(c5x entity, Character thief)
    {
        var result = new List<Character>();
        var o = entity == null ? null : entity.GetAspect<c3g>();
        var thiefData = thief == null ? null : ((c5x)thief.Entity).GetAspect<amc>();
        if (o == null || thiefData == null || thiefData.aa() == null || o.a(thiefData.aa())) return result;
        bool needSight = o.a() == c2n.b;
        foreach (var c in World.Characters)
        {
            if (c == thief || c.IsPlayer) continue;
            var e = (c5x)c.Entity;
            var d = e.GetAspect<amc>() == null ? null : e.GetAspect<amc>().aa();
            if (d == null || !(o.g().Contains(d.Id ?? "") || o.d().Contains(d.FactionId ?? ""))) continue;
            var eyes = needSight ? e.GetAspect<bm6>() : null;     // e.t.b: a field/method name clash
            if (needSight && (e.Area != thief.Entity.Area || eyes == null || !eyes.b(thiefData, false))) continue;
            result.Add(c);
        }
        return result;
    }
}

// The game's loot window (dka.a(opener, container): opens it, or closes it when it already shows that container; its
// controller aiq, a() the container it shows).
static class ContainerWindow
{
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly MethodInfo Open = typeof(dka).GetMethod("a", Inst, null, new[] { typeof(c5x), typeof(c7j) }, null);
    static readonly FieldInfo Controller = typeof(dka).GetFields(Inst).FirstOrDefault(f => f.FieldType == typeof(aiq));
    static aiq Of() { var d = bpo.GetService<ps>() as dka; return d == null || Controller == null ? null : (aiq)Controller.GetValue(d); }
    internal static c7j Current() { var a = Of(); return a == null || !a.j() ? null : a.a() as c7j; }
    internal static bool Toggle(c7j box, c5x opener = null)
    {
        var d = bpo.GetService<ps>() as dka;
        if (d == null || Open == null) return false;
        if (opener == null) { var p = World.Player; if (p == null) return false; opener = (c5x)p.Entity; }
        try { Open.Invoke(d, new object[] { opener, box }); return true; }
        catch (Exception ex) { Log.Warn("containers: the loot window: " + (ex.InnerException ?? ex).Message); return false; }
    }
}

static class ContainerHooks
{
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(ContainerHooks).GetMethod(n, any));
        harmony.Patch(typeof(c7j).GetMethod("mz", any, null, new[] { typeof(c5x), typeof(string) }, null), prefix: m("OpenBefore"), postfix: m("Opened"));
        harmony.Patch(typeof(c7j).GetMethod("kl", any, null, new[] { typeof(dbi), typeof(coh), typeof(object) }, null), postfix: m("Taken"));
        harmony.Patch(typeof(c7j).GetMethod("kk", any, null, new[] { typeof(dbi), typeof(coh), typeof(object) }, null), postfix: m("Put"));
        harmony.Patch(typeof(ery).GetMethod("mx", any, null, Type.EmptyTypes, null), prefix: m("RollBefore"), postfix: m("Rolled"));
        harmony.Patch(typeof(d2b).GetMethod("a", any, null, new[] { typeof(amc), typeof(LockType), typeof(int) }, null), prefix: m("LockBefore"), postfix: m("LockAfter"));
    }

    static void OpenBefore(c7j __instance, out bool __state) { try { __state = !__instance.Inspected; } catch (Exception ex_) { PatchGuard.Failed("Containers.OpenBefore", ex_); __state = default(bool); }
    }
    static void Opened(c7j __instance, c5x __0, bool __state, bool __runOriginal)
    {
        if (!Containers.Opened.Any || !__runOriginal) return;     // a Containers.Opening handler cancelled: nothing opened
        try { var c = new Container(__instance); var who = __0 == null ? null : Character.Of(__0); var e = new ContainerOpened { Container = c, Character = who, FirstTime = __state }; Containers.Opened.Run(h => h(e)); }
        catch (Exception ex) { Log.Warn("containers: " + ex.Message); }
    }

    static void Taken(c7j __instance, coh __1, object __2)
    {
        if (!Containers.ItemTaken.Any || __1 == null) return;
        try
        {
            var taker = __2 is amc ? Character.Of(((amc)__2).a8()) : World.Player;
            var c = new Container(__instance); var item = new Item(__1);
            var e = new ContainerItem { Container = c, Item = item, Character = taker };
            Containers.ItemTaken.Run(h => h(e));
        }
        catch (Exception ex) { Log.Warn("containers: " + ex.Message); }
    }

    static void Put(c7j __instance, coh __1, object __2)
    {
        if (!Containers.ItemPut.Any || __1 == null) return;
        try
        {
            var who = __2 is amc ? Character.Of(((amc)__2).a8()) : World.Player;
            var c = new Container(__instance); var item = new Item(__1);
            var e = new ContainerItem { Container = c, Item = item, Character = who };
            Containers.ItemPut.Run(h => h(e));
        }
        catch (Exception ex) { Log.Warn("containers: " + ex.Message); }
    }

    // ery.mx: rolls once (its flag a() turns true); the target is the character's bag or the container's items.
    static void RollBefore(ery __instance, out HashSet<coh> __state)
    { try {
        __state = null;
        if (!Loot.Generated.Any || __instance.a()) return;
        var bag = Target(__instance);
        if (bag != null) __state = new HashSet<coh>(bag.z2());
    } catch (Exception ex_) { PatchGuard.Failed("Containers.RollBefore", ex_); __state = default(HashSet<coh>); }
    }

    static void Rolled(ery __instance, HashSet<coh> __state)
    {
        if (__state == null || !__instance.a()) return;
        try
        {
            var bag = Target(__instance);
            if (bag == null) return;
            var e = __instance.a8();
            var amc = e.GetAspect<amc>();
            var c7 = e.GetAspect<bim>() as c7j;
            var t = new LootTarget
            {
                Bag = bag,
                Character = amc != null && amc.aa() != null ? Character.Of(e) : null,
                Container = c7 != null ? new Container(c7) : null,
                Added = bag.z2().Where(i => !__state.Contains(i)).Select(i => new Item(i)).ToList(),
            };
            Loot.Generated.Run(h => h(t));
        }
        catch (Exception ex) { Log.Warn("loot: " + ex.Message); }
    }

    static dbi Target(ery g)
    {
        var e = g.a8();
        if (e == null) return null;
        var amc = e.GetAspect<amc>();
        if (amc != null && amc.aa() != null) return amc.aa().Bag;
        var c7 = e.GetAspect<bim>() as c7j;
        return c7 == null ? null : c7.ItemContainer;     // furniture's spawned corpses (czz) are left out
    }

    static bool LockBefore(d2b __instance, amc __0, LockType __1, ref int __2, ref c9b __result, out LockAttempt __state)
    {
        __state = null;
        if (!Locks.ModifyAttempt.Any && !Locks.Attempted.Any) return true;
        try
        {
            var who = __0 == null ? null : Character.Of(__0.a8());
            var kind = __1 == LockType.Mechanical ? LockKind.Mechanical : LockKind.Electronic;
            var a = new LockAttempt { Lock = new ObjectLock(__instance), Character = who, Kind = kind, ToolBonus = __2, Skill = who == null ? 0 : who.Skill(kind == LockKind.Mechanical ? "Lockpicking" : "Hacking") };
            Locks.ModifyAttempt.Run(h => h(a));
            __state = a;
            if (a.Force == false) { __result = c9b.b; return false; }     // "insufficient skill", as the game says
            if (a.Force == true) __2 += 100000;
            else __2 += a.Bonus;
        }
        catch (Exception ex) { Log.Warn("locks: " + ex.Message); }
        return true;
    }

    // The game's result of a lock attempt (c9b: a opened, b skill, c not pickable, d not locked, e the other kind of
    // lock, g no power, h no character; f is the key's "the door is open", never an attempt's).
    static LockOutcome OutcomeOf(c9b r)
    {
        return r == c9b.a ? LockOutcome.Opened : r == c9b.c ? LockOutcome.NotPickable : r == c9b.d ? LockOutcome.NotLocked : r == c9b.e ? LockOutcome.WrongKind
            : r == c9b.g ? LockOutcome.NoPower : r == c9b.h ? LockOutcome.NoCharacter : LockOutcome.TooDifficult;
    }

    static void LockAfter(c9b __result, LockAttempt __state)
    {
        if (__state == null || !Locks.Attempted.Any) return;
        var a = __state;
        var r = new LockResult { Lock = a.Lock, Character = a.Character, Kind = a.Kind, Skill = a.Skill, ToolBonus = a.ToolBonus, Bonus = a.Bonus, Forced = a.Force, Success = __result == c9b.a, Outcome = OutcomeOf(__result) };
        try { Locks.Attempted.Run(h => h(r)); } catch (Exception ex) { Log.Warn("locks: " + ex.Message); }
    }
}
}
