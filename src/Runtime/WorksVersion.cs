// Works' version numbers (docs/Versioning.md): major.minor.patch, a dev build's "-dev.N" suffix and "+..." build
// metadata (the commit: 0.0.2-dev.14+g638ab07). Compared as SemVer does: the numbers first; then a version with a "-"
// suffix is lower than the same numbers without one (a dev build is older than the release it leads to); two suffixes
// compare part by part, numbers as numbers (dev.9 < dev.14) and below words, fewer parts lower; "+..." is ignored.
//   0.0.1 < 0.0.2-dev.1 < 0.0.2-dev.14 < 0.0.2
// Used for mod.json "works" (the lowest Works a mod needs) and Works' own update check. Nothing here touches the game:
// tests/Works.Tests compiles this file on its own, so keep it that way.
using System;
using System.Collections.Generic;

namespace UnderRailWorks.Internal
{
    internal sealed class WorksVersion : IComparable<WorksVersion>
    {
        internal readonly int Major, Minor, Patch;
        // The "-" suffix without its "-" ("dev.14"); null: none (a release).
        internal readonly string Pre;
        // The "+" metadata without its "+" ("g638ab07"); null: none. Never compared.
        internal readonly string Build;

        internal WorksVersion(int major, int minor, int patch, string pre = null, string build = null)
        {
            Major = major; Minor = minor; Patch = patch;
            Pre = string.IsNullOrEmpty(pre) ? null : pre; Build = string.IsNullOrEmpty(build) ? null : build;
        }

        // "0.0.2", "v0.0.2", "0.0.2-dev.14", "0.0.2-dev.14+g638ab07"; "1.2" and "1" are 1.2.0 and 1.0.0. Null: not a
        // version (empty, a fourth number, a part that isn't a number, an empty suffix part).
        internal static WorksVersion Parse(string s)
        {
            if (s == null) return null;
            s = s.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            string build = null, pre = null;
            int plus = s.IndexOf('+');
            if (plus >= 0) { build = s.Substring(plus + 1); s = s.Substring(0, plus); if (!Identifiers(build, false)) return null; }
            int dash = s.IndexOf('-');
            if (dash >= 0) { pre = s.Substring(dash + 1); s = s.Substring(0, dash); if (!Identifiers(pre, true)) return null; }
            var parts = s.Split('.');
            if (parts.Length > 3) return null;
            var n = new int[3];
            for (int i = 0; i < parts.Length; i++)
                if (!Number(parts[i], out n[i])) return null;
            return new WorksVersion(n[0], n[1], n[2], pre, build);
        }

        static bool Number(string s, out int n)
        {
            n = 0;
            if (s.Length == 0 || s.Length > 9) return false;
            foreach (char c in s) if (c < '0' || c > '9') return false;
            n = int.Parse(s);
            return true;
        }

        // Dot-separated parts of letters, digits and '-', none empty (SemVer's rule).
        static bool Identifiers(string s, bool pre)
        {
            if (s.Length == 0) return false;
            foreach (var part in s.Split('.'))
            {
                if (part.Length == 0) return false;
                foreach (char c in part) if (!(c < 128 && (char.IsLetterOrDigit(c) || c == '-'))) return false;
            }
            return true;
        }

        // A dev build: its suffix is "dev" or starts with "dev.".
        internal bool IsDev { get { return Pre != null && (Pre.Equals("dev", StringComparison.OrdinalIgnoreCase) || Pre.StartsWith("dev.", StringComparison.OrdinalIgnoreCase)); } }
        // A release: no suffix.
        internal bool IsRelease { get { return Pre == null; } }
        // The release after this one's numbers (0.0.1 -> 0.0.2; the middle number has no meaning yet).
        internal WorksVersion NextPatch() { return new WorksVersion(Major, Minor, Patch + 1); }
        // The same numbers, without suffix or metadata (0.0.2-dev.14+g638ab07 -> 0.0.2).
        internal WorksVersion Release() { return new WorksVersion(Major, Minor, Patch); }
        // True when this version is at least `need` (a mod's "works"): a dev build satisfies only releases before it
        // (0.0.2-dev.14 satisfies 0.0.1 and 0.0.2-dev.3, not 0.0.2).
        internal bool Satisfies(WorksVersion need) { return need == null || CompareTo(need) >= 0; }

        // Why a mod needing `need` can't load on `have`, for the Mods screen and the log; null when it can (or either is
        // unknown). A dev build of the very release the mod names says so, and how a mod allows dev builds:
        // "needs UnderRailWorks 0.0.1 or newer; this is a dev build of 0.0.1 (0.0.1-dev.502): the mod needs the release
        // (or write "works": "0.0.1-dev" in its mod.json to allow dev builds)". Otherwise "needs UnderRailWorks 0.0.3 or
        // newer (this is 0.0.2): update Works".
        internal static string TooOld(WorksVersion need, WorksVersion have)
        {
            if (need == null || have == null || have.Satisfies(need)) return null;
            string number = need.Release().ToString();
            if (have.IsDev && need.IsRelease && have.Release().SameAs(need))
                return "needs UnderRailWorks " + number + " or newer; this is a dev build of " + number + " (" + have.Short()
                    + "): the mod needs the release (or write \"works\": \"" + number + "-dev\" in its mod.json to allow dev builds)";
            return "needs UnderRailWorks " + need.Short() + " or newer (this is " + have.Short() + (have.IsDev ? ", a dev build" : "") + "): update Works";
        }

        public int CompareTo(WorksVersion other)
        {
            if (other == null) return 1;
            int c = Major.CompareTo(other.Major); if (c != 0) return c;
            c = Minor.CompareTo(other.Minor); if (c != 0) return c;
            c = Patch.CompareTo(other.Patch); if (c != 0) return c;
            return ComparePre(Pre, other.Pre);
        }

        // Two "-" suffixes (without the "-"; null: none) as SemVer orders them: none is higher than any; else part by
        // part, numbers as numbers and below words, fewer parts lower. Also used for mods' versions (ModIds.Compare).
        internal static int ComparePre(string pa, string pb)
        {
            int c;
            if (pa == null || pb == null) return pa == null ? (pb == null ? 0 : 1) : -1;
            string[] a = pa.Split('.'), b = pb.Split('.');
            for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
            {
                int x, y; bool xn = Number(a[i], out x), yn = Number(b[i], out y);
                if (xn && yn) c = x.CompareTo(y);
                else if (xn != yn) c = xn ? -1 : 1;     // numbers sort below words
                else c = string.CompareOrdinal(a[i], b[i]);
                if (c != 0) return c < 0 ? -1 : 1;
            }
            return a.Length.CompareTo(b.Length);
        }

        internal static int Compare(WorksVersion a, WorksVersion b) { return a == null ? (b == null ? 0 : -1) : a.CompareTo(b); }
        // Equal for ordering (the "+" metadata ignored).
        internal bool SameAs(WorksVersion other) { return other != null && CompareTo(other) == 0; }

        // "0.0.2-dev.14+g638ab07": everything, as written by the build.
        public override string ToString() { return Major + "." + Minor + "." + Patch + (Pre != null ? "-" + Pre : "") + (Build != null ? "+" + Build : ""); }
        // Without the "+" metadata ("0.0.2-dev.14"): what the update check and mod.json compare.
        internal string Short() { return Major + "." + Minor + "." + Patch + (Pre != null ? "-" + Pre : ""); }

        // The newest of these that a build of `have` may be offered: a release is offered releases only; a dev build is
        // offered releases and dev builds. Null when none is newer than `have`.
        internal static WorksVersion Newest(IEnumerable<string> published, WorksVersion have)
        {
            WorksVersion best = null;
            foreach (var s in published)
            {
                var v = Parse(s);
                if (v == null || !(v.IsRelease || (v.IsDev && have != null && have.IsDev))) continue;
                if (have != null && v.CompareTo(have) <= 0) continue;
                if (best == null || v.CompareTo(best) > 0) best = v;
            }
            return best;
        }
    }
}
