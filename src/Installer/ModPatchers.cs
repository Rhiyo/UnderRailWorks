// Mods' preloader patchers (as BepInEx calls them): code that rewrites the game with Mono.Cecil before it loads.
// A mod names one in its mod.json, "patcher": "Namespace.Type", a public class in a DLL in the mod's patchers\ folder
// (never loaded as the mod's own code) with
//     public static void Patch(Mono.Cecil.ModuleDefinition game)   (or Patch(Mono.Cecil.AssemblyDefinition game))
// The launcher runs them while it builds the patched game (EnsureCache, on .NET 10 before the game starts), after
// Works' own patches, for the mods switched on (mods.ini, startsOff, a mod manager's *.old), in load order
// (requires, optional, sortAfter / sortBefore and the player's @order among them). mods.ini decides, and mod.json's
// "id" and "works": a mod Works refuses for those (no id or a malformed one, no "works", or one newer than this Works:
// ModLoader.Read) never has its patcher run, since a patcher written for a later Works may rewrite the game in ways this
// one doesn't expect. The rest of mod.json isn't checked first (a requirement missing or switched off, incompatible,
// game or expansions that don't match): such a mod's patcher still runs, though Works then doesn't load the mod. The build's tools
// (src/Build/EnsureCache.cs) run none: the cache they make is rebuilt at the first start when a mod has a patcher.
// Each patcher DLL's MD5, its mod and type are part of the cache's stamp: changing, adding or switching one rebuilds
// the patched game at the next start (nothing changes while the game runs).
// A patcher that throws: the game is patched again from the original without it (its changes discarded), it's named
// in UnderRailLauncher.log and in UnderRailWorks.cache\patchers.txt, which Works reads to keep that mod from loading
// (the Mods screen says why). A patcher may so run more than once per build, each time on a fresh copy of the game.
// A patcher that adds or removes fields or methods of the game's own types (or reorders them) moves the game's stock
// metadata tokens (Tokens.cs): it still runs, with a warning in both logs (mods that recognise the game by tokens, as
// VaultVox does, then won't). Add new members in new types instead.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using UnderRailWorks.Internal;

static partial class Patcher
{
    // A switched-on mod with a patcher: its id, the type named in mod.json, its patchers\ DLLs.
    sealed class ModPatcher
    {
        public string Id, Type, Folder;
        public List<string> Dlls = new List<string>();
        public List<string> Requires = new List<string>(), After = new List<string>(), Before = new List<string>();
        public string Failed, Warning;     // set by the build (Failed: why it was left out)
    }

    const string PatchersFolder = "patchers", PatchersReport = "patchers.txt";

    // The mods with a patcher that will run (switched on in mods.ini, by startsOff, mod.json present), in load order;
    // requires / incompatible / works / game / expansions aren't checked here. Nothing (and no error) without a Mods
    // folder.
    static List<ModPatcher> FindModPatchers(string mods, string works)
    {
        var found = new List<ModPatcher>();
        if (string.IsNullOrEmpty(mods) || !Directory.Exists(mods)) return found;
        var off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var playerOrder = new List<string>();
        string ini = Path.Combine(mods, "mods.ini");
        if (File.Exists(ini))
            foreach (string raw in File.ReadAllLines(ini))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.Length == 0 || line[0] == ';' || eq < 0) continue;
                string key = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                if (key.Equals("@order", StringComparison.OrdinalIgnoreCase)) { playerOrder = v.Split(new[] { ',' }).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); continue; }
                listed.Add(key);
                if (v == "0" || v.Equals("off", StringComparison.OrdinalIgnoreCase)) off.Add(key);
            }
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in Directory.GetDirectories(mods).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            string manifest = Path.Combine(folder, "mod.json");
            if (!File.Exists(manifest)) continue;     // none, or switched off in a mod manager (mod.json.old)
            Dictionary<string, object> o;
            try { o = Json.Parse(File.ReadAllText(manifest)) as Dictionary<string, object>; } catch { continue; }
            if (o == null) continue;
            Func<string, object> get = k => o.Where(kv => kv.Key.Equals(k, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Value).FirstOrDefault();
            // Typed as ModLoader.Read reads them (a value of another type makes the mod an error there): text is text,
            // never a number turned into text with this PC's culture.
            Func<string, string> text = k => get(k) as string;
            Func<string, List<string>> list = k => get(k) is List<object> l ? l.OfType<string>().ToList() : new List<string>();
            Func<string, string> depId = d => { int cut = d.IndexOfAny(new[] { '>', '@' }); return (cut < 0 ? d : d.Substring(0, cut)).Trim(); };
            string id = text("id") != null ? text("id").Trim() : null;
            if (string.IsNullOrEmpty(id)) continue;     // no id: Works refuses the mod (ModLoader.Read)
            if (!seen.Add(id)) continue;     // a second folder with the same id never loads
            if (ModIds.Refused(id) != null) continue;     // malformed, or an id Works keeps for itself: the mod never loads
            bool startsOff = get("startsOff") is bool && (bool)get("startsOff");
            if (off.Contains(id) || (startsOff && !listed.Contains(id))) continue;
            string type = text("patcher") == null ? null : text("patcher").Trim();
            if (string.IsNullOrEmpty(type)) continue;
            // Its "works" (required) against this Works, as ModLoader.WorksTooOld: a patcher for a later Works doesn't run.
            string why = WorksRefuses(text("works") == null ? null : text("works").Trim(), works);
            if (why != null) { if (LastBuildNotes != null) LastBuildNotes.Add("patcher " + id + " (" + type + "): not run: the mod " + why); continue; }
            var p = new ModPatcher { Id = id, Type = type, Folder = folder };
            string dir = Path.Combine(folder, PatchersFolder);
            if (Directory.Exists(dir)) p.Dlls = Directory.GetFiles(dir, "*.dll").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
            p.Requires = list("requires").Select(depId).ToList();
            p.After = list("optional").Select(depId).Concat(list("sortAfter")).ToList();
            p.Before = list("sortBefore");
            found.Add(p);
        }
        // Load order among them, as ModLoader.Order: what must come first, then the player's order, then the id.
        Func<ModPatcher, int> rank = m => { int i = playerOrder.FindIndex(x => x.Equals(m.Id, StringComparison.OrdinalIgnoreCase)); return i < 0 ? int.MaxValue : i; };
        Func<ModPatcher, ModPatcher, bool> first = (a, b) => b.Requires.Concat(b.After).Contains(a.Id, StringComparer.OrdinalIgnoreCase) || a.Before.Contains(b.Id, StringComparer.OrdinalIgnoreCase);
        var order = new List<ModPatcher>();
        var left = found.OrderBy(rank).ThenBy(m => m.Id, StringComparer.OrdinalIgnoreCase).ToList();
        while (left.Count > 0)
        {
            var ready = left.FirstOrDefault(m => !left.Any(x => x != m && first(x, m))) ?? left[0];     // a loop: as listed
            order.Add(ready);
            left.Remove(ready);
        }
        return order;
    }

    // Why Works refuses a mod with this "works" (missing, not a version, or newer than this Works: WorksVersion.TooOld),
    // or null. This Works' version is read from UnderRailWorks.dll in works (its FixVersion.Value), once per build.
    static string worksVersionRead;
    static string WorksRefuses(string need, string works)
    {
        if (string.IsNullOrEmpty(need)) return "has no \"works\" in its mod.json";
        var parsed = WorksVersion.Parse(need);
        if (parsed == null) return "has \"works\": \"" + need + "\", which isn't a version";
        if (worksVersionRead == null)
            try { using (var m = ModuleDefinition.ReadModule(Path.Combine(works, Runtime))) worksVersionRead = Version(m); }
            catch (Exception ex) { return "can't be checked against this Works (" + ex.Message + ")"; }
        return WorksVersion.TooOld(parsed, WorksVersion.Parse(worksVersionRead));
    }

    // The patchers' part of the cache's stamp: each one's mod, type and DLLs' MD5s, in order. Empty without any, so a
    // game with no patcher mods keeps the stamp a build without the Mods folder wrote.
    static string PatchersStamp(List<ModPatcher> patchers)
    {
        if (patchers.Count == 0) return "";
        Func<string, string> md5 = p => { using (var h = System.Security.Cryptography.MD5.Create()) using (var f = File.OpenRead(p)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", ""); };
        return " patchers:" + string.Join(",", patchers.Select(p => p.Id + "=" + p.Type + "=" + string.Join("+", p.Dlls.Select(md5).ToArray())).ToArray());
    }

    // Loaded once per process (from memory: the files stay free for the next build), by DLL path.
    static readonly Dictionary<string, System.Reflection.Assembly> patcherAssemblies = new Dictionary<string, System.Reflection.Assembly>(StringComparer.OrdinalIgnoreCase);
    static bool resolving;

    // The patcher's Patch method, or an exception saying why there is none.
    static System.Reflection.MethodInfo PatchMethod(ModPatcher p)
    {
        if (!resolving)
        {
            resolving = true;
            // A patcher's own libraries: next to it in patchers\ (by simple name).
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string name = new System.Reflection.AssemblyName(e.Name).Name;
                lock (patcherAssemblies) return patcherAssemblies.Values.FirstOrDefault(a => a.GetName().Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            };
        }
        if (p.Dlls.Count == 0) throw new Exception("mod.json names a patcher, but there is no DLL in its " + PatchersFolder + " folder");
        foreach (string dll in p.Dlls)
            lock (patcherAssemblies)
                if (!patcherAssemblies.ContainsKey(dll)) patcherAssemblies[dll] = System.Reflection.Assembly.Load(File.ReadAllBytes(dll));
        System.Type type = null;
        foreach (string dll in p.Dlls) { type = patcherAssemblies[dll].GetType(p.Type, false); if (type != null) break; }
        if (type == null) throw new Exception("no class " + p.Type + " in " + string.Join(", ", p.Dlls.Select(Path.GetFileName).ToArray()));
        var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
        var method = type.GetMethod("Patch", flags, null, new[] { typeof(ModuleDefinition) }, null) ?? type.GetMethod("Patch", flags, null, new[] { typeof(AssemblyDefinition) }, null);
        if (method == null) throw new Exception(p.Type + " has no public static Patch(Mono.Cecil.ModuleDefinition) (is it built against UnderRailWorks' Mono.Cecil.dll, 0.11?)");
        return method;
    }

    // What decides the stock tokens: each stock type (in stock order), whether it's still in the game, its fields and
    // methods. A patcher that changes this moved stock tokens.
    static List<object> StockShape(Dictionary<IMetadataTokenProvider, uint> stock)
    {
        var shape = new List<object>();
        foreach (var t in stock.Keys.OfType<TypeDefinition>().OrderBy(t => stock[t]))
        {
            shape.Add(t); shape.Add(t.Module);
            shape.AddRange(t.Fields); shape.Add(null);
            shape.AddRange(t.Methods); shape.Add(null);
        }
        return shape;
    }

    // Runs the patchers not marked failed, in order. One that throws is marked failed and false is returned: the caller
    // starts again from the original game without it.
    static bool RunModPatchers(AssemblyDefinition asm, List<ModPatcher> patchers, Dictionary<IMetadataTokenProvider, uint> stock)
    {
        foreach (var p in patchers.Where(p => p.Failed == null))
        {
            var before = StockShape(stock);
            try
            {
                var method = PatchMethod(p);
                method.Invoke(null, new object[] { method.GetParameters()[0].ParameterType == typeof(AssemblyDefinition) ? (object)asm : asm.MainModule });
            }
            catch (Exception ex)
            {
                var inner = ex is System.Reflection.TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                p.Failed = inner.GetType().Name + ": " + inner.Message;
                return false;
            }
            if (!before.SequenceEqual(StockShape(stock)))
                p.Warning = "it added, removed or reordered fields or methods of the game's own types: the game's stock metadata tokens moved (mods that recognise the game by them won't); add new members in new types instead";
        }
        return true;
    }

    // UnderRailWorks.cache\patchers.txt: one line per patcher mod, "<id>\tok|failed|warning\t<why>", then "tokens\t..."
    // when the stock tokens weren't all kept. Works reads it (ModLoader) for the Mods screen and its log.
    static void WritePatchersReport(string outDir, List<ModPatcher> patchers)
    {
        var lines = patchers.Select(p => p.Id + "\t" + (p.Failed != null ? "failed\t" + p.Failed : p.Warning != null ? "warning\t" + p.Warning : "ok\t" + p.Type)).ToList();
        if (TokenReport != null) lines.Add("tokens\t" + TokenReport);
        string path = Path.Combine(outDir, PatchersReport);
        if (lines.Count == 0) { if (File.Exists(path)) File.Delete(path); return; }
        File.WriteAllText(path, string.Join("\n", lines.Select(l => l.Replace("\r", " ").Replace("\n", " ")).ToArray()) + "\n");
    }

    // For the launcher's log: what the last build did with the patchers (and the stock tokens).
    internal static List<string> LastBuildNotes = new List<string>();
}
