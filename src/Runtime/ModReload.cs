// UnderRailWorks: reloading a mod's code while the game runs (for modders: change the code, build, see it in game).
//   works.reload <mod id>      the mod's DLL(s) loaded again now
//   works.reload code          every mod whose DLL changed since it was loaded
//   HotReload=1 in UnderRailWorks.ini: changed DLLs are reloaded by themselves (checked every second), and mods load
//   into collectible load contexts from the start, so an old version's memory can be freed.
// A reload: the mod's Unload() (WorksMod), then everything Works knows it registered goes (hook handlers, Harmony
// patches, console commands, area triggers, loot and store rules, dialog patches, interface it added, its windows, HUD
// parts, new-game options, its settings page, provided API, abilities, skills, recipes), the new DLL is loaded from
// memory (the file stays free for the next build) in its own collectible AssemblyLoadContext, Load() and PostLoad()
// run, and a running game catches it up: its GameStarted, ZoneLoaded and Hud.Created handlers run once.
// Kept: its save data, settings and key bindings (same ids), and what the game itself already holds: feats (redefined
// texts apply, the type is the first load's), item edits already applied to loaded definitions (new edits apply to
// definitions loaded later), placed characters (re-placed with the new code by id), zones, sounds and pictures (by id).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnderRailWorks.Internal
{
    // A registry that keeps its entries by mod (hooks): what a reload removes.
    interface IModOwned { void RemoveOwner(string mod); }

    static class ModScope
    {
        // The mod whose code is running now (its Load, a hook handler, a command): what it adds to the interface is its own.
        [ThreadStatic] internal static string Current;
        // The mod being loaded again (registries skip what mustn't happen twice).
        internal static string Reloading;
        internal static readonly List<IModOwned> Hooks = new List<IModOwned>();
        // What a mod gave the game that can't be taken back while it runs (item definitions, feats, pictures...): a mod
        // switched off live is only fully gone after a restart. mod id -> what, for the Mods screen.
        static readonly Dictionary<string, HashSet<string>> leaves = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        internal static void Leaves(string mod, string what)
        {
            if (string.IsNullOrEmpty(mod) || mod == "UnderRailWorks") return;
            lock (leaves) { HashSet<string> s; if (!leaves.TryGetValue(mod, out s)) leaves[mod] = s = new HashSet<string>(); s.Add(what); }
        }
        internal static string[] LeftBy(string mod) { lock (leaves) { HashSet<string> s; return leaves.TryGetValue(mod, out s) ? s.OrderBy(x => x).ToArray() : new string[0]; } }
        // Runs a mod's callback (a widget's, a popup's answer, a button) as that mod, found from the delegate's code (or
        // given): what it adds to the interface is its own and goes when the mod is reloaded.
        internal static void As(string mod, Delegate code, Action call)
        {
            var was = Current;
            Current = mod ?? (code == null ? null : ModErrors.ModOf(code.Method.DeclaringType)) ?? was;
            try { call(); } finally { Current = was; }
        }

        static readonly Dictionary<string, List<WeakReference>> owned = new Dictionary<string, List<WeakReference>>(StringComparer.OrdinalIgnoreCase);
        internal static void Own(UiElement element)
        {
            var mod = Current;
            if (mod == null || element == null || mod == "UnderRailWorks") return;
            List<WeakReference> list;
            if (!owned.TryGetValue(mod, out list)) owned[mod] = list = new List<WeakReference>();
            if (list.Count > 64) list.RemoveAll(w => { var e = w.Target as UiElement; return e == null || e.Control.Parent == null; });
            list.Add(new WeakReference(element));
        }
        internal static int RemoveUi(string mod)
        {
            List<WeakReference> list;
            if (!owned.TryGetValue(mod, out list)) return 0;
            owned.Remove(mod);
            int n = 0;
            foreach (var w in list)
            {
                var e = w.Target as UiElement;
                if (e == null || e.Control.Parent == null) continue;
                try { Ui.Remove(e); n++; } catch (Exception ex) { Log.Warn("reload: " + mod + ": removing an element: " + ex.Message); }
            }
            return n;
        }
    }

    // Mods' assemblies: each mod's DLLs in a load context of its own (System.Runtime.Loader.AssemblyLoadContext), so two
    // mods can ship different versions of one library (or DLLs with the same name) without meeting. A context finds,
    // in this order: what .NET and Works share with every mod (the default context: .NET itself, the game, Works, FNA,
    // Harmony; a mod's own copy of 0Harmony, UnderRailWorks or FNA is never loaded); the mod's own DLLs (all loaded
    // into it before its code runs); the DLLs of the mods it lists in "requires" / "optional" (theirs, from their
    // contexts: one copy of each mod's code); then any other running mod's (logged: the mod should list it). XNA 4.0
    // references get FNA. Collectible (code from memory, can be unloaded) for reloads, mods switched on in the session
    // and HotReload=1; otherwise from the file, for the session. By reflection: Works is compiled against .NET
    // Framework's reference assemblies, which have no AssemblyLoadContext.
    static class ModCode
    {
        static readonly Type Alc = typeof(object).Assembly.GetType("System.Runtime.Loader.AssemblyLoadContext");
        static readonly MethodInfo FromStream = Alc == null ? null : Alc.GetMethod("LoadFromStream", new[] { typeof(Stream), typeof(Stream) });
        static readonly MethodInfo FromPath = Alc == null ? null : Alc.GetMethod("LoadFromAssemblyPath", new[] { typeof(string) });
        static readonly MethodInfo UnloadMethod = Alc == null ? null : Alc.GetMethod("Unload", Type.EmptyTypes);
        static readonly PropertyInfo IsCollectible = Alc == null ? null : Alc.GetProperty("IsCollectible");
        static readonly MethodInfo ContextOf = Alc == null ? null : Alc.GetMethod("GetLoadContext", new[] { typeof(Assembly) });
        internal static bool CanReload { get { return FromStream != null && UnloadMethod != null; } }

        // By simple name, the last loaded: for code outside every mod's context asking for a mod's assembly by name (the
        // AppDomain's AssemblyResolve: Type.GetType with an assembly name, from the game or Works).
        internal static readonly Dictionary<string, Assembly> ByName = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, object> contexts = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        // Context -> mod id, also for contexts of code already released (old code still running asks too).
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, string> contextMod = new System.Runtime.CompilerServices.ConditionalWeakTable<object, string>();
        internal static readonly Dictionary<string, List<Assembly>> Assemblies = new Dictionary<string, List<Assembly>>(StringComparer.OrdinalIgnoreCase);
        // Every assembly a mod brought (its DLLs, also ones loaded from memory, which have no Location, and libraries
        // found in mod folders), mod id by assembly, for as long as the assembly lives: also after the mod was switched
        // off or reloaded (its old types may still be in the game's objects). Weak: a collectible context still unloads.
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Assembly, string> ever = new System.Runtime.CompilerServices.ConditionalWeakTable<Assembly, string>();
        // The file each mod assembly was loaded from (also from memory: Assembly.Location is empty then; ModCompatCalls).
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Assembly, string> files = new System.Runtime.CompilerServices.ConditionalWeakTable<Assembly, string>();
        static readonly Dictionary<string, Assembly> foreignFiles = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        // The mod whose load adapted each of those files (ModCompat's notes on it are in its LeftOut/CantRun).
        static readonly Dictionary<string, ModInfo> foreignAdaptedFor = new Dictionary<string, ModInfo>(StringComparer.OrdinalIgnoreCase);
        internal static string FileOf(Assembly a) { if (a == null) return null; lock (files) { string f; return files.TryGetValue(a, out f) ? f : null; } }
        internal static void Note(Assembly a, string mod) { if (a == null) return; lock (ever) { string had; if (!ever.TryGetValue(a, out had)) ever.Add(a, mod ?? "?"); } }
        // The id of the mod that brought the assembly, or null: not a mod's (the game, Works, .NET, FNA, Harmony...).
        internal static string ModOf(Assembly a) { if (a == null) return null; lock (ever) { string id; return ever.TryGetValue(a, out id) ? id : null; } }
        internal static readonly Dictionary<string, DateTime> Stamps = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        // Names every mod gets from Works, whatever it ships: one Works, one FNA, one Harmony, one game.
        internal static bool Shared(string name)
        {
            return name.Equals("BepInEx.Core", StringComparison.OrdinalIgnoreCase) || name.Equals("BepInEx.NET.Common", StringComparison.OrdinalIgnoreCase)
                || name.Equals("0Harmony", StringComparison.OrdinalIgnoreCase) || name.Equals("UnderRailWorks", StringComparison.OrdinalIgnoreCase)
                || name.Equals("FNA", StringComparison.OrdinalIgnoreCase) || name.Equals("underrail", StringComparison.OrdinalIgnoreCase)
                || name.Equals("UnderRail.Game", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Microsoft.Xna.Framework", StringComparison.OrdinalIgnoreCase);
        }
        // What Works answers for a shared name (null: not one).
        internal static Assembly SharedAssembly(string name)
        {
            if (name.Equals("0Harmony", StringComparison.OrdinalIgnoreCase)) return typeof(HarmonyLib.Harmony).Assembly;
            // BepInEx plugins get Works' stand-in for BepInEx (src/BepInEx; ForeignMods), whatever BepInEx they shipped.
            if (name.Equals("BepInEx.Core", StringComparison.OrdinalIgnoreCase) || name.Equals("BepInEx.NET.Common", StringComparison.OrdinalIgnoreCase)) return BepInExShim(name);
            // Works itself, whatever version the mod was compiled against (whether the mod fits this Works was checked
            // before: mod.json "works", ModCheck).
            if (name.Equals("UnderRailWorks", StringComparison.OrdinalIgnoreCase)) return typeof(ModCode).Assembly;
            // A mod built against XNA 4.0 (as mods for the stock game are) gets FNA: the same types in the same
            // namespaces (measured Nov 28 2026 on a probe DLL; FNA is found by typeof, never by name). Through XNA's
            // facade where there is one (XnaFacades: its forwards end at the same FNA types), else FNA itself.
            if (name.Equals("FNA", StringComparison.OrdinalIgnoreCase)) return typeof(Microsoft.Xna.Framework.Vector2).Assembly;
            if (name.StartsWith("Microsoft.Xna.Framework", StringComparison.OrdinalIgnoreCase))
            {
                var facade = XnaFacades.Find(name);
                if (facade != null) return facade;
                ModLoader.NoteXna(name); return typeof(Microsoft.Xna.Framework.Vector2).Assembly;
            }
            if (name.Equals("underrail", StringComparison.OrdinalIgnoreCase) || name.Equals("UnderRail.Game", StringComparison.OrdinalIgnoreCase)) return typeof(tb).Assembly;
            return null;
        }

        static readonly Dictionary<string, Assembly> shims = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        static Assembly BepInExShim(string name)
        {
            lock (shims)
            {
                Assembly a;
                if (shims.TryGetValue(name, out a)) return a;
                var path = Path.Combine(WorksHome.Folder, "bepinex", (name.Equals("BepInEx.Core", StringComparison.OrdinalIgnoreCase) ? "BepInEx.Core" : "BepInEx.NET.Common") + ".dll");
                a = File.Exists(path) ? Assembly.LoadFrom(path) : null;
                if (a == null) Log.Warn("mods: " + path + " is missing: BepInEx plugins can't load (extract Works again)");
                return shims[name] = a;
            }
        }

        internal static DateTime Stamp(ModInfo mod)
        {
            try { return Directory.GetFiles(mod.Folder, "*.dll").Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max(); }
            catch { return DateTime.MinValue; }
        }

        // The mod's load context (made when it loads its first DLL).
        static object Context(ModInfo mod, bool collectible)
        {
            object ctx;
            if (contexts.TryGetValue(mod.Id, out ctx)) return ctx;
            contexts[mod.Id] = ctx = Activator.CreateInstance(Alc, new object[] { ModLoader.HarmonyId(mod.Id) + "." + DateTime.UtcNow.Ticks, collectible && CanReload });
            lock (contextMod) contextMod.Add(ctx, mod.Id);
            var ev = Alc.GetEvent("Resolving");
            ev.AddEventHandler(ctx, Delegate.CreateDelegate(ev.EventHandlerType, typeof(ModCode).GetMethod("Resolve", BindingFlags.Static | BindingFlags.NonPublic)));
            NativeDlls.Watch(ctx);
            return ctx;
        }
        internal static bool Collectible(Assembly a)
        {
            try { var ctx = ContextOf == null ? null : ContextOf.Invoke(null, new object[] { a }); return ctx != null && (bool)IsCollectible.GetValue(ctx, null); }
            catch { return false; }
        }

        // A DLL of the mod's (or a library in its folder) into its context. collectible: from memory (the file stays
        // free for the next build; its .pdb too, for line numbers in stack traces and the debugger).
        internal static Assembly Load(ModInfo mod, string dll, bool collectible)
        {
            Assembly a;
            // Mods made for the stock game (never unloaded) share one copy of each file: several plugin classes of one
            // DLL, a plugin another plugin references, a library beside several plugins, as on BepInEx (one AppDomain).
            if (mod.Foreign != null)
                lock (foreignFiles)
                    if (foreignFiles.TryGetValue(Path.GetFullPath(dll), out a))
                    {
                        List<Assembly> mine;
                        if (!Assemblies.TryGetValue(mod.Id, out mine)) Assemblies[mod.Id] = mine = new List<Assembly>();
                        if (!mine.Contains(a)) mine.Add(a);
                        ModInfo first;     // a second plugin class of the same DLL: the same notes on its card
                        if (foreignAdaptedFor.TryGetValue(Path.GetFullPath(dll), out first) && first != mod)
                        {
                            lock (first.LeftOut) lock (mod.LeftOut) foreach (var n in first.LeftOut) if (!mod.LeftOut.Contains(n)) mod.LeftOut.Add(n);
                            lock (first.CantRun) lock (mod.CantRun) foreach (var n in first.CantRun) if (!mod.CantRun.Contains(n)) mod.CantRun.Add(n);
                        }
                        return a;
                    }
            if (Alc == null) a = Assembly.LoadFrom(dll);     // (not .NET Core: no contexts)
            else
            {
                var ctx = Context(mod, collectible);
                bool fromMemory = (bool)IsCollectible.GetValue(ctx, null);
                // Made for the stock game (HarmonyX's calls, .NET Framework-only code): adapted in memory (ModCompat).
                ModCompat.Adapted adapted = null;
                try { adapted = ModCompat.Rewrite(mod, dll, fromMemory); }
                catch (Exception ex) { Log.Warn("mods: " + mod.Id + ": " + Path.GetFileName(dll) + " couldn't be checked for HarmonyX or .NET Framework calls (" + ex.Message + "): loaded as it is"); }
                if (adapted != null)
                    using (var s = new MemoryStream(adapted.Dll))
                    using (var p = adapted.Pdb != null ? new MemoryStream(adapted.Pdb) : null)
                        a = (Assembly)FromStream.Invoke(ctx, new object[] { s, p });
                else if (fromMemory)
                {
                    var pdb = Path.ChangeExtension(dll, ".pdb");
                    using (var s = new MemoryStream(File.ReadAllBytes(dll)))
                    using (var p = File.Exists(pdb) ? new MemoryStream(ReadOrNull(pdb) ?? new byte[0]) : null)
                        a = (Assembly)FromStream.Invoke(ctx, new object[] { s, p != null && p.Length > 0 ? p : null });
                }
                else a = (Assembly)FromPath.Invoke(ctx, new object[] { Path.GetFullPath(dll) });
            }
            ByName[a.GetName().Name] = a;
            Note(a, mod.Id);
            lock (files) { string had; if (!files.TryGetValue(a, out had)) files.Add(a, Path.GetFullPath(dll)); }
            if (mod.Foreign != null) lock (foreignFiles) { foreignFiles[Path.GetFullPath(dll)] = a; foreignAdaptedFor[Path.GetFullPath(dll)] = mod; }
            List<Assembly> list;
            if (!Assemblies.TryGetValue(mod.Id, out list)) Assemblies[mod.Id] = list = new List<Assembly>();
            if (!list.Contains(a)) list.Add(a);
            return a;
        }
        static byte[] ReadOrNull(string path) { try { return File.ReadAllBytes(path); } catch { return null; } }

        // A mod's loaded assembly with this simple name, or one in its folder (loaded into its context now); null: none.
        static Assembly FromMod(ModInfo mod, string name)
        {
            List<Assembly> list;
            if (Assemblies.TryGetValue(mod.Id, out list)) { var a = list.FirstOrDefault(x => x.GetName().Name.Equals(name, StringComparison.OrdinalIgnoreCase)); if (a != null) return a; }
            if (!mod.Loaded && !contexts.ContainsKey(mod.Id)) return null;
            foreach (var folder in new[] { mod.Folder, Path.Combine(mod.Folder, "lib") })
            {
                var path = Path.Combine(folder, name + ".dll");
                if (!File.Exists(path) || !ModInfo.IsManaged(path)) continue;
                // Another mod's own DLL (a plugin beside this one): its copy, from that mod (Resolve asks it next), never
                // a second one here.
                var full = Path.GetFullPath(path);
                if (ModLoader.All.Any(o => o != mod && o.Foreign != null && Path.GetFullPath(o.Foreign.File).Equals(full, StringComparison.OrdinalIgnoreCase))
                    && !(mod.Foreign != null && Path.GetFullPath(mod.Foreign.File).Equals(full, StringComparison.OrdinalIgnoreCase))) return null;
                object ctx;
                bool collectible = contexts.TryGetValue(mod.Id, out ctx) && (bool)IsCollectible.GetValue(ctx, null);
                var a = Load(mod, path, collectible);
                Log.Write("mods: " + mod.Id + ": " + Path.GetFileName(path) + " loaded when it was asked for");
                return a;
            }
            return null;
        }

        static readonly HashSet<string> warned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // A mod's context asks for an assembly .NET and the default context don't have.
        static Assembly Resolve(object context, AssemblyName name)
        {
            try
            {
                string id;
                lock (contextMod) if (!contextMod.TryGetValue(context, out id)) return null;
                // A context may only answer with an assembly of the asked name (else .NET refuses it: "an operation is not
                // legal in the current state"); XNA's names without a facade, answered with FNA, are left to the AppDomain's
                // AssemblyResolve (ModLoader), which .NET asks next and which has no such rule.
                var shared = SharedAssembly(name.Name);
                if (shared != null) return shared.GetName().Name.Equals(name.Name, StringComparison.OrdinalIgnoreCase) ? shared : null;
                var mod = ModLoader.Find(id);
                if (mod == null) return null;
                var own = FromMod(mod, name.Name);
                if (own != null) return own;
                // Its requirements' code (theirs, one copy), then any running mod's (it should be listed in mod.json).
                foreach (var dep in mod.Requires.Concat(mod.Optional).Select(d => ModLoader.Find(d.Id)).Where(d => d != null && d != mod))
                {
                    var a = FromMod(dep, name.Name);
                    if (a == null) continue;
                    if (Collectible(a) && !(bool)IsCollectible.GetValue(context, null))
                        Log.Warn("mods: " + id + " uses " + dep.Id + "'s " + name.Name + ", which was loaded again in this session: " + id + " must be loaded again too (it is when " + dep.Id + " is reloaded or switched on)");
                    return a;
                }
                foreach (var other in ModLoader.Mods.Where(m => m.Loaded && m != mod))
                {
                    var a = FromMod(other, name.Name);
                    if (a == null) continue;
                    lock (warned) if (warned.Add(id + "/" + name.Name)) Log.Warn("mods: " + id + " uses " + other.Id + "'s " + name.Name + ".dll without naming " + other.Id + " in mod.json \"requires\" or \"optional\"");
                    return a;
                }
                lock (warned) if (warned.Add(id + "/" + name.Name)) Log.Write("mods: " + id + " asked for " + name.FullName + ": not found in its folder or its requirements'");
            }
            catch (Exception ex) { Log.Warn("mods: finding " + name + ": " + ex.Message); }
            return null;
        }

        // Running mods whose own DLLs refer to one of mod's by name (a hard reference, as a C# project reference
        // makes): they're bound to the code mod had when they loaded, so they're loaded again after it.
        internal static List<ModInfo> UsersOf(ModInfo mod, IEnumerable<string> names)
        {
            var mine = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            var users = new List<ModInfo>();
            if (mine.Count == 0) return users;
            foreach (var m in ModLoader.Mods.Where(m => m.Loaded && m != mod))
            {
                List<Assembly> list;
                if (!Assemblies.TryGetValue(m.Id, out list)) continue;
                if (list.Any(a => a.GetReferencedAssemblies().Any(r => mine.Contains(r.Name)))) users.Add(m);
            }
            return users;
        }
        internal static List<string> NamesOf(ModInfo mod) { List<Assembly> list; return Assemblies.TryGetValue(mod.Id, out list) ? list.Select(a => a.GetName().Name).ToList() : new List<string>(); }

        // The mod's code is no longer used: its context may be collected (once nothing refers to its types). A context
        // loaded from files (not collectible) stays for the session.
        internal static List<Assembly> Release(ModInfo mod)
        {
            List<Assembly> old;
            if (!Assemblies.TryGetValue(mod.Id, out old)) old = new List<Assembly>();
            Assemblies.Remove(mod.Id);
            foreach (var a in old) { Assembly cur; if (ByName.TryGetValue(a.GetName().Name, out cur) && cur == a) ByName.Remove(a.GetName().Name); }
            object ctx;
            if (contexts.TryGetValue(mod.Id, out ctx))
            {
                contexts.Remove(mod.Id);
                if ((bool)IsCollectible.GetValue(ctx, null))
                    try { UnloadMethod.Invoke(ctx, null); } catch (Exception ex) { Log.Warn("reload: " + mod.Id + ": unloading its old code: " + ex.Message); }
            }
            return old;
        }
    }

    // Native libraries a mod ships in its folder (a speech engine, SQLite...), for its DllImports. .NET looks next to
    // the importing assembly's file by itself, but a mod loaded from memory (switched on in the session, reloaded,
    // HotReload) has no file: then the load context asks here (ResolvingUnmanagedDll), and the mod's folder is searched,
    // also its x64\ and native\ subfolders. By reflection: Works is compiled against .NET Framework's reference
    // assemblies, which have no AssemblyLoadContext or NativeLibrary.
    static class NativeDlls
    {
        static readonly Type Alc = typeof(object).Assembly.GetType("System.Runtime.Loader.AssemblyLoadContext");
        static readonly MethodInfo LoadNative = typeof(object).Assembly.GetType("System.Runtime.InteropServices.NativeLibrary") == null ? null
            : typeof(object).Assembly.GetType("System.Runtime.InteropServices.NativeLibrary").GetMethod("Load", new[] { typeof(string) });
        static bool defaultWatched;

        // The default context (mods loaded from their files) once, and each mod's own collectible context.
        internal static void Watch(object context)
        {
            try
            {
                if (Alc == null || LoadNative == null) return;
                if (context == null) { if (defaultWatched) return; defaultWatched = true; context = Alc.GetProperty("Default").GetValue(null, null); }
                var ev = Alc.GetEvent("ResolvingUnmanagedDll");
                ev.AddEventHandler(context, Delegate.CreateDelegate(ev.EventHandlerType, typeof(NativeDlls).GetMethod("Resolve", BindingFlags.Static | BindingFlags.NonPublic)));
            }
            catch (Exception ex) { Log.Warn("mods: native libraries in mod folders won't be found from mods loaded from memory: " + ex.Message); }
        }

        static IntPtr Resolve(Assembly from, string name)
        {
            try
            {
                var id = ModCode.ModOf(from);
                var mod = id == null ? null : ModLoader.Find(id);
                if (mod == null || string.IsNullOrEmpty(name)) return IntPtr.Zero;
                var file = Path.GetFileName(name);
                var names = new List<string> { file };
                if (!file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) names.Add(file + ".dll");
                if (!file.StartsWith("lib")) names.Add("lib" + file + ".so");
                names.Add(file + ".so");
                foreach (var folder in new[] { mod.Folder, Path.Combine(mod.Folder, "x64"), Path.Combine(mod.Folder, "native") })
                    foreach (var n in names)
                    {
                        var path = Path.Combine(folder, n);
                        if (!File.Exists(path)) continue;
                        var handle = (IntPtr)LoadNative.Invoke(null, new object[] { path });
                        Log.Write("mods: " + mod.Id + ": native library " + name + " found at " + path);
                        return handle;
                    }
            }
            catch (Exception ex) { Log.Warn("mods: native library " + name + ": " + ex.Message); }
            return IntPtr.Zero;
        }
    }

    static class ModReloader
    {
        static readonly List<string> pending = new List<string>();
        static double since;
        static readonly Dictionary<string, DateTime> seen = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        internal static void Request(string id) { lock (pending) if (!pending.Contains(id, StringComparer.OrdinalIgnoreCase)) pending.Add(id); }

        // Every update (the game's thread): queued reloads, and with HotReload=1 changed DLLs (after they stopped
        // changing for a second: a build writes in steps).
        internal static void Tick(double seconds)
        {
            List<string> now;
            lock (pending) { now = pending.ToList(); pending.Clear(); }
            foreach (var id in now)
            {
                var r = Reload(id);
                Log.Always("reload: " + r);
                Commands.Print("works.reload: " + r);
            }
            if (!FixSettings.HotReload) return;
            since += seconds;
            if (since < 1) return;
            since = 0;
            foreach (var mod in ModLoader.Mods.Where(Reloadable))
            {
                DateTime loaded, stamp = ModCode.Stamp(mod), last;
                if (!ModCode.Stamps.TryGetValue(mod.Id, out loaded) || stamp <= loaded) continue;
                if (!seen.TryGetValue(mod.Id, out last) || last != stamp) { seen[mod.Id] = stamp; continue; }     // still changing
                seen.Remove(mod.Id);
                Request(mod.Id);
            }
        }

        // Every mod whose DLL changed since it was loaded.
        internal static int RequestChanged()
        {
            int n = 0;
            foreach (var mod in ModLoader.Mods.Where(Reloadable))
            {
                DateTime loaded;
                if (ModCode.Stamps.TryGetValue(mod.Id, out loaded) && ModCode.Stamp(mod) > loaded) { Request(mod.Id); n++; }
            }
            return n;
        }

        // Loaded, or its code failed (Load, PostLoad, a DLL that wouldn't load) at start or at the last reload: a fixed
        // build is tried. Not a mod kept out by its requirements, its Works version or the player.
        static bool FailedInCode(ModInfo m) { return !m.Loaded && m.Enabled && m.Instance == null && m.Error != null && ModCode.Stamps.ContainsKey(m.Id) && (m.Error.StartsWith("failed") || m.Error.StartsWith("PostLoad failed") || m.Error.StartsWith("no WorksMod")); }
        static bool Reloadable(ModInfo m) { return (m.Loaded || FailedInCode(m)) && m.Entry == null && m.Foreign == null; }

        internal static string Reload(string id)
        {
            var mod = ModLoader.Find(id);
            if (mod == null) return "no mod " + id;
            if (mod.Entry != null) return mod.Id + " starts from its mod.json entry and has no Unload: restart the game to load it again";
            if (mod.Foreign != null) return mod.Id + " is a " + mod.Foreign.Kind + " and can't be unloaded: restart the game to load it again";
            if (!Reloadable(mod)) return mod.Id + " isn't loaded" + (mod.Error != null ? " (" + mod.Error + ")" : "");
            if (!ModCode.CanReload) return "this runtime can't load code again";
            if (!Directory.GetFiles(mod.Folder, "*.dll").Any()) return mod.Id + " has no code";
            int removedUi;
            var was = ModScope.Current;
            try
            {
                ModScope.Current = mod.Id;
                if (mod.Instance != null) try { mod.Instance.Unload(); } catch (Exception ex) { Log.Warn("reload: " + mod.Id + ": its Unload failed: " + ex); }
                ModScope.Current = was;
                removedUi = Forget(mod);
                if (mod.Foreign == null) ClearNotes(mod);
                WorksPatches.Check("its Unload, reloading it", mod);
                var old = ModCode.Release(mod);
                ModConfig.Forget(old);
                mod.Instance = null; mod.Loaded = false; mod.Error = null;
                ModScope.Reloading = mod.Id;
                ModLoader.LoadCode(mod, true);
                // Its content pack again (Forget took its dialogs, texts, triggers, stores, loot, recipes with the code).
                if (mod.Loaded) { ModScope.Current = mod.Id; try { ContentPacks.Load(mod); } catch (Exception ex) { Log.Warn("content: " + mod.Id + ": " + ex.Message); } ModScope.Current = was; }
                if (mod.Loaded) { try { AssetStore.ScanTexturePack(mod); } catch (Exception ex) { Log.Warn("assets: " + mod.Id + ": " + ex.Message); } }
                if (mod.Loaded && mod.Instance != null)
                {
                    ModScope.Current = mod.Id;
                    try { mod.Instance.PostLoad(); }
                    catch (Exception ex) { mod.Error = "PostLoad failed: " + ex.Message; mod.Loaded = false; Log.Write("mods: " + mod.Id + " PostLoad failed: " + ex); Forget(mod); mod.Instance = null; }     // as at startup: never half-running
                    ModScope.Current = was;
                }
            }
            finally { ModScope.Reloading = null; ModScope.Current = was; }
            WorksPatches.Check("loading it again", mod);
            if (!mod.Loaded)
            {
                try { DataOverlayFiles.ForgetFolder(mod.Id); } catch (Exception ex) { Log.Warn("data: " + ex.Message); }     // as for a mod that failed at the start
                StopDependents(mod);
                ModProblems.Changed();
                return mod.Id + " failed to load again: " + mod.Error;
            }
            if (mod.LoadIndex < 0) mod.LoadIndex = ModLoader.Mods.Max(m => m.LoadIndex) + 1;     // it had failed: after the others
            lock (mod.SwitchedOff) mod.SwitchedOff.Clear();     // the new code's handlers start afresh
            ModProblems.Changed();
            if (!Hud.Exists) PatchOverlap.Check();
            CatchUp(mod.Id);
            var reloaded = new ReloadedMod { Id = mod.Id, SwitchedOn = false };
            if (Mods.Reloaded.Any) Mods.Reloaded.Run(h => h(reloaded));
            var also = ReloadUsers(mod);
            return "reloaded " + mod.Id + " " + mod.VersionText + (removedUi > 0 ? " (" + removedUi + " interface element(s) of the old code removed)" : "") + also;
        }

        // Mods whose DLLs refer to mod's directly (a project reference to its DLL, not Mods.Api / Mods.Call) are bound
        // to the code mod had when they loaded: after mod is reloaded, switched on or off, they're loaded again too, so
        // they run against its current code (or, off, find it gone). Returns " (also reloaded: ...)" or "".
        static readonly HashSet<string> chain = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static string ReloadUsers(ModInfo mod, List<string> names = null)
        {
            var users = ModCode.UsersOf(mod, names ?? ModCode.NamesOf(mod));
            var done = new List<string>();
            if (!chain.Add(mod.Id)) return "";
            try
            {
                foreach (var u in users)
                {
                    if (chain.Contains(u.Id)) continue;
                    if (!Reloadable(u)) { Log.Warn("reload: " + u.Id + " uses " + mod.Id + "'s code directly but can't be loaded again (" + (u.Entry != null ? "mod.json entry" : "not loaded") + "): restart the game"); continue; }
                    var r = Reload(u.Id);
                    Log.Always("reload: " + r + " (it uses " + mod.Id + "'s code directly)");
                    done.Add(u.Id);
                }
            }
            finally { chain.Remove(mod.Id); }
            return done.Count > 0 ? " (also reloaded, as they use its code directly: " + string.Join(", ", done.ToArray()) + ")" : "";
        }

        // --- Switching mods on and off while the game runs (the main menu's Mods screen; never in a game: its saves
        // would then be made with other mods than it was played with). The same steps as a reload, halved.

        // Off: its Unload, everything Works knows it registered, its patches and placements; mods that require it go
        // first. What the game itself already holds stays until a restart (ModScope.LeftBy says what). Null when done,
        // else why not.
        internal static string SwitchOff(ModInfo mod, List<ModInfo> alsoOff = null)
        {
            if (Hud.Exists) return "mods are switched on and off from the main menu";
            foreach (var d in Dependents(mod)) { var r = SwitchOff(d, alsoOff); if (r != null) return r; if (alsoOff != null) alsoOff.Add(d); }
            ModLoader.SetEnabled(mod.Id, false);
            mod.Enabled = false;
            if (mod.NeedsRestart && mod.Loaded)
            {
                // Its entry has no Unload, its patcher is in the game's code: it stops at the next start.
                mod.RestartPending = true;
                Log.Always("mods: switched off " + mod.Id + " for the next start (it starts and stops only with the game: " + (mod.Foreign != null ? mod.Foreign.Kind : mod.Entry != null ? "entry" : "patcher") + ")");
                return null;
            }
            if (!mod.Loaded) { if (mod.ReadError == null) mod.Error = null; mod.RestartPending = false; return null; }
            var names = StopCode(mod, "its Unload, switched off");
            mod.Error = null;
            ReloadUsers(mod, names);     // mods with an optional hard reference to it: no longer bound to its old code
            PatchOverlap.Check();
            var left = ModScope.LeftBy(mod.Id);
            Translations.Forget();     // its i18n/<other mod> files no longer count
            Log.Always("mods: switched off " + mod.Id + (left.Length > 0 ? " (" + string.Join(", ", left) + " stay until a restart)" : ""));
            return null;
        }

        // A running mod's code stopped: its Unload, everything Works knows it registered (placements too), its patches,
        // its config; not Loaded, no load index. Returns the names of its code (for ReloadUsers).
        static List<string> StopCode(ModInfo mod, string why)
        {
            var names = ModCode.NamesOf(mod);
            var was = ModScope.Current;
            try
            {
                ModScope.Current = mod.Id;
                if (mod.Instance != null) try { mod.Instance.Unload(); } catch (Exception ex) { Log.Warn("mods: " + mod.Id + ": its Unload failed: " + ex); }
                ModScope.Current = was;
                Forget(mod);
                WorksPatches.Check(why, mod);
                ModConfig.Forget(ModCode.Release(mod));
            }
            finally { ModScope.Current = was; }
            mod.Instance = null; mod.Loaded = false; mod.LoadIndex = -1;
            return names;
        }

        // A mod failed to load again (a reload): the running mods that require it stop too (their own dependents
        // first), as at startup, so nothing runs against a missing mod. Each keeps its switch and says why ("needs X
        // (it failed to load)"); one that starts only with the game can't stop: logged.
        static void StopDependents(ModInfo failed)
        {
            foreach (var d in Dependents(failed).Where(m => m.Loaded))
            {
                if (d.NeedsRestart) { Log.Warn("mods: " + d.Id + " requires " + failed.Id + ", which failed to load again, but starts only with the game: it keeps running until a restart"); continue; }
                StopDependents(d);
                StopCode(d, "its Unload, its requirement failed");
                d.Error = "needs " + failed.Name + " (it failed to load)";
                Log.Write("mods: " + d.Id + " unloaded: " + d.Error);
            }
        }

        // Loaded mods that require mod, and mods switched on for the next start that do.
        internal static List<ModInfo> Dependents(ModInfo mod)
        {
            return ModLoader.Mods.Where(m => (m.Loaded || (m.Enabled && m.RestartPending)) && m != mod && m.Requires.Any(d => d.Id.Equals(mod.Id, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        // On: what it requires first (switched on too, also one that is still running but switched off for the next
        // start), then its code, content pack, texture pack and PostLoad, after the mods already loaded. When a
        // requirement only starts with the game (NeedsRestart, not running yet), this mod is switched on for the next
        // start as well (RestartPending) instead of loading without it. Null when it's loaded or waits for the next
        // start, else why not (it stays switched on, as after a start where it failed, so the Mods screen shows the
        // reason).
        // Mods that require each other (a load order loop, refused at the start too) would recurse for ever: the mods
        // being switched on in this call are kept, and meeting one again is the loop.
        static readonly List<ModInfo> switchingOn = new List<ModInfo>();
        internal static string SwitchOn(ModInfo mod, List<ModInfo> alsoOn = null)
        {
            if (switchingOn.Contains(mod))
                return "load order loop with " + string.Join(", ", switchingOn.SkipWhile(m => m != mod).Skip(1).Select(m => m.Name).ToArray()) + " (they require each other)";
            switchingOn.Add(mod);
            try { return SwitchOnOnce(mod, alsoOn); }
            finally { switchingOn.Remove(mod); }
        }

        static string SwitchOnOnce(ModInfo mod, List<ModInfo> alsoOn)
        {
            if (Hud.Exists) return "mods are switched on and off from the main menu";
            if (mod.Loaded && mod.Enabled) return null;     // (Loaded and not Enabled: a NeedsRestart mod switched off for the next start)
            if (mod.ReadError != null) return mod.ReadError;
            foreach (var m in ModLoader.Mods.Where(m => m.Loaded))
            {
                if (mod.Incompatible.Any(d => d.Id.Equals(m.Id, StringComparison.OrdinalIgnoreCase) && m.AtLeast(d))
                    || m.Incompatible.Any(d => d.Id.Equals(mod.Id, StringComparison.OrdinalIgnoreCase) && mod.AtLeast(d)))
                    return "incompatible with " + m.Name + " (switch one off)";
            }
            foreach (var d in mod.Requires)
            {
                var dep = ModLoader.Find(d.Id);
                if (dep == null) return "needs " + d.Id + " (not installed)";
                if (!dep.AtLeast(d)) return "needs " + dep.Name + " " + d.MinText + "+ (" + (dep.Version == null ? "?" : dep.VersionText) + " installed)";
                if (dep.Loaded && dep.Enabled) continue;     // (loaded but not Enabled: switched off for the next start, so it's switched on again)
                var r = SwitchOn(dep, alsoOn);
                if (r != null) return "needs " + dep.Name + ": " + r;
                if (alsoOn != null) alsoOn.Add(dep);
            }
            if (IntPtr.Size != 8) return "needs the 64-bit mode";
            var waits = mod.Requires.Select(d => ModLoader.Find(d.Id)).FirstOrDefault(d => d != null && d.RestartPending && !d.Loaded);
            if (waits != null && !mod.Loaded)
            {
                // A requirement starts only with the game: so does this mod, after it.
                ModLoader.SetEnabled(mod.Id, true);
                mod.Enabled = true; mod.Error = null; mod.RestartPending = true;
                Log.Always("mods: switched on " + mod.Id + " for the next start (it needs " + waits.Id + ", which starts only with the game)");
                return null;
            }
            if (mod.NeedsRestart)
            {
                // Its entry or patcher runs only when the game starts.
                ModLoader.SetEnabled(mod.Id, true);
                mod.Enabled = true; mod.Error = null;
                mod.RestartPending = !mod.Loaded;     // switched off and on again before a restart: it's still running
                Log.Always("mods: switched on " + mod.Id + (mod.Loaded ? " (still running)" : " for the next start (it starts only with the game: " + (mod.Foreign != null ? mod.Foreign.Kind : mod.Entry != null ? "entry" : "patcher") + ")"));
                return null;
            }
            ModLoader.SetEnabled(mod.Id, true);
            mod.Enabled = true; mod.Error = null; mod.Instance = null;
            var was = ModScope.Current;
            try
            {
                if (mod.Foreign == null) ClearNotes(mod);     // (a stock-game mod's code is never unloaded: reused, not adapted again)
                ModLoader.LoadCode(mod, true);
                if (mod.Loaded) { ModScope.Current = mod.Id; try { ContentPacks.Load(mod); } catch (Exception ex) { Log.Warn("content: " + mod.Id + ": " + ex.Message); } ModScope.Current = was; }
                if (mod.Loaded) { try { AssetStore.ScanTexturePack(mod); } catch (Exception ex) { Log.Warn("assets: " + mod.Id + ": " + ex.Message); } }
                if (mod.Loaded && mod.Instance != null)
                {
                    ModScope.Current = mod.Id;
                    try { mod.Instance.PostLoad(); }
                    catch (Exception ex) { mod.Error = "PostLoad failed: " + ex.Message; mod.Loaded = false; Log.Write("mods: " + mod.Id + " PostLoad failed: " + ex); Forget(mod); mod.Instance = null; }
                    ModScope.Current = was;
                }
            }
            finally { ModScope.Current = was; }
            WorksPatches.Check("its Load, switched on", mod);
            if (!mod.Loaded) { if (mod.Error == null) mod.Error = "failed to load"; mod.LoadIndex = -1; return mod.Error; }
            mod.LoadIndex = ModLoader.Mods.Max(m => m.LoadIndex) + 1;     // after the mods already loaded (its place by the rules from the next start)
            Translations.Forget();     // its i18n/<other mod> files count now
            Log.Always("mods: switched on " + mod.Id + " " + mod.VersionText);
            PatchOverlap.Check();
            var on = new ReloadedMod { Id = mod.Id, SwitchedOn = true };
            if (Mods.Reloaded.Any) Mods.Reloaded.Run(h => h(on));     // mods that use its API (optional) ask again
            ReloadUsers(mod);     // mods with an optional hard reference to it: bound to it now
            return null;
        }

        // A game is running: the reloaded mod's handlers for how it started.
        static void CatchUp(string id)
        {
            if (World.Player == null) return;
            var started = new GameStart { IsNew = Saves.LoadedFrom == null, Save = Saves.LoadedFrom };
            GameEvents.GameStarted.RunFor(id, h => h(started));
            var zone = World.ZoneId;
            if (zone != null) { var z = new ZoneLoad { Zone = zone, FirstVisit = false }; GameEvents.ZoneLoaded.RunFor(id, h => h(z)); }
            var root = Hud.Root;
            if (root != null) { var built = new HudBuilt { Root = root }; Hud.Created.RunFor(id, h => h(built)); }
        }

        // Everything the mod registered through Works. Returns how many interface elements went.
        // ModCompat's notes on a mod's code, cleared before the code is loaded again (they are noted again as it is adapted).
        internal static void ClearNotes(ModInfo mod)
        {
            lock (mod.LeftOut) mod.LeftOut.Clear();
            lock (mod.CantRun) mod.CantRun.Clear();
        }
        internal static int Forget(ModInfo mod)
        {
            var id = mod.Id;
            lock (mod.ContentErrors) mod.ContentErrors.Clear();     // its content is added again (or not) by the new load
            lock (mod.ContentWarnings) mod.ContentWarnings.Clear();
            // (LeftOut/CantRun stay: a mod that failed to load keeps its "probably won't work" notes; ClearNotes before
            // its code is loaded again.)
            List<IModOwned> hooks;
            lock (ModScope.Hooks) hooks = ModScope.Hooks.ToList();
            foreach (var h in hooks) h.RemoveOwner(id);
            try { new HarmonyLib.Harmony("UnderRailWorks.reloader").UnpatchAll(ModLoader.HarmonyId(id)); }
            catch (Exception ex) { Log.Warn("reload: " + id + ": unpatching: " + ex.Message); }
            // Patches the mod made with a Harmony instance of its own (new Harmony("MyMod")): every patch whose method is
            // in the mod's code, whatever its owner.
            try
            {
                List<System.Reflection.Assembly> mine;
                if (ModCode.Assemblies.TryGetValue(id, out mine) && mine.Count > 0)
                {
                    int n = 0;
                    foreach (var original in HarmonyLib.Harmony.GetAllPatchedMethods().ToList())
                    {
                        var info = HarmonyLib.Harmony.GetPatchInfo(original);
                        if (info == null) continue;
                        foreach (var p in info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers).Where(p => p.PatchMethod != null && mine.Contains(p.PatchMethod.DeclaringType.Assembly)).ToList())
                        { new HarmonyLib.Harmony(p.owner).Unpatch(original, p.PatchMethod); n++; }
                    }
                    if (n > 0) Log.Write("reload: " + id + ": removed " + n + " patches it made with its own Harmony instance");
                }
            }
            catch (Exception ex) { Log.Warn("reload: " + id + ": unpatching its own Harmony patches: " + ex.Message); }
            Action<string, Action> step = (what, a) => { try { a(); } catch (Exception ex) { Log.Warn("reload: " + id + ": " + what + ": " + ex.Message); } };
            int ui = 0;
            step("windows", () => { foreach (var w in UiWindows.Open.Where(w => w.Mod != null && w.Mod.Id == id).ToList()) w.Close(); });
            step("HUD parts", () => UnderRailWorks.Hud.Forget(id));
            step("Escape menu actions", () => UnderRailWorks.EscapeMenu.Forget(id));
            step("interface", () => ui = ModScope.RemoveUi(id));
            step("commands", () => Commands.Forget(id));
            step("named scripts", () => ScriptTable.Forget(id));
            step("triggers", () => { lock (Triggers.All) Triggers.All.RemoveAll(t => t.Mod == id); Zones.ForgetEdgeExits(id); });
            step("loot", () => LootHooks.Rules.RemoveAll(r => r.Mod == id));
            step("stores", () => StoreHooks.Forget(id));
            step("dialogs", () => { Dialogs.Forget(id); Dialogs.ForgetDefined(id); });
            step("texts", () => Text.Forget(id));
            step("quest short ids", () => Quests.Forget(id));
            step("character rules", () => CharacterRules.Forget(id));
            step("sound remaps", () => Sound.Forget(id));
            step("item edits", () => ItemHooks.Forget(id));
            step("api", () => Mods.Forget(id));
            step("pictures", () => AssetStore.Forget(id));
            step("data files", () => DataOverlayFiles.Forget(id));
            step("translations", () => Translations.Forget(id));
            step("new game options", () => NewGameOptions.Forget(id));
            step("main menu buttons", () => MainMenu.Forget(id));
            step("party rules", () => { Party.Forget(id); Exits.Forget(id); WorldMap.Forget(id); });
            step("switches", () => ModSwitches.Forget(id));
            step("keybinds", () => Keybinds.Forget(id));
            step("placements", () => World.ForgetPlacements(id));
            step("zones", () => Zones.Forget(id));
            step("skill rules", () => Skills.Forget(id));
            step("feat edits", () => Feats.Forget(id));
            step("settings page", () => ModOptions.Forget(id));
            step("abilities", () => { Abilities.All.RemoveAll(a => a.Owner != null && a.Owner.Id == id); AbilityBars.Dirty = true; });
            step("skills", () => { CustomStats.AbilityList.RemoveAll(a => a.Owner != null && a.Owner.Id == id); CustomStats.SkillList.RemoveAll(s => s.Owner != null && s.Owner.Id == id); });
            step("recipes", () => Crafting.Recipes.RemoveAll(r => r.Owner != null && r.Owner.Id == id));
            return ui;
        }
    }
}
