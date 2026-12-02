// Test only (tools/smoketest/patchers.sh): a preloader patcher that breaks the rule: it adds a static method to the
// game's second type (the first after <Module>), so every later method's metadata token moves. Works runs it and warns.
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ShiftPatcher
{
    public static class Patcher
    {
        public static void Patch(AssemblyDefinition game)
        {
            var m = new MethodDefinition("ShiftPatcherAdded", MethodAttributes.Public | MethodAttributes.Static, game.MainModule.TypeSystem.Void);
            m.Body.GetILProcessor().Emit(OpCodes.Ret);
            game.MainModule.Types[1].Methods.Add(m);
        }
    }
}
