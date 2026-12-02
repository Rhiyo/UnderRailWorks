// Works' Harmony patches on the game, listed (tools/smoketest/passthrough.sh compares them with the reviewed list
// tools/smoketest/passthrough-patches.txt), and the test-only switch that leaves them out.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnderRailWorks.Internal
{
static class PatchInventory
{
    // Test copies only (tools/smoketest/passthrough.sh), never set by Works or a player's install:
    // UNDERRAILWORKS_TEST_NOPATCHES=1 makes UiHooks.Install return before making any patch, so the game runs with only
    // what it needs under Works at all (the launcher's Cecil patches: FNA / 64-bit, saves' type names, the Steam bridge,
    // the frame rate and window icon; and CoreCompat's BinaryFormatter patch). EngineFixHooks makes none either. Mods
    // still load.
    internal static readonly bool Off = Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_NOPATCHES") == "1";

    // Every patch whose method is in UnderRailWorks.dll, one sorted line each: "<kind> <Type>.<Method>(<parameter
    // types>) <- <PatchType>.<PatchMethod>". Mods' patches (their code is in their own DLLs) aren't listed.
    internal static List<string> Lines()
    {
        var works = typeof(PatchInventory).Assembly;
        var lines = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var method in HarmonyLib.Harmony.GetAllPatchedMethods().ToList())
        {
            var info = HarmonyLib.Harmony.GetPatchInfo(method);
            if (info == null) continue;
            Action<string, IEnumerable<HarmonyLib.Patch>> add = (kind, patches) =>
            {
                foreach (var p in patches)
                    if (p.PatchMethod != null && p.PatchMethod.DeclaringType != null && p.PatchMethod.DeclaringType.Assembly == works)
                        lines.Add(kind + " " + Name(method) + " <- " + p.PatchMethod.DeclaringType.Name + "." + p.PatchMethod.Name);
            };
            add("prefix", info.Prefixes); add("postfix", info.Postfixes); add("transpiler", info.Transpilers); add("finalizer", info.Finalizers);
        }
        return lines.ToList();
    }

    static string Name(MethodBase m)
    {
        var type = m.DeclaringType == null ? "?" : m.DeclaringType.FullName.Replace('+', '/');
        return type + "." + m.Name + "(" + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType)).ToArray()) + ")";
    }
    static string TypeName(Type t)
    {
        if (t.IsByRef) return TypeName(t.GetElementType()) + "&";
        if (t.IsArray) return TypeName(t.GetElementType()) + "[]";
        if (t.IsGenericType) return t.Name.Split('`')[0] + "<" + string.Join(",", t.GetGenericArguments().Select(TypeName).ToArray()) + ">";
        return t.Name;
    }

    // Written once at the first main menu (Log.Debug: the test copies' Log=debug has them, players' logs don't):
    // "patches: <n> by Works" and one "patch: <line>" each.
    static bool logged;
    internal static void LogOnce()
    {
        if (logged) return;
        logged = true;
        try
        {
            var lines = Lines();
            Log.Debug("patches: " + lines.Count + " by Works");
            foreach (var l in lines) Log.Debug("patch: " + l);
        }
        catch (Exception ex) { Log.Warn("patches: listing them failed: " + ex.Message); }
    }
}

// Works' own Harmony patches stay in place: a mod that removes them (a bare harmony.UnpatchAll() with no id, a common
// slip in BepInEx plugins' unload code, removes every owner's patches) would silently stop every hook, the save guard
// and the data overlay. Take() notes Works' patches once they're made; Check() after each mod's Unload, reload and
// switch on, on the main menu and when a save is loaded (CheckQuick after each Load and PostLoad at the start): any
// that went are put back as they were (same owner,
// priority and order), logged as an error naming the mod whose code just ran (when known), and shown on the Mods
// screen and the main menu's notice. Patches the mod removed from other mods can't be put back by Works.
static class WorksPatches
{
    sealed class Made { public MethodBase Original; public string Kind; public HarmonyLib.Patch Patch; }
    static readonly Dictionary<string, Made> made = new Dictionary<string, Made>(StringComparer.Ordinal);
    static bool taken;
    // Set when the patches were removed and Works couldn't tell by whom (found on the main menu or at a load).
    internal static string Unattributed;

    static Dictionary<string, Made> Now()
    {
        var works = typeof(WorksPatches).Assembly;
        var now = new Dictionary<string, Made>(StringComparer.Ordinal);
        foreach (var method in HarmonyLib.Harmony.GetAllPatchedMethods().ToList())
        {
            var info = HarmonyLib.Harmony.GetPatchInfo(method);
            if (info == null) continue;
            Action<string, IEnumerable<HarmonyLib.Patch>> add = (kind, patches) =>
            {
                foreach (var p in patches)
                    if (p.PatchMethod != null && p.PatchMethod.DeclaringType != null && p.PatchMethod.DeclaringType.Assembly == works)
                        now[kind + " " + method.DeclaringType + "." + method + " <- " + p.PatchMethod.DeclaringType.FullName + "." + p.PatchMethod.Name + " " + p.owner] = new Made { Original = method, Kind = kind, Patch = p };
            };
            add("prefix", info.Prefixes); add("postfix", info.Postfixes); add("transpiler", info.Transpilers); add("finalizer", info.Finalizers);
        }
        return now;
    }

    // Works' patches made later (the data overlay, made when a mod first needs it): noted too.
    internal static void Added()
    {
        try { if (!taken) return; foreach (var kv in Now()) made[kv.Key] = kv.Value; }
        catch (Exception ex) { Log.Warn("patches: noting Works' own: " + ex.Message); }
    }

    // Once Works' patches are made (ModLoader.Init, after UiHooks.Install).
    internal static void Take()
    {
        try
        {
            foreach (var kv in Now()) made[kv.Key] = kv.Value;
            taken = true;
            var all = made.Values.ToList();
            for (int k = 0; k < all.Count; k += Math.Max(1, all.Count / 8)) sentinels.Add(all[k]);
            Log.Debug("patches: " + made.Count + " by Works noted");
        }
        catch (Exception ex) { Log.Warn("patches: noting Works' own: " + ex.Message); }
    }

    // A few of Works' patches, spread over all of them, that CheckQuick looks at.
    static readonly List<Made> sentinels = new List<Made>();
    static bool Present(Made m)
    {
        var info = HarmonyLib.Harmony.GetPatchInfo(m.Original);
        if (info == null) return false;
        var list = m.Kind == "prefix" ? info.Prefixes : m.Kind == "postfix" ? info.Postfixes : m.Kind == "transpiler" ? info.Transpilers : info.Finalizers;
        return list.Any(p => p.PatchMethod == m.Patch.PatchMethod && p.owner == m.Patch.owner);
    }
    // After each mod's Load and PostLoad at the start (~40 mods): the full Check reads every patch on the game (~10 ms,
    // Harmony decodes each method's patch list), so only a few of Works' patches are looked at (well under a
    // millisecond); one gone (as after an UnpatchAll) runs the full Check. One patch removed on its own is found by the
    // next full Check (the main menu's).
    internal static int CheckQuick(string when, ModInfo suspect)
    {
        if (!taken) return 0;
        try { if (sentinels.All(Present)) return 0; } catch { }
        return Check(when, suspect);
    }

    // when: what just ran ("Foo's Load"), for the log; suspect: the mod whose code that was (null: not known). New
    // patches of Works' (made later, when a mod first uses a hook) are noted; missing ones are put back. The number put
    // back (0: none were missing).
    internal static int Check(string when, ModInfo suspect)
    {
        if (!taken) return 0;
        try
        {
            var now = Now();
            foreach (var kv in now) if (!made.ContainsKey(kv.Key)) made[kv.Key] = kv.Value;
            var gone = made.Where(kv => !now.ContainsKey(kv.Key)).Select(kv => kv.Value).ToList();
            if (gone.Count == 0) return 0;
            int back = 0;
            foreach (var g in gone)
            {
                try
                {
                    var p = g.Patch;
                    var hm = new HarmonyLib.HarmonyMethod(p.PatchMethod, p.priority, p.before, p.after, null);
                    var h = new HarmonyLib.Harmony(p.owner);
                    if (g.Kind == "prefix") h.Patch(g.Original, prefix: hm);
                    else if (g.Kind == "postfix") h.Patch(g.Original, postfix: hm);
                    else if (g.Kind == "transpiler") h.Patch(g.Original, transpiler: hm);
                    else h.Patch(g.Original, finalizer: hm);
                    back++;
                }
                catch (Exception ex) { Log.Warn("patches: putting back " + g.Kind + " " + g.Original.DeclaringType + "." + g.Original.Name + ": " + ex.Message); }
            }
            string what = gone.Count + " of UnderRailWorks' own patches on the game were removed" + (suspect != null ? " by " + suspect.Id + " (" + when + ")" : " (found " + when + "; which mod did it isn't known)")
                + "; " + back + " put back. A mod's harmony.UnpatchAll() with no id removes every mod's patches, not only its own: other mods' patches may be gone too until a restart.";
            Log.Error("UnderRailWorks: " + what);
            if (suspect != null) suspect.Problem = "it removed UnderRailWorks' own patches (" + when + "; Harmony's UnpatchAll() without its own id?): Works put them back, other mods' may be gone until a restart. Tell the mod's author.";
            else Unattributed = "Some of UnderRailWorks' own patches were removed (" + when + ") by a mod's code, which isn't known: Works put them back; other mods' may be gone until a restart. See UnderRailWorks.log.";
            ModProblems.Changed();
            ModProblems.Tell();
            return back;
        }
        catch (Exception ex) { Log.Warn("patches: checking Works' own: " + ex.Message); return 0; }
    }
}

// Game methods patched by more than one owner (REPORT.md 4: nothing reported overlap): Works (all its own patches count
// as one owner) and each mod (by the DLL its patch method is in, so a mod's own `new Harmony("x")` counts as the mod;
// else by Harmony owner id). Raw Harmony patches can skip or change each other (a prefix returning false skips later
// prefixes and the original; a transpiler sees what earlier ones left), so the overlap is logged at the main menu (again
// when it changes: a mod switched or reloaded) and each involved mod's card on the Mods screen says "also patched by X".
static class PatchOverlap
{
    static string last = "";
    static string OwnerOf(HarmonyLib.Patch p)
    {
        var a = p.PatchMethod == null || p.PatchMethod.DeclaringType == null ? null : p.PatchMethod.DeclaringType.Assembly;
        if (a == typeof(PatchOverlap).Assembly) return "UnderRailWorks";
        var mod = ModCode.ModOf(a);
        if (mod != null && mod != "?") return mod;
        if (p.owner != null && p.owner.StartsWith("UnderRailWorks", StringComparison.Ordinal)) return "UnderRailWorks";
        if (p.owner != null && p.owner.StartsWith("mod.", StringComparison.Ordinal)) return p.owner.Substring(4);
        return p.owner ?? "?";
    }
    static string NameOf(string owner) { var m = owner == "UnderRailWorks" ? null : ModLoader.Find(owner); return m != null ? m.Name : owner; }

    // Lines "Type.Method(...): UnderRailWorks prefix, transpiler; Foo prefix" for each method with two or more owners.
    internal static List<string> Lines(Dictionary<string, List<string>> byMod)
    {
        var lines = new List<string>();
        foreach (var method in HarmonyLib.Harmony.GetAllPatchedMethods().ToList())
        {
            var info = HarmonyLib.Harmony.GetPatchInfo(method);
            if (info == null) continue;
            var owners = new SortedDictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);
            Action<string, IEnumerable<HarmonyLib.Patch>> add = (kind, patches) =>
            {
                foreach (var p in patches)
                {
                    var o = OwnerOf(p);
                    SortedSet<string> kinds;
                    if (!owners.TryGetValue(o, out kinds)) owners[o] = kinds = new SortedSet<string>(StringComparer.Ordinal);
                    kinds.Add(kind);
                }
            };
            add("prefix", info.Prefixes); add("postfix", info.Postfixes); add("transpiler", info.Transpilers); add("finalizer", info.Finalizers);
            if (owners.Count < 2) continue;
            var name = method.DeclaringType == null ? method.Name : method.DeclaringType.Name + "." + method.Name;
            lines.Add(name + ": " + string.Join("; ", owners.Select(kv => NameOf(kv.Key) + " " + string.Join(", ", kv.Value.ToArray())).ToArray()));
            if (byMod == null) continue;
            foreach (var o in owners.Keys)
            {
                if (o == "UnderRailWorks") continue;
                List<string> mine;
                if (!byMod.TryGetValue(o, out mine)) byMod[o] = mine = new List<string>();
                mine.Add(name + " (also " + string.Join(", ", owners.Keys.Where(k => !k.Equals(o, StringComparison.OrdinalIgnoreCase)).Select(NameOf).ToArray()) + ")");
            }
        }
        lines.Sort(StringComparer.Ordinal);
        return lines;
    }

    // At the main menu and after a mod is switched or reloaded: the overlap logged when it changed, mods' cards set.
    internal static void Check()
    {
        try
        {
            var byMod = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var lines = Lines(byMod);
            foreach (var m in ModLoader.Mods)
            {
                List<string> mine;
                lock (m.Overlaps) { m.Overlaps.Clear(); if (byMod.TryGetValue(m.Id, out mine)) m.Overlaps.AddRange(mine.OrderBy(x => x, StringComparer.Ordinal)); }
            }
            var text = string.Join("\n", lines.ToArray());
            if (text == last) return;
            last = text;
            if (lines.Count == 0) { Log.Write("patches: no game method is patched by more than one owner now"); return; }
            Log.Write("patches: " + lines.Count + " game method(s) patched by more than one owner (Works' own count as one; they may skip or change each other's patches):");
            foreach (var l in lines) Log.Write("patches:   " + l);
        }
        catch (Exception ex) { Log.Warn("patches: checking overlaps: " + ex.Message); }
    }
}
}
