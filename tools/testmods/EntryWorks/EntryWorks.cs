// Test only (tools/smoketest/patchers.sh): a plain Harmony-style mod (no WorksMod class) started from mod.json "entry"
// with a WorksMod parameter: Works passes the mod's handle, so it can call Works' API that takes a mod. It adds an Escape
// menu mod action and logs through mod.Log: "EntryWorks: handle EntryWorks, action added True, settings ...".
using UnderRailWorks;

namespace EntryWorks
{
    public static class Start
    {
        public static void Run(WorksMod mod)
        {
            var action = EscapeMenu.AddModAction(mod, "Entry test", () => mod.Log.Info("EntryWorks: action clicked"));
            mod.Log.Info("EntryWorks: handle " + mod.Id + " (" + mod.Info.VersionText + "), action added " + (action != null) + ", settings file " + (mod.Settings != null));
        }
    }
}
