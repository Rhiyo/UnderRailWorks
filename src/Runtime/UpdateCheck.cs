// UnderRailWorks: update checks, as SMAPI's. Each mod says where it's published in mod.json:
//   "updateKeys": ["GitHub:owner/repo"]            releases tagged vX.Y.Z
//                 ["GitHub:owner/repo@MyMod"]      releases tagged MyMod-vX.Y.Z (several mods in one repo, release-mod.sh)
//                 ["Nexus:123"]                    the mod's page on Nexus (UnderRail's section)
// Works checks itself too (its GitHub releases): a release is offered newer releases only, a dev build (a GitHub
// pre-release, 0.0.2-dev.14) the next release and newer dev builds (WorksVersion.Newest). Once a start, in the background, at most every 12 hours (an hour after a
// check that failed; the answers are kept in Mods\updates.json, readable); one request per GitHub repository however
// many mods name it, more pages past 100 releases; keys are checked before they go into a URL (UpdateKeys.cs); a newer version shows on the Mods screen and in the log. Nothing about the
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
        // Works' own key: a dev build asks for the dev builds (pre-releases) too, kept apart in updates.json.
        static string WorksKey { get { return FixVersion.Dev ? WorksRepo + "+dev" : WorksRepo; } }
        static string CachePath { get { return Path.Combine(ModLoader.ModsFolder, "updates.json"); } }

        internal static void Start()
        {
            if (!FixSettings.UpdateChecks) { Log.Write("updates: not checked (UpdateChecks=0)"); return; }
            if (ModLoader.Managed) { Log.Write("updates: left to the mod manager (--mods-path)"); return; }
            var wanted = new List<KeyValuePair<string, ModInfo>>();     // key -> mod (null: Works)
            wanted.Add(new KeyValuePair<string, ModInfo>(WorksKey, null));
            foreach (var m in ModLoader.Mods) foreach (var k in m.UpdateKeys) wanted.Add(new KeyValuePair<string, ModInfo>(k, m));
            var t = new Thread(() => Run(wanted)) { IsBackground = true, Name = "UnderRailWorks update check" };
            t.Start();
        }

        // Fresh answers are kept 12 hours; after a check where something failed (no network, GitHub's rate limit), the
        // next start tries again after 1 hour. Answers that failed keep the last ones known.
        static void Run(List<KeyValuePair<string, ModInfo>> wanted)
        {
            try
            {
                var cache = ReadCache();
                bool failedBefore = cache.ContainsKey("failed") && cache["failed"] is bool && (bool)cache["failed"];
                // When it was checked: the invariant calendar (a Thai or Saudi PC's own would misread it), and a
                // value that doesn't read (a damaged or hand-edited file) means "not fresh": checked now and rewritten.
                DateTime when;
                bool fresh = cache.ContainsKey("checked") && cache["checked"] is string
                    && DateTime.TryParse((string)cache["checked"], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out when)
                    && (DateTime.UtcNow - when.ToUniversalTime()).TotalHours < (failedBefore ? 1 : 12);
                var latest = cache.ContainsKey("latest") && cache["latest"] is Dictionary<string, object> ? ((Dictionary<string, object>)cache["latest"]).Where(kv => kv.Value is string).ToDictionary(kv => kv.Key, kv => (string)kv.Value) : new Dictionary<string, string>();
                var keys = new Dictionary<string, UpdateKey>();
                foreach (var text in wanted.Select(w => w.Key).Distinct())
                {
                    string why; var k = UpdateKey.Parse(text, out why);
                    if (k == null) { var who = wanted.First(w => w.Key == text).Value; Log.Warn("updates: " + (who == null ? "UnderRailWorks" : who.Id) + ": updateKeys \"" + text + "\": " + why + " (not checked)"); continue; }
                    keys[text] = k;
                }
                if (!fresh)
                {
                    bool failed = false;
                    // One fetch per GitHub repository, whatever number of keys name it (several mods in one repo).
                    foreach (var repo in keys.Values.Where(k => k.GitHub).GroupBy(k => k.Repo, StringComparer.OrdinalIgnoreCase))
                    {
                        List<object> releases;
                        try { releases = Releases(repo.Key, repo.ToList()); }
                        catch (Exception ex) { failed = true; Log.Warn("updates: GitHub:" + repo.Key + ": " + ex.Message); continue; }
                        foreach (var k in repo)
                        {
                            var versions = k.Versions(releases);
                            string v;
                            if (k.Text == WorksRepo || k.Text == WorksRepo + "+dev") { var newest = WorksVersion.Newest(versions, k.Dev ? FixVersion.Parsed : WorksVersion.Parse("0.0.0")); v = newest == null ? null : newest.Short(); }
                            else v = UpdateKey.Highest(versions);
                            if (v != null) latest[k.Text] = v;
                        }
                    }
                    foreach (var k in keys.Values.Where(k => k.Nexus))
                    {
                        try { var v = AskNexus(k); if (v != null) latest[k.Text] = v; }
                        catch (Exception ex) { failed = true; Log.Warn("updates: " + k.Text + ": " + ex.Message); }
                    }
                    var save = new Dictionary<string, object> { { "checked", DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture) }, { "failed", failed }, { "latest", latest.ToDictionary(kv => kv.Key, kv => (object)kv.Value) } };
                    try { var tmp = CachePath + ".tmp"; File.WriteAllText(tmp, Json.Write(save)); UnderRailWorks.Internal.FileRetry.Replace(tmp, CachePath); } catch { }
                    if (failed) Log.Write("updates: some checks failed: tried again at a start after an hour");
                }
                foreach (var w in wanted)
                {
                    UpdateKey key; string v;
                    if (!keys.TryGetValue(w.Key, out key) || !latest.TryGetValue(w.Key, out v)) continue;
                    string id, mine;
                    if (w.Value == null)
                    {
                        if (WorksVersion.Newest(new[] { v }, FixVersion.Parsed) == null) continue;
                        id = "UnderRailWorks"; mine = FixVersion.Value;
                    }
                    else
                    {
                        var have = w.Value.Version; var theirs = UpdateKey.Number(v);
                        if (have == null || theirs == null || ModIds.Compare(theirs, ModIds.PreOf(v), have, w.Value.VersionPre) <= 0) continue;
                        id = w.Value.Id; mine = w.Value.VersionText;
                    }
                    lock (Updates.found) Updates.found[id] = new KeyValuePair<string, string>(v, key.Page);
                    Log.Write("updates: " + id + " " + v + " is out (this is " + mine + "): " + key.Page);
                }
                if (!fresh) Log.Write("updates: checked " + keys.Count + " place(s), " + Updates.found.Count + " update(s)");
            }
            catch (Exception ex) { Log.Warn("updates: " + ex.Message); }
        }

        static Dictionary<string, object> ReadCache()
        {
            try { if (File.Exists(CachePath)) return Json.Parse(File.ReadAllText(CachePath)) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
            catch { }
            return new Dictionary<string, object>();
        }

        // A repo's releases, newest first: pages of 100 until every key's tags are found or the list ends (at most 10
        // pages: a repo holding many mods' releases pushes one mod's past the first 100).
        static List<object> Releases(string repo, List<UpdateKey> keys)
        {
            var all = new List<object>();
            for (int page = 1; page <= 10; page++)
            {
                var json = Json.Parse(Http("https://api.github.com/repos/" + repo + "/releases?per_page=100&page=" + page, null)) as List<object>;
                if (json == null) break;
                all.AddRange(json);
                if (json.Count < 100 || keys.All(k => k.Versions(all).Count > 0)) break;
            }
            return all;
        }

        static string AskNexus(UpdateKey k)
        {
            var body = "{\"query\":\"{ mod(modId: " + k.NexusId + ", gameId: 2933) { version } }\"}";     // 2933: UnderRail's Nexus section (underrailexpedition)
            var json = Json.Parse(Http("https://api.nexusmods.com/v2/graphql", body)) as Dictionary<string, object>;
            var data = json != null && json.ContainsKey("data") ? json["data"] as Dictionary<string, object> : null;
            var mod = data != null && data.ContainsKey("mod") ? data["mod"] as Dictionary<string, object> : null;
            if (mod == null && json != null && json.ContainsKey("errors")) Log.Write("updates: " + k.Text + ": Nexus answered " + Json.Write(json["errors"], false));
            return mod != null && mod.ContainsKey("version") ? (mod["version"] as string) : null;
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
