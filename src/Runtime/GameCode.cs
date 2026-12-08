// UnderRailWorks: the game's code under stable names. The game's types and members have scrambled names (cnk, dka.a)
// that change with every game build; a mod that patches them directly breaks on each update. Works ships a name map
// (UnderRailWorks-names.tsv, made by tools/names: Remap --map) that gives every type, field and method of the game a
// name that stays the same across builds: the real name where the game shows it (ZoneTransitionTrigger,
// TimelapseVertigo.Common.Settings.DisplayResolution), else an id (T01234; members F1.., M1..). When the game updates,
// the map is carried forward to the new build and the same names find the moved code.
//   var t = GameCode.Type("ZoneTransitionTrigger");
//   harmony.Patch(GameCode.Method("T01234", "M3"), postfix: new HarmonyMethod(typeof(MyMod), "After"));
//   Log.Info(GameCode.NameOf(someType));     // a type's stable name, to find what to ask for
// Prefer Works' API where it has what you need: it keeps working across updates by itself. GameCode is for the rest,
// instead of scrambled names. A lookup that finds nothing returns null and is logged once with its name.
// The map is made for one game build: on another build (until Works ships its map) everything returns null.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // The game's code under stable names (from Works' name map), for mods that need its types and members directly.
    public static class GameCode
    {
        // The map is there and made for the game running.
        public static bool Available { get { Load(); return types != null; } }
        // The game version the map was made for (null: no map). Read even when it isn't the running game's (then
        // Available is false and every lookup returns null).
        public static string MapVersion { get { Load(); return mapVersion; } }

        // A game type by its stable name ("ZoneTransitionTrigger", "T01234"; any of its names, when the map has a
        // better one added as an alias); null (logged once) when the name isn't in
        // the map, the type isn't in the running game, or there's no map for this game.
        public static Type Type(string name)
        {
            Load();
            if (types == null || name == null) return Missing(name, null);
            string scrambled; if (!types.TryGetValue(name, out scrambled)) return Missing(name, null);
            var t = Game.GetType(scrambled, false);
            return t ?? Missing(name, null);
        }

        // A field of a game type by stable names (type, then its field's: "F1"...); null (logged once) as for Type, or
        // when the map has no such field.
        public static FieldInfo Field(string type, string field)
        {
            var t = Type(type);
            Entry e; if (t == null || !members.TryGetValue(FirstName(type) + "\n" + field, out e) || e.Kind != 'f') { if (t != null) Missing(type + "." + field, null); return null; }
            var all = t.GetFields(Every).Where(f => f.Name == e.Scrambled).ToList();
            var f1 = all.FirstOrDefault(f => Key(f.FieldType) == e.Extra) ?? (all.Count == 1 ? all[0] : null);     // Works' patching may retype a field
            if (f1 == null) Missing(type + "." + field, null);
            return f1;
        }

        // A method or constructor (MethodInfo or ConstructorInfo) of a game type by stable names (type, then its
        // method's: "M3"...); null (logged once) as for Type, or when the map has no such method.
        public static MethodBase Method(string type, string method)
        {
            var t = Type(type);
            Entry e; if (t == null || !members.TryGetValue(FirstName(type) + "\n" + method, out e) || e.Kind != 'm') { if (t != null) Missing(type + "." + method, null); return null; }
            var all = t.GetMethods(Every).Cast<MethodBase>().Concat(t.GetConstructors(Every)).Where(m => m.Name == e.Scrambled).ToList();
            var m1 = all.FirstOrDefault(m => Sig(m) == e.Extra) ?? (all.Count == 1 ? all[0] : null);
            if (m1 == null) Missing(type + "." + method, null);
            return m1;
        }

        // The stable name of a game type ("ZoneTransitionTrigger", "T01234"; with several names in the map, the first,
        // as published); null if it isn't the game's, isn't in the map, or there's no map. NameOf(MemberInfo) names members.
        public static string NameOf(Type t)
        {
            Load();
            string n; return t == null || byScrambled == null || t.Assembly != Game || !byScrambled.TryGetValue(t.FullName, out n) ? null : n;
        }
        // The stable name of a game member as "<type>.<member>" (e.g. "T01234.M3"; a Type gives its type name; the
        // first of several names); null if it isn't the game's, isn't in the map, or there's no map.
        public static string NameOf(MemberInfo m)
        {
            if (m == null) return null;
            if (m is Type) return NameOf((Type)m);
            var tn = NameOf(m.DeclaringType);
            if (tn == null) return null;
            var key = m is FieldInfo ? "f\n" + m.Name + "\n" + Key(((FieldInfo)m).FieldType) : m is MethodBase ? "m\n" + m.Name + "\n" + Sig((MethodBase)m) : null;
            string n; return key != null && memberNames.TryGetValue(tn + "\n" + key, out n) ? tn + "." + n : null;
        }

        // Whether the map has this name (member null: a type): null when there's no map for this game.
        internal static bool? Has(string type, string member)
        {
            Load();
            if (types == null) return null;
            if (type == null || !types.ContainsKey(type)) return false;
            return member == null || members.ContainsKey(FirstName(type) + "\n" + member);
        }

        // Every name in the map resolved in the running game: (types, members, failures with the first few names).
        internal static string CheckAll()
        {
            Load();
            if (types == null) return "no map for this game";
            int tOk = 0, mOk = 0; var bad = new List<string>();
            foreach (var n in types.Keys) { if (Game.GetType(types[n], false) != null) tOk++; else bad.Add(n); }
            lock (told)
            {
                foreach (var kv in members)
                {
                    var p = kv.Key.Split('\n');
                    object r = kv.Value.Kind == 'f' ? (object)Field(p[0], p[1]) : Method(p[0], p[1]);
                    if (r != null) mOk++; else bad.Add(p[0] + "." + p[1] + " (" + kv.Value.Scrambled + " " + kv.Value.Extra + ")");
                }
            }
            if (bad.Count > 0) Log.Write("gamecode: not found: " + string.Join("; ", bad.Take(40).ToArray()));
            return "types " + tOk + "/" + types.Count + ", members " + mOk + "/" + members.Count + ", not found " + bad.Count;
        }

        // --- the map ------------------------------------------------------------------------------------------
        sealed class Entry { public char Kind; public string Scrambled, Extra; }
        static Dictionary<string, string> types, byScrambled;
        static Dictionary<string, Entry> members;
        static Dictionary<string, string> memberNames;
        static Dictionary<string, string> typeAliases;     // an alias type name -> the type's first name (its members are under that)
        // The name a type's members are listed under: its first name, for an alias.
        static string FirstName(string type) { string f; return type != null && typeAliases != null && typeAliases.TryGetValue(type, out f) ? f : type; }
        static string mapVersion;
        static bool loaded;
        static readonly object gate = new object();
        static readonly HashSet<string> told = new HashSet<string>();
        const BindingFlags Every = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        static Assembly Game { get { return typeof(cnk).Assembly; } }

        static void Load()
        {
            if (loaded) return;
            lock (gate)
            {
                if (loaded) return;
                loaded = true;
                var path = WorksHome.File("UnderRailWorks-names.tsv");
                try
                {
                    if (!File.Exists(path)) { Log.Write("gamecode: no name map (" + Path.GetFileName(path) + ")"); return; }
                    var t = new Dictionary<string, string>(); var back = new Dictionary<string, string>();
                    var m = new Dictionary<string, Entry>(); var mn = new Dictionary<string, string>(); var al = new Dictionary<string, string>();
                    foreach (var line in File.ReadLines(path))
                    {
                        if (line.StartsWith("# UnderRailWorks game names")) { var h = line.Split('\t'); mapVersion = h.Length > 1 ? h[1] : "?"; continue; }
                        if (line.Length == 0 || line[0] == '#') continue;
                        var c = line.Split('\t');
                        if (c.Length < 5) continue;
                        if (c.Length > 6 && c[6] == "gone") continue;     // a retired name (the member left the game): never given again, found by nothing
                        // A thing may have several rows (a better name added later as an alias row below the first,
                        // tools/names/README.md): every name finds it, the first row's is its name (NameOf), and an
                        // alias type name finds the members listed under the first.
                        if (c[0] == "type")
                        {
                            t[c[1]] = c[3];
                            string first; if (back.TryGetValue(c[3], out first)) al[c[1]] = first; else back[c[3]] = c[1];
                        }
                        else
                        {
                            char k = c[0] == "field" ? 'f' : 'm';
                            m[c[1] + "\n" + c[2]] = new Entry { Kind = k, Scrambled = c[3], Extra = c[4] };
                            var key = c[1] + "\n" + k + "\n" + c[3] + "\n" + c[4];
                            if (!mn.ContainsKey(key)) mn[key] = c[2];
                        }
                    }
                    var game = WorksApi.GameVersion;
                    if (mapVersion != game) { Log.Write("gamecode: the name map is for game " + mapVersion + ", this is " + game + ": names unavailable until Works has this game's map"); return; }
                    types = t; byScrambled = back; members = m; memberNames = mn; typeAliases = al;
                    Log.Write("gamecode: name map for " + mapVersion + ", " + t.Count + " types, " + m.Count + " members");
                }
                catch (Exception ex) { Log.Warn("gamecode: name map unreadable: " + ex.Message); types = null; }
            }
        }

        static Type Missing(string name, Type none)
        {
            lock (told) if (told.Add(name ?? "(null)")) Log.Write("gamecode: no '" + name + "' in this game's map" + (types == null ? " (no map for this game)" : ""));
            return none;
        }

        // The same text tools/names/NameMap.cs writes for a type in a signature.
        internal static string Key(Type t)
        {
            if (t == null) return "?";
            if (t.IsByRef) return Key(t.GetElementType()) + "&";
            if (t.IsPointer) return Key(t.GetElementType()) + "*";
            if (t.IsArray) return Key(t.GetElementType()) + "[" + new string(',', t.GetArrayRank() - 1) + "]";
            if (t.IsGenericParameter) return (t.DeclaringMethod != null ? "!!" : "!") + t.GenericParameterPosition;
            if (t.IsGenericType && !t.IsGenericTypeDefinition) return Key(t.GetGenericTypeDefinition()) + "<" + string.Join(",", t.GetGenericArguments().Select(Key).ToArray()) + ">";
            return t.FullName ?? ((t.Namespace == null ? "" : t.Namespace + ".") + t.Name);
        }
        internal static string Sig(MethodBase m)
        {
            var ret = m is MethodInfo ? Key(((MethodInfo)m).ReturnType) : "System.Void";
            var gen = m.IsGenericMethodDefinition ? "`" + m.GetGenericArguments().Length : "";
            return ret + "(" + string.Join(",", m.GetParameters().Select(p => Key(p.ParameterType)).ToArray()) + ")" + gen;
        }
    }
}
