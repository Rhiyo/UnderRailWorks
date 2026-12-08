// WorksTest: the stock game re-saving a save made with mods (tools/smoketest/resave.sh). Lines start "rs: ".
//   wt.rsprep   the player gets The Prospector's Lucky Pick (a content-pack item) and wears it, the Works Grit feat (a
//               mod feat) and WorksTest's save-data probe
//   wt.rscheck  which of those the player has now: "rs: worn True, feat True, probe v..."
using System.Linq;
using UnderRailWorks;

public sealed partial class WorksTest
{
    const string ResavePick = "works\\theprospector\\lucky_pick", ResavePickName = "Prospector's Lucky Pick";

    void ResaveTest()
    {
        Commands.Add(this, "wt.rsprep", "wt.rsprep: the player wears The Prospector's Lucky Pick, has the Works Grit feat and the save-data probe (resave.sh)", a =>
        {
            var p = World.Player;
            bool added = p.Inventory.Add(ResavePick, 1, false);
            var it = p.Inventory.Items.LastOrDefault(i => i.Name == ResavePickName);
            bool worn = it != null && p.Equipment.Equip(it);
            bool feat = Feats.Give(p, grit.Key) || p.HasFeat(grit.Key);
            SaveData.Set("probe", "v" + Info.VersionText);
            var r = "rs: prep added " + added + ", worn " + worn + ", feat " + feat;
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.rscheck", "wt.rscheck: whether the player still wears the Lucky Pick, has Works Grit and the probe (resave.sh)", a =>
        {
            var p = World.Player;
            bool worn = p.Equipment.All.Any(kv => kv.Value != null && kv.Value.Name == ResavePickName);
            bool inBag = p.Inventory.Items.Any(i => i.Name == ResavePickName);
            var r = "rs: worn " + worn + ", in bag " + inBag + ", feat " + p.HasFeat(grit.Key) + ", probe " + (SaveData.Get<string>("probe") ?? "none");
            Log.Info(r);
            return r;
        });
    }
}
