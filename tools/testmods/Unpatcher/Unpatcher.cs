// Test mod (tools/smoketest/loader.sh): the classic slip in BepInEx plugins' unload code, harmony.UnpatchAll() with no
// id, which removes every owner's patches (Works' own too), in its Load and in its Unload. Works must notice both (at
// the start and when it's switched off from the main menu), put its own patches back and name this mod.
using UnderRailWorks;

public sealed class Unpatcher : WorksMod
{
    // At the start too (Works' quick check after each mod's Load), then again when switched off (the full check).
    public override void Load() { new HarmonyLib.Harmony("Unpatcher.own").UnpatchAll(); Log.Info("loaded, unpatched everything"); }
    public override void Unload() { new HarmonyLib.Harmony("Unpatcher.own").UnpatchAll(); Log.Info("unpatched everything"); }
}
