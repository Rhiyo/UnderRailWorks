// UnderRailWorks: traps. The game has no dice here: disarming (action ds, ds.fr) compares the character's effective
// Traps skill with the trap's disarm difficulty (ed2.d): skill >= difficulty disarms it, >= difficulty + 20 also
// recovers the trap item, <= difficulty - 15 sets it off ("Critical failure!"), anything between fails. Spotting a trap
// uses a detection score (qw.a(efk): max(Detection x 0.75, Detection x 0.5 + Traps x 0.75)) against the trap's
// detection difficulty, every couple of seconds.
//   Traps.Disarming.Add(this, d => { if (d.Character.HasFeat(feat.Key)) d.Difficulty -= 10; });
//   Traps.Disarmed.Add(this, r => { if (r.Outcome == DisarmOutcome.CriticalFailure) Notify.OverPlayer("Ouch"); });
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
    public enum DisarmOutcome { Disarmed, Recovered, Failed, CriticalFailure }

    // A disarm attempt about to be decided: change Difficulty for this attempt only (the trap keeps its own), or Cancel
    // (nothing happens; the action ends).
    public sealed class TrapDisarm : Cancellable
    { internal TrapDisarm() { }
        // Who is disarming.
        public Character Character { get; internal set; }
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

    // Arguments of Traps.Disarmed: who tried, the skill against the difficulty, and the outcome.
    public sealed class TrapDisarmResult
    { internal TrapDisarmResult() { }
        // Who tried.
        public Character Character { get; internal set; }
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
        // The detection difficulty a character's trap detection score is against (ed2.c).
        public int DetectDifficulty { get { return TrapHooks.Detect(Aspect); } }
        // The disarm difficulty, as saved (Traps.Disarming's changes don't stay) (ed2.d).
        public int DisarmDifficulty { get { return TrapHooks.Get(Aspect); } }
        // Has this character spotted it (or laid it).
        public bool KnownTo(Character c) { return c != null && c.Entity != null && TrapHooks.Spotted(Aspect).Contains(c.Entity.qe()); }
        // Marks it spotted by a character, as the game's trap scan does when it succeeds (amc.a: the character's id into
        // the trap's spotted-by set, which KnownTo reads and the save keeps); for the player it is also discovered, so it
        // shows on the map and can be clicked (b4h.a, the game's reveal). Without the scan's extras: no "Trap detected!"
        // line, no stop, and Traps.Detected doesn't run. False: not a character, or it knew the trap already (and, for
        // the player, it was shown already).
        public bool Reveal(Character who)
        {
            var c = who == null ? null : who.Entity as c5x;
            if (c == null || c.GetAspect<amc>() == null) return false;
            bool added = TrapHooks.Spotted(Aspect).Add(c.qe());
            bool shown = who.IsPlayer && !Aspect.j() && Aspect.a(c, false);
            return added || shown;
        }
        // Shown to the player: the trap's discovered flag (b4h.j), set by the player's scan or Reveal.
        public bool IsDiscovered { get { return Aspect.j(); } }
        // The character tries to disarm it, as clicking the trap does: the game's disarm capability (bb3), queued as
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

    // A character's trap detection score (the game's: Perception and Traps skill), against each trap's difficulty.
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
        // A disarm attempt is about to be decided (change its Difficulty, or Cancel) / was decided (the outcome).
        public static readonly Hook<Action<TrapDisarm>> Disarming = new Hook<Action<TrapDisarm>>("Traps.Disarming");
        // A disarm attempt was decided: who, the skill against the difficulty, the outcome. Not after a cancelled one.
        public static readonly Hook<Action<TrapDisarmResult>> Disarmed = new Hook<Action<TrapDisarmResult>>("Traps.Disarmed");
        // A character spotted a trap (its scan every couple of seconds; the player's included).
        public static readonly Hook<Action<TrapSpotted>> Detected = new Hook<Action<TrapSpotted>>("Traps.Detected");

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
            if (!Traps.Disarming.Any && !Traps.Disarmed.Any) return true;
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
                var e = new TrapDisarm { Character = Character.Of(actor), Position = Character.Of(target).Position, Skill = data.Skills.Get<c0b>().g(), Difficulty = difficulty, OwnTrap = trap.a() == who };
                __state = new State { Trap = trap, Difficulty = difficulty, Attempt = e };
                if (Traps.Disarming.Any) Traps.Disarming.Run(h => h(e));
                if (e.Cancel) { __state = null; __result = dc4.c; return false; }
                if (e.Difficulty != difficulty) Set(trap, e.Difficulty);     // for this attempt; put back in the finalizer
            }
            catch (Exception ex) { Log.Write("traps: " + ex.Message); }
            return true;
        }

        static Exception Disarmed(State __state, Exception __exception)
        {
            if (__state == null) return __exception;
            var e = __state.Attempt;
            try
            {
                Set(__state.Trap, __state.Difficulty);
                if (__exception == null && Traps.Disarmed.Any)
                {
                    // As the game (ds): recovered only when the trap has an item to give back.
                    var item = __state.Trap == null ? null : __state.Trap.e();
                    bool recoverable = item != null && item.TrapItem != null;
                    var outcome = recoverable && (e.OwnTrap || e.Skill >= e.Difficulty + 20) ? DisarmOutcome.Recovered : e.OwnTrap || e.Skill >= e.Difficulty ? DisarmOutcome.Disarmed
                        : e.Skill <= e.Difficulty - 15 ? DisarmOutcome.CriticalFailure : DisarmOutcome.Failed;
                    var r = new TrapDisarmResult { Character = e.Character, Position = e.Position, Skill = e.Skill, Difficulty = e.Difficulty, Outcome = outcome };
                    Traps.Disarmed.Run(h => h(r));
                }
            }
            catch (Exception ex) { Log.Write("traps: " + ex.Message); }
            return __exception;
        }

        // amc.a(List<ak1>): a character's scan of the tiles around it. Traps not yet spotted by it before, spotted after.
        static readonly FieldInfo SpottedBy = typeof(ed2).GetField("a", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
        static readonly FieldInfo DetectField = typeof(ed2).GetField("c", BindingFlags.Instance | BindingFlags.Public);
        static void Scanning(amc __instance, List<ak1> __0, ref List<KeyValuePair<c5x, ed2>> __state)
        {
            __state = null;
            if (!Traps.Detected.Any || __0 == null) return;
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
            catch (Exception ex) { Log.Write("traps: " + ex.Message); }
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
                    Traps.Detected.Run(h => h(e));
                }
            }
            catch (Exception ex) { Log.Write("traps: " + ex.Message); }
        }

        // The detection score qw.a(efk) is tiny, so the JIT inlines it into its callers: a postfix on it never ran for
        // the real scan (measured: the player's score stayed 25 against a 50 trap), and invoking it by reflection runs
        // the original. So its two callers (the scan amc.a(List<ak1>) and the character sheet dm1.b()) are rewritten to
        // call Score, which takes the game's value and applies Traps.ModifyDetection once.
        static readonly MethodInfo ScoreMethod = typeof(qw).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(efk) }, null);
        public static int Score(efk data)
        {
            int v = (int)ScoreMethod.Invoke(null, new object[] { data });
            if (!Traps.ModifyDetection.Any) return v;
            try
            {
                var who = Combat.OfData(data);
                if (who == null) return v;
                var score = new TrapScore { Character = who, Score = v };
                Traps.ModifyDetection.Run(h => h(score));
                return Math.Max(0, score.Score);
            }
            catch (Exception ex) { Log.Write("traps: " + ex.Message); return v; }
        }
        static IEnumerable<HarmonyLib.CodeInstruction> UseScore(IEnumerable<HarmonyLib.CodeInstruction> code, MethodBase __originalMethod)
        {
            var score = typeof(TrapHooks).GetMethod("Score", BindingFlags.Static | BindingFlags.Public);
            int n = 0;
            foreach (var i in code)
            {
                if (i.opcode == System.Reflection.Emit.OpCodes.Call && Equals(i.operand, ScoreMethod)) { i.operand = score; n++; }
                yield return i;
            }
            if (n != 1) Log.Write("traps: " + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name + ": the detection score call found " + n + " times");
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(TrapHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(ds).GetMethod("fr", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(TimeSpan), typeof(TimeSpan) }, null), prefix: m("Disarming"), finalizer: m("Disarmed"));
            harmony.Patch(typeof(dm1).GetMethod("b", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null), transpiler: m("UseScore"));
            harmony.Patch(typeof(amc).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(List<ak1>) }, null), prefix: m("Scanning"), postfix: m("Scanned"), transpiler: m("UseScore"));
        }
    }
}
