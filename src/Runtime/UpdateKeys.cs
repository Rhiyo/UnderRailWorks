// UnderRailWorks: mod.json "updateKeys" as the update check reads them, and the newest version in a GitHub repo's
// releases (UpdateCheck.cs does the fetching). Pure logic (no game, no network): tests/Works.Tests.
//   GitHub:owner/repo          releases tagged vX.Y.Z
//   GitHub:owner/repo@Prefix   releases tagged Prefix-vX.Y.Z (several mods in one repo)
//   Nexus:123                  a mod page on Nexus
// The text goes into a URL, so it is checked first: GitHub's own rules for owner and repository names, a prefix of
// letters, digits, '.', '_' and '-', a Nexus id of digits. Anything else is refused with why.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace UnderRailWorks.Internal
{
    sealed class UpdateKey
    {
        internal string Text;          // as written (Works' own may end in "+dev")
        internal bool GitHub, Nexus;
        internal string Repo;          // "owner/repo"
        internal string Prefix = "v";  // the tag's start before the version: "v" or "<Prefix>-v"
        internal bool Dev;             // pre-releases count too (Works' dev builds)
        internal int NexusId;

        static readonly Regex Owner = new Regex("^[A-Za-z0-9](?:[A-Za-z0-9]|-(?=[A-Za-z0-9])){0,38}$");
        static readonly Regex Name = new Regex("^[A-Za-z0-9._-]{1,100}$");
        static readonly Regex PrefixText = new Regex("^[A-Za-z0-9._-]{1,64}$");

        // The key, or null with why (a key Works doesn't know, or text that can't go into a URL).
        internal static UpdateKey Parse(string text, out string why)
        {
            why = null;
            var k = new UpdateKey { Text = text };
            var s = (text ?? "").Trim();
            if (s.EndsWith("+dev", StringComparison.Ordinal)) { k.Dev = true; s = s.Substring(0, s.Length - 4); }
            if (s.StartsWith("GitHub:", StringComparison.OrdinalIgnoreCase))
            {
                var spec = s.Substring(7);
                var at = spec.IndexOf('@');
                if (at >= 0)
                {
                    var p = spec.Substring(at + 1);
                    if (!PrefixText.IsMatch(p)) { why = "the tag prefix after @ may only have letters, digits, '.', '_' and '-'"; return null; }
                    k.Prefix = p + "-v"; spec = spec.Substring(0, at);
                }
                var parts = spec.Split('/');
                if (parts.Length != 2 || !Owner.IsMatch(parts[0]) || !Name.IsMatch(parts[1]) || parts[1] == "." || parts[1] == "..")
                { why = "not GitHub:owner/repo (an owner and a repository name as GitHub allows them)"; return null; }
                k.GitHub = true; k.Repo = parts[0] + "/" + parts[1];
                return k;
            }
            if (s.StartsWith("Nexus:", StringComparison.OrdinalIgnoreCase))
            {
                int id;
                var n = s.Substring(6);
                if (n.Length == 0 || n.Length > 9 || !n.All(char.IsDigit) || !int.TryParse(n, out id) || id <= 0) { why = "not Nexus:<mod number>"; return null; }
                k.Nexus = true; k.NexusId = id;
                return k;
            }
            why = "not a place Works knows (GitHub:owner/repo, GitHub:owner/repo@Prefix, Nexus:id)";
            return null;
        }

        // The page players get it from. A GitHub key without a tag prefix and without "+dev" (Works' own key, or a repo
        // that releases one mod): the repo's latest release (/releases/latest: GitHub's newest release that isn't a
        // pre-release; in Works' repo that is always Works, release.sh marks it so and release-mod.sh never does). With
        // a prefix (several mods in one repo) or "+dev" (pre-releases count): the release list.
        internal string Page { get { return GitHub ? "https://github.com/" + Repo + (Prefix == "v" && !Dev ? "/releases/latest" : "/releases") : Nexus ? "https://www.nexusmods.com/underrailexpedition/mods/" + NexusId : Text; } }

        // The versions (tag text after the prefix) among a repo's releases (GitHub's JSON, parsed: objects with
        // tag_name, draft, prerelease) this key counts: never drafts, pre-releases only for Dev.
        internal List<string> Versions(IEnumerable<object> releases)
        {
            var list = new List<string>();
            foreach (var r in releases.OfType<Dictionary<string, object>>())
            {
                if (Flag(r, "draft") || (!Dev && Flag(r, "prerelease"))) continue;
                object t; var tag = r.TryGetValue("tag_name", out t) ? t as string : null;
                if (tag != null && tag.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) list.Add(tag.Substring(Prefix.Length));
            }
            return list;
        }
        static bool Flag(Dictionary<string, object> r, string key) { object v; return r.TryGetValue(key, out v) && v is bool && (bool)v; }

        // The highest version among texts ("1.2.0", "1.10", "2", "1.3.0-beta" below "1.3.0": ModIds.Compare); null: none parses.
        internal static string Highest(IEnumerable<string> versions)
        {
            string best = null;
            foreach (var t in versions.Where(t => Number(t) != null))
                if (best == null || Newer(t, best)) best = t;
            return best;
        }
        // True when version text a is higher than b (ModIds.Compare: suffixes count).
        internal static bool Newer(string a, string b) { return ModIds.Compare(Number(a), ModIds.PreOf(a), Number(b), ModIds.PreOf(b)) > 0; }
        internal static Version Number(string s)
        {
            if (s == null) return null;
            s = s.Trim().TrimStart('v', 'V'); var dash = s.IndexOfAny(new[] { '-', '+', ' ' }); if (dash > 0) s = s.Substring(0, dash);
            Version v; int n;
            if (Version.TryParse(s, out v)) return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
            return int.TryParse(s, out n) ? new Version(n, 0, 0, 0) : null;
        }
    }
}
