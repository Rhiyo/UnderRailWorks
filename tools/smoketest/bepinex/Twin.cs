// tools/smoketest/bepinex.sh: a launcher that is the same mod as BepTestA (it patches with Harmony id "works.test.bepa",
// the plugin's GUID): not run while the plugin is installed, its card says why.
using System.Reflection;

namespace WtTwin
{
    static class Program
    {
        static void Main(string[] args)
        {
            var game = Assembly.Load("underrail");
            new HarmonyLib.Harmony("works.test.bepa");
            System.IO.File.WriteAllText("wttwin.txt", "ran " + typeof(tb).Name);
            game.EntryPoint.Invoke(null, new object[] { args });
        }
    }
}
