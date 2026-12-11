// UnderRailWorks.Patching.dll: the Cecil patching of the game, a library the launcher loads (src/Launcher; no
// program of its own: installing is copying files, docs/internal/install-method.md). Works starts from the start files
// next to the game's own, untouched underrail.exe (underrail.exe.config + UnderRailWorks.Start.dll on Windows,
// mscoree.dll under Wine/Proton: src/Start), which run the launcher in the UnderRailWorks folder; the launcher builds the
// patched game into UnderRailWorks\UnderRailWorks.cache at the first start and whenever the game or Works changed
// (EnsureCache). The game folder itself is never written.
//
// The game folder of an install (the release zip has the same layout, to extract into the game folder):
//   underrail.exe            the original game, as Steam keeps it
//   underrail.exe.config, UnderRailWorks.Start.dll, mscoree.dll   the start files: start UnderRailWorks\UnderRailLauncher.exe,
//                            which runs UnderRail.Game.exe on .NET 10 from UnderRailWorks\dotnet\. They must be beside
//                            underrail.exe: .NET Framework reads the exe's .config there and loads the app-domain
//                            manager from the exe's folder; Wine loads the game folder's mscoree.dll.
//   Mods\                    the mods (mods.ini: which are switched on), the player's to fill
//   UnderRailWorks\          everything else of Works': UnderRailWorks.dll, the launcher and dotnet\, this library and
//                            Mono.Cecil.dll, FNA.dll, x64\, xna\ (XNA 4.0 facades), NVorbis.dll, 0Harmony.dll, UnderrailSteamHost.exe (the 32-bit
//                            Steam/GOG helper: here, away from the stand-in mscoree.dll, which Wine would give it too),
//                            the name map, README/licences; and what Works writes: the logs, config\ (UnderRailWorks.ini
//                            and mods' settings), UnderRailWorks.cache\ (the patched game, the game's sfmlnet-*.dll with
//                            the 32-bit flag cleared, Works' own 0Harmony.dll and Mono.Cecil.dll (KeepLibraries), stamp.txt)
// A mod manager keeps the UnderRailWorks folder in its profile instead (--works-root) and copies the start files in.
// Uninstalling is deleting the three start files and the UnderRailWorks folder.
//
// Patches:
//   the Game subclass's constructor (enu, created first in Main) -> FrameRate.Apply, WindowIcon.Apply
//   Main -> FixStartup.Run(version) (DLL version check, DPI awareness on Windows, the engine fixes' hooks, mods)
//   the 64-bit mode (Patch64): XNA -> FNA, SFML music, Steam and GOG calls, the WinForms window
//   the game's gzip readers (eoq) -> FrameworkGZip.Open (FrameworkGzip: .NET Framework's end-of-member behaviour)
// Every other hook (the engine fixes: resolution, dropdowns, interface scale and insets, zoom, the world drawing
// points, the Options tab, save screenshots; each switched by UnderRailWorks.ini at run time) is a Harmony patch made
// at the start (src/Runtime/EngineFixHooks.cs, which has why these few stay here and the measurement that small
// methods are safe to patch there).
// Then the mods' preloader patchers (ModPatchers.cs), and the write keeps every stock metadata token (Tokens.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static partial class Patcher
{
    const string Exe = "underrail.exe", Game = "UnderRail.Game.exe", Runtime = "UnderRailWorks.dll", Library = "UnderRailWorks.Patching.dll";
    // The runtimes of UnderRailFixes (which patched underrail.exe in place): such an exe can't be patched (FixesInstalled).
    static readonly string[] FixesRuntimes = { "UnderrailFix", "UnderrailFix64" };

    static string Version(ModuleDefinition fix)
    {
        return (string)fix.GetType("FixVersion").Fields.Single(f => f.Name == "Value").Constant;
    }

    // UnderRailFixes (the display fixes Works grew from, a separate mod) patched underrail.exe in place to call its
    // UnderrailFix.dll. Patching that exe again would stack Works' hooks on its own and reference its DLL, so the build
    // refuses with a message the launcher shows as it is (Launcher.cs, CantPatch): the player uninstalls UnderRailFixes
    // with its own patcher, or has Steam/GOG verify the game files. Read only when the cache is built (the exe changed).
    internal const string FixesMessage = "UnderRailFixes is still installed (it changed underrail.exe): uninstall it first with its own patcher (--uninstall), or verify the game files in Steam (Properties -> Installed Files -> Verify integrity of game files) or GOG Galaxy (Manage installation -> Verify / Repair)";
    static bool FixesInstalled(string exe)
    {
        try
        {
            using (var m = ModuleDefinition.ReadModule(exe, new ReaderParameters { ReadingMode = ReadingMode.Deferred }))
                return m.AssemblyReferences.Any(r => FixesRuntimes.Contains(r.Name));
        }
        catch (BadImageFormatException) { return false; }
    }

    // The 64-bit mode: a 64-bit process on our FNA.dll instead of XNA (Microsoft XNA is 32-bit only), on Windows and under
    // Proton. The game is pointed at FNA (ToFna) and at UnderRailWorks.dll (made by the build, src/Build/Retarget.cs --fna);
    // SFML music and the Steam calls go to managed replacements (Music.cs, SteamBridge.cs); the 32-bit flags are cleared on
    // copies of the game's sfmlnet-*.dll in the cache. FNA's native libraries are in UnderRailWorks\x64\.
    static readonly string[] SfmlNet = { "sfmlnet-audio-2.dll", "sfmlnet-window-2.dll" };

    // Launch-time patching (the launcher calls this by reflection, src/Launcher): the patched game and the game's
    // sfmlnet-*.dll with the 32-bit flag cleared, written into the cache, from the game's own underrail.exe. The game
    // folder isn't touched.
    const string Cache = "UnderRailWorks.cache", StampFile = "stamp.txt";
    // What the patched game is made from: the game's underrail.exe (first: the launcher compares it, SameGame), Works'
    // runtime and this library. The launcher rebuilds the cache when it differs (a game update, a Works update).
    static string Stamp(string dir, string works)
    {
        Func<string, string> md5 = p => { if (!File.Exists(p)) return "-"; using (var h = System.Security.Cryptography.MD5.Create()) using (var f = File.OpenRead(p)) return BitConverter.ToString(h.ComputeHash(f)).Replace("-", ""); };
        return string.Join(" ", new[] { md5(Path.Combine(dir, Exe)), md5(Path.Combine(works, Runtime)), md5(Path.Combine(works, Library)) });
    }
    // Up to date: true; else rebuilt (BuildInto into <works>\UnderRailWorks.cache, then the stamp).
    // works: where Works' files are (<game>\UnderRailWorks, or a mod manager's profile, --works-root); the cache goes there.
    static bool EnsureCache(string dir, string works) { return EnsureCache(dir, works, null); }
    // mods: the Mods folder whose switched-on mods' patchers run (ModPatchers.cs; the launcher passes it, the build's
    // tools don't). Their DLLs are part of the stamp. LastBuildNotes says what happened, for the launcher's log.
    static bool EnsureCache(string dir, string works, string mods)
    {
        LastBuildNotes = new List<string>();
        LastGameVersion = null;
        var patchers = FindModPatchers(mods, works);
        string cache = Path.Combine(works, Cache), stampPath = Path.Combine(cache, StampFile), stamp = Stamp(dir, works) + PatchersStamp(patchers);
        if (File.Exists(Path.Combine(cache, Game)) && File.Exists(stampPath) && File.ReadAllText(stampPath) == stamp) return true;
        BuildInto(dir, works, cache, patchers);
        File.WriteAllText(stampPath, stamp);
        foreach (var p in patchers)
            LastBuildNotes.Add("patcher " + p.Id + " (" + p.Type + "): " + (p.Failed != null ? "failed, left out (the game starts without it, and the mod isn't loaded): " + p.Failed : p.Warning != null ? "ran; warning: " + p.Warning : "ran"));
        if (TokenReport != null) LastBuildNotes.Add("stock metadata tokens not all kept: " + TokenReport);
        return false;
    }

    static void BuildInto(string dir, string works, string outDir, List<ModPatcher> patchers)
    {
        string source = Path.Combine(dir, Exe);
        if (!File.Exists(source)) throw new Exception("no " + Exe + " in " + dir + " (Steam's \"Verify integrity of game files\" puts it back)");
        if (FixesInstalled(source)) throw new Exception(FixesMessage);
        CheckGame(source, Path.Combine(works, Runtime), works);
        Directory.CreateDirectory(outDir);
        WriteSafely(Path.Combine(outDir, Game), Patch(source, Path.Combine(works, Runtime), patchers));
        WritePatchersReport(outDir, patchers);
        foreach (string lib in SfmlNet)
        {
            byte[] b = File.ReadAllBytes(Path.Combine(dir, lib));
            ClearClr32Bit(b);
            File.WriteAllBytes(Path.Combine(outDir, lib), b);
        }
        KeepLibraries(works, outDir);
    }

    // Before anything is built: the game build is one Works supports (GameBuilds: a known exe, or an exe of a supported
    // version), and every game name compiled into UnderRailWorks.dll exists in it (GameRefs). Either failing is "this
    // game version isn't supported (...)": the launcher tells the player (once per game version) and starts the stock game
    // (CantPatch).
    // Tests only (tools/smoketest/unpatchable.sh): UNDERRAILWORKS_TEST_UNPATCHABLE=1 as an exe of a version Works
    // doesn't support, UNDERRAILWORKS_TEST_UNKNOWNBUILD=1 as an exe not in the known list (its version supported),
    // UNDERRAILWORKS_TEST_MISSINGNAME=<name> as an exe lacking that name.
    // The game version CheckGame read from the exe ("1.3.1.2"; its MD5 when the version isn't found), for the launcher:
    // it tells the player once per game version that Works doesn't support it (Launcher.cs, CantPatch).
    internal static string LastGameVersion;
    static void CheckGame(string source, string runtime, string works)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        string md5;
        using (var h = System.Security.Cryptography.MD5.Create()) using (var f = File.OpenRead(source)) md5 = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
        using (var game = ModuleDefinition.ReadModule(source, new ReaderParameters { ReadingMode = ReadingMode.Deferred }))
        {
            string version = GameRefs.VersionOf(game);
            LastGameVersion = version ?? "md5 " + md5;
            var known = new Dictionary<string, string>(GameBuilds.Known, StringComparer.OrdinalIgnoreCase);
            var versions = GameBuilds.Versions.ToList();
            if (Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_UNPATCHABLE") == "1") { known.Clear(); versions = new List<string> { "0.0.0.1" }; }
            if (Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_UNKNOWNBUILD") == "1") known.Clear();
            var verdict = GameBuilds.Decide(md5, version, known, versions);
            if (!verdict.Ok) throw new Exception("this game version isn't supported (" + verdict.Why + ")");
            if (LastBuildNotes != null) LastBuildNotes.Add(verdict.Note);
            if (!File.Exists(runtime)) return;
            int refs;
            var missing = GameRefs.Missing(game, runtime, new[] { works }, out refs);
            var fake = Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_MISSINGNAME");
            if (!string.IsNullOrEmpty(fake)) missing.Add(fake + " (test)");
            if (missing.Count > 0)
            {
                if (LastBuildNotes != null)
                {
                    LastBuildNotes.Add("game names UnderRailWorks.dll uses that " + Path.GetFileName(source) + " doesn't have (" + missing.Count + " of " + refs + "):");
                    foreach (var m in missing) LastBuildNotes.Add("  " + m);
                }
                throw new Exception("this game version isn't supported (" + missing.Count + " of the game's names Works uses are missing: "
                    + string.Join(", ", missing.Take(12).ToArray()) + (missing.Count > 12 ? ", and " + (missing.Count - 12) + " more" : "") + ")");
            }
            if (LastBuildNotes != null) LastBuildNotes.Add("game names: all " + refs + " UnderRailWorks.dll uses resolved in " + Path.GetFileName(source) + " (" + watch.ElapsedMilliseconds + " ms)");
        }
    }

    // Works' copies of the libraries Harmony mods also ship (0Harmony.dll, Mono.Cecil.dll), in the cache, which the
    // launcher searches before the game folder: a mod's zip extracted into the game folder (as many tell players to
    // do) replaces the game folder's copy with its own, often older (VaultVox: Harmony 2.2.2 over Works' 2.4.3, and
    // every Works patch failed). Copied only when at least the version UnderRailWorks.dll was built against, so a
    // copy already replaced isn't taken over; an older one in the cache is then left as it was.
    static readonly string[] SharedLibraries = { "0Harmony", "Mono.Cecil" };
    static void KeepLibraries(string works, string outDir)
    {
        var runtime = Mono.Cecil.ModuleDefinition.ReadModule(Path.Combine(works, Runtime));
        try
        {
            foreach (string name in SharedLibraries)
            {
                var wanted = runtime.AssemblyReferences.FirstOrDefault(r => r.Name == name);
                string from = Path.Combine(works, name + ".dll");
                if (wanted == null || !File.Exists(from)) continue;
                Version have;
                try { have = System.Reflection.AssemblyName.GetAssemblyName(from).Version; } catch { continue; }
                if (have < wanted.Version) { LastBuildNotes?.Add(name + ".dll in " + works + " is " + have + " (another mod's?); Works needs " + wanted.Version + ": reinstall Works to put its own back."); continue; }
                // The launcher runs this library on the cache's copy (loaded, so locked on Windows and under Wine): the
                // same file isn't copied again (measured: every rebuild with a cache already there failed on it).
                string to = Path.Combine(outDir, name + ".dll");
                if (File.Exists(to) && File.ReadAllBytes(to).SequenceEqual(File.ReadAllBytes(from))) continue;
                try { File.Copy(from, to, true); }
                catch (IOException ex) when (File.Exists(to)) { LastBuildNotes?.Add(name + ".dll in the cache is in use (" + ex.Message + "): kept until the next start"); }
            }
        }
        finally { runtime.Dispose(); }
    }

    static bool Same(string a, string b) { return string.Equals(Path.GetFullPath(a).TrimEnd('/', '\\'), Path.GetFullPath(b).TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase); }

    // Via a temporary file, so a failed write never leaves half a file: the temporary file replaces the old one in one
    // step (File.Replace), or is moved into place when there is none.
    static void WriteSafely(string path, byte[] data)
    {
        string temp = path + ".new";
        File.WriteAllBytes(temp, data);
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }

    // Every type reference into an XNA 4.0 assembly now refers to the same type in FNA (FNA has all of XNA's types,
    // with the same names, in one assembly).
    static void ToFna(ModuleDefinition module, AssemblyNameReference fna)
    {
        var reference = module.AssemblyReferences.FirstOrDefault(r => r.Name == fna.Name);
        if (reference == null) { reference = new AssemblyNameReference(fna.Name, fna.Version) { PublicKeyToken = fna.PublicKeyToken, Culture = fna.Culture }; module.AssemblyReferences.Add(reference); }
        foreach (var t in module.GetTypeReferences())
            if (t.Scope is AssemblyNameReference a && a.Name.StartsWith("Microsoft.Xna.Framework")) t.Scope = reference;
        foreach (var r in module.AssemblyReferences.Where(r => r.Name.StartsWith("Microsoft.Xna.Framework")).ToList()) module.AssemblyReferences.Remove(r);
    }

    static byte[] Patch(string exe, string runtime) { return Patch(exe, runtime, new List<ModPatcher>()); }
    // Works' patches, then the mods' patchers; a patcher that fails is left out and the game patched again from the
    // original (so nothing it changed stays).
    static byte[] Patch(string exe, string runtime, List<ModPatcher> patchers)
    {
        while (true)
        {
            byte[] image = PatchOnce(exe, runtime, patchers);
            if (image != null) return image;
        }
    }

    // Null: a patcher failed (marked in patchers): again without it.
    static byte[] PatchOnce(string exe, string runtime, List<ModPatcher> patchers)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(exe));
        if (!Same(Path.GetDirectoryName(exe), Path.GetDirectoryName(runtime))) resolver.AddSearchDirectory(Path.GetDirectoryName(runtime));
        byte[] original = File.ReadAllBytes(exe);
        var asm = AssemblyDefinition.ReadAssembly(new MemoryStream(original), new ReaderParameters { AssemblyResolver = resolver });
        var module = asm.MainModule;
        var stockTokens = StockTokens(module);
        var fix = ModuleDefinition.ReadModule(runtime, new ReaderParameters { AssemblyResolver = resolver });
        Func<string, string, MethodReference> hook = (type, name) => module.ImportReference(RuntimeType(fix, type).Methods.Single(m => m.Name == name));

        // The game object's constructor (enu, the Game subclass): timing, before the loop starts.
        var gameType = module.EntryPoint.Body.Instructions.Where(i => i.OpCode == OpCodes.Newobj).Select(i => ((MethodReference)i.Operand).DeclaringType.Resolve()).First(t => t != null);
        AppendCall(gameType, ".ctor", hook("FrameRate", "Apply"));
        AppendCall(gameType, ".ctor", hook("WindowIcon", "Apply"));     // the window's icon (WindowIcon.cs)

        // FixStartup.Run(version) runs before anything else in Main: version check against the DLL, DPI awareness.
        var main = module.EntryPoint;
        var mainIl = main.Body.GetILProcessor();
        var first = main.Body.Instructions[0];
        mainIl.InsertBefore(first, Instruction.Create(OpCodes.Ldstr, Version(fix)));
        mainIl.InsertBefore(first, Instruction.Create(OpCodes.Call, hook("FixStartup", "Run")));
        // Every other engine-fix hook (resolution, interface scale and zoom, dropdowns, the world drawing points, the
        // Options tab, save screenshots) is a Harmony patch made in FixStartup.Run (src/Runtime/EngineFixHooks.cs, which
        // has the measurement that small methods are safe to patch there).

        Patch64(module, hook, fix);
        FrameworkGzip(module, hook);

        // The mods' preloader patchers (ModPatchers.cs), after Works' own patches.
        var running = patchers.Where(p => p.Failed == null).ToList();
        if (!RunModPatchers(asm, patchers, stockTokens)) return null;
        byte[] image;
        try { image = WriteKeepingTokens(asm, stockTokens); }
        catch (Exception ex)
        {
            if (running.Count == 0) throw;
            // Which one made the game unwritable isn't known: all of them are left out.
            foreach (var p in running) p.Failed = "the patched game couldn't be written after " + string.Join(", ", running.Select(r => r.Id).ToArray()) + " patched it: " + ex.Message;
            return null;
        }
        // Cecil drops IMAGE_FILE_LARGE_ADDRESS_AWARE and friends; keep the original COFF characteristics.
        Array.Copy(original, Coff(original), image, Coff(image), 2);
        return image;
    }

    // Each patch must find exactly what this version of the game has, or nothing is written.
    static void Expect(string what, int found, int expected)
    {
        if (found != expected) throw new Exception("this game version isn't supported (" + what + ": found " + found + ", expected " + expected + ")");
    }

    static void Patch64(ModuleDefinition module, Func<string, string, MethodReference> hook, ModuleDefinition fix)
    {
        // SFML music: every use of an SFML type becomes an object handled by FixMusic.
        var music = new Dictionary<string, string> {
            { ".ctor", "Create" }, { "get_Status", "Status" }, { "set_Loop", "SetLoop" }, { "set_Volume", "SetVolume" },
            { "set_Pitch", "SetPitch" }, { "Play", "Play" }, { "Stop", "Stop" }, { "Dispose", "Dispose" } };
        Func<TypeReference, bool> sfml = t => t != null && t.Scope != null && t.Scope.Name.StartsWith("sfmlnet");
        int calls = 0, steam = 0;
        foreach (var type in module.GetTypes())
        {
            foreach (var f in type.Fields.Where(f => sfml(f.FieldType))) f.FieldType = module.TypeSystem.Object;
            foreach (var m in type.Methods.Where(m => m.HasBody))
            {
                foreach (var v in m.Body.Variables.Where(v => sfml(v.VariableType))) v.VariableType = module.TypeSystem.Object;
                foreach (var i in m.Body.Instructions)
                {
                    var r = i.Operand as MethodReference;
                    if (r == null) continue;
                    if (sfml(r.DeclaringType))
                    {
                        string target;
                        if (!music.TryGetValue(r.Name, out target)) throw new Exception("this game version isn't supported (SFML " + r.DeclaringType.Name + "." + r.Name + ")");
                        i.OpCode = OpCodes.Call; i.Operand = hook("FixMusic", target); calls++;
                    }
                    else if (r.Name.StartsWith("SteamHelper_") && r.DeclaringType.Name == "efl")
                    {
                        i.OpCode = OpCodes.Call; i.Operand = hook("SteamBridge", r.Name.Substring("SteamHelper_".Length)); steam++;
                    }
                }
            }
        }
        Expect("SFML music calls", calls, 10);
        if (steam == 0) throw new Exception("this game version isn't supported (no Steam calls found)");

        // GOG Galaxy (enu creates the Galaxy manager axn when Galaxy.dll is there): GalaxyBridge instead, which runs Galaxy
        // in the 32-bit helper (GalaxyCSharp's natives are 32-bit only).
        var galaxy = module.GetType("enu").Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions
            .Where(i => i.OpCode == OpCodes.Newobj && ((MethodReference)i.Operand).DeclaringType.Name == "axn")).ToList();
        Expect("Galaxy manager", galaxy.Count, 1);
        foreach (var i in galaxy) i.Operand = module.ImportReference(RuntimeType(fix, "GalaxyBridge").Methods.Single(m => m.IsConstructor && !m.IsStatic));

        // tb uses the game window as a WinForms Form: (Form)Control.FromHandle(Window.Handle), then Form members. The
        // handle read is dropped and the GameWindow goes to FnaWindow.Form; the Form members to FnaWindow.
        var tb = module.GetType("tb");
        var formMembers = new Dictionary<string, string> {
            { "set_StartPosition", "SetStartPosition" }, { "get_FormBorderStyle", "GetBorderStyle" }, { "set_FormBorderStyle", "SetBorderStyle" },
            { "get_Location", "GetLocation" }, { "set_Location", "SetLocation" }, { "get_Width", "GetWidth" }, { "get_Height", "GetHeight" } };
        int forms = 0;
        foreach (var m in tb.Methods.Where(m => m.HasBody))
        {
            var lookups = m.Body.Instructions.Where(i => i.Operand is MethodReference r && r.Name == "FromHandle" && r.DeclaringType.FullName == "System.Windows.Forms.Control").ToList();
            if (lookups.Count == 0) continue;
            foreach (var i in lookups)
            {
                var handle = i.Previous;
                var cast = i.Next;
                if (!(handle.Operand is MethodReference h && h.Name == "get_Handle" && h.DeclaringType.Name == "GameWindow") || cast.OpCode != OpCodes.Castclass)
                    throw new Exception("this game version isn't supported (window form in tb." + m.Name + ")");
                handle.OpCode = OpCodes.Nop; handle.Operand = null;
                cast.OpCode = OpCodes.Nop; cast.Operand = null;
                i.OpCode = OpCodes.Call; i.Operand = hook("FnaWindow", "Form");
                forms++;
            }
            foreach (var v in m.Body.Variables.Where(v => v.VariableType.FullName == "System.Windows.Forms.Form")) v.VariableType = module.TypeSystem.Object;
            foreach (var i in m.Body.Instructions)
            {
                var r = i.Operand as MethodReference;
                if (r == null || r.DeclaringType.Namespace != "System.Windows.Forms" || (r.DeclaringType.Name != "Form" && r.DeclaringType.Name != "Control")) continue;
                string target;
                if (!formMembers.TryGetValue(r.Name, out target)) throw new Exception("this game version isn't supported (window Form." + r.Name + " in tb." + m.Name + ")");
                i.OpCode = OpCodes.Call; i.Operand = hook("FnaWindow", target);
            }
        }
        Expect("window form lookups", forms, 4);
        // tb.lg(): the window handle bso passes to ClientToScreen (cursor warps); FNA's is an SDL window, not an HWND.
        var lg = tb.Methods.Single(m => m.Name == "lg" && m.Parameters.Count == 0 && m.ReturnType.MetadataType == MetadataType.IntPtr);
        foreach (var ret in lg.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
            lg.Body.GetILProcessor().InsertBefore(ret, Instruction.Create(OpCodes.Call, hook("FnaWindow", "Hwnd")));

        // Saves name XNA types with the assembly that wrote them; e6e.av3(typeName, assembly, throw) resolves them.
        var resolve = module.GetType("e6e").Methods.Single(m => m.Name == "av3" && m.Parameters.Count == 3 && m.Parameters[0].ParameterType.MetadataType == MetadataType.String);
        var resolveIl = resolve.Body.GetILProcessor();
        var resolveStart = resolve.Body.Instructions[0];
        foreach (var p in resolve.Parameters.Take(2))
        {
            resolveIl.InsertBefore(resolveStart, Instruction.Create(OpCodes.Ldarg, p));
            resolveIl.InsertBefore(resolveStart, Instruction.Create(OpCodes.Call, hook("FnaMode", "SaveTypeName")));
            resolveIl.InsertBefore(resolveStart, Instruction.Create(OpCodes.Starg, p));
        }

        // ...and e6e.av5(type, out typeName, out assembly, bool) names them when saving: written as XNA names (SavedName).
        var name = module.GetType("e6e").Methods.Single(m => m.Name == "av5" && m.Parameters.Count == 4 && m.Parameters[1].ParameterType.IsByReference && m.Parameters[2].ParameterType.IsByReference);
        var nameIl = name.Body.GetILProcessor();
        foreach (var ret in name.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
        {
            // As in AppendCall: the first inserted instruction takes the ret's place, so branches to it run the hook.
            nameIl.InsertAfter(ret, Instruction.Create(OpCodes.Ret));
            nameIl.InsertAfter(ret, Instruction.Create(OpCodes.Call, hook("FnaMode", "SavedName")));
            nameIl.InsertAfter(ret, Instruction.Create(OpCodes.Ldarg_3));
            nameIl.InsertAfter(ret, Instruction.Create(OpCodes.Ldarg_2));
            ret.OpCode = OpCodes.Ldarg_1; ret.Operand = null;
        }

        // be3 (the game's formatter) names types the binder leaves unnamed itself: type.Assembly.FullName, type.FullName.
        var writer = module.GetType("be3").Methods.Single(m => m.HasBody && m.Body.Instructions.Any(i => i.Operand is MethodReference r && r.Name == "BindToName"));
        int assemblies = 0, typeNames = 0;
        foreach (var i in writer.Body.Instructions)
        {
            var r = i.Operand as MethodReference;
            if (r == null) continue;
            if (r.Name == "get_FullName" && r.DeclaringType.FullName == "System.Reflection.Assembly" && i.Previous.Operand is MethodReference g && g.Name == "get_Assembly")
            {
                i.Previous.OpCode = OpCodes.Nop; i.Previous.Operand = null;
                i.OpCode = OpCodes.Call; i.Operand = hook("FnaMode", "WrittenAssembly"); assemblies++;
            }
            else if (r.Name == "get_FullName" && r.DeclaringType.FullName == "System.Type")
            {
                i.OpCode = OpCodes.Call; i.Operand = hook("FnaMode", "WrittenTypeName"); typeNames++;
            }
        }
        Expect("formatter assembly names", assemblies, 1);
        Expect("formatter type names", typeNames, 1);

        module.Attributes &= ~(ModuleAttributes.Required32Bit | ModuleAttributes.Preferred32Bit);
        ToFna(module, fix.AssemblyReferences.Single(r => r.Name == "FNA"));
    }

    // The game's gzip reading (eoq: data files, saves' bulk storage, config.dat) as on .NET Framework: the two
    // new GZipStream(stream, Decompress) become FrameworkGZip.Open (src/Runtime/FrameworkGZip.cs has why: modern .NET
    // reads past the first member into bytes the game leaves after it). eoq's readers are generic methods, which a
    // Harmony patch can't reliably reach (shared generic code), so this is a call-site rewrite here. Writing is left alone.
    static void FrameworkGzip(ModuleDefinition module, Func<string, string, MethodReference> hook)
    {
        int sites = 0;
        foreach (var m in module.GetType("eoq").Methods.Where(m => m.HasBody))
            foreach (var i in m.Body.Instructions)
            {
                var r = i.Operand as MethodReference;
                if (i.OpCode != OpCodes.Newobj || r.DeclaringType.FullName != "System.IO.Compression.GZipStream" || r.Parameters.Count != 2) continue;
                if (i.Previous.OpCode != OpCodes.Ldc_I4_0) continue;     // CompressionMode.Compress (1): writing, left alone
                i.OpCode = OpCodes.Call; i.Operand = hook("FrameworkGZip", "Open"); sites++;
            }
        Expect("gzip readers", sites, 2);
    }

    // COMIMAGE_FLAGS_32BITREQUIRED / 32BITPREFERRED in a .NET PE's CLI header, cleared in place (no rewrite, so a
    // strong-name signature stays byte-identical otherwise; Mono doesn't check it, .NET skips it for full trust).
    static void ClearClr32Bit(byte[] pe)
    {
        int h = BitConverter.ToInt32(pe, 0x3C);
        int dirs = h + 24 + (BitConverter.ToUInt16(pe, h + 24) == 0x10b ? 96 : 112);
        int cliRva = BitConverter.ToInt32(pe, dirs + 14 * 8);
        int sections = BitConverter.ToUInt16(pe, h + 6), table = h + 24 + BitConverter.ToUInt16(pe, h + 20);
        for (int i = 0; i < sections; i++)
        {
            int s = table + i * 40, va = BitConverter.ToInt32(pe, s + 12), size = Math.Max(BitConverter.ToInt32(pe, s + 8), 1), raw = BitConverter.ToInt32(pe, s + 20);
            if (cliRva >= va && cliRva < va + size)
            {
                int flags = cliRva - va + raw + 16;
                Array.Copy(BitConverter.GetBytes(BitConverter.ToInt32(pe, flags) & ~0x20002), 0, pe, flags, 4);
                return;
            }
        }
        throw new Exception("no CLI header");
    }

    static int Coff(byte[] pe) { return BitConverter.ToInt32(pe, 0x3C) + 4 + 18; }

    // The runtime's types the patch calls: Works' plumbing is in UnderRailWorks.Internal (FixStartup and FixVersion
    // stay global: older patched exes call FixStartup.Run by that name).
    static TypeDefinition RuntimeType(ModuleDefinition fix, string name)
    {
        return fix.GetType(name) ?? fix.GetType("UnderRailWorks.Internal." + name) ?? fix.GetType("UnderRailWorks." + name);
    }

    // Calls hook(this) just before every return of type.name(), the instance void method without parameters.
    static void AppendCall(TypeDefinition type, string name, MethodReference hook)
    {
        var method = type.Methods.Single(m => m.Name == name && m.Parameters.Count == 0 && m.ReturnType.MetadataType == MetadataType.Void && !m.IsStatic);
        var il = method.Body.GetILProcessor();
        foreach (var ret in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
        {
            // Branches into the old ret now land on the inserted call, since it takes the ret's place.
            il.InsertAfter(ret, Instruction.Create(OpCodes.Ret));
            il.InsertAfter(ret, Instruction.Create(OpCodes.Call, hook));
            ret.OpCode = OpCodes.Ldarg_0; ret.Operand = null;
        }
    }
}
