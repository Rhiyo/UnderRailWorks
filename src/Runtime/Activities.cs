// UnderRailWorks: the game clock and pause, using items, crafting, pickpocketing. The game's side (measured from its
// code; ~/UnderRailWorks-research/specs/clock-items-crafting.md):
// - Time: the game state (cyt) keeps two saved clocks: world time (p(), "Play time": un-paused zone time at the game's
//   speed, running in real time even in turn-based combat; merchant restocks and quest timers use it) and turn time
//   (o(): frozen in turn-based combat but for 5 s at the end of each player turn; out of combat a "turn" is 5 s).
//   d6f.a(object, c4i) runs once per un-paused frame with the frame's game time. ps.ak4(): paused (dialogs, the menu,
//   the character sheet...; not inventory, loot, barter or crafting).
// - Items are used through capabilities: cp.a(proxy, user, target) queues the action (all users, NPCs too); the
//   use is committed in dea.dt() of a consumable action (a62), the stack already taken.
// - A flare's throw (capability kh "ThrowFlare", action ekm): ekm.fr picks the landing tile (the aimed one, or one
//   near it when the throw scatters: awq.a with euf.c of the skill and distance) and queues one sequence (qy) on the
//   zone's action manager (cix.g9, rerouted through ActivityHooks.QueueFlare): throw sound, the projectile's flight, c7 (takes the projectile away: it has
//   landed), then the landing: sounds, the burning flare entity (blt: its light), an area effect on the tile (awb with
//   ekm.b: each creature on it, awq.a with the thrower for hostile ones) and eu8 (a status, axo, on creatures of kind
//   d8o.g within the throw's range + 5). Items.Landing runs in c7 (prefix on its
//   private a()), and its Cancel removes what comes after c7 in the sequence.
// - Crafting: ahu.i() takes the components and returns the results (cfe: a items, d crafted); the player crafts.
// - Pickpocketing: each item goes through rc.kj (b87.b adds the item's suspicion b87.a(thief, victim, item, k) to
//   the victim; caught at 1.5, no dice); rc.a(item) a success, rc.a() caught.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // The game's clocks (world time and turn time) and whether the game is paused or in turn-based combat.
    public static class GameClock
    {
        // The game's world clock (the save screen's "Play time"; what restocks and quest timers count).
        public static TimeSpan WorldTime { get { var s = State; return s == null ? TimeSpan.Zero : s.p(); } }
        // Turn time: stands still in turn-based combat except 5 s per player turn; out of combat a turn is 5 s of it.
        public static TimeSpan TurnTime { get { var s = State; return s == null ? TimeSpan.Zero : s.o(); } }
        // TurnTime counted in turns (5 s each; fractional between turns); 0 with no game.
        public static double Turns { get { return TurnTime.TotalSeconds / 5.0; } }
        // The game is paused (a dialog, the menu, the character sheet...); nothing in the world moves.
        public static bool Paused { get { var p = bpo.GetService<ps>(); return p != null && p.ak4(); } }
        [Obsolete("Use Combat.InCombat (the same check)")] public static bool InTurnBasedCombat { get { return Combat.InCombat; } }
        static cyt State { get { var g = bpo.GetService<cnk>(); return g == null ? null : g.aqu(); } }
    }

    // Arguments of Items.Using (Cancel stops it), Items.Used and Items.Landing (Cancel: no landing effect): who uses
    // which item, how, and on what.
    public sealed class ItemUse : Cancellable
    { internal ItemUse() { }
        // Who uses it (any character: the player, NPCs, their AI).
        public Character Character { get; internal set; }
        // The item being used.
        public Item Item { get; internal set; }
        // The capability's name ("Use", "Throw", ...).
        public string Action { get; internal set; }
        // What it is used on: a Character (the user itself when Items.Use is given no target), an Item (ammo on a
        // weapon...), or null for anything else (a tile: see Tile).
        public object Target { get; internal set; }
        // The map tile it is used on (a throw at a spot: a grenade, a flare), in the user's area; null when the target
        // isn't a tile (Target then says what it is). In Items.Landing: the tile it landed on, which can be next to the
        // one aimed at when the throw scattered.
        public Point? Tile { get; internal set; }
        // Items.Using: true stops the use (nothing happens, no AP spent). Items.Landing: true stops what the item does
        // where it lands (the throw itself has happened).
        // Cancel: Cancellable
    }

    public static partial class Items
    {
        // An item is about to be used by any character (set Cancel to stop it: nothing is queued): every use of an
        // item's capability (cp.a), Items.Use too.
        public static readonly Hook<Action<ItemUse>> Using = new Hook<Action<ItemUse>>("Items.Using");
        // An item was used: only consumable uses (the game's a62 action), when committed, the stack already taken.
        public static readonly Hook<Action<ItemUse>> Used = new Hook<Action<ItemUse>>("Items.Used");
        // A thrown item has reached the tile it lands on (the projectile's flight is over, it has just been taken off
        // the map), before what it does there: ItemUse.Tile is that tile, Character the thrower, Item the item thrown.
        // Cancel: none of its landing happens (for a flare: no burning flare left on the ground, no light, no landing
        // and burning sounds, no effect on creatures on or around the tile); the throw itself (its
        // AP cost, the animation, the flight, the item used up) has happened either way. So far only the flare's throw
        // (the game's ThrowFlare capability: stock flares and items copied from one with Items.Add) raises it, for any
        // thrower; grenades and other throws don't yet. Measured with Items.UseAt (the player's own quick-slot throw
        // runs the same action, ekm, but couldn't be driven in the headless test). A throw saved and loaded in
        // mid-flight lands without it.
        public static readonly Hook<Action<ItemUse>> Landing = new Hook<Action<ItemUse>>("Items.Landing");
        // The player is about to drop an item on the ground (see ItemDrop; Cancel: it goes back).
        [Preview("multiplayer: built for Co-op so far")] public static readonly Hook<Action<ItemDrop>> Dropping = new Hook<Action<ItemDrop>>("Items.Dropping");

        // A character uses an item from its bag the game's way (the capability its "use" is, e.g. a bandage's
        // treatment; a grenade is thrown at target), as the game's own AI does: queued as the character's next action,
        // with the AP cost, cooldowns and checks of a normal use. target: the character it is used on (null: the user
        // itself). Uses the item's first capability. False if user isn't a character, the item has no use or the game
        // refuses it now (e.g. a bandage below 40 % health, in combat).
        public static bool Use(Character user, Item item, Character target = null) { return UseWith(user, item, target == null ? null : target.Entity); }

        // The same, used on another item: ammo on a weapon (reloads it), a repair kit on armour... (Its own name: an
        // overload of Use made Use(c, item, null) ambiguous.)
        public static bool UseOn(Character user, Item item, Item target) { return UseWith(user, item, target == null ? null : (object)target.Game); }

        // As Items.Use, but on a map tile in the user's own area: a grenade or a flare thrown at a spot, as the game's AI
        // throws a flare at where it lost the player (cp.b with the tile): queued as the user's next action, then the
        // game's whole throw (AP in combat, the throwing animation, the flight; Items.Landing where it lands; measured
        // with a flare: 15 AP, landed about 2-2.5 s after the call). Items.Using
        // then has the tile in ItemUse.Tile.
        // False also when the tile is outside the user's area, as Use, or when an Items.Using handler cancels it. The throwing range isn't checked here (the
        // game's targeting checks it for the player; its AI checks it itself). Character.UseAbility does the same for
        // any capability by its game type name; this is the way for an item.
        public static bool UseAt(Character user, Item item, Point tile)
        {
            var area = user == null ? null : user.Area;
            var spot = area == null || tile.X < 0 || tile.Y < 0 || tile.X >= area.Width || tile.Y >= area.Height ? null : Areas.Tile(area.Game, tile.X, tile.Y);
            return spot != null && UseWith(user, item, spot);
        }

        static bool UseWith(Character user, Item item, object target)
        {
            var c = user == null ? null : user.Entity as c5x;
            var data = c == null ? null : c.GetAspect<amc>();
            if (data == null || item == null || item.Game.Definition == null) return false;
            var uses = item.Game.Definition.a2();
            var cap = uses == null || uses.Count == 0 ? null : uses[0].Value;
            if (cap == null) return false;
            var proxy = ecf.a(cap, new eru(new Ouroboros.Playfield.References.EntityAspectReference<amc, amc>(data)), item.Game) as eu7;
            if (proxy == null || !proxy.yw()) return false;     // yw(): usable now
            return cp.b(proxy, c, target ?? c) != null;
        }
    }

    // A crafting blueprint of the game: its id, its name in the crafting window and its category.
    public sealed class Blueprint
    { internal Blueprint() { }
        public string Id { get; internal set; }         // the game's technical name, e.g. "throwingNet"
        public string Name { get; internal set; }       // as the crafting window shows it
        // The game's crafting category, as its enum's name.
        public string Category { get; internal set; }
        internal Type Type;
    }

    // Crafting: every blueprint, the ones the player knows, mods' own recipes, and learning a blueprint.
    public static partial class Crafting
    {
        // Something was crafted in the crafting window (ahu.i; not CraftAs): the blueprint's name and the items made.
        public static readonly Hook<Action<Crafted>> Crafted = new Hook<Action<Crafted>>("Crafting.Crafted");
        // A blueprint is about to be crafted in the crafting window (not CraftAs), with its components (Cancel: nothing
        // is made).
        public static readonly Hook<Action<CraftAttempt>> Attempting = new Hook<Action<CraftAttempt>>("Crafting.Attempting");

        // Crafts for who as the crafting window does for the player: the components (slot name -> a bag item's
        // ItemMoves.KeyOf) taken from who's bag, the blueprint's own result (cwp.a: the product, the skills it needs,
        // what's left of each component), checked against who's skills; then what's left goes back into the bag, the
        // products in, and the game's "crafted" event (erv) for who. Null: crafted; else why not (nothing changed).
        [Preview("multiplayer: built for Co-op so far")]
        public static string CraftAs(Character who, string blueprintId, IDictionary<string, string> components)
        {
            if (Simulation.Refuses("Crafting.CraftAs")) return "not in a copy";
            var body = who == null ? null : who.Entity as c5x; var aspect = body == null ? null : body.GetAspect<amc>();
            var sheet = aspect == null ? null : aspect.aa();
            var bp = All.FirstOrDefault(b => b.Id == blueprintId);
            var maker = bp == null || bp.Type == null ? null : Activator.CreateInstance(bp.Type) as cwp;
            if (maker == null) maker = ModRecipes.Select(r => r.Blueprint as cwp).FirstOrDefault(b => b != null && b.TechnicalName == blueprintId);     // a mod's recipe
            if (sheet == null || maker == null || components == null) return "no such recipe";
            var comps = new Dictionary<string, coh>(); var taken = new List<coh>();
            foreach (var kv in components)
            {
                var item = sheet.Bag.z2().FirstOrDefault(i => !taken.Contains(i) && ItemMoves.KeyOf(new Item(i)) == kv.Value);
                if (item == null) return "a component isn't there any more";
                comps[kv.Key] = item; taken.Add(item);
            }
            foreach (var i in taken) sheet.Bag.z5(i);
            cfe result = null;
            try { result = maker.a(sheet, comps); } catch (Exception ex) { Log.Warn("crafting: " + ex.Message); }
            if (result == null || !result.d || result.a() == null || !result.a(sheet))
            {
                foreach (var i in taken) sheet.Bag.z3(i, false);
                return result != null && result.a() != null && !result.a(sheet) ? "not enough skill" : "those don't make it";
            }
            foreach (var kv in result.c) if (kv.Value != null && kv.Value.Stacks > 0) sheet.Bag.z3(kv.Value, false);
            foreach (var made in ((List<coh>)CfeItems.GetValue(result)).ToList()) { sheet.Bag.z3(made); a7v.a(new erv(new ap9(sheet), made)); }
            return null;
        }

        static readonly System.Reflection.FieldInfo CfeItems = typeof(cfe).GetField("a");     // the products (a method shares the name)

        // The open crafting window's component slots emptied without giving their items back (a copy whose real
        // crafting was done elsewhere: its slots held copies of what the other game used up).
        [Preview("multiplayer: built for Co-op so far")]
        public static void ClearSlots()
        {
            var window = Windows.OpenWindows.FirstOrDefault(w => w.Kind == Window.Crafting);
            var root = window == null ? null : window.Element.Control;
            if (root == null) return;
            var stack = new Stack<euz>(); stack.Push(root);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                var slot = c as emy; if (slot != null && slot.x6() != null) slot.a((coh)null);
                foreach (var child in c.Controls) stack.Push(child);
            }
        }

        static List<Blueprint> all;
        // Every blueprint in the game (its blueprint classes; not mods' recipes, see ModRecipes), sorted by name.
        public static IList<Blueprint> All
        {
            get
            {
                if (all != null) return all;
                all = new List<Blueprint>();
                foreach (var t in typeof(cwp).Assembly.GetTypes().Where(t => typeof(cwp).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null))
                {
                    try { var b = (cwp)Activator.CreateInstance(t); all.Add(new Blueprint { Id = b.TechnicalName, Name = b.LocalizedName, Category = b.Category.ToString(), Type = t }); }
                    catch (Exception ex) { Log.Warn("crafting: blueprint " + t.Name + ": " + ex.Message); }
                }
                all = all.OrderBy(b => b.Name).ToList();
                return all;
            }
        }

        // The game blueprints the player knows (e3q.d()); empty without a player. Mods' recipes: ModRecipe.Known.
        public static IList<Blueprint> Known
        {
            get
            {
                var p = World.Player == null ? null : World.Player.PlayerData;
                if (p == null) return new List<Blueprint>();
                var known = new HashSet<string>(p.d().Select(r => r.ao() == null ? null : r.ao().TechnicalName).Where(n => n != null));
                return All.Where(b => known.Contains(b.Id)).ToList();
            }
        }

        // The player learns a stock blueprint (by id or name), as reading its blueprint item does. Saved with the game
        // (the stock game knows every stock blueprint). False if there's no such blueprint or no player.
        public static bool Learn(string idOrName)
        {
            var p = World.Player == null ? null : World.Player.PlayerData;
            var b = All.FirstOrDefault(x => string.Equals(x.Id, idOrName, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Name, idOrName, StringComparison.OrdinalIgnoreCase));
            if (p == null || b == null) return false;
            p.b(b.Type);
            return true;
        }
    }

    // Arguments of Crafting.Crafted: the blueprint's name and the items made.
    public sealed class Crafted
    { internal Crafted() { }
        public string Blueprint { get; internal set; }       // its name as the game shows it
        // The items made.
        public IList<Item> Items { get; internal set; }
    }

    // Arguments of Stealing.ModifySuspicion, Stealing.Stolen and Stealing.Caught: thief, victim, item and
    // suspicion.
    public sealed class Theft
    { internal Theft() { }
        // The pickpocket.
        public Character Thief { get; internal set; }
        // The character stolen from.
        public Character Victim { get; internal set; }
        // The item taken, or about to be (null for Stealing.Caught).
        public Item Item { get; internal set; }
        // Stealing.ModifySuspicion: how much suspicion taking it adds (the victim notices at 1.5 in all); below 0
        // counts as 0. Always 0 in Stolen and Caught.
        public double Suspicion { get; set; }
    }

    // Pickpocketing: thefts and pickpockets caught (Stolen, Caught), the suspicion a theft adds (ModifySuspicion), and
    // a pickpocket attempt from code.
    public static class Stealing
    {
        // A pickpocket took an item (Thief, Victim, Item) / was caught at it (Thief, Victim; no Item).
        public static readonly Hook<Action<Theft>> Stolen = new Hook<Action<Theft>>("Stealing.Stolen");
        // A pickpocket was caught at it: Thief and Victim, no Item.
        public static readonly Hook<Action<Theft>> Caught = new Hook<Action<Theft>>("Stealing.Caught");

        // thief tries to pickpocket victim the game's way (its Pickpocket ability: the window opens for the player,
        // with the game's checks: in reach, not in combat, the victim's suspicion). False if the game refuses.
        public static bool Pickpocket(Character thief, Character victim)
        {
            var t = thief == null ? null : thief.Entity as c5x;
            var data = t == null ? null : t.GetAspect<amc>();
            if (data == null || victim == null) return false;
            var cap = dgk.Get<eag>();
            var proxy = cap == null ? null : ecf.a(cap, new eru(new Ouroboros.Playfield.References.EntityAspectReference<amc, amc>(data)), null) as eu7;
            if (proxy == null || !proxy.yw()) return false;
            return cp.b(proxy, t, victim.Entity) != null;
        }

        // Before a theft adds suspicion: change Theft.Suspicion.
        public static readonly Hook<Action<Theft>> ModifySuspicion = new Hook<Action<Theft>>("Stealing.ModifySuspicion");
    }

    public static partial class GameEvents
    {
        // Game time passed this frame (not while paused): the scaled delta.
        public static readonly Hook<Action<TimeSpan>> GameTimeAdvanced = new Hook<Action<TimeSpan>>("GameTimeAdvanced");
    }
}

namespace UnderRailWorks.Internal
{
    static class ActivityHooks
    {
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(ActivityHooks).GetMethod(n, any));
            var d6f = typeof(cnk).Assembly.GetType("d6f");     // internal: by name
            harmony.Patch(d6f.GetMethod("a", any, null, new[] { typeof(object), typeof(c4i) }, null), postfix: m("Time"));
            harmony.Patch(typeof(cp).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(eu7), typeof(c5x), typeof(object) }, null), prefix: m("Using"));
            harmony.Patch(typeof(dea).GetMethod("dt", any, null, Type.EmptyTypes, null), postfix: m("Used"));
            harmony.Patch(typeof(ekm).GetMethod("fr", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(TimeSpan), typeof(TimeSpan) }, null), transpiler: m("FlareQueue"));
            harmony.Patch(typeof(c7).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null), prefix: m("Landed"));
            harmony.Patch(typeof(ahu).GetMethod("i", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null), postfix: m("Craft"));
            harmony.Patch(typeof(b87).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(efk), typeof(efk), typeof(coh), typeof(double) }, null), postfix: m("Suspicion"));
            harmony.Patch(typeof(rc).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(coh) }, null), postfix: m("Stolen"));
            harmony.Patch(typeof(rc).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null), prefix: m("Caught"));
        }

        static void Time(c4i __1)
        { try {
            if (!GameEvents.GameTimeAdvanced.Any || __1 == null) return;
            var d = __1.a;
            GameEvents.GameTimeAdvanced.Run(h => h(d));
        } catch (Exception ex_) { PatchGuard.Failed("Activities.Time", ex_); }
    }

        static Character Of(object entity) { return entity is c5x ? Character.Of((c5x)entity) : null; }
        static Character OfData(efk data) { return Combat.OfData(data); }

        static ItemUse Use(av proxy, object user, object target)
        {
            var item = proxy == null ? null : proxy.b9() as coh;
            if (item == null) return null;     // not an item's capability (skills, psi, attacks)
            var cap = proxy.p();
            return new ItemUse
            {
                Character = Of(user), Item = new Item(item), Action = cap == null ? null : cap.Name,
                Target = target is coh ? (object)new Item((coh)target) : Of(target),
                Tile = target is ak1 ? ((ak1)target).Location : (Point?)null,
            };
        }

        static bool Using(eu7 __0, c5x __1, object __2, ref ad5 __result)
        {
            if (!Items.Using.Any) return true;
            try
            {
                var u = Use(__0, __1, __2);
                if (u == null) return true;
                Items.Using.Run(h => h(u));
                if (u.Cancel) { __result = null; return false; }     // nothing queued (the game's callers handle null)
            }
            catch (Exception ex) { Log.Warn("items: " + ex.Message); }
            return true;
        }

        static void Used(dea __instance)
        {
            if (!Items.Used.Any) return;
            try
            {
                var action = __instance.vg() as a62;     // a consumable's action
                if (action == null) return;
                var u = Use(action.e(), action.q(), action.h());
                if (u != null) Items.Used.Run(h => h(u));
            }
            catch (Exception ex) { Log.Warn("items: " + ex.Message); }
        }

        // Items.Landing: ekm.fr's queuing of its sequence (cix.g9) goes through QueueFlare, which notes the sequence with its
        // c7 (the projectile taken off: landed), whose a() raises the event once. (Measured: a prefix on ix.g9 never saw
        // this call although ekm.fr ran; not found out why, probably the JIT inlining it.)
        sealed class Flight { public qy Sequence; public ad5 Use; }
        static readonly ConditionalWeakTable<c7, Flight> flights = new ConditionalWeakTable<c7, Flight>();
        static readonly MethodInfo LandedEntity = typeof(c7).GetMethod("b", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
        static readonly MethodInfo Queue = typeof(cix).GetMethod("g9", new[] { typeof(auv), typeof(atp) });

        static IEnumerable<HarmonyLib.CodeInstruction> FlareQueue(IEnumerable<HarmonyLib.CodeInstruction> code)
        {
            var helper = typeof(ActivityHooks).GetMethod("QueueFlare", BindingFlags.Static | BindingFlags.Public);
            int n = 0;
            foreach (var i in code)
            {
                if ((i.opcode == System.Reflection.Emit.OpCodes.Callvirt || i.opcode == System.Reflection.Emit.OpCodes.Call) && Equals(i.operand, Queue))
                {
                    yield return new HarmonyLib.CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
                    i.opcode = System.Reflection.Emit.OpCodes.Call; i.operand = helper; n++;
                }
                yield return i;
            }
            if (n != 1) Log.Write("items: ekm.fr: the queue call found " + n + " times (Items.Landing)");
        }

        // ekm.fr's mgr.g9(sequence, p), unchanged; notes the sequence while Items.Landing has a handler.
        public static void QueueFlare(cix mgr, auv action, atp p, ekm self)
        {
            if (Items.Landing.Any)
                try
                {
                    var seq = action as qy;
                    var landed = seq == null ? null : seq.ad().OfType<c7>().FirstOrDefault();
                    if (landed != null && self != null && self.vg() != null) { flights.Remove(landed); flights.Add(landed, new Flight { Sequence = seq, Use = self.vg() }); }
                }
                catch (Exception ex) { Log.Warn("items: " + ex.Message); }
            mgr.g9(action, p);
        }

        static void Landed(c7 __instance)
        {
            Flight f;
            if (!Items.Landing.Any || !flights.TryGetValue(__instance, out f)) return;
            flights.Remove(__instance);
            try
            {
                var u = Use(f.Use.e(), f.Use.q(), f.Use.h());
                var projectile = LandedEntity.Invoke(__instance, null) as b0b;
                if (u == null) return;
                if (projectile != null) u.Tile = new Point((int)Math.Floor(projectile.Location.X), (int)Math.Floor(projectile.Location.Y));
                Items.Landing.Run(h => h(u));
                if (!u.Cancel) return;
                var list = f.Sequence.ad(); int i = list.IndexOf(__instance);
                if (i >= 0 && i + 1 < list.Count) list.RemoveRange(i + 1, list.Count - i - 1);     // the landing's actions, not run yet
            }
            catch (Exception ex) { Log.Warn("items: " + ex.Message); }
        }

        static readonly FieldInfo Blueprint = typeof(ahu).GetField("m_b", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(ahu).GetField("b", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo CraftedItems = typeof(cfe).GetField("a");
        static void Craft(ahu __instance, cfe __result)
        {
            var items = __result == null ? null : CraftedItems.GetValue(__result) as List<coh>;     // cfe.a: a field/method name clash
            if (!Crafting.Crafted.Any || __result == null || !__result.d || items == null) return;
            try
            {
                var bp = Blueprint.GetValue(__instance) as cwp;
                var c = new Crafted { Blueprint = bp == null ? null : bp.LocalizedName, Items = items.Select(i => new Item(i)).ToList() };
                Crafting.Crafted.Run(h => h(c));
            }
            catch (Exception ex) { Log.Warn("crafting: " + ex.Message); }
        }

        static void Suspicion(efk __0, efk __1, coh __2, ref double __result)
        {
            if (!Stealing.ModifySuspicion.Any) return;
            try
            {
                var t = new Theft { Thief = OfData(__0), Victim = OfData(__1), Item = __2 == null ? null : new Item(__2), Suspicion = __result };
                Stealing.ModifySuspicion.Run(h => h(t));
                __result = Math.Max(0, t.Suspicion);
            }
            catch (Exception ex) { Log.Warn("stealing: " + ex.Message); }
        }

        static Theft TheftOf(rc action, coh item)
        {
            return new Theft { Thief = action.d() == null ? null : Of(action.d().a8()), Victim = action.c() == null ? null : Of(action.c().a8()), Item = item == null ? null : new Item(item) };
        }
        static void Stolen(rc __instance, coh __0)
        {
            if (!Stealing.Stolen.Any) return;
            try { var t = TheftOf(__instance, __0); Stealing.Stolen.Run(h => h(t)); } catch (Exception ex) { Log.Warn("stealing: " + ex.Message); }
        }
        static void Caught(rc __instance)
        {
            if (!Stealing.Caught.Any) return;
            try { var t = TheftOf(__instance, null); Stealing.Caught.Run(h => h(t)); } catch (Exception ex) { Log.Warn("stealing: " + ex.Message); }
        }
    }
}
