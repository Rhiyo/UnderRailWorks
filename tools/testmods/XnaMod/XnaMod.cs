// Test mod (tools/smoketest/loader.sh): a plain mod (OnLoad(Harmony, log), no reference to UnderRailWorks) built against
// an assembly named Microsoft.Xna.Framework (XnaStub.cs, not shipped), as mods compiled against the stock game are. A
// method with an XNA type in its signature and a field of one: they resolve only if Works answers that name with FNA.
using System;
using Microsoft.Xna.Framework;

public static class XnaMod
{
    public static Vector2 Last;
    static Vector2 Triple(Vector2 v) { return new Vector2(v.X * 3, v.Y * 3); }

    public static void OnLoad(HarmonyLib.Harmony harmony, Action<string> log)
    {
        Last = Triple(new Vector2(1, 2));
        log("XNA probe: vector " + Last.X + "," + Last.Y + " from " + typeof(Vector2).Assembly.GetName().Name);
    }
}
