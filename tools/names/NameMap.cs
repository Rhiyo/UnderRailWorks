// NameMap: stable names for the whole game (as Fabric's "intermediary" names for Minecraft). Every type, field and
// method of the game exe gets a name that stays the same across game updates, so code that refers to stable names
// (Works' GameCode, mods' Harmony patches) survives an update once the map is carried forward.
//   mono Remap.exe --map <underrail.exe> <version> <out.tsv>                         a first map
//   mono Remap.exe --map <new.exe> <version> <out.tsv> --from <old.exe> <old.tsv>    carried: matched things keep their
//                                                                                    names, new ones get new names
// Names:
//   - types: the real name where the exe keeps it (TimelapseVertigo.*) or its save code shows it (ZoneTransitionTrigger),
//     else an id (T01234); a nested type's id belongs to it alone (not "outer/inner").
//   - fields: the kept name, else the save code's name, else F1, F2... within the type.
//   - methods: the kept name (".ctor", "Draw", "GetObjectData"; overloads "#2", "#3"), else M1, M2... within the type.
//   Once given, a name never changes (published names are in mods' code), and is never given to anything else: a member
//   that is gone from a build (removed, or changed past matching) keeps its row with state "gone" and no scrambled name,
//   carried from map to map, and new F/M numbers count on past every name the type ever had. A better name is added by hand as a second
//   row for the same thing, right below the first (source "alias"): lookups find it by either name, reverse lookups
//   (GameCode.NameOf) give the first row's, and carrying keeps both, the first one first (tools/names/README.md).
// The map is text (TSV), one thing per line, with what's needed to find it in this build (scrambled name, signature):
//   # UnderRailWorks game names	<version>	md5 <exe md5>
//   type	<stable>	<scrambled full name, '+' for nested>	<source: kept|save|id>	<carried|new>
//   field	<stable type>	<stable field>	<scrambled field name>	<field type>
//   method	<stable type>	<stable method>	<scrambled method name>	<signature: return(params), generic arity `n>
//   field|method	<stable type>	<stable member>	(empty)	<its last extra>		gone     a retired name (GameCode skips it)
// Signatures use NameMap.Key: framework and XNA types by full name, game types by their scrambled names in this build.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;

static class NameMap
{
    sealed class Entry { public string Kind, Type, Member, Scrambled, Extra, Source, State; }

    public static int Run(string exe, string version, string outPath, string oldExe, string oldMap)
    {
        var module = ModuleDefinition.ReadModule(exe);
        var infos = GameMap.Analyse(module);
        var types = module.GetTypes().Where(t => t.Name != "<Module>").ToList();

        // Carried names: types and members matched to the old build keep the old build's names.
        var typeName = new Dictionary<TypeDefinition, string>();
        var fieldName = new Dictionary<FieldDefinition, string>();
        var methodName = new Dictionary<MethodDefinition, string>();
        var carried = new HashSet<object>();
        // Second and later names of one thing (alias rows), in the old map's order: written right after its first name.
        var aliases = new Dictionary<object, List<string>>();
        Action<object, string, string> alias = (def, first, name) => { if (name == first) return; List<string> l; if (!aliases.TryGetValue(def, out l)) aliases[def] = l = new List<string>(); if (!l.Contains(name)) l.Add(name); };
        int nextId = 1;
        // The old map's member rows per stable type (carried or not, retired ones too): their names are never given again.
        var oldRows = new Dictionary<string, List<Entry>>();
        if (oldExe != null)
        {
            var old = ModuleDefinition.ReadModule(oldExe);
            var oldTypes = old.GetTypes().ToDictionary(t => Scrambled(t), t => t);
            var oldEntries = Read(oldMap, out nextId);
            var match = Remap.MatchAll(old, module);
            foreach (var e in oldEntries.Where(e => e.Kind != "type"))
            {
                List<Entry> l; if (!oldRows.TryGetValue(e.Type, out l)) oldRows[e.Type] = l = new List<Entry>();
                l.Add(e);
            }
            // Every name of an old type (first and alias rows) -> the type; the rows in file order, so the first stays first.
            var stableOf = new Dictionary<string, TypeDefinition>();
            foreach (var e in oldEntries.Where(e => e.Kind == "type"))
            {
                TypeDefinition t; if (!oldTypes.TryGetValue(e.Scrambled, out t)) continue;
                stableOf[e.Type] = t;
                TypeDefinition nt; if (!match.TryGetValue(t, out nt)) continue;
                if (!typeName.ContainsKey(nt)) { typeName[nt] = e.Type; carried.Add(nt); }
                else alias(nt, typeName[nt], e.Type);
            }
            foreach (var e in oldEntries.Where(e => e.Kind != "type"))
            {
                TypeDefinition ot; if (!stableOf.TryGetValue(e.Type, out ot)) continue;
                TypeDefinition nt; if (!match.TryGetValue(ot, out nt)) continue;
                if (e.Kind == "field")
                {
                    if (e.State == "gone") continue;
                    var of = ot.Fields.FirstOrDefault(f => f.Name == e.Scrambled && Key(f.FieldType) == e.Extra);
                    var nf = of == null ? null : Remap.MatchFieldIn(of, nt, match);
                    if (nf != null && !fieldName.ContainsKey(nf)) { fieldName[nf] = e.Member; carried.Add(nf); }
                    else if (nf != null) alias(nf, fieldName[nf], e.Member);
                }
                else
                {
                    if (e.State == "gone") continue;
                    var om = ot.Methods.FirstOrDefault(m => m.Name == e.Scrambled && Sig(m) == e.Extra);
                    var nm = om == null ? null : Remap.MatchMethodIn(om, nt, match);
                    if (nm != null && !methodName.ContainsKey(nm)) { methodName[nm] = e.Member; carried.Add(nm); }
                    else if (nm != null) alias(nm, methodName[nm], e.Member);
                }
            }
        }

        // New names for the rest.
        var usedTypeNames = new HashSet<string>(typeName.Values.Concat(aliases.Where(kv => kv.Key is TypeDefinition).SelectMany(kv => kv.Value)));
        var source = new Dictionary<TypeDefinition, string>();
        foreach (var t in types.OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            GameMap.Info info; infos.TryGetValue(t, out info);
            bool kept = true; for (var x = t; x != null; x = x.DeclaringType) if (GameMap.Scrambled(x.Name)) kept = false;
            source[t] = kept ? "kept" : info != null && info.Source == "save" ? "save" : "id";
            if (typeName.ContainsKey(t)) continue;
            string name = kept ? Scrambled(t) : info != null && info.Source == "save" && info.Original != null ? info.Original : null;
            if (name == null || usedTypeNames.Contains(name)) name = "T" + (nextId++).ToString("D5");
            typeName[t] = name; usedTypeNames.Add(name);
        }
        // Per type: the old map's member names that no member carries now (retired, written as "gone" rows).
        var retired = new Dictionary<TypeDefinition, List<Entry>>();
        foreach (var t in types)
        {
            GameMap.Info info; infos.TryGetValue(t, out info);
            List<Entry> past; if (!oldRows.TryGetValue(typeName[t], out past)) past = new List<Entry>();
            var pastFields = past.Where(e => e.Kind == "field").Select(e => e.Member);
            var pastMethods = past.Where(e => e.Kind != "field").Select(e => e.Member);
            var taken = new HashSet<string>(t.Fields.Where(fieldName.ContainsKey).Select(f => fieldName[f]).Concat(t.Fields.Where(aliases.ContainsKey).SelectMany(f => aliases[f])).Concat(pastFields));
            int n = NextIndex(taken, "F");
            foreach (var f in t.Fields)
            {
                if (fieldName.ContainsKey(f)) continue;
                string saveName; var bare = f.Name.StartsWith("m_") ? f.Name.Substring(2) : f.Name;
                string name = !GameMap.Scrambled(bare) ? f.Name : info != null && info.Fields.TryGetValue(f.Name, out saveName) ? saveName : null;
                if (name == null || taken.Contains(name)) name = "F" + (n++);
                fieldName[f] = name; taken.Add(name);
            }
            var takenM = new HashSet<string>(t.Methods.Where(methodName.ContainsKey).Select(m => methodName[m]).Concat(t.Methods.Where(aliases.ContainsKey).SelectMany(m => aliases[m])).Concat(pastMethods));
            int k = NextIndex(takenM, "M");
            foreach (var m in t.Methods)
            {
                if (methodName.ContainsKey(m)) continue;
                string name;
                if (!GameMap.Scrambled(m.Name))
                {
                    name = m.Name;
                    for (int i = 2; takenM.Contains(name); i++) name = m.Name + "#" + i;
                }
                else name = "M" + (k++);
                methodName[m] = name; takenM.Add(name);
            }
            // What the old map named in this type that nothing here carries: kept as retired names.
            var live = new HashSet<string>(t.Fields.Select(f => "field\n" + fieldName[f]).Concat(t.Fields.Where(aliases.ContainsKey).SelectMany(f => aliases[f].Select(a => "field\n" + a)))
                .Concat(t.Methods.Select(m => "method\n" + methodName[m])).Concat(t.Methods.Where(aliases.ContainsKey).SelectMany(m => aliases[m].Select(a => "method\n" + a))));
            var gone = past.Where(e => !live.Contains(e.Kind + "\n" + e.Member)).GroupBy(e => e.Kind + "\n" + e.Member).Select(g => g.First()).ToList();
            if (gone.Count > 0) retired[t] = gone;
        }

        string md5;
        using (var h = MD5.Create()) md5 = BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(exe))).Replace("-", "").ToLowerInvariant();
        int typesCarried = 0, membersCarried = 0, members = 0;
        using (var w = new StreamWriter(outPath))
        {
            w.WriteLine("# UnderRailWorks game names\t" + version + "\tmd5 " + md5 + "\tnext " + nextId);
            w.WriteLine("# kind\tstable type\tstable member\tscrambled\textra (field type / signature)\tsource\tstate");
            foreach (var t in types.OrderBy(t => typeName[t], StringComparer.Ordinal))
            {
                var tc = carried.Contains(t); if (tc) typesCarried++;
                w.WriteLine(string.Join("\t", "type", typeName[t], "", Scrambled(t), "", source[t], oldExe == null ? "first" : tc ? "carried" : "new"));
                List<string> more;
                if (aliases.TryGetValue(t, out more)) foreach (var a in more) w.WriteLine(string.Join("\t", "type", a, "", Scrambled(t), "", "alias", "carried"));
                foreach (var f in t.Fields.OrderBy(f => fieldName[f], StringComparer.Ordinal))
                {
                    members++; var c = carried.Contains(f); if (c) membersCarried++;
                    w.WriteLine(string.Join("\t", "field", typeName[t], fieldName[f], f.Name, Key(f.FieldType), "", oldExe == null ? "first" : c ? "carried" : "new"));
                    if (aliases.TryGetValue(f, out more)) foreach (var a in more) w.WriteLine(string.Join("\t", "field", typeName[t], a, f.Name, Key(f.FieldType), "alias", "carried"));
                }
                foreach (var m in t.Methods.OrderBy(m => methodName[m], StringComparer.Ordinal))
                {
                    members++; var c = carried.Contains(m); if (c) membersCarried++;
                    w.WriteLine(string.Join("\t", "method", typeName[t], methodName[m], m.Name, Sig(m), "", oldExe == null ? "first" : c ? "carried" : "new"));
                    if (aliases.TryGetValue(m, out more)) foreach (var a in more) w.WriteLine(string.Join("\t", "method", typeName[t], a, m.Name, Sig(m), "alias", "carried"));
                }
                List<Entry> gone;
                if (retired.TryGetValue(t, out gone))
                    foreach (var e in gone.OrderBy(e => e.Kind, StringComparer.Ordinal).ThenBy(e => e.Member, StringComparer.Ordinal))
                        w.WriteLine(string.Join("\t", e.Kind, typeName[t], e.Member, "", e.Extra, "", "gone"));
            }
        }
        Console.WriteLine("map " + version + ": " + types.Count + " types (" + source.Values.Count(s => s == "kept") + " kept names, " + source.Values.Count(s => s == "save") + " from save code), " + members + " members"
            + (oldExe == null ? "" : "; carried from the old map: " + typesCarried + " types, " + membersCarried + " members"));
        return 0;
    }

    static int NextIndex(HashSet<string> taken, string prefix)
    {
        int max = 0;
        foreach (var s in taken) { int v; if (s.StartsWith(prefix) && int.TryParse(s.Substring(prefix.Length), out v) && v > max) max = v; }
        return max + 1;
    }

    static List<Entry> Read(string path, out int next)
    {
        next = 1;
        var list = new List<Entry>();
        foreach (var line in File.ReadLines(path))
        {
            if (line.StartsWith("# UnderRailWorks game names"))
            {
                var p = line.Split('\t'); var n = p.FirstOrDefault(x => x.StartsWith("next "));
                if (n != null) next = int.Parse(n.Substring(5));
                continue;
            }
            if (line.StartsWith("#") || line.Length == 0) continue;
            var c = line.Split('\t');
            list.Add(new Entry { Kind = c[0], Type = c[1], Member = c[2], Scrambled = c[3], Extra = c[4], Source = c[5], State = c[6] });
        }
        return list;
    }

    // The type's name as reflection writes it (nested with '+').
    public static string Scrambled(TypeDefinition t) { return t.FullName.Replace('/', '+'); }

    // A type in signatures, the same way the runtime side (GameCode) writes System.Type: full names with '+' for
    // nested, T<a,b> for generic instances, !n / !!n for generic parameters, [] & * for arrays, by-refs, pointers.
    public static string Key(TypeReference r)
    {
        if (r == null) return "?";
        var req = r as RequiredModifierType; if (req != null) return Key(req.ElementType);
        var opt = r as OptionalModifierType; if (opt != null) return Key(opt.ElementType);
        if (r is ByReferenceType) return Key(((ByReferenceType)r).ElementType) + "&";
        if (r is PointerType) return Key(((PointerType)r).ElementType) + "*";
        var arr = r as ArrayType; if (arr != null) return Key(arr.ElementType) + "[" + new string(',', arr.Rank - 1) + "]";
        var gp = r as GenericParameter; if (gp != null) return (gp.Type == GenericParameterType.Method ? "!!" : "!") + gp.Position;
        var gi = r as GenericInstanceType; if (gi != null) return Key(gi.ElementType) + "<" + string.Join(",", gi.GenericArguments.Select(Key)) + ">";
        return r.FullName.Replace('/', '+');
    }

    public static string Sig(MethodDefinition m)
    {
        return Key(m.ReturnType) + "(" + string.Join(",", m.Parameters.Select(p => Key(p.ParameterType))) + ")" + (m.HasGenericParameters ? "`" + m.GenericParameters.Count : "");
    }
}
