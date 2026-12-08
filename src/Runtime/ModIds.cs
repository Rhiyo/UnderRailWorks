// The rules for mod ids, shared by Works (ModLoader), the launcher's run of mods' patchers (src/Installer/ModPatchers.cs)
// and the unit tests (tests/Works.Tests): no game or FNA here, and only what Mono's mcs compiles (the patching library
// is built with it).
// A mod id (mod.json "id", required) is 1 to 64 ASCII letters, digits, '_' and '-', starting with a letter or digit,
// and not a Windows device name (CON, PRN, AUX, NUL, COM1-COM9, LPT1-LPT9: `config\CON.ini` can't be a file). No
// '.': names written into saves use it as the separator between a mod's id and its own name ("mymod.met_bob"), so an
// id with one would make them ambiguous (docs/ModJson.md). Ids are compared ignoring case everywhere.
using System;
using System.Linq;

namespace UnderRailWorks.Internal
{
    static class ModIds
    {
        internal const int MaxLength = 64;
        static readonly string[] DeviceNames = { "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };

        // A character a mod id may have: ASCII letters and digits, '_' and '-'.
        internal static bool IdChar(char c) { return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-'; }

        // Why id can't be a mod id (for the Mods screen: "its id ... "), or null when it can.
        internal static string Problem(string id)
        {
            if (string.IsNullOrEmpty(id)) return "it has no id (mod.json \"id\")";
            if (!id.All(IdChar)) return "its id \"" + id + "\" may only use ASCII letters, digits, '_' and '-'";
            if (!char.IsLetterOrDigit(id[0])) return "its id \"" + id + "\" must start with a letter or a digit";
            if (id.Length > MaxLength) return "its id \"" + id + "\" is longer than " + MaxLength + " characters";
            if (DeviceNames.Any(d => d.Equals(id, StringComparison.OrdinalIgnoreCase))) return "its id \"" + id + "\" is a name Windows keeps for a device (no file can be named so)";
            return null;
        }
        // A well-formed mod id (Problem is null).
        internal static bool Valid(string id) { return Problem(id) == null; }

        // Ids Works uses for itself: "UnderRailWorks..." is Works' own owner name (commands, content-pack keys, update
        // checks, save sections, the load warning's filter), "Works" its settings tab, "profiles" its folder in Mods,
        // "tokens" a line of the patchers' report (patchers.txt). (Mods' Harmony ids are "mod.<id>": no mod id can name
        // one of Works' own Harmony owners, "UnderRailWorks.*".) Kept free as well, before any mod takes them: names
        // that mean something else in mod.json, packs, section keys and messages ("game" is the packs' "game:"
        // marker; the game, its stores, the libraries Works carries, and words a list of mods could mean).
        static readonly string[] ReservedIds = { "Works", "profiles", "tokens", "game", "underrail", "bepinex", "harmony", "steam", "gog", "galaxy", "fna", "player", "all", "none" };
        internal static bool Reserved(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return id.StartsWith("UnderRailWorks", StringComparison.OrdinalIgnoreCase) || ReservedIds.Any(r => r.Equals(id, StringComparison.OrdinalIgnoreCase));
        }
        // Why a mod can't have this id (Problem, then Reserved), or null.
        internal static string Refused(string id)
        {
            var p = Problem(id);
            if (p != null) return p;
            return Reserved(id) ? "its id \"" + id + "\" is reserved for UnderRailWorks itself: the mod needs another id (mod.json \"id\")" : null;
        }

        // --- mod.json values --------------------------------------------------------------------------------------------

        // "1.2", "1.2.0", "v1.2", "1.2.0-beta": the numbers, always major.minor.build.revision, missing parts 0, so "1.2"
        // and "1.2.0" are equal (System.Version alone says 1.2 < 1.2.0). Null when it isn't a version. The suffix is
        // PreOf; compare whole versions with Compare.
        internal static Version ParseVersion(string s)
        {
            Version v;
            s = (s ?? "").Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int cut = s.IndexOfAny(new[] { '-', '+', ' ' });
            if (cut > 0) s = s.Substring(0, cut);
            if (s.Length > 0 && s.IndexOf('.') < 0) s += ".0";
            return Version.TryParse(s, out v) ? Norm(v) : null;
        }
        // Exactly one version as mod.json writes it: an optional 'v', one to four numbers with dots, an optional
        // "-suffix" of letters, digits, '.' and '-' (PreOf; a version with one is lower than without: Compare). Nothing else around it.
        internal static bool VersionText(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            int i = s[0] == 'v' || s[0] == 'V' ? 1 : 0, parts = 0;
            while (true)
            {
                int start = i;
                while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
                if (i == start) return false;
                parts++;
                if (i < s.Length && s[i] == '.' && parts < 4) { i++; continue; }
                break;
            }
            if (i == s.Length) return true;
            if (s[i] != '-' || i + 1 == s.Length) return false;
            for (i++; i < s.Length; i++)
                if (!((s[i] >= 'a' && s[i] <= 'z') || (s[i] >= 'A' && s[i] <= 'Z') || (s[i] >= '0' && s[i] <= '9') || s[i] == '.' || s[i] == '-')) return false;
            return true;
        }
        // The "-" suffix of a version text without its "-" ("1.2.0-beta.2+abc" -> "beta.2"); null: none (a release).
        internal static string PreOf(string s)
        {
            s = (s ?? "").Trim();
            int end = s.IndexOfAny(new[] { '+', ' ' }); if (end >= 0) s = s.Substring(0, end);
            int dash = s.IndexOf('-');
            return dash < 0 || dash == s.Length - 1 ? null : s.Substring(dash + 1);
        }
        // Two mods' versions: the numbers first; then, as SemVer and Works' own versions do, a version with a suffix is
        // lower than the same numbers without one (1.2.0-beta < 1.2.0), two suffixes compared part by part
        // (beta.2 < beta.10 < rc.1). A null version is lower than any.
        internal static int Compare(Version a, string aPre, Version b, string bPre)
        {
            a = Norm(a); b = Norm(b);
            if (a == null || b == null) return a == null ? (b == null ? 0 : -1) : 1;
            int c = a.CompareTo(b);
            return c != 0 ? Math.Sign(c) : WorksVersion.ComparePre(aPre, bPre);
        }
        internal static Version Norm(Version v) { return v == null ? null : new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision)); }

        // A "requires" / "optional" / "incompatible" entry: "Other", "Other >= 1.2" or "Other@1.2", both meaning at least
        // 1.2 (the '@' form keeps that meaning: docs/ModJson.md). Null when it parses (id, and min: the version, or null
        // for none); else why not ("Other < 2.0": "<" isn't a way to write a version; an id that isn't a mod id, a
        // version that isn't one). A wrong entry is an error, never taken as another id. After ">=" or "@" comes exactly
        // one version (VersionText): "Other >= 1.2 < 2" or "Other >= 1.2, < 2.0" is refused, never read with the upper
        // bound dropped (a later Works may add ranges: this one must not half-read them).
        internal static string ParseDependency(string text, out string id, out Version min) { string pre; return ParseDependency(text, out id, out min, out pre); }
        // The same, with the minimum's "-" suffix (PreOf: "Other >= 1.2.0-beta" accepts 1.2.0-beta, 1.2.0-rc.1, 1.2.0).
        internal static string ParseDependency(string text, out string id, out Version min, out string minPre)
        {
            id = null; min = null; minPre = null;
            var t = (text ?? "").Trim();
            int ge = t.IndexOf(">=", StringComparison.Ordinal), at = t.IndexOf('@');
            int cut = ge >= 0 ? ge : at, skip = ge >= 0 ? 2 : 1;
            var name = (cut < 0 ? t : t.Substring(0, cut)).Trim();
            if (!Valid(name)) return "\"" + text + "\" isn't \"<mod id>\", \"<mod id> >= <version>\" or \"<mod id>@<version>\"";
            if (cut >= 0)
            {
                var after = t.Substring(cut + skip).Trim();
                min = VersionText(after) ? ParseVersion(after) : null;
                minPre = min == null ? null : PreOf(after);
                if (min == null) return "\"" + text + "\": \"" + after + "\" isn't a version (like 1.2.0; one lowest version only, no ranges)";
            }
            id = name;
            return null;
        }

        // --- Names written into saves (docs/ContentPacks.md, "Names in saves") ---------------------------------------
        // Every name Works makes from a mod's id has the id lower-cased (ids are compared ignoring case, the game's
        // variables and status codes aren't: renaming "mymod" to "MyMod" must not lose a flag), and '.' or ':' between
        // the id and the mod's own name: neither can be in a mod id or a content id (ContentIdProblem), so every name
        // splits back one way only.

        // The mod-id part of a generated name.
        internal static string Lower(string modId) { return (modId ?? "").ToLowerInvariant(); }

        // Why id can't be an id a mod gives its content (an item, status, feat, quest, recipe, trigger, zone, slot,
        // ability), or null when it can: not empty, no '.', ':', '\', '/' or whitespace (those separate the parts of
        // the names Works makes from it, and paths).
        internal static string ContentIdProblem(string id)
        {
            if (string.IsNullOrEmpty(id)) return "an id is needed";
            foreach (char c in id)
                if (c == '.' || c == ':' || c == '\\' || c == '/' || char.IsWhiteSpace(c))
                    return "\"" + id + "\" has a " + (char.IsWhiteSpace(c) ? "space" : "'" + c + "'") + " (ids can't have '.', ':', '\\', '/' or spaces)";
            return null;
        }
        // Throws ArgumentException (with what for: "an item id ...") when id can't be a content id; else returns it.
        internal static string CheckContentId(string what, string id)
        {
            var p = ContentIdProblem(id);
            if (p != null) throw new ArgumentException("a " + what + " id: " + p);
            return id;
        }

        // "<mod id>.<name>": a mod's quest ids, pack variables, recipes and zones.
        internal static string Qualified(string modId, string name) { return Lower(modId) + "." + name; }
        // A name a content pack writes (a variable, a quest id): "game:<name>" is the game's own (returned without the
        // marker); "<mod id>.<name>" another mod's (the part before the first '.' a well-formed mod id, the rest not
        // empty: returned with that id lower-cased; installed or not can't be known here); a name without '.' is the
        // pack's own mod's ("<mod id>.<name>", or as written without a mod). Throws FormatException for a dotted name
        // that isn't "<mod id>.<name>" (".x", "x.", "my mod.x").
        internal const string GameMarker = "game:";
        internal static string PackName(string name, string modId)
        {
            if (string.IsNullOrEmpty(name)) return name;
            if (name.StartsWith(GameMarker, StringComparison.OrdinalIgnoreCase)) return name.Substring(GameMarker.Length);
            int dot = name.IndexOf('.');
            if (dot >= 0)
            {
                string mod = name.Substring(0, dot), rest = name.Substring(dot + 1);
                if (!Valid(mod) || rest.Length == 0) throw new FormatException("\"" + name + "\" isn't <mod id>.<name> (another mod's) nor a name of this mod's own (no '.'); \"game:<name>\" names the game's");
                return Qualified(mod, rest);
            }
            return string.IsNullOrEmpty(modId) ? name : Qualified(modId, name);
        }

        // A trigger's "once" record (a game variable, set when it first fired): "works_once:<mod id>:<trigger id>".
        internal static string OnceRecord(string modId, string triggerId) { return "works_once:" + Lower(modId) + ":" + triggerId; }
        // A mod item's code ("works.<mod id>.<id>") and its path ("works\<mod id>\<id>").
        internal static string ItemCode(string modId, string id) { return "works." + Lower(modId) + "." + id; }
        internal static string ItemPath(string modId, string id) { return "works\\" + Lower(modId) + "\\" + id; }
        // A mod status effect's code: "mod:<mod id>:<id>".
        internal static string StatusCode(string modId, string id) { return "mod:" + Lower(modId) + ":" + id; }
        // A mod equipment slot's key: "<mod id>:<id>".
        internal static string SlotKey(string modId, string id) { return Lower(modId) + ":" + id; }

        // A mod feat's key (the save keeps it; it is also the name of a type the game lower-cases):
        // "mod_<mod id>__<id>", lower case, each part with every character but a-z and 0-9 written as '_' and two hex
        // digits ("_5f" for '_', "_2d" for '-'; '_u' and four for one past 0x7F). An escape is always '_' and then a
        // hex digit or 'u', so "__" only ever separates the two parts: two different (mod, id) pairs never meet.
        internal static string FeatKey(string modId, string id) { return "mod_" + Escape(Lower(modId)) + "__" + Escape((id ?? "").ToLowerInvariant()); }
        static string Escape(string s)
        {
            var b = new System.Text.StringBuilder(s.Length);
            foreach (char c in s)
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) b.Append(c);
                else if (c < 0x80) b.Append('_').Append(((int)c).ToString("x2"));
                else b.Append("_u").Append(((int)c).ToString("x4"));
            return b.ToString();
        }
    }
}
