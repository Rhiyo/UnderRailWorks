// UnderRailWorks: one rule for two mods using the same name (docs/ModdingGuide.md, "Two mods using the same name"):
// for game things a mod replaces by name (a texture, an icon, a game text, a song or sound, a zone id, a stock feat's
// text...), every mod's entry is kept; the one in effect is the mod lowest in the load order (the same "the later
// mod has the final say" as everywhere else); a clash is logged naming both mods and which one wins; and when the
// winner is switched off or reloaded away, the next one's entry comes back. Pure logic (no game): tests/Works.Tests.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnderRailWorks.Internal
{
    sealed class OwnedStack<T>
    {
        sealed class Entry { public string Mod; public T Value; public long Seq; }
        readonly string what;
        readonly Func<string, int> rank;
        readonly Action<string> log;
        readonly Dictionary<string, List<Entry>> entries;
        long seq;

        // what: the kind of thing, for the log ("texture", "game text"); rank: a mod's place in the load order (higher
        // wins); log: where clashes are written. Works makes them with Stacks.Make (ModLoader's order, UnderRailWorks.log).
        internal OwnedStack(string what, Func<string, int> rank, Action<string> log, IEqualityComparer<string> keys = null)
        {
            this.what = what;
            this.rank = rank;
            this.log = log;
            entries = new Dictionary<string, List<Entry>>(keys ?? StringComparer.OrdinalIgnoreCase);
        }

        // The entry in effect for a key, ordered by load order (then by when it was set).
        Entry Top(List<Entry> list) { return list.Count == 1 ? list[0] : list.OrderBy(e => rank(e.Mod)).ThenBy(e => e.Seq).LastOrDefault(); }

        // mod's value for key (its earlier one replaced). True when it is the one in effect now.
        internal bool Set(string mod, string key, T value)
        {
            mod = mod ?? "";
            lock (entries)
            {
                List<Entry> list;
                if (!entries.TryGetValue(key, out list)) entries[key] = list = new List<Entry>();
                var mine = list.FirstOrDefault(e => string.Equals(e.Mod, mod, StringComparison.OrdinalIgnoreCase));
                if (mine == null) list.Add(mine = new Entry { Mod = mod });
                mine.Value = value; mine.Seq = ++seq;
                var top = Top(list);
                if (list.Count > 1)
                    log("clash: " + what + " " + key + " is set by " + string.Join(" and ", list.Select(e => Name(e.Mod)).Distinct().ToArray()) + ": " + Name(top.Mod) + "'s is used (later in the load order)");
                return top == mine;
            }
        }
        static string Name(string mod) { return string.IsNullOrEmpty(mod) ? "?" : mod; }

        // The value in effect for key; false: no mod set one.
        internal bool TryGet(string key, out T value)
        {
            lock (entries)
            {
                List<Entry> list;
                var top = key != null && entries.TryGetValue(key, out list) ? Top(list) : null;
                value = top == null ? default(T) : top.Value;
                return top != null;
            }
        }
        // Who set the value in effect for key (null: none).
        internal string OwnerOf(string key) { lock (entries) { List<Entry> list; var top = key != null && entries.TryGetValue(key, out list) ? Top(list) : null; return top == null ? null : top.Mod; } }
        internal bool Contains(string key) { T v; return TryGet(key, out v); }
        internal int Count { get { lock (entries) return entries.Count; } }
        internal List<string> Keys { get { lock (entries) return entries.Keys.ToList(); } }
        // Every entry's value, in effect or not.
        internal List<T> AllValues { get { lock (entries) return entries.Values.SelectMany(l => l.Select(e => e.Value)).ToList(); } }
        // mod has an entry (in effect or not).
        internal bool Has(string mod) { lock (entries) return entries.Values.Any(l => l.Any(e => string.Equals(e.Mod, mod, StringComparison.OrdinalIgnoreCase))); }

        // mod's entries go (switched off, reloaded, failed). Returns the keys whose value in effect changed, each with
        // the value now in effect (another mod's that comes back, or none: hasValue false), for the caller to apply.
        internal List<Change> Forget(string mod)
        {
            var changed = new List<Change>();
            lock (entries)
            {
                foreach (var key in entries.Keys.ToList())
                {
                    var list = entries[key];
                    var top = Top(list);
                    if (list.RemoveAll(e => string.Equals(e.Mod, mod, StringComparison.OrdinalIgnoreCase)) == 0) continue;
                    if (list.Count == 0) entries.Remove(key);
                    var now = list.Count == 0 ? null : Top(list);
                    if (now == top) continue;
                    changed.Add(new Change { Key = key, HasValue = now != null, Value = now == null ? default(T) : now.Value, Owner = now == null ? null : now.Mod });
                    if (now != null) log("clash: " + what + " " + key + ": " + mod + "'s went, " + now.Mod + "'s is used again");
                }
            }
            return changed;
        }
        // A key whose value in effect changed by Forget.
        internal sealed class Change { public string Key; public bool HasValue; public T Value; public string Owner; }
    }
}
