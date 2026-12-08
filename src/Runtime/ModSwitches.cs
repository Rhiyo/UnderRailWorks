// UnderRailWorks: game-wide switches that mods turn on, each held by the mods that turned it on (Party.SetRule,
// Simulation.SetMirror / SetFrozen, Session.SetCreationImport), and values one mod sets for all (SaveGames.UseLocation,
// PlayerScreens.SetProvider). A mod's holds and values go when it is switched off or reloaded (ModReloader.Forget),
// so a mod that stops never leaves the game stuck in its mode; the copy-of-a-game switches also go on the main menu.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnderRailWorks.Internal
{
    // A switch that is on while at least one mod holds it. On is read without a lock (it is read every frame).
    sealed class ModHold
    {
        static readonly List<ModHold> all = new List<ModHold>();
        readonly string name;
        readonly HashSet<string> mods = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        volatile bool on;
        internal ModHold(string name) { this.name = name; lock (all) all.Add(this); }
        internal bool On { get { return on; } }
        internal void Set(string mod, bool hold)
        {
            lock (mods) { if (hold) mods.Add(mod ?? ""); else mods.Remove(mod ?? ""); on = mods.Count > 0; }
        }
        // Everyone's holds go (the main menu: no game to keep a mode for). True when it was on.
        internal bool Clear() { lock (mods) { bool was = on; if (was) Log.Write("switches: " + name + " off on the main menu (held by " + string.Join(", ", mods.ToArray()) + ")"); mods.Clear(); on = false; return was; } }
        internal static void Forget(string mod)
        {
            List<ModHold> list; lock (all) list = all.ToList();
            foreach (var h in list) lock (h.mods) if (h.mods.Remove(mod)) { h.on = h.mods.Count > 0; Log.Write("switches: " + h.name + ": " + mod + "'s hold went with it" + (h.on ? "" : " (now off)")); }
        }
    }

    static class ModSwitches
    {
        // A mod switched off or reloaded: its holds, its save location, its player screens, its player colours, its switched-off expansions.
        internal static void Forget(string mod)
        {
            ModHold.Forget(mod);
            SaveGames.ForgetLocation(mod);
            PlayerScreens.Forget(mod);
            Party.ForgetColors(mod);
            Expansions.Forget(mod);
        }
        // The main menu is shown: no game is a copy or frozen any more.
        internal static void MainMenu() { Simulation.MirrorHold.Clear(); Simulation.FrozenHold.Clear(); Expansions.MainMenu(); }
    }
}
