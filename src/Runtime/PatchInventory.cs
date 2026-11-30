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
    // the engine fixes switched by UnderRailWorks.ini; and CoreCompat's BinaryFormatter patch). Mods still load.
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
}
