// UnderRailWorks: the game's visual effects (sparks, explosions, smoke...) played on the map. The game's side:
// - An effect is an entity blueprint under data/meta/playfield/blueprints/locale/effects (.upeb), with an animation
//   (cd0) and a cycling aspect (dha). boj.a(area, location, direction, name, loops, ms) makes one from
//   "locale\effects\<name>", adds it to the area and starts dha.a(null, loops, ms), which queues e3t on the zone's
//   action manager: it steps the animation and takes the entity off the map (an()) after `loops` cycles or after `ms`
//   (0: no limit for that one). The game plays its own one-off effects so (afr: "ExplosionSmall", 1 loop).
// - Both are stock game types: a save made while one plays keeps it, as it keeps the game's own, and e3t finishes it
//   after loading (in the stock game too).
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // The game's visual effects (sparks, electricity, explosions, smoke, splashes...) played at a place on the map.
    public static class VisualEffects
    {
        const string Prefix = "effects\\";

        // Every effect name VisualEffects.Play takes: the game's effect blueprints (World.Blueprints under "effects\"),
        // without that folder, lower case, sorted ("electricity", "electricitycreep", "empblast", "smallspark"...; 261
        // in the game, measured). A copy. A few have no animation of their own ("spark", "shortcircuited": Play
        // refuses them, measured).
        public static IList<string> Names
        {
            get { return World.Blueprints.Where(b => b.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)).Select(b => b.Substring(Prefix.Length).ToLowerInvariant()).ToList(); }
        }

        // Low-level: plays effect `name` (VisualEffects.Names, any case) in an area of the current zone, centred on a
        // map position (tiles with fractions; Z its height above the floor), as the game plays its own (boj.a): a game
        // entity that steps its animation and takes itself off the map after `loops` runs of it, or after `seconds`
        // (whichever comes first; 0 for no limit on that one, not both). Being the game's own kind, a save made while it
        // plays keeps it and it finishes after loading, as the game's own effects do (measured: a 12-second one saved
        // a second in was still playing after the load, and gone 20 s later; the stock game loads such a save, as
        // tools/smoketest/noise.sh checks). False: no name or no such effect,
        // the area isn't one of the current zone's, loops and seconds both 0, or the effect has no animation to cycle
        // (it isn't put on the map then).
        public static bool Play(string name, Area area, Vector3 at, int loops = 1, double seconds = 0)
        {
            if (string.IsNullOrEmpty(name) || area == null || (loops <= 0 && seconds <= 0)) return false;
            var zone = Areas.CurrentZone();
            if (zone == null || area.Game.Zone != zone) return false;
            try
            {
                var e = boj.a(area.Game, at, null, name, Math.Max(loops, 0), Math.Max(seconds, 0) * 1000.0);
                if (e == null || e.Area == null)
                {
                    Log.Write("effects: " + name + (e == null ? ": no such effect" : ": no animation to play"));
                    return false;
                }
                var size = e.Size;
                e.Location = new Vector3(at.X - size.X / 2, at.Y - size.Y / 2, at.Z);     // centred, as boj centres one on a creature
                return true;
            }
            catch (Exception ex) { Log.Warn("effects: " + name + ": " + ex.Message); return false; }
        }

        // Intent-level: plays effect `name` once in the middle of a tile of the player's area (Works chooses where and
        // how long: today centred on the tile, on the floor, one run of its animation). Built on VisualEffects.Play.
        // False as Play, or with no player.
        public static bool PlayAt(string name, Point tile)
        {
            var p = World.Player;
            var area = p == null ? null : p.Area;
            return area != null && Play(name, area, new Vector3(tile.X + 0.5f, tile.Y + 0.5f, 0), 1);
        }
    }
}
