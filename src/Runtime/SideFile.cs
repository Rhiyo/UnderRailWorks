// Works' JSON files beside the game's own (UnderRailWorks.json in a save's folder, <name>.char.works.json beside an
// exported character): written so that a later Works' additions survive an older one. Load keeps the whole file;
// a save writes back what was read with Works' own keys replaced, every other key kept as it was, and "format" never
// lowered (max of the file's and this Works'): a player who goes back to an older Works, or shares a save folder with
// one, keeps what the newer one wrote. No game or FNA here (tests/Works.Tests runs it).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace UnderRailWorks.Internal
{
    static class SideFile
    {
        // The file's "format" (1 when it has none or it isn't a number).
        internal static double FormatOf(Dictionary<string, object> root)
        {
            object v;
            if (root == null || !root.TryGetValue("format", out v) || v == null) return 1;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return 1; }
        }

        // What to write: read (the file as it was loaded; null: none) with each of ownKeys replaced by own's value (a key
        // own doesn't have, or has as null, is removed: it is Works' and Works no longer writes it), every other key kept,
        // and "format" = max(the file's, format). A new dictionary; read isn't changed.
        internal static Dictionary<string, object> Merge(Dictionary<string, object> read, IDictionary<string, object> own, IEnumerable<string> ownKeys, double format)
        {
            var root = read == null ? new Dictionary<string, object>(StringComparer.Ordinal) : new Dictionary<string, object>(read, StringComparer.Ordinal);
            foreach (var k in ownKeys) root.Remove(k);
            foreach (var kv in own) if (kv.Value != null) root[kv.Key] = kv.Value;
            root["format"] = Math.Max(FormatOf(read), format);
            return root;
        }

        // The file has keys of a later Works' (not one of ownKeys, nor "format"): it must be kept even when this Works
        // has nothing to write in it.
        internal static bool HasOthers(Dictionary<string, object> read, IEnumerable<string> ownKeys)
        {
            if (read == null) return false;
            var own = new HashSet<string>(ownKeys, StringComparer.Ordinal) { "format" };
            return read.Keys.Any(k => !own.Contains(k));
        }
    }
}
