// UnderRailWorks: surveillance monitors (akr), the objects whose use shows the user a camera view. The game's side:
// - Using a powered monitor (akr.mz) starts the user's viewing activity and posts nq(user, monitor); the activity's end
//   posts ehk(user, monitor). The HUD's handler (bx4.cr) opens the view (dka.a(user, monitor)) or closes it
//   (dka.anb()) only when the user is the player: anyone else's use shows nothing anywhere.
// Monitors.ViewChanged tells mods about anyone's (from the handler, before its player check); Show / Close open and close
// the game's view for the player (a copy showing what its player's character watches in another game:
// Simulation.Apply).
using System;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Arguments of Monitors.ViewChanged: someone started or stopped watching a monitor's camera view.
    public sealed class MonitorView
    {
        internal MonitorView() { }
        // Who is watching (the player or anyone else).
        public Character Character { get; internal set; }
        // The monitor.
        public WorldObject Monitor { get; internal set; }
        // True: started watching; false: stopped.
        public bool Started { get; internal set; }
    }

    // Surveillance monitors: showing the player a monitor's camera view, and closing it.
    public static class Monitors
    {
        // Someone (the player or anyone else) started or stopped watching a monitor's camera view (MonitorView.Started):
        // the viewing activity has started or ended, and the game is about to open or close the player's view.
        public static readonly Hook<Action<MonitorView>> ViewChanged = new Hook<Action<MonitorView>>("Monitors.ViewChanged");

        // Opens the game's camera view of this monitor for the player. False: not a monitor, no player or in-game
        // screen, or in a copy of another game (Simulation.IsMirror) outside Simulation.Apply.
        public static bool Show(WorldObject monitor)
        {
            var m = monitor == null ? null : monitor.Entity.GetAspect<bim>() as akr;     // kept under its base kind (bim), as containers are
            var p = World.Player; var body = p == null ? null : p.Entity as c5x;
            var hud = bpo.GetService<ps>() as dka;
            if (m == null || body == null || hud == null || Simulation.Refuses("Monitors.Show")) return false;
            hud.a(body, m);
            return true;
        }
        // Closes the player's monitor view. Nothing without an in-game screen, or in a copy of another game
        // outside Simulation.Apply.
        public static void Close()
        {
            var hud = bpo.GetService<ps>() as dka;
            if (hud != null && !Simulation.Refuses("Monitors.Close")) hud.anb();
        }
    }

}

namespace UnderRailWorks.Internal
{
    static class MonitorHooks
    {
        internal static void Install(HarmonyLib.Harmony h)
        {
            h.Patch(typeof(bx4).GetMethod("cr", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(epm) }, null),
                prefix: new HarmonyLib.HarmonyMethod(typeof(MonitorHooks).GetMethod("Event", BindingFlags.Static | BindingFlags.NonPublic)));
        }
        static void Event(epm __0)
        {
            if (__0 == null || !Monitors.ViewChanged.Any) return;
            try
            {
                bool start = __0 is nq; if (!start && !(__0 is ehk)) return;
                var who = __0.d() == null ? null : Character.Of(__0.d());
                var monitor = __0.c() == null ? null : new WorldObject((c5x)__0.c().a8());
                if (who != null && monitor != null) { var e = new MonitorView { Character = who, Monitor = monitor, Started = start }; Monitors.ViewChanged.Run(hk => hk(e)); }
            }
            catch (Exception ex) { PatchGuard.Failed("MonitorHooks.Event", ex); }
        }
    }
}
