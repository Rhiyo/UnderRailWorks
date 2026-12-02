// UnderRailWorks: named scripts, the game's own way for its data to run code. The game keeps a table of scripts by name
// (ea5: name -> delegate (initiator, target, arguments), case-sensitive), filled once from its own classes on the first
// lookup, and runs them from its data: the script job (XJL, "XJL:J" = the name) in dialogs, triggers and usable
// objects, an item's use, a status effect's job (dv0 falls back to the table when no job type has the name), and the
// dev console's "pexecjoblet <name> [asInitiator]". A mod adds its own names to that table, so data a mod or a
// campaign ships (an item, a zone, a dialog made in a campaign editor) runs the mod's code by name:
//   Scripts.Add(this, "mymod.reward", call => call.Subject?.GiveExperience(call.Int("xp", 100), "MyMod reward"));
// Names are global, as the game's: data names a script by its text, exactly as written. The game's own names are
// upper-case codes without a '.' ("DITJFEH"), so a name starting with the mod's id and a '.' meets none of them.
// Two mods adding one name, or a mod adding a name the game has: the "same game thing" rule of docs/ModdingGuide.md
// (OwnedStack): the one later in the load order is in the table, logged, and the one before comes back when it goes.
// Saves: the table is never saved. Data names a script only by its text, so a save made with the mod loads in the stock
// game, where the name finds nothing and the game does nothing (as for any name it doesn't know).
// Ported from klowd92's PR #2 (the campaign editor's CampaignRuntime mod runs its campaigns' item scripts this way).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Arguments of a named script's run (Scripts.Add): its name, the two characters the game's caller passed, and the
    // data's arguments. Made for each run.
    public sealed class ScriptCall
    {
        internal ScriptCall() { }
        // The script's name, as the data gave it.
        public string Name { get; internal set; }
        // The first character the caller passed (the game calls it the initiator), or null. pexecjoblet passes the
        // player here only with asInitiator. Can be an object rather than a character (Character.HasStats false).
        public Character Initiator { get; internal set; }
        // The second character the caller passed (the target), or null. pexecjoblet passes the player here unless
        // asInitiator. Can be an object rather than a character (Character.HasStats false).
        public Character Target { get; internal set; }
        // The arguments the data gave (an item use's or a job's), as the game's dictionary holds them: keys as the data
        // wrote them, compared as the game compares them (exact case), values of the game's types. Never null.
        public IDictionary<string, object> Args { get; internal set; }
        // Target, else Initiator: who a script that acts on one character acts on (which of the two a caller fills
        // differs between callers).
        public Character Subject { get { return Target ?? Initiator; } }
        // The data gave an argument of this name.
        public bool Has(string key) { return key != null && Args.ContainsKey(key); }
        // An argument as text (numbers and bools converted); fallback when missing or null.
        public string Text(string key, string fallback = null)
        {
            object v; return key != null && Args.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : fallback;
        }
        // An argument as a number (a number of any type, or text that parses as one); fallback when missing or null.
        // Throws FormatException for any other value (e.g. true, "abc"), as PackArgs.Number.
        public double Number(string key, double fallback = 0)
        {
            object v;
            if (key == null || !Args.TryGetValue(key, out v) || v == null) return fallback;
            if (v is bool || v is string || !(v is IConvertible)) return double.Parse(Convert.ToString(v, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); }
            catch (InvalidCastException) { throw new FormatException(key + " is not a number: " + v); }
        }
        // Number cut to an int (towards zero: 2.7 is 2); fallback when missing or null. Throws as Number.
        public int Int(string key, int fallback = 0) { return (int)Number(key, fallback); }
        // An argument as a bool: a bool, or true for a value whose text is "1" or "true" (any case; the number 1 too),
        // anything else false; fallback when missing or null.
        public bool Bool(string key, bool fallback = false)
        {
            object v; if (key == null || !Args.TryGetValue(key, out v) || v == null) return fallback;
            if (v is bool) return (bool)v;
            var t = Convert.ToString(v, CultureInfo.InvariantCulture);
            return t == "1" || string.Equals(t, "true", StringComparison.OrdinalIgnoreCase);
        }
        // An argument as the data holds it (the game's own objects too, e.g. the status effect a status effect's job
        // passes), or null when missing.
        public object Raw(string key) { object v; return key != null && Args.TryGetValue(key, out v) ? v : null; }
    }

    // Named scripts: code the game's data runs by name, in the game's own script table (script jobs in dialogs,
    // triggers and usable objects; item uses; status effects' jobs; the console's pexecjoblet). Names are global and
    // used exactly as written (case counts), so start yours with your mod's id ("mymod.reward").
    public static class Scripts
    {
        // Adds a named script: from now on game data naming it runs run, on the game's thread. Two mods adding one name,
        // or a mod adding one of the game's names: the one later in the load order is used (logged), and the other's
        // comes back when that mod is switched off or reloaded; adding a name again from the same mod replaces its
        // earlier one. Goes when the mod is reloaded or switched off. If run throws, the error is reported for the mod
        // (UnderRailWorks.log, its card on the Mods screen) and the game goes on as after any script. Throws
        // ArgumentException for an empty name or one with spaces only, ArgumentNullException without a mod or run.
        public static void Add(WorksMod mod, string name, Action<ScriptCall> run)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            ScriptTable.Add(mod.Id, name, run);
        }
        // A script of this exact name is in the game's table now (the game's or a mod's). Before the game has started
        // up (from a mod's Load) only the mods' names are known.
        public static bool Exists(string name) { return ScriptTable.Exists(name); }
        // The mod whose script runs for this name (Scripts.Add, the one in effect); null for the game's own scripts and
        // unknown names.
        public static string AddedBy(string name) { return ScriptTable.Owner(name); }
        // Every name in the game's script table, the game's and the mods' (in effect), sorted ignoring case. Before the
        // game has started up (from a mod's Load) only the mods' names.
        public static IList<string> Names { get { return ScriptTable.Names(); } }
        // Runs a script now, as game data naming it would: through the game's table (a mod's that replaced one of the
        // game's runs instead of it), with initiator and target as the game's caller passes them and a copy of args
        // (null: none). False: no script has the name. A game script's exception reaches the caller; a mod's is
        // reported as for Add. Before the game has started up (from a mod's Load) only the mods' scripts run.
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
        sealed class Entry
        {
            public string Mod, Name;
            public Action<ScriptCall> Run;
            public af7 Delegate;
            // What the game's table calls (its delegate's Target is this Entry: that's how a mod's is told from the game's).
            public void Invoke(c5x initiator, c5x target, Dictionary<string, object> args)
            {
                var call = new ScriptCall
                {
                    Name = Name,
                    Initiator = Character.Of(initiator),
                    Target = Character.Of(target),
                    Args = (IDictionary<string, object>)args ?? new Dictionary<string, object>(),
                };
                var was = ModScope.Current;
                ModScope.Current = Mod;
                try { Run(call); }
                catch (Exception ex) { ModErrors.Report(Mod, "script " + Name, ex); }
                finally { ModScope.Current = was; }
            }
        }
        static readonly object Gate = new object();
        // Every mod's entry per name (case-sensitive, as the game's table); the one in effect is in the game's table.
        static readonly OwnedStack<Entry> Added = Stacks.Make<Entry>("named script", StringComparer.Ordinal);
        // The game's own scripts a mod's replaced, to put back when it goes.
        static readonly Dictionary<string, af7> GameOwn = new Dictionary<string, af7>(StringComparer.Ordinal);
        // The game fills its table once (ea5.c(), on its first lookup; then its static bool is true): mods' scripts go in
        // after that, in the postfix on ea5.c() when they were added before, at once when added after.
        static bool installed;
        static readonly FieldInfo FilledFlag = typeof(ea5).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Single(f => f.FieldType == typeof(bool));

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var fill = typeof(ea5).GetMethod("c", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
            if (fill == null) throw new MissingMethodException("ea5.c(): the named-script table's fill");
            harmony.Patch(fill, postfix: new HarmonyLib.HarmonyMethod(typeof(ScriptTable).GetMethod("Filled", BindingFlags.Static | BindingFlags.NonPublic)));
        }

        // After ea5.c() (every lookup calls it; it fills the table only the first time): the mods' scripts go in once.
        // Pass-through while no mod has added a script: returns at once (tools/smoketest/passthrough-patches.txt).
        static void Filled()
        {
            if (installed || Added.Count == 0) return;
            lock (Gate)
            {
                if (installed) return;
                installed = true;
                try { var table = ea5.b(); foreach (var name in Added.Keys) Apply(table, name); }
                catch (Exception ex) { Log.Warn("scripts: adding the mods' named scripts: " + ex.Message); }
            }
        }

        // The game's table once the game has filled it; null before (Filled puts the mods' scripts in then).
        static Dictionary<string, af7> GameTable
        {
            get
            {
                if (!installed && (bool)FilledFlag.GetValue(null))
                {
                    installed = true;
                    var table = ea5.b();
                    foreach (var name in Added.Keys) Apply(table, name);
                }
                return installed ? ea5.b() : null;
            }
        }

        static bool Ours(af7 d) { return d != null && d.Target is Entry; }

        // Puts the entry in effect for name into the game's table: a mod's, else the game's own back, else none.
        static void Apply(Dictionary<string, af7> table, string name)
        {
            Entry top;
            af7 now;
            table.TryGetValue(name, out now);
            if (Added.TryGet(name, out top))
            {
                if (now == top.Delegate) return;
                if (now != null && !Ours(now) && !GameOwn.ContainsKey(name))
                {
                    GameOwn[name] = now;
                    Log.Write("scripts: " + top.Mod + "'s " + name + " replaces the game's script of that name (the game's comes back when " + top.Mod + " is switched off)");
                }
                table[name] = top.Delegate;
                return;
            }
            af7 game;
            if (GameOwn.TryGetValue(name, out game)) { table[name] = game; GameOwn.Remove(name); Log.Write("scripts: the game's " + name + " is used again"); }
            else if (Ours(now)) table.Remove(name);
        }

        internal static void Add(string mod, string name, Action<ScriptCall> run)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("a named script needs a name");
            if (run == null) throw new ArgumentNullException("run");
            var e = new Entry { Mod = mod, Name = name, Run = run };
            e.Delegate = new af7(e.Invoke);
            lock (Gate)
            {
                Added.Set(mod, name, e);     // logs a clash with another mod's
                var table = GameTable;
                if (table != null) Apply(table, name);
            }
        }

        // A mod switched off or reloaded: its names leave the game's table (another mod's, or the game's, back).
        internal static void Forget(string mod)
        {
            lock (Gate)
            {
                var changed = Added.Forget(mod);
                var table = GameTable;
                if (table != null) foreach (var c in changed) Apply(table, c.Key);
            }
        }

        // The game's table may be looked at (filled on the first lookup) only once the game has made the service its fill
        // needs (ei2, made by the game's constructor). Mods load before that (FixStartup): a lookup from a mod's Load
        // would leave the fill half done (the game registers its handler, then throws; every later lookup throws on
        // registering it again: no script would ever run in that session).
        static bool GameReady { get { return bpo.GetService<ei2>() != null; } }

        internal static bool Exists(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (!GameReady) return Added.Contains(name);
            return ea5.b(name) != null;
        }

        internal static string Owner(string name) { return string.IsNullOrEmpty(name) ? null : Added.OwnerOf(name); }

        internal static IList<string> Names()
        {
            var all = new HashSet<string>(StringComparer.Ordinal);
            if (GameReady) foreach (var k in ea5.b().Keys) all.Add(k);
            foreach (var k in Added.Keys) all.Add(k);
            return all.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        }

        internal static bool Run(string name, Character initiator, Character target, IDictionary<string, object> args)
        {
            if (string.IsNullOrEmpty(name)) return false;
            af7 d;
            if (GameReady) d = ea5.b(name);
            else { Entry e; d = Added.TryGet(name, out e) ? e.Delegate : null; }
            if (d == null) return false;
            d(initiator == null ? null : initiator.Entity as c5x, target == null ? null : target.Entity as c5x,
              args == null ? new Dictionary<string, object>() : new Dictionary<string, object>(args));
            return true;
        }
    }
}
