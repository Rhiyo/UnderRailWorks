// WorksTest: the reviewer's fixes of Nov 30 2026 (branch k-fixes). Lines start "kf: ". tools/smoketest/kfixes.sh runs them.
//   wt.kfmenu (main menu): ModLoader.SwitchOn of WtNeedsLater, whose requirement WtLater starts only with the game
//     (a "patcher", off in mods.ini): both switched on for the next start, WtNeedsLater not loaded now; EntryTest (an
//     entry mod) switched off for the next start, then WtNeedsEntry (requires it) switched on: EntryTest switched on
//     again (Enabled); Mods.Match's backup profile not made the current one; WorksLog.Write with an empty and a null
//     source (wt.kfseen logs the LogLine.Source WorksLog.Written saw).
//   wt.kfticks (in a game): three statuses on the player: kfA removes itself at its first tick (StatusEffect.Remove
//     in its ModStatus.Ticked handler), kfB counts its ticks, kfC (1 turn) removes
//     itself at every tick; wt.kfticksdone logs how often each came off (StatusEffects.Removed) and whether kfB
//     ticked in the round kfA was removed.
//   wt.kfdialog (in a game): Dialogs.StockLines of characters\bigbret1, with a patch of that dialog calling
//     Dialogs.StockLines of it again (no endless recursion).
//   wt.kfnulls: from then on, a store read (Stores.Loading) and a loot roll (Loot.Rolling) try null item paths
//     (StoreLoad.Add, StoreShipment.AddItem, LootRoll.Add): logged once each.
//   wt.kfcraft (in a game): crafts the recipe kfboom, whose make function throws: reported as WorksTest's error.
//   wt.kfsound (in a game): a short sound started; each frame after, the first time it isn't Active, its State and
//     what Stop() answers then are logged.
// The comment review's bugs (Dec 2 2026):
//   wt.kfrefuse (in a game): ModStatus kfR applied (10 turns), applied again while a StatusEffects.Applying handler
//     refuses it (the one on stays, 10 turns, not removed), then again (20 turns: replaced, removed once); how often
//     Applying ran for it (once per Apply).
//   wt.kfzone (in a game): Zones.Add of wt_testzone again with another name: the world index updated at once (Works
//     logs the zone it updates, with the name), then the first name back.
//   wt.kfxp (in a game): the player one ability point more and the XP for a level-up (the script then opens the
//     level-up screen with S); wt.kflower: on that screen, CharacterCreation.LowerAbility at an ability's starting
//     value (refused, as the row's minus), after a raise (back), and again (refused).
using System;
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks;

public sealed partial class WorksTest
{
    ModStatus kfA, kfB, kfC, kfR;
    bool kfRefuse; int kfRApplying, kfRRemoved;
    bool kfTicking, kfNulls, kfStoreSeen, kfLootSeen, kfRecurse, kfSoundWatch;
    int kfFrame, kfARemovedAt = -1, kfBTicks, kfARemoved, kfCRemoved, kfInner = -1;
    bool kfBInRound;
    SoundHandle kfSound;
    readonly List<string> kfSources = new List<string>();

    void KFixTest()
    {
        GameEvents.Update.Add(this, e =>
        {
            kfFrame++;
            if (kfSoundWatch && kfSound != null && !kfSound.Active)
            {
                kfSoundWatch = false;
                var state = kfSound.State;
                Log.Info("kf: sound finished: state " + (state == null ? "null" : state.ToString()) + ", stop " + kfSound.Stop());
            }
        });

        // Menu: switching with requirements that start only with the game; Match's backup; log sources.
        WorksLog.Written.Add(this, l => { if (l.Text.StartsWith("kf-src")) kfSources.Add("[" + l.Source + "]"); });
        Commands.Add(this, "wt.kfmenu", "wt.kfmenu: (main menu) requirements that start with the game, Match's backup, log sources (KFixTest.cs)", a =>
        {
            Func<string, string> st = id => { var m = ModLoader.Find(id); return m == null ? "none" : "loaded " + m.Loaded + " enabled " + m.Enabled; };
            var also = new List<string>();
            var r = ModLoader.SwitchOn("WtNeedsLater", also);
            Log.Info("kf: on WtNeedsLater: " + (r ?? "ok") + ", with " + string.Join(",", also.ToArray()) + "; WtNeedsLater " + st("WtNeedsLater") + "; WtLater " + st("WtLater"));
            r = ModLoader.SwitchOff("EntryTest");
            Log.Info("kf: off EntryTest: " + (r ?? "ok") + "; EntryTest " + st("EntryTest"));
            also.Clear(); r = ModLoader.SwitchOn("WtNeedsEntry", also);
            Log.Info("kf: on WtNeedsEntry: " + (r ?? "ok") + ", with " + string.Join(",", also.ToArray()) + "; EntryTest " + st("EntryTest") + "; WtNeedsEntry " + st("WtNeedsEntry"));

            // A profile with EntryTest on, applied while EntryTest still runs but is switched off for the next start
            // (with WtNeedsEntry, which requires it): both switched on again.
            ModLoader.SaveProfile("wt-kf-entry");
            ModLoader.SwitchOff("EntryTest");
            var offNow = "EntryTest " + st("EntryTest") + ", WtNeedsEntry " + st("WtNeedsEntry");
            var applied = ModLoader.ApplyProfile("wt-kf-entry");
            Log.Info("kf: profile while off for the next start: " + offNow + "; applied " + (applied ?? "ok") + "; EntryTest " + st("EntryTest") + "; WtNeedsEntry " + st("WtNeedsEntry"));
            ModLoader.DeleteProfile("wt-kf-entry");

            ModLoader.SaveProfile("wt-kf");
            var match = Mods.Match(Mods.Running(true), "wt-kf-backup");
            Log.Info("kf: match backup saved " + ModLoader.HasProfile("wt-kf-backup") + ", current " + (ModLoader.CurrentProfile ?? "null") + ", failed " + match.Failed.Count);
            ModLoader.DeleteProfile("wt-kf-backup"); ModLoader.DeleteProfile("wt-kf");

            WorksLog.Write(LogLevel.Info, "", "kf-src: an empty source");
            WorksLog.Write(LogLevel.Info, null, "kf-src: a null source");
            return "kf menu done";
        });
        Commands.Add(this, "wt.kfseen", "wt.kfseen: the sources WorksLog.Written saw for wt.kfmenu's lines (KFixTest.cs)", a =>
        {
            var r = "sources " + string.Join(" ", kfSources.ToArray());
            Log.Info("kf: log " + r);
            return r;
        });

        // Ticks: removing effects from Ticked handlers.
        kfA = StatusEffects.Add(this, "kfA", "KF A", "Test: removes itself at its first tick.", "Status.PsiBoost");
        kfB = StatusEffects.Add(this, "kfB", "KF B", "Test: counts its ticks.", "Status.PsiBoost");
        kfC = StatusEffects.Add(this, "kfC", "KF C", "Test: removes itself at every tick.", "Status.PsiBoost");
        kfA.Ticked.Add(this, t =>
        {
            if (!kfTicking || kfARemovedAt >= 0) return;
            kfARemovedAt = kfFrame;
            t.Effect.Remove();
            Log.Info("kf: A removes itself at frame " + kfFrame + ", still on during the round " + kfA.Has(t.Character));
        });
        kfB.Ticked.Add(this, t =>
        {
            if (!kfTicking) return;
            kfBTicks++;
            if (kfARemovedAt == kfFrame) kfBInRound = true;
        });
#pragma warning disable 618
#pragma warning restore 618
        kfC.Ticked.Add(this, t => { if (kfTicking) t.Effect.Remove(); });
        StatusEffects.Removed.Add(this, c =>
        {
            if (!kfTicking) return;
            if (c.Code == kfA.Code) kfARemoved++;
            if (c.Code == kfC.Code) kfCRemoved++;
        });
        Commands.Add(this, "wt.kfticks", "wt.kfticks: statuses that remove themselves while ticking (KFixTest.cs)", a =>
        {
            var p = World.Player;
            kfA.Remove(p); kfB.Remove(p); kfC.Remove(p);
            kfTicking = true; kfARemovedAt = -1; kfBTicks = 0; kfARemoved = 0; kfCRemoved = 0; kfBInRound = false;
            var r = "A " + kfA.Apply(p, 10) + ", B " + kfB.Apply(p, 10) + ", C " + kfC.Apply(p, 1);
            Commands.CloseConsole();
            Log.Info("kf: ticks started: " + r);
            return r;
        });
        Commands.Add(this, "wt.kfticksdone", "wt.kfticksdone: what wt.kfticks' statuses did (KFixTest.cs)", a =>
        {
            var p = World.Player;
            var r = "A removed " + kfARemoved + " (on " + kfA.Has(p) + "), B ticks " + kfBTicks + ", B in A's round " + kfBInRound + ", C removed " + kfCRemoved + " (on " + kfC.Has(p) + ")";
            kfTicking = false; kfB.Remove(p);
            Log.Info("kf: ticks: " + r);
            return r;
        });

        // ModStatus.Apply refused by StatusEffects.Applying over one already on: the one on stays.
        kfR = StatusEffects.Add(this, "kfR", "KF R", "Test: a re-apply refused.", "Status.PsiBoost");
        StatusEffects.Applying.Add(this, c => { if (c.Code != kfR.Code) return; kfRApplying++; if (kfRefuse) c.Cancel(); });
        StatusEffects.Removed.Add(this, c => { if (c.Code == kfR.Code) kfRRemoved++; });
        Commands.Add(this, "wt.kfrefuse", "wt.kfrefuse: a ModStatus re-applied while Applying refuses it (KFixTest.cs)", a =>
        {
            var p = World.Player;
            kfR.Remove(p); kfRApplying = 0; kfRRemoved = 0;
            Func<string> left = () => { var e = p.StatusEffects.FirstOrDefault(x => x.Code == kfR.Code); return e == null ? "none" : Math.Round(e.TurnsLeft) + " turns left"; };
            var r1 = kfR.Apply(p, 10);
            var s1 = left();
            kfRefuse = true; var r2 = kfR.Apply(p, 30); kfRefuse = false;
            var s2 = left() + ", removed " + kfRRemoved;
            var r3 = kfR.Apply(p, 20);
            var s3 = left() + ", removed " + kfRRemoved;
            var r = "first " + r1 + " (" + s1 + "); refused " + r2 + " (" + s2 + "); again " + r3 + " (" + s3 + "); applying ran " + kfRApplying;
            kfR.Remove(p);
            Log.Info("kf: refuse: " + r);
            return r;
        });

        // Zones.Add of an id already added: the index follows.
        Commands.Add(this, "wt.kfzone", "wt.kfzone: wt_testzone added again with another name, then back (KFixTest.cs)", a =>
        {
            Zones.Add(this, "wt_testzone", "KF Zone Again", "wa-shop");
            Zones.Add(this, "wt_testzone", "Works Test Zone", "wa-shop");
            return "kfzone: " + Zones.IsModZone("workstest.wt_testzone");
        });

        // CharacterCreation.LowerAbility on a level-up: the row's minimum.
        Commands.Add(this, "wt.kfxp", "wt.kfxp: the player gets an ability point and the XP for a level-up (KFixTest.cs)", a =>
        {
            var p = World.Player;
            p.AbilityPoints += 1;
            if (!p.CanLevelUp) p.GiveXp(Math.Max(1, Progression.XpFor(p.Level + 1) - p.Xp), "test");
            Commands.CloseConsole();
            var r = "level " + p.Level + ", can level up " + p.CanLevelUp + ", ability points " + p.AbilityPoints;
            Log.Info("kf: xp: " + r);
            return r;
        });
        Commands.Add(this, "wt.kflower", "wt.kflower: on the level-up screen, LowerAbility at the start, after a raise and again (KFixTest.cs)", a =>
        {
            var c = CharacterCreation.LevelUpScreen;
            if (c == null) { Log.Info("kf: lower: no level-up screen"); return "no level-up screen"; }
            var first = c.AbilityNames.First();
            int start = c.BaseAbility(first);
            bool atStart = c.LowerAbility(first);
            var raised = c.AbilityNames.FirstOrDefault(n => c.RaiseAbility(n));
            int up = raised == null ? -1 : c.BaseAbility(raised);
            bool back = raised != null && c.LowerAbility(raised);
            int now = raised == null ? -1 : c.BaseAbility(raised);
            bool again = raised != null && c.LowerAbility(raised);
            var r = first + " " + start + ": lowered at the start " + atStart + " (" + c.BaseAbility(first) + "); raised " + (raised ?? "none") + " to " + up
                + ", lowered " + back + " (" + now + "), again " + again + "; points " + c.AbilityPoints;
            Log.Info("kf: lower: " + r);
            return r;
        });

        // Dialogs.StockLines from a patch of the same dialog.
        Dialogs.Patch(this, "characters\\bigbret1", p =>
        {
            if (!kfRecurse) return;
            kfInner = Dialogs.StockLines("characters\\bigbret1").Count;
        });
        Commands.Add(this, "wt.kfdialog", "wt.kfdialog: Dialogs.StockLines with a patch that reads the same dialog (KFixTest.cs)", a =>
        {
            kfRecurse = true; kfInner = -1;
            int outer;
            try { outer = Dialogs.StockLines("characters\\bigbret1").Count; } finally { kfRecurse = false; }
            var r = "StockLines from a patch: inner " + kfInner + ", outer " + outer;
            Log.Info("kf: " + r);
            return r;
        });

        // Null item paths in store reads and loot rolls.
        Stores.Loading.Add(this, r =>
        {
            if (!kfNulls || kfStoreSeen) return;
            kfStoreSeen = true;
            var added = r.Add("kf:null", null);
            var first = r.Shipments.FirstOrDefault();
            Log.Info("kf: null paths: store add " + (added == null ? "null" : "a shipment") + ", item " + (first == null ? "no shipment" : first.AddItem(null).ToString()));
        });
        Loot.Rolling.Add(this, r =>
        {
            if (!kfNulls || kfLootSeen) return;
            kfLootSeen = true;
            Log.Info("kf: null paths: loot add " + r.Add(null));
        });
        Commands.Add(this, "wt.kfnulls", "wt.kfnulls: the next store read and loot roll try null item paths (KFixTest.cs)", a => { kfNulls = true; kfStoreSeen = kfLootSeen = false; return "kfnulls on"; });

        // A recipe whose make function throws.
        Crafting.AddRecipe(this, "kfboom", "KF Boom", "Medicine", c => { throw new InvalidOperationException("kf boom"); }, RecipeSlot.Item("Bandages", "med.bandage", 0, 2));
        Commands.Add(this, "wt.kfcraft", "wt.kfcraft: craft a recipe whose make function throws (KFixTest.cs)", a =>
        {
            var p = World.Player;
            p.Inventory.Add("consumables\\medicine\\bandage", 2, false);
            var bandage = p.Inventory.Items.FirstOrDefault(i => i.Code == "med.bandage");
            var why = bandage == null ? "no bandage" : Crafting.CraftAs(p, "works_workstest_kfboom", new Dictionary<string, string> { { "Bandages", ItemMoves.KeyOf(bandage) } });
            Log.Info("kf: craft kfboom: " + (why ?? "done") + ", failures " + ModLoader.Find(Id).Failures);
            return "kfcraft: " + (why ?? "done");
        });

        // SoundHandle.Stop after the sound finished.
        Commands.Add(this, "wt.kfsound", "wt.kfsound [id]: a short sound; Stop() once it finished (KFixTest.cs)", a =>
        {
            var id = a.Length > 0 ? a[0] : "ExplosiveTick";
            kfSound = Sound.Start(this, id, 0.5f);
            kfSoundWatch = kfSound != null;
            var r = "sound " + id + (kfSound == null ? ": no handle" : " started: " + kfSound.State);
            Log.Info("kf: " + r);
            return r;
        });
    }
}
