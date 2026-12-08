// The pure rules of mods' settings files, config\<mod id>.ini (ModSettings; no game or FNA: unit-tested in
// tests/Works.Tests). "key=value" lines (spaces around both trimmed), comments starting with ';' or '#', "[section]"
// lines ignored; the last of two lines with one key wins. Lines whose key starts with '@' are Works' own: the first
// line of every file Works writes is "@version=1", the file format's version, so a later Works can tell how a file was
// written (a migration of defaults or renamed keys needs that); they are kept in the file and never among the mod's
// keys. Numbers are read with the invariant culture.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace UnderRailWorks.Internal
{
    static class ModIni
    {
        internal const int Format = 1;
        internal const string FormatKey = "@version";
        internal static string FormatLine { get { return FormatKey + "=" + Format.ToString(CultureInfo.InvariantCulture); } }

        // The mod's keys and values into values (any case); returns the file's format version, 0 when it has none.
        // works: Works' own "@" lines (key with its '@'), when given.
        internal static int Parse(IEnumerable<string> lines, IDictionary<string, string> values, IDictionary<string, string> works = null)
        {
            int format = 0;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[' || eq < 0) continue;
                string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                if (key.StartsWith("@"))
                {
                    int v;
                    if (key.Equals(FormatKey, StringComparison.OrdinalIgnoreCase) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) format = v;
                    if (works != null) works[key] = value;
                    continue;     // Works' own line, not a mod's key
                }
                values[key] = value;
            }
            return format;
        }

        // A new file's text: the defaults a mod passes, with the format line first (unless they start with one).
        internal static string WithFormat(string defaults)
        {
            defaults = (defaults ?? "").Replace("\r\n", "\n");
            return defaults.TrimStart().StartsWith(FormatKey + "=", StringComparison.OrdinalIgnoreCase) ? defaults : FormatLine + "\n" + defaults;
        }

        // Why key can't be a settings key, or null: it must read back as written ("a=b" would be key "a").
        internal static string KeyProblem(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Trim().Length == 0) return "a settings key can't be empty";
            if (key.Trim() != key) return "a settings key can't start or end with a space";
            if (key.IndexOfAny(new[] { '=', '\n', '\r' }) >= 0) return "a settings key can't have '=' or a line break";
            if (";#[@".IndexOf(key[0]) >= 0) return "a settings key can't start with ';', '#', '[' (comments and sections) or '@' (Works' own)";
            return null;
        }
        // Why value can't be a settings value, or null.
        internal static string ValueProblem(string value)
        {
            return value != null && value.IndexOfAny(new[] { '\n', '\r' }) >= 0 ? "a settings value can't have a line break" : null;
        }

        // The file's lines with key set to value: its "key=" line, however spaced (the last one when the key is there
        // twice, as that is the one read), or a new line at the end; the format line added first when missing.
        internal static List<string> Set(IEnumerable<string> lines, string key, string value)
        {
            var result = lines.ToList();
            int i = result.FindLastIndex(l => { int eq = l.IndexOf('='); var t = l.TrimStart(); return eq > 0 && !t.StartsWith(";") && !t.StartsWith("#") && string.Equals(l.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase); });
            if (i >= 0) result[i] = key + "=" + value;
            else result.Add(key + "=" + value);
            if (!result.Any(l => l.TrimStart().StartsWith(FormatKey + "=", StringComparison.OrdinalIgnoreCase))) result.Insert(0, FormatLine);
            return result;
        }

        // A whole number (a trailing % allowed), kept within min..max; fallback when it isn't one.
        internal static int ParseInt(string value, int fallback, int min, int max)
        {
            int n;
            return int.TryParse((value ?? "").Trim().TrimEnd('%', ' '), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? Math.Max(min, Math.Min(max, n)) : fallback;
        }
    }
}
