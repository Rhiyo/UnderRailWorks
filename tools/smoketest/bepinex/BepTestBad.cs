// tools/smoketest/bepinex.sh: a plugin using HarmonyX's static Harmony.UnpatchAll() (every patch of everyone; Works
// has no safe equivalent): refused before it loads, the member named on the Mods screen.
using BepInEx;
using BepInEx.NET.Common;
using HarmonyLib;

namespace BepTestBad
{
    [BepInPlugin("works.test.bepbad", "Bep Test Bad", "1.0.0")]
    public class PluginBad : BasePlugin
    {
        public override void Load() { Log.LogInfo("bepbad: loaded (should not be)"); Harmony.UnpatchAll(); }
    }
}
