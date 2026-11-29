// UnderRailWorks: reloading a mod's code while the game runs (for modders: change the code, build, see it in game).
//   works.reload <mod id>      the mod's DLL(s) loaded again now
//   works.reload code          every mod whose DLL changed since it was loaded
//   HotReload=1 in UnderRailWorks.ini: changed DLLs are reloaded by themselves (checked every second), and mods load
//   into collectible load contexts from the start, so an old version's memory can be freed.
// A reload: the mod's Unload() (WorksMod), then everything Works knows it registered goes (hook handlers, Harmony
// patches, console commands, area triggers, loot and store rules, dialog patches, interface it added, its windows, HUD
// parts, new-game options, its settings page, provided API, abilities, skills, recipes), the new DLL is loaded from
// memory (the file stays free for the next build) in its own collectible AssemblyLoadContext, Load() and PostLoad()
// run, and a running game catches it up: its GameStarted, ZoneLoaded and HudCreated handlers run once.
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

    // Mods' assemblies: plain LoadFrom, or (reloads, HotReload=1) from memory into a collectible AssemblyLoadContext.
    static class ModCode
    {
        static readonly Type Alc = typeof(object).Assembly.GetType("System.Runtime.Loader.AssemblyLoadContext");
        static readonly MethodInfo FromStream = Alc == null ? null : Alc.GetMethod("LoadFromStream", new[] { typeof(Stream) });
        static readonly MethodInfo UnloadMethod = Alc == null ? null : Alc.GetMethod("Unload", Type.EmptyTypes);
        internal static bool CanReload { get { return FromStream != null && UnloadMethod != null; } }

        // By simple name, for other assemblies referring to a mod's (the AssemblyResolve handler asks here first).
        internal static readonly Dictionary<string, Assembly> ByName = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, object> contexts = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Dictionary<string, List<Assembly>> Assemblies = new Dictionary<string, List<Assembly>>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Dictionary<string, DateTime> Stamps = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        internal static DateTime Stamp(ModInfo mod)
        {
            try { return Directory.GetFiles(mod.Folder, "*.dll").Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max(); }
            catch { return DateTime.MinValue; }
        }

        internal static Assembly Load(ModInfo mod, string dll, bool collectible)
        {
            Assembly a;
            if (collectible && CanReload)
            {
                object ctx;
                if (!contexts.TryGetValue(mod.Id, out ctx))
                    contexts[mod.Id] = ctx = Activator.CreateInstance(Alc, new object[] { "UnderRailWorks." + mod.Id + "." + DateTime.UtcNow.Ticks, true });
                using (var s = new MemoryStream(File.ReadAllBytes(dll))) a = (Assembly)FromStream.Invoke(ctx, new object[] { s });
            }
            else a = Assembly.LoadFrom(dll);
            ByName[a.GetName().Name] = a;
            List<Assembly> list;
            if (!Assemblies.TryGetValue(mod.Id, out list)) Assemblies[mod.Id] = list = new List<Assembly>();
            list.Add(a);
            return a;
        }

        // The mod's code is no longer used: its context may be collected (once nothing refers to its types).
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
                try { UnloadMethod.Invoke(ctx, null); } catch (Exception ex) { Log.Warn("reload: " + mod.Id + ": unloading its old code: " + ex.Message); }
            }
            return old;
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
        static bool Reloadable(ModInfo m) { return (m.Loaded || FailedInCode(m)) && m.Entry == null; }

        internal static string Reload(string id)
        {
            var mod = ModLoader.Find(id);
            if (mod == null) return "no mod " + id;
            if (mod.Entry != null) return mod.Id + " starts from its mod.json entry and has no Unload: restart the game to load it again";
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
            if (!mod.Loaded)
            {
                try { DataOverlayFiles.ForgetFolder(mod.Id); } catch (Exception ex) { Log.Warn("data: " + ex.Message); }     // as for a mod that failed at the start
                return mod.Id + " failed to load again: " + mod.Error;
            }
            if (mod.LoadIndex < 0) mod.LoadIndex = ModLoader.Mods.Max(m => m.LoadIndex) + 1;     // it had failed: after the others
            CatchUp(mod.Id);
            var reloaded = mod.Id;
            if (Mods.Reloaded.Any) Mods.Reloaded.Run(h => h(reloaded));
            return "reloaded " + mod.Id + " " + mod.VersionText + (removedUi > 0 ? " (" + removedUi + " interface element(s) of the old code removed)" : "");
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
                Log.Always("mods: switched off " + mod.Id + " for the next start (it starts and stops only with the game: " + (mod.Entry != null ? "entry" : "patcher") + ")");
                return null;
            }
            if (!mod.Loaded) { if (mod.ReadError == null) mod.Error = null; mod.RestartPending = false; return null; }
            var was = ModScope.Current;
            try
            {
                ModScope.Current = mod.Id;
                if (mod.Instance != null) try { mod.Instance.Unload(); } catch (Exception ex) { Log.Warn("mods: " + mod.Id + ": its Unload failed: " + ex); }
                ModScope.Current = was;
                Forget(mod);
                try { World.ForgetPlacements(mod.Id); } catch (Exception ex) { Log.Warn("mods: " + mod.Id + ": placements: " + ex.Message); }
                ModConfig.Forget(ModCode.Release(mod));
            }
            finally { ModScope.Current = was; }
            mod.Instance = null; mod.Loaded = false; mod.LoadIndex = -1; mod.Error = null;
            var left = ModScope.LeftBy(mod.Id);
            Translations.Forget();     // its i18n/<other mod> files no longer count
            Log.Always("mods: switched off " + mod.Id + (left.Length > 0 ? " (" + string.Join(", ", left) + " stay until a restart)" : ""));
            return null;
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
        internal static string SwitchOn(ModInfo mod, List<ModInfo> alsoOn = null)
        {
            if (Hud.Exists) return "mods are switched on and off from the main menu";
            if (mod.Loaded && mod.Enabled) return null;     // (Loaded and not Enabled: a NeedsRestart mod switched off for the next start)
            if (mod.ReadError != null) return mod.ReadError;
            foreach (var m in ModLoader.Mods.Where(m => m.Loaded))
            {
                if (mod.Incompatible.Any(d => d.Id.Equals(m.Id, StringComparison.OrdinalIgnoreCase) && (d.Min == null || (m.Version != null && m.Version >= d.Min)))
                    || m.Incompatible.Any(d => d.Id.Equals(mod.Id, StringComparison.OrdinalIgnoreCase) && (d.Min == null || (mod.Version != null && mod.Version >= d.Min))))
                    return "incompatible with " + m.Name + " (switch one off)";
            }
            foreach (var d in mod.Requires)
            {
                var dep = ModLoader.Find(d.Id);
                if (dep == null) return "needs " + d.Id + " (not installed)";
                if (d.Min != null && (dep.Version == null || dep.Version < d.Min)) return "needs " + dep.Name + " " + d.Min + "+ (" + (dep.Version == null ? "?" : dep.VersionText) + " installed)";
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
                Log.Always("mods: switched on " + mod.Id + (mod.Loaded ? " (still running)" : " for the next start (it starts only with the game: " + (mod.Entry != null ? "entry" : "patcher") + ")"));
                return null;
            }
            ModLoader.SetEnabled(mod.Id, true);
            mod.Enabled = true; mod.Error = null; mod.Instance = null;
            ModLoader.AddFolder(mod.Folder);
            var was = ModScope.Current;
            try
            {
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
            if (!mod.Loaded) { if (mod.Error == null) mod.Error = "failed to load"; mod.LoadIndex = -1; return mod.Error; }
            mod.LoadIndex = ModLoader.Mods.Max(m => m.LoadIndex) + 1;     // after the mods already loaded (its place by the rules from the next start)
            Translations.Forget();     // its i18n/<other mod> files count now
            Log.Always("mods: switched on " + mod.Id + " " + mod.VersionText);
            var on = mod.Id;
            if (Mods.Reloaded.Any) Mods.Reloaded.Run(h => h(on));     // mods that use its API (optional) ask again
            return null;
        }

        // A game is running: the reloaded mod's handlers for how it started.
        static void CatchUp(string id)
        {
            if (World.Player == null) return;
            GameEvents.GameStarted.RunFor(id, h => h());
            var zone = World.ZoneId;
            if (zone != null) GameEvents.ZoneLoaded.RunFor(id, h => h(zone, false));
            var root = Hud.Root;
            if (root != null) UiEvents.HudCreated.RunFor(id, h => h(root));
        }

        // Everything the mod registered through Works. Returns how many interface elements went.
        internal static int Forget(ModInfo mod)
        {
            var id = mod.Id;
            List<IModOwned> hooks;
            lock (ModScope.Hooks) hooks = ModScope.Hooks.ToList();
            foreach (var h in hooks) h.RemoveOwner(id);
            try { new HarmonyLib.Harmony("UnderRailWorks.reloader").UnpatchAll("UnderRailWorks." + id); }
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
            step("settings page", () => ModOptions.Forget(id));
            step("abilities", () => { Abilities.All.RemoveAll(a => a.Owner != null && a.Owner.Id == id); AbilityBars.Dirty = true; });
            step("skills", () => { CustomStats.AbilityList.RemoveAll(a => a.Owner != null && a.Owner.Id == id); CustomStats.SkillList.RemoveAll(s => s.Owner != null && s.Owner.Id == id); });
            step("recipes", () => Crafting.Recipes.RemoveAll(r => r.Owner != null && r.Owner.Id == id));
            return ui;
        }
    }
}
