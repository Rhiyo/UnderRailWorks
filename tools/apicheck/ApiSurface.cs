// The public API of UnderRailWorks.dll (namespace UnderRailWorks: what mods may use), one line per type and member,
// sorted. Everything is experimental except what is marked [Stable("0.0.x")] (docs/Versioning.md).
//   mono ApiSurface.exe UnderRailWorks.dll api.txt
//       writes the stable API: only [Stable] types and members, with this build's version on the first line
//       (release.sh writes api/UnderRailWorks.api.txt with it at each release).
//   mono ApiSurface.exe --check UnderRailWorks.dll baseline.txt
//       compares the stable API with the last release's (no file: nothing released yet). Exit 0: every stable line of
//       the baseline is still there (stable members added since are listed). Exit 2: a stable type or member is gone
//       or changed (a rename keeps the old one working as an [Obsolete] forwarder, still [Stable], so its line stays),
//       or the API shows a game or third-party type, or a stable member uses an experimental Works type or sits in an
//       experimental type. build.sh fails on 2.
//   mono ApiSurface.exe --docs UnderRailWorks.dll out.txt
//       everything public, for the reference (tools/apidoc): stable parts marked "[stable 0.0.5]". Also writes
//       out.txt.ids: each of those lines, a tab, and its XML documentation ID (the "T:", "M:", "P:", "F:", "E:" names
//       compilers write into a doc file), for UnderRailWorks.xml (IntelliSense; tools/apidoc/apidoc.py writes it).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Mono.Cecil;

static class ApiSurface
{
    static readonly HashSet<string> Leaks = new HashSet<string>();
    static readonly List<string> Problems = new List<string>();
    static string Game;
    static bool Docs;
    static readonly Dictionary<string, string> Ids = new Dictionary<string, string>();     // --docs: line -> documentation ID

    // XML documentation IDs (ECMA-334 annex D, as csc and mcs write them): nested types joined with '.', a generic
    // type's arity as `N, a generic method's as ``N; in parameters a type's type parameter is `i, a method's ``i, a
    // generic instance's arguments in {}, ref/out as @, conversion operators end in ~ and their return type.
    static string IdType(TypeReference t)
    {
        var g = t as GenericInstanceType;
        if (g != null) return IdType(g.ElementType).Split('`')[0] + "{" + string.Join(",", g.GenericArguments.Select(IdType)) + "}";
        var r = t as ByReferenceType; if (r != null) return IdType(r.ElementType) + "@";
        var arr = t as ArrayType; if (arr != null) return IdType(arr.ElementType) + (arr.Rank == 1 ? "[]" : "[" + string.Join(",", Enumerable.Repeat("0:", arr.Rank)) + "]");
        var ptr = t as PointerType; if (ptr != null) return IdType(ptr.ElementType) + "*";
        var gp = t as GenericParameter;
        if (gp != null) return (gp.Type == GenericParameterType.Method ? "``" : "`") + gp.Position;
        return t.FullName.Replace("/", ".");
    }
    static string IdParams(IList<ParameterDefinition> ps) { return ps.Count == 0 ? "" : "(" + string.Join(",", ps.Select(p => IdType(p.ParameterType))) + ")"; }
    static string Id(TypeDefinition t) { return "T:" + t.FullName.Replace("/", "."); }
    static string Id(MethodDefinition m)
    {
        string name = m.Name == ".ctor" ? "#ctor" : m.Name == ".cctor" ? "#cctor" : m.Name;
        return "M:" + m.DeclaringType.FullName.Replace("/", ".") + "." + name + (m.HasGenericParameters ? "``" + m.GenericParameters.Count : "") + IdParams(m.Parameters)
            + (m.Name == "op_Implicit" || m.Name == "op_Explicit" ? "~" + IdType(m.ReturnType) : "");
    }

    static bool Visible(TypeDefinition t)
    {
        for (; t != null; t = t.DeclaringType) if (!(t.IsPublic || t.IsNestedPublic || t.IsNestedFamily || t.IsNestedFamilyOrAssembly)) return false;
        return true;
    }
    static bool Visible(MethodDefinition m) { return m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly; }
    static bool Visible(FieldDefinition f) { return f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly; }

    static string N(TypeReference t, string where)
    {
        if (t == null) return "?";
        var g = t as GenericInstanceType; if (g != null) return N(g.ElementType, where).Split('`')[0] + "<" + string.Join(", ", g.GenericArguments.Select(a => N(a, where))) + ">";
        var r = t as ByReferenceType; if (r != null) return "ref " + N(r.ElementType, where);
        var arr = t as ArrayType; if (arr != null) return N(arr.ElementType, where) + "[]";
        if (t is GenericParameter) return t.Name;
        var scope = t.Scope == null ? "" : t.Scope.Name; if (scope.EndsWith(".dll") || scope.EndsWith(".exe")) scope = scope.Substring(0, scope.Length - 4);
        if (scope == Game || scope == Game + ".exe" || scope.StartsWith("underrail")) Leaks.Add(t.FullName + "\t" + where);
        // Only .NET's, FNA's (the XNA API) and Works' own types: anything else (Harmony...) would freeze a third
        // party's version into the API.
        else if (!(scope == "" || scope == "mscorlib" || scope == "netstandard" || scope.StartsWith("System") || scope == "FNA" || scope == "UnderRailWorks" || scope.StartsWith("Microsoft.Xna"))) Leaks.Add(t.FullName + " (from " + scope + ")\t" + where);
        return t.FullName.Replace("/", ".");
    }

    // [Stable("0.0.5")]: the release it became stable in; null: experimental. A type's mark covers the type itself (its
    // kind, base, interfaces and an enum's values), not its members.
    static string Stable(ICustomAttributeProvider p)
    {
        var a = p != null && p.HasCustomAttributes ? p.CustomAttributes.FirstOrDefault(x => x.AttributeType.FullName == "UnderRailWorks.StableAttribute") : null;
        if (a == null) return null;
        return a.ConstructorArguments.Count > 0 && a.ConstructorArguments[0].Value is string ? (string)a.ConstructorArguments[0].Value : "?";
    }
    static string Mark(string since) { return Docs && since != null ? "[stable " + since + "] " : ""; }

    // --docs: an [Obsolete] member's line starts with [obsolete "its message"] (the reference lists those as old
    // names).
    static void Add(List<string> lines, ICustomAttributeProvider m, string line, string id)
    {
        var o = Docs && m.HasCustomAttributes ? m.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == "System.ObsoleteAttribute") : null;
        if (o != null) { int i = line.IndexOf(" :: ") + 4; line = line.Substring(0, i) + "[obsolete \"" + (o.ConstructorArguments.Count > 0 ? o.ConstructorArguments[0].Value : "") + "\"] " + line.Substring(i); }
        if (Docs) Ids[line] = id;
        lines.Add(line);
    }
    static string DocName(TypeDefinition t)
    {
        var name = t.Name.Split('`')[0];
        var own = t.GenericParameters.Where(g => t.DeclaringType == null || !t.DeclaringType.GenericParameters.Any(d => d.Name == g.Name)).Select(g => g.Name).ToList();
        if (own.Count > 0) name += "<" + string.Join(", ", own) + ">";
        return (t.DeclaringType != null ? DocName(t.DeclaringType) : t.Namespace) + "." + name;
    }

    static bool Api(TypeDefinition t) { var ns = t; while (ns.DeclaringType != null) ns = ns.DeclaringType; return ns.Namespace == "UnderRailWorks"; }

    // This build's version (FixVersion.Value, written by build.sh).
    static string VersionOf(AssemblyDefinition asm)
    {
        var t = asm.MainModule.GetType("FixVersion");
        var f = t == null ? null : t.Fields.FirstOrDefault(x => x.Name == "Value");
        return f == null || !(f.Constant is string) ? "?" : (string)f.Constant;
    }

    static int Main(string[] args)
    {
        if (args[0] == "--check") return Check(args[1], args[2]);
        if (args[0] == "--docs")
        {
            Docs = true;
            var all = Surface(args[1]);
            File.WriteAllLines(args[2], all);
            File.WriteAllLines(args[2] + ".ids", all.Where(Ids.ContainsKey).Select(l => l + "\t" + Ids[l]));
            return 0;
        }
        var lines = Surface(args[0]);
        File.WriteAllLines(args[1], lines);
        Console.WriteLine((lines.Count - 1) + " stable API lines");
        return 0;
    }

    static int Check(string dll, string baselinePath)
    {
        var now = Surface(dll);
        int result = 0;
        if (Leaks.Count > 0)
        {
            Console.WriteLine("API: game or third-party types in the public API (wrap them in a Works type, or keep the member internal):");
            foreach (var l in Leaks.OrderBy(x => x)) Console.WriteLine("  " + l);
            result = 2;
        }
        if (Problems.Count > 0)
        {
            Console.WriteLine("API: stable parts that rest on experimental ones (promote those too, or don't promote this yet):");
            foreach (var l in Problems.Distinct().OrderBy(x => x)) Console.WriteLine("  " + l);
            result = 2;
        }
        int stable = now.Count - 1;
        if (!File.Exists(baselinePath)) { Console.WriteLine("API: no release yet, nothing locked (" + stable + " stable lines; the rest is experimental)"); return result; }
        var was = File.ReadAllLines(baselinePath).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();
        var nowSet = new HashSet<string>(now.Skip(1));
        var gone = was.Where(l => !nowSet.Contains(l)).ToList();
        var added = now.Skip(1).Except(was).ToList();
        Console.WriteLine("API: " + stable + " stable lines; since the last release: " + added.Count + " promoted to stable, " + gone.Count + " gone or changed");
        foreach (var l in added.Take(40)) Console.WriteLine("  + " + l);
        if (added.Count > 40) Console.WriteLine("  + ... " + (added.Count - 40) + " more");
        if (gone.Count > 0)
        {
            Console.WriteLine("API: stable parts gone or changed since the last release (a stable member keeps working: leave it, still [Stable], marked [Obsolete(\"Use ...\")] and forwarding to its replacement):");
            foreach (var l in gone) Console.WriteLine("  - " + l);
            result = 2;
        }
        return result;
    }

    static List<string> Surface(string path)
    {
        var asm = AssemblyDefinition.ReadAssembly(path);
        Game = asm.MainModule.AssemblyReferences.Select(r => r.Name).FirstOrDefault(n => n.StartsWith("underrail", StringComparison.OrdinalIgnoreCase)) ?? "underrail";
        var lines = new List<string>();
        var experimental = new List<string>();     // Works types that aren't stable, by name (backticks dropped)
        foreach (var t in asm.MainModule.GetTypes().Where(t => Visible(t) && Api(t)))
        {
            var typeSince = Stable(t);
            var tn = Docs ? DocName(t) : t.FullName.Replace("/", ".");
            if (typeSince == null) experimental.Add(t.FullName.Replace("/", ".").Split('`')[0]);
            for (var outer = t.DeclaringType; typeSince != null && outer != null; outer = outer.DeclaringType)
                if (Stable(outer) == null) Problems.Add("stable type " + tn + " inside the experimental type " + outer.FullName.Replace("/", "."));
            // Every line is built (so a game type shows up as a leak anywhere); only stable ones are kept unless --docs.
            Func<string, string, bool> keep = (since, member) =>
            {
                if (since != null && typeSince == null) Problems.Add("stable member " + member + " in the experimental type " + tn);
                return Docs || since != null;
            };
            string kind = t.IsEnum ? "enum" : t.IsInterface ? "interface" : t.IsValueType ? "struct" : t.IsAbstract && t.IsSealed ? "static class" : t.IsAbstract ? "abstract class" : t.IsSealed ? "sealed class" : "class";
            var typeLine = tn + " :: " + kind + (t.BaseType != null && t.BaseType.FullName != "System.Object" && !t.IsEnum && !t.IsValueType ? " : " + N(t.BaseType, tn) : "")
                + (t.Interfaces.Count > 0 ? " (" + string.Join(", ", t.Interfaces.Select(i => N(i.InterfaceType, tn)).OrderBy(x => x)) + ")" : "") + (Docs && typeSince != null ? " [stable " + typeSince + "]" : "");
            if (Docs || typeSince != null) { lines.Add(typeLine); if (Docs) Ids[typeLine] = Id(t); }
            if (t.IsEnum)
            {
                if (Docs || typeSince != null)
                    foreach (var f in t.Fields.Where(f => f.IsStatic && f.IsPublic))
                    {
                        var l = tn + " :: " + f.Name + " = " + f.Constant;
                        lines.Add(l);
                        if (Docs) Ids[l] = "F:" + t.FullName.Replace("/", ".") + "." + f.Name;
                    }
                continue;
            }
            foreach (var f in t.Fields.Where(Visible))
            {
                var since = Stable(f);
                var line = tn + " :: " + Mark(since) + (f.IsStatic ? "static " : "") + (f.IsInitOnly ? "readonly " : f.HasConstant ? "const " : "") + "field " + N(f.FieldType, tn + "." + f.Name) + " " + f.Name + (f.HasConstant ? " = " + (f.Constant ?? "null") : "");
                if (keep(since, tn + "." + f.Name)) Add(lines, f, line, "F:" + t.FullName.Replace("/", ".") + "." + f.Name);
            }
            foreach (var p in t.Properties)
            {
                var g = p.GetMethod != null && Visible(p.GetMethod); var s = p.SetMethod != null && Visible(p.SetMethod);
                if (!g && !s) continue;
                var since = Stable(p);
                var line = tn + " :: " + Mark(since) + ((p.GetMethod ?? p.SetMethod).IsStatic ? "static " : "") + "property " + N(p.PropertyType, tn + "." + p.Name) + " " + p.Name + (p.HasParameters ? "[" + string.Join(", ", p.Parameters.Select(x => N(x.ParameterType, tn + "." + p.Name))) + "]" : "") + " {" + (g ? " get;" : "") + (s ? " set;" : "") + " }";
                if (keep(since, tn + "." + p.Name)) Add(lines, p, line, "P:" + t.FullName.Replace("/", ".") + "." + p.Name + IdParams(p.Parameters));
            }
            foreach (var e in t.Events)
            {
                if (e.AddMethod == null || !Visible(e.AddMethod)) continue;
                var since = Stable(e);
                var line = tn + " :: " + Mark(since) + (e.AddMethod.IsStatic ? "static " : "") + "event " + N(e.EventType, tn + "." + e.Name) + " " + e.Name;
                if (keep(since, tn + "." + e.Name)) Add(lines, e, line, "E:" + t.FullName.Replace("/", ".") + "." + e.Name);
            }
            foreach (var m in t.Methods.Where(Visible))
            {
                if (m.IsGetter || m.IsSetter || m.IsAddOn || m.IsRemoveOn) continue;
                var where = tn + "." + m.Name;
                var since = Stable(m);
                var ps = string.Join(", ", m.Parameters.Select(x => (x.IsOut ? "out " : "") + (Docs && x.CustomAttributes.Any(c => c.AttributeType.Name == "ParamArrayAttribute") ? "params " : "") + N(x.ParameterType, where) + (Docs ? " " + x.Name : "") + (x.HasDefault ? " = " + (x.Constant == null ? "null" : Docs && x.Constant is string ? "\"" + x.Constant + "\"" : x.Constant) : "")));
                var gen = m.HasGenericParameters ? "<" + string.Join(", ", m.GenericParameters.Select(x => x.Name)) + ">" : "";
                var line = tn + " :: " + Mark(since) + (m.IsStatic ? "static " : "") + (m.IsAbstract ? "abstract " : m.IsVirtual && !m.IsFinal && !t.IsSealed ? "virtual " : "") + (m.IsConstructor ? "ctor" : "method " + N(m.ReturnType, where) + " " + m.Name) + gen + "(" + ps + ")";
                if (keep(since, where)) Add(lines, m, line, Id(m));
            }
        }
        // A stable line can't name an experimental Works type (it would freeze that type through the back door).
        if (!Docs)
            foreach (var l in lines)
            {
                var sig = l.Substring(l.IndexOf(" :: ") + 4);
                foreach (var x in experimental)
                    if (Regex.IsMatch(sig, @"(?<![\w.])" + Regex.Escape(x) + @"(?![\w`])")) Problems.Add("experimental type " + x + " in the stable " + l);
            }
        lines.Sort(StringComparer.Ordinal);
        lines.Insert(0, "# UnderRailWorks stable API, " + VersionOf(asm) + " (docs/Versioning.md: everything not listed here is experimental)");
        return lines;
    }
}
