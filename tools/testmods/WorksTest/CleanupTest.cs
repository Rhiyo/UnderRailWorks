// WorksTest: the cleanups of Nov 30 2026 (group E). Lines start "e: ".
//   wt.logline <text>: Notify.Log(text) in light blue (built on Notify.AddFeedLine): the line in the Chat feed, and
//     whether Notify.FeedLineAdded saw it (it shouldn't: lines added by Works aren't reported as the game's).
//   wt.remap [leave|check]: Sound.Remap's effect seen through Sound.Start on the first ambient sound id: it plays,
//     remapped to an id the game doesn't have it doesn't (null handle), remapped to itself it plays again.
//   wt.who: every character in the zone as "name|id|blueprint" (Character.Id, Character.Blueprint: content packs'
//     "character" picks by these).
// content/dialogchange.json changes the game's own options of interfacing\blaineshopintercom and
// interfacing\cc_advertisementconsole ("change" in dialogPatches): works.dialog shows the result. "Leave." is picked by
// node ids (the line by its GUID alone, the option by its whole node name), the others by text (the logged fallback).
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class WorksTest
{
    string lastLogLine;

    void CleanupTest()
    {
        Notify.FeedLineAdded.Add(this, ev => { var l = ev.Line; if (l.Text != null && l.Text.StartsWith("E-line")) Log.Info("e: FeedLineAdded saw " + l.Text); });
        Commands.Add(this, "wt.who", "wt.who: the zone's characters as name|id|blueprint (CleanupTest.cs)", a =>
        {
            var all = World.Characters.Select(c => c.Name + "|" + (c.Id ?? "") + "|" + (c.Blueprint ?? "-")).ToList();
            Log.Info("e: who: " + all.Count + " characters, " + World.Characters.Count(c => c.Blueprint != null) + " with a blueprint: " + string.Join("; ", all.Take(40)));
            return all.Count.ToString();
        });
        Commands.Add(this, "wt.logline", "wt.logline <text>: Notify.Log(text) in light blue (CleanupTest.cs)", a =>
        {
            lastLogLine = a.Length == 0 ? "E-line" : string.Join(" ", a);
            Notify.Log(lastLogLine, new Color(120, 200, 255));
            Log.Info("e: logged " + lastLogLine);
            return "logged " + lastLogLine;
        });
        // wt.remap [leave|check]: the whole cycle; leave: remapped to an unknown id and left so (a reload of WorksTest
        // must drop it: Sound.Forget); check: whether it plays now.
        Commands.Add(this, "wt.remap", "wt.remap [leave|check]: Sound.Remap seen through Sound.Start (CleanupTest.cs)", a =>
        {
            var ids = Sound.Ids;
            var id = ids.FirstOrDefault(i => i.IndexOf("ambient", StringComparison.OrdinalIgnoreCase) >= 0) ?? ids.FirstOrDefault();
            Func<bool> plays = () => { var h = Sound.Start(this, id, 0.05f); if (h == null) return false; h.Stop(); return true; };
            string r;
            if (a.Length > 0 && a[0] == "check") r = "remap check: plays " + plays();
            else if (a.Length > 0 && a[0] == "leave") { Sound.Remap(this, id, "WorksTest.NoSuchSound"); r = "remap leave: plays " + plays(); }
            else
            {
                bool before = plays();
                Sound.Remap(this, id, "WorksTest.NoSuchSound");
                bool remapped = plays();
                Sound.Remap(this, id, id);
                r = "remap: before " + before + ", remapped " + remapped + ", back " + plays();
            }
            Log.Info("e: " + r);
            return r;
        });
    }
}
