// Test mod (tools/smoketest/contexts.sh): ClashA's other half (see ClashA.cs). Its id is "ClashA_feat", so its feat
// "one" had the key ClashA's feat "feat_one" had before feat keys were escaped (ModIds.FeatKey): both are added now.
// Named scripts: clash.script as ClashA has, and (clash.takegame, once the game is up) the first game script's name.
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks;

namespace ClashB
{
    public sealed class ClashBMod : WorksMod
    {
        public override void Load()
        {
            var f = Feats.Add(this, "one", "Clash feat B", "Test only.");
            Log.Info("feat one added: " + (f != null));
            Scripts.Add(this, "clash.script", call => { var seen = call.Raw("seen") as List<string>; if (seen != null) seen.Add("B"); });
            Commands.Add(this, "clash.takegame", "clash.takegame: (tests) adds a script with the first game script's name", a =>
            {
                var game = Scripts.Names.FirstOrDefault(n => Scripts.AddedBy(n) == null);
                if (game == null) return "no game script";
                Scripts.Add(this, game, call => { var seen = call.Raw("seen") as List<string>; if (seen != null) seen.Add("B"); });
                return "took " + game;
            });
        }
    }
}
