// RefCheck: every type and member a .NET Framework binary uses from the framework exists in the .NET Framework 4.8
// reference assemblies. Mono's own class libraries have members .NET Framework lacks (String.Split(char,
// StringSplitOptions)), so code built or tested only against Mono can fail on Windows with "Method not found".
// Usage: mono RefCheck.exe <reference folder, e.g. /usr/lib/mono/4.8-api> <dll or exe>...   Exit code 1 on any miss.
// Run by tools/check-release.sh on UnderRailWorks.Patching.dll, Mono.Cecil.dll, UnderRailWorks.Start.dll and the Steam
// helper (and by tools/smoketest/msnet.sh on the start file and the helper on Microsoft's own .NET Framework, where the
// reference folder is the real one).
using System; using System.IO; using System.Linq; using Mono.Cecil; using System.Collections.Generic;

class ApiResolver : BaseAssemblyResolver
{
    readonly string api; readonly Dictionary<string, AssemblyDefinition> cache = new Dictionary<string, AssemblyDefinition>();
    public ApiResolver(string api) { this.api = api; }
    public override AssemblyDefinition Resolve(AssemblyNameReference name)
    {
        AssemblyDefinition a; if (cache.TryGetValue(name.Name, out a)) return a;
        foreach (var p in new[] { Path.Combine(api, name.Name + ".dll"), Path.Combine(api, "Facades", name.Name + ".dll") })
            if (File.Exists(p)) return cache[name.Name] = AssemblyDefinition.ReadAssembly(p, new ReaderParameters { AssemblyResolver = this });
        return cache[name.Name] = null;
    }
}

static class RefCheck
{
    static int Main(string[] a)
    {
        if (a.Length < 2) { Console.Error.WriteLine("usage: RefCheck.exe <reference folder> <assembly>..."); return 2; }
        var res = new ApiResolver(a[0]); int total = 0;
        foreach (var f in a.Skip(1))
        {
            var m = ModuleDefinition.ReadModule(f, new ReaderParameters { AssemblyResolver = res });
            int bad = 0, n = 0;
            // References into assemblies the reference folder has (the framework); the others (Mono.Cecil, the game's) are
            // not the framework's to check.
            Func<IMetadataScope, bool> framework = s => s is AssemblyNameReference && res.Resolve((AssemblyNameReference)s) != null;
            foreach (var t in m.GetTypeReferences())
            {
                if (!framework(t.Scope)) continue; n++;
                TypeDefinition d = null; try { d = t.Resolve(); } catch { }
                if (d == null) { bad++; Console.WriteLine("  missing type " + t.FullName + " in " + t.Scope.Name); }
            }
            foreach (var r in m.GetMemberReferences())
            {
                if (!framework(r.DeclaringType.GetElementType().Scope)) continue; n++;
                object d = null; try { d = r.Resolve(); } catch { }
                if (d == null) { bad++; Console.WriteLine("  missing member " + r.FullName); }
            }
            Console.WriteLine(Path.GetFileName(f) + ": " + n + " framework references, " + bad + " missing");
            total += bad;
        }
        return total == 0 ? 0 : 1;
    }
}
