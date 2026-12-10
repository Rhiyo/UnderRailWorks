// UnderRailWorks: area triggers and usable objects, never saved.
// - Triggers: rectangles of tiles in an area, checked by Works a few times a second against where characters stand
//   (the game's own triggers are saved objects of the area; Works keeps its own instead): entered / left.
// - Usable objects: a Placement whose Blueprint is an object with a use (a lever, a terminal: anything the player can
//   click to use) and an OnUse handler. Placed like characters (taken out around saves, re-created on zone load);
//   using it runs the handler instead of the object's own use (a prefix on bim.a(user, variant, skip, skip)).
//   Triggers.Add(this, "LU-SouthGateStation-N", "LU-SouthGateStation-N", new Rectangle(10, 20, 3, 3), who => Notify.OverPlayer("A draft..."), null);
//   World.Place(this, new Placement { Id = "lever", Zone = ..., X = 12, Y = 22, Blueprint = "objects\\devices\\...", OnUse = who => ... });
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // A mod's rectangle of tiles in an area that runs code when characters enter or leave it (never saved).
    public sealed class AreaTrigger
    { internal AreaTrigger() { }
        // The id of the mod that added it.
        public string Mod { get; internal set; }
        // The zone it is in, as World.ZoneId shows it (compared in any case).
        public string Zone { get; internal set; }
        // The area it is in, as Area.Name shows it; null: any area of the zone.
        public string Area { get; internal set; }
        // Its tiles (map units): a character is inside while its position, rounded down, is in this rectangle.
        public Rectangle Tiles { get; internal set; }
        // Only the player (default), or every character.
        public bool PlayerOnly { get; set; } = true;
        internal Action<Character> Enter, Leave;
        internal readonly HashSet<object> Inside = new HashSet<object>();
        // Takes the trigger away: no more enter or leave calls (not even for those inside now).
        public void Remove() { lock (Triggers.All) Triggers.All.Remove(this); }
    }

    // Area triggers: tiles of an area that run a mod's code when characters enter or leave them.
    public static class Triggers
    {
        internal static readonly List<AreaTrigger> All = new List<AreaTrigger>();
        // A trigger on tiles of an area; entered / left (either may be null) get the character that stepped in or out.
        // Checked about every 0.2 s while the player is in that zone, so a character crossing it within that time
        // isn't seen. Leaving the zone doesn't raise left. zone/area: ids as World.ZoneId and Area.Name show them (area
        // null: any area of the zone).
        public static AreaTrigger Add(WorksMod mod, string zone, string area, Rectangle tiles, Action<Character> entered, Action<Character> left)
        {
            var t = new AreaTrigger { Mod = mod.Id, Zone = zone, Area = area, Tiles = tiles, Enter = entered, Leave = left };
            lock (All) All.Add(t);
            return t;
        }

        static double since;
        internal static void Tick(double seconds)
        {
            since += seconds;
            if (since < 0.2 || All.Count == 0) return;
            since = 0;
            var zone = World.ZoneId;
            if (zone == null || World.Player == null) return;
            List<AreaTrigger> here;
            lock (All)
            {
                here = All.Where(t => string.Equals(t.Zone, zone, StringComparison.OrdinalIgnoreCase)).ToList();
                // Triggers of a zone the player left: whoever was inside went with it (left isn't raised for them; a
                // later visit starts empty instead of raising left for characters from this one).
                foreach (var t in All) if (t.Inside.Count > 0 && !here.Contains(t)) t.Inside.Clear();
            }
            if (here.Count == 0) return;
            var people = here.Any(t => !t.PlayerOnly) ? World.Characters : new List<Character> { World.Player };
            foreach (var t in here)
            {
                var now = new HashSet<object>();
                foreach (var c in people)
                {
                    if (t.PlayerOnly && !c.IsPlayer) continue;
                    if (t.Area != null && (c.Area == null || !string.Equals(c.Area.Name, t.Area, StringComparison.OrdinalIgnoreCase))) continue;
                    var p = c.Position;
                    if (!t.Tiles.Contains((int)Math.Floor(p.X), (int)Math.Floor(p.Y))) continue;
                    now.Add(c.Entity);
                    if (!t.Inside.Contains(c.Entity) && t.Enter != null) Run(t, t.Enter, c);
                }
                foreach (var gone in t.Inside.Where(e => !now.Contains(e)).ToList())
                    if (t.Leave != null) { var c = Character.Of((b0b)gone); if (c != null) Run(t, t.Leave, c); }
                t.Inside.Clear(); foreach (var e in now) t.Inside.Add(e);
            }
        }

        static void Run(AreaTrigger t, Action<Character> a, Character c) { try { a(c); } catch (Exception ex) { ModErrors.Report(t.Mod, "trigger", ex); } }
    }

    public static partial class World
    {
        // Exports the player character as the game does at its end (My Games/Underrail/Characters/<name>.char, for
        // the import button of a new game), with the mods' CharacterData beside it. False outside a game.
        public static bool ExportPlayer()
        {
            var game = bpo.GetService<cnk>();
            if (game == null || Player == null) return false;
            game.arv();
            return true;
        }

        // Sends the player to another zone as an exit does (zone id and entry point, as the game's maps name them,
        // e.g. "lu-c1b", "entry"; the zone ids are in UnderRailWorks-content.txt, the entry points aren't). False if there's no player, zone or entry
        // is empty, or in a copy of another game (Simulation.IsMirror) outside Simulation.Apply.
        public static bool Travel(string zone, string entry)
        {
            if (Simulation.Refuses("World.Travel")) return false;
            var p = Player == null ? null : Player.Entity as c5x;
            if (p == null || string.IsNullOrEmpty(zone) || string.IsNullOrEmpty(entry)) return false;
            a0l.a(p, new c2w(zone, entry), 0, null);
            return true;
        }

        // Low-level: starts one of the game's scripted scenes by name, as its map jobs and scripts do: its cutscenes and
        // scripted sequences, e.g. "GenericFadeTransition", or a lift's ride such as "Dc_ElevatorAscends"
        // (the Deep Caverns exit lift). The scene does what it was written for, in whatever zone the player is in: its
        // moves, removals, variables and travel; one written for a zone expects that zone's objects (played elsewhere,
        // the game's code fails part-way). Open game windows close first, as the game does. False: no game, an
        // unknown name (the game's compiled scenes only), or in a copy of another game (Simulation.IsMirror) outside
        // Simulation.Apply.
        public static bool PlayScene(string name)
        {
            if (Simulation.Refuses("World.PlayScene")) return false;
            var screen = bpo.GetService<ps>();
            var game = bpo.GetService<cnk>();
            if (screen == null || game == null || game.aqu() == null || string.IsNullOrEmpty(name) || !SceneNames.Contains(name)) return false;
            screen.am3(name);
            return true;
        }
        // The game's compiled scene names (b06's table, filled from the [e79] classes when it starts).
        static ICollection<string> SceneNames
        {
            get
            {
                var reg = bpo.GetService<bjk>();
                var f = reg == null ? null : reg.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic).FirstOrDefault(x => x.FieldType == typeof(Dictionary<string, Type>));
                var d = f == null ? null : f.GetValue(reg) as Dictionary<string, Type>;
                return d == null ? (ICollection<string>)new string[0] : d.Keys;
            }
        }

        // A character uses a placed object (as clicking it does, without walking there or the game's checks); its
        // Placement.OnUse runs if it has one. False: no such placement here, it has no use, user is null, or in a copy
        // of another game (Simulation.IsMirror) outside Simulation.Apply.
        public static bool Use(Character user, string placementId)
        {
            if (Simulation.Refuses("World.Use")) return false;
            var e = Placed(placementId) == null ? World.PlacedEntity(placementId) : Placed(placementId).Entity;
            var b = e is c5x ? ((c5x)e).GetAspect<bim>() : null;
            return b != null && user != null && b.a((c5x)user.Entity, null, true, true);
        }
    }

    public sealed partial class Placement
    {
        // For objects: using it (the player clicking it) runs this instead of the object's own use.
        public Action<Character> OnUse { get; set; }
    }
}

namespace UnderRailWorks.Internal
{
    static class UseHooks
    {
        // bim.a(user, variant, skipCheck, skipDelay): an object is used.
        static bool Using(bim __instance, c5x __0, string __1, ref bool __result)
        {
            try
            {
                if (__0 != null && __instance.a8() != null && !Party.Allows(PartyNeed.Use, __instance.a8().qe().ToString(), Character.Of(__0))) { __result = false; return false; }
                // Party.ObjectDialogsAreThePlayers: an object that opens a conversation of its own, used by a party
                // member: the player's use instead (these build the conversation from their user's sheet: its
                // messages, its access level, its money), without the walk or the checks the member's use passed.
                if (!asPlayer && Party.ObjectDialogsAreThePlayers && OpensOwnDialog(__instance) && PartyHooks.IsMember(__0))
                {
                    var player = World.RealPlayer; var body = player == null ? null : player.Entity as c5x;
                    if (body != null && body != __0)
                    {
                        Log.Write("party: " + Character.Of(__0).Name + " used " + __instance.a8().y8() + ", which opens a conversation: opened for " + player.Name);
                        asPlayer = true;
                        try { __result = __instance.a(body, __1, true, true); } finally { asPlayer = false; }
                        return false;
                    }
                }
                var p = World.PlacementOf(__instance.a8());
                if (p == null || p.OnUse == null) return true;
                var who = __0 == null ? null : Character.Of(__0);
                // The mod's use replaces the object's own, also when it fails (half of it done, then the stock use too
                // would be worse).
                try { p.OnUse(who); }
                catch (Exception ex) { ModErrors.Report(ModErrors.ModOf(p.OnUse.Method.DeclaringType) ?? "?", "a placed object's use", ex); }
                __result = true;
                return false;
            }
            catch (Exception ex) { Log.Warn("objects: use failed: " + ex.Message); return true; }
        }

        [ThreadStatic] static bool asPlayer;     // Using's own call of the use for the player
        // The game's objects whose use opens a conversation they build themselves for their user (bim.mz calling
        // dka.amv): the power station console (ai9), the personal computer (cc4), a corpse with a conversation (ddh),
        // the terminal with access levels (yf), the vending machine (en8). Objects that start a conversation by name
        // from their map actions go through Dialogs.Prefix (PartyHooks.TalkerFor).
        static bool OpensOwnDialog(bim use) { return use is ai9 || use is cc4 || use is ddh || use is yf || use is en8; }

        // A party member using something: mods' handlers during the use (OnUse, Containers.Opening,
        // Containers.ItemTaking...) see that member as World.Player. Runs before Using (priority) and ends after the
        // use, whatever happened.
        [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.First)]
        static void Acting(c5x __0, out Character __state) { try { __state = Party.Begin(__0 == null ? null : Character.Of(__0)); } catch (Exception ex_) { PatchGuard.Failed("Interactions.Acting", ex_); __state = default(Character); }
    }
        static void Acted(Character __state) { try { Party.End(__state); } catch (Exception ex_) { PatchGuard.Failed("Interactions.Acted", ex_); }
    }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var use = typeof(bim).GetMethods(BindingFlags.Instance | BindingFlags.Public).First(m => m.Name == "a" && m.GetParameters().Length == 4 && m.GetParameters()[0].ParameterType == typeof(c5x) && m.ReturnType == typeof(bool));
            harmony.Patch(use, prefix: new HarmonyLib.HarmonyMethod(typeof(UseHooks).GetMethod("Acting", BindingFlags.Static | BindingFlags.NonPublic)), finalizer: new HarmonyLib.HarmonyMethod(typeof(UseHooks).GetMethod("Acted", BindingFlags.Static | BindingFlags.NonPublic)));
            harmony.Patch(use, prefix: new HarmonyLib.HarmonyMethod(typeof(UseHooks).GetMethod("Using", BindingFlags.Static | BindingFlags.NonPublic)));
        }
    }
}
