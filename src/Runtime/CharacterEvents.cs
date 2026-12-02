// UnderRailWorks: characters coming into the world.
//   Characters.Spawned.Add(this, e => { if (!e.WithZone) Log.Info(e.Character.Name + " appeared"); });
// The game's side: an entity starts in its area with b0b.bc(true) (its initialize; returns false when it already had).
// An area starting (aud.bc(true): a zone being loaded or entered) starts each of its entities; an entity added to an
// area that has started (aud.a(b0b) -> b0b.a(aud, bool): the game's spawns, scripts, Works' World.Spawn / Place) starts
// at once.
using System;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Characters as they come into the world: Characters.Spawned.
    public static class Characters
    {
        // A character came into the world: an area of the current zone started with it (loading a save, entering the
        // zone or another of its areas: CharacterSpawn.WithZone true), or it was added to an area that had started (the
        // game's spawns and scripts, World.Spawn, World.Place, World.SpawnFromCharacterFile: WithZone false). Raised
        // once for each start of the character in its area, for every character with stats (Character.HasStats: the
        // player and companions too), not for objects. Measured (smoke.sh, Dec 2 2026): loading a save raised it with
        // WithZone for the characters of the areas that started; World.Spawn and World.SpawnFromCharacterFile without.
        public static readonly Hook<Action<CharacterSpawn>> Spawned = new Hook<Action<CharacterSpawn>>("Characters.Spawned");
    }

    // Arguments of Characters.Spawned: the character that came into the world.
    public sealed class CharacterSpawn
    {
        internal CharacterSpawn() { }
        // The character.
        public Character Character { get; internal set; }
        // True: it came with its area as that started (a zone loaded or entered); false: it was added to an area that
        // had started.
        public bool WithZone { get; internal set; }
    }
}

namespace UnderRailWorks.Internal
{
    static class CharacterEventHooks
    {
        [ThreadStatic] static int areaStarting;     // inside aud.bc: the entities starting come with their area

        static void AreaStarting() { areaStarting++; }
        static void AreaStarted() { if (areaStarting > 0) areaStarting--; }

        // b0b.bc(bool): true when the entity started now.
        static void EntityStarted(b0b __instance, bool __result)
        { try {
            if (!__result || !Characters.Spawned.Any) return;
            var c = __instance as c5x;
            if (c == null || c.GetAspect<amc>() == null || c.GetAspect<amc>().aa() == null) return;
            var e = new CharacterSpawn { Character = Character.Of(c), WithZone = areaStarting > 0 };
            Characters.Spawned.Run(h => h(e));
        } catch (Exception ex_) { PatchGuard.Failed("CharacterEventHooks.EntityStarted", ex_); }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(CharacterEventHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            var area = typeof(aud).GetMethod("bc", any, null, new[] { typeof(bool) }, null);
            var entity = typeof(b0b).GetMethod("bc", any, null, new[] { typeof(bool) }, null);
            if (area == null || entity == null) throw new MissingMethodException("aud.bc / b0b.bc");
            harmony.Patch(area, prefix: m("AreaStarting"), finalizer: m("AreaStarted"));
            harmony.Patch(entity, postfix: m("EntityStarted"));
        }
    }
}
