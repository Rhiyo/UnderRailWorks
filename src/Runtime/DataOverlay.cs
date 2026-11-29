// UnderRailWorks: mods' data folders laid over the game's. A file the game reads from <game>\data\<path> is read from
// Mods\<mod>\data\<path> instead when a loaded mod has it (the last in the load order wins, as for everything else);
// folders the game scans list mods' added files too. So a mod replaces or adds the game's own files (items, characters,
// stores, dialogs, maps, textures, sounds, fragments, localization) without touching the game folder, and switching
// the mod off brings the game's files back.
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
    // Mods' data folders laid over the game's: which file a game data path is read from, and which mod serves it.
    public static class DataOverlay
    {
        // The file a game data path is read from now: a mod's, or the path itself. Any path (relative to the game
        // folder or full); paths outside the game's data folder come back unchanged.
        public static string Resolve(string path) { string mod; return Internal.DataOverlayFiles.Map(path, out mod); }
        // The id of the mod that serves it (null: the game's own file, or a path outside the data folder).
        public static string ServedBy(string path) { string mod; Internal.DataOverlayFiles.Map(path, out mod); return mod; }
    }
}

namespace UnderRailWorks.Internal
{
    // The calls the game's code is rewritten to. Public: the rewritten game code calls them.
    public static class DataOverlayFiles
    {
        sealed class Layer { public string Mod, Root; }
        static List<Layer> layers = new List<Layer>();     // load order: the last wins
        // Each mod's data folder (mod id, full path), in load order.
        internal static IList<KeyValuePair<string, string>> Roots { get { return layers.Select(l => new KeyValuePair<string, string>(l.Mod, l.Root)).ToList(); } }
        static string gameData;
        static readonly StringComparison Ci = StringComparison.OrdinalIgnoreCase;
        internal static int Served;
        static readonly HashSet<string> told = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static string GameData { get { return gameData ?? (gameData = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data")).TrimEnd('\\', '/')); } }

        // The mods (load order) whose data folders count; reports files two mods both have.
        internal static void Use(IEnumerable<ModInfo> mods)
        {
            var list = new List<Layer>();
            var owner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in mods)
            {
                var root = Path.Combine(m.Folder, "data");
                if (!Directory.Exists(root)) continue;
                list.Add(new Layer { Mod = m.Id, Root = Path.GetFullPath(root).TrimEnd('\\', '/') });
                int files = 0, replacing = 0;
                foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    var rel = f.Substring(root.Length).TrimStart('\\', '/');
                    files++;
                    if (File.Exists(Path.Combine(GameData, rel))) replacing++;
                    string before;
                    if (owner.TryGetValue(rel, out before))
                    {
                        Log.Write("data: " + before + " and " + m.Id + " both have data\\" + rel + ": " + m.Id + "'s is used (later in the load order)");
                        if (m.Warning == null) m.Warning = "replaces files " + before + " also replaces (data\\" + rel + "...); this mod's are used";
                    }
                    owner[rel] = m.Id;
                }
                Log.Write("data: " + m.Id + " lays " + files + " file(s) over the game's data (" + replacing + " replacing the game's, " + (files - replacing) + " new)");
            }
            layers = list;
        }

        // The relative path under the game's data folder, or null.
        static string Relative(string path)
        {
            if (string.IsNullOrEmpty(path) || layers.Count == 0) return null;
            string full;
            try { full = Path.GetFullPath(path); } catch { return null; }
            var root = GameData;
            if (full.Length <= root.Length || !full.StartsWith(root, Ci) || (full[root.Length] != '\\' && full[root.Length] != '/')) return null;
            return full.Substring(root.Length + 1);
        }

        internal static string Map(string path, out string mod)
        {
            mod = null;
            var rel = Relative(path);
            if (rel == null) return path;
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                var candidate = Path.Combine(layers[i].Root, rel);
                if (File.Exists(candidate))
                {
                    mod = layers[i].Mod;
                    lock (told) if (told.Add(rel)) Log.Write("data: data\\" + rel + " from " + mod);
                    Served++;
                    return candidate;
                }
            }
            return path;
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
            return rel != null && layers.Any(l => Directory.Exists(Path.Combine(l.Root, rel)));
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
            foreach (var l in layers)
            {
                var dir = Path.Combine(l.Root, rel);
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, pattern, option))
                {
                    var tail = Tail(f, dir);
                    if (seen.Add(tail)) added.Add(Path.Combine(path, tail));
                }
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
            foreach (var l in layers)
            {
                var dir = Path.Combine(l.Root, rel);
                if (!Directory.Exists(dir)) continue;
                foreach (var d in Directory.GetDirectories(dir, pattern, option)) { var tail = Tail(d, dir); if (seen.Add(tail)) added.Add(Path.Combine(path, tail)); }
            }
            return added.Count == 0 ? own : own.Concat(added).ToArray();
        }
        static string Tail(string full, string dir) { return full.Substring(dir.TrimEnd('\\', '/').Length).TrimStart('\\', '/'); }

        // --- the rewrite ----------------------------------------------------------------------------------------
        static readonly Dictionary<string, MethodInfo> Replacements = new Dictionary<string, MethodInfo>();
        static void Add(string key, string mine, params Type[] args) { Replacements[key] = typeof(DataOverlayFiles).GetMethod(mine, args); }
        static string KeyOf(MethodBase m)
        {
            return m.DeclaringType.FullName + "::" + (m.IsConstructor ? ".ctor" : m.Name) + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.FullName).ToArray()) + ")";
        }

        internal static void Install(HarmonyLib.Harmony harmony)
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
            var module = ModuleDefinition.ReadModule(game.Location);
            var targets = new List<MethodBase>();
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
                    catch (Exception ex) { Log.Write("data: " + t.FullName + "." + m.Name + " not found at run time: " + ex.Message); }
                }
            var transpiler = new HarmonyLib.HarmonyMethod(typeof(DataOverlayFiles).GetMethod("Rewrite", BindingFlags.Static | BindingFlags.NonPublic));
            int ok = 0;
            foreach (var t in targets)
            {
                try { harmony.Patch(t, transpiler: transpiler); ok++; }
                catch (Exception ex) { Log.Write("data: " + t.DeclaringType.FullName + "." + t.Name + " couldn't be rewritten: " + ex.Message); }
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
            if (layers.Count == 0) return true;
            var path = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, __instance.RootDirectory ?? ""), assetName + ".xnb");
            string mod; var mapped = Map(path, out mod);
            if (mod == null) return true;
            __result = File.OpenRead(mapped);
            return false;
        }
    }
}
