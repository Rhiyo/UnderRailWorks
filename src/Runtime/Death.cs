// UnderRailWorks: deaths that don't have to happen, and game over on the mod's terms (co-op downed players, a second
// chance, a respawn).
//   Combat.Dying.Add(this, d => { if (d.Character.IsPlayer) d.Cancel = true; });   // left at 1 health instead
//   GameEvents.GameOver.Add(this, g => g.Cancel = true);                          // the game goes on
//   World.EndGame();                                                              // the game's own game over, now
// The game's side: every death goes through efk.a(cwt, cru, bool) (blows and scripts: Dead set, the death event, the
// dying action d3q, a corpse); the game over is dgz.cr(f8), which calls dka.y() for any character of the player's
// faction (a co-op partner's death would end the game).
using System;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Arguments of Combat.Dying: the character about to die (Cancel: it lives on).
    [Preview("multiplayer: built for Co-op so far")] public sealed class DeathAttempt : Cancellable
    {
        internal DeathAttempt() { }
        // The character about to die.
        public Character Character { get; internal set; }
    }
    // Arguments of GameEvents.GameOver: the game is about to end. Cancel: the game goes on.
    [Preview("multiplayer: built for Co-op so far")] public sealed class GameOverAttempt : Cancellable
    {
        internal GameOverAttempt() { }
        // The character whose death would end the game: the last death Works saw (null: none seen).
        public Character Character { get; internal set; }
    }

    public static partial class GameEvents
    {
        // The game is about to end (a death in the player's faction: GameOverAttempt.Character, the last character seen
        // dying before it; null if none was). Cancel: it goes on.
        [Preview("multiplayer: built for Co-op so far")] public static readonly Hook<Action<GameOverAttempt>> GameOver = new Hook<Action<GameOverAttempt>>("GameOver");
    }

    public static partial class World
    {
        // The game's own game over (its death screen: Resume, Load, Quit), now.
        [Preview("multiplayer: built for Co-op so far")] public static bool EndGame()
        {
            var screen = bpo.GetService<ps>() as dka;
            if (screen == null || DeathHooks.End == null) return false;
            // The game calls this when the player has died, which ends any fight. A mod's game over can come with the
            // player alive (co-op: downed at 1 health): the world stops behind the death screen, or the enemies' fight
            // starts and ends again and again (measured: 9 times in a second). Until the next game or load.
            // The death screen comes 2 s after this once no one is in the middle of an action (dka's update: combat
            // phase not bh3.c); frozen, an attack under way never finished and the screen never came (measured: a co-op
            // player downed by a burst). So the fight is ended here, as the game does it then (crp.ahr).
            var m = Combat.Manager;
            try { if (m != null && m.ahg()) m.ahr(); } catch (Exception ex) { Log.Write("game over: ending the fight: " + ex.Message); }
            Simulation.Frozen = true; DeathHooks.FrozeForEnd = true;
            DeathHooks.End.Invoke(screen, null);
            return true;
        }
    }
}

namespace UnderRailWorks.Internal
{
    static class DeathHooks
    {
        internal static readonly MethodInfo End = typeof(dka).GetMethod("y", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);

        internal static bool FrozeForEnd;
        internal static void NewWorld() { if (FrozeForEnd) { FrozeForEnd = false; Simulation.Frozen = false; } }
        [ThreadStatic] static Character lastDied;     // GameOverAttempt.Character: the game-ending death comes first
        static bool Dies(efk __instance, cru __1)
        {
            if (!Combat.Dying.Any || __instance.Dead) { if (GameEvents.GameOver.Any && !__instance.Dead) lastDied = System.Linq.Enumerable.FirstOrDefault(World.Characters, c => c.GameData == __instance); return true; }
            try
            {
                var who = System.Linq.Enumerable.FirstOrDefault(World.Characters, c => c.GameData == __instance);
                if (who == null) return true;
                var d = new DeathAttempt { Character = who };
                Combat.Dying.Run(h => h(d));
                if (!d.Cancel) { lastDied = who; return true; }
                // Kept alive: at 1 health if it had none left (a scripted death at full health keeps it), and the
                // attack's outcome no longer says it killed (the game's callers and AttackResolved read that).
                var health = __instance.Defense.q();
                if (health.zo() <= 0) health.zp(1);
                if (__1 != null) __1.c = false;
                return false;
            }
            catch (Exception ex) { Log.Write("death: " + ex.Message); return true; }
        }

        static bool Over(f8 __0)
        {
            if (!GameEvents.GameOver.Any) return true;
            try
            {
                var g = new GameOverAttempt { Character = lastDied };
                GameEvents.GameOver.Run(h => h(g));
                return !g.Cancel;
            }
            catch (Exception ex) { Log.Write("game over: " + ex.Message); return true; }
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
