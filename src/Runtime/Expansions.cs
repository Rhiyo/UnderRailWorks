// UnderRailWorks: the game's expansions (Expedition "xpbl", Heavy Duty "xphw"), and switching them off for a while.
// The game's side (dk2): an expansion is installed when its marker file Expansions\<id> exists in the game folder (the
// folder holds nothing else); the answer is cached (the installed set g, a second set h, and a flag per expansion), and
// everything an expansion adds asks it: its feats and skills (their DLC), zones, store stock and loot, levels above 25
// and specializations. A save records the set it was made with (a3r.DLCs) and the game refuses to load a save whose
// expansions aren't there; an exported character records it too.
// Switching one off answers "not installed" from those caches: the game acts as if it weren't there. Co-op uses it so a
// hosted game uses only expansions every player has (its saves then record only those).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Mods ask it to switch features on or off with the player's expansions:
    //   if (Expansions.Expedition) { ...Expedition content... }      Expansions.Has("Heavy Duty")
    //   GameEvents.ExpansionsChanged.Add(this, e => Refresh());       when the set in use changes (co-op can switch one off)
    // Works in Load too (before the game has started: the marker files are read directly).
    public static class Expansions
    {
        const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
        // The caches' fields (dk2.a / dk2.b: the per-expansion flags, sharing their names with methods; g / h: the sets).
        static readonly FieldInfo FlagXpbl = typeof(dk2).GetField("a", Static) ?? typeof(dk2).GetField("m_a", Static),
            FlagXphw = typeof(dk2).GetField("b", Static) ?? typeof(dk2).GetField("m_b", Static),
            SetG = typeof(dk2).GetField("g", Static), SetH = typeof(dk2).GetField("h", Static);
        static List<string> installed;
        static readonly HashSet<string> off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Every expansion the game knows: "xpbl" (Expedition), "xphw" (Heavy Duty).
        public static IList<string> Known { get { return new List<string> { "xpbl", "xphw" }; } }
        // Its name as the game shows it ("Expedition"); the id itself when the game has no name for it.
        public static string Name(string id) { var n = id == null ? "" : dk2.d(id.ToLowerInvariant()); return string.IsNullOrEmpty(n) ? id : n; }

        // In use now (installed and not switched off), by name or id: "Expedition" / "xpbl", "Heavy Duty" / "xphw".
        public static bool Has(string nameOrId) { return Active.Contains(ModLoader.ExpansionId(nameOrId)); }
        // Expedition ("xpbl") is in use: installed and not switched off.
        public static bool Expedition { get { return Has("xpbl"); } }
        // Heavy Duty ("xphw") is in use: installed and not switched off.
        public static bool HeavyDuty { get { return Has("xphw"); } }
        // Installed on this computer (switched off for the game being played or not).
        public static bool IsInstalled(string nameOrId) { return Installed.Contains(ModLoader.ExpansionId(nameOrId)); }

        // Installed on this computer, whether switched off or not.
        public static IList<string> Installed
        {
            get
            {
                // Before the game has started (a mod's Load): the marker files, as the game reads them (it can't answer yet).
                if (installed == null && bpo.GetService<d67>() == null)
                    return Known.Where(id => File.Exists(Path.Combine(Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data"), "Expansions"), id))).ToList();
                if (installed == null)
                {
                    Reset();
                    installed = dk2.b().OrderBy(x => x).ToList();
                    Apply();
                }
                return installed.AsReadOnly();
            }
        }
        // What the game uses now: installed and not switched off.
        public static IList<string> Active { get { return Installed.Where(x => !off.Contains(x)).ToList(); } }
        // Switched off now.
        public static IList<string> Off { get { return off.ToList(); } }

        // These switched off (ids not installed are ignored), every other installed one on, for mod. On the main menu
        // only: a game under way keeps what it started with. False: in a game, or the game's caches weren't found. The
        // set belongs to mod: another mod's call replaces it (logged), and when mod is switched off or reloaded every
        // installed expansion is on again (at once on the main menu, else when the game is back there). Throws
        // ArgumentNullException without a mod.
        public static bool SwitchOff(WorksMod mod, IEnumerable<string> ids)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            return SwitchOff(mod.Id, ids);
        }
        // Every installed expansion on again (SwitchOff with none). False as for SwitchOff: in a game, or the game's
        // caches weren't found. Throws ArgumentNullException without a mod.
        public static bool AllOn(WorksMod mod) { return SwitchOff(mod, new string[0]); }

        static string offBy;     // the mod whose SwitchOff set is in effect (null: none, all on)
        static bool restoreAtMenu;     // that mod went during a game: all on once the main menu is back
        static bool SwitchOff(string mod, IEnumerable<string> ids)
        {
            if (Hud.Exists || SetG == null || SetH == null) return false;
            var had = Installed;
            var wasActive = Active;
            var before = string.Join(",", wasActive.ToArray());
            if (offBy != null && mod != null && !string.Equals(offBy, mod, StringComparison.OrdinalIgnoreCase) && off.Count > 0)
                Log.Write("expansions: " + mod + " replaces " + offBy + "'s switched-off expansions");
            off.Clear();
            foreach (var id in ids ?? new string[0]) if (id != null && had.Contains(id.ToLowerInvariant())) off.Add(id.ToLowerInvariant());
            offBy = off.Count == 0 ? null : mod;
            restoreAtMenu = false;
            Reset();
            Apply();
            if (string.Join(",", Active.ToArray()) != before && GameEvents.ExpansionsChanged.Any)
            {
                var e = new ExpansionChange { Before = wasActive, Active = Active };
                GameEvents.ExpansionsChanged.Run(h => h(e));
            }
            Log.Write("expansions: " + (off.Count == 0 ? "all installed on (" + string.Join(", ", had.ToArray()) + ")" : "switched off " + string.Join(", ", off.ToArray()) + " for " + mod + "; on " + string.Join(", ", Active.ToArray())));
            return true;
        }
        // A mod switched off or reloaded: the expansions it switched off are on again (on the main menu now, else
        // when the game is back there).
        internal static void Forget(string mod)
        {
            if (offBy == null || !string.Equals(offBy, mod, StringComparison.OrdinalIgnoreCase)) return;
            Log.Write("expansions: " + mod + " is gone: every installed expansion on again" + (Hud.Exists ? " once the main menu is back" : ""));
            if (Hud.Exists || !SwitchOff((string)null, null)) restoreAtMenu = true;
        }
        // The main menu is shown: a gone mod's switched-off expansions on again.
        internal static void MainMenu() { if (restoreAtMenu) SwitchOff((string)null, null); }

        // The game's caches emptied, so its next question reads the marker files again.
        static void Reset()
        {
            if (SetG != null) SetG.SetValue(null, null);
            if (SetH != null) SetH.SetValue(null, null);
            if (FlagXpbl != null) FlagXpbl.SetValue(null, null);
            if (FlagXphw != null) FlagXphw.SetValue(null, null);
        }
        // The caches filled, then the switched-off ones taken out.
        static void Apply()
        {
            var g = dk2.b();     // dk2.a() fills both sets

            var h = SetH == null ? null : SetH.GetValue(null) as HashSet<string>;
            foreach (var id in off) { g.Remove(id); if (h != null) h.Remove(id); }
            if (FlagXpbl != null) FlagXpbl.SetValue(null, (bool?)g.Contains("xpbl"));
            if (FlagXphw != null) FlagXphw.SetValue(null, (bool?)g.Contains("xphw"));
        }
    }

    // Arguments of GameEvents.ExpansionsChanged: the expansions in use before and now.
    public sealed class ExpansionChange
    {
        internal ExpansionChange() { }
        // The expansion ids in use before the change.
        public IList<string> Before { get; internal set; }
        // The expansion ids in use now (Expansions.Active).
        public IList<string> Active { get; internal set; }
    }

    public static partial class GameEvents
    {
        // The expansions in use changed (Expansions.SwitchOff: co-op switches off one a player lacks, on the main
        // menu): ExpansionChange.Before and Active.
        public static readonly Hook<Action<ExpansionChange>> ExpansionsChanged = new Hook<Action<ExpansionChange>>("GameEvents.ExpansionsChanged");
    }
}
