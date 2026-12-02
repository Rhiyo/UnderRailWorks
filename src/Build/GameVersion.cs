// Release step: prints the game version an underrail.exe shows on its main menu ("Version: x.y.z.w"), read from the
// exe itself (GameRefs.VersionOf, src/Installer/GameRefs.cs: also what the launcher checks against GameBuilds).
// Usage: mono GameVersion.exe <underrail.exe>   (built with src/Installer/GameRefs.cs)
using System;
using Mono.Cecil;

static class GameVersion
{
    static int Main(string[] args)
    {
        using (var module = ModuleDefinition.ReadModule(args[0]))
        {
            var v = GameRefs.VersionOf(module);
            if (v == null) { Console.Error.WriteLine("game version not found unambiguously"); return 1; }
            Console.WriteLine(v);
        }
        return 0;
    }
}
