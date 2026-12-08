// tools/smoketest/bepinex.sh's second test plugin, beside the first in one folder: [BepInDependency] on both of its
// plugins' GUIDs, and it uses the first plugin's classes directly (one shared copy: the Instance its Load set).
using BepInEx;
using BepInEx.NET.Common;

namespace BepTestB
{
    [BepInPlugin("works.test.bepb", "Bep Test B", "1.0.0")]
    [BepInDependency("works.test.bepa")]
    [BepInDependency("works.test.bepa2", BepInDependency.DependencyFlags.SoftDependency)]
    public class PluginB : BasePlugin
    {
        public override void Load()
        {
            Log.LogInfo("bepb: sees A " + (BepTest.PluginA.Instance != null) + ", A2 " + BepTest.PluginA2.Loaded);
        }
    }
}
