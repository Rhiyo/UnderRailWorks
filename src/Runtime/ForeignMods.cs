// UnderRailWorks: mods made for the stock game, loaded as they are, without a mod.json (docs/BepInEx.md):
// - BepInEx 6 plugins (.NET Framework flavour: a BasePlugin class with [BepInPlugin]) from the BepInEx\plugins folder
//   beside Mods (where their install notes put them), with every subfolder, or from a folder in Mods that has a plugin
//   DLL and no mod.json. They run on Works' stand-in for BepInEx (src/BepInEx: BepInEx.Core, BepInEx.NET.Common, in
//   UnderRailWorks\bepinex), their settings in the .cfg files they have with BepInEx (BepInEx\config).
// - Launcher mods: an exe beside underrail.exe (or in a folder in Mods) that loads the game, patches it with Harmony
//   and calls its entry point. Works runs its Main while mods load; its call to start the game only logs, the game being
//   already running (ModCompat).
// Each plugin class ([BepInPlugin] GUID) or launcher is a mod on the Mods screen (id: its GUID or name, with characters a mod id can't have
// as '_'), switched on and off like any other; it starts and stops only with the game (ModInfo.NeedsRestart: BepInEx
// plugins can't be unloaded). [BepInDependency] is "requires" (hard) or "optional" (soft), [BepInIncompatibility]
// "incompatible", [BepInProcess] naming other programs only keeps it from loading. Their DLLs go through ModCheck
// (what they use from Harmony and BepInEx must exist here) and ModCompat (HarmonyX's own calls, .NET Framework-only
// code) like any mod's.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;

namespace UnderRailWorks.Internal
{
    sealed class ForeignMod
    {
        internal string Kind;     // "BepInEx plugin" or "launcher"
        internal string File;     // the plugin DLL or the launcher exe
        internal List<string> Types = new List<string>();     // plugin classes (BepInEx)
        internal string Guid;     // the plugin's GUID as written
    }

    static class ForeignMods
    {
        internal const string Plugin = "BepInEx plugin", Launcher = "launcher";
        internal static string BepInExRoot { get { return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(ModLoader.ModsFolder)), "BepInEx"); } }
        // Assemblies plugin folders carry that are BepInEx's own or Works' (never a plugin): by exact name for BepInEx's
        // (a plugin may be called BepInEx.Something), MonoMod's and Cecil's by prefix.
        static readonly HashSet<string> BepInExOwn = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "BepInEx", "BepInEx.Core", "BepInEx.NET.Common", "BepInEx.NET.CoreCLR", "BepInEx.NET.Framework.Launcher", "BepInEx.Preloader",
            "BepInEx.Preloader.Core", "BepInEx.Preloader.Unity", "BepInEx.Unity", "BepInEx.Unity.Mono", "BepInEx.Unity.Mono.Preloader",
            "BepInEx.Unity.IL2CPP", "BepInEx.Harmony", "BepInEx.Debug", "SemanticVersioning", "HarmonyXInterop", "0Harmony20",
        };
        static bool NotAPlugin(string name)
        {
            return ModCode.Shared(name) || BepInExOwn.Contains(name) || name.StartsWith("MonoMod", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Mono.Cecil", StringComparison.OrdinalIgnoreCase);
        }

        // A mod id from a plugin GUID or a file name: ModIds' characters only.
        internal static string IdFor(string text)
        {
            var chars = (text ?? "").Select(c => ModIds.IdChar(c) ? c : '_').ToArray();
            var id = new string(chars).Trim('_');
            if (id.Length == 0 || !char.IsLetterOrDigit(id[0])) id = "p" + id;
            return id.Length > ModIds.MaxLength ? id.Substring(0, ModIds.MaxLength) : id;
        }

        // The BepInEx plugins folder's plugins and the game folder's launchers.
        internal static List<ModInfo> Find()
        {
            var list = new List<ModInfo>();
            var plugins = Path.Combine(BepInExRoot, "plugins");
            if (Directory.Exists(plugins))
            {
                Log.Write("mods: BepInEx plugins from " + plugins);
                string[] dlls; try { dlls = Directory.GetFiles(plugins, "*.dll", SearchOption.AllDirectories); } catch (Exception ex) { Log.Warn("mods: " + plugins + ": " + ex.Message); dlls = new string[0]; }
                foreach (var dll in dlls.OrderBy(d => d, StringComparer.OrdinalIgnoreCase)) { var m = ReadPlugin(dll); if (m != null) list.AddRange(m); }
            }
            // Preloader patchers aren't run (Works patches the game itself; their API isn't in the stand-in).
            try
            {
                var patchers = Path.Combine(BepInExRoot, "patchers");
                if (Directory.Exists(patchers) && Directory.GetFiles(patchers, "*.dll", SearchOption.AllDirectories).Length > 0)
                    Log.Warn("mods: " + patchers + " has BepInEx preloader patchers: Works doesn't run them (only plugins)");
            }
            catch { }
            // Under a mod manager (--mods-path) the profile is the whole mod set: the game folder's launchers and BepInEx
            // plugins aren't run (the profile's BepInEx\plugins is, above).
            var game = AppDomain.CurrentDomain.BaseDirectory;
            if (ModLoader.Managed)
            {
                var own = Path.Combine(game, "BepInEx", "plugins");
                int n = 0;
                try { if (Directory.Exists(own) && !Path.GetFullPath(own).TrimEnd('\\', '/').Equals(Path.GetFullPath(plugins).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) n = Directory.GetFiles(own, "*.dll", SearchOption.AllDirectories).Length; } catch { }
                if (n > 0) Log.Write("mods: " + own + " (" + n + " DLLs) and the game folder's launcher exes aren't used: a mod manager profile (--mods-path) has its own BepInEx\\plugins");
                else Log.Write("mods: the game folder's launcher exes aren't used: a mod manager profile (--mods-path) holds its own mods");
                return list;
            }
            string[] exes; try { exes = Directory.GetFiles(game, "*.exe"); } catch { exes = new string[0]; }
            foreach (var exe in exes.OrderBy(e => e, StringComparer.OrdinalIgnoreCase)) { var m = ReadLauncher(exe, true); if (m != null) list.Add(m); }
            return list;
        }

        // A folder in Mods without a mod.json: its plugins, also in subfolders (as BepInEx\plugins is read; a mod manager's
        // package often holds plugins\X.dll or BepInEx\plugins\X.dll), and its launchers (empty: none).
        internal static List<ModInfo> InFolder(string folder)
        {
            var list = new List<ModInfo>();
            try
            {
                foreach (var dll in Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories).OrderBy(d => d, StringComparer.OrdinalIgnoreCase)) { var m = ReadPlugin(dll); if (m != null) list.AddRange(m); }
                foreach (var exe in Directory.GetFiles(folder, "*.exe").OrderBy(d => d, StringComparer.OrdinalIgnoreCase)) { var m = ReadLauncher(exe, false); if (m != null) list.Add(m); }
            }
            catch (Exception ex) { Log.Warn("mods: " + folder + ": " + ex.Message); }
            return list;
        }

        static bool Readable(string file)
        {
            try { if (new FileInfo(file).Length == 0) return false; } catch { return false; }
            if (NotAPlugin(Path.GetFileNameWithoutExtension(file))) { Log.Debug("mods: " + file + ": BepInEx's, HarmonyX's or Works' own library, not a plugin"); return false; }
            return ModInfo.IsManaged(file);
        }

        static bool IsBasePlugin(TypeReference t)
        {
            return t != null && t.FullName == "BepInEx.NET.Common.BasePlugin" && t.Scope != null && t.Scope.Name == "BepInEx.NET.Common";
        }

        static List<ModInfo> ReadPlugin(string dll)
        {
            if (!Readable(dll)) return null;
            try
            {
                // Works' resolver: [BepInDependency]'s flags are an enum of BepInEx.Core's, which Cecil must find to read
                // the attribute (Works' stand-in has it), with or without BepInEx's own files anywhere.
                using (var resolver = new ModResolver(Path.GetDirectoryName(dll)))
                using (var module = ModuleDefinition.ReadModule(dll, new ReaderParameters { ReadingMode = ReadingMode.Deferred, AssemblyResolver = resolver }))
                {
                    var found = new List<TypeDefinition>();
                    foreach (var t in module.GetTypes())
                    {
                        if (t.IsAbstract || !t.CustomAttributes.Any(a => a.AttributeType.FullName == "BepInEx.BepInPlugin")) continue;
                        // Its base classes inside this DLL, up to BepInEx's BasePlugin.
                        TypeReference b = t.BaseType; int depth = 0;
                        while (b != null && !IsBasePlugin(b) && depth++ < 20) { var d = b.Scope == module ? b.Resolve() : null; b = d == null ? null : d.BaseType; }
                        if (IsBasePlugin(b)) found.Add(t);
                    }
                    if (found.Count == 0) return null;
                    // Each plugin class is its own mod (its GUID, its dependencies), as BepInEx loads them: a plugin
                    // depending on the second class's GUID finds it, and adding or reordering classes changes no id.
                    var mods = new List<ModInfo>();
                    foreach (var t in found)
                    {
                        var meta = t.CustomAttributes.First(a => a.AttributeType.FullName == "BepInEx.BepInPlugin");
                        Func<int, string> arg = i => meta.ConstructorArguments.Count > i ? meta.ConstructorArguments[i].Value as string : null;
                        string guid = arg(0) ?? Path.GetFileNameWithoutExtension(dll);
                        var m = new ModInfo
                        {
                            Id = IdFor(guid), Name = arg(1) ?? guid, Folder = Path.GetDirectoryName(dll), Version = ModInfo.ParseVersion(arg(2)), VersionPre = ModIds.PreOf(arg(2)),
                            Author = AssemblyText(module, "System.Reflection.AssemblyCompanyAttribute"),
                            Description = AssemblyText(module, "System.Reflection.AssemblyDescriptionAttribute") ?? "A BepInEx plugin (" + Shown(dll) + ")",
                        };
                        m.Foreign = new ForeignMod { Kind = Plugin, File = dll, Guid = guid };
                        m.Foreign.Types.Add(t.FullName);
                        var requires = new List<ModDependency>(); var optional = new List<ModDependency>(); var incompatible = new List<ModDependency>();
                        var processes = new List<string>();
                        foreach (var a in t.CustomAttributes)
                        {
                            Mono.Collections.Generic.Collection<CustomAttributeArgument> args;
                            try { args = a.ConstructorArguments; }
                            catch (Exception ex) { Log.Warn("mods: " + Shown(dll) + ": " + t.Name + "'s [" + a.AttributeType.Name + "] couldn't be read (" + ex.Message + "): ignored"); continue; }
                            var first0 = args.Count > 0 ? args[0].Value as string : null;
                            if (first0 == null) continue;
                            switch (a.AttributeType.FullName)
                            {
                                case "BepInEx.BepInDependency":
                                    bool soft = args.Count > 1 && args[1].Value is int && ((int)args[1].Value & 2) != 0;
                                    (soft ? optional : requires).Add(new ModDependency { Id = IdFor(first0) });
                                    break;
                                case "BepInEx.BepInIncompatibility": incompatible.Add(new ModDependency { Id = IdFor(first0) }); break;
                                case "BepInEx.BepInProcess": processes.Add(first0); break;
                            }
                        }
                        m.Requires = requires; m.Optional = optional; m.Incompatible = incompatible;
                        if (processes.Count > 0 && !processes.Any(p => Path.GetFileNameWithoutExtension(p).Equals("underrail", StringComparison.OrdinalIgnoreCase)))
                            m.Error = "a BepInEx plugin for another program (" + string.Join(", ", processes.ToArray()) + ")";
                        mods.Add(m);
                    }
                    if (found.Count > 1) Log.Write("mods: " + Shown(dll) + " has " + found.Count + " plugins (" + string.Join(", ", mods.Select(x => x.Id).ToArray()) + "): each is a mod of its own");
                    return mods;
                }
            }
            catch (Exception ex) { Log.Warn("mods: " + Shown(dll) + " couldn't be read (" + ex.Message + "): not loaded"); return null; }
        }

        // inGameFolder: an exe beside underrail.exe starts switched off (the player switches it on on the Mods screen): any
        // .NET program there that references the game counts, and the player may have put it there for something else
        // (a save editor, a tool). One in a folder in Mods was put there as a mod: on, as any mod.
        static ModInfo ReadLauncher(string exe, bool inGameFolder)
        {
            var name = Path.GetFileNameWithoutExtension(exe);
            if (name.Equals("underrail", StringComparison.OrdinalIgnoreCase) || !Readable(exe)) return null;
            try
            {
                using (var module = ModuleDefinition.ReadModule(exe, new ReaderParameters { ReadingMode = ReadingMode.Deferred }))
                {
                    if (module.EntryPoint == null || !module.AssemblyReferences.Any(a => a.Name.Equals("underrail", StringComparison.OrdinalIgnoreCase))) return null;
                    if (!module.GetMemberReferences().Any(r => r.Name == "get_EntryPoint" && r.DeclaringType != null && r.DeclaringType.FullName == "System.Reflection.Assembly")) return null;
                    var m = new ModInfo
                    {
                        Id = IdFor(name), Name = AssemblyText(module, "System.Reflection.AssemblyTitleAttribute") ?? AssemblyText(module, "System.Reflection.AssemblyProductAttribute") ?? name,
                        Folder = Path.GetDirectoryName(exe), Version = ModInfo.Norm(module.Assembly.Name.Version),
                        Author = AssemblyText(module, "System.Reflection.AssemblyCompanyAttribute"),
                        Description = "A launcher mod (" + Path.GetFileName(exe) + "): Works runs it inside the game, so start the game as usual",
                    };
                    m.Foreign = new ForeignMod { Kind = Launcher, File = exe };
                    m.StartsOff = inGameFolder;
                    if (inGameFolder) m.Description += " (in the game folder: starts switched off; switch it on here)";
                    return m;
                }
            }
            catch (Exception ex) { Log.Debug("mods: " + exe + ": " + ex.Message); return null; }
        }

        static string AssemblyText(ModuleDefinition module, string attribute)
        {
            var a = module.Assembly.CustomAttributes.FirstOrDefault(x => x.AttributeType.FullName == attribute);
            var s = a != null && a.ConstructorArguments.Count > 0 ? a.ConstructorArguments[0].Value as string : null;
            return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        }
        internal static string Shown(string file)
        {
            var game = Path.GetFullPath(Path.GetDirectoryName(Path.GetFullPath(ModLoader.ModsFolder))).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(file);
            return full.StartsWith(game, StringComparison.OrdinalIgnoreCase) ? full.Substring(game.Length) : full;
        }

        // A launcher and a BepInEx plugin that are the same mod (one mod shipped both ways, both installed) would patch
        // everything twice. The same mod: the launcher patches with a Harmony id the plugin uses too (written in its
        // code, or its GUID). Then only the plugin runs; the launcher's card says why.
        internal static void Twins(List<ModInfo> all)
        {
            var launchers = all.Where(m => m.Foreign != null && m.Foreign.Kind == Launcher && m.Error == null).ToList();
            if (launchers.Count == 0) return;
            var plugins = all.Where(m => m.Foreign != null && m.Foreign.Kind == Plugin && m.Enabled && m.Error == null).ToList();
            if (plugins.Count == 0) return;
            var idsOf = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            Func<string, HashSet<string>> ids = file => { HashSet<string> h; if (!idsOf.TryGetValue(file, out h)) idsOf[file] = h = HarmonyIds(file); return h; };
            foreach (var l in launchers)
            {
                var mine = ids(l.Foreign.File);
                if (mine.Count == 0) continue;
                foreach (var p in plugins)
                {
                    var shared = mine.FirstOrDefault(x => x == p.Foreign.Guid || x == "BepInEx.Plugin." + p.Foreign.Guid || ids(p.Foreign.File).Contains(x));
                    if (shared == null) continue;
                    l.Error = "the same mod as the BepInEx plugin " + p.Name + " (both patch with Harmony id " + shared + "): only the plugin runs; remove " + Path.GetFileName(l.Foreign.File) + " (" + Where(l) + ")";
                    break;
                }
            }
        }
        // The Harmony ids a DLL's code writes (new Harmony("id"), a string constant just before it).
        static HashSet<string> HarmonyIds(string file)
        {
            var found = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                using (var module = ModuleDefinition.ReadModule(file, new ReaderParameters { ReadingMode = ReadingMode.Deferred }))
                    foreach (var t in module.GetTypes())
                        foreach (var m in t.Methods.Where(x => x.HasBody))
                        {
                            var il = m.Body.Instructions;
                            for (int i = 1; i < il.Count; i++)
                            {
                                var ctor = il[i].Operand as MethodReference;
                                if (il[i].OpCode.Code != Mono.Cecil.Cil.Code.Newobj || ctor == null || ctor.DeclaringType.FullName != "HarmonyLib.Harmony") continue;
                                if (il[i - 1].OpCode.Code == Mono.Cecil.Cil.Code.Ldstr) found.Add((string)il[i - 1].Operand);
                            }
                        }
            }
            catch (Exception ex) { Log.Debug("mods: " + file + ": Harmony ids not read: " + ex.Message); }
            return found;
        }

        // Where a mod is, for messages: a foreign mod's file (several plugins can share one DLL or folder), else its folder.
        internal static string Where(ModInfo m) { return m.Foreign != null ? Shown(m.Foreign.File) : Path.GetFileName(m.Folder); }

        // Its code, as ModLoader.LoadCode does for a mod.json mod: checked, loaded into its own context (ModCompat adapts
        // it), then its plugins created and their Load called, or the launcher's Main run.
        internal static void Load(ModInfo mod)
        {
            var f = mod.Foreign;
            ModCheck.Result check;
            try { check = ModCheck.Scan(mod, f.File); }
            catch (Exception ex) { mod.Error = "couldn't check " + Path.GetFileName(f.File) + " against this Works (" + ex.Message + ")"; Log.Write("mods: " + mod.Id + " not loaded: " + mod.Error); return; }
            if (check.Error != null) { mod.Error = check.Error; Log.Write("mods: " + mod.Id + " not loaded (" + Path.GetFileName(f.File) + "): " + check.Error); return; }
            if (check.Warnings.Count > 0) mod.Warning = string.Join("; ", check.Warnings.Distinct().ToArray());
            Assembly a;
            try { a = ModCode.Load(mod, f.File, false); }
            catch (Exception ex) { mod.Error = "failed: " + ex.Message; Log.Write("mods: " + mod.Id + " failed (" + Path.GetFileName(f.File) + "): " + ex); return; }
            var handle = ContentPacks.Mod(mod);
            mod.Instance = handle;
            var before = Owners();
            try
            {
                if (f.Kind == Launcher)
                {
                    var main = a.EntryPoint;
                    if (main == null) throw new InvalidOperationException("no entry point");
                    main.Invoke(null, main.GetParameters().Length == 0 ? null : new object[] { new string[0] });
                }
                else
                {
                    var register = ModCode.SharedAssembly("BepInEx.Core").GetType("BepInEx.PluginInfo").GetMethod("Register");
                    foreach (var name in f.Types)
                    {
                        var t = a.GetType(name, true);
                        var plugin = Activator.CreateInstance(t, true);
                        register.Invoke(null, new[] { plugin, f.File });
                        t.GetMethod("Load", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null).Invoke(plugin, null);
                    }
                }
                mod.Loaded = true;
                var added = Owners().Where(kv => !before.ContainsKey(kv.Key) || before[kv.Key] < kv.Value).Select(kv => kv.Key).ToList();
                Log.Write("mods: loaded " + mod.Id + " " + mod.VersionText + " (" + f.Kind + ", " + Shown(f.File) + ")" + (added.Count > 0 ? ", Harmony ids: " + string.Join(", ", added.ToArray()) : ""));
            }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                mod.Error = "failed: " + inner.Message;
                mod.Loaded = false;
                Log.Write("mods: " + mod.Id + " failed (" + f.Kind + ", " + Path.GetFileName(f.File) + "): " + inner);
                // What it patched before failing goes too (Harmony ids new in this load), so "failed" means not running.
                foreach (var owner in Owners().Keys.Where(k => !before.ContainsKey(k)).ToList())
                    try { new HarmonyLib.Harmony("UnderRailWorks.foreign").UnpatchAll(owner); Log.Write("mods: " + mod.Id + ": its patches (Harmony id " + owner + ") removed"); }
                    catch (Exception ux) { Log.Warn("mods: " + mod.Id + ": unpatching " + owner + ": " + ux.Message); }
            }
        }

        // Harmony owner -> how many methods it patches.
        static Dictionary<string, int> Owners()
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            try
            {
                foreach (var m in HarmonyLib.Harmony.GetAllPatchedMethods())
                {
                    var info = HarmonyLib.Harmony.GetPatchInfo(m);
                    if (info == null) continue;
                    foreach (var o in info.Owners) { int n; d.TryGetValue(o, out n); d[o] = n + 1; }
                }
            }
            catch { }
            return d;
        }
    }
}
