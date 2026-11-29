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

public static partial class GameEvents
{
    // A new game was created (before character creation).
    public static readonly Hook<Action> NewGame = new Hook<Action>("NewGame");
    // A save was loaded (the game state, the current zone and the player are there).
    public static readonly Hook<Action> GameLoaded = new Hook<Action>("GameLoaded");
    // Another game is now the current one: after NewGame and after GameLoaded. Reset a mod's per-game state here (one
    // handler instead of the same reset on both; SaveData already belongs to the new game).
    public static readonly Hook<Action> GameStarted = new Hook<Action>("GameStarted");
    // A zone was loaded (entering it, or loading a save), with the player in it: its id (World.ZoneId) and whether
    // this is the player's first visit.
    public static readonly Hook<Action<string, bool>> ZoneLoaded = new Hook<Action<string, bool>>("ZoneLoaded");
    // A conversation opened (its name, and the character talked to) / closed (its name).
    public static readonly Hook<Action<string, Character>> DialogStarted = new Hook<Action<string, Character>>("DialogStarted");
    public static readonly Hook<Action<string>> DialogEnded = new Hook<Action<string>>("DialogEnded");
    // An item went into the player's bag (any way: loot, trade, reward).
    public static readonly Hook<Action<Item>> ItemAdded = new Hook<Action<Item>>("ItemAdded");
    // The player gained XP (before the game's own multipliers for the classic system are known: the amount given).
    public static readonly Hook<Action<int>> ExperienceGained = new Hook<Action<int>>("ExperienceGained");
    // Any character with a player sheet gained XP (the player, and characters like co-op partners): who, how much.
    public static readonly Hook<Action<Character, int>> CharacterExperienceGained = new Hook<Action<Character, int>>("CharacterExperienceGained");
    // Before and after the game writes a save; the argument is the save's folder name ("quicksave", "autosave"...).
    public static readonly Hook<Action<string>> Saving = new Hook<Action<string>>("Saving");
    // A zone the player arrived in (a new game, a transition, a loaded save) has had its first game update: what the
    // zone starts on arrival has started (triggers on the player's entry, a new game's intro). The earliest point a
    // save leaves that alone: a save before it (even at the arrival's last step) kept a new game's intro from opening.
    [Preview("multiplayer: built for Co-op so far")] public static readonly Hook<Action<string>> ZoneSettled = new Hook<Action<string>>("ZoneSettled");
    public static readonly Hook<Action<string>> Saved = new Hook<Action<string>>("Saved");
    // A quest changed state (started, completed, failed): its id and new state.
    public static readonly Hook<Action<string, QuestState>> QuestChanged = new Hook<Action<string, QuestState>>("QuestChanged");
    // The barter screen opened with a merchant.
    public static readonly Hook<Action<Character>> TradeOpened = new Hook<Action<Character>>("TradeOpened");
    // A character died.
    // The player character is about to be exported (path: the .char being written): write what should travel with it
    // into CharacterData. And a new game started with an imported character: its CharacterData is there now.
    public static readonly Hook<Action<string>> CharacterExporting = new Hook<Action<string>>("CharacterExporting");
    public static readonly Hook<Action> CharacterImported = new Hook<Action>("CharacterImported");
    // A travelling follower arrived in the new zone with the player: (the new character, the one left behind).
    public static readonly Hook<Action<Character, Character>> FollowerArrived = new Hook<Action<Character, Character>>("FollowerArrived");
    public static readonly Hook<Action<Character>> CharacterDied = new Hook<Action<Character>>("CharacterDied");
    // Just before the game handles a death: the character still has its status effects (the game clears them while
    // it dies: measured, none left at CharacterDied) and gear. Killer: who dealt the blow, when known.
    public static readonly Hook<Action<Character, Character>> CharacterDying = new Hook<Action<Character, Character>>("CharacterDying");
    // Combat started / ended.
    public static readonly Hook<Action> CombatStarted = new Hook<Action>("CombatStarted");
    public static readonly Hook<Action> CombatEnded = new Hook<Action>("CombatEnded");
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
        harmony.Patch(Game("d6f").GetMethod("arg", any), prefix: m("SaveStarting"), postfix: m("SaveDone"));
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
        // The Rules screen closing: hj.a(object, el5) (World.ChooseNewGameRules keeps the rules, back to the main menu).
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
        // Character creation opening: h1.a() (World.StartNewGameAs skips it).
        // After it: the screen is up (Back for World.OpenCharacterCreation).
        harmony.Patch(typeof(h1).GetMethod("a", any, null, Type.EmptyTypes, null), prefix: m("CreationOpeningHook"), postfix: m("CreationBuilt"));
        // Its Cancel (iw.c(object, b25)): no question for World.OpenCharacterCreation.
        harmony.Patch(typeof(iw).GetMethod("c", any, null, new[] { typeof(object), typeof(b25) }, null), prefix: m("CreationCancel"));
        // Combat: crp.ahn (start) / crp.ahr (end); crp.ahg() = in combat.
        harmony.Patch(typeof(crp).GetMethod("ahn", any), prefix: m("CombatBefore"), postfix: m("CombatStartedHook"));
        harmony.Patch(typeof(crp).GetMethod("ahr", any), prefix: m("CombatEnding"));
    }

    // Game types that are internal to the game (not nameable from C#): by name.
    static Type Game(string name) { var t = typeof(cnk).Assembly.GetType(name); if (t == null) throw new MissingMemberException(name); return t; }

    static void Run(string what, Action call) { try { call(); } catch (Exception ex) { Log.Write("saves: " + what + " failed: " + ex); } }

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

    static void ZoneReady()
    {
        var zone = Areas.CurrentZone();
        string id = World.ZoneId;
        bool first = firstVisit; firstVisit = false;
        Log.Write("saves: zone loaded: " + id + (first ? " (first visit)" : ""));
        World.ZoneLoadedAt = DateTime.UtcNow;
        Run("placing characters", () => World.SpawnPlacements(zone, id));
        Run("imported character", CharacterFiles.ZoneReady);
        Run("followers", World.UnpackFollowers);
        // The game rebuilt the player's stats while loading, before the player was known: once more now, so mods'
        // Stats.Modify rules (which test IsPlayer, mod skills...) are in.
        if (Stats.Modify.Any) Run("player stats", () => { if (World.Player != null) Stats.Refresh(World.Player); });
        if (GameEvents.ZoneLoaded.Any) GameEvents.ZoneLoaded.Run(h => h(id, first));
    }

    // --- global.dat: mod quests out while it's written -----------------------------------------------------------

    sealed class Taken { public List<eza> List; public eza Entry; public int Index; }

    static void GlobalWriting(out List<Taken> __state)
    {
        Run("taking mod statuses out", ModStatusStore.Strip);
        Run("mod slot items into bags", ModSlots.Strip);
        var taken = new List<Taken>();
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
    // so a finished arg isn't proof: global.dat must be there and new.
    static bool SaveWritten(string save)
    {
        try
        {
            var dir = SaveFiles.Folder(save);
            var global = dir == null ? null : System.IO.Path.Combine(dir, "global.dat");
            return global != null && System.IO.File.Exists(global) && System.IO.File.GetLastWriteTimeUtc(global) >= saveStarted;
        }
        catch { return true; }     // can't tell: as before
    }
    static void CreationBuilt()
    {
        try
        {
            var __instance = UiPopups.Screen() as iw;
            if (__instance == null || !World.CreationOnly || World.CreationBackText == null) return;
            var cancel = dh9.c("Cancel");
            var texts = new List<string>();
            foreach (var f in typeof(iw).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Where(f => typeof(euz).IsAssignableFrom(f.FieldType)))
            {
                var b = f.GetValue(__instance) as euz;
                if (b == null) continue;
                texts.Add(f.Name + ":" + f.FieldType.Name + "=" + b.Text);
                if (b.Text == cancel) { b.Text = World.CreationBackText; Log.Write("world: character creation's Cancel says " + b.Text); return; }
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
            if (!World.CreationOnly || CreationClose == null) return true;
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
            if (GameEvents.ZoneSettled.Any) GameEvents.ZoneSettled.Run(h => h(zone));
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
        catch (Exception ex_) { Log.Write("saves: test: " + ex_.Message); }
    }
    internal static void ProbeTick()
    {
        if (probeFrames < 0 || --probeFrames > 0) return;
        probeFrames = -1;
        try { Log.Write("saves: test: saving now (frames counted): " + SaveGames.SaveNow("probe")); } catch (Exception ex) { Log.Write("saves: test: " + ex.Message); }
    }

    static bool RulesClosingHook(el5 __1) { try { return World.RulesClosing(__1); } catch (Exception ex_) { PatchGuard.Failed("Saves.RulesClosing", ex_); return true; } }

    static bool CreationOpeningHook() { try { return World.CreationOpening(); } catch (Exception ex_) { PatchGuard.Failed("Saves.CreationOpening", ex_); return true; } }

    static bool CreationClosing(object __0, el5 __1)
    {
        try
        {
            var screen = __0 as iw;
            bool creationOnly = World.CreationOnly;
            World.CreationOnly = false;
            if (screen == null || __1 == null || __1.a() != cku.a) return true;
            if (!GameEvents.CharacterCreated.Any) { if (creationOnly) NewGameEvents(); return true; }
            var sheet = screen.g() as au2;
            if (sheet == null) return true;
            var e = new NewCharacter { Sheet = sheet, Name = sheet.Name };
            GameEvents.CharacterCreated.Run(h => h(e));
            if (!e.BackToMainMenu) { if (creationOnly) NewGameEvents(); return true; }     // the game starts after all: its events now
            Log.Write("saves: " + e.Name + " made in character creation; back to the main menu (no game started)");
            bpo.GetServiceOrThrow<d4m>().avp(dla.a(TimelapseVertigo.Common.TimelapseWorkflows.ReturnToMainMenu));
            return false;
        }
        catch (Exception ex_) { PatchGuard.Failed("Saves.CreationClosing", ex_); return true; }
    }

    static void SaveStarting(string __0) { saveStarted = DateTime.UtcNow.AddSeconds(-2); try { Run("recording mod statuses", ModStatusStore.Record); Run("recording mod slots", ModSlots.Record); Log.Write("saves: saving " + __0); if (GameEvents.Saving.Any) GameEvents.Saving.Run(h => h(__0)); } catch (Exception ex_) { PatchGuard.Failed("Saves.SaveStarting", ex_); }
    }
    static void SaveDone(string __0) { try {
        bool written = SaveWritten(__0);
        if (written) Run("writing mod save data", () => SaveFiles.Save(__0));
        else Log.Always("saves: " + __0 + " wasn't written by the game (see its SaveError file): no mod data written, no Saved event");
        Run("re-applying placements", World.ReapplyAll);
        if (written && GameEvents.Saved.Any) GameEvents.Saved.Run(h => h(__0)); } catch (Exception ex_) { PatchGuard.Failed("Saves.SaveDone", ex_); }
    }
    static void NewGameCreated() { SaveFiles.NewGame(); World.ForgetAll(); Run("imported character data", CharacterFiles.NewGame); if (!World.CreationOnly) NewGameEvents(); }
    static void NewGameEvents() { if (GameEvents.NewGame.Any) GameEvents.NewGame.Run(h => h()); if (GameEvents.GameStarted.Any) GameEvents.GameStarted.Run(h => h()); }

    static void Loading(string __0) { try { loading = true; CharacterFiles.Forget(); SaveFiles.Load(__0); World.ForgetAll(); Log.Write("saves: loading " + __0); } catch (Exception ex_) { PatchGuard.Failed("Saves.Loading", ex_); }
    }

    static Exception LoadFinished(Exception __exception)
    {
        loading = false;
        SaveLocation.Apply();
        if (__exception != null) return __exception;
        Run("restoring mod quests", RestoreQuests);
        Combat.Round = 1;     // the last game's count isn't this one's (a save made mid-fight starts counting again)
        statusPending = true;
        Run("level", () => { var p = World.Player; ProgressHooks.Known(p == null || !p.IsCharacter ? 0 : p.Level); });
        zonePending = true;
        if (GameEvents.GameLoaded.Any) GameEvents.GameLoaded.Run(h => h());
        if (GameEvents.GameStarted.Any) GameEvents.GameStarted.Run(h => h());
        Markers.Raise();     // another game's markers
        return null;
    }

    static void QuestBefore(string __0, out QuestState __state) { __state = QuestState.NotStarted; try { if (GameEvents.QuestChanged.Any) __state = Quests.State(__0); } catch { } }
    // Only when the quest's state changed (starting an active quest again, completing one that isn't active: nothing).
    static void QuestHook(string __0, QuestState __state) { try { if (GameEvents.QuestChanged.Any) { var s = Quests.State(__0); if (s != __state) GameEvents.QuestChanged.Run(h => h(__0, s)); } } catch (Exception ex_) { PatchGuard.Failed("Saves.QuestHook", ex_); }
    }

    static string openDialog;
    static void DialogOpened(bool __result, e89 __0)
    { try {
        if (!__result) return;
        openDialog = __0.d() == null ? null : __0.d().e();
        if (GameEvents.DialogStarted.Any) { var npc = Character.Of(__0.e()); var name = openDialog; GameEvents.DialogStarted.Run(h => h(name, npc)); }
    } catch (Exception ex_) { PatchGuard.Failed("Saves.DialogOpened", ex_); }
    }
    static void DialogClosed()
    {
        var name = openDialog; openDialog = null;
        if (GameEvents.DialogEnded.Any) GameEvents.DialogEnded.Run(h => h(name));
    }

    static void TradeHook(bool __result, b0b __1)
    { try {
        if (__result && GameEvents.TradeOpened.Any) { var merchant = Character.Of(__1); GameEvents.TradeOpened.Run(h => h(merchant)); }
    } catch (Exception ex_) { PatchGuard.Failed("Saves.TradeHook", ex_); }
    }

    [ThreadStatic] internal static bool QuietItems;     // Works moving items into a bag for a save (mod slots): not "added"
    static void ItemAddedHook(dcw __instance, coh __0)
    { try {
        if (!GameEvents.ItemAdded.Any || __0 == null || QuietItems) return;
        var item = new Item(__0);
        var player = World.Player;
        if (player != null && player.IsCharacter && __instance == PlayerBag()) { GameEvents.ItemAdded.Run(h => h(item)); return; }
        // A party member's bag: the same event, with that member as the player meanwhile.
        var owner = Party.Members.FirstOrDefault(c => !c.IsPlayer && c.IsCharacter && c.GameData.Bag == __instance);
        if (owner != null) Party.As(owner, () => GameEvents.ItemAdded.Run(h => h(item)));
    } catch (Exception ex_) { PatchGuard.Failed("Saves.ItemAddedHook", ex_); }
    }
    static dcw PlayerBag() { var game = bpo.GetService<cnk>(); var p = game == null || game.aqu() == null ? null : game.aqu().v(); return p == null ? null : p.Bag; }

    static void XpHook(e3q __instance, int __result)
    { try {
        int __0 = __result;
        if (__0 <= 0) return;
        var sheet = __instance as au2;
        var body = sheet == null ? null : sheet.b() as c5x;
        if (body != null && body.IsPlayer) { if (GameEvents.ExperienceGained.Any) GameEvents.ExperienceGained.Run(h => h(__0)); }
        else if (body != null && GameEvents.ExperienceGained.Any && Party.Contains(Character.Of(body))) Party.As(Character.Of(body), () => GameEvents.ExperienceGained.Run(h => h(__0)));
        if (GameEvents.CharacterExperienceGained.Any && body != null) { var c = Character.Of(body); GameEvents.CharacterExperienceGained.Run(h => h(c, __0)); }
    } catch (Exception ex_) { PatchGuard.Failed("Saves.XpHook", ex_); }
    }

    static void Dying(amc __instance, cwt __0)
    {
        if (!GameEvents.CharacterDying.Any || __instance.aa() == null) return;     // (Dead is already set by the blow)
        try
        {
            var c = Character.Of(__instance.a8());
            // The blow's attacker is recorded by value (ap9: name, faction, Uid): found again by Uid among the zone's characters.
            Character killer = null;
            if (__0 != null && __0.i != null && __0.i.d != Guid.Empty)
            {
                var uid = __0.i.d;
                killer = World.Characters.FirstOrDefault(x => x.GameData != null && x.GameData.Uid == uid);
            }
            GameEvents.CharacterDying.Run(h => h(c, killer));
        }
        catch (Exception ex) { Log.Write("dying: " + ex.Message); }
    }
    static void Died(amc __instance) { try { if (GameEvents.CharacterDied.Any) { var c = Character.Of(__instance.a8()); GameEvents.CharacterDied.Run(h => h(c)); } } catch (Exception ex_) { PatchGuard.Failed("Saves.Died", ex_); }
    }

    static void CombatBefore(crp __instance, out bool __state) { try { __state = __instance.ahg(); } catch (Exception ex_) { PatchGuard.Failed("Saves.CombatBefore", ex_); __state = default(bool); }
    }
    static void CombatStartedHook(crp __instance, bool __state) { try { if (!__state && __instance.ahg() && GameEvents.CombatStarted.Any) GameEvents.CombatStarted.Run(h => h()); } catch (Exception ex_) { PatchGuard.Failed("Saves.CombatStartedHook", ex_); }
    }
    static void CombatEnding(crp __instance) { try { if (__instance.ahg() && GameEvents.CombatEnded.Any) GameEvents.CombatEnded.Run(h => h()); } catch (Exception ex_) { PatchGuard.Failed("Saves.CombatEnding", ex_); }
    }
}

// The last line of defence: the binder (e6e.av5 -> FnaMode.SavedName) sees every type the game writes. A type from
// Works or a mod there would make the save unloadable in the stock game, so the write fails instead (the game's own
// save code catches it and writes SaveError-*.txt).
static class SaveGuard
{
    static readonly Assembly Works = typeof(SaveGuard).Assembly;
    static readonly string ModsFolder = ModLoader.ModsFolder;     // --mods-path too

    internal static void Check(Type type)
    {
        if (type == null) return;
        var a = type.Assembly;
        bool bad = a == Works || a.GetName().Name == "0Harmony";
        if (!bad && !a.IsDynamic)
        {
            string at = "";
            try { at = a.Location; } catch { }
            bad = at.Length > 0 && Path.GetFullPath(at).StartsWith(ModsFolder, StringComparison.OrdinalIgnoreCase);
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
