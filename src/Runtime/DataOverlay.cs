// UnderRailWorks: mods' data folders laid over the game's. A file the game reads from <game>\data\<path> is read from
// Mods\<mod>\data\<path> instead when a loaded mod has it (the last in the load order wins, as for everything else);
// folders the game scans list mods' added files too. So a mod replaces or adds the game's own files (items, characters,
// stores, dialogs, maps, textures, sounds, fragments, localization) without touching the game folder, and switching
// the mod off brings the game's files back. Each folder is a set of per-file entries; DataOverlay.Add lays one file
// from anywhere in a mod's folder over one game path the same way. Files are found when the folders are taken in (at
// start, and when mods are switched): a file put into a data folder while the game runs counts after that.
// How: the game reads data through a few .NET calls (File.OpenRead, File.Exists, File.ReadAll*, StreamReader(path),
// Directory.Exists / GetFiles / GetDirectories). At start-up Works finds every game method that calls them (Cecil, on
// the patched exe) and rewrites those calls to the ones below (Harmony transpilers); textures and sounds go through
// FNA's ContentManager.OpenStream (a prefix). Anything outside the game's data folder (saves, config.dat) is untouched.
// Saves: what a replaced file defines (an item's stats) is the game's own data, so saves stay the stock game's
// format; a save may still need the mod for what it adds (a new item shows as "?" in the stock game, as with Works'
// other content).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace UnderRailWorks
{
    // Mods' data files laid over the game's: which file a game data path is read from, which mod serves it, and adding
    // one file from code. Each mod's data folder is a set of per-file entries (one per file in it); DataOverlay.Add puts
    // a single file in. Only what the game reads from now on follows a change: what it has already read and keeps
    // (item and character definitions, most data read at its start, textures in its cache) stays as it was until a
    // restart.
    public static class DataOverlay
    {
        // The file a game data path is read from now: a mod's, or the path itself. Any path (relative to the game
        // folder or full); paths outside the game's data folder come back unchanged.
        public static string Resolve(string path) { string mod; return Internal.DataOverlayFiles.Map(path, out mod); }
        // The id of the mod that serves it (null: the game's own file, or a path outside the data folder).
        public static string ServedBy(string path) { string mod; Internal.DataOverlayFiles.Map(path, out mod); return mod; }

        // The low-level way to lay a mod's file over one game data path (the data folder is the intent-level way: every
        // file in Mods/<mod>/data/ is added as if by this). gamePath: relative to the game's data folder, e.g.
        // "rules\\something.xml" ('/' works too), an existing game file to replace or a new one (folders the game
        // scans then list it). file: any file in the mod's folder (relative to it). The same rules as the folder: the
        // last mod in the load order wins, and within one mod a file added here wins over its data folder's. It lasts
        // while the mod runs (gone when it is reloaded or switched off). Files the game has already read and cached
        // don't change: add it in Load, before the game reads its data, for those. Throws ArgumentException for an
        // empty, rooted or ".." gamePath, or a file outside the mod's folder; a missing file is logged.
        public static void Add(WorksMod mod, string gamePath, string file)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            Internal.DataOverlayFiles.Add(mod.Id, gamePath, Internal.ModFiles.Resolve(mod, file, "data file " + gamePath));
        }

        // Every game data path a mod serves now, one entry per path (the mod that wins it), sorted by path.
        public static IList<OverlayFile> Files { get { return Internal.DataOverlayFiles.Winners(); } }
        // The loaded mods' data folders in use (mod id, full path), in load order.
        public static IList<KeyValuePair<string, string>> Folders { get { return Internal.DataOverlayFiles.Roots; } }
    }

    // One file laid over the game's data (DataOverlay.Files).
    public sealed class OverlayFile
    {
        internal OverlayFile() { }
        // The mod that serves it.
        public string Mod { get; internal set; }
        // Its game data path, relative to the game's data folder (as DataOverlay.Add takes it).
        public string GamePath { get; internal set; }
        // The mod's file the game reads instead (full path).
        public string File { get; internal set; }
        // True: from the mod's data folder; false: added with DataOverlay.Add.
        public bool FromFolder { get; internal set; }
    }
}

namespace UnderRailWorks.Internal
{
    // The calls the game's code is rewritten to. Public: the rewritten game code calls them.
    public static class DataOverlayFiles
    {
        sealed class Entry { public string Mod, Rel, File; public bool Folder; }
        static List<KeyValuePair<string, string>> roots = new List<KeyValuePair<string, string>>();     // mods' data folders, load order
        static List<Entry> folderEntries = new List<Entry>();     // every file in those folders
        static readonly List<Entry> added = new List<Entry>();     // DataOverlay.Add
        // Rebuilt on every change (and replaced whole, so a reader on another thread sees one or the other):
        static Dictionary<string, Entry> files = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);     // rel -> the winner
        static List<Entry> ordered = new List<Entry>();     // every entry, load order (later wins), folder before added
        static HashSet<string> dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);     // every folder (rel) holding an entry, and their parents
        // Each mod's data folder (mod id, full path), in load order.
        internal static IList<KeyValuePair<string, string>> Roots { get { return roots.ToList(); } }
        static string gameData;
        static readonly StringComparison Ci = StringComparison.OrdinalIgnoreCase;
        internal static int Served;
        static readonly HashSet<string> told = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static string GameData { get { return gameData ?? (gameData = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data")).TrimEnd('\\', '/')); } }
        static string Norm(string rel) { return rel.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar).Trim(Path.DirectorySeparatorChar); }

        // The mods (load order) whose data folders count: each file in them becomes an entry; reports files two mods
        // both have.
        internal static void Use(IEnumerable<ModInfo> mods)
        {
            var list = new List<KeyValuePair<string, string>>();
            var entries = new List<Entry>();
            var owner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in mods)
            {
                var root = Path.Combine(m.Folder, "data");
                if (!Directory.Exists(root)) continue;
                root = Path.GetFullPath(root).TrimEnd('\\', '/');
                list.Add(new KeyValuePair<string, string>(m.Id, root));
                int count = 0, replacing = 0;
                foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    var rel = Norm(f.Substring(root.Length));
                    count++;
                    entries.Add(new Entry { Mod = m.Id, Rel = rel, File = f, Folder = true });
                    if (File.Exists(Path.Combine(GameData, rel))) replacing++;
                    string before;
                    if (owner.TryGetValue(rel, out before))
                    {
                        Log.Write("data: " + before + " and " + m.Id + " both have data\\" + rel + ": " + m.Id + "'s is used (later in the load order)");
                        if (m.Warning == null) m.Warning = "replaces files " + before + " also replaces (data\\" + rel + "...); this mod's are used";
                    }
                    owner[rel] = m.Id;
                }
                Log.Write("data: " + m.Id + " lays " + count + " file(s) over the game's data (" + replacing + " replacing the game's, " + (count - replacing) + " new)");
            }
            lock (added) { roots = list; folderEntries = entries; Rebuild(); }
            if (entries.Count > 0) EnsureInstalled();
        }

        // DataOverlay.Add (file: already resolved inside the mod's folder).
        internal static void Add(string mod, string gamePath, string file)
        {
            if (string.IsNullOrWhiteSpace(gamePath)) throw new ArgumentException("data file: no game path");
            var rel = Norm(gamePath.Trim());
            if (rel.Length == 0 || Path.IsPathRooted(gamePath) || rel.Split(Path.DirectorySeparatorChar).Any(p => p == ".." || p == "."))
                throw new ArgumentException("data file: " + gamePath + ": a path relative to the game's data folder");
            lock (added)
            {
                added.RemoveAll(e => e.Rel.Equals(rel, Ci) && e.Mod.Equals(mod, Ci));
                added.Add(new Entry { Mod = mod, Rel = rel, File = file });
                Rebuild();
            }
            EnsureInstalled();
            Log.Write("data: " + mod + " lays " + file + " over data\\" + rel);
        }

        // A mod reloaded, switched off or failed: the files it added go (its data folder goes with Use, or ForgetFolder).
        internal static void Forget(string mod)
        {
            lock (added) { if (added.RemoveAll(e => e.Mod.Equals(mod, Ci)) > 0) Rebuild(); }
        }

        // A mod that failed after Use took its data folder (its PostLoad, a requirement that failed, a reload that
        // failed): its folder's files go too.
        internal static void ForgetFolder(string mod)
        {
            lock (added)
            {
                if (!roots.Any(r => r.Key.Equals(mod, Ci))) return;
                roots = roots.Where(r => !r.Key.Equals(mod, Ci)).ToList();
                folderEntries = folderEntries.Where(e => !e.Mod.Equals(mod, Ci)).ToList();
                Rebuild();
            }
            Log.Write("data: " + mod + "'s data folder no longer counts (it failed to load)");
        }

        // Ranks by load order (LoadIndex; a mod still loading, -1, after the others), folder entries before added ones.
        static void Rebuild()
        {
            var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Func<string, int> at = id =>
            {
                int r;
                if (rank.TryGetValue(id, out r)) return r;
                var m = ModLoader.Find(id);
                rank[id] = r = m == null || m.LoadIndex < 0 ? int.MaxValue / 2 : m.LoadIndex;
                return r;
            };
            var all = folderEntries.Concat(added).Select((e, i) => new { e, i }).OrderBy(x => at(x.e.Mod)).ThenBy(x => x.e.Folder ? 0 : 1).ThenBy(x => x.i).Select(x => x.e).ToList();
            var win = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in all)
            {
                win[e.Rel] = e;
                for (var d = Path.GetDirectoryName(e.Rel); !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) folders.Add(d);
            }
            ordered = all; files = win; dirs = folders;
        }

        internal static IList<OverlayFile> Winners()
        {
            return files.Values.OrderBy(e => e.Rel, StringComparer.OrdinalIgnoreCase).Select(e => new OverlayFile { Mod = e.Mod, GamePath = e.Rel, File = e.File, FromFolder = e.Folder }).ToList();
        }
        // Every entry in that folder (rel) with that extension, in load order, all of them (not only the winners), as
        // { mod id, rel, file }: for data that merges every mod's file (the world map).
        internal static IList<string[]> AllUnder(string relFolder, string extension)
        {
            var dir = Norm(relFolder);
            return ordered.Where(e => string.Equals(Path.GetDirectoryName(e.Rel), dir, Ci) && e.Rel.EndsWith(extension, Ci)).Select(e => new[] { e.Mod, e.Rel, e.File }).ToList();
        }

        // The relative path under the game's data folder, or null.
        static string Relative(string path)
        {
            if (string.IsNullOrEmpty(path) || files.Count == 0) return null;
            string full;
            try { full = Path.GetFullPath(path); } catch { return null; }
            var root = GameData;
            if (full.Length <= root.Length || !full.StartsWith(root, Ci) || (full[root.Length] != '\\' && full[root.Length] != '/')) return null;
            return Norm(full.Substring(root.Length + 1));
        }

        internal static string Map(string path, out string mod)
        {
            mod = null;
            var rel = Relative(path);
            if (rel == null) return path;
            Entry e;
            if (!files.TryGetValue(rel, out e) || !File.Exists(e.File)) return path;
            mod = e.Mod;
            lock (told) if (told.Add(rel)) Log.Write("data: data\\" + rel + " from " + mod);
            Served++;
            return e.File;
        }
        static string Map(string path) { string mod; return Map(path, out mod); }

        // --- the rewritten calls ------------------------------------------------------------------------------
        public static FileStream OpenRead(string path) { return File.OpenRead(Map(path)); }
        public static bool Exists(string path) { return File.Exists(Map(path)); }
        public static string ReadAllText(string path) { return File.ReadAllText(Map(path)); }
        public static string ReadAllText(string path, Encoding e) { return File.ReadAllText(Map(path), e); }
        public static byte[] ReadAllBytes(string path) { return File.ReadAllBytes(Map(path)); }
        public static string[] ReadAllLines(string path) { return File.ReadAllLines(Map(path)); }
        public static string[] ReadAllLines(string path, Encoding e) { return File.ReadAllLines(Map(path), e); }
        public static StreamReader NewStreamReader(string path) { return new StreamReader(Map(path)); }
        public static StreamReader NewStreamReader(string path, Encoding e) { return new StreamReader(Map(path), e); }

        // The game's generic file readers (eoq: Harmony can't rewrite generic methods): their callers call these.
        public static T DeserializeFromXmlFile<T>(string filePath, Type[] extraTypes) { return eoq.DeserializeFromXmlFile<T>(Map(filePath), extraTypes); }
        public static T DeserializeFromBinaryFile<T>(string filePath, System.Runtime.Serialization.SerializationBinder binder, bool tryToRetrieveDataModelVersion) { return eoq.DeserializeFromBinaryFile<T>(Map(filePath), binder, tryToRetrieveDataModelVersion); }
        public static T DeserializeFromBinaryFileCompressed<T>(string filePath, System.Runtime.Serialization.SerializationBinder binder, bool tryToRetrieveDataModelVersion) { return eoq.DeserializeFromBinaryFileCompressed<T>(Map(filePath), binder, tryToRetrieveDataModelVersion); }
        public static T DeserializeNetDataContractFromFile<T>(string filePath, System.Runtime.Serialization.SerializationBinder binder) { return eoq.DeserializeNetDataContractFromFile<T>(Map(filePath), binder); }
        // Item definitions (bk3.LoadFromBinaryFile<T>, the item loader ez2.b's).
        public static T LoadFromBinaryFile<T>(string filePath) where T : bk3 { return bk3.LoadFromBinaryFile<T>(Map(filePath)); }
        static readonly string[] GenericReaders = { "DeserializeFromXmlFile", "DeserializeFromBinaryFile", "DeserializeFromBinaryFileCompressed", "DeserializeNetDataContractFromFile", "LoadFromBinaryFile" };
        static bool IsReaderType(string name) { return name == "eoq" || name == "bk3"; }

        public static bool DirectoryExists(string path)
        {
            if (Directory.Exists(path)) return true;
            var rel = Relative(path);
            return rel != null && dirs.Contains(rel);
        }
        public static string[] GetFiles(string path) { return GetFiles(path, "*", SearchOption.TopDirectoryOnly); }
        public static string[] GetFiles(string path, string pattern) { return GetFiles(path, pattern, SearchOption.TopDirectoryOnly); }
        // The game's files plus mods' added ones, each named as if in the game's folder (reading it then finds the mod's).
        public static string[] GetFiles(string path, string pattern, SearchOption option)
        {
            var rel = Relative(path);
            if (rel == null) return Directory.GetFiles(path, pattern, option);
            var own = Directory.Exists(path) ? Directory.GetFiles(path, pattern, option) : new string[0];
            var seen = new HashSet<string>(own.Select(f => Tail(f, path)), StringComparer.OrdinalIgnoreCase);
            var added = new List<string>();
            var match = Pattern(pattern);
            foreach (var e in ordered)
            {
                var tail = Under(e.Rel, rel, option);
                if (tail == null || !match(Path.GetFileName(tail))) continue;
                if (seen.Add(tail)) added.Add(Path.Combine(path, tail));
            }
            return added.Count == 0 ? own : own.Concat(added).ToArray();
        }
        public static string[] GetDirectories(string path) { return GetDirectories(path, "*", SearchOption.TopDirectoryOnly); }
        public static string[] GetDirectories(string path, string pattern) { return GetDirectories(path, pattern, SearchOption.TopDirectoryOnly); }
        public static string[] GetDirectories(string path, string pattern, SearchOption option)
        {
            var rel = Relative(path);
            if (rel == null) return Directory.GetDirectories(path, pattern, option);
            var own = Directory.Exists(path) ? Directory.GetDirectories(path, pattern, option) : new string[0];
            var seen = new HashSet<string>(own.Select(f => Tail(f, path)), StringComparer.OrdinalIgnoreCase);
            var added = new List<string>();
            var match = Pattern(pattern);
            foreach (var d in dirs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var tail = Under(d, rel, option);
                if (tail == null || !match(Path.GetFileName(tail))) continue;
                if (seen.Add(tail)) added.Add(Path.Combine(path, tail));
            }
            return added.Count == 0 ? own : own.Concat(added).ToArray();
        }
        // item's path below folder (both rel), or null: not below it, or deeper than one level for TopDirectoryOnly.
        static string Under(string item, string folder, SearchOption option)
        {
            if (item.Length <= folder.Length + 1 || !item.StartsWith(folder, Ci) || item[folder.Length] != Path.DirectorySeparatorChar) return null;
            var tail = item.Substring(folder.Length + 1);
            return option == SearchOption.TopDirectoryOnly && tail.IndexOf(Path.DirectorySeparatorChar) >= 0 ? null : tail;
        }
        // A file name pattern as Directory.GetFiles takes it ('*' any run, '?' one character; "*.*" anything).
        static Func<string, bool> Pattern(string pattern)
        {
            if (string.IsNullOrEmpty(pattern) || pattern == "*" || pattern == "*.*") return n => true;
            var rx = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return n => rx.IsMatch(n);
        }
        static string Tail(string full, string dir) { return full.Substring(dir.TrimEnd('\\', '/').Length).TrimStart('\\', '/'); }

        // --- the rewrite ----------------------------------------------------------------------------------------
        static readonly Dictionary<string, MethodInfo> Replacements = new Dictionary<string, MethodInfo>();
        static void Add(string key, string mine, params Type[] args) { Replacements[key] = typeof(DataOverlayFiles).GetMethod(mine, args); }
        static string KeyOf(MethodBase m)
        {
            return m.DeclaringType.FullName + "::" + (m.IsConstructor ? ".ctor" : m.Name) + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.FullName).ToArray()) + ")";
        }

        // At start-up only the Harmony instance is kept: the rewrite (a Cecil read of the whole exe and a transpiler on
        // ~90 game methods) is made the first time a mod lays a file over the game's data (a mod's data folder at Use,
        // or DataOverlay.Add), so a session with no data mod pays nothing and the game's methods stay unpatched.
        // (Moving it into the launcher's cached Cecil build was weighed: it would change the patched exe for every player
        // and the launcher's hook list, for a cost that only data mods' players pay; not done.)
        static HarmonyLib.Harmony patcher;
        static bool installed;
        internal static void Install(HarmonyLib.Harmony harmony) { patcher = harmony; }
        static void EnsureInstalled()
        {
            if (installed || patcher == null) return;
            installed = true;
            try { InstallNow(patcher); WorksPatches.Added(); }
            catch (Exception ex) { WorksHealth.Fail("data overlay"); Log.Error("UnderRailWorks: data overlay failed: " + ex); }
        }
        static void InstallNow(HarmonyLib.Harmony harmony)
        {
            Add("System.IO.File::OpenRead(System.String)", "OpenRead", typeof(string));
            Add("System.IO.File::Exists(System.String)", "Exists", typeof(string));
            Add("System.IO.File::ReadAllText(System.String)", "ReadAllText", typeof(string));
            Add("System.IO.File::ReadAllText(System.String,System.Text.Encoding)", "ReadAllText", typeof(string), typeof(Encoding));
            Add("System.IO.File::ReadAllBytes(System.String)", "ReadAllBytes", typeof(string));
            Add("System.IO.File::ReadAllLines(System.String)", "ReadAllLines", typeof(string));
            Add("System.IO.File::ReadAllLines(System.String,System.Text.Encoding)", "ReadAllLines", typeof(string), typeof(Encoding));
            Add("System.IO.StreamReader::.ctor(System.String)", "NewStreamReader", typeof(string));
            Add("System.IO.StreamReader::.ctor(System.String,System.Text.Encoding)", "NewStreamReader", typeof(string), typeof(Encoding));
            Add("System.IO.Directory::Exists(System.String)", "DirectoryExists", typeof(string));
            Add("System.IO.Directory::GetFiles(System.String)", "GetFiles", typeof(string));
            Add("System.IO.Directory::GetFiles(System.String,System.String)", "GetFiles", typeof(string), typeof(string));
            Add("System.IO.Directory::GetFiles(System.String,System.String,System.IO.SearchOption)", "GetFiles", typeof(string), typeof(string), typeof(SearchOption));
            Add("System.IO.Directory::GetDirectories(System.String)", "GetDirectories", typeof(string));
            Add("System.IO.Directory::GetDirectories(System.String,System.String)", "GetDirectories", typeof(string), typeof(string));
            Add("System.IO.Directory::GetDirectories(System.String,System.String,System.IO.SearchOption)", "GetDirectories", typeof(string), typeof(string), typeof(SearchOption));

            // The game's methods that call them (found in the exe's IL; the same file the game runs from).
            var game = typeof(cnk).Assembly;
            var targets = new List<MethodBase>();
            using (var module = ModuleDefinition.ReadModule(game.Location))
            foreach (var t in module.GetTypes())
                foreach (var m in t.Methods)
                {
                    // Generic methods can't be rewritten (Harmony); the game's generic file readers are covered at their
                    // callers instead (above), and no other generic method reads data.
                    if (!m.HasBody || m.HasGenericParameters || t.HasGenericParameters) continue;
                    bool uses = false;
                    foreach (var i in m.Body.Instructions)
                    {
                        var r = i.Operand as MethodReference;
                        if (r == null || (i.OpCode.Code != Code.Call && i.OpCode.Code != Code.Newobj)) continue;
                        if (r is GenericInstanceMethod && IsReaderType(r.DeclaringType.Name) && GenericReaders.Contains(r.Name)) { uses = true; break; }
                        var key = r.DeclaringType.FullName + "::" + r.Name + "(" + string.Join(",", r.Parameters.Select(p => p.ParameterType.FullName).ToArray()) + ")";
                        if (Replacements.ContainsKey(key)) { uses = true; break; }
                    }
                    if (!uses) continue;
                    try { targets.Add(game.ManifestModule.ResolveMethod(m.MetadataToken.ToInt32())); }
                    catch (Exception ex) { Log.Warn("data: " + t.FullName + "." + m.Name + " not found at run time: " + ex.Message); }
                }
            var transpiler = new HarmonyLib.HarmonyMethod(typeof(DataOverlayFiles).GetMethod("Rewrite", BindingFlags.Static | BindingFlags.NonPublic));
            int ok = 0;
            foreach (var t in targets)
            {
                try { harmony.Patch(t, transpiler: transpiler); ok++; }
                catch (Exception ex) { Log.Warn("data: " + t.DeclaringType.FullName + "." + t.Name + " couldn't be rewritten: " + ex.Message); }
            }
            Log.Write("data: " + ok + " of " + targets.Count + " game methods that read files rewritten");

            // Textures, sounds, fonts (.xnb): FNA's ContentManager opens <root>\<asset>.xnb.
            var open = typeof(Microsoft.Xna.Framework.Content.ContentManager).GetMethod("OpenStream", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(string) }, null);
            if (open != null) harmony.Patch(open, prefix: new HarmonyLib.HarmonyMethod(typeof(DataOverlayFiles).GetMethod("OpenContent", BindingFlags.Static | BindingFlags.NonPublic)));
            else Log.Write("data: ContentManager.OpenStream not found: textures and sounds aren't overlaid");
        }

        static IEnumerable<HarmonyLib.CodeInstruction> Rewrite(IEnumerable<HarmonyLib.CodeInstruction> code)
        {
            foreach (var i in code)
            {
                var m = i.operand as MethodBase;
                MethodInfo mine;
                var g = m as MethodInfo;
                if (g != null && g.IsGenericMethod && !g.IsGenericMethodDefinition && (g.DeclaringType == typeof(eoq) || g.DeclaringType == typeof(bk3)) && GenericReaders.Contains(g.Name) && i.opcode == System.Reflection.Emit.OpCodes.Call)
                {
                    var wrapper = typeof(DataOverlayFiles).GetMethod(g.Name);
                    if (wrapper != null) { i.operand = wrapper.MakeGenericMethod(g.GetGenericArguments()); yield return i; continue; }
                }
                if (m != null && (i.opcode == System.Reflection.Emit.OpCodes.Call || i.opcode == System.Reflection.Emit.OpCodes.Newobj) && Replacements.TryGetValue(KeyOf(m), out mine))
                {
                    i.opcode = System.Reflection.Emit.OpCodes.Call;
                    i.operand = mine;
                }
                yield return i;
            }
        }

        static bool OpenContent(Microsoft.Xna.Framework.Content.ContentManager __instance, string assetName, ref Stream __result)
        {
            if (files.Count == 0) return true;
            var path = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, __instance.RootDirectory ?? ""), assetName + ".xnb");
            string mod; var mapped = Map(path, out mod);
            if (mod == null) return true;
            __result = File.OpenRead(mapped);
            return false;
        }
    }
}
