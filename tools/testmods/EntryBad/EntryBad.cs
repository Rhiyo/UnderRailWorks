// Test only (tools/smoketest/patchers.sh): mod.json "entry" naming a method that takes a string (Works passes
// "UnderRailWorks"), writes it to Trace, then throws: Works marks the mod failed with the reason.
namespace EntryBad
{
    public static class Start
    {
        public static void Run(string loader)
        {
            System.Diagnostics.Trace.WriteLine("EntryBad: entry called by " + loader);
            throw new System.InvalidOperationException("EntryBad fails on purpose");
        }
    }
}
