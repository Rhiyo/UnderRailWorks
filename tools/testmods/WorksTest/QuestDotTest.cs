// WorksTest: quest ids with a dot (a content pack's quests are "<mod id>.<id>": workstest.dotq...) started, completed
// and failed by the game's OWN data objects, the ones a dialog (.udlg), a trigger or a usable object made in a campaign
// editor holds: each is made through GameCode (stable names) with the quest's name set as the data file would set it,
// and run by the method the game runs it with. Lines start "dq: ".
//   StartQuestAction (SQA) / T00392 (C33, complete) / T04244 (C34, fail): dialog actions, run by M5 (d5)
//   T01720 (SQJ0, start) / T00015 (CQJ0, complete) / T02064 (FQJ0, fail): jobs (triggers, usable objects), run by M5 (ym)
//   dotquest             a conversation ("workstest/dotquest"; dialogcraft.sh opens it as wt.talk <npc> dotquest, the
//                        plain name Works resolves): "[DQ] Start" runs SQA on workstest.dotq,
//                        the branch after it checks the quest's state (Condition.Quest, as a pack's "quest"
//                        condition does) and shows "[DQ] Active", whose "[DQ] Complete" runs C33; then "[DQ] Done".
//   wt.dqjobs            SQJ0 + FQJ0 on workstest.dotq2, SQJ0 + CQJ0 on workstest.dotq3, SQA + C34 on workstest.dotq4;
//                        SQA and C33 naming "WorksTest.dotq5" (the mod id's own case), then C33 naming workstest.dotq5.
//   wt.dqstate           the four quests' states and journal texts (after a save and a load too).
//   wt.names             mods' dialogs, songs and sounds by full name (Dialogs.Add, Music.Add, Sound.Add return
//                        "<mod id>/<name>"), Dialogs.Exists / Resolve on full, plain, clashing (QuestShort's pack has a
//                        "dotquest" dialog too) and game names, a sound played by its full and its plain id.
//   wt.dqshort           plain names (no mod id) in the game's data, resolved by Works to the mod's quest: SQA on
//                        "dotq6" starts workstest.dotq6, CQJ0 on "DotQ6" (another case) completes it; "dotclash", the
//                        short id of a quest WorksTest and QuestShort both define, is WorksTest's (later in the load
//                        order); "TargetPracticeC", a game quest's name WorksTest's pack uses as a quest id too, stays
//                        the game's (workstest.TargetPracticeC not started), and WorksTest's card warns about it.
// dialogcraft.sh runs it.
using System;
using System.Linq;
using System.Reflection;
using UnderRailWorks;

public sealed partial class WorksTest
{
    static readonly string[] DotQuests = { "workstest.dotq", "workstest.dotq2", "workstest.dotq3", "workstest.dotq4" };

    // One of the game's quest data objects with this quest name, run as the game runs it. Returns what it did.
    // stateOf: the quest whose state is reported (default: the name the data gives).
    string GameQuestData(string type, string quest, string stateOf = null)
    {
        var t = GameCode.Type(type);
        if (t == null) return type + ": no such type";
        var o = Activator.CreateInstance(t, true);
        GameCode.Field(type, type == "StartQuestAction" ? "QuestName" : "F2").SetValue(o, quest);     // as the data file's "...:QN"
        GameCode.Field(type, "F1").SetValue(o, true);                                                  // announce (the data's default)
        var run = GameCode.Method(type, "M5");
        int xp = World.Player.Xp;
        run.Invoke(o, new object[run.GetParameters().Length]);
        var line = type + " on " + quest + ": " + (stateOf == null ? "" : stateOf + " ") + "state " + Quests.State(stateOf ?? quest) + ", xp +" + (World.Player.Xp - xp);
        Log.Info("dq: " + line);
        return line;
    }

    string dotQuestDialog, blip;

    void QuestDotTest()
    {
        blip = Sound.Add(this, "blip", "sounds/blip.wav");
        Commands.Add(this, "wt.names", "wt.names: (tests) mods' dialogs, songs and sounds named \"<mod id>/<name>\" (QuestDotTest.cs)", a =>
        {
            Func<string, string> played = id => { var h = Sound.Start(this, id, 0.01f); if (h == null) return "null"; h.Stop(); return "played"; };
            var line = "dialog " + dotQuestDialog + " exists " + Dialogs.Exists(dotQuestDialog) + ", plain exists " + Dialogs.Exists("dotquest")
                + ", resolve dotquest " + Dialogs.Resolve("dotquest") + ", DOTQUEST " + Dialogs.Resolve("DOTQUEST")
                + ", game " + Dialogs.Resolve("characters\\bigbret1") + ", unknown " + Dialogs.Resolve("nosuchdialog")
                + "; song " + Music.Songs.FirstOrDefault(s => s.StartsWith("workstest/")) + "; sound " + blip + " " + played(blip) + ", plain " + played("blip");
            Log.Info("names: " + line);
            return line;
        });
        dotQuestDialog = Dialogs.Add(this, "dotquest", d =>
        {
            d.Branch("top")
                .If(Condition.Quest("workstest.dotq", QuestState.Completed), "done")
                .If(Condition.Quest("workstest.dotq", QuestState.Active), "active")
                .Else("offer");
            d.Line("offer", "[DQ] Offer").Option("[DQ] Start", "top", Outcome.Code(() => GameQuestData("StartQuestAction", "workstest.dotq")));
            d.Line("active", "[DQ] Active").Option("[DQ] Complete", "top", Outcome.Code(() => GameQuestData("T00392", "workstest.dotq")));
            d.Line("done", "[DQ] Done").Option("[DQ] Bye", Dialog.End);
            d.Start("top");
        });
        Dialogs.LineShown.Add(this, l =>
        {
            if (l.Text == null || !l.Text.StartsWith("[DQ]")) return;
            Log.Info("dq: shown \"" + l.Text + "\" answers: " + string.Join(" | ", l.Options.Select(c => c.Index + ":" + c.Text)));
        });
        Commands.Add(this, "wt.dqjobs", "wt.dqjobs: (tests) the game's quest jobs and fail action on dotted quest ids (QuestDotTest.cs)", a => string.Join("; ", new[]
        {
            GameQuestData("T01720", "workstest.dotq2"), GameQuestData("T02064", "workstest.dotq2"),
            GameQuestData("T01720", "workstest.dotq3"), GameQuestData("T00015", "workstest.dotq3"),
            GameQuestData("StartQuestAction", "workstest.dotq4"), GameQuestData("T04244", "workstest.dotq4"),
            // The data names it with the mod id's own case: the start finds the definition (the game ignores case
            // there), the journal entry gets the defined name (workstest.dotq5), completing matches it exactly.
            GameQuestData("StartQuestAction", "WorksTest.dotq5"), GameQuestData("T00392", "WorksTest.dotq5"), GameQuestData("T00392", "workstest.dotq5"),
        }));
        Commands.Add(this, "wt.dqshort", "wt.dqshort: (tests) plain quest names in the game's data, a short id two mods share, a game quest's name (QuestDotTest.cs)", a =>
        {
            var parts = new[]
            {
                GameQuestData("StartQuestAction", "dotq6", "workstest.dotq6"), GameQuestData("T00015", "DotQ6", "workstest.dotq6"),
                GameQuestData("StartQuestAction", "dotclash", "workstest.dotclash"), "questshort.dotclash state " + Quests.State("questshort.dotclash"),
                GameQuestData("StartQuestAction", "TargetPracticeC", "workstest.TargetPracticeC"),
            };
            // The card's notes (ModInfo.ContentWarnings, Works' internals: read only).
            var me = ModLoader.Find("WorksTest");
            var notes = ((System.Collections.Generic.List<string>)typeof(ModInfo).GetField("ContentWarnings", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(me)).ToList();
            var line = string.Join("; ", parts) + "; card: " + (notes.FirstOrDefault(n => n.Contains("TargetPracticeC")) ?? "no note");
            Log.Info("dq: short " + line);
            return line;
        });
        Commands.Add(this, "wt.dqstate", "wt.dqstate: (tests) the dotted quests' states and journal texts (QuestDotTest.cs)", a =>
        {
            var line = string.Join("; ", DotQuests.Select(q => q + " " + Quests.State(q) + " \"" + Quests.JournalText(q) + "\""));
            Log.Info("dq: state " + line);
            return line;
        });
    }
}
