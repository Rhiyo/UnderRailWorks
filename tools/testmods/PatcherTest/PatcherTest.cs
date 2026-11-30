// Test only (tools/smoketest/patchers.sh): a preloader patcher (mod.json "patcher", the DLL in patchers\). It changes
// the main menu's version line from "Version: 1.3.1.2" to "Version: 1.3.1.2 (PatcherTest)" (the format string right
// after the "ui/MainMenu_Version" text key, found without any of the game's names) and adds a new type,
// PatcherTest.Marker, whose static Text() returns "patched by PatcherTest" (WorksTest's wt.patched reads it). New
// members go in a new type, so the game's stock metadata tokens stay as they are.
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace PatcherTest
{
    public static class Patcher
    {
        public static void Patch(ModuleDefinition game)
        {
            int changed = 0;
            foreach (var type in game.GetTypes())
                foreach (var method in type.Methods.Where(m => m.HasBody))
                    foreach (var i in method.Body.Instructions)
                        if (i.OpCode == OpCodes.Ldstr && (string)i.Operand == "ui/MainMenu_Version")
                        {
                            var format = i.Next;
                            while (format != null && !(format.OpCode == OpCodes.Ldstr)) format = format.Next;
                            if (format == null || (string)format.Operand != ": {0}") throw new Exception("the version line's format isn't \": {0}\"");
                            format.Operand = ": {0} (PatcherTest)";
                            changed++;
                        }
            if (changed != 1) throw new Exception("expected one version line, found " + changed);

            var marker = new TypeDefinition("PatcherTest", "Marker", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.Class, game.TypeSystem.Object);
            var text = new MethodDefinition("Text", MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, game.TypeSystem.String);
            var il = text.Body.GetILProcessor();
            il.Emit(OpCodes.Ldstr, "patched by PatcherTest");
            il.Emit(OpCodes.Ret);
            marker.Methods.Add(text);
            game.Types.Add(marker);
        }
    }
}
