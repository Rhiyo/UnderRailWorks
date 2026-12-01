// UnderRailWorks: objects on the map that aren't characters, with the state a player can change: switches (axh: a
// powered switch; its own listeners, e.g. a light switch's lights (bsl), run when it changes, and it keeps its state in
// the game's variables) and locks (d2b: doors and containers), and objects going away (destroyed, set off). The
// game's side:
// - axh.a(c5x who, bool on): the switch's own toggle (m_a on, m_b on and powered); its listeners (g3.aal) run only when
//   the state changes, so setting the same state again does nothing.
// - d2b.e(bool): locked or not (n() reads it), with the lock's own refresh.
// - b0b.an(): out of its area.
// For a copy of another game's world (Simulation.Apply): the same calls set it as the other game has it.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // An object on the map that isn't a character (a switch, a door, a monitor): its name, place, lock and switch
    // state.
    [Preview("multiplayer: built for Co-op so far")]
    public sealed class WorldObject
    {
        internal readonly c5x Entity;
        internal WorldObject(c5x e) { Entity = e; }
        // The game's own id for the object (kept in saves), as World.ObjectById and Character.UseObject take it.
        public string EntityId { get { return Entity.qe().ToString(); } }
        // Its name, as the game holds it for the entity (y8): the label shown when it is hovered (empty for plain
        // scenery such as wall pieces). Set: renames this one object (c5x.q, as a placement's Name does; a game object
        // keeps it in saves; not in a copy of another game outside Simulation.Apply).
        public string Name { get { return Entity.y8(); } set { if (!Simulation.Refuses("WorldObject.Name")) Entity.q(value ?? ""); } }
        // Its map position: the middle of its box (Location + Size / 2, b0b.aj: tiles, Z halfway up it).
        public Vector3 Position { get { return Entity.aj(); } }

        // It has a switch (light switches, power switches...).
        public bool HasSwitch { get { return Entity.GetAspect<axh>() != null; } }
        // The switch is on (its own setting, whether its grid is powered or not; axh.i). False without a switch.
        public bool SwitchOn { get { var s = Entity.GetAspect<axh>(); return s != null && s.i(); } }
        // Turns it on or off as the game's own toggle does (what it switches follows); already so: nothing changes.
        // False: no switch, or in a copy of another game (Simulation.IsMirror) outside Simulation.Apply.
        public bool SetSwitch(bool on)
        {
            var s = Entity.GetAspect<axh>();
            if (s == null || Simulation.Refuses("WorldObject.SetSwitch")) return false;
            if (s.i() != on) s.a(null, on);
            return true;
        }

        // Its lock (doors and containers), null if none.
        public Lock Lock { get { var l = Entity.GetAspect<d2b>(); return l == null ? null : new Lock(l); } }

        // Takes it off the map (a copy following its original: destroyed or set off there; one from World.SpawnObject
        // for good). False: already off the map, or in a copy of another game outside Simulation.Apply.
        public bool Remove()
        {
            if (Simulation.Refuses("WorldObject.Remove")) return false;
            bool removed;
            if (World.DespawnPlaced(Entity, out removed)) return removed;
            if (Entity.Area == null) return false;
            Entity.an();
            return true;
        }
    }

    public static partial class World
    {
        // The current zone's objects that aren't characters and have state a player can change (a switch or a lock).
        [Preview("multiplayer: built for Co-op so far")]
        public static IList<WorldObject> Objects
        {
            get
            {
                var list = new List<WorldObject>();
                var zone = Areas.CurrentZone();
                if (zone == null || zone.Areas == null) return list;
                foreach (var area in zone.Areas)
                    if (area != null && area.Entities != null) foreach (var e in area.Entities)
                    {
                        var c = e as c5x;
                        if (c == null || c.GetAspect<amc>() != null) continue;
                        if (c.GetAspect<axh>() != null || c.GetAspect<d2b>() != null) list.Add(new WorldObject(c));
                    }
                return list;
            }
        }

        // Every object of the current zone that isn't a character, by id (to notice ones that went away).
        [Preview("multiplayer: built for Co-op so far")]
        public static ICollection<string> ObjectIds
        {
            get
            {
                var set = new HashSet<string>();
                var zone = Areas.CurrentZone();
                if (zone == null || zone.Areas == null) return set;
                foreach (var area in zone.Areas)
                    if (area != null && area.Entities != null) foreach (var e in area.Entities)
                    {
                        var c = e as c5x;
                        if (c != null && c.GetAspect<amc>() == null) set.Add(c.qe().ToString());
                    }
                return set;
            }
        }

        // An object of the current zone by id (any non-character), or null (none, not an id, or no player in a game).
        [Preview("multiplayer: built for Co-op so far")]
        public static WorldObject ObjectById(string id)
        {
            Guid g; var p = Player; var area = p == null ? null : p.Area;
            if (area == null || !Guid.TryParse(id ?? "", out g)) return null;
            var zone = Areas.CurrentZone();
            if (zone == null || zone.Areas == null) return null;
            foreach (var a in zone.Areas) { var e = a == null ? null : a.a(g) as c5x; if (e != null && e.GetAspect<amc>() == null) return new WorldObject(e); }
            return null;
        }
    }
}
