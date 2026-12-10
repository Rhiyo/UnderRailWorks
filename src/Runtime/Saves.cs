// UnderRailWorks: keeps every save loadable by the stock game, and the game's lifecycle events. What the game does,
// measured from its code (UnderRailWorks.md, "Saves and lifecycle"): a save folder is global.dat (the game state
// cyt, written by d6f.b(folder, transitional)) plus bulk storage, where each visited zone is stored by bl1.yp (on a
// save, and when the player leaves the zone); the stock binder throws on any type it doesn't know.
// So Works:
// - takes the characters mods placed (World.Place) out of a zone right before bl1.yp stores it, and puts them back
//   after a save (after leaving, they come back when the zone loads again);
// - takes mod quests out of the quest lists while global.dat is written, and keeps their state in a global variable
//   per quest ("works_quest_<id>" = "active|completed|failed,read,index": plain strings the stock game ignores),
//   rebuilding them after a load;
// - refuses, at the binder, to write any type from Works or a mod (SaveGuard): a save fails rather than becoming
//   unloadable.
// Mods keep their own state in Variables (bool, int, float, string): that is saved, and the stock game ignores it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// Arguments of GameEvents.NewGame, GameLoaded and GameStarted: how the game that is now the current one began.
public sealed class GameStart
{
    internal GameStart() { }
    // True for a new game (NewGame, and GameStarted after it); false for a loaded save.
    public bool IsNew { get; internal set; }
    // The loaded save's folder name ("quicksave", "autosave"...; SaveGames.LoadedFrom); null for a new game.
    public string Save { get; internal set; }
}
// Arguments of GameEvents.ZoneLoaded and ZoneSettled: the zone the player arrived in.
public sealed class ZoneLoad
{
    internal ZoneLoad() { }
    // The zone's id (World.ZoneId).
    public string Zone { get; internal set; }
    // True when this is the player's first visit to the zone in this game (false for a loaded save, and when a
    // reloaded mod catches up with the zone it is in).
    public bool FirstVisit { get; internal set; }
}
// Arguments of GameEvents.Saving and Saved: the save being written.
public sealed class SaveWrite
{
    internal SaveWrite() { }
    // The save's folder name ("quicksave", "autosave", or the name the player gave).
    public string Name { get; internal set; }
}

// The game as a whole: a new game, a load, zones loaded and left, saving, game time, each update, the game ending.
// Everything else happening in the game is an event in its own area: Items.Using, Trade.Opened, Combat.Started,
// Dialogs.Started, StatusEffects.Applied...
public static partial class GameEvents
{
    // A new game was created (before character creation; GameStart.IsNew true). Not for the game made behind
    // Session.OpenCharacterCreation or Session.ChooseNewGameRules (not a game yet): after OpenCharacterCreation, NewGame
    // comes when its creation is accepted and no CharacterCreation.Accepting handler cancelled the start.
    public static readonly Hook<Action<GameStart>> NewGame = new Hook<Action<GameStart>>("GameEvents.NewGame");
    // A save was loaded (the game state, the current zone and the player are there): GameStart.Save is its folder name.
    public static readonly Hook<Action<GameStart>> GameLoaded = new Hook<Action<GameStart>>("GameEvents.GameLoaded");
    // Another game is now the current one: after NewGame and after GameLoaded (GameStart.IsNew says which). Reset a
    // mod's per-game state here (one handler instead of the same reset on both; SaveData already belongs to the new
    // game).
    public static readonly Hook<Action<GameStart>> GameStarted = new Hook<Action<GameStart>>("GameEvents.GameStarted");
    // A zone was loaded (entering it, or loading a save), with the player in it: ZoneLoad.Zone (World.ZoneId) and
    // whether this is the player's first visit.
    public static readonly Hook<Action<ZoneLoad>> ZoneLoaded = new Hook<Action<ZoneLoad>>("GameEvents.ZoneLoaded");
    // Before the game writes a save: SaveWrite.Name is the save's folder name ("quicksave", "autosave"...).
    public static readonly Hook<Action<SaveWrite>> Saving = new Hook<Action<SaveWrite>>("GameEvents.Saving");
    // After the game wrote a save and Works wrote the mods' save data: SaveWrite.Name is the save's folder name. Not
    // when the game didn't write it (its SaveError file): no mod data is written then either.
    public static readonly Hook<Action<SaveWrite>> Saved = new Hook<Action<SaveWrite>>("GameEvents.Saved");
    // A zone the player arrived in (a new game, a transition, a loaded save) has had its first game update: what the
    // zone starts on arrival has started (triggers on the player's entry, a new game's intro). The earliest point a
    // save leaves that alone: a save before it (even at the arrival's last step) kept a new game's intro from opening.
    // ZoneLoad.FirstVisit is ZoneLoaded's for the same arrival.
    public static readonly Hook<Action<ZoneLoad>> ZoneSettled = new Hook<Action<ZoneLoad>>("GameEvents.ZoneSettled");
}

static class Saves
{
    const string QuestVariable = "works_quest_";

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(Saves).GetMethod(n, any));
        // Zone storage: bl1.yp(c2w where, c1a zone, bool leaving).
        harmony.Patch(typeof(bl1).GetMethod("yp", any), prefix: m("ZoneStoring"), finalizer: m("ZoneStored"));
        // global.dat: d6f.b(string folder, bool transitional).
        harmony.Patch(Game("d6f").GetMethod("b", any, null, new[] { typeof(string), typeof(bool) }, null), prefix: m("GlobalWriting"), finalizer: m("GlobalWritten"));
        // Lifecycle: arg (save), ari (load), arf (new game), arp (zone loaded).
        harmony.Patch(Game("d6f").GetMethod("arg", any), prefix: m("SaveStarting"), finalizer: m("SaveDone"));     // a finalizer: also when the save throws
        harmony.Patch(Game("d6f").GetMethod("ari", any), prefix: m("Loading"), finalizer: m("LoadFinished"));
        harmony.Patch(Game("d6f").GetMethod("arf", any), postfix: m("NewGameCreated"));
        harmony.Patch(Game("d6f").GetMethod("arp", any), postfix: m("ZoneLoadedHook"));
        harmony.Patch(Game("d6f").GetMethod("a", any, null, new[] { typeof(bfc) }, null), postfix: m("FirstVisitHook"));
        // Quests: ek2.atb / atc / atd (start, complete, fail).
        foreach (var n in new[] { "atb", "atc", "atd" }) harmony.Patch(typeof(ek2).GetMethod(n, any), prefix: m("QuestBefore"), postfix: m("QuestHook"));
        // Dialog window: zq.n1(e89) opens, zq.n2 closes.
        harmony.Patch(typeof(zq).GetMethod("n1", any), postfix: m("DialogOpened"));
        harmony.Patch(typeof(zq).GetMethod("n2", any), postfix: m("DialogClosed"));
        // Items: dcw.g(coh), the one notifier for items added to a container.
        harmony.Patch(typeof(dcw).GetMethod("g", any, null, new[] { typeof(coh) }, null), postfix: m("ItemAddedHook"));
        // XP: e3q.c(int), where a player sheet takes XP (returns what it took): the player's (awq.a: kills, quests, the
        // console) and any other player sheet's (amc.a(int, string)) both end there.
        harmony.Patch(typeof(e3q).GetMethod("c", any, null, new[] { typeof(int) }, null), postfix: m("XpHook"));
        // Trade: dka.amw(player, merchant) opens barter.
        harmony.Patch(typeof(dka).GetMethods(any).First(x => x.Name == "amw" && x.GetParameters().Length == 2), postfix: m("TradeHook"));
        // Death: amc.a(cwt attack, bool shattered).
        harmony.Patch(typeof(amc).GetMethod("a", any, null, new[] { typeof(cwt), typeof(bool) }, null), prefix: m("Dying"), postfix: m("Died"));
        // New game's character creation closing: h1.a(object iw, el5 result): cku.a Accept -> StartGameInLocale, cku.b ->
        // ReturnToMainMenu.
        harmony.Patch(typeof(h1).GetMethod("a", any, null, new[] { typeof(object), typeof(el5) }, null), prefix: m("CreationClosing"));
        // The Rules screen closing: hj.a(object, el5) (Session.ChooseNewGameRules keeps the rules, back to the main menu).
        harmony.Patch(typeof(hj).GetMethod("a", any, null, new[] { typeof(object), typeof(el5) }, null), prefix: m("RulesClosingHook"));
        // Arrival: the zone workflows' last step (ehb: new game, transition, both loads), then the next game update
        // (d6f.d1): ZoneSettled.
        harmony.Patch(typeof(ehb).GetMethod("b4", any), postfix: m("Arrived"));
        harmony.Patch(Game("d6f").GetMethod("d1", any), postfix: m("GameUpdated"));
        // Tests: UNDERRAILWORKS_TEST_SAVEAT=<step class> saves ("probe") right after that step of the game's zone
        // workflows (ezo, dzv, cg, by, ehb), once per zone: to find where a save leaves a zone's start alone.
        var probe = Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_SAVEAT");
        if (!string.IsNullOrEmpty(probe))
        {
            var step = typeof(ehb).Assembly.GetType(probe);
            var run = step == null ? null : step.GetMethod("b4", any) ?? step.GetMethod("aen", any);
            if (run != null) { harmony.Patch(run, postfix: m("ProbeSave")); Log.Write("saves: test: a save after each " + probe); }
        }
        // Character creation opening: h1.a() (Session.StartNewGameAs skips it).
        // After it: the screen is up (Back for Session.OpenCharacterCreation).
        harmony.Patch(typeof(h1).GetMethod("a", any, null, Type.EmptyTypes, null), prefix: m("CreationOpeningHook"), postfix: m("CreationBuilt"));
        // Its Cancel (iw.c(object, b25)): no question for Session.OpenCharacterCreation.
        harmony.Patch(typeof(iw).GetMethod("c", any, null, new[] { typeof(object), typeof(b25) }, null), prefix: m("CreationCancel"));
        // Combat: crp.ahn (start) / crp.ahr (end); crp.ahg() = in combat.
        harmony.Patch(typeof(crp).GetMethod("ahn", any), prefix: m("CombatBefore"), postfix: m("CombatStartedHook"));
        harmony.Patch(typeof(crp).GetMethod("ahr", any), prefix: m("CombatEnding"), postfix: m("CombatEnded"));
    }

    // Game types that are internal to the game (not nameable from C#): by name.
    static Type Game(string name) { var t = typeof(cnk).Assembly.GetType(name); if (t == null) throw new MissingMemberException(name); return t; }

    static void Run(string what, Action call) { try { call(); } catch (Exception ex) { Log.Warn("saves: " + what + " failed: " + ex); } }

    // --- Zones -------------------------------------------------------------------------------------------------

    static void ZoneStoring(c1a __1, out List<KeyValuePair<c5x, aud>> __state)
    { try {
        Run("taking mod statuses out", ModStatusStore.Strip);
        Run("mod slot items into bags", ModSlots.Strip);
        List<KeyValuePair<c5x, aud>> removed = null;
        Run("removing placed characters", () => removed = World.RemovePlaced(__1));
        __state = removed;
        if (removed != null && removed.Count > 0) Log.Write("saves: kept " + removed.Count + " placed character(s) out of the stored zone");
    } catch (Exception ex_) { PatchGuard.Failed("Saves.ZoneStoring", ex_); __state = default(List<KeyValuePair<c5x, aud>>); }
    }

    static Exception ZoneStored(bool __2, List<KeyValuePair<c5x, aud>> __state, Exception __exception)
    {
        Run("putting mod statuses back", ModStatusStore.PutBack);
        Run("mod slot items back", ModSlots.PutBack);
        if (__state != null && __state.Count > 0)
        {
            if (!__2) Run("putting placed characters back", () => World.PutBack(__state));     // a save: the zone stays loaded
            else Run("forgetting placed characters", () => World.Forget(null));                 // leaving: they come back on the next load
        }
        return __exception;
    }

    // While a save loads, ari loads the zone (arp) before Works restores mod quests: nothing zone-related before its end.
    static bool loading, statusPending;
    internal static bool IsLoading { get { return loading; } }

    // The player is placed after the zone loads (ars, after arp; for a save, at its end): the zone's placements and
    // event wait for the first update with the zone and the player there.
    static bool zonePending;

    // First visit: arp calls d6f.a(bfc), which copies the map's own layer into the save's storage and returns true
    // only when the zone has never been stored (the game's own test).
    static bool firstVisit;
    static void FirstVisitHook(bool __result) { try { if (__result) firstVisit = true; } catch (Exception ex_) { PatchGuard.Failed("Saves.FirstVisitHook", ex_); }
    }

    static void ZoneLoadedHook() { zonePending = true; }

    internal static void Tick()
    {
        if (!zonePending || loading) return;
        if (Areas.CurrentZone() == null || World.Player == null || World.Player.Area == null) return;
        zonePending = false;
        ZoneReady();
        if (statusPending) { statusPending = false; Run("restoring mod statuses", ModStatusStore.Restore); Run("restoring mod slots", ModSlots.Restore); }
    }

    // The last ZoneLoaded's arguments (ZoneSettled tells the same arrival's FirstVisit).
    static ZoneLoad lastArrival;
    static void ZoneReady()
    {
        var zone = Areas.CurrentZone();
        string id = World.ZoneId;
        bool first = firstVisit; firstVisit = false;
        Log.Write("saves: zone loaded: " + id + (first ? " (first visit)" : ""));
        World.ZoneLoadedAt = DateTime.UtcNow;
        Run("placing characters", () => World.SpawnPlacements(zone, id, true));
        Run("imported character", CharacterFiles.ZoneReady);
        Run("followers", World.UnpackFollowers);
        // The game rebuilt the player's stats while loading, before the player was known: once more now, so mods'
        // Stats.Modify rules (which test IsPlayer, mod skills...) are in.
        if (Stats.Modify.Any) Run("player stats", () => { if (World.Player != null) Stats.Refresh(World.Player); });
        lastArrival = new ZoneLoad { Zone = id, FirstVisit = first };
        if (GameEvents.ZoneLoaded.Any) { var e = lastArrival; GameEvents.ZoneLoaded.Run(h => h(e)); }
    }

    // --- global.dat: mod quests out while it's written -----------------------------------------------------------

    sealed class Taken { public List<eza> List; public eza Entry; public int Index; }

    static void GlobalWriting(out List<Taken> __state)
    {
        Run("taking mod statuses out", ModStatusStore.Strip);
        Run("mod slot items into bags", ModSlots.Strip);
        var taken = new List<Taken>();
        // Last: the mods' data as it will be in the file, kept inside the save too (SaveFiles.Embed).
        __state = taken;
        Run("keeping mod quests out of the save", () =>
        {
            var log = Quests.Log;
            if (log == null) return;
            foreach (var list in new[] { log.c(), log.a(), log.b() })
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var e = list[i];
                    if (!Quests.IsModQuest(e.Name)) continue;
                    Variables.Global.Set(QuestVariable + e.Name.ToLowerInvariant(), StateName(e.State) + "," + (e.Read ? 1 : 0) + "," + i);
                    list.RemoveAt(i);
                    taken.Insert(0, new Taken { List = list, Entry = e, Index = i });
                }
        });
        Run("keeping a copy of the mods' data inside the save", () => SaveFiles.Embed(savingName));
    }

    static Exception GlobalWritten(List<Taken> __state, Exception __exception)
    {
        Run("putting mod statuses back", ModStatusStore.PutBack);
        Run("mod slot items back", ModSlots.PutBack);
        if (__state != null) Run("putting mod quests back", () => { foreach (var t in __state) t.List.Insert(Math.Min(t.Index, t.List.Count), t.Entry); });
        return __exception;
    }

    static string StateName(e3c s) { return s == e3c.b ? "completed" : s == e3c.c ? "failed" : "active"; }

    // After a load: rebuild the mod quests from their variables (only those whose mod is here; the rest stay saved).
    static void RestoreQuests()
    {
        var log = Quests.Log;
        var vars = bpo.GetService<cnk>().aqu().r();
        foreach (var id in Quests.ModQuestIds)
        {
            var value = vars.GetPropertyValue(QuestVariable + id.ToLowerInvariant()) as string;
            if (value == null || Quests.State(id) != QuestState.NotStarted) continue;
            var parts = value.Split(',');
            var def = ao5.a(id);
            if (def == null) continue;
            var e = new eza(def);
            e.State = parts[0] == "completed" ? e3c.b : parts[0] == "failed" ? e3c.c : e3c.a;
            e.Read = parts.Length > 1 && parts[1] == "1";
            int index; int.TryParse(parts.Length > 2 ? parts[2] : "0", out index);
            var list = e.State == e3c.b ? log.a() : e.State == e3c.c ? log.b() : log.c();
            list.Insert(Math.Max(0, Math.Min(index, list.Count)), e);
        }
    }

    // --- Lifecycle -----------------------------------------------------------------------------------------------

    static DateTime saveStarted;
    // Did the game's save get written? It catches its own errors (disk full, a failing check) and writes SaveError-*.txt,
    // so a finished arg isn't proof: info.dat must be there and new. The game writes it last, after global.dat (which it
    // creates before serialising, so a failed write leaves a cut global.dat but no info.dat: measured with SaveGuard's
    // refusal in loader.sh, and by the files' times in every save a run writes).
    static bool SaveWritten(string save)
    {
        try
        {
            var dir = SaveFiles.Folder(save);
            var info = dir == null ? null : System.IO.Path.Combine(dir, "info.dat");
            return info != null && System.IO.File.Exists(info) && System.IO.File.GetLastWriteTimeUtc(info) >= saveStarted;
        }
        catch { return true; }     // can't tell: as before
    }
    static void CreationBuilt()
    {
        try
        {
            var __instance = UiPopups.Screen() as iw;
            if (__instance == null || !Session.CreationOnly || Session.CreationBackText == null) return;
            var cancel = dh9.c("Cancel");
            var texts = new List<string>();
            foreach (var f in typeof(iw).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Where(f => typeof(euz).IsAssignableFrom(f.FieldType)))
            {
                var b = f.GetValue(__instance) as euz;
                if (b == null) continue;
                texts.Add(f.Name + ":" + f.FieldType.Name + "=" + b.Text);
                if (b.Text == cancel) { b.Text = Session.CreationBackText; Log.Write("world: character creation's Cancel says " + b.Text); return; }
            }
            Log.Write("world: character creation's Cancel not found (" + cancel + "): " + string.Join(", ", texts.ToArray()));
        }
        catch (Exception ex_) { PatchGuard.Failed("Saves.CreationBuilt", ex_); }
    }
    static readonly MethodInfo CreationClose = typeof(iw).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
    static bool CreationCancel(iw __instance)
    {
        try
        {
            if (!Session.CreationOnly || CreationClose == null) return true;
            CreationClose.Invoke(__instance, null);     // as the confirm box's Yes: closed with cku.b (back to the main menu)
            return false;
        }
        catch (Exception ex_) { PatchGuard.Failed("Saves.CreationCancel", ex_); return true; }
    }

    static bool arrived;
    static void Arrived() { arrived = true; }
    static void GameUpdated()
    {
        if (!arrived) return;
        arrived = false;
        try
        {
            var zone = World.ZoneId;
            if (World.Player == null || zone == null) return;
            if (Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_SAVEAT") == "settled") Log.Write("saves: test: saving when settled: " + SaveGames.SaveNow("probe"));
            if (GameEvents.ZoneSettled.Any)
            {
                var a = lastArrival;
                var e = new ZoneLoad { Zone = zone, FirstVisit = a != null && a.FirstVisit && string.Equals(a.Zone, zone, StringComparison.OrdinalIgnoreCase) };
                GameEvents.ZoneSettled.Run(h => h(e));
            }
        }
        catch (Exception ex_) { PatchGuard.Failed("Saves.GameUpdated", ex_); }
    }

    static string probedZone;
    static int probeFrames = -1;
    static void ProbeSave(object __instance)
    {
        try
        {
            if (World.Player == null || World.ZoneId == null || World.ZoneId == probedZone) return;
            probedZone = World.ZoneId;
            int frames; int.TryParse(Environment.GetEnvironmentVariable("UNDERRAILWORKS_TEST_SAVEFRAMES") ?? "0", out frames);
            if (frames > 0) { probeFrames = frames; Log.Write("saves: test: saving " + frames + " frames after " + __instance.GetType().Name); return; }
            Log.Write("saves: test: saving after " + __instance.GetType().Name + " in " + World.ZoneId + ": " + SaveGames.SaveNow("probe"));
        }
        catch (Exception ex_) { Log.Warn("saves: test: " + ex_.Message); }
    }
    internal static void ProbeTick()
    {
        if (probeFrames < 0 || --probeFrames > 0) return;
        probeFrames = -1;
        try { Log.Write("saves: test: saving now (frames counted): " + SaveGames.SaveNow("probe")); } catch (Exception ex) { Log.Warn("saves: test: " + ex.Message); }
    }

    static bool RulesClosingHook(el5 __1) { try { return Session.RulesClosing(__1); } catch (Exception ex_) { PatchGuard.Failed("Saves.RulesClosing", ex_); return true; } }

    static bool CreationOpeningHook() { try { return Session.CreationOpening(); } catch (Exception ex_) { PatchGuard.Failed("Saves.CreationOpening", ex_); return true; } }

    static bool CreationClosing(object __0, el5 __1)
    {
        try
        {
            var screen = __0 as iw;
            bool creationOnly = Session.CreationOnly;
            Session.CreationOnly = false;
            if (screen == null || __1 == null || __1.a() != cku.a) return true;
            if (!CharacterCreation.Accepting.Any) { if (creationOnly) NewGameEvents(); return true; }
            var sheet = screen.g() as au2;
            if (sheet == null) return true;
            var e = new NewCharacter { Sheet = sheet, Name = sheet.Name };
            CharacterCreation.Accepting.Run(h => h(e));
            if (!e.Cancelled) { if (creationOnly) NewGameEvents(); return true; }     // the game starts after all: its events now
            Log.Write("saves: " + e.Name + " made in character creation; back to the main menu (no game started)");
            bpo.GetServiceOrThrow<d4m>().avp(dla.a(TimelapseVertigo.Common.TimelapseWorkflows.ReturnToMainMenu));
            return false;
        }
        catch (Exception ex_) { PatchGuard.Failed("Saves.CreationClosing", ex_); return true; }
    }

    static string savingName;
    // The slot's old save while the game writes the new one. The game deletes the old folder before writing (unless it
    // keeps it as "<name> (previous)", its third argument), so a save that fails (disk full, an exception, a mod
    // refusing it) would leave the slot empty. Works moves the old folder aside instead (a rename: no copy, no extra
    // space), deletes it once the new save is written, and moves it back if it wasn't. A crash in between leaves it as
    // "<name> (backup)" in the Load list, as the game's own "(previous)" saves are.
    static string backupOf, backupFolder;
    const string BackupMarker = "UnderRailWorks.backup";
    static void KeepOld(string save, bool keepPrevious)
    {
        backupOf = backupFolder = null;
        if (keepPrevious) return;     // the game moves it to "(previous)" itself
        var dir = SaveFiles.Folder(save);
        if (dir == null || !System.IO.Directory.Exists(dir)) return;
        var aside = dir.TrimEnd('\\', '/') + " (backup)";
        try
        {
            // One left by a crash carries Works' marker and is older than the save being replaced: deleted. A folder of
            // that name without the marker is a save the player named so: kept, and the game replaces the slot as usual.
            if (System.IO.Directory.Exists(aside))
            {
                if (!System.IO.File.Exists(System.IO.Path.Combine(aside, BackupMarker))) { Log.Write("saves: \"" + System.IO.Path.GetFileName(aside) + "\" is a save of its own: " + save + " is replaced without keeping it aside"); return; }
                System.IO.Directory.Delete(aside, true);
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, BackupMarker), "UnderRailWorks keeps a save aside under this name while saving over it; this file marks it as such.\r\n");
            System.IO.Directory.Move(dir, aside);
            backupOf = dir; backupFolder = aside;
        }
        catch (Exception ex) { Log.Warn("saves: couldn't keep the old " + save + " aside while saving (" + ex.Message + "); the game replaces it as usual"); }
    }
    static void DropOrRestoreOld(string save, bool written)
    {
        if (backupFolder == null) return;
        string aside = backupFolder, dir = backupOf; backupOf = backupFolder = null;
        try
        {
            if (written) { System.IO.Directory.Delete(aside, true); return; }
            if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);     // what the failed save left
            System.IO.Directory.Move(aside, dir);
            try { System.IO.File.Delete(System.IO.Path.Combine(dir, BackupMarker)); } catch { }
            Log.Warn("saves: " + save + " wasn't written: the previous save in that slot was put back");
        }
        catch (Exception ex) { Log.Warn("saves: " + save + ": the old save kept aside is " + aside + " (" + ex.Message + ")"); }
    }
    static void SaveStarting(string __0, bool __2) { saveStarted = DateTime.UtcNow.AddSeconds(-2); savingName = __0; KeepOld(__0, __2); try { Run("recording mod statuses", ModStatusStore.Record); Run("recording mod slots", ModSlots.Record); Log.Write("saves: saving " + __0); if (GameEvents.Saving.Any) { var e = new SaveWrite { Name = __0 }; GameEvents.Saving.Run(h => h(e)); } } catch (Exception ex_) { PatchGuard.Failed("Saves.SaveStarting", ex_); }
    }
    static Exception SaveDone(string __0, Exception __exception) { try {
        bool written = __exception == null && SaveWritten(__0);
        DropOrRestoreOld(__0, written);
        if (written) Run("writing mod save data", () => SaveFiles.Save(__0));
        else Log.Warn("saves: " + __0 + " wasn't written by the game (see its SaveError file): no mod data written, no Saved event");
        Run("re-applying placements", World.ReapplyAll);
        if (written && GameEvents.Saved.Any) { var e = new SaveWrite { Name = __0 }; GameEvents.Saved.Run(h => h(e)); } } catch (Exception ex_) { PatchGuard.Failed("Saves.SaveDone", ex_); }
        return __exception;
    }
    static void NewGameCreated() { LoadedFrom = null; SaveFiles.NewGame(); World.ForgetAll(); Run("imported character data", CharacterFiles.NewGame); if (!Session.CreationOnly) NewGameEvents(); }
    static void NewGameEvents() { var e = new GameStart { IsNew = true }; if (GameEvents.NewGame.Any) GameEvents.NewGame.Run(h => h(e)); if (GameEvents.GameStarted.Any) GameEvents.GameStarted.Run(h => h(e)); }

    // The save being loaded (SaveGames.LoadedFrom once it has loaded).
    static string loadingSave;
    internal static string LoadedFrom;
    static void Loading(string __0) { try { loading = true; loadingSave = __0; CharacterFiles.Forget(); SaveFiles.Load(__0); World.ForgetAll(); Log.Write("saves: loading " + __0); } catch (Exception ex_) { PatchGuard.Failed("Saves.Loading", ex_); }
    }

    static Exception LoadFinished(Exception __exception)
    {
        loading = false;
        SaveLocation.Apply();
        if (__exception != null) return __exception;
        LoadedFrom = loadingSave;
        Run("mods' data from inside the save", () => SaveFiles.Recover(loadingSave));
        Run("restoring mod quests", RestoreQuests);
        Combat.Round = 1;     // the last game's count isn't this one's (a save made mid-fight starts counting again)
        statusPending = true;
        Run("level", () => { var p = World.Player; ProgressHooks.Known(p == null || !p.HasStats ? 0 : p.Level); });
        zonePending = true;
        WorksPatches.Check("when a save was loaded", null);
        var started = new GameStart { IsNew = false, Save = loadingSave };
        if (GameEvents.GameLoaded.Any) GameEvents.GameLoaded.Run(h => h(started));
        if (GameEvents.GameStarted.Any) GameEvents.GameStarted.Run(h => h(started));
        Markers.Raise();     // another game's markers
        return null;
    }

    static void QuestBefore(string __0, out QuestState __state) { __state = QuestState.NotStarted; try { if (Quests.Changed.Any) __state = Quests.State(__0); } catch { } }
    // Only when the quest's state changed (starting an active quest again, completing one that isn't active: nothing).
    static void QuestHook(string __0, QuestState __state) { try { if (Quests.Changed.Any) { var s = Quests.State(__0); if (s != __state) { var e = new QuestChange { Quest = __0, State = s, Before = __state }; Quests.Changed.Run(h => h(e)); } } } catch (Exception ex_) { PatchGuard.Failed("Saves.QuestHook", ex_); }
    }

    static string openDialog; static Character openWith;
    static void DialogOpened(bool __result, e89 __0)
    { try {
        if (!__result) return;
        openDialog = __0.d() == null ? null : __0.d().e();
        openWith = null;
        if (Dialogs.Started.Any || Dialogs.Ended.Any) openWith = __0.e() == null ? null : Character.Of(__0.e());
        if (Dialogs.Started.Any) { var e = new DialogInfo { Name = openDialog, With = openWith }; Dialogs.Started.Run(h => h(e)); }
    } catch (Exception ex_) { PatchGuard.Failed("Saves.DialogOpened", ex_); }
    }
    static void DialogClosed()
    {
        var e = new DialogInfo { Name = openDialog, With = openWith }; openDialog = null; openWith = null;
        if (Dialogs.Ended.Any) Dialogs.Ended.Run(h => h(e));
    }

    static void TradeHook(bool __result, b0b __1)
    { try {
        if (__result && Trade.Opened.Any) { var e = new TradeOpened { Merchant = Character.Of(__1) }; Trade.Opened.Run(h => h(e)); }
    } catch (Exception ex_) { PatchGuard.Failed("Saves.TradeHook", ex_); }
    }

    [ThreadStatic] internal static bool QuietItems;     // Works moving items into a bag for a save (mod slots): not "added"
    static void ItemAddedHook(dcw __instance, coh __0)
    { try {
        if (!Inventory.ItemAdded.Any || __0 == null || QuietItems) return;
        var item = new Item(__0);
        var player = World.Player;
        if (player != null && player.HasStats && __instance == PlayerBag()) { var e = new ItemAdd { Item = item, Character = player }; Inventory.ItemAdded.Run(h => h(e)); return; }
        // A party member's bag: the same event, with that member as the player meanwhile.
        var owner = Party.Members.FirstOrDefault(c => !c.IsPlayer && c.HasStats && c.GameData.Bag == __instance);
        if (owner != null) { var e = new ItemAdd { Item = item, Character = owner }; Party.As(owner, () => Inventory.ItemAdded.Run(h => h(e))); }
    } catch (Exception ex_) { PatchGuard.Failed("Saves.ItemAddedHook", ex_); }
    }
    static dcw PlayerBag() { var game = bpo.GetService<cnk>(); var p = game == null || game.aqu() == null ? null : game.aqu().v(); return p == null ? null : p.Bag; }

    static void XpHook(e3q __instance, int __result)
    { try {
        int __0 = __result;
        if (__0 <= 0) return;
        var sheet = __instance as au2;
        var body = sheet == null ? null : sheet.b() as c5x;
        if (body == null || !Progression.XpGained.Any) return;
        var c = Character.Of(body);
        var e = new XpGained { Character = c, Amount = __0, Reason = ProgressionHooks.XpReason };
        Party.As(c, () => Progression.XpGained.Run(h => h(e)));     // the player's own, or a party member's as them
    } catch (Exception ex_) { PatchGuard.Failed("Saves.XpHook", ex_); }
    }

    // amc.a(cwt, bool): the character's death itself. Through efk.a (a blow, most scripts) Dead is already set and
    // Combat.Dying was asked there; a script calling it directly (about 28 of the game's, e.g. dialog jobs that kill)
    // arrives with Dead not set: Combat.Dying is asked here (DeathHooks.Direct). False: refused, nothing happens.
    static bool Dying(amc __instance, cwt __0, bool __runOriginal)
    {
        if (!__runOriginal) return false;     // refused already (Party.Safeguards' prefix runs first): nobody is asked
        if (!Combat.Dying.Any && !GameEvents.GameEnding.Any) return true;
        try { return DeathHooks.Direct(__instance, __0); }
        catch (Exception ex) { Log.Warn("dying: " + ex.Message); return true; }
    }
    static void Died(amc __instance, cwt __0, bool __runOriginal)
    { try {
        if (!__runOriginal || !Combat.Died.Any) return;     // refused by a Combat.Dying handler: nobody died
        var e = new Death { Character = Character.Of(__instance.a8()), Killer = DeathHooks.KillerOf(__0) };
        Combat.Died.Run(h => h(e));
    } catch (Exception ex_) { PatchGuard.Failed("Saves.Died", ex_); }
    }

    static void CombatBefore(crp __instance, out bool __state) { try { __state = __instance.ahg(); } catch (Exception ex_) { PatchGuard.Failed("Saves.CombatBefore", ex_); __state = default(bool); }
    }
    static void CombatStartedHook(crp __instance, amc __0, bool __state) { try { if (!__state && __instance.ahg() && Combat.Started.Any) { var e = new CombatStart { Initiator = __0 == null || __0.a8() == null ? null : Character.Of(__0.a8()) }; Combat.Started.Run(h => h(e)); } } catch (Exception ex_) { PatchGuard.Failed("Saves.CombatStartedHook", ex_); }
    }
    // crp.ahr ends the fight: whether one was going (prefix), then Combat.Ended once it has ended (postfix).
    static void CombatEnding(crp __instance, out bool __state) { try { __state = __instance.ahg(); } catch (Exception ex_) { PatchGuard.Failed("Saves.CombatEnding", ex_); __state = false; }
    }
    static void CombatEnded(bool __state) { try { if (__state && Combat.Ended.Any) { var e = new CombatEnd { Round = Combat.Round }; Combat.Ended.Run(h => h(e)); } } catch (Exception ex_) { PatchGuard.Failed("Saves.CombatEnded", ex_); }
    }
}

// The last line of defence: the binder (e6e.av5 -> FnaMode.SavedName) sees every type the game writes. A type from
// Works or a mod there would make the save unloadable in the stock game, so the write fails instead (the game's own
// save code catches it and writes SaveError-*.txt).
static class SaveGuard
{
    static readonly Assembly Works = typeof(SaveGuard).Assembly;
    static readonly string ModsFolder = ModLoader.ModsFolder;     // --mods-path too

    // A mod's assembly is known by what Works loaded (ModCode.ModOf), not by its file: mods switched on from the Mods
    // screen, reloaded or loaded with HotReload come from memory and have no Location. A file under the Mods folder
    // counts too (a library a mod loaded itself).
    internal static void Check(Type type)
    {
        if (type == null) return;
        var a = type.Assembly;
        bool bad = a == Works || a.GetName().Name == "0Harmony" || ModCode.ModOf(a) != null;
        if (!bad && !a.IsDynamic)
        {
            string at = "";
            try { at = a.Location; } catch { }
            bad = at.Length > 0 && Path.GetFullPath(at).StartsWith(ModsFolder.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        if (!bad && type.IsGenericType) foreach (var t in type.GetGenericArguments()) Check(t);
        if (bad)
        {
            Log.Write("saves: refused to write " + type.FullName + " (" + a.GetName().Name + "): the stock game couldn't load this save");
            throw new InvalidOperationException("UnderRailWorks: a mod's object (" + type.FullName + ") would be written into the save");
        }
    }
}
}
