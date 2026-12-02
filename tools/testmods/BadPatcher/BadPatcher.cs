// Test only (tools/smoketest/patchers.sh): a preloader patcher that adds a type (BadPatcher.Marker), then throws.
// Works must leave it out of the game, its type included (wt.patched: "BadPatcher.Marker absent"), and not load the mod.
using System;
using Mono.Cecil;

namespace BadPatcher
{
    public static class Patcher
    {
        public static void Patch(ModuleDefinition game)
        {
            game.Types.Add(new TypeDefinition("BadPatcher", "Marker", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed, game.TypeSystem.Object));
            throw new InvalidOperationException("BadPatcher fails on purpose");
        }
    }
}
