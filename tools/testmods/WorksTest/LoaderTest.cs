// WorksTest: the mod loader's own rules (Dec 1 2026 review; tools/smoketest/loader.sh runs them):
//   wt.modsscreen [mod id]: (main menu) opens the Mods screen (as its button does) with that mod selected, for the
//     script's screenshot. Works' internals by reflection: a test, not a mod.
//   wt.wpatches: logs how many of Works' own Harmony patches are on the game ("wpatches: <n>").
//   wt.pergame set|check: (in a game) gives the player an outline colour (Character.SetOutlineColor) and keeps the character; check
//     (after going back to the main menu, or a load) says whether Works still holds a colour for it ("pergame: colour
//     False" once per-game state was reset).
using System;
using System.Linq;
using System.Reflection;
using UnderRailWorks;

public sealed partial class WorksTest
{
    Character perGameChar;
    void LoaderTest()
    {
        Commands.Add(this, "wt.modsscreen", "wt.modsscreen [mod id]: (tests, main menu) the Mods screen, that mod selected", a =>
        {
            var manager = typeof(WorksApi).Assembly.GetType("UnderRailWorks.Internal.ModManager");
            const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            Commands.CloseConsole();
            manager.GetMethod("Open", any).Invoke(null, null);     // (already open: kept, only the selection changes)
            if (a.Count > 0)
            {
                var shown = manager.GetField("shown", any).GetValue(null) as System.Collections.IEnumerable;
                var mod = shown == null ? null : shown.Cast<ModInfo>().FirstOrDefault(m => m.Id.Equals(a[0], StringComparison.OrdinalIgnoreCase) || m.Name.Equals(a[0], StringComparison.OrdinalIgnoreCase));
                if (mod == null) return "no " + a[0] + " on the Mods screen";
                manager.GetField("selected", any).SetValue(null, mod);
                manager.GetMethod("Refresh", any).Invoke(null, null);
            }
            return "mods screen open";
        });
        Commands.Add(this, "wt.pergame", "wt.pergame set|check: (tests) per-game state reset on the main menu and loads", a =>
        {
            if (a.Count > 0 && a[0] == "set")
            {
                if (World.Player == null) return "no game";
                perGameChar = World.Player;
                perGameChar.SetOutlineColor(this, new Microsoft.Xna.Framework.Color(255, 0, 0));
            }
            var r = "pergame: colour " + (perGameChar != null && perGameChar.OwnOutlineColor.HasValue);
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.wpatches", "wt.wpatches: (tests) how many of Works' own patches are on the game", a =>
        {
            var works = typeof(WorksApi).Assembly;
            // Harmony by reflection: WorksTest is built against Works and FNA only.
            var harmony = AppDomain.CurrentDomain.GetAssemblies().First(x => x.GetName().Name == "0Harmony").GetType("HarmonyLib.Harmony");
            var all = (System.Collections.IEnumerable)harmony.GetMethod("GetAllPatchedMethods").Invoke(null, null);
            int n = 0;
            foreach (var m in all.Cast<MethodBase>().ToList())
            {
                var info = harmony.GetMethod("GetPatchInfo").Invoke(null, new object[] { m });
                if (info == null) continue;
                foreach (var kind in new[] { "Prefixes", "Postfixes", "Transpilers", "Finalizers" })
                    foreach (var p in (System.Collections.IEnumerable)info.GetType().GetField(kind).GetValue(info))
                    {
                        var method = p.GetType().GetProperty("PatchMethod").GetValue(p, null) as MethodInfo;
                        if (method != null && method.DeclaringType != null && method.DeclaringType.Assembly == works) n++;
                    }
            }
            Log.Info("wpatches: " + n);
            return "Works' patches: " + n;
        });
    }
}
