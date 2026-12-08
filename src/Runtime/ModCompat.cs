// UnderRailWorks: mods built for the stock game (BepInEx plugins, launcher mods, Harmony mods made against HarmonyX)
// run unchanged on Works' .NET 10 and Harmony. Before such a DLL loads, Cecil rewrites a few calls in memory (the file
// is never changed):
// - HarmonyX's own members that Works' Harmony (Lib.Harmony) lacks and that have an exact equivalent there:
//   Harmony.Patch(..., ilmanipulator), PatchAll(Type), CreateAndPatchAll(Type/Assembly, id), UnpatchSelf, UnpatchID,
//   CodeMatcher.MatchForward/MatchBack(useEnd, ...), SearchBack, Transpilers.EmitDelegate, to ModCompatCalls (same
//   effect; an ILManipulator patch is skipped with a log line). The rest (HarmonyX's static UnpatchAll, ILManipulators,
//   [HarmonyWrapSafe], HarmonyLib.Tools, MonoMod...) refuses the mod by name (Unsupported, ModCheck).
// - Assembly.EntryPoint: a launcher mod (an exe that loads underrail.exe, patches it and calls its entry point) asks
//   for the game's entry point after patching; the game is already running under Works, so it gets a method that only
//   logs (ModCompatCalls.EntryPoint).
// - Assembly.Location / CodeBase in a mod made for the stock game (a BepInEx plugin, a launcher), loaded from memory
//   (any of these changes): the DLL's own file; for the game assembly the game folder's underrail.exe (Works runs it from UnderRailWorks.cache), so
//   a mod finds the files beside it as on the stock game (ModCompatCalls.Location). The .pdb is kept when portable.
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

        public static void HarmonyUnpatchSelf(HarmonyLib.Harmony harmony) { harmony.UnpatchAll(harmony.Id); }
        public static void HarmonyUnpatchID(string harmonyID)
        {
            // (Lib.Harmony's UnpatchAll(null) would unpatch everyone's: HarmonyX refuses an empty id, so does this.)
            if (string.IsNullOrEmpty(harmonyID)) throw new ArgumentNullException("harmonyID", "UnpatchID was called with a null or empty harmonyID.");
            new HarmonyLib.Harmony("UnderRailWorks.compat").UnpatchAll(harmonyID);
        }
        public static HarmonyLib.Harmony HarmonyCreateAndPatchAll(Type type, string harmonyInstanceId)
        {
            var harmony = new HarmonyLib.Harmony(harmonyInstanceId ?? "harmony-auto-" + Guid.NewGuid());
            HarmonyPatchAll(harmony, type);
            return harmony;
        }
        public static HarmonyLib.Harmony HarmonyCreateAndPatchAllAssembly(Assembly assembly, string harmonyInstanceId)
        {
            var harmony = new HarmonyLib.Harmony(harmonyInstanceId ?? "harmony-auto-" + Guid.NewGuid());
            harmony.PatchAll(assembly);
            return harmony;
        }
        // HarmonyX's CodeMatcher.MatchForward/MatchBack(useEnd, ...) and SearchBack are its own MatchStart/End* and
        // SearchBackwards, which Lib.Harmony has.
        public static HarmonyLib.CodeMatcher MatcherMatchForward(HarmonyLib.CodeMatcher matcher, bool useEnd, HarmonyLib.CodeMatch[] matches) { return useEnd ? matcher.MatchEndForward(matches) : matcher.MatchStartForward(matches); }
        public static HarmonyLib.CodeMatcher MatcherMatchBack(HarmonyLib.CodeMatcher matcher, bool useEnd, HarmonyLib.CodeMatch[] matches) { return useEnd ? matcher.MatchEndBackwards(matches) : matcher.MatchStartBackwards(matches); }
        public static HarmonyLib.CodeMatcher MatcherSearchBack(HarmonyLib.CodeMatcher matcher, Func<HarmonyLib.CodeInstruction, bool> predicate) { return matcher.SearchBackwards(predicate); }
        // HarmonyX's Transpilers.EmitDelegate: Lib.Harmony's CodeInstruction.CallClosure (one instruction calling the
        // delegate with what is on the stack).
        public static HarmonyLib.CodeInstruction EmitDelegate<T>(T action)
        {
            try { return (HarmonyLib.CodeInstruction)typeof(HarmonyLib.CodeInstruction).GetMethod("CallClosure").MakeGenericMethod(typeof(T)).Invoke(null, new object[] { action }); }
            catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
        }

        public static MethodInfo EntryPoint(Assembly assembly)
        {
            if (assembly != null && assembly == typeof(tb).Assembly) return typeof(ModCompatCalls).GetMethod("GameRunning");
            return assembly == null ? null : assembly.EntryPoint;
        }
        public static void GameRunning(string[] args) { Log.Write("mods: a launcher mod started the game: Works runs it already"); }

        // Assembly.Location / CodeBase: a mod's DLL loaded from memory (adapted here, or reloadable) has none, and the game
        // runs from UnderRailWorks.cache; a mod made for the stock game looks for files beside them. The DLL's own file,
        // and the game folder's underrail.exe for the game, as on the stock game.
        public static string Location(Assembly assembly)
        {
            if (assembly == null) throw new NullReferenceException();
            if (assembly == typeof(tb).Assembly) return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "underrail.exe");
            return ModCode.FileOf(assembly) ?? assembly.Location;
        }
#pragma warning disable 618
        public static string CodeBase(Assembly assembly)
        {
            if (assembly == null) throw new NullReferenceException();
            var file = assembly == typeof(tb).Assembly || ModCode.FileOf(assembly) != null ? Location(assembly) : null;
            return file != null ? new Uri(file).AbsoluteUri : assembly.CodeBase;
        }
#pragma warning restore 618

        // A left-out method that can't return quietly (ModCompat.Rewrite): what it throws.
        public static Exception CantRun(string method)
        {
            Log.Warn("mods: " + method + " uses parts of .NET Framework that .NET 10 doesn't have and was left out: it can't run");
            return new PlatformNotSupportedException(method + " uses parts of .NET Framework that .NET 10 doesn't have (left out by UnderRailWorks)");
        }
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

        static bool InHarmony(TypeReference t, string name) { var s = t == null ? null : t.Scope as AssemblyNameReference; return s != null && s.Name == "0Harmony" && t.FullName == name; }
        // The HarmonyX-only call this is (the ModCompatCalls method that does the same with Lib.Harmony), or null. Only
        // exact equivalents: HarmonyX's static UnpatchAll() (every patch of everyone, Works' too), ILManipulators,
        // CreateClassProcessor(Type, bool), [HarmonyWrapSafe] and the like have none, and ModCheck names them.
        static string HarmonyX(MethodReference m)
        {
            var t = m.DeclaringType;
            if (t == null) return null;
            int n = m.Parameters.Count;
            Func<int, string> par = i => m.Parameters[i].ParameterType.FullName;
            if (InHarmony(t, "HarmonyLib.Harmony"))
            {
                if (m.HasThis)
                {
                    if (m.Name == "Patch" && n == 6) return "HarmonyPatch";
                    if (m.Name == "PatchAll" && n == 1 && par(0) == "System.Type") return "HarmonyPatchAll";
                    if (m.Name == "UnpatchSelf" && n == 0) return "HarmonyUnpatchSelf";
                    return null;
                }
                if (m.Name == "CreateAndPatchAll" && n == 2 && par(1) == "System.String")
                    return par(0) == "System.Type" ? "HarmonyCreateAndPatchAll" : par(0) == "System.Reflection.Assembly" ? "HarmonyCreateAndPatchAllAssembly" : null;
                if (m.Name == "UnpatchID" && n == 1 && par(0) == "System.String") return "HarmonyUnpatchID";
                return null;
            }
            if (InHarmony(t, "HarmonyLib.CodeMatcher") && m.HasThis)
            {
                if ((m.Name == "MatchForward" || m.Name == "MatchBack") && n == 2 && par(0) == "System.Boolean") return m.Name == "MatchForward" ? "MatcherMatchForward" : "MatcherMatchBack";
                if (m.Name == "SearchBack" && n == 1) return "MatcherSearchBack";
                return null;
            }
            if (InHarmony(t, "HarmonyLib.Transpilers") && !m.HasThis && m.Name == "EmitDelegate" && n == 1) return "EmitDelegate";
            return null;
        }
        static bool IsEntryPoint(MethodReference m) { return m.Name == "get_EntryPoint" && m.DeclaringType != null && m.DeclaringType.FullName == "System.Reflection.Assembly"; }
        // Assembly.Location / CodeBase: the helper's name, or null.
        static string LocationCall(MethodReference m)
        {
            if (m.DeclaringType == null || m.DeclaringType.FullName != "System.Reflection.Assembly" || !m.HasThis || m.Parameters.Count != 0) return null;
            return m.Name == "get_Location" ? "Location" : m.Name == "get_CodeBase" ? "CodeBase" : null;
        }

        static bool Unresolved(TypeReference t)
        {
            while (t is TypeSpecification) t = ((TypeSpecification)t).ElementType;
            if (t == null || t is GenericParameter) return false;     // (a function pointer has no element type: Bad looks inside it)
            var top = t; while (top.DeclaringType != null) top = top.DeclaringType;
            var scope = top.Scope as AssemblyNameReference;
            if (scope == null || !Framework(scope.Name)) return false;
            try { return t.Resolve() == null; } catch { return true; }
        }
        static bool UnresolvedMember(MemberReference m)
        {
            var owner = m.DeclaringType;
            if (owner == null) return false;
            var top = owner.GetElementType(); while (top != null && top.DeclaringType != null) top = top.DeclaringType;
            var scope = top == null ? null : top.Scope as AssemblyNameReference;
            if (scope == null || !Framework(scope.Name)) return false;
            if (Unresolved(owner)) return true;
            // A multi-dimensional array's Get, Set, Address and constructor are made by the runtime: no assembly defines them.
            if (owner is ArrayType) return false;
            var mr = m as MethodReference;
            if (mr != null && (Unresolved(mr.ReturnType) || mr.Parameters.Any(p => Unresolved(p.ParameterType)))) return true;
            try { var def = mr != null ? (IMemberDefinition)mr.Resolve() : m is FieldReference ? ((FieldReference)m).Resolve() : null; return def == null; }
            catch { return true; }
        }
        // A type that names one of the missing ones anywhere: itself, an array/pointer/by-ref of it, a generic argument
        // (List<AppDomainManager>), a function pointer's signature.
        static bool Bad(TypeReference t, HashSet<string> badTypes, int depth = 0)
        {
            if (t == null || depth > 32 || t is GenericParameter) return false;
            var gi = t as GenericInstanceType;
            if (gi != null) return Bad(gi.ElementType, badTypes, depth + 1) || gi.GenericArguments.Any(x => Bad(x, badTypes, depth + 1));
            var fp = t as FunctionPointerType;
            if (fp != null) return Bad(fp.ReturnType, badTypes, depth + 1) || fp.Parameters.Any(x => Bad(x.ParameterType, badTypes, depth + 1));
            var spec = t as TypeSpecification;
            if (spec != null) return Bad(spec.ElementType, badTypes, depth + 1);
            return badTypes.Contains(t.FullName);
        }
        // A member reference .NET 10 can't bind: missing itself (badMembers: MemberRefs), on a missing type, or a generic
        // method instantiated with one.
        static bool BadMember(MemberReference m, HashSet<string> badTypes, HashSet<string> badMembers)
        {
            var gm = m as GenericInstanceMethod;
            if (gm != null) return BadMember(gm.ElementMethod, badTypes, badMembers) || gm.GenericArguments.Any(x => Bad(x, badTypes));
            return badMembers.Contains(m.FullName) || Bad(m.DeclaringType, badTypes);
        }
        // A compiler-made async or iterator method's body (MoveNext of its state machine class).
        static bool StateMachine(MethodDefinition m)
        {
            if (m.Name != "MoveNext" || m.HasParameters) return false;
            var t = m.DeclaringType;
            return t.Name.StartsWith("<", StringComparison.Ordinal) && t.Interfaces.Any(i => i.InterfaceType.FullName == "System.Runtime.CompilerServices.IAsyncStateMachine"
                || i.InterfaceType.FullName == "System.Collections.IEnumerator");
        }

        internal sealed class Adapted { public byte[] Dll, Pdb; }
        // The DLL rewritten (see the top) with its portable .pdb when it has one, or null: nothing to change (it loads as
        // it is). fromMemory: it is loaded from memory anyway.
        internal static Adapted Rewrite(ModInfo mod, string dll, bool fromMemory)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var pdb = Path.ChangeExtension(dll, ".pdb");
            bool symbols = false;
            try { using (var f = File.OpenRead(pdb)) { var magic = new byte[4]; symbols = f.Read(magic, 0, 4) == 4 && magic[0] == 'B' && magic[1] == 'S' && magic[2] == 'J' && magic[3] == 'B'; } } catch { }
            using (var resolver = new ModResolver(Path.GetDirectoryName(dll)))
            using (var module = Read(dll, resolver, ref symbols))
            {
                var refs = module.GetMemberReferences().ToList();
                bool harmonyX = refs.OfType<MethodReference>().Any(m => HarmonyX(m) != null);
                // (Only stock-game mods: a launcher mod starting the game; a Works mod reading the game's EntryPoint gets the real one.)
                bool entry = mod.Foreign != null && refs.OfType<MethodReference>().Any(IsEntryPoint);
                // (Only mods made for the stock game: a Works mod's Location from memory stays empty, as docs/FromBepInEx.md
                // says; it has ModInfo.Folder.)
                bool location = mod.Foreign != null && refs.OfType<MethodReference>().Any(m => LocationCall(m) != null);
                var badTypes = new HashSet<string>(module.GetTypeReferences().Where(Unresolved).Select(t => t.FullName));
                var badMembers = new HashSet<string>(refs.Where(UnresolvedMember).Select(m => m.FullName));
                bool x86 = (module.Attributes & ModuleAttributes.ILOnly) != 0 && (module.Attributes & ModuleAttributes.Required32Bit) != 0;
                // Location alone is reason enough for a stock-game mod: the game assembly's Location is Works' cache copy
                // (UnderRail.Game.exe), not the game folder's underrail.exe such a mod expects.
                if (!harmonyX && !entry && !x86 && badTypes.Count == 0 && badMembers.Count == 0 && !location) return null;
                if (x86) { module.Attributes &= ~(ModuleAttributes.Required32Bit | ModuleAttributes.Preferred32Bit); module.Architecture = TargetArchitecture.I386; }

                var mapped = new Dictionary<string, MethodReference>();
                MethodReference entryPoint = null, skipped = null, cantRun = null, loc = null, codeBase = null;
                Func<string, MethodReference> helper = n => module.ImportReference(typeof(ModCompatCalls).GetMethod(n));
                int calls = 0, locations = 0; var stubbed = new List<string>(); var broken = new List<string>();
                foreach (var type in module.GetTypes())
                {
                    // A class whose own shape names a missing type (a field's type, its base class, an interface) can't
                    // load at all: nothing to stub, the mod is told it probably won't work.
                    try
                    {
                        if (badTypes.Count > 0 && (Bad(type.BaseType, badTypes) || type.Interfaces.Any(i => Bad(i.InterfaceType, badTypes)) || type.Fields.Any(f => Bad(f.FieldType, badTypes))))
                            broken.Add(type.FullName + " (the class can't load)");
                    }
                    catch (Exception ex) { Log.Warn("mods: " + mod.Id + ": " + type.FullName + " couldn't be checked: " + ex.Message); }
                    foreach (var method in type.Methods.Where(m => m.HasBody))
                        try
                        {
                            var body = method.Body;
                            bool sig = Bad(method.ReturnType, badTypes) || method.Parameters.Any(x => Bad(x.ParameterType, badTypes));
                            bool bad = sig || body.Variables.Any(v => Bad(v.VariableType, badTypes)) || body.ExceptionHandlers.Any(h => Bad(h.CatchType, badTypes));
                            foreach (var ins in body.Instructions)
                            {
                                var mr = ins.Operand as MethodReference;
                                bool isCall = ins.OpCode.Code == Code.Call || ins.OpCode.Code == Code.Callvirt;
                                if (mr != null && isCall)
                                {
                                    var x = HarmonyX(mr);
                                    if (x != null)
                                    {
                                        MethodReference to;
                                        if (!mapped.TryGetValue(x, out to)) mapped[x] = to = helper(x);
                                        var gm = mr as GenericInstanceMethod;
                                        if (gm != null) { var g = new GenericInstanceMethod(to); foreach (var arg in gm.GenericArguments) g.GenericArguments.Add(arg); ins.Operand = g; }
                                        else ins.Operand = to;
                                        ins.OpCode = OpCodes.Call; calls++; continue;
                                    }
                                    if (entry && IsEntryPoint(mr)) { ins.OpCode = OpCodes.Call; ins.Operand = entryPoint = entryPoint ?? helper("EntryPoint"); calls++; continue; }
                                    var l = mod.Foreign != null ? LocationCall(mr) : null;
                                    if (l != null) { ins.OpCode = OpCodes.Call; ins.Operand = l == "Location" ? (loc = loc ?? helper(l)) : (codeBase = codeBase ?? helper(l)); locations++; continue; }
                                }
                                var member = ins.Operand as MemberReference;
                                if (member is MethodReference || member is FieldReference) { if (BadMember(member, badTypes, badMembers)) bad = true; }
                                else if (member is TypeReference && Bad((TypeReference)member, badTypes)) bad = true;
                            }
                            if (!bad) continue;
                            string name = type.FullName + "." + method.Name;
                            body.Instructions.Clear(); body.ExceptionHandlers.Clear(); body.Variables.Clear();
                            var p = body.GetILProcessor();
                            p.Emit(OpCodes.Ldstr, mod.Id + ": " + name);
                            // A constructor (the object or the class would be left half set up), an async or iterator method
                            // (an await that never ends, an empty sequence) or a method whose own signature is missing can't
                            // be skipped quietly: it throws, and the mod is told it probably won't work.
                            if (method.IsConstructor || StateMachine(method) || sig)
                            {
                                broken.Add(name + (method.IsConstructor ? (method.IsStatic ? " (the class's set-up)" : " (a constructor)") : sig ? "" : " (an async or iterator method)"));
                                p.Emit(OpCodes.Call, cantRun = cantRun ?? helper("CantRun"));
                                p.Emit(OpCodes.Throw);
                                continue;
                            }
                            // Else: a log line and a default return, so the rest of the mod runs.
                            stubbed.Add(name);
                            p.Emit(OpCodes.Call, skipped = skipped ?? helper("Skipped"));
                            foreach (var par in method.Parameters.Where(x => x.IsOut))
                            {
                                var byRef = par.ParameterType as ByReferenceType;
                                if (byRef == null) continue;     // [Out] without by-ref (an [Out] byte[]): nothing to set
                                p.Emit(OpCodes.Ldarg, par);
                                p.Emit(OpCodes.Initobj, byRef.ElementType);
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
                        catch (Exception ex) { Log.Warn("mods: " + mod.Id + ": " + type.FullName + "." + method.Name + " couldn't be checked for .NET Framework-only code (" + ex.Message + "): kept as it is"); }
                }
                lock (mod.LeftOut) foreach (var n in stubbed) if (!mod.LeftOut.Contains(n)) mod.LeftOut.Add(n);
                lock (mod.CantRun) foreach (var n in broken) if (!mod.CantRun.Contains(n)) mod.CantRun.Add(n);
                if (calls == 0 && stubbed.Count == 0 && !x86 && broken.Count(b => !b.EndsWith("(the class can't load)")) == 0 && locations == 0) return null;
                using (var ms = new MemoryStream())
                using (var ps = symbols ? new MemoryStream() : null)
                {
                    if (symbols) module.Write(ms, new WriterParameters { WriteSymbols = true, SymbolWriterProvider = new PortablePdbWriterProvider(), SymbolStream = ps });
                    else module.Write(ms);
                    var said = new List<string>();
                    if (calls > 0) said.Add(calls + " HarmonyX / launcher call" + (calls > 1 ? "s" : ""));
                    if (stubbed.Count > 0) said.Add("left out, .NET Framework only: " + string.Join(", ", stubbed.ToArray()));
                    if (broken.Count > 0) said.Add("can't run on .NET 10 (the mod probably won't work): " + string.Join(", ", broken.ToArray()));
                    if (locations > 0) said.Add(locations + " Assembly.Location call" + (locations > 1 ? "s" : "") + " answered with the file");
                    if (x86) said.Add("32-bit only flag cleared");
                    Log.Write("mods: " + mod.Id + ": " + Path.GetFileName(dll) + " adapted for Works in " + (int)watch.ElapsedMilliseconds + " ms (" + string.Join("; ", said.ToArray()) + ")");
                    return new Adapted { Dll = ms.ToArray(), Pdb = ps != null && ps.Length > 0 ? ps.ToArray() : null };
                }
            }
        }
        // With its portable .pdb (line numbers in stack traces) when that reads; without when not.
        static ModuleDefinition Read(string dll, IAssemblyResolver resolver, ref bool symbols)
        {
            if (symbols)
                try { return ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Deferred, ReadSymbols = true, SymbolReaderProvider = new PortablePdbReaderProvider() }); }
                catch (Exception) { symbols = false; }
            return ModuleDefinition.ReadModule(dll, new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Deferred, ReadSymbols = false });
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
