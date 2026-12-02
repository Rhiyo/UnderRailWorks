// The game's own names that UnderRailWorks.dll is compiled against (hundreds of scrambled types and members: tb, b0b.d,
// cnk.aq1()...), resolved against an underrail.exe (REPORT.md 9.1). GameNames.Check at start-up only sees Works'
// reflection lookups; a direct reference that no longer exists fails only when the method using it is first run, and
// one that now names a different member of the same shape binds silently. This finds the first kind before the game
// runs: at build time (build.sh: CheckGameRefs against the game the build compiles against; released mods must have no
// game references at all) and when the launcher builds the patched game for the player's exe (BuildInto), where a
// missing name refuses the build ("a Works update is needed") with the names.
// Also the game version an exe shows on its main menu (VersionOf; src/Build/GameVersion.cs prints it for release.sh).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class GameRefs
{
    // Resolves the game's assembly name to the exe given, XNA's names to FNA (the exe references XNA 4.0; Works and the
    // reference copy it compiles against use FNA), anything else from the given folders.
    sealed class Resolver : DefaultAssemblyResolver
    {
        readonly ModuleDefinition game;
        internal Resolver(ModuleDefinition game, IEnumerable<string> folders) { this.game = game; foreach (var f in folders.Where(Directory.Exists)) AddSearchDirectory(f); }
        public override AssemblyDefinition Resolve(AssemblyNameReference name)
        {
            if (name.Name == game.Assembly.Name.Name) return game.Assembly;
            if (name.Name.StartsWith("Microsoft.Xna.Framework")) name = new AssemblyNameReference("FNA", new Version(0, 0, 0, 0));
            return base.Resolve(name);
        }
    }

    // The game's names the DLL refers to that the exe doesn't have ("type b0b", "b0b::d (field System.Int32)",
    // "System.Void tb::a(System.Int32)"), sorted; empty: every one resolved. refs: how many it refers to. folders:
    // where FNA and the other libraries the DLL uses are (Works' folder).
    internal static List<string> Missing(ModuleDefinition game, string dll, IEnumerable<string> folders, out int refs)
    {
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        refs = 0;
        string gameName = game.Assembly.Name.Name;
        var resolver = new Resolver(game, folders.Concat(new[] { Path.GetDirectoryName(Path.GetFullPath(dll)) }));
        using (var module = ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Deferred }))
        {
            if (!module.AssemblyReferences.Any(r => r.Name == gameName)) return missing.ToList();
            foreach (var t in module.GetTypeReferences())
            {
                if (ScopeOf(t) != gameName) continue;
                refs++;
                TypeDefinition def = null;
                try { def = t.Resolve(); } catch (AssemblyResolutionException) { }
                if (def == null) missing.Add("type " + t.FullName);
            }
            foreach (var m in module.GetMemberReferences())
            {
                var owner = m.DeclaringType;
                if (owner == null || ScopeOf(owner.GetElementType()) != gameName) continue;
                refs++;
                object def = null;
                try
                {
                    var method = m as MethodReference;
                    var field = m as FieldReference;
                    def = method != null ? (object)method.Resolve() : field != null ? field.Resolve() : null;
                }
                catch (AssemblyResolutionException ex) { missing.Add(m.FullName + " (couldn't check: " + ex.AssemblyReference.Name + " not found)"); continue; }
                if (def == null) missing.Add(m is FieldReference ? owner.FullName + "::" + m.Name + " (field " + ((FieldReference)m).FieldType.FullName + ")" : m.FullName);
            }
        }
        return missing.ToList();
    }

    // The DLL's references to the game's assembly (none is what a released mod must have: mods use Works' API).
    internal static bool RefersToGame(string dll, string gameName)
    {
        using (var module = ModuleDefinition.ReadModule(dll, new ReaderParameters { ReadingMode = ReadingMode.Deferred }))
            return module.AssemblyReferences.Any(r => r.Name.Equals(gameName, StringComparison.OrdinalIgnoreCase));
    }

    static string ScopeOf(TypeReference t)
    {
        while (t.DeclaringType != null) t = t.DeclaringType;
        var scope = t.Scope;
        var asm = scope as AssemblyNameReference;
        if (asm != null) return asm.Name;
        var mod = scope as ModuleDefinition;
        return mod != null ? mod.Assembly.Name.Name : null;
    }

    // The version the exe's main menu shows ("Version: x.y.z.w"): the static System.Version field set with new
    // Version(a, b, c, d) in a static constructor (dm9.d in UnderRail 1.3.1.2; found by shape, as the name can change;
    // it must be the only one). Null: not found unambiguously.
    internal static string VersionOf(ModuleDefinition module)
    {
        var found = module.GetTypes().Select(t => t.Methods.FirstOrDefault(m => m.IsConstructor && m.IsStatic && m.HasBody)).Where(m => m != null)
            .SelectMany(cctor => cctor.Body.Instructions.Where(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference r
                && r.DeclaringType.FullName == "System.Version" && r.Parameters.Count == 4
                && i.Next != null && i.Next.OpCode == OpCodes.Stsfld)
                .Select(i => string.Join(".", Enumerable.Range(1, 4).Select(k => Constant(Back(i, 5 - k))).ToArray()))).Distinct().ToList();
        return found.Count == 1 && !found[0].Contains("?") ? found[0] : null;
    }

    static Instruction Back(Instruction i, int n) { for (; n > 0 && i != null; n--) i = i.Previous; return i; }

    static string Constant(Instruction i)
    {
        if (i == null) return "?";
        switch (i.OpCode.Code)
        {
            case Code.Ldc_I4_0: return "0"; case Code.Ldc_I4_1: return "1"; case Code.Ldc_I4_2: return "2";
            case Code.Ldc_I4_3: return "3"; case Code.Ldc_I4_4: return "4"; case Code.Ldc_I4_5: return "5";
            case Code.Ldc_I4_6: return "6"; case Code.Ldc_I4_7: return "7"; case Code.Ldc_I4_8: return "8";
            case Code.Ldc_I4_S: return ((sbyte)i.Operand).ToString();
            case Code.Ldc_I4: return ((int)i.Operand).ToString();
            default: return "?";
        }
    }
}
