// UnderRailWorks: deaths that don't have to happen, and game over on the mod's terms (co-op downed players, a second
// chance, a respawn).
//   Combat.Dying.Add(this, d => { if (d.Character.IsPlayer) d.Cancel(); });   // left at 1 health instead
//   GameEvents.GameEnding.Add(this, g => g.Cancel());                          // the game goes on
//   Session.EndGame();                                                            // the game's own game over, now
// The game's side: every death goes through efk.a(cwt, cru, bool) (blows and scripts: Dead set, the death event, the
// dying action d3q, a corpse); the game over is dgz.cr(f8), which calls dka.y() for any character of the player's
// faction (a co-op partner's death would end the game).
using System;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Arguments of Combat.Dying: the character about to die (Cancel: it lives on), and who killed it.
    public sealed class DeathAttempt : Cancellable
    {
        internal DeathAttempt() { }
        // The character about to die.
        public Character Character { get; internal set; }
        // Who dealt the blow, when known (found by the blow's attacker Uid among the zone's characters); null for most
        // scripted deaths.
        public Character Killer { get; internal set; }
    }
    // Arguments of Combat.Died: the character that died, and who killed it.
    public sealed class Death
    {
        internal Death() { }
        // The character that died.
        public Character Character { get; internal set; }
        // Who dealt the blow, when known (as DeathAttempt.Killer); null for most scripted deaths.
        public Character Killer { get; internal set; }
    }
    // Arguments of GameEvents.GameEnding: the game is about to end. Cancel: the game goes on.
    public sealed class GameOverAttempt : Cancellable
    {
        internal GameOverAttempt() { }
        // The character whose death would end the game: the last death Works saw (null: none seen).
        public Character Character { get; internal set; }
    }

    public static partial class GameEvents
    {
        // The game is about to end (a death in the player's faction: GameOverAttempt.Character, the last character seen
        // dying before it; null if none was). Cancel: it goes on. Every handler runs, also after another cancelled: read
        // Cancelled (or add yours at HookOrder.Last) before acting as if the game ends.
        public static readonly Hook<Action<GameOverAttempt>> GameEnding = new Hook<Action<GameOverAttempt>>("GameEvents.GameEnding");
    }
}

namespace UnderRailWorks.Internal
{
    static class DeathHooks
    {
        internal static readonly MethodInfo End = typeof(dka).GetMethod("y", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);

        internal static bool FrozeForEnd;
        internal static void NewWorld() { if (FrozeForEnd) { FrozeForEnd = false; Simulation.FrozenHold.Set("UnderRailWorks", false); } }
        [ThreadStatic] static Character lastDied;     // GameOverAttempt.Character: the game-ending death comes first
        // The blow's attacker is recorded by value (ap9: name, faction, Uid): found again by Uid among the zone's characters.
        internal static Character KillerOf(cwt blow)
        {
            if (blow == null || blow.i == null || blow.i.d == Guid.Empty) return null;
            var uid = blow.i.d;
            return System.Linq.Enumerable.FirstOrDefault(World.Characters, x => x.GameData != null && x.GameData.Uid == uid);
        }

        // amc.a(cwt, bool) called by a script without efk.a (Dead not set yet): Combat.Dying asked here. Refused: the
        // character is left at 1 health if it had none (as Dies), and the death doesn't happen (false).
        internal static bool Direct(amc body, cwt blow)
        {
            var data = body.aa();
            if (data == null || data.Dead) return true;     // through efk.a: asked there
            var who = System.Linq.Enumerable.FirstOrDefault(World.Characters, c => c.GameData == data);
            if (who == null) return true;
            if (!Combat.Dying.Any) { if (GameEvents.GameEnding.Any) lastDied = who; return true; }
            var d = new DeathAttempt { Character = who, Killer = KillerOf(blow) };
            Combat.Dying.Run(h => h(d));
            if (!d.Cancelled) { lastDied = who; return true; }
            var health = data.Defense.q();
            if (health.zo() <= 0) health.zp(1);
            return false;
        }

        static bool Dies(efk __instance, cwt __0, cru __1)
        {
            if (!Combat.Dying.Any || __instance.Dead) { if (GameEvents.GameEnding.Any && !__instance.Dead) lastDied = System.Linq.Enumerable.FirstOrDefault(World.Characters, c => c.GameData == __instance); return true; }
            try
            {
                var who = System.Linq.Enumerable.FirstOrDefault(World.Characters, c => c.GameData == __instance);
                if (who == null) return true;
                var d = new DeathAttempt { Character = who, Killer = KillerOf(__0) };
                Combat.Dying.Run(h => h(d));
                if (!d.Cancelled) { lastDied = who; return true; }
                // Kept alive: at 1 health if it had none left (a scripted death at full health keeps it), and the
                // attack's outcome no longer says it killed (the game's callers and AttackResolved read that).
                var health = __instance.Defense.q();
                if (health.zo() <= 0) health.zp(1);
                if (__1 != null) __1.c = false;
                return false;
            }
            catch (Exception ex) { Log.Warn("death: " + ex.Message); return true; }
        }

        static bool Over(f8 __0)
        {
            if (!GameEvents.GameEnding.Any) return true;
            try
            {
                var g = new GameOverAttempt { Character = lastDied };
                GameEvents.GameEnding.Run(h => h(g));
                return !g.Cancelled;
            }
            catch (Exception ex) { Log.Warn("game over: " + ex.Message); return true; }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(DeathHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(efk).GetMethod("a", Any, null, new[] { typeof(cwt), typeof(cru), typeof(bool) }, null), prefix: m("Dies"));
            harmony.Patch(typeof(dgz).GetMethod("cr", Any, null, new[] { typeof(f8) }, null), prefix: m("Over"));
            Log.Write("death: hooks in place (end " + (End != null) + ")");
        }
    }
}
