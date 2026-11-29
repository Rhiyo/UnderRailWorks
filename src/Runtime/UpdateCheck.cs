// UnderRailWorks: update checks, as SMAPI's. Each mod says where it's published in mod.json:
//   "updateKeys": ["GitHub:owner/repo"]            releases tagged vX.Y.Z
//                 ["GitHub:owner/repo@MyMod"]      releases tagged MyMod-vX.Y.Z (several mods in one repo, release-mod.sh)
//                 ["Nexus:123"]                    the mod's page on Nexus (UnderRail's section)
// Works checks itself too (its GitHub releases). Once a start, in the background, at most every 12 hours (the answers
// are kept in Mods\updates.json, readable); a newer version shows on the Mods screen and in the log. Nothing about the
// player is sent: the requests only name the repository or mod. UpdateChecks=0 in UnderRailWorks.ini turns it off.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Update checks: the mods (and Works) with a newer version published.
    public static class Updates
    {
        // Mod id ("UnderRailWorks" for Works) -> the newer version found (as published) and the page to get it from
        // (its GitHub releases or Nexus page). Filled in the background once a start; stays empty with UpdateChecks=0
        // or under a mod manager (--mods-path).
        public static IReadOnlyDictionary<string, KeyValuePair<string, string>> Available { get { lock (found) return new Dictionary<string, KeyValuePair<string, string>>(found); } }
        internal static readonly Dictionary<string, KeyValuePair<string, string>> found = new Dictionary<string, KeyValuePair<string, string>>();
    }
}

namespace UnderRailWorks.Internal
{
    static class UpdateCheck
    {
        const string WorksRepo = "GitHub:Rhiyo/UnderRailWorks";
        static string CachePath { get { return Path.Combine(ModLoader.ModsFolder, "updates.json"); } }

        internal static void Start()
        {
            if (!FixSettings.UpdateChecks) { Log.Write("updates: not checked (UpdateChecks=0)"); return; }
            if (ModLoader.Managed) { Log.Write("updates: left to the mod manager (--mods-path)"); return; }
            var wanted = new List<KeyValuePair<string, ModInfo>>();     // key -> mod (null: Works)
            wanted.Add(new KeyValuePair<string, ModInfo>(WorksRepo, null));
            foreach (var m in ModLoader.Mods) foreach (var k in m.UpdateKeys) wanted.Add(new KeyValuePair<string, ModInfo>(k, m));
            var t = new Thread(() => Run(wanted)) { IsBackground = true, Name = "UnderRailWorks update check" };
            t.Start();
        }

        static void Run(List<KeyValuePair<string, ModInfo>> wanted)
        {
            try
            {
                var cache = ReadCache();
                bool fresh = cache.ContainsKey("checked") && (DateTime.UtcNow - DateTime.Parse((string)cache["checked"], null, System.Globalization.DateTimeStyles.RoundtripKind)).TotalHours < 12;
                var latest = fresh && cache.ContainsKey("latest") ? ((Dictionary<string, object>)cache["latest"]).ToDictionary(kv => kv.Key, kv => (string)kv.Value) : new Dictionary<string, string>();
                if (!fresh)
                {
                    foreach (var key in wanted.Select(w => w.Key).Distinct())
                    {
                        try { var v = Ask(key); if (v != null) latest[key] = v; }
                        catch (Exception ex) { Log.Write("updates: " + key + ": " + ex.Message); }
                    }
                    var save = new Dictionary<string, object> { { "checked", DateTime.UtcNow.ToString("o") }, { "latest", latest.ToDictionary(kv => kv.Key, kv => (object)kv.Value) } };
                    try { var tmp = CachePath + ".tmp"; File.WriteAllText(tmp, Json.Write(save)); if (File.Exists(CachePath)) File.Delete(CachePath); File.Move(tmp, CachePath); } catch { }
                }
                foreach (var w in wanted)
                {
                    string v; if (!latest.TryGetValue(w.Key, out v)) continue;
                    var have = w.Value == null ? ModInfo.Norm(new Version(FixVersion.Value)) : w.Value.Version;
                    var theirs = ParseVersion(v);
                    if (have == null || theirs == null || theirs <= have) continue;
                    var id = w.Value == null ? "UnderRailWorks" : w.Value.Id;
                    lock (Updates.found) Updates.found[id] = new KeyValuePair<string, string>(v, Where(w.Key));
                    Log.Write("updates: " + id + " " + v + " is out (this is " + have + "): " + Where(w.Key));
                }
                if (!fresh) Log.Write("updates: checked " + wanted.Select(w => w.Key).Distinct().Count() + " place(s), " + Updates.found.Count + " update(s)");
            }
            catch (Exception ex) { Log.Write("updates: " + ex.Message); }
        }

        static Dictionary<string, object> ReadCache()
        {
            try { if (File.Exists(CachePath)) return Json.Parse(File.ReadAllText(CachePath)) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
            catch { }
            return new Dictionary<string, object>();
        }

        // The newest version a key's place has, or null.
        static string Ask(string key)
        {
            if (key.StartsWith("GitHub:", StringComparison.OrdinalIgnoreCase))
            {
                var spec = key.Substring(7); string prefix = "v"; var at = spec.IndexOf('@');
                if (at > 0) { prefix = spec.Substring(at + 1) + "-v"; spec = spec.Substring(0, at); }
                var json = Json.Parse(Http("https://api.github.com/repos/" + spec + "/releases?per_page=100", null)) as List<object>;
                if (json == null) return null;
                var versions = json.OfType<Dictionary<string, object>>()
                    .Where(r => !(r.ContainsKey("draft") && r["draft"] is bool && (bool)r["draft"]) && !(r.ContainsKey("prerelease") && r["prerelease"] is bool && (bool)r["prerelease"]))
                    .Select(r => r.ContainsKey("tag_name") ? r["tag_name"] as string : null)
                    .Where(t => t != null && t.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Select(t => t.Substring(prefix.Length))
                    .Where(t => ParseVersion(t) != null).OrderByDescending(t => ParseVersion(t)).ToList();
                return versions.FirstOrDefault();
            }
            if (key.StartsWith("Nexus:", StringComparison.OrdinalIgnoreCase))
            {
                int id; if (!int.TryParse(key.Substring(6), out id)) return null;
                var body = "{\"query\":\"{ mod(modId: " + id + ", gameId: 2933) { version } }\"}";     // 2933: UnderRail's Nexus section (underrailexpedition)
                var json = Json.Parse(Http("https://api.nexusmods.com/v2/graphql", body)) as Dictionary<string, object>;
                var data = json != null && json.ContainsKey("data") ? json["data"] as Dictionary<string, object> : null;
                var mod = data != null && data.ContainsKey("mod") ? data["mod"] as Dictionary<string, object> : null;
                if (mod == null && json != null && json.ContainsKey("errors")) Log.Write("updates: " + key + ": Nexus answered " + Json.Write(json["errors"], false));
                return mod != null && mod.ContainsKey("version") ? (mod["version"] as string) : null;
            }
            Log.Write("updates: " + key + " isn't a place Works knows (GitHub:owner/repo, GitHub:owner/repo@Prefix, Nexus:id)");
            return null;
        }

        static string Where(string key)
        {
            if (key.StartsWith("GitHub:", StringComparison.OrdinalIgnoreCase)) { var spec = key.Substring(7); var at = spec.IndexOf('@'); return "https://github.com/" + (at > 0 ? spec.Substring(0, at) : spec) + "/releases"; }
            if (key.StartsWith("Nexus:", StringComparison.OrdinalIgnoreCase)) return "https://www.nexusmods.com/underrailexpedition/mods/" + key.Substring(6);
            return key;
        }

        static Version ParseVersion(string s)
        {
            if (s == null) return null;
            s = s.Trim().TrimStart('v', 'V'); var dash = s.IndexOfAny(new[] { '-', '+', ' ' }); if (dash > 0) s = s.Substring(0, dash);
            Version v; int n;
            if (Version.TryParse(s, out v)) return ModInfo.Norm(v);
            return int.TryParse(s, out n) ? new Version(n, 0, 0) : null;
        }

        static string Http(string url, string postJson)
        {
#pragma warning disable 618
            var req = (HttpWebRequest)WebRequest.Create(url);
#pragma warning restore 618
            req.UserAgent = "UnderRailWorks-update-check";
            req.Timeout = 15000;
            req.Accept = "application/json";
            if (postJson != null)
            {
                req.Method = "POST"; req.ContentType = "application/json";
                var bytes = Encoding.UTF8.GetBytes(postJson);
                using (var s = req.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
            }
            using (var resp = req.GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return r.ReadToEnd();
        }
    }
}
