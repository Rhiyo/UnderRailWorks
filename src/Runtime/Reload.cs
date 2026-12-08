// UnderRailWorks: reloading, by the player and by NPCs' AI alike (the game's reload action nh, its step nh.fr): the
// weapon is the one in hand (or the item the action names), the ammo the item it was given (none: unloading).
//   Combat.Reloading.Add(this, r => { if (!r.Character.IsPlayer && Combat.Round < 2) r.Cancel(); });
//   Combat.Reloaded.Add(this, r => Log.Info(r.Character.Name + " reloaded " + (r.Weapon == null ? "" : r.Weapon.Name)));
using System;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Arguments of Combat.Reloading (Cancel: no reload): who reloads which weapon with what ammo.
    public sealed class ReloadAttempt : Cancellable
    { internal ReloadAttempt() { }
        // Who reloads (the player or an NPC).
        public Character Character { get; internal set; }
        // The weapon: the one in hand, the action's own item, or (unloading) the item targeted; null if it couldn't
        // be told.
        public Item Weapon { get; internal set; }
        // The ammo item loaded from (null: unloading, or not known).
        public Item Ammo { get; internal set; }
    }

    // Arguments of Combat.Reloaded: who reloaded which weapon with what ammo (the reload has happened).
    public sealed class ReloadDone
    { internal ReloadDone() { }
        // Who reloaded (the player or an NPC).
        public Character Character { get; internal set; }
        // The weapon: the one in hand, the action's own item, or (unloading) the item targeted; null if it couldn't
        // be told.
        public Item Weapon { get; internal set; }
        // The ammo item loaded from (null: unloading, or not known).
        public Item Ammo { get; internal set; }
    }

}

namespace UnderRailWorks.Internal
{
    static class ReloadHooks
    {
        // nh: m_a which weapon (a: the one in hand, c: the target item, b: the action's item), the target item is the
        // ammo unless unloading. (The decompile's m_a is the field "a".)
        static readonly FieldInfo Mode = typeof(nh).GetField("m_a", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(nh).GetField("a", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        static bool Reloading(nh __instance, ref dc4 __result, ref ReloadAttempt __state)
        {
            __state = null;
            if (!Combat.Reloading.Any && !Combat.Reloaded.Any) return true;
            try
            {
                var ctx = __instance.vg();
                var actor = ctx == null ? null : ctx.q();
                var data = actor == null ? null : actor.GetAspect<amc>();
                if (data == null) return true;
                int mode = Mode == null ? 0 : Convert.ToInt32(Mode.GetValue(__instance));
                var target = ctx.e() == null ? null : ctx.e().b9();
                coh weapon = mode == 0 ? data.aa().Offense.u() as coh : mode == 2 ? target as coh : __instance.fm() as coh;
                coh ammo = mode == 2 ? null : target as coh;
                var e = new ReloadAttempt { Character = Character.Of(actor), Weapon = weapon == null ? null : new Item(weapon), Ammo = ammo == null ? null : new Item(ammo) };
                if (Combat.Reloading.Any) Combat.Reloading.Run(h => h(e));
                if (e.Cancelled) { __result = dc4.e; return false; }
                __state = e;
            }
            catch (Exception ex) { Log.Warn("reload: " + ex.Message); }
            return true;
        }

        static void Reloaded(dc4 __result, ReloadAttempt __state)
        {
            if (__state == null || __result != dc4.c || !Combat.Reloaded.Any) return;
            try { var done = new ReloadDone { Character = __state.Character, Weapon = __state.Weapon, Ammo = __state.Ammo }; Combat.Reloaded.Run(h => h(done)); } catch (Exception ex) { Log.Warn("reload: " + ex.Message); }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(ReloadHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(nh).GetMethod("fr", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(TimeSpan), typeof(TimeSpan) }, null), prefix: m("Reloading"), postfix: m("Reloaded"));
        }
    }
}
