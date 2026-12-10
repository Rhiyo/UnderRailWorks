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
    public sealed class WorldObject
    {
        internal readonly c5x Entity;
        internal WorldObject(c5x e) { Entity = e; }
        // The game's own id for the object (kept in saves), as World.ObjectById and Character.UseObject take it.
        public string EntityId { get { return Entity.qe().ToString(); } }
        // Its name, as the game holds it for the entity: the label shown when it is hovered (empty for plain
        // scenery such as wall pieces). Set: renames this one object (as a placement's Name does; a game object
        // keeps it in saves; not in a copy of another game outside Simulation.Apply).
        public string Name { get { return Entity.y8(); } set { if (!Simulation.Refuses("WorldObject.Name")) Entity.q(value ?? ""); } }
        // Its map position: the middle of its box (Location + Size / 2: tiles, Z halfway up it).
        public Vector3 Position { get { return Entity.aj(); } }
        // The area of the zone it is in (null: off the map).
        public Area Area { get { return Area.Of(Entity.Area); } }

        // It has a switch (light switches, power switches...).
        public bool HasSwitch { get { return Entity.GetAspect<axh>() != null; } }
        // The switch is on (its own setting, whether its grid is powered or not). False without a switch.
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
        public ObjectLock Lock { get { var l = Entity.GetAspect<d2b>(); return l == null ? null : new ObjectLock(l); } }

        // Takes it off the map (a copy following its original: destroyed or set off there; one from World.SpawnObject
        // or World.SpawnCopy for good). False: already off the map, or in a copy of another game outside
        // Simulation.Apply.
        public bool Remove()
        {
            if (Simulation.Refuses("WorldObject.Remove")) return false;
            bool removed;
            if (World.DespawnPlaced(Entity, out removed)) return removed;
            if (Entity.Area == null) return false;
            Entity.an();
            return true;
        }

        // Its trap (a trap or mine laid by a character, or one placed in the map), null if it isn't one.
        public Trap Trap { get { var t = Entity.GetAspect<b4h>() as ed2; return t == null ? null : new Trap { Entity = Entity, Aspect = t }; } }

        // Low-level: what it looks like and how it stands, as one line of text (no tabs or line breaks), for
        // World.SpawnCopy in another game of the same game build (a co-op joiner's copy of the host's world): its id,
        // area, name, place and size, how it is drawn (its sprites, opacity, tint, draw order), what it blocks, and
        // whether it is hidden until spotted, with a trap's difficulties and whether the player has discovered it. Not
        // in it: what it does (triggers, map actions, a container's items, lights, a trap's owner and who has spotted
        // it). The text is Works' own and may change between Works builds: only pass it between games running the
        // same Works and game build. Null if it is off the map.
        public string Snapshot() { return Entity.Area == null ? null : ObjectCopies.Snapshot(Entity); }

        // Low-level: the part of it the game's map scripts change in place, as one line of text (no tabs or line
        // breaks): its map position, what it blocks (its tile formation codes, which the game's walking, sight and shot
        // checks read), its opacity (scripts hide and show scenery by it: 0 hidden, empty the sprite's own) and the
        // frames of its sprites (a gate open or shut). Compare it between updates to see a change, and set it on a copy
        // with SetSceneryState. The text is Works' own: only pass it between games running the same Works build.
        public string SceneryState { get { return ObjectCopies.State(Entity); } }

        // Low-level: sets what SceneryState gave (from this object or its original in another game): its place,
        // what it blocks (the tiles under it are told, as the game's scripts do), opacity and frames. Parts already so
        // are left alone. False: off the map, state not one of SceneryState's, or in a copy of another game
        // (Simulation.IsMirror) outside Simulation.Apply.
        public bool SetSceneryState(string state)
        {
            if (Entity.Area == null || Simulation.Refuses("WorldObject.SetSceneryState")) return false;
            return ObjectCopies.SetState(Entity, state);
        }
    }

    public static partial class World
    {
        // The current zone's objects that aren't characters and have state a player can change (a switch or a lock).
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

        // Every object of the current zone that isn't a character (walls, floors, props, traps, loot bags...), in one
        // pass: World.ObjectIds as objects. Unlike World.Objects, not only those with a switch or a lock.
        public static IList<WorldObject> AllObjects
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
                        if (c != null && c.GetAspect<amc>() == null) list.Add(new WorldObject(c));
                    }
                return list;
            }
        }

        // Low-level: a passive copy of an object from WorldObject.Snapshot (taken in another game of the same game and
        // Works build: a co-op joiner's copy of something the host's game made during play, such as a trap or mine
        // laid, or scenery a script added), with the original's id, so World.ObjectById finds it by the original's.
        // Put in the area of the current zone the snapshot names, drawn as the original was, blocking what it blocked,
        // hidden until spotted as it was (a trap: Trap's difficulties and IsDiscovered as the original's). It does
        // nothing: no triggers (a trap here never goes off), no map actions, no items; and like World.SpawnObject it
        // is never saved (taken out around saves) and is gone when the zone is left. An object with that id already
        // in the zone is returned as it is. Null: no game, no such area in the current zone, a snapshot this build
        // can't read, or in a copy of another game (Simulation.IsMirror) outside Simulation.Apply.
        public static WorldObject SpawnCopy(string snapshot)
        {
            if (string.IsNullOrEmpty(snapshot) || Simulation.Refuses("World.SpawnCopy")) return null;
            var e = ObjectCopies.Spawn(snapshot);
            return e == null ? null : new WorldObject(e);
        }

        // An object of the current zone by id (any non-character), or null (none, not an id, or no player in a game).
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
