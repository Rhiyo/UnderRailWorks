// Test only (tools/smoketest/patchers.sh): a plain Harmony mod (no WorksMod class, no reference to UnderRailWorks.dll),
// started from mod.json "entry": Works calls Start.Run(Harmony) once. It patches a method of its own and writes to
// Trace (Works logs the game's trace as source "game"): "EntryTest: entry ran as <harmony id>, Answer() = 42".
using HarmonyLib;

namespace EntryTest
{
    public static class Start
    {
        public static int Answer() { return 1; }
        static void After(ref int __result) { __result = 42; }

        public static void Run(Harmony harmony)
        {
            harmony.Patch(typeof(Start).GetMethod("Answer"), postfix: new HarmonyMethod(typeof(Start).GetMethod("After", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)));
            System.Diagnostics.Trace.WriteLine("EntryTest: entry ran as " + harmony.Id + ", Answer() = " + Answer());
        }
    }
}
