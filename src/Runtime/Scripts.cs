// UnderRailWorks: named scripts, the game's own way for its data to run code. The game keeps a table of scripts by name
// (ea5: name -> delegate (initiator, target, arguments)), filled once from its own classes, and runs them from data:
// the script job (XJL, "XJL:J" = the name) in dialogs, triggers and usable objects, an item's use, a status effect's
// job (its applied / expired / removed job falls back to the table when no job type has the name: dv0.a), and the dev
// console's "pexecjoblet <name> [asInitiator]". A mod adds its own names to that table, so data a mod or a campaign
// ships (an item, a zone, a dialog made in the campaign editor) can run the mod's code by name:
//   Scripts.Add(this, "MyMod.Reward", call => call.Subject?.GiveExperience(call.Int("xp", 100), "MyMod reward"));
// Names are global, as the game's: prefix them with the mod's id. A name the game already has is refused.
// Saves: the table is never saved; data names a script only by its text, so a save made with the mod loads in the stock
// game, where the name finds nothing and the game does nothing (as for any name it doesn't know).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // One run of a named script: who started it, who it acts on, and the data's arguments.
    [Preview("new: named scripts")]
    public sealed class ScriptCall
    {
        internal ScriptCall() { }
        // The script's name, as the data gave it.
        public string Name { get; internal set; }
        // Who or what started it (the speaker in a dialog), or null. An object (a door, a console) comes as a Character
        // whose IsCharacter is false.
        public Character Initiator { get; internal set; }
        // Who or what it acts on (the trigger's character, the status effect's owner; the player for pexecjoblet), or null.
        // Which of the two an item use fills isn't checked yet: Subject covers both.
        public Character Target { get; internal set; }
        // The arguments the data gave (an item use's or job's property collection; the game adds "StatusEffect" for a
        // status effect's job). Never null.
        public IDictionary<string, object> Args { get; internal set; }
        // The target, else the initiator: who a script without a target acts on.
        public Character Subject { get { return Target ?? Initiator; } }
        // Whether the data gave an argument of this name.
        public bool Has(string key) { return Args.ContainsKey(key); }
        // An argument as text (fallback when it's missing or null). The readers are named as PackArgs' (a content pack's
        // arguments): Text, Number, Int, Bool, Raw.
        public string Text(string key, string fallback = null)
        {
            object v; return Args.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : fallback;
        }
        // An argument as a number (fallback when it's missing or not a number).
        public double Number(string key, double fallback = 0)
        {
            object v; if (!Args.TryGetValue(key, out v) || v == null) return fallback;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return fallback; }
        }
        // An argument as a whole number (Number rounded towards zero; fallback when it's missing or not a number).
        public int Int(string key, int fallback = 0) { return (int)Number(key, fallback); }
        // An argument as true / false: a bool, or the text "true" / "1" (fallback when it's missing).
        public bool Bool(string key, bool fallback = false)
        {
            object v; if (!Args.TryGetValue(key, out v) || v == null) return fallback;
            if (v is bool) return (bool)v;
            var t = Convert.ToString(v, CultureInfo.InvariantCulture);
            return string.Equals(t, "true", StringComparison.OrdinalIgnoreCase) || t == "1";
        }
        // An argument as the data holds it (the game's own objects too, e.g. "StatusEffect"), or null.
        public object Raw(string key) { object v; return Args.TryGetValue(key, out v) ? v : null; }
    }

    // Named scripts: code the game's data runs by name (script jobs in dialogs, triggers and usable objects; item uses;
    // status effects' jobs).
    [Preview("new: named scripts")]
    public static class Scripts
    {
        // Adds a named script. Refused (an exception) when the game has the name, or another mod added it.
        public static void Add(WorksMod mod, string name, Action<ScriptCall> run)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            ScriptTable.Add(mod.Id, name, run);
        }
        // Whether a script of this name exists: the game's or a mod's.
        public static bool Exists(string name) { return ScriptTable.Exists(name); }
        // The mod that added a script (null: the game's, or none).
        public static string AddedBy(string name) { return ScriptTable.Owner(name); }
        // Every name: the game's and the mods'.
        public static IList<string> Names { get { return ScriptTable.Names(); } }
        // Runs a script now, as the game's data would (a game script or a mod's). False: no script has the name.
        public static bool Run(string name, Character initiator, Character target, IDictionary<string, object> args = null)
        {
            return ScriptTable.Run(name, initiator, target, args);
        }
    }
}

namespace UnderRailWorks.Internal
{
    static class ScriptTable
    {
        sealed class Entry { public string Mod, Name; public Action<ScriptCall> Run; public af7 Delegate; }
        static readonly Dictionary<string, Entry> mods = new Dictionary<string, Entry>(StringComparer.Ordinal);
        // The game fills its table once (ea5.c(), on its first lookup; then its static bool is true); mods' scripts go in
        // after that: in the postfix on ea5.c() when they were added before, at once when added after.
        static bool installed;
        static readonly System.Reflection.FieldInfo FilledFlag = typeof(ea5).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Single(f => f.FieldType == typeof(bool));
        static bool GameFilled { get { return (bool)FilledFlag.GetValue(null); } }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var fill = typeof(ea5).GetMethod("c", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public, null, Type.EmptyTypes, null);
            if (fill == null) throw new MissingMethodException("ea5.c(): the named-script table's fill");
            harmony.Patch(fill, postfix: new HarmonyLib.HarmonyMethod(typeof(ScriptTable).GetMethod("Filled", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
        }

        // After the game's fill (every lookup calls it; it fills only the first time): put the mods' scripts in once.
        // Pass-through with no mod scripts: returns at once (tools/smoketest/passthrough-patches.txt).
        static void Filled()
        {
            if (installed || mods.Count == 0) return;
            installed = true;
            try
            {
                var table = ea5.b();
                lock (mods) foreach (var e in mods.Values) Put(table, e);
            }
            catch (Exception ex) { Log.Write("scripts: adding the mods' named scripts: " + ex.Message); }
        }

        static void Put(Dictionary<string, af7> table, Entry e)
        {
            af7 had;
            if (table.TryGetValue(e.Name, out had) && had != e.Delegate)
            {
                Log.Write("scripts: " + e.Mod + "'s " + e.Name + ": the game has a script of that name; the game's is kept");
                return;
            }
            table[e.Name] = e.Delegate;
        }

        // The game's table once it is filled (null before: the postfix puts mods' scripts in then).
        static Dictionary<string, af7> GameTable { get { if (!installed && GameFilled) installed = true; return installed ? ea5.b() : null; } }

        internal static void Add(string mod, string name, Action<ScriptCall> run)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("a script needs a name");
            if (run == null) throw new ArgumentNullException("run");
            lock (mods)
            {
                Entry had;
                if (mods.TryGetValue(name, out had) && !string.Equals(had.Mod, mod, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("the script " + name + " was added by " + had.Mod);
                var table = GameTable;
                if (had == null && table != null && table.ContainsKey(name))
                    throw new InvalidOperationException("the game has a script named " + name);
                var e = new Entry { Mod = mod, Name = name, Run = run };
                e.Delegate = new af7((a, b, args) => Call(e, a, b, args));
                if (had != null && table != null) table.Remove(name);     // the same mod again (reloaded)
                mods[name] = e;
                if (table != null) Put(table, e);
            }
        }

        static void Call(Entry e, c5x initiator, c5x target, Dictionary<string, object> args)
        {
            var call = new ScriptCall
            {
                Name = e.Name,
                Initiator = initiator == null ? null : Character.Of(initiator),
                Target = target == null ? null : Character.Of(target),
                Args = args ?? new Dictionary<string, object>(),
            };
            var was = ModScope.Current;
            ModScope.Current = e.Mod;
            try { e.Run(call); }
            catch (Exception ex) { ModErrors.Report(e.Mod, "script " + e.Name, ex); }
            finally { ModScope.Current = was; }
        }

        internal static bool Exists(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            lock (mods) if (mods.ContainsKey(name)) return true;
            try { return ea5.b(name) != null; } catch { return false; }
        }

        internal static string Owner(string name)
        {
            Entry e; lock (mods) return name != null && mods.TryGetValue(name, out e) ? e.Mod : null;
        }

        internal static IList<string> Names()
        {
            var all = new HashSet<string>(StringComparer.Ordinal);
            try { foreach (var k in ea5.b().Keys) all.Add(k); } catch { }
            lock (mods) foreach (var k in mods.Keys) all.Add(k);
            return all.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        }

        internal static bool Run(string name, Character initiator, Character target, IDictionary<string, object> args)
        {
            if (string.IsNullOrEmpty(name)) return false;
            af7 d;
            try { d = ea5.b(name); } catch { d = null; }
            if (d == null) { Entry e; lock (mods) d = mods.TryGetValue(name, out e) ? e.Delegate : null; }
            if (d == null) return false;
            d(initiator == null ? null : initiator.Entity as c5x, target == null ? null : target.Entity as c5x,
              args == null ? new Dictionary<string, object>() : new Dictionary<string, object>(args));
            return true;
        }

        // A mod switched off or reloaded: its names leave the game's table.
        internal static void Forget(string mod)
        {
            lock (mods)
            {
                var table = GameTable;
                foreach (var e in mods.Values.Where(x => string.Equals(x.Mod, mod, StringComparison.OrdinalIgnoreCase)).ToList())
                {
                    mods.Remove(e.Name);
                    af7 d;
                    if (table != null && table.TryGetValue(e.Name, out d) && d == e.Delegate) table.Remove(e.Name);
                }
            }
        }
    }
}
