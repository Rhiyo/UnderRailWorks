// UnderRailWorks: what merchants sell and what loot rolls, as data. The game's side (measured from its code;
// research notes, not in the repo: items-stores.md):
// - A merchant (dvp) reads its store file afresh every time it checks its stock (dvp.aqc: c8j.a(name) -> p9) and when
//   it reads the store's trade rules (dvp.b). The file's shipments (d6w) each have a name, fixed items (dcw), random
//   items (a loot table, c9y, rolled at delivery), a condition, an expansion it needs, "unique" (delivered once per
//   game, kept through restocks) and "clears old stock". p9.a delivers each shipment whose name the merchant hasn't
//   noted yet; a restock forgets the names of shipments that aren't unique. Stores.Loading edits that fresh copy:
//   Works' own shipments (Stores.AddRestock / AddOnce) come from Works' handler there. Only the delivered items (stock
//   types) and the shipment's name (a string) are saved; the stock game ignores a name it doesn't know.
// - Loot rolls once per container or character (ery.mx -> the loot table's c9y.c() list, then durability and NPC
//   equipping per item, then into the bag). Loot.Rolling edits that list, so the game still applies durability and
//   equips NPCs; the table itself is never touched. Loot.Add's rules are Works' handler on it.
//   Stores.AddRestock(this, "bigbret", "consumables\\medicine\\bandage", 5);
//   Loot.Add(this, r => r.Character != null && r.Character.Name.Contains("Rathound"), "components\\scraps\\fabricscraps", 0.5, 2);
//   Loot.Rolling.Add(this, r => { if (r.Character != null) r.Add("weapons\\boningknife", 1, LootEquip.Primary); });
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TimelapseVertigo.Generators.Items;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Items mods add to merchants' stores: once per game, or at every restock (intent-level, built on Loading), and
    // the store's shipments themselves as the game reads them (Loading). Merchant.SetStock / AddToStock /
    // RemoveFromStock change one merchant's stock now instead (what's on its shelf until its next restock).
    public static class Stores
    {
        // A merchant's store file as the game reads it, before the game uses it: at every read, not only at a
        // restock. The game reads it at each stock check (when trade with the merchant opens, when a dialog
        // asks what it has in stock, when a script restocks it, when a merchant is set up) and once for its trade
        // rules (what it buys, its prices; the merchant keeps that copy, unsaved, until it is next loaded from a save
        // or its zone). Each read is a fresh copy, so a change here lasts for that read. Add, remove or change its
        // shipments; StoreLoad.Store says which store. A stock check delivers from them only when the store's restock
        // time has passed (or a script forces it): the shipments not yet delivered whose conditions hold. Works'
        // shipments from AddRestock / AddOnce are in the list already (Works' handler runs first).
        public static readonly Hook<Action<StoreLoad>> Loading = new Hook<Action<StoreLoad>>("Stores.Loading");

        // Delivered at every restock of the store (its file name under data/rules/stores, e.g. "bigbret"; any case).
        // count below 1 counts as 1; an unknown item path is logged and skipped at each read of the store. A shipment named
        // "works:<mod id>:<path>" (both lower case, the path with '\') added from Works' handler on Stores.Loading. Throws ArgumentNullException without a mod.
        public static void AddRestock(WorksMod mod, string store, string itemPath, int count = 1) { if (mod == null) throw new ArgumentNullException("mod"); StoreHooks.Add(mod.Id, store, itemPath, count, false); }
        // Delivered once per game, kept through restocks; otherwise as AddRestock (named "works:<mod id>:<path>:once",
        // as AddRestock's: the save notes it delivered by that name, so the same item from the same mod isn't delivered
        // again however the path or the mod id's case is written later).
        public static void AddOnce(WorksMod mod, string store, string itemPath, int count = 1) { if (mod == null) throw new ArgumentNullException("mod"); StoreHooks.Add(mod.Id, store, itemPath, count, true); }
    }

    // A store's file as read for one merchant (Stores.Loading): its shipments, to add to, remove or change.
    public sealed class StoreLoad
    { internal StoreLoad() { }
        internal p9 Game;
        // The store's name (its file under data/rules/stores, e.g. "bigbret"), as the merchant names it.
        public string Store { get; internal set; }
        // Its shipments now, in the file's order (a copy of the list; each one is live).
        public IList<StoreShipment> Shipments { get { return Game.b().Where(d => d != null).Select(d => new StoreShipment(d)).ToList(); } }
        // Adds a shipment with one stock item: name it uniquely, starting with your mod id ("mymod.rare_rifle"; the
        // merchant notes delivered shipments by name, in the save, so a name another mod or the game uses means one of
        // them is never delivered; a stock game ignores a name it doesn't know). once: delivered once per game and kept through restocks
        // (else delivered again at every restock). Null: unknown, empty or null item path, or no name. StoreShipment.AddItem adds more.
        public StoreShipment Add(string name, string itemPath, int count = 1, bool once = false)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(itemPath)) return null;
            var item = ez2.a(itemPath);
            if (item == null) return null;
            item.Stacks = Math.Max(1, count);
            var box = new dcw();
            box.z3(item, false);
            var d = new d6w();
            d.a(name);
            d.a(box);
            d.a(once);     // unique: kept through restocks, never delivered again
            Game.b().Add(d);
            return new StoreShipment(d);
        }
        // Takes a shipment out of this read (nothing is delivered from it). False: it isn't in the list.
        public bool Remove(StoreShipment shipment) { return shipment != null && Game.b().Remove(shipment.Game); }
    }

    // One shipment of a store (Stores.Loading): its name, fixed items, and whether it also rolls random ones.
    public sealed class StoreShipment
    {
        internal readonly d6w Game;
        internal StoreShipment(d6w d) { Game = d; }
        // Its name: what the merchant notes as delivered (and what the save keeps).
        public string Name { get { return Game.d(); } }
        // Its fixed items (a copy of the list; the items are the ones delivered). Random items aren't listed: they are
        // rolled when it is delivered (HasRandomItems).
        public IList<Item> Items { get { return Game.i() == null ? new List<Item>() : Game.i().z2().Select(i => new Item(i)).ToList(); } }
        // It also rolls items from a loot table when delivered (not listed in Items; RemoveRandomItems drops them).
        public bool HasRandomItems { get { return Game.g() != null; } }
        // Delivered once per game and kept through restocks (the game's "unique").
        public bool Once { get { return Game.a(); } set { Game.a(value); } }
        // Delivering it clears the merchant's old stock first (a restock).
        public bool ClearsStock { get { return Game.b(); } }
        // It is only delivered while a condition holds (the store file's; Works can't read it).
        public bool HasCondition { get { return Game.h() != null; } }
        // Adds a stock item by path to its fixed items. False: unknown, empty or null path.
        public bool AddItem(string itemPath, int count = 1)
        {
            if (string.IsNullOrEmpty(itemPath)) return false;
            var item = ez2.a(itemPath);
            if (item == null) return false;
            item.Stacks = Math.Max(1, count);
            if (Game.i() == null) Game.a(new dcw());
            Game.i().z3(item, false);
            return true;
        }
        // Takes one of its fixed items out (one from Items). False: it isn't there.
        public bool RemoveItem(Item item) { return item != null && Game.i() != null && Game.i().z5(item.Game); }
        // Drops its random items (its loot table) for this read: only the fixed ones are delivered.
        public void RemoveRandomItems() { Game.a((c9y)null); }
        // Its name, "(once)", and its fixed items.
        public override string ToString() { return Name + (Once ? " (once)" : "") + ": " + string.Join(", ", Items.Select(i => i.ToString())) + (HasRandomItems ? " + random" : ""); }
    }

    // How a rolled item goes to a character (LootRoll.Add); the game's own modes. Only for characters: a container
    // gets the item in it.
    public enum LootEquip
    {
        // Into the bag.
        None = 0,
        // Equipped: a weapon in the primary weapon slot, other gear in its slot, a usable item in a quick slot (what was
        // there goes into the bag).
        Primary = 1,
        // As Primary, but a weapon goes in the secondary weapon slot.
        Secondary = 2,
        // Equipped only into a free slot (a weapon: primary, else secondary); otherwise into the bag. Usable items
        // still take a quick slot.
        FreeSlot = 3,
    }

    // Loot rolled for one character or container, before the game puts it in (Loot.Rolling): add or remove items.
    public sealed class LootRoll
    { internal LootRoll() { }
        internal List<bmd> List;
        // The character being rolled for (null: a container).
        public Character Character { get; internal set; }
        // The entity's container (null: it has none). When Character is set too, the loot goes into the character's bag.
        public Container Container { get; internal set; }
        // The rolled items, in order (a copy of the list; each item is live: changes reach the bag).
        public IList<Item> Items { get { return List.Where(b => b.Item != null).Select(b => new Item(b.Item)).ToList(); } }
        // Adds a stock item by path to the roll, marked lootable and stealable. The game then gives it durability, as
        // every rolled item, and for a character equips it as equip says. False: unknown, empty or null path, or stacks below 1.
        public bool Add(string itemPath, int stacks = 1, LootEquip equip = LootEquip.None)
        {
            if (stacks < 1 || string.IsNullOrEmpty(itemPath)) return false;
            var item = ez2.a(itemPath);
            if (item == null) return false;
            item.Stacks = stacks;
            item.Lootable = true; item.Stealable = true;
            List.Add(new bmd(item, (AutoEquipMode)(int)equip));
            return true;
        }
        // Takes a rolled item out of the roll (one from Items): it never reaches the bag. False: it isn't in the roll.
        public bool Remove(Item item) { return item != null && List.RemoveAll(b => ReferenceEquals(b.Item, item.Game)) > 0; }
    }

    // Items mods add to loot when it is rolled for a character or a container.
    public static class Loot
    {
        // Loot is being rolled for a container or a character (once per entity per game, at its first appearance): the
        // game's table has rolled, and the game is about to give each item durability, equip a character's and put
        // the rest in. Add or remove items in the roll. Works' rules from Loot.Add are added first (Works' handler).
        // Only where the game rolls a loot table (an entity without one has no roll). Loot.Generated runs after.
        public static readonly Hook<Action<LootRoll>> Rolling = new Hook<Action<LootRoll>>("Loot.Rolling");
        // Loot was just rolled for a container or a character (once per entity per game): add or remove items in the
        // bag or container (added items skip the durability roll and equipping; Loot.Rolling is before them).
        public static readonly Hook<Action<LootTarget>> Generated = new Hook<Action<LootTarget>>("Loot.Generated");

        // When loot is rolled for a character or a container (once each, at its first appearance) and where holds,
        // add count of the item with chance (0..1). where gets the roll (LootRoll: its Character, null for containers,
        // and Container, null for characters without one). Rolled with Works' own random numbers: the game's rolls stay as they were. Only where
        // the game rolls a loot table (an entity without one gets nothing); an unknown path is logged and skipped.
        // Intent-level: Works' handler on Loot.Rolling adds it (into the bag, not equipped). Taken back with Loot.Remove;
        // gone when the mod is reloaded or switched off. A where (or chance) that throws is reported as the mod's error
        // for that roll; the rule stays. Throws ArgumentNullException without a mod or where.
        public static void Add(WorksMod mod, Func<LootRoll, bool> where, string itemPath, double chance, int count = 1) { if (mod == null) throw new ArgumentNullException("mod"); if (where == null) throw new ArgumentNullException("where"); LootHooks.Use(); LootHooks.Rules.Add(new LootHooks.Rule { Mod = mod.Id, Where = where, Path = itemPath, Chance = chance, Count = count }); }
        // The same, with the chance worked out per roll (e.g. from a skill): 0..1, for the character or the container
        // (rolled at its first appearance, not at its death). Throws ArgumentNullException without a mod, where or chance.
        public static void Add(WorksMod mod, Func<LootRoll, bool> where, string itemPath, Func<LootRoll, double> chance, int count = 1) { if (mod == null) throw new ArgumentNullException("mod"); if (where == null) throw new ArgumentNullException("where"); if (chance == null) throw new ArgumentNullException("chance"); LootHooks.Use(); LootHooks.Rules.Add(new LootHooks.Rule { Mod = mod.Id, Where = where, Path = itemPath, ChanceOf = chance, Count = count }); }
        // Takes back the mod's rules added with that where (the same delegate), every item path. Nothing happens if
        // there are none.
        public static void Remove(WorksMod mod, Func<LootRoll, bool> where) { if (mod == null) throw new ArgumentNullException("mod"); LootHooks.Rules.RemoveAll(r => r.Mod == mod.Id && r.Where == where); }
    }
}

namespace UnderRailWorks.Internal
{
    static class StoreHooks
    {
        sealed class Entry { public string Mod, Path; public int Count; public bool Once; }
        static readonly Dictionary<string, List<Entry>> entries = new Dictionary<string, List<Entry>>(StringComparer.OrdinalIgnoreCase);

        internal static void Forget(string mod) { foreach (var l in entries.Values) l.RemoveAll(e => e.Mod == mod); }
        internal static void Add(string mod, string store, string path, int count, bool once)
        {
            Use();
            List<Entry> list;
            if (!entries.TryGetValue(store, out list)) entries[store] = list = new List<Entry>();
            list.Add(new Entry { Mod = mod, Path = path, Count = Math.Max(1, count), Once = once });
        }

        // c8j.a(store name) -> p9: the store definition read for this stock check (or trade rules).
        static void Read(string __0, p9 __result)
        {
            if (__result == null || __0 == null || !Stores.Loading.Any) return;
            try { var r = new StoreLoad { Game = __result, Store = __0 }; Stores.Loading.Run(h => h(r)); }
            catch (Exception ex) { Log.Warn("stores: " + ex.Message); }
        }

        // Works' handler on Stores.Loading: the shipments of Stores.AddRestock / AddOnce.
        internal static string ShipmentName(string mod, string path, bool once)
        {
            return "works:" + ModIds.Lower(mod) + ":" + (path ?? "").Trim().Replace('/', '\\').ToLowerInvariant() + (once ? ":once" : "");
        }

        static void AddShipments(StoreLoad r)
        {
            List<Entry> list;
            if (!entries.TryGetValue(r.Store, out list)) return;
            foreach (var e in list.ToList())
            {
                try
                {
                    // The shipment's name is saved as delivered: built from the lower-cased id and path, so a later spelling
                    // of either is the same shipment.
                    if (r.Add(ShipmentName(e.Mod, e.Path, e.Once), e.Path, e.Count, e.Once) == null) Log.Write("stores: " + e.Mod + ": no item " + e.Path);
                }
                catch (Exception ex) { ModErrors.Report(e.Mod, "store " + r.Store, ex); }
            }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            harmony.Patch(typeof(c8j).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string) }, null),
                postfix: new HarmonyLib.HarmonyMethod(typeof(StoreHooks).GetMethod("Read", BindingFlags.Static | BindingFlags.NonPublic)));
        }
        // Works' handler on Stores.Loading, added with the first AddRestock / AddOnce (not at install: with none,
        // the hook has no handler and the store read's patch returns at once; tools/smoketest/passthrough.sh).
        static bool handling;
        static void Use() { if (handling) return; handling = true; Stores.Loading.Add("UnderRailWorks", AddShipments, HookOrder.First); }
    }

    static class LootHooks
    {
        internal sealed class Rule { public string Mod, Path; public Func<LootRoll, bool> Where; public double Chance; public Func<LootRoll, double> ChanceOf; public int Count; }
        internal static readonly List<Rule> Rules = new List<Rule>();
        [ThreadStatic] static ery rolling;

        static void Before(ery __instance) { try { rolling = Loot.Rolling.Any && !__instance.a() ? __instance : null; } catch (Exception ex_) { PatchGuard.Failed("LootStores.Before", ex_); }
    }
        static void After() { rolling = null; }

        // c9y.c(): a loot table rolled. Only the entity's own table while ery.mx rolls it (not nested tables, stores
        // or scripts): mx then gives each item of this list durability, equips it or puts it in the bag.
        static void Rolled(c9y __instance, List<bmd> __result)
        {
            var g = rolling;
            if (g == null || __result == null || !ReferenceEquals(__instance, g.f())) return;
            rolling = null;     // once per entity
            try
            {
                var e = g.a8();
                if (e == null) return;
                var amc = e.GetAspect<amc>();
                var c7 = e.GetAspect<bim>() as c7j;
                var r = new LootRoll { List = __result, Character = amc != null && amc.aa() != null ? Character.Of(e) : null, Container = c7 == null ? null : new Container(c7) };
                Loot.Rolling.Run(h => h(r));
            }
            catch (Exception ex) { Log.Warn("loot: " + ex.Message); }
        }

        // Works' handler on Loot.Rolling: the rules of Loot.Add.
        static void AddRules(LootRoll roll)
        {
            if (Rules.Count == 0) return;
            var rng = new Random(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(roll) ^ Environment.TickCount);
            foreach (var r in Rules.ToList())
            {
                var was = ModScope.Current; ModScope.Current = r.Mod;
                try
                {
                    if (!r.Where(roll) || rng.NextDouble() >= (r.ChanceOf != null ? r.ChanceOf(roll) : r.Chance)) continue;
                    if (!roll.Add(r.Path, Math.Max(1, r.Count))) { Log.Write("loot: " + r.Mod + ": no item " + r.Path); continue; }
                    Log.Write("loot: " + r.Mod + " adds " + r.Path + " x" + r.Count + " to " + (roll.Character != null ? roll.Character.Name : "a container"));
                }
                catch (Exception ex) { ModErrors.Report(r.Mod, "loot " + r.Path, ex); }
                finally { ModScope.Current = was; }
            }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(LootHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(ery).GetMethod("mx", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null), prefix: m("Before"), finalizer: m("After"));
            harmony.Patch(typeof(c9y).GetMethod("c", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null), postfix: m("Rolled"));
        }
        // Works' handler on Loot.Rolling, added with the first Loot.Add (not at install: with no rule, the hook has no
        // handler and the roll's patches return at once; tools/smoketest/passthrough.sh).
        static bool handling;
        internal static void Use() { if (handling) return; handling = true; Loot.Rolling.Add("UnderRailWorks", AddRules, HookOrder.First); }
    }
}
