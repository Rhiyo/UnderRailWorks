// Test mod: throws while loading (OnLoad form, the least mod.json), to check that one broken mod doesn't stop the game or the
// others. Built into build/Mods; no smoke script loads it now (HalfBroken covers a mod failing in Load, smoke.sh).
using System;
using HarmonyLib;

public static class BrokenMod
{
    public static void OnLoad(Harmony harmony)
    {
        throw new InvalidOperationException("BrokenMod fails on purpose");
    }
}
