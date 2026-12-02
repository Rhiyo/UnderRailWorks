// The pure rules for the lines of Mods/mods.ini that name mods (no game or FNA: unit-tested in tests/Works.Tests).
// mods.ini holds "<id>=1/0" (on/off), "@order=A,B,C" (the player's load order) and "@profile=<name>".
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnderRailWorks.Internal
{
    static class ModsIni
    {
        // A new order that names only some mods (the loaded ones) keeps the others where the old order had them, each
        // after the mod it followed: a mod switched off for a while comes back to its place, not to the end.
        public static List<string> KeepPlaces(IList<string> ids, IList<string> old)
        {
            if (ids == null) return null;
            var result = ids.ToList();
            if (old == null) return result;
            Func<string, int> at = id => result.FindIndex(x => x.Equals(id, StringComparison.OrdinalIgnoreCase));
            for (int i = 0; i < old.Count; i++)
            {
                if (at(old[i]) >= 0) continue;
                int after = -1;
                for (int k = i - 1; k >= 0 && after < 0; k--) after = at(old[k]);
                result.Insert(after + 1, old[i]);
            }
            return result;
        }

        // A mod whose folder is gone is forgotten: its "<id>=1/0" line and its place in "@order" go. `present` holds
        // every mod that has a folder with its mod.json (switched off in Works or by a mod manager, or not loadable:
        // all still present, they keep their place and setting). The rest of the file, and the order of the rest of
        // "@order", stay as they were. `forgotten` lists the ids dropped (each once, in file order); the result equals
        // `lines` when there are none.
        public static List<string> Forget(IList<string> lines, ISet<string> present, out List<string> forgotten)
        {
            var gone = new List<string>();
            forgotten = gone;
            var result = new List<string>();
            Action<string> note = id => { if (!gone.Any(f => f.Equals(id, StringComparison.OrdinalIgnoreCase))) gone.Add(id); };
            foreach (var raw in lines)
            {
                var t = raw.Trim();
                int eq = t.IndexOf('=');
                if (t.Length == 0 || t[0] == ';' || eq <= 0) { result.Add(raw); continue; }
                string key = t.Substring(0, eq).Trim();
                if (key.Equals("@order", StringComparison.OrdinalIgnoreCase))
                {
                    var ids = t.Substring(eq + 1).Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                    var kept = ids.Where(x => present.Contains(x)).ToList();
                    foreach (var x in ids.Where(x => !present.Contains(x))) note(x);
                    if (kept.Count == ids.Count) { result.Add(raw); continue; }
                    // Nothing left: the line goes, and the comment above it that SetPlayerOrder writes with it.
                    if (kept.Count == 0)
                    {
                        if (result.Count > 0 && result[result.Count - 1].TrimStart().StartsWith("; @order", StringComparison.Ordinal)) result.RemoveAt(result.Count - 1);
                        continue;
                    }
                    result.Add("@order=" + string.Join(",", kept.ToArray()));
                    continue;
                }
                if (key[0] == '@' || present.Contains(key)) { result.Add(raw); continue; }
                note(key);
            }
            return result;
        }
    }
}
