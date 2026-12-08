// UnderRailWorks: new zones (maps) from mods. A zone is the game's own files: <id>.uz (the map) and <id>_L1.uzl (its
// first level, the live state), made with a map editor; a mod ships them in its folder under data\Maps\ and adds the
// zone here. Players reach it through World.Travel (an exit object's OnUse, a dialog, a trigger), entering at one
// of the zone's waypoints, as the game's own exits do.
//   var cave = Zones.Add(this, "cave", "Forgotten Cave", likeZone: "lu-c1b");     // Mods\MyMod\data\Maps\cave.uz
//   World.Travel(cave, "Entrance");                                             // the zone "mymod.cave"
// A mod's zone id is "<mod id>.<id>" (the mod id lower-cased, as its quests): the game builds a zone's file names by
// adding to its id ("<id>.uz", "<id>_L1.uzl", lmaps\<id>_L1.uzl in a save's store; measured: bl1, el4, erb, d6f),
// never by cutting an extension off it, so the '.' is kept whole. The mod's own files keep the mod's own id.
// How the game loads a zone (d6f.arp): the id is looked up in the world index (SouthUnderrail.world -> dse, a list of
// bfc: id, name, music, level...); on the first visit its _L1.uzl is copied into the save's store (d6f.a(bfc):
// bmg.a(key, path)); then bl1.a(id) reads <id>.uz from the game's data folder (c1a.a(path)) and the level from the
// store. Works adds the zone to the index, seeds the first visit from the mod's file, and serves the .uz from the mod's
// folder when the game's data has none.
// Saves: the zone's level ends up in the save like any visited zone. A save made inside a mod zone needs the mod (the
// stock game can't find the map); one made after leaving it is fine. See UnderRailWorks.md, "New zones". Works
// records the zone's mod in such a save's UnderRailWorks.json (OwnerOf), and the Load Game screen warns while that mod
// isn't running (LoadWarning).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    public static partial class Zones
    {
        // A character is about to leave the zone (ZoneLeave.Character; IsPlayer: the player): an exit, a door between
        // maps, a script, World.Travel. Another character taking an exit changes the zone for the whole game, as the
        // player's would. From, To, Entry. Cancel: nothing happens (the player stays).
        public static readonly Hook<Action<ZoneLeave>> Leaving = new Hook<Action<ZoneLeave>>("Zones.Leaving");

        sealed class Entry { public WorksMod Mod; public string Id, Local, Name, Like, Folder; }     // Id "<mod id>.<Local>"
        // Zone id -> the mod's entry; two mods adding one id: the later in the load order wins (logged), the other's back
        // when it goes (OwnedStack).
        static readonly OwnedStack<Entry> added = Stacks.Make<Entry>("zone");
        internal static void Forget(string mod) { if (added.Forget(mod).Count > 0) ZoneHooks.Reindex(); }
        static List<Entry> Entries { get { var list = new List<Entry>(); foreach (var k in added.Keys) { Entry e; if (added.TryGet(k, out e)) list.Add(e); } return list; } }

        // A zone from the mod's data\Maps folder (<id>.uz and <id>_L1.uzl, named by the id given here). Returns the
        // zone's id in the game and in saves, "<mod id>.<id>" with the mod id lower-cased (for World.Travel, exits,
        // Zones.IsModZone...). likeZone: a game zone whose music, locale type and level it takes (null: none). name: its
        // name in the world index (null: the zone's id). Adding an id again replaces it. The world index the game has
        // built follows at once (the entry in effect: its name and likeZone's details). Throws ArgumentException without
        // a mod, or for an id that is empty or has '.', ':', '\', '/' or spaces; a missing .uz is only logged.
        public static string Add(WorksMod mod, string id, string name, string likeZone = null)
        {
            if (mod == null) throw new ArgumentException("a zone needs a mod and an id");
            ModIds.CheckContentId("zone", id);
            ModScope.Leaves(mod.Id, "zones");
            var full = ModIds.Qualified(mod.Id, id);
            var folder = Path.Combine(mod.Info.Folder, "data", "Maps");
            if (!File.Exists(Path.Combine(folder, id + ".uz"))) Log.Write("zones: " + mod.Id + ": no " + id + ".uz in " + folder);
            added.Set(mod.Id, full, new Entry { Mod = mod, Id = full, Local = id, Name = name ?? full, Like = likeZone, Folder = folder });
            ZoneHooks.Reindex();     // into the index the game has built (now), or the next one
            return full;
        }

        // An exit: a usable object placed in a zone (any zone, the game's too; re-added each time it loads, never saved)
        // that takes the player to a waypoint of another zone (a mod's or the game's) when used. name: its hover label.
        // Its placement id is "<mod id>.exit.<id>"; area null: the area named like the zone. Only the player's use
        // travels. Returns the placement (World.Place'd). Throws ArgumentException without mod, id, zone or toZone.
        //   Zones.AddExit(this, "cave_in", "cc-res", "cc-res", 30, 12, "mymod.cave", "Entrance", "Cave entrance");
        public static Placement AddExit(WorksMod mod, string id, string zone, string area, int x, int y, string toZone, string toWaypoint,
            string name = null, string blueprint = "objects\\largemachines\\tchortparts\\tchortholes")
        {
            if (mod == null || id == null || zone == null || toZone == null) throw new ArgumentException("an exit needs a mod, an id, its zone and where it goes");
            var p = new Placement { Id = mod.Id + ".exit." + id, Zone = zone, Area = area ?? zone, X = x, Y = y, Blueprint = blueprint, Name = name,
                OnUse = who => { if (who != null && who.IsPlayer) World.Travel(toZone, toWaypoint); } };
            World.Place(mod, p);
            return p;
        }

        // An exit at a map's edge, as the game's own area transitions: walking onto the tiles takes the player to a waypoint
        // of another zone. Shown on map mods (EdgeExits). Not on arrival (or when it's made under the player): someone
        // already standing on its tiles goes only after stepping off and back on. Only the player travels; area null:
        // any area of the zone. Returns its trigger (AreaTrigger.Remove takes the exit's walking-on away, not its entry
        // in EdgeExits). Throws ArgumentException without mod, id, zone or toZone.
        //   Zones.AddEdgeExit(this, "cave_mouth", "cc-res", "cc-res", new Rectangle(0, 30, 1, 4), "mymod.cave", "Entrance");
        public static AreaTrigger AddEdgeExit(WorksMod mod, string id, string zone, string area, Rectangle tiles, string toZone, string toWaypoint)
        {
            if (mod == null || id == null || zone == null || toZone == null) throw new ArgumentException("an exit needs a mod, an id, its zone and where it goes");
            string key = ModIds.Qualified(mod.Id, id);
            var made = DateTime.UtcNow;     // someone standing on it when it's made doesn't go either
            var trigger = Triggers.Add(mod, zone, area, tiles, who =>
            {
                if (who == null || !who.IsPlayer || (DateTime.UtcNow - World.ZoneLoadedAt).TotalSeconds < 1.0 || (DateTime.UtcNow - made).TotalSeconds < 1.0) return;
                World.Travel(toZone, toWaypoint);
            }, null);
            AreaTrigger old = null;
            lock (edge)
            {
                var had = edge.FirstOrDefault(e => e.Id == key);
                if (had != null) { old = had.Trigger; edge.Remove(had); }     // the same id again: this one replaces it
                edge.Add(new EdgeExit { Id = key, Zone = zone, Area = area, Tiles = tiles, ToZone = toZone, Trigger = trigger });
            }
            if (old != null) old.Remove();
            return trigger;
        }
        // A mod switched off or reloaded: its edge exits go (its triggers go with the rest of its triggers).
        internal static void ForgetEdgeExits(string mod) { lock (edge) edge.RemoveAll(e => e.Id.StartsWith(ModIds.Lower(mod) + ".", StringComparison.OrdinalIgnoreCase)); }
        // A mod's exit at the edge of a zone (Zones.AddEdgeExit): its tiles and the zone it leads to.
        public sealed class EdgeExit
        {
            internal EdgeExit() { }
            internal AreaTrigger Trigger;
            // "<mod id>.<id>": the id the mod gave it, after its mod's id (lower-cased).
            public string Id { get; internal set; }
            // The zone it is in.
            public string Zone { get; internal set; }
            // The area of that zone it is in (null: any area of the zone).
            public string Area { get; internal set; }
            // Its tiles.
            public Rectangle Tiles { get; internal set; }
            // The zone it leads to.
            public string ToZone { get; internal set; }
        }
        static readonly List<EdgeExit> edge = new List<EdgeExit>();
        // Mods' edge exits in the current zone (a map draws them like the game's exits).
        public static IList<EdgeExit> EdgeExits { get { var z = World.ZoneId; lock (edge) return edge.Where(e => string.Equals(e.Zone, z, StringComparison.OrdinalIgnoreCase)).ToList(); } }

        // A zone a mod added (true), so not one of the game's.
        public static bool IsModZone(string id) { return id != null && added.Contains(id); }
        // The ids of the zones mods added (Zones.Add).
        public static IList<string> Added { get { return added.Keys; } }

        // The mod a zone needs, by id (null: one of the game's zones): the mod whose Zones.Add is in effect for it, else
        // the mod whose world map (data\Maps\World\*.world, ModWorldMap) added its locale, else the mod whose data
        // serves its map (data\Maps\Locale\Static\<id>.uz) when the game's data has none. A save made inside such a
        // zone loads only with that mod (the stock game: "Locale with id '<id>' not found"): SaveFiles records it,
        // LoadWarning tells the player.
        internal static string OwnerOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var mod = added.OwnerOf(id);
            if (mod != null) return mod;
            if (ModWorldMap.AddedBy.TryGetValue(id, out mod)) return mod;
            var map = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "Maps", "Locale", "Static", id + ".uz");
            mod = DataOverlay.ServedBy(map);
            return mod != null && !File.Exists(map) ? mod : null;
        }
        // A zone's name in the world index the game built (null: not in it, or no index yet).
        internal static string NameOf(string id)
        {
            var index = ZoneHooks.Indexed;
            var zone = index == null || id == null ? null : index.a().FirstOrDefault(b => b != null && string.Equals(b.Id, id, StringComparison.OrdinalIgnoreCase));
            return zone == null || string.IsNullOrEmpty(zone.Name) ? null : zone.Name;
        }

        // A file of an added zone the game asks for by the zone's id (fileName: "<zone id>.uz", "<zone id>_L1.uzl"): the
        // mod's file of the same name with the mod's own id in place of the zone's ("cave.uz" for "mymod.cave.uz").
        internal static bool TryFile(string id, string fileName, out string path)
        {
            path = null; Entry e;
            if (id == null || !added.TryGet(id, out e)) return false;
            var name = fileName.StartsWith(id, StringComparison.OrdinalIgnoreCase) ? e.Local + fileName.Substring(id.Length) : fileName;
            path = Path.Combine(e.Folder, name);
            return File.Exists(path);
        }

        // The index: each added zone as a bfc, its details copied from likeZone's. Indexed again after a change (an id
        // added again, another mod's entry winning, a mod gone): the zones put in before are updated in place to the
        // entry in effect now (OwnedStack's winner), and those whose entry is gone are taken out. A game zone with the
        // same id stays the game's.
        static readonly HashSet<bfc> indexed = new HashSet<bfc>();
        internal static void Index(dse index)
        {
            var list = index.a();
            var now = Entries;
            lock (indexed)
            {
                list.RemoveAll(b => indexed.Contains(b) && !now.Any(e => string.Equals(e.Id, b.Id, StringComparison.OrdinalIgnoreCase)));
                indexed.RemoveWhere(b => !list.Contains(b));
                foreach (var e in now)
                {
                    var had = list.FirstOrDefault(b => string.Equals(b.Id, e.Id, StringComparison.OrdinalIgnoreCase));
                    if (had != null && !indexed.Contains(had)) continue;     // the game's own zone
                    var zone = had ?? new bfc(e.Id, e.Name);
                    var fresh = new bfc(e.Id, e.Name);
                    zone.Name = e.Name;
                    var like = e.Like == null ? null : list.FirstOrDefault(b => string.Equals(b.Id, e.Like, StringComparison.OrdinalIgnoreCase));
                    zone.LocaleType = like != null ? like.LocaleType : fresh.LocaleType;
                    zone.Music = like != null ? like.Music : fresh.Music;
                    zone.BaseLevel = like != null ? like.BaseLevel : fresh.BaseLevel;
                    if (had == null) { list.Add(zone); indexed.Add(zone); }
                    Log.Write("zones: " + e.Mod.Id + (had == null ? " adds zone " : " updates zone ") + e.Id + " (" + e.Name + ")" + (like != null ? " (like " + like.Id + ")" : ""));
                }
            }
        }
    }
}

namespace UnderRailWorks.Internal
{
    static class ZoneHooks
    {
        internal static dse Indexed;     // the index the added zones are in (it's built once per game start)
        // The added zones changed: the index already built gets the entries in effect now (Zones.Index); else the next.
        internal static void Reindex()
        {
            var index = Indexed;
            if (index == null) return;
            try { Zones.Index(index); } catch (Exception ex) { Log.Warn("zones: " + ex.Message); Indexed = null; }
        }

        // d6f.aq0(): the world index, built on first use.
        static void IndexReady(dse __result)
        {
            if (__result == null || ReferenceEquals(Indexed, __result)) return;
            try { Zones.Index(__result); Indexed = __result; } catch (Exception ex) { Log.Warn("zones: " + ex.Message); }
        }

        // c1a.a(path): reads a zone's .uz; for an added zone with no file in the game's data, from the mod's folder.
        static void ZoneFile(ref string __0)
        {
            try
            {
                if (string.IsNullOrEmpty(__0) || File.Exists(__0)) return;
                string modPath;
                if (Zones.TryFile(Path.GetFileNameWithoutExtension(__0), Path.GetFileName(__0), out modPath)) __0 = modPath;
            }
            catch (Exception ex) { Log.Warn("zones: " + ex.Message); }
        }

        // d6f.a(bfc): the first visit copies the zone's _L1.uzl into the save's store; an added zone's from the mod.
        static readonly FieldInfo LooseFiles = typeof(bmg).GetField("a", BindingFlags.Static | BindingFlags.Public);     // bmg.a: also a method name
        static bool FirstVisit(bfc __0, ref bool __result)
        {
            try
            {
                string level;
                if (__0 == null || !Zones.TryFile(__0.Id, __0.Id + "_L1.uzl", out level)) return true;
                string name = __0.Id + "_L1.uzl";
                if (LooseFiles != null && (bool)LooseFiles.GetValue(null))
                {
                    string loose = Path.Combine(d5x.m(), name);
                    __result = !File.Exists(loose);
                    if (__result) File.Copy(level, loose);
                }
                else
                {
                    string key = Path.Combine(d5x.x, name).ToLowerInvariant();
                    __result = !bmg.b(key);
                    if (__result) bmg.a(key, level);
                }
                return false;
            }
            catch (Exception ex) { Log.Warn("zones: first visit: " + ex.Message); return true; }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(ZoneHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            var game = typeof(cnk).Assembly.GetType("d6f", true);     // the game service (internal)
            harmony.Patch(game.GetMethod("aq0", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null), postfix: m("IndexReady"));
            harmony.Patch(typeof(c1a).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string) }, null), prefix: m("ZoneFile"));
            harmony.Patch(game.GetMethod("a", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(bfc) }, null), prefix: m("FirstVisit"));
        }
    }
}
