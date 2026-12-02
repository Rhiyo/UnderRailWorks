// Test mod (tools/smoketest/contexts.sh, unpatchable.sh): a raw Harmony postfix of its own on the game's Update (tb.Update),
// which Works patches too: the main menu's log lists the method as patched by both, and the mod's card says so. With
// a file named boom.txt in its folder, the postfix throws: the game stops, and the launcher's crash message and
// UnderRailWorks.log name this mod (its code is on the exception's stack). Uses the game's name (tb), as plain Harmony
// mods for the stock game do. boom.txt "<frame> kill": the process also ends while the game is disposed after the
// crash (the game's Main disposes it in a finally), with no exception, as the GPU driver once ended it there.
using System;
using System.IO;
using HarmonyLib;
using UnderRailWorks;

namespace PatchClash
{
    public sealed class PatchClashMod : WorksMod
    {
        static string boom;
        public override void Load()
        {
            boom = Path.Combine(Info.Folder, "boom.txt");
            self = this;
            var h = new Harmony("patchclash.test");
            h.Patch(AccessTools.Method(AccessTools.TypeByName("tb"), "Update"), postfix: new HarmonyMethod(typeof(PatchClashMod), "Updated"));
            if (File.Exists(boom) && File.ReadAllText(boom).Contains("kill"))
                h.Patch(AccessTools.Method(typeof(Microsoft.Xna.Framework.Game), "Dispose", Type.EmptyTypes), prefix: new HarmonyMethod(typeof(PatchClashMod), "Disposing"));
        }
        static PatchClashMod self;
        static void Disposing() { self.Log.Info("PatchClash: ending the process in the game's Dispose (test)"); System.Diagnostics.Process.GetCurrentProcess().Kill(); }
        static int checks, after = -1;
        // boom.txt may hold the frame to throw at (default 30): a crash early or late in the start.
        static void Updated()
        {
            if (++checks % 30 != 0 || !File.Exists(boom)) return;
            if (after < 0) { int n; after = int.TryParse(File.ReadAllText(boom).Trim().Split(' ')[0], out n) ? n : 30; }
            if (checks >= after) throw new InvalidOperationException("PatchClash: boom (test)");
        }
    }
}
