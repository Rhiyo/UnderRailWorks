// UnderRailWorks: stealth detection. The game's side (measured from its code): each NPC's vision scans 2-3 times a
// second; for a sneaking character in view, bui.a(target, detection, stealth, distance, sight range, angle from the
// observer's facing, light, darkvision) gives how fast the observer's awareness rises (positive) or falls (negative);
// awareness passes unaware -> suspicious -> detected in the observer's own state (cn8). A non-sneaking character is
// seen at once, and so is one whose stealth is far below the detection (bui.a(detection, stealth): 15 points lower
// and at most 0.4 of it). Nothing here is saved, but Stealth.MakeNoise's requests (Ai.Investigate) are, in the NPCs'
// AI properties, as a stock type.
//   Stealth.ModifyDetection.Add(this, d => { if (d.Target.IsPlayer) d.Rate *= 0.5; });     // half as quick to notice
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// Arguments of Stealth.ModifyDetection: one scan of an observer against a sneaking character; Rate can be changed.
public sealed class Detection
{ internal Detection() { }
    // The sneaking character (null if Works can't tell who it is). The observer isn't known here: the game's rule
    // only takes its numbers.
    public Character Target { get; internal set; }
    // The observer's detection, as the game counts it.
    public int ObserverDetection { get; internal set; }
    // The target's stealth, as the game counts it.
    public int TargetStealth { get; internal set; }
    // The distance from the observer to the target, in tiles.
    public double Distance { get; internal set; }
    // The observer's sight range, in tiles.
    public double SightRange { get; internal set; }
    // The angle off the observer's facing (degrees).
    public double Angle { get; internal set; }
    // The light on the target (0 dark .. 1).
    public double Light { get; internal set; }
    // The observer has darkvision.
    public bool Darkvision { get; internal set; }
    // Awareness gained per scan step (negative: losing track). Change it.
    public double Rate { get; set; }
}

// Arguments of Stealth.ModifyInstant: whether the observer sees the sneaking character at once; Instant can be changed.
public sealed class InstantDetection
{ internal InstantDetection() { }
    // The observer's detection, as the game counts it. Neither character is known here: the game's check only takes
    // the two numbers.
    public int ObserverDetection { get; internal set; }
    // The sneaking character's stealth, as the game counts it.
    public int TargetStealth { get; internal set; }
    // The game's verdict: the stealth is hopeless against this observer. Change it.
    public bool Instant { get; set; }
}

// Stealth detection: how fast observers notice a sneaking character, and what an observer notices of the player.
public static partial class Stealth
{
    // Each scan of an observer against a sneaking character in view: change how fast its awareness rises (Rate).
    // Also run by Stealth.Notice and NoticesAt, with the distances they try.
    public static readonly Hook<Action<Detection>> ModifyDetection = new Hook<Action<Detection>>("Stealth.ModifyDetection");
    // The game's check whether an observer sees a sneaking character at once (stealth far below its detection):
    // change the verdict (Instant). Also asked by Stealth.Notice and NoticesAt.
    public static readonly Hook<Action<InstantDetection>> ModifyInstant = new Hook<Action<InstantDetection>>("Stealth.ModifyInstant");

    // Intent-level: a noise at tile in the player's area (a distraction): every character there within radius tiles
    // of it (straight-line map distance, walls not counted, as the game's own noise has no hearing check) whose AI
    // can investigate (Ai.CanInvestigate) is sent to look (Ai.Investigate), any attitude, except the player's party
    // (Party.Contains) and characters in a fight (Combat.IsFighting). Returns who was sent, nearest first (empty with
    // no player or nobody in range). Built on Ai.Investigate: who hears what may change; the low-level members don't.
    public static IList<Character> MakeNoise(Point tile, int radius)
    {
        var sent = new List<Character>();
        var p = World.Player;
        var area = p == null ? null : p.Area;
        if (area == null || radius < 0) return sent;
        var at = new Vector2(tile.X, tile.Y);
        foreach (var c in World.Characters
            .Where(c => !c.IsPlayer && c.Area == area)
            .Select(c => new { c, d = Vector2.Distance(new Vector2(c.Position.X, c.Position.Y), at) })
            .Where(x => x.d <= radius).OrderBy(x => x.d).Select(x => x.c))
        {
            if (Party.Contains(c) || Combat.IsFighting(c)) continue;
            if (Ai.Investigate(c, tile)) sent.Add(c);
        }
        return sent;
    }
}

static class StealthHooks
{
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        const BindingFlags st = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(StealthHooks).GetMethod(n, st));
        harmony.Patch(typeof(bui).GetMethod("a", st, null, new[] { typeof(efk), typeof(int), typeof(int), typeof(double), typeof(double), typeof(double), typeof(double), typeof(bool) }, null), postfix: m("Rate"));
        harmony.Patch(typeof(bui).GetMethod("a", st, null, new[] { typeof(int), typeof(int) }, null), postfix: m("Instant"));
    }

    static void Rate(efk __0, int __1, int __2, double __3, double __4, double __5, double __6, bool __7, ref double __result)
    {
        if (!Stealth.ModifyDetection.Any) return;
        try
        {
            var d = new Detection { Target = Combat.OfData(__0), ObserverDetection = __1, TargetStealth = __2, Distance = __3, SightRange = __4, Angle = __5, Light = __6, Darkvision = __7, Rate = __result };
            Stealth.ModifyDetection.Run(h => h(d));
            __result = d.Rate;
        }
        catch (Exception ex) { Log.Warn("stealth: " + ex.Message); }
    }

    static void Instant(int __0, int __1, ref bool __result)
    { try {
        if (!Stealth.ModifyInstant.Any) return;
        var d = new InstantDetection { ObserverDetection = __0, TargetStealth = __1, Instant = __result };
        Stealth.ModifyInstant.Run(h => h(d));
        __result = d.Instant;
    } catch (Exception ex_) { PatchGuard.Failed("Stealth.Instant", ex_); }
    }
}
}
