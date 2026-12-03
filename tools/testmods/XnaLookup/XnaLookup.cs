// Test mod (tools/smoketest/loader.sh): a plain mod (OnLoad(Harmony, log), no reference to UnderRailWorks or XNA) that
// looks XNA up by name at run time, as mods for the stock game do (VaultVox finds XNA's Game this way for Ctrl+hover):
// the loaded assembly named Microsoft.Xna.Framework.Game and its type Microsoft.Xna.Framework.Game, and Vector2 and a
// nested type by their full XNA 4.0 names. Works' XNA facades (UnderRailWorks\xna\) forward them to FNA: each must be
// FNA's own type, the one the game runs on.
using System;
using System.Linq;
using System.Reflection;

public static class XnaLookup
{
    const string Xna = ", Version=4.0.0.0, Culture=neutral, PublicKeyToken=842cf8be1de50553";

    public static void OnLoad(HarmonyLib.Harmony harmony, Action<string> log)
    {
        // VaultVox's lookup, as it is.
        Type game = null; Assembly found = null;
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            if (a.GetName().Name == "Microsoft.Xna.Framework.Game") { found = a; game = a.GetType("Microsoft.Xna.Framework.Game"); break; }
        var fna = Type.GetType("Microsoft.Xna.Framework.Game, FNA");
        log("XNA lookup: assembly " + (found == null ? "none" : found.FullName) + "; Game " + (game == null ? "none" : "from " + game.Assembly.GetName().Name)
            + ", FNA's own: " + (game != null && game == fna));
        var v = Type.GetType("Microsoft.Xna.Framework.Vector2, Microsoft.Xna.Framework" + Xna);
        log("XNA lookup: Vector2 by its XNA name " + (v == null ? "none" : "from " + v.Assembly.GetName().Name) + ", FNA's own: " + (v != null && v == Type.GetType("Microsoft.Xna.Framework.Vector2, FNA")));
        var n = Type.GetType("Microsoft.Xna.Framework.Graphics.ModelBoneCollection+Enumerator, Microsoft.Xna.Framework.Graphics" + Xna);
        log("XNA lookup: nested ModelBoneCollection+Enumerator " + (n == null ? "none" : "from " + n.Assembly.GetName().Name));
        log("XNA lookup: XNA assemblies listed: " + string.Join(", ", AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).Where(s => s.StartsWith("Microsoft.Xna.Framework")).OrderBy(s => s, StringComparer.Ordinal).ToArray()));
    }
}
