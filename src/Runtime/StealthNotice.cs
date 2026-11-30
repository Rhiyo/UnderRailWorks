// UnderRailWorks: how close the player (or any target) can get to a character before it starts noticing them, by the
// game's own detection rule (cn8, the AI's sensor, each scan: bui.a(target, observer Detection, target Stealth skill, distance,
// observer SightRange, angle from the observer's facing, the target's light, observer darkvision) > 0 means the
// observer is noticing; bui.a(detection, stealth) true means it spots a sneaking target at once). Works calls the
// same functions with the distance changed to find where the rate turns positive. Nothing is changed or rolled.
//   var n = Stealth.Notice(enemy);
//   if (n != null) Log.Info(enemy.Name + (n.Noticing ? " is noticing you" : " notices you within " + n.Within + " tiles"));
using System;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // An observer's view of a target now (Stealth.Notice): distance, sight range and whether it is noticing the target.
    public sealed class Notice
    { internal Notice() { }
        public double Distance { get; internal set; }     // tiles from the observer to the target now
        public double SightRange { get; internal set; }   // the observer's
        public bool Instant { get; internal set; }        // its Detection beats the target's Stealth so far it sees it at once
        public double Within { get; internal set; }       // from here in (same light and angle) it gains on the target (0: never)
        // The observer is noticing the target now: within its sight range when Instant, otherwise within Within.
        public bool Noticing { get { return Instant ? Distance <= SightRange : Distance <= Within; } }
    }

    public static partial class Stealth
    {
        // The observer's view of the player as they stand now: Stealth.Notice(observer, World.Player). Null: no player,
        // or as that.
        public static Notice Notice(Character observer) { var p = World.Player; return p == null ? null : Notice(observer, p); }

        // The observer's view of any target as it stands now (the player, a companion, another NPC), by the rule for a
        // sneaking character (whether or not the target sneaks; walls between aren't checked; the target's Stealth
        // skill, light and position). Null: no observer or target, the same character, or not characters.
        public static Notice Notice(Character observer, Character target)
        {
            try
            {
                var v = NoticeSetup.Of(observer, target);
                if (v == null) return null;
                double distance = bnx.a(d6e.a(v.Obs.aj()), v.Me);
                double angle = bnx.a(d6e.b(v.Obs.Location), v.Obs.VisualDirection, d6e.b(v.Me.Location));
                double light = v.Me.l();
                if (bui.a(v.Detection, v.Stealth)) return new Notice { Distance = distance, SightRange = v.SightRange, Instant = true, Within = v.SightRange };
                // The rate falls with distance: the largest distance (0.1-tile steps) where it's still positive.
                double within = 0;
                for (double d = v.SightRange; d > 0; d -= 0.1)
                    if (bui.a(v.T, v.Detection, v.Stealth, d, v.SightRange, angle, light, v.O.Darkvision) > 0) { within = Math.Round(d, 1); break; }
                return new Notice { Distance = distance, SightRange = v.SightRange, Within = within };
            }
            catch (Exception ex) { UnderRailWorks.Internal.Log.Write("stealth: notice: " + ex.Message); return null; }
        }

        // Whether the observer would gain on the player if the player stood on that tile now:
        // Stealth.NoticesAt(observer, World.Player, tile). False with no player, or as that.
        public static bool NoticesAt(Character observer, Point tile) { var p = World.Player; return p != null && NoticesAt(observer, p, tile); }

        // Whether the observer would gain on target if the target stood on that tile now, in the light the target stands
        // in now (the game's detection rule with that tile's distance and angle; walls between aren't checked). For
        // drawing where an enemy would notice someone: one rule check per tile, no search. False also beyond its sight
        // range, with no observer or target, or when they are the same character.
        public static bool NoticesAt(Character observer, Character target, Point tile)
        {
            try
            {
                var v = NoticeSetup.Of(observer, target);
                if (v == null) return false;
                double distance = bnx.a(d6e.a(v.Obs.aj()), tile);
                if (distance > v.SightRange) return false;
                if (bui.a(v.Detection, v.Stealth)) return true;
                double angle = bnx.a(d6e.b(v.Obs.Location), v.Obs.VisualDirection, new Vector2(tile.X, tile.Y));
                return bui.a(v.T, v.Detection, v.Stealth, distance, v.SightRange, angle, v.Me.l(), v.O.Darkvision) > 0;
            }
            catch (Exception ex) { UnderRailWorks.Internal.Log.Write("stealth: notices at: " + ex.Message); return false; }
        }
    }
}

namespace UnderRailWorks.Internal
{
    // What Stealth.Notice and NoticesAt read from both characters (the observer's Detection and sight range, the
    // target's Stealth skill a2n).
    sealed class NoticeSetup
    {
        internal c5x Obs, Me; internal efk O, T;
        internal int Detection, Stealth; internal double SightRange;
        internal static NoticeSetup Of(Character observer, Character target)
        {
            if (observer == null || target == null || observer.Entity == target.Entity) return null;
            var obs = observer.Entity as c5x; var me = target.Entity as c5x;
            var o = observer.GameData; var t = target.GameData;
            if (obs == null || me == null || o == null || t == null) return null;
            return new NoticeSetup { Obs = obs, Me = me, O = o, T = t, Detection = o.Detection, Stealth = t.Skills.Get<a2n>().g(), SightRange = o.SightRange };
        }
    }
}
