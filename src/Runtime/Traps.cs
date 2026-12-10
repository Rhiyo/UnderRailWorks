// UnderRailWorks: traps. The game has no dice here: disarming (action ds, ds.fr) compares the character's effective
// Traps skill with the trap's disarm difficulty (ed2.d): skill >= difficulty disarms it, >= difficulty + 20 also
// recovers the trap item, <= difficulty - 15 sets it off ("Critical failure!"), anything between fails. Spotting a trap
// uses a detection score (qw.a(efk): max(Detection x 0.75, Detection x 0.5 + Traps x 0.75)) against the trap's
// detection difficulty, every couple of seconds.
//   Traps.Disarming.Add(this, d => { if (d.Character.HasFeat(feat.Key)) d.Difficulty -= 10; });
//   Traps.DisarmAttempted.Add(this, r => { if (r.Outcome == DisarmOutcome.CriticalFailure) Notify.OverPlayer("Ouch"); });
//   Traps.ModifyDetection.Add(this, t => { if (t.Character.IsPlayer) t.Score += 5; });
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // How disarming a trap went: disarmed, disarmed and recovered, failed, or set off.
    public enum DisarmOutcome { Disarmed = 0, Recovered = 1, Failed = 2, CriticalFailure = 3 }

    // A disarm attempt about to be decided: change Difficulty for this attempt only (the trap keeps its own), or Cancel
    // (nothing happens; the action ends).
    public sealed class TrapDisarm : Cancellable
    { internal TrapDisarm() { }
        // Who is disarming.
        public Character Character { get; internal set; }
        // The trap itself (who spotted it, its difficulties).
        public Trap Trap { get; internal set; }
        // The trap's map position (tiles).
        public Vector3 Position { get; internal set; }
        public int Skill { get; internal set; }          // the character's effective Traps skill
        // The trap's disarm difficulty for this attempt: Skill >= it disarms, >= it + 20 also recovers the trap (when it
        // has an item to give back), <= it - 15 sets it off. Change it (the trap keeps its own).
        public int Difficulty { get; set; }
        public bool OwnTrap { get; internal set; }       // the character's own trap: always disarmed (recovered if it has an item)
    }

    // A trap a character has just spotted (the player sees "Trap detected!").
    public sealed class TrapSpotted
    { internal TrapSpotted() { }
        // Who spotted it.
        public Character Character { get; internal set; }
        // The trap's map position (tiles).
        public Vector3 Position { get; internal set; }
        // The trap's detection difficulty (what the detection score was against).
        public int DetectDifficulty { get; internal set; }
        // The trap's disarm difficulty.
        public int DisarmDifficulty { get; internal set; }
        // The trap itself.
        public Trap Trap { get; internal set; }
    }

    // Arguments of Traps.DisarmAttempted: who tried, the skill against the difficulty, and the outcome.
    public sealed class TrapDisarmResult
    { internal TrapDisarmResult() { }
        // Who tried.
        public Character Character { get; internal set; }
        // The trap itself (after a disarm it may be gone from the world; Position stays as it was).
        public Trap Trap { get; internal set; }
        // The trap's map position (tiles).
        public Vector3 Position { get; internal set; }
        // The character's effective Traps skill at the attempt.
        public int Skill { get; internal set; }
        // The difficulty the attempt was against (after Traps.Disarming's changes).
        public int Difficulty { get; internal set; }
        // How it went, worked out by Works with the game's rule from Skill and Difficulty (the character's own trap:
        // always disarmed; Recovered only when the trap has an item to give back).
        public DisarmOutcome Outcome { get; internal set; }
    }

    // A trap in the world (laid by a character or placed in the map).
    public sealed class Trap
    { internal Trap() { }
        internal c5x Entity; internal ed2 Aspect;
        // Its map position (tiles).
        public Vector3 Position { get { return Entity.Location; } }
        // The detection difficulty a character's trap detection score is against.
        public int DetectDifficulty { get { return TrapHooks.Detect(Aspect); } }
        // The disarm difficulty, as saved (Traps.Disarming's changes don't stay).
        public int DisarmDifficulty { get { return TrapHooks.Get(Aspect); } }
        // Has this character spotted it (or laid it).
        public bool KnownTo(Character c) { return c != null && c.Entity != null && TrapHooks.Spotted(Aspect).Contains(c.Entity.qe()); }
        // Marks it spotted by a character, as the game's trap scan does when it succeeds (the character's id into
        // the trap's spotted-by set, which KnownTo reads and the save keeps); for the player it is also discovered, so it
        // shows on the map and can be clicked (the game's reveal). Without the scan's extras: no "Trap detected!"
        // line, no stop, and Traps.Spotted doesn't run. False: not a character, or it knew the trap already (and, for
        // the player, it was shown already).
        public bool Reveal(Character who)
        {
            var c = who == null ? null : who.Entity as c5x;
            if (c == null || c.GetAspect<amc>() == null) return false;
            bool added = TrapHooks.Spotted(Aspect).Add(c.qe());
            bool shown = who.IsPlayer && !Aspect.j() && Aspect.a(c, false);
            return added || shown;
        }
        // Shown to the player: the trap's discovered flag, set by the player's scan or Reveal.
        public bool IsDiscovered { get { return Aspect.j(); } }
        // The character tries to disarm it, as clicking the trap does: the game's disarm capability, queued as
        // the character's next action (it walks there first; the game's checks and time). False if it can't be queued.
        public bool Disarm(Character who)
        {
            var c = who == null ? null : who.Entity as c5x;
            var data = c == null ? null : c.GetAspect<amc>();
            var cap = dgk.Get<bb3>();     // what a click on a trap uses (dka: a trap under the cursor -> bb3)
            if (data == null || cap == null) return false;
            var proxy = ecf.a(cap, new eru(new Ouroboros.Playfield.References.EntityAspectReference<amc, amc>(data)), null) as eu7;
            return proxy != null && cp.b(proxy, c, Entity) != null;
        }
    }

    // A character's trap detection score (the game's: Detection and the Traps skill), against each trap's difficulty.
    public sealed class TrapScore
    {
        internal TrapScore() { }
        // Whose detection it is.
        public Character Character { get; internal set; }
        // The detection score so far (set it to change it; below 0 counts as 0).
        public int Score { get; set; }
    }

    // Traps: the traps in the current zone, and characters' trap detection.
    public static class Traps
    {
        // A disarm attempt is about to be decided (change its Difficulty, or Cancel); Traps.DisarmAttempted gets the outcome.
        public static readonly Hook<Action<TrapDisarm>> Disarming = new Hook<Action<TrapDisarm>>("Traps.Disarming");
        // A disarm attempt was decided: who, the skill against the difficulty, the outcome (TrapDisarmResult.Outcome:
        // disarmed or recovered, but also failed or set off). Not after a cancelled one.
        public static readonly Hook<Action<TrapDisarmResult>> DisarmAttempted = new Hook<Action<TrapDisarmResult>>("Traps.DisarmAttempted");
        // A character spotted a trap (its scan every couple of seconds; the player's included): it now knows it
        // (Trap.KnownTo); for the player the game also discovers it (Trap.IsDiscovered: shown on the map).
        public static readonly Hook<Action<TrapSpotted>> Spotted = new Hook<Action<TrapSpotted>>("Traps.Spotted");

        // The traps in the current zone (all its areas).
        public static IList<Trap> InZone
        {
            get
            {
                var list = new List<Trap>();
                var zone = Areas.CurrentZone();
                if (zone == null) return list;
                foreach (var area in zone.Areas)
                    foreach (var e in area.Entities)
                    {
                        var c = e as c5x; var t = c == null ? null : c.GetAspect<b4h>() as ed2;
                        if (t != null) list.Add(new Trap { Entity = c, Aspect = t });
                    }
                return list;
            }
        }

        // A character's trap detection score (the player's is then x1.25 against the trap's difficulty): each handler
        // sees the score the earlier ones left and changes TrapScore.Score (below 0 counts as 0). Also what the
        // character sheet shows.
        public static readonly Hook<Action<TrapScore>> ModifyDetection = new Hook<Action<TrapScore>>("Traps.ModifyDetection");
    }
}

namespace UnderRailWorks.Internal
{
    static class TrapHooks
    {
        sealed class State { public ed2 Trap; public int Difficulty; public TrapDisarm Attempt; }
        // ed2.d: the disarm difficulty (a field and a method share the name).
        static readonly FieldInfo DisarmDifficulty = typeof(ed2).GetField("d", BindingFlags.Instance | BindingFlags.Public);
        internal static int Get(ed2 t) { return (int)DisarmDifficulty.GetValue(t); }
        internal static int Detect(ed2 t) { return (int)DetectField.GetValue(t); }
        internal static HashSet<Guid> Spotted(ed2 t) { return (HashSet<Guid>)SpottedBy.GetValue(t); }
        static void Set(ed2 t, int v) { DisarmDifficulty.SetValue(t, v); }

        static bool Disarming(ds __instance, ref dc4 __result, ref State __state)
        {
            __state = null;
            if (!Traps.Disarming.Any && !Traps.DisarmAttempted.Any) return true;
            try
            {
                var ctx = __instance.vg();
                var target = ctx == null ? null : ctx.h() as c5x;
                var actor = ctx == null ? null : ctx.q();
                var trap = target == null ? null : target.GetAspect<b4h>() as ed2;
                var who = actor == null ? null : actor.GetAspect<amc>();
                if (trap == null || who == null) return true;
                var data = who.aa();
                int difficulty = Get(trap);
                var e = new TrapDisarm { Character = Character.Of(actor), Trap = new Trap { Entity = target, Aspect = trap }, Position = Character.Of(target).Position, Skill = data.Skills.Get<c0b>().g(), Difficulty = difficulty, OwnTrap = trap.a() == who };
                __state = new State { Trap = trap, Difficulty = difficulty, Attempt = e };
                if (Traps.Disarming.Any) Traps.Disarming.Run(h => h(e));
                if (e.Cancelled) { __state = null; __result = dc4.c; return false; }
                if (e.Difficulty != difficulty) Set(trap, e.Difficulty);     // for this attempt; put back in the finalizer
            }
            catch (Exception ex) { Log.Warn("traps: " + ex.Message); }
            return true;
        }

        static Exception Disarmed(State __state, Exception __exception)
        {
            if (__state == null) return __exception;
            var e = __state.Attempt;
            try
            {
                Set(__state.Trap, __state.Difficulty);
                if (__exception == null && Traps.DisarmAttempted.Any)
                {
                    // As the game (ds): recovered only when the trap has an item to give back.
                    var item = __state.Trap == null ? null : __state.Trap.e();
                    bool recoverable = item != null && item.TrapItem != null;
                    var outcome = recoverable && (e.OwnTrap || e.Skill >= e.Difficulty + 20) ? DisarmOutcome.Recovered : e.OwnTrap || e.Skill >= e.Difficulty ? DisarmOutcome.Disarmed
                        : e.Skill <= e.Difficulty - 15 ? DisarmOutcome.CriticalFailure : DisarmOutcome.Failed;
                    var r = new TrapDisarmResult { Character = e.Character, Trap = e.Trap, Position = e.Position, Skill = e.Skill, Difficulty = e.Difficulty, Outcome = outcome };
                    Traps.DisarmAttempted.Run(h => h(r));
                }
            }
            catch (Exception ex) { Log.Warn("traps: " + ex.Message); }
            return __exception;
        }

        // amc.a(List<ak1>): a character's scan of the tiles around it. Traps not yet spotted by it before, spotted after.
        static readonly FieldInfo SpottedBy = typeof(ed2).GetField("a", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
        static readonly FieldInfo DetectField = typeof(ed2).GetField("c", BindingFlags.Instance | BindingFlags.Public);
        static void Scanning(amc __instance, List<ak1> __0, ref List<KeyValuePair<c5x, ed2>> __state)
        {
            __state = null;
            if (!Traps.Spotted.Any || __0 == null) return;
            try
            {
                var id = ((b0b)__instance.a8()).qe();
                foreach (var tile in __0)
                    foreach (var e in tile.Entities)
                    {
                        var c = e as c5x; var trap = c == null ? null : c.GetAspect<b4h>() as ed2;
                        if (trap == null || ((HashSet<Guid>)SpottedBy.GetValue(trap)).Contains(id)) continue;
                        (__state ?? (__state = new List<KeyValuePair<c5x, ed2>>())).Add(new KeyValuePair<c5x, ed2>(c, trap));
                    }
            }
            catch (Exception ex) { Log.Warn("traps: " + ex.Message); }
        }
        static void Scanned(amc __instance, List<KeyValuePair<c5x, ed2>> __state)
        {
            if (__state == null) return;
            try
            {
                var id = ((b0b)__instance.a8()).qe();
                Character who = null;
                foreach (var kv in __state)
                {
                    if (!((HashSet<Guid>)SpottedBy.GetValue(kv.Value)).Contains(id)) continue;
                    if (who == null) who = Character.Of((b0b)__instance.a8());
                    var e = new TrapSpotted { Character = who, Position = Character.Of(kv.Key).Position, DetectDifficulty = (int)DetectField.GetValue(kv.Value), DisarmDifficulty = Get(kv.Value), Trap = new Trap { Entity = kv.Key, Aspect = kv.Value } };
                    Traps.Spotted.Run(h => h(e));
                }
            }
            catch (Exception ex) { Log.Warn("traps: " + ex.Message); }
        }

        // The detection score qw.a(efk), called only by the scan amc.a(List<ak1>) and the character sheet dm1.b(): a
        // postfix applies Traps.ModifyDetection to the game's value. A tiny method the JIT would inline, but Harmony marks
        // what it patches NoInline, and it is patched before its callers are (Install): measured Dec 2 2026, the postfix
        // ran for every call, 101 = 99 scans + 2 character sheets (docs/internal/hooks.md, "Small methods and the JIT").
        // In Nov 2026 a postfix on it never ran in the scan; the two callers were then rewritten to call a helper.
        static readonly MethodInfo ScoreMethod = typeof(qw).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(efk) }, null);
        static void Scored(efk __0, ref int __result)
        {
            if (!Traps.ModifyDetection.Any) return;
            try
            {
                var who = Combat.OfData(__0);
                if (who == null) return;
                var score = new TrapScore { Character = who, Score = __result };
                Traps.ModifyDetection.Run(h => h(score));
                __result = Math.Max(0, score.Score);
            }
            catch (Exception ex) { Log.Warn("traps: " + ex.Message); }
        }

        // e5y(amc owner, object item): a mine's explosion source, made when the mine goes off (uo.kr). For an owner with a
        // player sheet (e3q) the game refers to "the player" (dsx: the current game's player sheet), not to the owner:
        // in a game with one player sheet that is the same. A character built from a .char file (World.SpawnFromCharacterFile,
        // a co-op joiner's) has one too, so its mine hurt, provoked and was told as the player's (measured Dec 10: a joined
        // character's frag mine "asd's frag mine hits ...", the attacker the host's character). Such an owner is
        // referred to as itself, as any other character is.
        static readonly FieldInfo MineSource = typeof(e5y).GetField("a", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly),
            MineItem = typeof(e5y).GetField("b", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        static void MineSourceMade(e5y __instance, amc __0, object __1)
        {
            try
            {
                if (__0 == null || !(__0.aa() is e3q) || MineSource == null) return;
                var game = bpo.GetService<cnk>(); var state = game == null ? null : game.aqu();
                if (state == null || ReferenceEquals(state.v(), __0.aa())) return;     // the player's own: the game's reference is right
                var owner = new eru(new Ouroboros.Playfield.References.EntityAspectReference<amc, amc>(__0));
                MineSource.SetValue(__instance, owner);
                var item = __1 as coh;
                if (item != null && MineItem != null) MineItem.SetValue(__instance, new cuj(owner, item));
            }
            catch (Exception ex) { Log.Warn("traps: mine source: " + ex.Message); }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(TrapHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            var mineSource = typeof(e5y).GetConstructor(BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(amc), typeof(object) }, null);
            if (mineSource != null) harmony.Patch(mineSource, postfix: m("MineSourceMade")); else Log.Write("traps: the mine source wasn't found: a mine of a character with a player sheet counts as the player's");
            // The score first: a caller's replacement compiled before it is patched could inline it.
            harmony.Patch(ScoreMethod, postfix: m("Scored"));
            harmony.Patch(typeof(ds).GetMethod("fr", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(TimeSpan), typeof(TimeSpan) }, null), prefix: m("Disarming"), finalizer: m("Disarmed"));
            harmony.Patch(typeof(amc).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(List<ak1>) }, null), prefix: m("Scanning"), postfix: m("Scanned"));
        }
    }
}
