// WorksTest: named scripts (Scripts, ScriptCall; ported from klowd92's PR #2). Lines start "script".
//   WorksTest.Script   a named script of WorksTest's, added at Load (before the game fills its table: it goes in through
//                      the postfix on the fill). Each run logs its name, initiator, target, subject, n and its owner.
//   wt.script          runs it on the player through the game's table (Scripts.Run, n=3), then logs whether it exists,
//                      how many names the table has and that a game script's name is the game's (AddedBy null).
//   pexecjoblet WorksTest.Script   the game's own console command runs it by name (on the player, as target).
// Clashes between mods and with a game script's name: ClashA / ClashB (contexts.sh).
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks;

public sealed partial class WorksTest
{
    void ScriptsTest()
    {
        Scripts.Add(this, "WorksTest.Script", call =>
        {
            System.Func<Character, string> who = c => c == null ? "none" : c.IsPlayer ? "player" : c.Name;
            Log.Info("script " + call.Name + ": initiator " + who(call.Initiator) + ", target " + who(call.Target) + ", subject " + who(call.Subject)
                + ", n=" + call.Number("n") + ", has n " + call.Has("n") + ", added by " + Scripts.AddedBy(call.Name));
        });
        Commands.Add(this, "wt.script", "wt.script: (tests) WorksTest.Script run on the player through the game's script table; the table's names", a =>
        {
            var ran = Scripts.Run("WorksTest.Script", null, World.Player, new Dictionary<string, object> { { "n", 3 } });
            var names = Scripts.Names;
            var game = names.FirstOrDefault(n => Scripts.AddedBy(n) == null);
            Log.Info("scripts: ran " + ran + ", exists " + Scripts.Exists("WorksTest.Script") + ", " + names.Count + " names, a game script " + game
                + " added by " + (Scripts.AddedBy(game) ?? "the game") + ", unknown name runs " + Scripts.Run("WorksTest.NoSuchScript", null, null));
            return "ok";
        });
    }
}
