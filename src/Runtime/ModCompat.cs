// UnderRailWorks: mods built for the stock game (BepInEx plugins, launcher mods, Harmony mods made against HarmonyX)
// run unchanged on Works' .NET 10 and Harmony. Before such a DLL loads, Cecil rewrites a few calls in memory (the file
// is never changed):
// - HarmonyX's own overloads, which Works' Harmony (Lib.Harmony) lacks: Harmony.Patch(..., ilmanipulator) and
//   Harmony.PatchAll(Type), to ModCompatCalls (same effect; an ILManipulator patch is skipped with a log line).
// - Assembly.EntryPoint: a launcher mod (an exe that loads underrail.exe, patches it and calls its entry point) asks
//   for the game's entry point after patching; the game is already running under Works, so it gets a method that only
//   logs (ModCompatCalls.EntryPoint).
// - "32-bit only" (x86, as the stock game's mods are compiled): IL needs no particular CPU, so the flag is cleared (as
//   the launcher clears it on the game itself); .NET 10 in 64 bits refuses the DLL otherwise.
// - A method using .NET Framework parts .NET 10 doesn't have (AppDomainManager: a launcher starting the game's
//   underrail.exe.config manager, which Works does itself) can't be compiled at all: its body is replaced by a log line
//   and a default return, so the rest of the mod runs.
// Everything else loads as compiled. ModCompat.Unsupported lists what a DLL uses that Works can't answer (for ModCheck).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace UnderRailWorks.Internal
{
    // Called by mod code ModCompat rewrote; not API.
    public static class ModCompatCalls
    {
        public static MethodInfo HarmonyPatch(HarmonyLib.Harmony harmony, MethodBase original, HarmonyLib.HarmonyMethod prefix, HarmonyLib.HarmonyMethod postfix,
            HarmonyLib.HarmonyMethod transpiler, HarmonyLib.HarmonyMethod finalizer, HarmonyLib.HarmonyMethod ilmanipulator)
        {
            if (ilmanipulator != null)
                Log.Warn("mods: " + harmony.Id + ": an ILManipulator patch (HarmonyX only) on " + (original == null ? "?" : original.DeclaringType + "." + original.Name) + " is skipped");
            return harmony.Patch(original, prefix, postfix, transpiler, finalizer);
        }
        // HarmonyX's PatchAll(Type): the class's patches, also when only its methods have [HarmonyPatch] (Lib.Harmony's
        // class processor takes those too).
        public static void HarmonyPatchAll(HarmonyLib.Harmony harmony, Type type) { harmony.CreateClassProcessor(type).Patch(); }

        public static MethodInfo EntryPoint(Assembly assembly)
        {
            if (assembly != null && assembly == typeof(tb).Assembly) return typeof(ModCompatCalls).GetMethod("GameRunning");
            return assembly == null ? null : assembly.EntryPoint;
        }
        public static void GameRunning(string[] args) { Log.Write("mods: a launcher mod started the game: Works runs it already"); }

        public static void Skipped(string method)
        {
            Log.Write("mods: " + method + " uses parts of .NET Framework that .NET 10 doesn't have: skipped (Works does what it was for, or it isn't needed)");
        }
    }

    static class ModCompat
    {
        // A framework assembly (a .NET Framework name answered by .NET 10), not the game's, Works', XNA's or a mod's.
        static bool Framework(string name)
        {
            return name == "mscorlib" || name == "netstandard" || name == "System" || name.StartsWith("System.", StringComparison.Ordinal) || name == "WindowsBase"
                || (name.StartsWith("Microsoft.", StringComparison.Ordinal) && !name.StartsWith("Microsoft.Xna.", StringComparison.Ordinal));
        }

        // The libraries the scope of a reference is checked in (Unsupported): Harmony, BepInEx (Works' stand-in) and the
        // other libraries of a BepInEx install that Works doesn't run (HarmonyX's MonoMod, SemanticVersioning, BepInEx's
        // preloader...), which ModResolver never answers from a folder.
        internal static bool Checked(string scope)
        {
            return scope == "0Harmony" || scope.StartsWith("BepInEx", StringComparison.OrdinalIgnoreCase) || ModResolver.NotFromFolders(scope);
        }

        static bool IsHarmony(TypeReference t) { var s = t.Scope as AssemblyNameReference; return s != null && s.Name == "0Harmony" && t.FullName == "HarmonyLib.Harmony"; }
        // The HarmonyX-only call this is, or null.
        static string HarmonyX(MethodReference m)
        {
            if (m.DeclaringType == null || !IsHarmony(m.DeclaringType) || !m.HasThis) return null;
            if (m.Name == "Patch" && m.Parameters.Count == 6) return "HarmonyPatch";
            if (m.Name == "PatchAll" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.Type") return "HarmonyPatchAll";
            return null;
        }
        static bool IsEntryPoint(MethodReference m) { return m.Name == "get_EntryPoint" && m.DeclaringType != null && m.DeclaringType.FullName == "System.Reflection.Assembly"; }

        static bool Unresolved(TypeReference t)
        {
            while (t is TypeSpecification) t = ((TypeSpecification)t).ElementType;
            if (t is GenericParameter) return false;
            var top = t; while (top.DeclaringType != null) top = top.DeclaringType;
            var scope = top.Scope as AssemblyNameReference;
            if (scope == null || !Framework(scope.Name)) return false;
            try { return t.Resolve() == null; } catch { return true; }
        }
        static bool UnresolvedMember(MemberReference m)
        {
            var owner = m.DeclaringType;
            if (owner == null) return false;
            var top = owner.GetElementType(); while (top.DeclaringType != null) top = top.DeclaringType;
            var scope = top.Scope as AssemblyNameReference;
            if (scope == null || !Framework(scope.Name)) return false;
            if (Unresolved(owner)) return true;
            // A multi-dimensional array's Get, Set, Address and constructor are made by the runtime: no assembly defines them.
            if (owner is ArrayType) return false;
            var mr = m as MethodReference;
            if (mr != null && (Unresolved(mr.ReturnType) || mr.Parameters.Any(p => Unresolved(p.ParameterType)))) return true;
            try { var def = mr != null ? (IMemberDefinition)mr.Resolve() : m is FieldReference ? ((FieldReference)m).Resolve() : null; return def == null; }
            catch { return true; }
        }

        // The DLL rewritten (see the top), or null: nothing to change (it loads from its file as it is).
        internal static byte[] Rewrite(ModInfo mod, string dll)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            using (var resolver = new ModResolver(Path.GetDirectoryName(dll)))
            using (var module = ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Deferred, ReadSymbols = false }))
            {
                var refs = module.GetMemberReferences().ToList();
                bool harmonyX = refs.OfType<MethodReference>().Any(m => HarmonyX(m) != null);
                bool entry = refs.OfType<MethodReference>().Any(IsEntryPoint);
                var badTypes = new HashSet<string>(module.GetTypeReferences().Where(Unresolved).Select(t => t.FullName));
                var badMembers = new HashSet<string>(refs.Where(UnresolvedMember).Select(m => m.FullName));
                bool x86 = (module.Attributes & ModuleAttributes.ILOnly) != 0 && (module.Attributes & ModuleAttributes.Required32Bit) != 0;
                if (!harmonyX && !entry && !x86 && badTypes.Count == 0 && badMembers.Count == 0) return null;
                if (x86) { module.Attributes &= ~(ModuleAttributes.Required32Bit | ModuleAttributes.Preferred32Bit); module.Architecture = TargetArchitecture.I386; }

                MethodReference patch = null, patchAll = null, entryPoint = null, skipped = null;
                Func<string, MethodReference> helper = n => module.ImportReference(typeof(ModCompatCalls).GetMethod(n));
                int calls = 0; var stubbed = new List<string>();
                foreach (var type in module.GetTypes())
                    foreach (var method in type.Methods.Where(m => m.HasBody))
                    {
                        var il = method.Body.Instructions;
                        bool bad = method.Body.Variables.Any(v => badTypes.Contains(v.VariableType.FullName));
                        foreach (var ins in il)
                        {
                            var mr = ins.Operand as MethodReference;
                            if (mr != null)
                            {
                                var x = HarmonyX(mr);
                                if (x != null) { ins.OpCode = OpCodes.Call; ins.Operand = x == "HarmonyPatch" ? (patch = patch ?? helper(x)) : (patchAll = patchAll ?? helper(x)); calls++; continue; }
                                if (IsEntryPoint(mr)) { ins.OpCode = OpCodes.Call; ins.Operand = entryPoint = entryPoint ?? helper("EntryPoint"); calls++; continue; }
                                if (badMembers.Contains(mr.FullName)) bad = true;
                            }
                            var fr = ins.Operand as FieldReference;
                            if (fr != null && badMembers.Contains(fr.FullName)) bad = true;
                            var tr = ins.Operand as TypeReference;
                            if (tr != null && badTypes.Contains(tr.FullName)) bad = true;
                        }
                        if (!bad) continue;
                        // Not compilable on .NET 10: a log line and a default return instead.
                        string name = type.FullName + "." + method.Name;
                        stubbed.Add(name);
                        var body = method.Body;
                        body.Instructions.Clear(); body.ExceptionHandlers.Clear(); body.Variables.Clear();
                        var p = body.GetILProcessor();
                        p.Emit(OpCodes.Ldstr, mod.Id + ": " + name);
                        p.Emit(OpCodes.Call, skipped = skipped ?? helper("Skipped"));
                        foreach (var par in method.Parameters.Where(x => x.IsOut))
                        {
                            p.Emit(OpCodes.Ldarg, par);
                            p.Emit(OpCodes.Initobj, ((ByReferenceType)par.ParameterType).ElementType);
                        }
                        var ret = method.ReturnType;
                        if (ret.FullName != "System.Void")
                        {
                            if (ret.IsValueType || ret.IsGenericParameter)
                            {
                                var v = new VariableDefinition(ret); body.Variables.Add(v); body.InitLocals = true;
                                p.Emit(OpCodes.Ldloca, v); p.Emit(OpCodes.Initobj, ret); p.Emit(OpCodes.Ldloc, v);
                            }
                            else p.Emit(OpCodes.Ldnull);
                        }
                        p.Emit(OpCodes.Ret);
                    }
                lock (mod.LeftOut) foreach (var n in stubbed) if (!mod.LeftOut.Contains(n)) mod.LeftOut.Add(n);
                if (calls == 0 && stubbed.Count == 0 && !x86) return null;
                using (var ms = new MemoryStream())
                {
                    module.Write(ms);
                    Log.Write("mods: " + mod.Id + ": " + Path.GetFileName(dll) + " adapted for Works in " + (int)watch.ElapsedMilliseconds + " ms ("
                        + (calls > 0 ? calls + " HarmonyX / launcher call" + (calls > 1 ? "s" : "") : "") + (calls > 0 && stubbed.Count > 0 ? "; " : "")
                        + (stubbed.Count > 0 ? "left out, .NET Framework only: " + string.Join(", ", stubbed.ToArray()) : "") + (x86 ? (calls > 0 || stubbed.Count > 0 ? "; " : "") + "32-bit only flag cleared" : "") + ")");
                    return ms.ToArray();
                }
            }
        }

        // What the DLL uses from Harmony or BepInEx that Works can't answer (after the rewrites above), for ModCheck: the
        // mod isn't loaded, with these named.
        internal static List<string> Unsupported(ModuleDefinition module)
        {
            var missing = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var m in module.GetMemberReferences())
            {
                var owner = m.DeclaringType;
                if (owner == null) continue;
                var top = owner.GetElementType(); while (top.DeclaringType != null) top = top.DeclaringType;
                var scope = top.Scope as AssemblyNameReference;
                if (scope == null || !Checked(scope.Name)) continue;
                var mr = m as MethodReference;
                if (mr != null && (HarmonyX(mr) != null)) continue;
                object def = null;
                try { def = mr != null ? (object)mr.Resolve() : m is FieldReference ? ((FieldReference)m).Resolve() : null; } catch { }
                if (def == null) missing.Add(scope.Name + ": " + owner.Name + "." + m.Name);
            }
            foreach (var t in module.GetTypeReferences())
            {
                var scope = t.Scope as AssemblyNameReference;
                if (scope == null || !Checked(scope.Name)) continue;
                TypeDefinition def = null;
                try { def = t.Resolve(); } catch { }
                if (def == null) missing.Add(scope.Name + ": " + t.FullName);
            }
            return missing.ToList();
        }
    }

    // What Cecil sees when it resolves a mod's references (ModCheck, ModCompat, ForeignMods): what the runtime loads for
    // it (ModCode.Resolve, the launcher's Default.Resolving). Works' own Harmony, Mono.Cecil, FNA, game and stand-in for
    // BepInEx (bepinex\) for those names; then .NET 10's folders, Works' folder and xna\, the mod's folder and its lib\,
    // and last the game folder. Never the working directory, never a .NET Framework GAC (Cecil's DefaultAssemblyResolver
    // does both: different answers on Windows than under Proton), and never the game folder's copy of BepInEx, HarmonyX,
    // MonoMod or SemanticVersioning (a BepInEx pack puts them beside underrail.exe; Works doesn't run them, so a plugin
    // using something only they have is named by ModCompat.Unsupported instead of failing in play).
    sealed class ModResolver : IAssemblyResolver
    {
        readonly List<string> dirs;
        readonly string modFolder, modLib;
        readonly Dictionary<string, AssemblyDefinition> cache = new Dictionary<string, AssemblyDefinition>(StringComparer.OrdinalIgnoreCase);

        // modFolder: the mod's folder (its libraries, its lib\ folder); null: none.
        public ModResolver(string modFolder)
        {
            dirs = Dirs(modFolder).ToList();
            this.modFolder = modFolder ?? ""; modLib = modFolder == null ? "" : Path.Combine(modFolder, "lib");
        }

        internal static IEnumerable<string> Dirs(string modFolder)
        {
            var list = new List<string> { Path.GetDirectoryName(typeof(object).Assembly.Location) };
            try { list.Add(Path.GetDirectoryName(typeof(System.Windows.Forms.Form).Assembly.Location)); } catch { }
            list.Add(WorksHome.Folder); list.Add(Path.Combine(WorksHome.Folder, "xna"));
            if (modFolder != null) { list.Add(modFolder); list.Add(Path.Combine(modFolder, "lib")); }
            list.Add(AppDomain.CurrentDomain.BaseDirectory);
            return list.Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d)).Distinct(StringComparer.OrdinalIgnoreCase);
        }

        // Names only Works answers (null: none), whatever a folder holds.
        static string Fixed(string name)
        {
            Func<Assembly, string> at = a => { try { return a.Location; } catch { return null; } };
            if (name.Equals("0Harmony", StringComparison.OrdinalIgnoreCase)) return at(typeof(HarmonyLib.Harmony).Assembly);
            if (name.Equals("Mono.Cecil", StringComparison.OrdinalIgnoreCase)) return at(typeof(ModuleDefinition).Assembly);
            if (name.Equals("UnderRailWorks", StringComparison.OrdinalIgnoreCase)) return at(typeof(ModResolver).Assembly);
            if (name.Equals("FNA", StringComparison.OrdinalIgnoreCase)) return at(typeof(Microsoft.Xna.Framework.Vector2).Assembly);
            if (name.Equals("underrail", StringComparison.OrdinalIgnoreCase) || name.Equals("UnderRail.Game", StringComparison.OrdinalIgnoreCase)) return at(typeof(tb).Assembly);
            if (name.Equals("BepInEx.Core", StringComparison.OrdinalIgnoreCase) || name.Equals("BepInEx.NET.Common", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(WorksHome.Folder, "bepinex", (name.Equals("BepInEx.Core", StringComparison.OrdinalIgnoreCase) ? "BepInEx.Core" : "BepInEx.NET.Common") + ".dll");
            if (name.StartsWith("Microsoft.Xna.Framework", StringComparison.OrdinalIgnoreCase))
            {
                var facade = Path.Combine(WorksHome.Folder, "xna", name + ".dll");
                return File.Exists(facade) ? facade : at(typeof(Microsoft.Xna.Framework.Vector2).Assembly);
            }
            return null;
        }
        // A BepInEx install's own libraries: taken only from the mod's own folders (a mod that ships one gets it, as
        // ModCode loads it), never from Works' or the game folder (a BepInEx pack's copies, which Works doesn't run).
        internal static bool NotFromFolders(string name)
        {
            return name.StartsWith("BepInEx", StringComparison.OrdinalIgnoreCase) || name.StartsWith("MonoMod", StringComparison.OrdinalIgnoreCase)
                || name.Equals("0Harmony", StringComparison.OrdinalIgnoreCase) || name.Equals("SemanticVersioning", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Mono.Cecil", StringComparison.OrdinalIgnoreCase);
        }

        public AssemblyDefinition Resolve(AssemblyNameReference name) { return Resolve(name, new ReaderParameters()); }
        // null: not found (Cecil then treats the reference as unresolved).
        public AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
        {
            if (name == null) return null;
            AssemblyDefinition a;
            if (cache.TryGetValue(name.Name, out a)) return a;
            string file = Fixed(name.Name);
            if (file == null)
                foreach (var d in dirs)
                {
                    if (NotFromFolders(name.Name) && !d.Equals(modFolder, StringComparison.OrdinalIgnoreCase) && !d.Equals(modLib, StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (var ext in new[] { ".dll", ".exe" })
                    {
                        var f = Path.Combine(d, name.Name + ext);
                        if (File.Exists(f)) { file = f; break; }
                    }
                    if (file != null) break;
                }
            a = null;
            if (file != null && File.Exists(file))
                try { a = AssemblyDefinition.ReadAssembly(file, new ReaderParameters { AssemblyResolver = this, ReadingMode = ReadingMode.Deferred }); }
                catch (BadImageFormatException) { }
            return cache[name.Name] = a;
        }

        public void Dispose()
        {
            foreach (var a in cache.Values) if (a != null) a.Dispose();
            cache.Clear();
        }
    }
}
