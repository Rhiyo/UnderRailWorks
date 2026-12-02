// Test mod (tools/smoketest/contexts.sh): two mods using the same names (REPORT.md 4), with ClashB (id "ClashA_feat"):
//   game text ui/works_clash   both packs set it: ClashB's (later in the load order) is used; switched off, ClashA's
//                              comes back (clash.text says which)
//   quest clash_quest          ClashA's pack defines it (ClashA.clash_quest), ClashB's names that id explicitly:
//                              ClashB's isn't added (an error on its card), ClashB still loads
//   variable clash_flag        ClashA's own (ClashA.clash_flag); ClashB's pack sets it explicitly: logged as shared
//   feat "feat_one"            ClashB adds feat "one": their keys once met (mod_clasha_feat_one); now
//                              mod_clasha__feat_5fone and mod_clasha_5ffeat__one, both added
//   named script clash.script  both add it (Scripts.Add): ClashB's runs; switched off, ClashA's comes back. ClashB also
//                              takes a game script's name (clash.takegame, once the game is up): its own runs for it;
//                              switched off, the game's is back. clash.script says which ran and who owns each name.
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks;

namespace ClashA
{
    public sealed class ClashAMod : WorksMod
    {
        static string taken;     // the game script's name ClashB took (clash.script remembers it for after ClashB went)
        public override void Load()
        {
            Feats.Add(this, "feat_one", "Clash feat A", "Test only.");
            Commands.Add(this, "clash.text", "clash.text: (tests) the game text ui/works_clash in effect", a => "text " + Text.Get("ui/works_clash"));
            Scripts.Add(this, "clash.script", call => { var seen = call.Raw("seen") as List<string>; if (seen != null) seen.Add("A"); });
            Commands.Add(this, "clash.script", "clash.script: (tests) which clash.script runs, and the game script ClashB took", a =>
            {
                var seen = new List<string>();
                Scripts.Run("clash.script", null, null, new Dictionary<string, object> { { "seen", seen } });
                var line = "clash.script ran " + string.Join(",", seen) + ", by " + Scripts.AddedBy("clash.script");
                var theirs = Scripts.Names.FirstOrDefault(n => n != "clash.script" && Scripts.AddedBy(n) == "ClashA_feat");
                if (theirs != null)
                {
                    taken = theirs;
                    seen.Clear();
                    Scripts.Run(taken, null, null, new Dictionary<string, object> { { "seen", seen } });     // ClashB's: the game's isn't run here
                    line += "; game script " + taken + " ran " + string.Join(",", seen) + ", by " + Scripts.AddedBy(taken);
                }
                else if (taken != null) line += "; game script " + taken + " by " + (Scripts.AddedBy(taken) ?? "the game") + ", exists " + Scripts.Exists(taken);
                return line;
            });
        }
    }
}
