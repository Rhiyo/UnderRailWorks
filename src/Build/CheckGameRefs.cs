// Build step (build.sh): every game name compiled into UnderRailWorks.dll must exist in the game exe the build is
// against (GameRefs, src/Installer/GameRefs.cs: the launcher runs the same check against the player's exe), and the
// released mods' DLLs must refer to the game not at all (mods use Works' API, never the game's scrambled names). The
// mods allowed the game's code (GAME_MODS in tools/modbuild.sh: Co-op) are checked as UnderRailWorks.dll is, one run each.
// Usage: mono CheckGameRefs.exe <underrail.exe> <UnderRailWorks.dll or such a mod's DLL> <Works' folder (FNA...)> [--no-game <mod.dll>...]
//        mono CheckGameRefs.exe --expect-missing <underrail.exe> <probe.dll> <name>...   (the check's own test: each
//        name must be reported missing, and nothing else)
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

static class CheckGameRefs
{
    static int Main(string[] args)
    {
        int refs;
        if (args[0] == "--expect-missing")
        {
            using (var game = ModuleDefinition.ReadModule(args[1]))
            {
                var names = args.Skip(3).ToList();
                var missing = GameRefs.Missing(game, args[2], new string[0], out refs);
                if (names.Any(n => !missing.Any(m => m.Contains(n))) || missing.Any(m => !names.Any(m.Contains))) { Console.Error.WriteLine("CheckGameRefs self-test: expected exactly " + string.Join(", ", args.Skip(3).ToArray()) + " missing, got: " + string.Join(", ", missing.ToArray())); return 1; }
            }
            return 0;
        }
        int fail = 0;
        using (var game = ModuleDefinition.ReadModule(args[0]))
        {
            var missing = GameRefs.Missing(game, args[1], new[] { args[2] }, out refs);
            var name = System.IO.Path.GetFileName(args[1]);
            foreach (var m in missing) Console.Error.WriteLine("missing in the game: " + m);
            if (missing.Count > 0) { Console.Error.WriteLine(missing.Count + " of " + refs + " game names " + name + " uses aren't in " + args[0]); fail = 1; }
            else Console.WriteLine("game names: all " + refs + " " + name + " uses resolved");
            var gameName = game.Assembly.Name.Name;
            int at = Array.IndexOf(args, "--no-game");
            if (at > 0)
                foreach (var dll in args.Skip(at + 1))
                    if (GameRefs.RefersToGame(dll, gameName)) { Console.Error.WriteLine(dll + " refers to the game's own code (" + gameName + "): released mods use only Works' API"); fail = 1; }
        }
        return fail;
    }
}
