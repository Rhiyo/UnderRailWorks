// Which API members our tests really run: every public member of UnderRailWorks.dll's API (namespace UnderRailWorks;
// overloads counted as one member, accessors as their property or event), against the Works members the test mods'
// running code refers to, and the shipped mods' code.
//   Tested: referred to by code of a test mod (WorksTest and the others smoke.sh and drawing.sh load) that a test run
//   reaches: from its entry points (constructors, overrides of Works' or .NET's virtual members such as Load and
//   PostLoad, interface members) through the calls it makes and the handlers it passes (ldftn: hooks, lambdas), but
//   into a console command's handler only when a script in tools/smoketest names that command (wt.b2feat...). A
//   command no script runs, and code only it reaches, doesn't count. It is still a reference in code that runs, not
//   proof that a script checks the result: the smoke scripts' checks are what do that. Code reached only by reflection
//   (Harmony patch methods named in strings) isn't seen.
//   Shipped: referred to anywhere in a shipped mod only (it runs in game, but nothing checks it).
// docs/Versioning.md: a member is promoted to [Stable] only with a test that runs; release.sh refuses a release while a
// stable member is listed under "Stable members without a test that runs".
//   mono ApiUse.exe UnderRailWorks.dll out.txt --scripts <dir> --tested a.dll b.dll ... --shipped c.dll d.dll ...
//       [--map test-map.txt --mapped e.dll f.dll ...]
// Prints one summary line; out.txt lists the members by group.
// --map: which API members each smoke script's run reaches (tools/smoketest/affected.sh picks scripts by it), lines
// "<script> <member>", from the test mods' code (--tested and --mapped: every mod a script may load; the mod's name is
// its folder's). Per script:
//   - WorksTest (in every run): the code of each wt.* command the script names, and of the area method that registers
//     it (ActorsTest() with its hooks: they serve that area's commands);
//   - any other mod the script names (EXTRA_MODS="Lantern"; MODSET=all scripts load every mod gamecopy.sh or
//     build/example-mods.txt lists; MODSET=examples scripts every folder in examples/ and mods/): all of its code a
//     run reaches;
//   - members the script's own text names as Type.Member (its header says what it covers: "Containers.Opened"),
//     marked "named".
// "(all) <member>": reached by WorksTest's own start (Load's direct hooks), so by every run: no script in particular.
// Beside it, example-use.txt: "<mod> <member>" for every example and released mod (examples.sh --since picks by it).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class ApiUse
{
    static bool Visible(TypeDefinition t) { for (; t != null; t = t.DeclaringType) if (!(t.IsPublic || t.IsNestedPublic)) return false; return true; }
    static string Stable(ICustomAttributeProvider p)
    {
        var a = p != null && p.HasCustomAttributes ? p.CustomAttributes.FirstOrDefault(x => x.AttributeType.FullName == "UnderRailWorks.StableAttribute") : null;
        return a == null ? null : a.ConstructorArguments.Count > 0 ? a.ConstructorArguments[0].Value as string ?? "?" : "?";
    }
    static bool Api(TypeDefinition t) { var o = t; while (o.DeclaringType != null) o = o.DeclaringType; return o.Namespace == "UnderRailWorks"; }

    static string TypeKey(TypeReference t)
    {
        var g = t as GenericInstanceType; if (g != null) t = g.ElementType;
        var n = t.FullName.Replace("/", ".");
        int i = n.IndexOf('`'); return i > 0 ? n.Substring(0, i) : n;
    }
    static string MemberName(string name)
    {
        foreach (var p in new[] { "get_", "set_", "add_", "remove_" }) if (name.StartsWith(p)) return name.Substring(p.Length);
        return name == ".ctor" ? "new" : name;
    }

    static string worksName;

    // A reference to a Works member: its key (Type.Member), and the declaring type's when reached through a derived one.
    static void Note(MemberReference r, HashSet<string> into)
    {
        var owner = r.DeclaringType; if (owner == null) return;
        var root = owner; while (root.DeclaringType != null) root = root.DeclaringType;
        var g = root as GenericInstanceType; if (g != null) root = g.ElementType;
        if (root.Scope == null || root.Scope.Name != worksName) return;
        into.Add(TypeKey(owner) + "." + MemberName(r.Name));
        // A member reached through a derived Works type (window.Width: UiWindow -> UiElement): its declaring type too.
        try { var d = r.Resolve(); if (d != null && d.DeclaringType != null) into.Add(TypeKey(d.DeclaringType) + "." + MemberName(d.Name)); } catch (Exception) { }
    }

    // Overrides of Works' virtual members (WorksMod.Load...) by a type of the module.
    static void Overrides(TypeDefinition t, HashSet<string> into)
    {
        var b = t.BaseType;
        while (b != null)
        {
            TypeDefinition d = null; try { d = b.Resolve(); } catch (Exception) { }
            if (d == null) break;
            if (d.Module.Assembly.Name.Name == worksName)
                foreach (var m in t.Methods.Where(m => m.IsVirtual && !m.IsNewSlot)) if (d.Methods.Any(x => x.Name == m.Name && x.IsVirtual)) into.Add(TypeKey(d) + "." + MemberName(m.Name));
            b = d.BaseType;
        }
    }

    static readonly Regex CommandName = new Regex(@"^[a-z][a-z0-9]*\.[A-Za-z0-9_.-]+$");
    static bool IsCommandsAdd(Instruction i)
    {
        var o = i.Operand as MethodReference;
        return (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && o != null && o.Name == "Add" && TypeKey(o.DeclaringType) == "UnderRailWorks.Commands";
    }

    // Console commands the module registers (Commands.Add(mod, "name", "help", handler)): handler method -> name.
    static Dictionary<MethodDefinition, string> Commands(ModuleDefinition module) { return Commands(module, null); }
    static Dictionary<MethodDefinition, string> Commands(ModuleDefinition module, Dictionary<MethodDefinition, MethodDefinition> registrar)
    {
        var found = new Dictionary<MethodDefinition, string>();
        foreach (var t in module.GetTypes())
            foreach (var m in t.Methods.Where(m => m.HasBody))
            {
                var ins = m.Body.Instructions;
                for (int i = 0; i < ins.Count; i++)
                {
                    if (!IsCommandsAdd(ins[i])) continue;
                    MethodDefinition handler = null; string name = null;
                    for (int j = i - 1; j >= 0 && j >= i - 24 && !IsCommandsAdd(ins[j]); j--)
                    {
                        var o = ins[j].Operand as MethodReference;
                        if (handler == null && (ins[j].OpCode == OpCodes.Ldftn || ins[j].OpCode == OpCodes.Ldvirtftn) && o != null) try { handler = o.Resolve(); } catch (Exception) { }
                        var s = ins[j].Operand as string;
                        if (ins[j].OpCode == OpCodes.Ldstr && s != null && CommandName.IsMatch(s)) name = s;     // the earliest: the name comes before the help
                    }
                    if (handler != null && name != null && handler.Module == module) { found[handler] = name; if (registrar != null) registrar[handler] = m; }
                }
            }
        return found;
    }

    // The Works members the code a test run reaches refers to (see the top).
    static void Reached(ModuleDefinition module, Func<string, bool> invoked, HashSet<string> into, List<string> commands)
    {
        var handlers = Commands(module);
        foreach (var kv in handlers) commands.Add(kv.Value + (invoked(kv.Value) ? "" : " (no script runs it)"));
        var seen = new HashSet<MethodDefinition>();
        var todo = new Stack<MethodDefinition>();
        Action<MethodDefinition> push = m => { if (m != null && m.Module == module && !(handlers.ContainsKey(m) && !invoked(handlers[m])) && seen.Add(m)) todo.Push(m); };
        foreach (var t in module.GetTypes())
            foreach (var m in t.Methods)
                if (m.IsConstructor || (m.IsVirtual && !m.IsNewSlot) || (m.IsVirtual && t.Interfaces.Count > 0)) push(m);     // constructors, overrides, interface members
        foreach (var t in module.GetTypes()) Overrides(t, into);
        while (todo.Count > 0)
        {
            var m = todo.Pop();
            if (!m.HasBody) continue;
            foreach (var i in m.Body.Instructions)
            {
                var r = i.Operand as MemberReference;
                if (!(r is MethodReference || r is FieldReference)) continue;
                Note(r, into);
                var mr = r as MethodReference;
                if (mr != null) { MethodDefinition d = null; try { d = mr.Resolve(); } catch (Exception) { } push(d); }
            }
        }
    }

    // The Works members code reaches from roots, not going into the methods stop names (the roots themselves are read).
    static HashSet<string> Reach(ModuleDefinition module, IEnumerable<MethodDefinition> roots, Func<MethodDefinition, bool> stop)
    {
        var into = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<MethodDefinition>(roots);
        var todo = new Stack<MethodDefinition>(seen);
        while (todo.Count > 0)
        {
            var m = todo.Pop();
            if (!m.HasBody) continue;
            foreach (var i in m.Body.Instructions)
            {
                var r = i.Operand as MemberReference;
                if (!(r is MethodReference || r is FieldReference)) continue;
                Note(r, into);
                var mr = r as MethodReference; if (mr == null) continue;
                MethodDefinition d = null; try { d = mr.Resolve(); } catch (Exception) { }
                if (d != null && d.Module == module && !stop(d) && seen.Add(d)) todo.Push(d);
            }
        }
        return into;
    }

    // One mod's code for the map: what its start reaches, what each console command reaches (with its area method).
    sealed class ModReach
    {
        public string Name;
        public HashSet<string> Start = new HashSet<string>(StringComparer.Ordinal);
        public Dictionary<string, HashSet<string>> Command = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
    }
    static ModReach MapModule(ModuleDefinition module, string name)
    {
        var registrar = new Dictionary<MethodDefinition, MethodDefinition>();
        var handlers = Commands(module, registrar);
        var entries = new HashSet<MethodDefinition>();
        foreach (var t in module.GetTypes())
            foreach (var m in t.Methods)
                if (m.IsConstructor || (m.IsVirtual && !m.IsNewSlot) || (m.IsVirtual && t.Interfaces.Count > 0)) entries.Add(m);
        var areas = new HashSet<MethodDefinition>(registrar.Values.Where(r => !entries.Contains(r)));     // ActorsTest(), not Load()
        var r1 = new ModReach { Name = name };
        r1.Start = Reach(module, entries, m => handlers.ContainsKey(m) || areas.Contains(m));
        foreach (var t in module.GetTypes()) Overrides(t, r1.Start);
        var areaReach = areas.ToDictionary(a => a, a => Reach(module, new[] { a }, m => handlers.ContainsKey(m) || (areas.Contains(m) && m != a)));
        foreach (var kv in handlers)
        {
            var set = Reach(module, new[] { kv.Key }, m => (handlers.ContainsKey(m) && m != kv.Key) || areas.Contains(m));
            HashSet<string> area; if (areaReach.TryGetValue(registrar[kv.Key], out area)) set.UnionWith(area);
            HashSet<string> had; if (r1.Command.TryGetValue(kv.Value, out had)) had.UnionWith(set); else r1.Command[kv.Value] = set;
        }
        return r1;
    }

    static void WriteMap(string path, string scriptsDir, List<ModReach> mods, ICollection<string> members)
    {
        var scripts = Directory.GetFiles(scriptsDir, "*.sh").Where(f => Path.GetFileName(f) != "gamecopy.sh" && Path.GetFileName(f) != "affected.sh").OrderBy(f => f, StringComparer.Ordinal).ToList();
        var gamecopy = Path.Combine(scriptsDir, "gamecopy.sh");
        string allSet = (File.Exists(gamecopy) ? File.ReadAllText(gamecopy) : "") + "\n";
        var examples = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(scriptsDir)), "..", "build", "example-mods.txt");
        if (File.Exists(examples)) allSet += File.ReadAllText(examples);
        // MODSET=examples (examples.sh): every example and every released mod (gamecopy.sh installs dist/mods always).
        var repo = Path.GetFullPath(Path.Combine(scriptsDir, "..", ".."));
        var everyMod = new HashSet<string>(new[] { "examples", "mods" }.Select(d => Path.Combine(repo, d)).Where(Directory.Exists)
            .SelectMany(Directory.GetDirectories).Select(Path.GetFileName), StringComparer.Ordinal);
        Func<string, string, bool> word = (text, w) => Regex.IsMatch(text, @"(?<![\w.-])" + Regex.Escape(w) + @"(?![\w-])");
        // Type.Member as a script's text would name it: without the namespace, also with only the innermost type.
        var named = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var k in members)
        {
            var parts = k.Split('.'); if (parts.Length < 3) continue;
            var forms = new HashSet<string> { string.Join(".", parts.Skip(1)), parts[parts.Length - 2] + "." + parts[parts.Length - 1] };
            foreach (var f in forms) { List<string> l; if (!named.TryGetValue(f, out l)) named[f] = l = new List<string>(); l.Add(k); }
        }
        var lines = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var m in mods.Where(m => m.Name == "WorksTest")) foreach (var k in m.Start) lines.Add("(all) " + k);
        foreach (var f in scripts)
        {
            var text = File.ReadAllText(f); var s = Path.GetFileName(f);
            bool modsetAll = text.Contains("MODSET=all"), modsetExamples = text.Contains("MODSET=examples");
            foreach (var m in mods)
            {
                bool everywhere = m.Name == "WorksTest";
                bool loaded = everywhere || word(text, m.Name) || (modsetAll && word(allSet, m.Name)) || (modsetExamples && everyMod.Contains(m.Name));
                if (!loaded) continue;
                if (!everywhere) foreach (var k in m.Start) lines.Add(s + " " + k);
                foreach (var kv in m.Command) if (word(text, kv.Key)) foreach (var k in kv.Value) lines.Add(s + " " + k);
            }
            foreach (var kv in named) if (word(text, kv.Key)) foreach (var k in kv.Value) lines.Add(s + " " + k + " named");
        }
        // build/example-use.txt: each example's and released mod's API members (its code a run reaches), for
        // tools/smoketest/examples.sh --since: an example is played only when a member it uses changed.
        var use = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var m in mods.Where(m => everyMod.Contains(m.Name))) foreach (var k in m.Start) if (members.Contains(k)) use.Add(m.Name + " " + k);
        File.WriteAllLines(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), "example-use.txt"),
            new[] { "# The API members each example (examples/) and released mod (mods/) uses: its code a run reaches (tools/apicheck/ApiUse.cs; tools/smoketest/examples.sh reads it)",
                "# <mod folder> <member>" }.Concat(use));
        File.WriteAllLines(path, new[] { "# Which API members each tools/smoketest script's run reaches (tools/apicheck/ApiUse.cs --map; tools/smoketest/affected.sh reads it)",
            "# <script> <member> [named]; (all) = reached by WorksTest's start in every run; named = the script's text names it" }
            .Concat(lines.Where(l => members.Contains(l.Split(' ')[1]))));
    }

    static int Main(string[] args)
    {
        var works = AssemblyDefinition.ReadAssembly(args[0]);
        worksName = works.Name.Name;
        // Every API member, and the stable ones' release.
        var members = new SortedDictionary<string, string>(StringComparer.Ordinal);     // key -> stable since, or null
        Action<string, string> add = (k, since) => { string was; if (!members.TryGetValue(k, out was) || was == null) members[k] = since; };
        foreach (var t in works.MainModule.GetTypes().Where(t => Api(t) && Visible(t) && !t.IsEnum))
        {
            string tk = TypeKey(t);
            foreach (var m in t.Methods.Where(m => m.IsPublic || m.IsFamily))
            {
                if (m.Name == "Equals" || m.Name == "GetHashCode" || m.Name == "ToString") continue;     // object's, called through object
                if (m.IsConstructor && m.IsStatic) continue;
                if (m.IsConstructor && t.IsAbstract) continue;     // only derived from
                ICustomAttributeProvider owner = m;
                if (m.IsGetter || m.IsSetter) owner = (ICustomAttributeProvider)t.Properties.FirstOrDefault(p => p.GetMethod == m || p.SetMethod == m) ?? m;
                if (m.IsAddOn || m.IsRemoveOn) owner = (ICustomAttributeProvider)t.Events.FirstOrDefault(e => e.AddMethod == m || e.RemoveMethod == m) ?? m;
                add(tk + "." + MemberName(m.Name), Stable(owner));
            }
            foreach (var f in t.Fields.Where(f => (f.IsPublic || f.IsFamily) && !f.HasConstant)) add(tk + "." + f.Name, Stable(f));     // a const is compiled into the mod: no reference to see
        }
        // The scripts' text: a command counts as run when a script names it.
        string scripts = "";
        Func<string, bool> invoked = name => Regex.IsMatch(scripts, @"(?<![\w.])" + Regex.Escape(name) + @"(?![\w.])");
        var tested = new HashSet<string>(StringComparer.Ordinal); var shipped = new HashSet<string>(StringComparer.Ordinal);
        var commands = new List<string>();
        HashSet<string> into = null; bool mappedOnly = false;
        string mapPath = null, scriptsDir = null; var mapped = new List<ModReach>(); var mappedPaths = new HashSet<string>(StringComparer.Ordinal);
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0])));
        for (int i = 2; i < args.Length; i++)
        {
            if (args[i] == "--scripts") { scriptsDir = args[++i]; scripts = string.Join("\n", Directory.GetFiles(scriptsDir, "*.sh").Select(File.ReadAllText)); continue; }
            if (args[i] == "--map") { mapPath = args[++i]; continue; }
            if (args[i] == "--mapped") { into = null; mappedOnly = true; continue; }
            if (args[i] == "--tested") { into = tested; mappedOnly = false; continue; }
            if (args[i] == "--shipped") { into = shipped; mappedOnly = false; continue; }
            if ((into == null && !mappedOnly) || !File.Exists(args[i])) continue;
            ModuleDefinition module;
            try { module = ModuleDefinition.ReadModule(args[i], new ReaderParameters { AssemblyResolver = resolver }); }
            catch (Exception) { continue; }
            // The map: the test mods' code (--tested and --mapped), each DLL once, named by its mod folder.
            if ((into == tested || mappedOnly) && mappedPaths.Add(Path.GetFullPath(args[i])))
                mapped.Add(MapModule(module, Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(args[i])))));
            if (mappedOnly) { }
            else if (into == tested) Reached(module, invoked, tested, commands);
            else
            {
                foreach (var r in module.GetMemberReferences()) Note(r, shipped);
                foreach (var t in module.GetTypes()) Overrides(t, shipped);
            }
            module.Dispose();
        }
        Func<string, string> show = k => members[k] == null ? k : k + " [stable " + members[k] + "]";
        var t1 = members.Keys.Where(tested.Contains).ToList();
        var s1 = members.Keys.Where(m => !tested.Contains(m) && shipped.Contains(m)).ToList();
        var n1 = members.Keys.Where(m => !tested.Contains(m) && !shipped.Contains(m)).ToList();
        var bad = members.Keys.Where(m => members[m] != null && !tested.Contains(m)).ToList();
        var lines = new List<string> { "# UnderRailWorks API coverage: " + members.Count + " members (overloads as one), " + members.Values.Count(v => v != null) + " stable",
            "# Tested = referred to by test-mod code a test run reaches: entry points, and the console commands a tools/smoketest script names (tools/apicheck/ApiUse.cs)", "",
            "## Stable members without a test that runs (" + bad.Count + ")" };
        lines.AddRange(bad.Select(show));
        lines.Add(""); lines.Add("## Not used by any code of ours (" + n1.Count + ")"); lines.AddRange(n1.Select(show));
        lines.Add(""); lines.Add("## Used by a shipped mod, no test that runs (" + s1.Count + ")"); lines.AddRange(s1.Select(show));
        lines.Add(""); lines.Add("## Exercised by the tests (" + t1.Count + ")"); lines.AddRange(t1.Select(show));
        lines.Add(""); lines.Add("## The test mods' console commands (" + commands.Count + ")"); lines.AddRange(commands.OrderBy(c => c, StringComparer.Ordinal));
        File.WriteAllLines(args[1], lines);
        if (mapPath != null && scriptsDir != null) WriteMap(mapPath, scriptsDir, mapped, members.Keys);
        Console.WriteLine("API coverage: " + t1.Count + " of " + members.Count + " members reached by a test run, " + s1.Count + " only by shipped mods, " + n1.Count + " by nothing; "
            + commands.Count(c => c.EndsWith(")")) + " of " + commands.Count + " test commands no script runs; " + bad.Count + " stable members without a test (" + Path.GetFileName(args[1]) + ")");
        return 0;
    }
}
