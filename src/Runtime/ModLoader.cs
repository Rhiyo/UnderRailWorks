// UnderRailWorks: loads mods from Mods\<folder>\ in the game folder (64-bit mode only).
// Each mod may have a mod.json manifest (readable JSON; everything optional):
//   { "id": "WallVision", "name": "Wall Vision", "version": "1.0.0", "author": "...", "description": "...",
//     "works": "0.9", "requires": ["OtherMod >= 1.2"], "optional": ["SomeMod"], "sortAfter": [], "sortBefore": [],
//     "incompatible": ["Rival@2.0"], "homepage": "https://...", "issues": "https://...", "license": "MIT", "game": "1.3.1.2",
//     "multiplayer": "both", "expansions": ["Expedition"], "updateKeys": ["GitHub:owner/repo", "Nexus:123"] }
// icon.png in the folder is shown in the Mods tab.
// works: the Works API version the mod was built for (WorksApi.Version: same major, at least that minor).
// As tModLoader's build.txt: requires = modReferences (must be present, on and at least that version, and is loaded
// first), optional = weakReferences (loaded first when present), sortAfter / sortBefore = load order only (the player
// can change the rest: the main menu's Mods screen, mods.ini "@order"). multiplayer: "both" (default; everyone in a multiplayer game needs it, same version) or
// "client" (only this player's screen: a minimap, a HUD layout).
// expansions: the game's expansions the mod needs ("Expedition" / "xpbl", "Heavy Duty" / "xphw"): without one installed
// it isn't loaded, and the Mods screen says which is missing.
// The id defaults to the folder name, the version to the DLL's.
// A mod's code: one public class deriving from WorksMod (WorksMod.cs: Load, then PostLoad once every mod has
// loaded), or, minimal, any public class with a static OnLoad(Harmony) or OnLoad(Harmony, Action<string> log), or
// the static method mod.json's "entry" names (Namespace.Type.Method; no Unload, so switched only with a restart).
// mod.json "patcher": a preloader patcher in the mod's patchers\ folder, run by the launcher before the game loads
// (src/Installer/ModPatchers.cs); its result is in UnderRailWorks.cache\patchers.txt (PatcherResults).
// Mods\mods.ini switches mods on and off (<id>=0; the main menu's Mods screen writes it, and switches them at once).
// A mod whose requirements aren't met, or that fails, is skipped with the reason shown in the Mods tab.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// A mod named in another's mod.json ("requires", "optional", "incompatible"), with a lowest version (for
// "incompatible": the version from which on it clashes).
public sealed class ModDependency
{ internal ModDependency() { }
    // The other mod's id, as written before ">=" or "@".
    public string Id { get; internal set; }
    public Version Min { get; set; }     // null: any version
    public override string ToString() { return Min == null ? Id : Id + " " + ModInfo.Text(Min) + "+"; }
    // "OtherMod", "OtherMod >= 1.2" (as Factorio's and npm's manifests write a minimum) or "OtherMod@1.2" (the same).
    internal static ModDependency Parse(string text)
    {
        text = text ?? "";
        int ge = text.IndexOf(">=", StringComparison.Ordinal), at = text.IndexOf('@');
        int cut = ge >= 0 ? ge : at, skip = ge >= 0 ? 2 : 1;
        var d = new ModDependency { Id = (cut < 0 ? text : text.Substring(0, cut)).Trim() };
        if (cut >= 0) d.Min = ModInfo.ParseVersion(text.Substring(cut + skip));
        return d;
    }
}

// A mod as Works found it: its mod.json (id, name, author, version...), whether it is enabled, and its errors.
public sealed class ModInfo
{ internal ModInfo() { }
    // mod.json "id", or the folder's name.
    public string Id { get; internal set; }
    // mod.json "name", or the id.
    public string Name { get; internal set; }
    // The mod's folder (full path) under ModLoader.ModsFolder.
    public string Folder { get; internal set; }
    // mod.json "author" (null: not given).
    public string Author { get; internal set; }
    // mod.json "description" (null: not given).
    public string Description { get; internal set; }
    // Why the mod isn't loaded, for a player (e.g. "needs OtherMod 1.2+ (switched off)", "mod.json: ...",
    // "needs the 64-bit mode", "failed: ..."); null when nothing is wrong. Switched-off mods usually have none.
    public string Error { get; internal set; }
    // A problem found when the mod was read (its mod.json, its id, a second folder with the same id): switching it
    // on from the Mods screen can't fix it.
    internal string ReadError;
    // Loaded, but something to know (it uses Works' internals or the game's own code: it may break with an update).
    public string Warning { get; internal set; }
    // mod.json "version" (always major.minor.build.revision), or the version of its main DLL; null: neither.
    public Version Version { get; internal set; }
    // mod.json "works": the Works API version it was built for (null: not given). Information only (WorksApi).
    public Version Works { get; internal set; }
    internal WorksMod Instance { get; set; }
    // Switched on (mods.ini, the Mods screen) and not switched off in a mod manager. Enabled mods can still fail to
    // load: see Loaded and Error.
    public bool Enabled { get; internal set; }
    // mod.json "startsOff": true: switched off until the player switches it on (gameplay rules, difficulty changes).
    public bool StartsOff { get; internal set; }
    // Its code is running: Load (and, at startup, PostLoad) succeeded, or it has no DLL. False when off or failed.
    public bool Loaded { get; internal set; }
    // mod.json "requires": mods that must be installed, switched on, at least that version and loadable; they load
    // first.
    public IReadOnlyList<ModDependency> Requires { get; internal set; } = new List<ModDependency>();
    // mod.json "optional": mods loaded before this one when present; not needed.
    public IReadOnlyList<ModDependency> Optional { get; internal set; } = new List<ModDependency>();
    // mod.json "sortAfter": ids of mods this one loads after when they are present (load order only).
    public IReadOnlyList<string> SortAfter { get; internal set; } = new List<string>();
    // mod.json "sortBefore": ids of mods this one loads before when they are present (load order only).
    public IReadOnlyList<string> SortBefore { get; internal set; } = new List<string>();
    // mod.json "incompatible": while one of these (at least that version) is switched on and loadable, this mod
    // isn't loaded ("incompatible with ...").
    public IReadOnlyList<ModDependency> Incompatible { get; internal set; } = new List<ModDependency>();
    // mod.json "homepage" (null: not given), shown in the Mods screen.
    public string Homepage { get; internal set; }
    // mod.json "issues": where to report problems (null: not given).
    public string Issues { get; internal set; }
    // mod.json "license" (null: not given), shown in the Mods screen.
    public string License { get; internal set; }
    // mod.json "game": the game version it was made for, e.g. "1.3.1.2" (null: not given). Shown, not enforced.
    public string Game { get; internal set; }
    // Switched off in a mod manager (its files renamed *.old, as r2modman does): listed, never loaded; switched on there.
    public bool ManagedOff { get; internal set; }
    // mod.json "updateKeys": where it's published, for update checks ("GitHub:owner/repo", "GitHub:owner/repo@Prefix",
    // "Nexus:123"; UpdateCheck.cs).
    public IReadOnlyList<string> UpdateKeys { get; internal set; } = new List<string>();
    // mod.json "expansions": the game's expansion ids it needs ("xpbl" Expedition, "xphw" Heavy Duty).
    public IReadOnlyList<string> Expansions { get; internal set; } = new List<string>();
    // mod.json "multiplayer": "client": only changes this player's own screen (a minimap, the HUD's layout), so players
    // in one multiplayer game needn't all have it. "both" (the default): everyone in the game needs it, same version.
    public bool ClientOnly { get; internal set; }
    // mod.json "entry": "Namespace.Type.Method", the public static method Works calls once to start a mod that has no
    // WorksMod class (a plain Harmony mod), taking nothing, a HarmonyLib.Harmony (its own, "UnderRailWorks.<id>") or a
    // string ("UnderRailWorks"). Null: not given (Works looks for a WorksMod class or OnLoad). Such a mod has no
    // Unload: it starts and stops only with the game (NeedsRestart).
    public string Entry { get; internal set; }
    // mod.json "patcher": "Namespace.Type", a class in a DLL in the mod's patchers folder whose static
    // Patch(Mono.Cecil.ModuleDefinition) (or Patch(Mono.Cecil.AssemblyDefinition)) rewrites the game's code before
    // the game loads (a preloader patcher; the launcher runs it when it builds the patched game, while the mod is
    // switched on; src/Installer/ModPatchers.cs). Null: none. It runs only at the game's start (NeedsRestart). It runs
    // for every mod switched on in mods.ini, before Works reads the rest of mod.json: requires, incompatible, works,
    // game and expansions aren't checked first, so it runs even when Works then doesn't load the mod for one of them.
    public string Patcher { get; internal set; }
    // True when the mod's code starts only when the game starts (an Entry or a Patcher): switching it on or off
    // (ModLoader.SwitchOn / SwitchOff, the Mods screen) takes effect at the next start, and it can't be reloaded while
    // the game runs when it has an Entry.
    public bool NeedsRestart { get { return Entry != null || Patcher != null; } }
    // Switched on or off since the game started, waiting for a restart (NeedsRestart, or a requirement that is): Enabled
    // is what the next start does.
    internal bool RestartPending;
    // Where it is in the load order (0 first); -1 not loaded.
    public int LoadIndex { get; internal set; } = -1;
    // The mod's icon (icon.png in its folder), or null.
    public string Icon { get { var f = Path.Combine(Folder, "icon.png"); return File.Exists(f) ? f : null; } }
    // Handlers of this mod that failed while the game ran (HookBase), for the main menu's Mods screen.
    public int Failures { get; internal set; }
    // The last of those failures ("<hook>: <exception type>: <message>"); null: none.
    public string LastFailure { get; internal set; }

    // "1.2", "1.2.0", "v1.2", "1.2.0-beta" (the suffix is ignored): always major.minor.build.revision, missing parts 0, so
    // "1.2" and "1.2.0" are equal (System.Version alone says 1.2 < 1.2.0).
    internal static Version ParseVersion(string s)
    {
        Version v;
        s = (s ?? "").Trim();
        if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
        int cut = s.IndexOfAny(new[] { '-', '+', ' ' });
        if (cut > 0) s = s.Substring(0, cut);
        if (s.Length > 0 && s.IndexOf('.') < 0) s += ".0";
        return Version.TryParse(s, out v) ? Norm(v) : null;
    }
    internal static Version Norm(Version v) { return v == null ? null : new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision)); }
    // Letters, digits, '.', '_' and '-': ids go into mods.ini lines, @order lists, file names and Harmony ids.
    internal static bool ValidId(string id) { return !string.IsNullOrEmpty(id) && id.All(c => c < 128 && (char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-')); }
    // Version as text ("1.2.0"; the revision only when it isn't 0); "" when there is no version.
    public string VersionText { get { return Text(Version); } }
    // 1.2.0 (major.minor.build, the revision only when it isn't 0).
    internal static string Text(Version v) { v = Norm(v); return v == null ? "" : v.Revision > 0 ? v.ToString() : v.ToString(3); }
    // The version of the DLL that holds the mod's code: the one named after the folder or id, else the only one, else
    // the first that isn't a library it ships (Newtonsoft.Json.dll...). Null: no DLL.
    internal static string MainDll(string folder, string id)
    {
        string[] dlls;
        try { dlls = Directory.GetFiles(folder, "*.dll"); } catch { return null; }
        if (dlls.Length == 0) return null;
        return dlls.FirstOrDefault(d => Path.GetFileNameWithoutExtension(d).Equals(id, StringComparison.OrdinalIgnoreCase))
            ?? dlls.FirstOrDefault(d => Path.GetFileNameWithoutExtension(d).Equals(Path.GetFileName(folder), StringComparison.OrdinalIgnoreCase))
            ?? (dlls.Length == 1 ? dlls[0] : null);
    }
}

// A saved mod profile as ModLoader.ReadProfile read it: which mods it switches on or off, and their order.
public sealed class ModProfile
{
    internal ModProfile(string name, Dictionary<string, bool> switches, List<string> order)
    {
        Name = name; Switches = new System.Collections.ObjectModel.ReadOnlyDictionary<string, bool>(switches); Order = order.AsReadOnly();
    }
    // The profile's name (its file's, Mods/profiles/<name>.ini).
    public string Name { get; private set; }
    // Mod id (any case) -> true for on, false for off: every mod the profile names, installed here or not.
    public IReadOnlyDictionary<string, bool> Switches { get; private set; }
    // The load order it sets, mod ids first to last; empty: it leaves the order to the mods' own rules.
    public IList<string> Order { get; private set; }
}

// Every mod folder Works found, in load order, and where mods come from.
public static class ModLoader
{
    // "Expedition" / "xpbl", "Heavy Duty" / "HeavyDuty" / "xphw": the game's id.
    internal static string ExpansionId(string s)
    {
        var k = (s ?? "").Trim().ToLowerInvariant().Replace(" ", "");
        return k == "expedition" ? "xpbl" : k == "heavyduty" ? "xphw" : k;
    }
    internal static string ExpansionName(string id) { return id == "xpbl" ? "Expedition" : id == "xphw" ? "Heavy Duty" : id; }

    // The game's Mods folder, or the one a mod manager passes on the command line: --mods-path <folder> (r2modman and
    // other profile-based managers keep each profile's mods outside the game). Under Proton a Linux path ("/home/...")
    // is taken as Wine's Z: drive.
    public static readonly string ModsFolder = ModsFolderFromArgs() ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mods");
    // The mods come from a mod manager (--mods-path): it installs, updates and removes them; Works switches and orders.
    public static readonly bool Managed = ModsFolderFromArgs() != null;
    static string ModsFolderFromArgs()
    {
        try
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string v = null;
                if (args[i] == "--mods-path" && i + 1 < args.Length) v = args[i + 1];
                else if (args[i].StartsWith("--mods-path=")) v = args[i].Substring("--mods-path=".Length);
                if (string.IsNullOrEmpty(v)) continue;
                v = v.Trim('"');
                if (v.StartsWith("/") && Path.DirectorySeparatorChar == '\\') v = "Z:" + v.Replace('/', '\\');
                return Path.GetFullPath(v);
            }
        }
        catch { }
        return null;
    }
    static string ListPath { get { return Path.Combine(ModsFolder, "mods.ini"); } }
    // Every mod found (loaded or not): the ones that could load in load order, then the rest (off or failing at the
    // start) by name; folders added with the Mods screen's Refresh come after. Read-only to mods.
    public static IReadOnlyList<ModInfo> Mods { get { return view; } }
    internal static readonly List<ModInfo> All = new List<ModInfo>();
    static readonly System.Collections.ObjectModel.ReadOnlyCollection<ModInfo> view = new System.Collections.ObjectModel.ReadOnlyCollection<ModInfo>(All);
    static readonly List<string> Folders = new List<string>();

    // The mod with this id (any case), loaded or not; null: none found.
    public static ModInfo Find(string id) { return All.FirstOrDefault(m => m.Id.Equals(id, StringComparison.OrdinalIgnoreCase)); }
    // A mod with this id (any case) is loaded and running; false when missing, off or failed.
    public static bool IsLoaded(string id) { var m = Find(id); return m != null && m.Loaded; }

    // No mods at all: Works' own interface still (the main menu's Mods screen saying how to add some, Options -> Works).
    static void NoMods()
    {
        Log.Write("mods: none installed");
        try { UiHooks.Install(); } catch (Exception ex) { WorksHealth.Fail("interface"); Log.Error("UnderRailWorks: UI hooks failed: " + ex); }
    }
    internal static void Init()
    {
        if (ModsFolder != Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mods")) Log.Write("mods: from " + ModsFolder + " (--mods-path)");
        if (!Directory.Exists(ModsFolder))
        {
            if (ModsFolderFromArgs() != null) { Log.Write("mods: " + ModsFolder + " (--mods-path) doesn't exist: no mods"); NoMods(); return; }
            // A new install: the folder players put mods in (Works ships none).
            try { Directory.CreateDirectory(ModsFolder); } catch (Exception ex) { Log.Warn("mods: can't make " + ModsFolder + ": " + ex.Message); NoMods(); return; }
        }
        HashSet<string> listed;
        var off = Disabled(out listed);
        var all = Directory.GetDirectories(ModsFolder).OrderBy(d => d, StringComparer.OrdinalIgnoreCase).Select(Read).ToList();
        foreach (var m in all) m.Enabled = !off.Contains(m.Id) && !m.ManagedOff;
        // Two folders with one id (an old copy left beside a new one): only the first loads.
        foreach (var g in all.GroupBy(m => m.Id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            foreach (var m in g.Skip(1)) if (m.Error == null) m.Error = "the same id as the mod in " + Path.GetFileName(g.First().Folder) + " (remove one of the two folders)";
        foreach (var m in all.Where(m => m.Error == null && !ModInfo.ValidId(m.Id))) m.Error = "its id \"" + m.Id + "\" may only use letters, digits, '.', '_' and '-'";
        foreach (var m in all) m.ReadError = m.Error;
        // "startsOff" mods (gameplay changes a player should choose) that mods.ini doesn't name yet: off, written down
        // so the Mods tab and the file show it.
        foreach (var m in all.Where(m => m.StartsOff && !listed.Contains(m.Id))) { m.Enabled = false; SetEnabled(m.Id, false); Log.Write("mods: " + m.Id + " starts switched off (switch it on from the main menu's Mods screen)"); }
        if (all.Count == 0) { NoMods(); return; }
        if (IntPtr.Size != 8)
        {
            foreach (var m in all) m.Error = "needs the 64-bit mode";
            All.AddRange(all);
            Log.Write("mods: not loaded, they need the 64-bit mode");
            return;
        }
        // Expansions first: a mod refused for one takes the mods that require it along (CheckRequirements).
        foreach (var m in all.Where(m => m.Enabled && m.Error == null && m.Expansions.Count > 0))
        {
            // As the game checks (dk2): a marker file data\Expansions\<id>. Its own check needs the game's services,
            // which don't exist yet when mods load.
            var missing = m.Expansions.Where(x => !UnderRailWorks.Expansions.IsInstalled(x)).ToList();
            if (missing.Count > 0) m.Error = "needs the expansion" + (missing.Count > 1 ? "s " : " ") + string.Join(" and ", missing.Select(ExpansionName).ToArray());
        }
        PatcherResults(all);
        CheckRequirements(all);
        PlayerOrder = ReadPlayerOrder();
        var order = Order(all.Where(m => m.Enabled && m.Error == null).ToList());
        All.AddRange(order);
        All.AddRange(all.Except(order).OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase));
        Log.Write("mods: load order: " + string.Join(", ", order.Select(m => m.Id).ToArray()));
        foreach (var m in all.Where(m => m.Error != null)) Log.Write("mods: " + m.Id + " not loaded: " + m.Error);
        foreach (var m in order) { var note = WorksVersionNote(m); if (note != null) Log.Write("mods: " + m.Id + ": " + note + "; checked against this one when it loads"); }
        foreach (var m in all.Where(m => !m.Enabled)) Log.Write("mods: " + m.Id + " is switched off");

        try { GameNames.Check(); } catch (Exception ex) { Log.Error("UnderRailWorks: game names check failed: " + ex); }
        // The Harmony Works itself runs on (the launcher loads it from UnderRailWorks.cache first: a mod's zip may have
        // put an older 0Harmony.dll in the game folder). Mods built against any 2.x get this one.
        Assembly harmony;
        try { harmony = typeof(HarmonyLib.Harmony).Assembly; }
        catch (Exception ex) { Log.Warn("mods: can't load Harmony: " + ex.Message); foreach (var m in order) m.Error = "Harmony missing"; return; }
        Type harmonyType = harmony.GetType("HarmonyLib.Harmony", true);
        Log.Write("mods: Harmony " + harmony.GetName().Version);
        try { UiHooks.Install(); } catch (Exception ex) { WorksHealth.Fail("interface"); Log.Error("UnderRailWorks: UI hooks failed: " + ex); }

        // A mod's own dependencies sit in its folder (or a required mod's).
        AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            if (name == "0Harmony") return harmony;
            Assembly mine;
            if (ModCode.ByName.TryGetValue(name, out mine)) return mine;     // a mod's own (maybe loaded from memory)
            foreach (string folder in Folders)
            {
                string path = Path.Combine(folder, name + ".dll");
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        };
        Folders.AddRange(order.Select(m => m.Folder));
        foreach (var mod in order)
        {
            // A required mod that failed while loading takes its dependents with it.
            var failed = mod.Requires.Select(d => Find(d.Id)).FirstOrDefault(d => d != null && !d.Loaded);
            if (failed != null) { mod.Error = "needs " + failed.Name + " (it failed to load)"; Log.Write("mods: " + mod.Id + " not loaded: " + mod.Error); continue; }
            LoadCode(mod, FixSettings.HotReload);
        }
        try { UpdateCheck.Start(); } catch (Exception ex) { Log.Warn("updates: " + ex.Message); }
        // Their data folders over the game's (loaded mods, load order), before the game reads any of its data.
        try { DataOverlayFiles.Use(order.Where(m => m.Loaded)); } catch (Exception ex) { Log.Warn("data: " + ex.Message); }
        Log.Write("mods: checked " + ModCheck.Count + " DLLs against this Works in " + (int)ModCheck.Time + " ms");
        // Content packs (content/*.json), after every mod's code: packs may use conditions and effects a DLL registered.
        foreach (var mod in order.Where(m => m.Loaded))
        {
            ModScope.Current = mod.Id;     // what the pack registers is the mod's (forgotten when it's reloaded)
            try { ContentPacks.Load(mod); } catch (Exception ex) { Log.Warn("content: " + mod.Id + ": " + ex.Message); }
            ModScope.Current = null;
            try { AssetStore.ScanTexturePack(mod); } catch (Exception ex) { Log.Warn("assets: " + mod.Id + ": " + ex.Message); }
        }
        // PostLoad: after every mod's Load, in the same order.
        foreach (var mod in order.Where(m => m.Loaded && m.Instance != null))
        {
            ModScope.Current = mod.Id;
            try { mod.Instance.PostLoad(); }
            catch (Exception ex) { mod.Error = "PostLoad failed: " + ex.Message; mod.Loaded = false; Log.Write("mods: " + mod.Id + " PostLoad failed: " + ex); Unregister(mod); }
        }
        ModScope.Current = null;
        Translations.Forget();     // texts asked for during Load were looked up before later mods (translators) had loaded
        // A mod whose requirement failed in PostLoad goes too (and so on down), so nothing runs against a missing mod.
        for (bool more = true; more; )
        {
            more = false;
            foreach (var mod in order.Where(m => m.Loaded))
            {
                var gone = mod.Requires.Select(d => Find(d.Id)).FirstOrDefault(d => d != null && !d.Loaded);
                if (gone == null) continue;
                mod.Error = "needs " + gone.Name + " (it failed to load)"; mod.Loaded = false; more = true;
                Log.Write("mods: " + mod.Id + " unloaded: " + mod.Error);
                Unregister(mod);
            }
        }
        foreach (var mod in All.Where(m => !m.Loaded)) mod.LoadIndex = -1;
        ListMods();
    }

    // The log's mods list, once loading is done: every installed mod, in load order, with its version and state.
    static void ListMods()
    {
        var shown = All.Where(m => m.Loaded).OrderBy(m => m.LoadIndex).Concat(All.Where(m => !m.Loaded)).ToList();
        Log.Always("mods: " + shown.Count(m => m.Loaded) + " of " + shown.Count + " installed loaded, from " + ModsFolder);
        foreach (var m in shown)
            Log.Always("mods:   " + m.Id + " " + m.VersionText + (m.Loaded ? "" : !m.Enabled ? " (off)" : " (not loaded: " + (m.Error ?? "?") + ")"));
    }

    static readonly string[] ManifestKeys = { "id", "name", "version", "author", "description", "works", "requires", "optional", "sortAfter", "sortBefore", "incompatible", "homepage", "issues", "license", "game", "expansions", "updateKeys", "startsOff", "multiplayer", "entry", "patcher" };

    static ModInfo Read(string folder)
    {
        var m = new ModInfo { Folder = folder, Id = Path.GetFileName(folder), Name = Path.GetFileName(folder) };
        string manifest = Path.Combine(folder, "mod.json");
        if (!File.Exists(manifest))
        {
            // Switched off by a mod manager: r2modman renames every file of a disabled mod to *.old.
            string[] files; try { files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories); } catch { files = new string[0]; }
            if (files.Length > 0 && files.All(f => f.EndsWith(".old", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    var o = File.Exists(manifest + ".old") ? Json.Parse(File.ReadAllText(manifest + ".old")) as Dictionary<string, object> : null;
                    object v;
                    if (o != null && o.TryGetValue("id", out v) && v != null) m.Id = v.ToString();
                    if (o != null && o.TryGetValue("name", out v) && v != null) m.Name = v.ToString(); else m.Name = m.Id;
                    if (o != null && o.TryGetValue("version", out v) && v != null) m.Version = ModInfo.ParseVersion(v.ToString());
                }
                catch { }
                m.ManagedOff = true;
                m.Error = "switched off in your mod manager";
            }
            return m;
        }
        try
        {
            var o = Json.Parse(File.ReadAllText(manifest)) as Dictionary<string, object>;
            if (o == null) throw new FormatException("not a JSON object");
            // A key Works doesn't know is most likely a typo ("require" for "requires"): said, so it isn't silently ignored.
            var unknown = o.Keys.Where(k => !Array.Exists(ManifestKeys, x => x.Equals(k, StringComparison.OrdinalIgnoreCase))).ToList();     // read ignoring case, so checked that way
            if (unknown.Count > 0) Log.Write("mods: " + Path.GetFileName(folder) + "/mod.json: unknown key" + (unknown.Count > 1 ? "s " : " ") + string.Join(", ", unknown.ToArray())
                + " (ignored; known: " + string.Join(", ", ManifestKeys) + ")");
            Func<string, string> str = k => { object v; return o.TryGetValue(k, out v) && v != null ? v.ToString() : null; };
            Func<string, List<string>> list = k => { object v; return o.TryGetValue(k, out v) && v is List<object> l ? l.Where(x => x != null).Select(x => x.ToString()).ToList() : new List<string>(); };
            m.Id = str("id") ?? m.Id;
            m.Name = str("name") ?? m.Id;
            m.Author = str("author");
            m.Description = str("description");
            m.Version = ModInfo.ParseVersion(str("version"));
            m.Works = ModInfo.ParseVersion(str("works"));
            m.Requires = list("requires").Select(ModDependency.Parse).ToList();
            m.Optional = list("optional").Select(ModDependency.Parse).ToList();
            m.SortAfter = list("sortAfter");
            m.SortBefore = list("sortBefore");
            m.Incompatible = list("incompatible").Select(ModDependency.Parse).ToList();
            m.Homepage = str("homepage");
            m.StartsOff = str("startsOff") != null && str("startsOff").Equals("true", StringComparison.OrdinalIgnoreCase);
            m.Issues = str("issues");
            m.License = str("license");
            var mp = (str("multiplayer") ?? "both").Trim().ToLowerInvariant();
            if (mp != "both" && mp != "client") Log.Write("mods: " + m.Id + "/mod.json: multiplayer \"" + mp + "\" isn't both or client (taken as both)");
            m.ClientOnly = mp == "client";
            m.UpdateKeys = list("updateKeys");
            m.Expansions = list("expansions").Select(ExpansionId).ToList();
            foreach (var x in m.Expansions.Where(x => !UnderRailWorks.Expansions.Known.Contains(x))) Log.Write("mods: " + m.Id + "/mod.json: expansion \"" + x + "\" isn't one the game knows (Expedition, Heavy Duty)");
            m.Game = str("game");     // the game versions it was made for, e.g. "1.3.1.2" (shown, not enforced)
            m.Entry = string.IsNullOrEmpty(str("entry")) ? null : str("entry").Trim();
            m.Patcher = string.IsNullOrEmpty(str("patcher")) ? null : str("patcher").Trim();
            if (m.Entry != null && m.Entry.LastIndexOf('.') <= 0) Log.Write("mods: " + m.Id + "/mod.json: entry \"" + m.Entry + "\" isn't Namespace.Type.Method");
            if (str("version") != null && m.Version == null) Log.Write("mods: " + m.Id + "/mod.json: version \"" + str("version") + "\" isn't a version (like 1.2.0)");
            if (str("works") != null && m.Works == null) Log.Write("mods: " + m.Id + "/mod.json: works \"" + str("works") + "\" isn't a version (like 1.0)");
        }
        catch (Exception ex) { m.Error = "mod.json: " + ex.Message; }
        // No version in mod.json: its DLL's, known before requirements are checked.
        if (m.Version == null)
        {
            var dll = ModInfo.MainDll(folder, m.Id);
            if (dll != null) try { m.Version = ModInfo.Norm(AssemblyName.GetAssemblyName(dll).Version); } catch { }
        }
        return m;
    }

    // The mod's "works" version against this Works: information only (null: the same). Whether a mod built for another
    // Works loads is decided by what it uses (ModCheck: everything there, with the same signatures), as SMAPI does, not
    // by the number: a major version then only stops the mods that use what it changed.
    internal static string WorksVersionNote(ModInfo m)
    {
        if (m.Works == null) return null;
        var mine = new Version(WorksApi.Version.Major, WorksApi.Version.Minor);
        var theirs = new Version(m.Works.Major, m.Works.Minor);
        return theirs == mine ? null : "built for UnderRailWorks API " + theirs + " (this is " + mine + ")";
    }

    // A mod switched on live: its folder is where its own libraries are found too.
    internal static void AddFolder(string folder) { if (!Folders.Contains(folder)) Folders.Add(folder); }

    // Requirements: each required mod installed, switched on, new enough and itself loadable; repeated until stable,
    // so a mod whose requirement is skipped is skipped too.
    // What the launcher's build did with the mods' patchers (src/Installer/ModPatchers.cs writes
    // UnderRailWorks.cache\patchers.txt): a mod whose patcher failed (left out of the game) isn't loaded either, so it
    // never half-runs; a patcher that moved the game's stock metadata tokens is a warning.
    static void PatcherResults(List<ModInfo> all)
    {
        var results = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var path = WorksHome.File(Path.Combine("UnderRailWorks.cache", "patchers.txt"));
            if (File.Exists(path))
                foreach (var line in File.ReadAllLines(path))
                {
                    var parts = line.Split(new[] { '\t' }, 3);
                    if (parts.Length == 3) results[parts[0]] = parts;
                }
        }
        catch (Exception ex) { Log.Warn("mods: reading the patchers' results: " + ex.Message); }
        string[] r;
        if (results.TryGetValue("tokens", out r)) Log.Warn("mods: the patched game's stock metadata tokens weren't all kept: " + r[2]);
        foreach (var m in all.Where(m => m.Patcher != null && m.Enabled && m.Error == null))
        {
            if (!results.TryGetValue(m.Id, out r)) { m.Error = "its patcher didn't run (it runs when the game starts: restart the game)"; continue; }
            if (r[1] == "failed") m.Error = "its patcher failed: " + r[2];
            else if (r[1] == "warning") { m.Warning = "its patcher: " + r[2]; Log.Warn("mods: " + m.Id + ": its patcher: " + r[2]); }
            else Log.Write("mods: " + m.Id + ": its patcher " + m.Patcher + " ran");
        }
    }

    static void CheckRequirements(List<ModInfo> all)
    {
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var m in all.Where(m => m.Enabled && m.Error == null))
                foreach (var d in m.Incompatible)
                {
                    var other = all.FirstOrDefault(x => x.Enabled && x.Error == null && x != m && x.Id.Equals(d.Id, StringComparison.OrdinalIgnoreCase) && (d.Min == null || (x.Version != null && x.Version >= d.Min)));
                    if (other == null) continue;
                    m.Error = "incompatible with " + other.Name + " (switch one off)";
                    changed = true;
                    break;
                }
            foreach (var m in all.Where(m => m.Enabled && m.Error == null))
                foreach (var d in m.Requires)
                {
                    var dep = all.FirstOrDefault(x => x.Id.Equals(d.Id, StringComparison.OrdinalIgnoreCase));
                    string why = dep == null ? "not installed"
                        : !dep.Enabled ? "switched off"
                        : d.Min != null && (dep.Version == null || dep.Version < d.Min) ? "version " + (dep.Version == null ? "?" : dep.VersionText) + " installed"
                        : dep.Error != null ? "it can't load" : null;
                    if (why == null) continue;
                    m.Error = "needs " + d + " (" + why + ")";
                    changed = true;
                    break;
                }
        }
    }

    // Load order: requirements, present optional mods and sortAfter before a mod, sortBefore after it; otherwise by
    // name; the player's order (the Mods screen) before the alphabet. A loop leaves its mods out with an error.
    internal static List<ModInfo> Order(List<ModInfo> mods)
    {
        Func<string, ModInfo> get = id => mods.FirstOrDefault(m => m.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        var before = mods.ToDictionary(m => m, m => new HashSet<ModInfo>());     // mods that must load before m
        var soft = mods.ToDictionary(m => m, m => new HashSet<ModInfo>());       // of those, the ones only an order asks for
        foreach (var m in mods)
        {
            foreach (var id in m.Requires.Select(d => d.Id))
            { var o = get(id); if (o != null && o != m) { before[m].Add(o); soft[m].Remove(o); } }
            foreach (var id in m.Optional.Select(d => d.Id).Concat(m.SortAfter))
            { var o = get(id); if (o != null && o != m && before[m].Add(o)) soft[m].Add(o); }
            foreach (var id in m.SortBefore)
            { var o = get(id); if (o != null && o != m && before[o].Add(m)) soft[o].Add(m); }
        }
        // A requirement written after an ordering of the same pair is still a requirement.
        foreach (var m in mods) foreach (var id in m.Requires.Select(d => d.Id)) { var o = get(id); if (o != null) soft[m].Remove(o); }
        // The player's order (the Mods screen, mods.ini "@order") comes before the alphabet; requirements and named sortAfter/sortBefore still hold. Mods it doesn't name go after those it does.
        Func<ModInfo, int> rank = m => { int i = PlayerOrder.FindIndex(x => x.Equals(m.Id, StringComparison.OrdinalIgnoreCase)); return i < 0 ? int.MaxValue : i; };
        var order = new List<ModInfo>();
        var left = new List<ModInfo>(mods);
        while (left.Count > 0)
        {
            var ready = left.Where(m => before[m].All(order.Contains)).OrderBy(rank).ThenBy(m => m.Id, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
            if (ready == null)
            {
                // A loop: first drop the orderings that aren't requirements (sortAfter / sortBefore / optional), as
                // other loaders do, with a line saying so; only a loop of requirements keeps its mods out.
                // Only orderings inside a loop: o before m, where m is (directly or not) before o.
                Func<ModInfo, ModInfo, bool> reaches = (from, to) =>
                {
                    var seen = new HashSet<ModInfo>(); var todo = new Stack<ModInfo>(); todo.Push(from);
                    while (todo.Count > 0) { var x = todo.Pop(); if (!seen.Add(x)) continue; foreach (var y in before[x].Where(left.Contains)) { if (y == to) return true; todo.Push(y); } }
                    return false;
                };
                var inLoop = left.SelectMany(m => soft[m].Where(o => left.Contains(o) && reaches(o, m)).Select(o => new KeyValuePair<ModInfo, ModInfo>(m, o))).ToList();
                var dropped = inLoop.Select(kv => kv.Value.Id + " before " + kv.Key.Id).ToList();
                if (dropped.Count > 0)
                {
                    foreach (var kv in inLoop) { before[kv.Key].Remove(kv.Value); soft[kv.Key].Remove(kv.Value); }
                    Log.Write("mods: load order loop: ignored " + string.Join(", ", dropped.ToArray()) + " (sortAfter / sortBefore / optional)");
                    continue;
                }
                foreach (var m in left) m.Error = "load order loop with " + string.Join(", ", before[m].Where(left.Contains).Select(x => x.Name).ToArray());
                break;
            }
            ready.LoadIndex = order.Count;
            order.Add(ready);
            left.Remove(ready);
        }
        // Where the mods' own rules moved one against the player's order, say so (the Mods tab shows the order as it is).
        int said = 0;
        for (int i = 0; i < order.Count; i++)
            for (int j = i + 1; j < order.Count; j++)
                if (rank(order[i]) != int.MaxValue && rank(order[j]) != int.MaxValue && rank(order[i]) > rank(order[j]) && said++ < 8)
                    Log.Write("mods: " + order[i].Id + " loads before " + order[j].Id + " although the player's order has it after (a requirement or sortBefore/sortAfter)");
        return order;
    }

    // The Mods screen's Refresh: mod folders added since the start (read and checked as at startup, switched on or off
    // as mods.ini says; the caller switches them on) and ones removed (a loaded mod keeps running until a restart, with
    // a note; others leave the list). Mods already known aren't read again (their DLLs: works.reload code).
    internal static List<ModInfo> Rescan(out List<ModInfo> gone)
    {
        gone = new List<ModInfo>();
        var added = new List<ModInfo>();
        if (!Directory.Exists(ModsFolder)) return added;
        HashSet<string> listed;
        var off = Disabled(out listed);
        var known = new HashSet<string>(All.Select(m => Path.GetFullPath(m.Folder)), StringComparer.OrdinalIgnoreCase);
        foreach (var dir in Directory.GetDirectories(ModsFolder).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            if (known.Contains(Path.GetFullPath(dir))) continue;
            var m = Read(dir);
            m.Enabled = !off.Contains(m.Id);
            if (m.Error == null && Find(m.Id) != null) m.Error = "the same id as the mod in " + Path.GetFileName(Find(m.Id).Folder) + " (remove one of the two folders)";
            if (m.Error == null && !ModInfo.ValidId(m.Id)) m.Error = "its id \"" + m.Id + "\" may only use letters, digits, '.', '_' and '-'";
            m.ReadError = m.Error;
            if (m.StartsOff && !listed.Contains(m.Id)) { m.Enabled = false; SetEnabled(m.Id, false); }
            All.Add(m);
            added.Add(m);
            Log.Write("mods: found " + m.Id + (m.Error != null ? " (" + m.Error + ")" : ""));
        }
        foreach (var m in All.Where(m => !Directory.Exists(m.Folder)).ToList())
        {
            gone.Add(m);
            if (m.Loaded) m.Warning = "its folder is gone: it keeps running until the game restarts";
            else All.Remove(m);
            Log.Write("mods: " + m.Id + "'s folder is gone");
        }
        return added;
    }

    static HashSet<string> Disabled(out HashSet<string> listed)
    {
        var off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(ListPath))
                foreach (string raw in File.ReadAllLines(ListPath))
                {
                    string line = raw.Trim();
                    int eq = line.IndexOf('=');
                    if (line.Length == 0 || line[0] == ';' || eq < 0) continue;
                    string v = line.Substring(eq + 1).Trim();
                    listed.Add(line.Substring(0, eq).Trim());
                    if (v == "0" || v.Equals("off", StringComparison.OrdinalIgnoreCase)) off.Add(line.Substring(0, eq).Trim());
                }
        }
        catch (Exception ex) { Log.Warn("mods: mods.ini: " + ex.Message); }
        return off;
    }

    // mods.ini "@order=A,B,C": the player's load order (empty: the mods' own).
    internal static List<string> PlayerOrder = new List<string>();
    const string OrderKey = "@order";
    static List<string> ReadPlayerOrder()
    {
        try
        {
            if (!File.Exists(ListPath)) return new List<string>();
            var line = File.ReadAllLines(ListPath).Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith(OrderKey + "=", StringComparison.OrdinalIgnoreCase));
            return line == null ? new List<string>() : line.Substring(OrderKey.Length + 1).Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }
        catch (Exception ex) { Log.Warn("mods: mods.ini: " + ex.Message); return new List<string>(); }
    }
    // From the Mods screen: the player's load order for the next start (null: back to the mods' own).
    // A new order that names only some mods (the loaded ones) keeps the others where the old order had them, each
    // after the mod it followed: a mod switched off for a while comes back to its place, not to the end.
    internal static List<string> KeepPlaces(IList<string> ids, IList<string> old)
    {
        if (ids == null) return null;
        var result = ids.ToList();
        if (old == null) return result;
        Func<string, int> at = id => result.FindIndex(x => x.Equals(id, StringComparison.OrdinalIgnoreCase));
        for (int i = 0; i < old.Count; i++)
        {
            if (at(old[i]) >= 0) continue;
            int after = -1;
            for (int k = i - 1; k >= 0 && after < 0; k--) after = at(old[k]);
            result.Insert(after + 1, old[i]);
        }
        return result;
    }
    internal static void SetPlayerOrder(IList<string> ids)
    {
        try
        {
            var lines = File.Exists(ListPath) ? File.ReadAllLines(ListPath).ToList()
                : new List<string> { "; UnderRailWorks: which mods load. <mod id>=0 switches one off." };
            lines.RemoveAll(l => l.TrimStart().StartsWith(OrderKey + "=", StringComparison.OrdinalIgnoreCase) || l.TrimStart().StartsWith("; " + OrderKey, StringComparison.Ordinal));
            ids = KeepPlaces(ids, PlayerOrder);
            if (ids != null && ids.Count > 0)
            {
                lines.Add("; " + OrderKey + ": the load order set in the main menu's Mods screen (first loads first; later has the final say). Delete the line for the mods' own order.");
                lines.Add(OrderKey + "=" + string.Join(",", ids.ToArray()));
            }
            File.WriteAllText(ListPath, string.Join("\n", lines) + "\n");
            PlayerOrder = ids == null ? new List<string>() : ids.ToList();     // the next change in this session merges against this one
            Log.Write("mods: load order set (next start): " + (ids == null || ids.Count == 0 ? "the mods' own" : string.Join(", ", ids.ToArray())));
        }
        catch (Exception ex) { Log.Warn("mods: could not write mods.ini: " + ex.Message); }
    }

    // Mod profiles (as RimWorld's saved mod lists and tModLoader's mod packs): Mods/profiles/<name>.ini, the same lines
    // as mods.ini (<id>=1/0 and @order). Using one writes them into mods.ini (next start); mods it doesn't name keep
    // their current state. mods.ini "@profile" names the last one saved or used.
    static string ProfileFolder { get { return Path.Combine(ModsFolder, "profiles"); } }
    // The saved profiles' names (Mods/profiles/*.ini, as the Mods screen's Profiles button lists them), sorted; empty
    // when there are none.
    public static IList<string> Profiles()
    {
        try { return Directory.Exists(ProfileFolder) ? Directory.GetFiles(ProfileFolder, "*.ini").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList() : new List<string>(); }
        catch (Exception ex) { Log.Warn("mods: profiles: " + ex.Message); return new List<string>(); }
    }
    // A saved profile of that name exists (names ignore case; characters a file name can't hold count as '_').
    public static bool HasProfile(string name) { return Profiles().Contains(ProfileName(name) ?? "", StringComparer.OrdinalIgnoreCase); }
    internal static string ProfileName(string name)
    {
        var clean = new string((name ?? "").Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        return clean.Length == 0 ? null : clean;
    }
    // The profile saved or used last (mods.ini's "@profile" line; the Mods screen shows it as "In use"), or null.
    public static string CurrentProfile
    {
        get
        {
            try { var l = File.Exists(ListPath) ? File.ReadAllLines(ListPath).FirstOrDefault(x => x.StartsWith("@profile=", StringComparison.OrdinalIgnoreCase)) : null; return l == null ? null : l.Substring(9).Trim(); }
            catch { return null; }
        }
    }
    // Saves the mods as they run now as the profile name (replacing one of that name): every mod found, on when it is
    // loaded, and the loaded ones' load order. The intent-level way; the other SaveProfile writes a set the caller
    // chooses. False: an empty name, or the file couldn't be written (logged). It becomes CurrentProfile.
    public static bool SaveProfile(string name)
    {
        return SaveProfile(name, All.Select(m => new KeyValuePair<string, bool>(m.Id, m.Loaded)), All.Where(m => m.Loaded).OrderBy(m => m.LoadIndex).Select(m => m.Id).ToList());
    }
    // Saves a profile as given: mods, mod id -> on; order, mod ids first to last (null or empty: none, the mods' own
    // order when it is applied). Ids aren't checked against the mods found (a profile may name mods not installed
    // here). False: an empty name, or the file couldn't be written (logged). It becomes CurrentProfile.
    public static bool SaveProfile(string name, IEnumerable<KeyValuePair<string, bool>> mods, IList<string> order) { return SaveProfile(name, mods, order, true); }
    // The mods as they run now saved as a profile that doesn't become CurrentProfile (Mods.Match's backup).
    internal static bool SaveProfileAside(string name)
    {
        return SaveProfile(name, All.Select(m => new KeyValuePair<string, bool>(m.Id, m.Loaded)), All.Where(m => m.Loaded).OrderBy(m => m.LoadIndex).Select(m => m.Id).ToList(), false);
    }
    static bool SaveProfile(string name, IEnumerable<KeyValuePair<string, bool>> mods, IList<string> order, bool current)
    {
        name = ProfileName(name);
        if (name == null) return false;
        try
        {
            Directory.CreateDirectory(ProfileFolder);
            var lines = new List<string> { "; UnderRailWorks mod profile \"" + name + "\": which mods are on (<id>=1/0) and their load order. Main menu -> Mods -> Profiles." };
            lines.AddRange((mods ?? new KeyValuePair<string, bool>[0]).Select(kv => kv.Key + "=" + (kv.Value ? "1" : "0")));
            if (order != null && order.Count > 0) lines.Add(OrderKey + "=" + string.Join(",", order.ToArray()));
            File.WriteAllText(Path.Combine(ProfileFolder, name + ".ini"), string.Join("\n", lines) + "\n");
            if (current) SetLine("@profile", name);
            Log.Write("mods: profile " + name + " saved" + (current ? "" : " (not made the current profile)"));
            return true;
        }
        catch (Exception ex) { Log.Warn("mods: profile " + name + ": " + ex.Message); return false; }
    }
    // What a saved profile holds (its file read now), or null: no such profile, or it couldn't be read (logged).
    public static ModProfile ReadProfile(string name)
    {
        var file = Path.Combine(ProfileFolder, (ProfileName(name) ?? "") + ".ini");
        if (!File.Exists(file)) return null;
        var on = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase); var order = new List<string>();
        string[] lines;
        try { lines = File.ReadAllLines(file); } catch (Exception ex) { Log.Warn("mods: profile " + file + ": " + ex.Message); return null; }
        foreach (var raw in lines)
        {
            var line = raw.Trim(); int eq = line.IndexOf('=');
            if (line.Length == 0 || line[0] == ';' || eq < 0) continue;
            string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
            if (k.Equals(OrderKey, StringComparison.OrdinalIgnoreCase)) order = v.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            else if (!k.StartsWith("@")) on[k] = !(v == "0" || v.Equals("off", StringComparison.OrdinalIgnoreCase));
        }
        return new ModProfile(ProfileName(name), on, order);
    }
    // On the main menu: the mods switched to the profile now, as SwitchOff / SwitchOn do (and so written to mods.ini):
    // first each mod it names as off, then each it names as on, in its order; then its order is written for the next
    // start (mods it doesn't name stay as they are) and it becomes CurrentProfile. Mod ids ignore case, as everywhere.
    // Null when every switch was made, else why not (no such profile, in a game, or each mod that couldn't switch as
    // "id: why"; the rest are still made). Mods.RestoreProfile is built on it (going back after Mods.Match).
    public static string ApplyProfile(string name)
    {
        if (Hud.Exists) return "mods are switched on and off from the main menu";
        var p = ReadProfile(name);
        if (p == null) return "no profile " + name;
        var failed = new List<string>();
        foreach (var kv in p.Switches.Where(kv => !kv.Value))
        {
            var m = Find(kv.Key);
            if (m == null || !m.Loaded) continue;
            var r = SwitchOff(m.Id);
            if (r != null) failed.Add(m.Id + ": " + r);
        }
        var order = p.Order;
        foreach (var kv in p.Switches.Where(kv => kv.Value).OrderBy(kv => { int i = order.ToList().FindIndex(x => x.Equals(kv.Key, StringComparison.OrdinalIgnoreCase)); return i < 0 ? int.MaxValue : i; }))
        {
            var m = Find(kv.Key);
            if (m == null || m.Loaded) continue;
            var r = SwitchOn(m.Id);
            if (r != null) failed.Add(m.Id + ": " + r);
        }
        SetPlayerOrder(order.Count > 0 ? order.ToList() : null);
        SetLine("@profile", p.Name);
        Log.Write("mods: profile " + p.Name + " applied" + (failed.Count > 0 ? " (couldn't switch: " + string.Join("; ", failed.ToArray()) + ")" : ""));
        return failed.Count == 0 ? null : string.Join("; ", failed.ToArray());
    }
    // Into mods.ini for the next start (the Mods screen stages it and switches on Accept).
    internal static bool UseProfile(string name)
    {
        var p = ReadProfile(name);
        if (p == null) return false;
        foreach (var kv in p.Switches) if (Find(kv.Key) != null) SetEnabled(kv.Key, kv.Value);
        SetPlayerOrder(p.Order.Count > 0 ? p.Order.ToList() : null);
        SetLine("@profile", p.Name);
        Log.Write("mods: profile " + name + " used");
        return true;
    }
    // Deletes the saved profile (the mods themselves stay as they are; CurrentProfile is null if it was this one). False: no such profile, or it couldn't be
    // deleted (logged).
    public static bool DeleteProfile(string name)
    {
        try { var f = Path.Combine(ProfileFolder, (ProfileName(name) ?? "") + ".ini"); if (!File.Exists(f)) return false; File.Delete(f); if (string.Equals(CurrentProfile, ProfileName(name), StringComparison.OrdinalIgnoreCase)) SetLine("@profile", null); Log.Write("mods: profile " + name + " deleted"); return true; }
        catch (Exception ex) { Log.Warn("mods: profile " + name + ": " + ex.Message); return false; }
    }

    // On the main menu: switches the mod on now (the low-level way: the Mods screen's Accept and works.mod do the
    // same). What it requires is switched on first; then its code, content pack, texture pack and PostLoad, after the
    // mods already loaded; mods.ini keeps it on for the next start. Mods.Reloaded runs for it, its data folder joins
    // DataOverlay, and the main menu is built again (its buttons). alsoSwitched, when given, gets the ids of the mods
    // switched on with it. Null when it is loaded (or already was), else why not: no such mod, in a game, a missing
    // or incompatible mod, or its load failed (it stays switched on then, as after a start where it failed, and
    // ModInfo.Error says why). What the game reads only at its start (items, most data files) needs a restart. A mod
    // that starts only with the game (ModInfo.NeedsRestart: an entry or a patcher), or that requires one not running
    // yet, is only switched on in mods.ini: null then means it starts at the next start. A requirement still running
    // but switched off for the next start is switched on again.
    public static string SwitchOn(string id, IList<string> alsoSwitched = null)
    {
        var m = Find(id);
        if (m == null) return "no mod " + id;
        bool was = m.Loaded;
        var also = new List<ModInfo>();
        var r = ModReloader.SwitchOn(m, also);
        if (alsoSwitched != null) foreach (var x in also) alsoSwitched.Add(x.Id);
        if (also.Count > 0 || (r == null && !was)) Switched();
        return r;
    }
    // On the main menu: switches the mod off now (the low-level way, as the Mods screen's Accept). Mods that require
    // it go first. Its Unload runs, and everything Works knows it registered goes (hooks, patches, commands, interface,
    // placements, its data folder from DataOverlay); mods.ini keeps it off for the next start; the main menu is built
    // again. What the game itself already holds (item definitions, feats, pictures...) stays until a restart.
    // alsoSwitched, when given, gets the ids of the mods switched off with it. Null when it is off (or already was),
    // else why not: no such mod, or in a game. A mod that starts only with the game (ModInfo.NeedsRestart) is only
    // switched off in mods.ini: it keeps running until the game restarts.
    public static string SwitchOff(string id, IList<string> alsoSwitched = null)
    {
        var m = Find(id);
        if (m == null) return "no mod " + id;
        bool was = m.Loaded;
        var also = new List<ModInfo>();
        var r = ModReloader.SwitchOff(m, also);
        if (alsoSwitched != null) foreach (var x in also) alsoSwitched.Add(x.Id);
        if (also.Count > 0 || (r == null && was)) Switched();
        return r;
    }
    // After switching from code: data folders follow, and the main menu is built again.
    static void Switched()
    {
        try { DataOverlayFiles.Use(All.Where(m => m.Loaded)); } catch (Exception ex) { Log.Warn("data: " + ex.Message); }
        ModManager.MenuChanged();
    }
    static void SetLine(string key, string value)
    {
        try
        {
            var lines = File.Exists(ListPath) ? File.ReadAllLines(ListPath).ToList() : new List<string>();
            lines.RemoveAll(l => l.TrimStart().StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
            if (value != null) lines.Add(key + "=" + value);
            File.WriteAllText(ListPath, string.Join("\n", lines) + "\n");
        }
        catch (Exception ex) { Log.Warn("mods: could not write mods.ini: " + ex.Message); }
    }

    // Written when a mod is switched on or off (the Mods screen switches it at once too, ModReloader.SwitchOn/Off).
    internal static void SetEnabled(string id, bool on)
    {
        try
        {
            var lines = File.Exists(ListPath) ? File.ReadAllLines(ListPath).ToList()
                : new List<string> { "; UnderRailWorks: which mods load. <mod id>=0 switches one off." };
            // Every line for this id (hand-written "Foo = 0", duplicates) becomes the one new line.
            Func<string, bool> mine = l => { var t = l.Trim(); int eq = t.IndexOf('='); return eq > 0 && t[0] != ';' && t.Substring(0, eq).Trim().Equals(id, StringComparison.OrdinalIgnoreCase); };
            int i = lines.FindIndex(l => mine(l));
            string line = id + "=" + (on ? "1" : "0");
            lines.RemoveAll(l => mine(l));
            if (i >= 0) lines.Insert(Math.Min(i, lines.Count), line); else lines.Add(line);
            File.WriteAllText(ListPath, string.Join("\n", lines) + "\n");
            Log.Write("mods: " + id + (on ? " on" : " off") + " in mods.ini");
        }
        catch (Exception ex) { Log.Warn("mods: could not write mods.ini: " + ex.Message); }
    }

    // A mod that failed while loading: whatever it registered before the failure (handlers, Harmony patches, commands,
    // UI..., its data folder in DataOverlay) goes, so a mod shown as failed never half-runs.
    static void Unregister(ModInfo mod)
    {
        try { int ui = ModReloader.Forget(mod); mod.Instance = null; Log.Write("mods: " + mod.Id + ": what it registered before failing was removed"); }
        catch (Exception ex) { Log.Warn("mods: " + mod.Id + ": removing what it registered failed: " + ex.Message); }
        try { DataOverlayFiles.ForgetFolder(mod.Id); } catch (Exception ex) { Log.Warn("data: " + ex.Message); }     // and its data folder
    }

    // A mod's DLLs (collectible: from memory into a context that can be unloaded, for reloading: ModReload.cs).
    internal static void LoadCode(ModInfo mod, bool collectible)
    {
        var harmonyType = typeof(HarmonyLib.Harmony);
        var dlls = Directory.GetFiles(mod.Folder, "*.dll").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        if (dlls.Count == 0) { mod.Loaded = true; Log.Write("mods: loaded " + mod.Id + " (no code)"); return; }
        ModCode.Stamps[mod.Id] = ModCode.Stamp(mod);
        // Everything it uses from Works must exist here (ModCheck): otherwise not loaded, with what's missing.
        var warnings = new List<string>();
        foreach (string dll in dlls)
        {
            ModCheck.Result check;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try { check = ModCheck.Scan(mod, dll); }
            catch (Exception ex) { Log.Warn("mods: " + mod.Id + ": couldn't check " + Path.GetFileName(dll) + ": " + ex.Message); continue; }
            ModCheck.Time += watch.Elapsed.TotalMilliseconds; ModCheck.Count++;
            if (check.Error != null) { mod.Error = check.Error; Log.Write("mods: " + mod.Id + " not loaded (" + Path.GetFileName(dll) + "): " + check.Error); return; }
            warnings.AddRange(check.Warnings);
        }
        if (warnings.Count > 0) { mod.Warning = string.Join("; ", warnings.Distinct().ToArray()); Log.Write("mods: " + mod.Id + ": " + mod.Warning); }
        // Every DLL first, then their entry points: a mod's own libraries are there when its Load needs them.
        var loaded = new List<KeyValuePair<string, Assembly>>();
        foreach (string dll in dlls)
        {
            try { loaded.Add(new KeyValuePair<string, Assembly>(dll, ModCode.Load(mod, dll, collectible))); }
            catch (Exception ex) { mod.Error = "failed: " + ex.Message; Log.Write("mods: " + mod.Id + " failed (" + Path.GetFileName(dll) + "): " + ex); return; }
        }
        var was = ModScope.Current;
        ModScope.Current = mod.Id;
        try
        {
            if (mod.Entry != null) CallEntry(mod, loaded.Select(kv => kv.Value).ToList(), harmonyType);
            else foreach (var kv in loaded) LoadEntries(mod, kv.Key, kv.Value, harmonyType);
        }
        finally { ModScope.Current = was; }
        if (!mod.Loaded && mod.Error == null) mod.Error = "no WorksMod class in its DLL";
    }

    // mod.json "entry": "Namespace.Type.Method" in one of the mod's DLLs, public static, taking nothing, a Harmony or a
    // string; called once. Its exceptions are the mod's failure (with what it registered through Works removed).
    static void CallEntry(ModInfo mod, List<Assembly> assemblies, Type harmonyType)
    {
        int dot = mod.Entry.LastIndexOf('.');
        string typeName = dot > 0 ? mod.Entry.Substring(0, dot) : null, methodName = dot > 0 ? mod.Entry.Substring(dot + 1) : null;
        Type type = typeName == null ? null : assemblies.Select(a => a.GetType(typeName, false)).FirstOrDefault(t => t != null);
        if (type == null) { mod.Error = "entry " + mod.Entry + ": no class " + (typeName ?? mod.Entry) + " in its DLLs"; Log.Write("mods: " + mod.Id + " not loaded: " + mod.Error); return; }
        MethodInfo method = type.GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.Name == methodName)
            .FirstOrDefault(m => { var p = m.GetParameters(); return p.Length == 0 || (p.Length == 1 && (p[0].ParameterType == harmonyType || p[0].ParameterType == typeof(string))); });
        if (method == null) { mod.Error = "entry " + mod.Entry + ": no public static " + methodName + "() (or " + methodName + "(Harmony), " + methodName + "(string)) in " + typeName; Log.Write("mods: " + mod.Id + " not loaded: " + mod.Error); return; }
        try
        {
            var p = method.GetParameters();
            object harmony = null;
            object[] args = p.Length == 0 ? null : p[0].ParameterType == typeof(string) ? new object[] { "UnderRailWorks" } : new[] { harmony = Activator.CreateInstance(harmonyType, "UnderRailWorks." + mod.Id) };
            method.Invoke(null, args);
            mod.Loaded = true;
            var patched = harmony == null ? new string[0] : ((IEnumerable<MethodBase>)harmonyType.GetMethod("GetPatchedMethods", Type.EmptyTypes).Invoke(harmony, null)).Select(m => m.DeclaringType.Name + "." + m.Name).ToArray();
            Log.Write("mods: loaded " + mod.Id + " " + mod.VersionText + " (entry " + mod.Entry + ")" + (patched.Length > 0 ? ", patched: " + string.Join(", ", patched) : ""));
        }
        catch (Exception ex)
        {
            Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
            mod.Error = "failed: " + inner.Message;
            mod.Loaded = false;
            Log.Write("mods: " + mod.Id + " failed (entry " + mod.Entry + "): " + inner);
            Unregister(mod);
        }
    }

    static void LoadEntries(ModInfo mod, string dll, Assembly assembly, Type harmonyType)
    {
        {
            try
            {
                if (mod.Version == null && (dll == ModInfo.MainDll(mod.Folder, mod.Id) || ModInfo.MainDll(mod.Folder, mod.Id) == null)
                    && assembly.GetExportedTypes().Any(t => typeof(WorksMod).IsAssignableFrom(t))) mod.Version = ModInfo.Norm(assembly.GetName().Version);
                int entries = 0;
                foreach (Type type in assembly.GetExportedTypes())
                {
                    if (typeof(WorksMod).IsAssignableFrom(type) && !type.IsAbstract)
                    {
                        if (mod.Instance != null) { Log.Write("mods: " + mod.Id + ": a second WorksMod class (" + type.FullName + ") is ignored"); continue; }
                        var main = (WorksMod)Activator.CreateInstance(type);
                        main.Info = mod;
                        main.Log = new ModLog(mod.Id);
                        main.Harmony = new HarmonyLib.Harmony("UnderRailWorks." + mod.Id);
                        mod.Instance = main;
                        main.Load();
                        mod.Loaded = true;
                        ModConfig.Register(mod, assembly);
                        var patchedBy = main.Harmony.GetPatchedMethods().Select(m => m.DeclaringType.Name + "." + m.Name).ToArray();
                        Log.Write("mods: loaded " + mod.Id + " " + mod.VersionText + " (" + Path.GetFileName(dll) + ", " + type.FullName + ")"
                            + (patchedBy.Length > 0 ? ", patched: " + string.Join(", ", patchedBy) : ""));
                        entries++;
                        continue;
                    }
                    MethodInfo onLoad = type.GetMethod("OnLoad", BindingFlags.Public | BindingFlags.Static);
                    if (onLoad == null) continue;
                    ParameterInfo[] p = onLoad.GetParameters();
                    if (p.Length == 0 || p[0].ParameterType != harmonyType || p.Length > 2) continue;
                    object instance = Activator.CreateInstance(harmonyType, "UnderRailWorks." + mod.Id);
                    string name = mod.Id;
                    Action<string> log = line => Log.Write("mods: " + name + ": " + line);
                    onLoad.Invoke(null, p.Length == 1 ? new[] { instance } : new[] { instance, log });
                    var patched = (IEnumerable<MethodBase>)harmonyType.GetMethod("GetPatchedMethods", Type.EmptyTypes).Invoke(instance, null);
                    mod.Loaded = true;
                    Log.Write("mods: loaded " + mod.Id + " " + mod.VersionText + " (" + Path.GetFileName(dll) + ", " + type.FullName + "), patched: "
                        + string.Join(", ", patched.Select(m => m.DeclaringType.Name + "." + m.Name).ToArray()));
                    entries++;
                }
                if (entries == 0) Log.Write("mods: " + mod.Id + ": no WorksMod class or OnLoad(Harmony) in " + Path.GetFileName(dll));
            }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                mod.Error = "failed: " + inner.Message;
                mod.Loaded = false;
                Log.Write("mods: " + mod.Id + " failed (" + Path.GetFileName(dll) + "): " + inner);
                Unregister(mod);
            }
        }
    }
}
}
