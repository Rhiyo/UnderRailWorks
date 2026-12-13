// UnderRailWorks: game variables, quests, text and notifications for mods, in Works' own types. What the game does,
// measured from its code (UnderRailWorks.md, "Quests and variables"):
// - Variables: named values in PropertyCollections: the game's global one (cnk.aqu().r(), saved in global.dat), each
//   zone's, each character's. Game scripts and dialogs keep all story state there (quests_*, frag_*, dun_*...).
// - Quests: defined in code at startup (b4m.a: ao5.a(group, name, xp, oddityXp, text)), no stages (a multi-step quest
//   is several quests), run by the quest controller (cnk.aqz(): start atb, complete atc (grants the XP), fail atd),
//   their state saved as name + state in global.dat. The journal's text comes from the knowledge table "quests/<name>".
// - Text: qv.b("category/key") (the language's .txt, then data/Knowledge/<category>.k). Works answers first for text
//   mods add (in memory only: never written anywhere).
//   Variables.Global.Set("mymod.metStranger", true);  Variables.Global.Get("mymod.metStranger", false)
//   var quest = Quests.Add(this, "findTheCrate", "South Gate Station", "Find the stranger's crate.", xp: 100);   // "mymod.findTheCrate"
//   Quests.Start(quest);  Quests.State(...)  Quests.Complete(...)
//   Text.Set("ui", "mymod_title", "...");  Notify.Log("text");  Notify.OverPlayer("text", Color.Gold)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Ouroboros.Common.Data;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// A set of named game variables. Values are bool, int, float or string only: the stock game must be able to read
// every save, and these are saved with their owner. Name a mod's own variables "<mod id>.<name>" with the mod id
// lower-cased ("mymod.metStranger"), as content packs do (their "met" is "<mod id>.met"): the game's own names have
// no '.', and mod ids have none either, so such a name meets no one else's.
public sealed partial class Variables
{
    readonly Func<PropertyCollection> source;
    internal Variables(Func<PropertyCollection> source) { this.source = source; }

    // The game's global variables (where story flags and quest progress live); null-safe on the main menu.
    public static readonly Variables Global = new Variables(() => { var game = bpo.GetService<cnk>(); return game == null || game.aqu() == null ? null : game.aqu().r(); });
    // The current zone's own variables (saved with the zone).
    public static readonly Variables Zone = new Variables(() => { var zone = Areas.CurrentZone(); return zone == null ? null : zone.CustomProperties; });

    // There is a game loaded to read and write.
    public bool Available { get { return source() != null; } }

    // A variable of that name exists here; false when not, or with no game loaded.
    public bool Has(string name) { var p = source(); return p != null && p.HasProperty(name); }

    // The variable's value, converted to T where it can (an int read as float); fallback when it's missing, can't be
    // converted, or no game is loaded.
    public T Get<T>(string name, T fallback = default(T))
    {
        var p = source();
        object v = p == null ? null : p.GetPropertyValue(name);
        if (v is T) return (T)v;
        if (v == null) return fallback;
        try { return (T)Convert.ChangeType(v, typeof(T), System.Globalization.CultureInfo.InvariantCulture); }     // e.g. an int read as float
        catch { return fallback; }
    }

    // Sets a bool variable (made if missing). False when there is nothing to set it on (no game loaded: the main
    // menu) or name is null.
    public bool Set(string name, bool value) { return Put(name, value); }
    // Sets an int variable (made if missing). False with no game loaded or a null name.
    public bool Set(string name, int value) { return Put(name, value); }
    // Sets a float variable (made if missing). False with no game loaded or a null name.
    public bool Set(string name, float value) { return Put(name, value); }
    // Sets a string variable (made if missing). False with no game loaded or a null name.
    public bool Set(string name, string value) { return Put(name, value); }
    // Removes the variable; nothing happens if it's missing or no game is loaded.
    public void Remove(string name) { var p = source(); if (p != null) p.RemoveProperty(name); }

    bool Put(string name, object value)
    {
        var p = source();
        if (p == null || name == null) return false;
        p[name] = value;
        return true;
    }
}

// Where a quest stands: not started, active, completed or failed.
public enum QuestState { NotStarted = 0, Active = 1, Completed = 2, Failed = 3 }

// A quest as the game defines it: id, group, journal text and the XP it gives. A copy (Quests.Info, Quests.All):
// changing it changes nothing in the game.
public sealed class QuestInfo
{ internal QuestInfo() { }
    // The quest's id as defined (the game's name for it).
    public string Id { get; set; }
    // The journal heading it's listed under (the game uses area names).
    public string Group { get; set; }
    // Its journal text (the knowledge text "quests/<id>", without $(...) tokens filled in: Quests.JournalText).
    public string Text { get; set; }
    // The XP completing it gives (classic system).
    public int Xp { get; set; }
    // The XP completing it gives with the oddity system.
    public int OddityXp { get; set; }
    // A mod added it (Quests.Add).
    public bool FromMod { get; set; }
}

// Arguments of Quests.Changed: a quest whose state changed.
public sealed class QuestChange
{
    internal QuestChange() { }
    // The quest's id.
    public string Quest { get; internal set; }
    // Its state now.
    public QuestState State { get; internal set; }
    // Its state before the change.
    public QuestState Before { get; internal set; }
}

// Quests: every quest the game knows, mods' new ones, and starting, completing and failing them.
public static class Quests
{
    // A quest changed state (started, completed, failed): QuestChange.Quest, State and Before.
    public static readonly Hook<Action<QuestChange>> Changed = new Hook<Action<QuestChange>>("Quests.Changed");

    static readonly HashSet<string> modQuests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal static IEnumerable<string> ModQuestIds { get { return modQuests; } }
    internal static bool IsModQuest(string id) { return id != null && modQuests.Contains(id); }

    // A new quest: id (the mod's own; the quest's id in the game and in saves is "<mod id>.<id>", the mod id
    // lower-cased, as content packs' quests), the journal heading it's listed under (the game uses area names: "South
    // Gate Station"), its journal text, and the XP completing it gives (classic and oddity systems). Call it from Load:
    // the game resolves quest names once per save it loads. Returns the quest's id ("<mod id>.<id>", for Quests.Start,
    // State, Condition.Quest...) when it is defined (or redefined by the same mod after a reload); null when that id is
    // taken (a stock quest or another mod's): that quest isn't added, the clash is logged as an error naming both, and
    // the mod's card on the Mods screen says so; the rest of the mod loads. Throws ArgumentException without a mod or
    // text, or for an id that is empty or has '.', ':', '\', '/' or spaces. The game gives no XP at all, oddity
    // included, when xp is 0.
    public static string Add(WorksMod mod, string id, string group, string journalText, int xp = 0, int oddityXp = 0)
    {
        if (mod == null) throw new ArgumentException("a quest needs a mod");
        var full = ModIds.Qualified(mod.Id, ModIds.CheckContentId("quest", id));
        return Define(mod.Id, full, group, journalText, xp, oddityXp) ? full : null;
    }
    static readonly Dictionary<string, string> questOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    internal static bool Define(string owner, string id, string group, string journalText, int xp, int oddityXp)
    {
        ModScope.Leaves(owner, "quests");
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(journalText)) throw new ArgumentException("a quest needs an id and journal text");
        string had;
        // The same mod again (it was reloaded): the game's registry keeps the quest; its text is updated.
        if (modQuests.Contains(id) && questOwners.TryGetValue(id, out had) && string.Equals(had, owner, StringComparison.OrdinalIgnoreCase)) { Text.Set(owner, "quests", id, journalText); NoteShortId(owner, id); return true; }
        if (ao5.a(id) != null)
        {
            var by = questOwners.TryGetValue(id, out had) ? had : "the game";
            ModProblems.ContentError(owner, "quest " + id + " not added: " + by + " already has a quest with that id");
            return false;
        }
        questOwners[id] = owner;
        ao5.a(group ?? "", id, xp, oddityXp, journalText);     // the game's own registry (b4m adds the stock quests the same way)
        Text.Set(owner, "quests", id, journalText);             // the journal shows the knowledge text, not the definition's
        modQuests.Add(id);
        NoteShortId(owner, id);
        return true;
    }

    // Game data of a mod's own (dialogs, triggers, usable objects through the data overlay) may name a mod's quest by
    // its short id, the part after "<mod id>." ("find_crate" for "mycampaign.find_crate"): ForGameData turns it into
    // the full name. Two mods with one short id: the later in the load order is used, the clash logged (OwnedStack).
    static readonly OwnedStack<string> shortIds = Stacks.Make<string>("quest short id");
    static readonly HashSet<string> warnedGameNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    // Set while Start, Complete and Fail call the game's controller: the API takes the id as defined, never a short id.
    [ThreadStatic] static bool byApi;

    static void NoteShortId(string owner, string id)
    {
        int dot = id.IndexOf('.');
        if (dot <= 0 || dot == id.Length - 1) return;     // a "game:" name a pack defined: no mod id in it
        shortIds.Set(owner, id.Substring(dot + 1), Canonical(id));
        CheckGameName(owner, id);
    }

    // A mod quest whose short id is a game quest's name: game data naming it acts on the game's quest, so the mod's
    // card warns. The game defines its quests after mods load (b4m, on the loading screen): CheckGameNames at the main
    // menu checks every one; Define checks at once after that (a reload).
    static void CheckGameName(string owner, string id)
    {
        var shortId = id.Substring(id.IndexOf('.') + 1);
        var game = ao5.a(shortId);
        if (game == null || IsModQuest(game.Name)) return;
        var what = "quest " + shortId + " has the same name as a game quest: game data naming " + shortId + " acts on the game's quest; write " + id + " in your data";
        bool first; lock (warnedGameNames) first = warnedGameNames.Add(owner + "|" + id);
        if (first) global::UnderRailWorks.Internal.Log.Warn("mods: " + owner + ": " + what);
        ModProblems.ContentWarning(owner, what);
    }
    internal static void CheckGameNames()
    {
        foreach (var kv in questOwners.ToList()) if (modQuests.Contains(kv.Key)) CheckGameName(kv.Value, kv.Key);
    }

    // A mod switched off or reloaded: its short ids go (a reload's Define sets them again).
    internal static void Forget(string mod) { shortIds.Forget(mod); }

    internal static bool HasShortIds { get { return shortIds.Count > 0; } }
    // A quest name as game data passes it to the quest controller (ContentHooks.QuestName): a name without '.' that
    // isn't a game quest's (any case, as the game finds definitions) but is a mod quest's short id (any case) becomes
    // that quest's full name as defined, so completing and failing it (exact journal match) work too. Anything else
    // as written: full names, the game's quests, unknown names, and Works' own Start / Complete / Fail.
    internal static string ForGameData(string name)
    {
        if (byApi || name == null || name.IndexOf('.') >= 0 || shortIds.Count == 0 || ao5.a(name) != null) return name;
        string full;
        if (!shortIds.TryGet(name, out full)) return name;
        bool first; lock (resolvedNames) first = resolvedNames.Add(name);
        if (first) global::UnderRailWorks.Internal.Log.Debug("quests: game data's \"" + name + "\" is " + full + " (" + shortIds.OwnerOf(name) + "'s)");
        return full;
    }
    static readonly HashSet<string> resolvedNames = new HashSet<string>(StringComparer.Ordinal);

    static ex7 Controller { get { var game = bpo.GetService<cnk>(); return game == null || game.aqu() == null ? null : game.aqz(); } }

    // As the game's dialogs and scripts do: announce = the chat line ("New journal entry: ...") and, on completion,
    // the XP (none without announce). Each returns whether the quest changed state. Start: false for an unknown id
    // or one already in the journal (active, completed or failed: a quest never starts twice), or no game loaded.
    public static bool Start(string id, bool announce = true)
    {
        var c = Controller; id = Canonical(id);
        if (c == null || id == null) return false;
        byApi = true;
        try { return c.atb(id, announce); } finally { byApi = false; }
    }
    // The id as the quest was defined: the game finds definitions ignoring case but journal entries by exact name
    // ("findcrate" for "findCrate" started a second entry and couldn't complete the first).
    static string Canonical(string id) { if (id == null) return null; try { var d = ao5.a(id); return d == null || string.IsNullOrEmpty(d.Name) ? id : d.Name; } catch { return id; } }
    // Completes an active quest; false if it isn't active or no game is loaded.
    public static bool Complete(string id, bool announce = true)
    {
        id = Canonical(id);
        var c = Controller;
        if (c == null || State(id) != QuestState.Active) return false;
        byApi = true;
        try { c.atc(id, announce); } finally { byApi = false; }     // atc always returns false in the game
        return State(id) == QuestState.Completed;
    }
    // Fails an active quest; false if it isn't active or no game is loaded.
    public static bool Fail(string id, bool announce = true)
    {
        id = Canonical(id);
        var c = Controller;
        if (c == null || State(id) != QuestState.Active) return false;
        byApi = true;
        try { c.atd(id, announce); } finally { byApi = false; }
        return State(id) == QuestState.Failed;
    }
    // The game's way to "advance": complete one quest, start the next (started even if the first wasn't active).
    public static void Advance(string fromId, string toId, bool announce = true) { Complete(fromId, announce); Start(toId, announce); }

    // Where a quest stands in the loaded game's journal; NotStarted with no game loaded. The id is taken as the quest
    // was defined (any case, as Start, Complete and Fail take it), then matched exactly, as the game matches journal
    // entries: so State says Active exactly when Complete and Fail can act on it.
    public static QuestState State(string id)
    {
        var log = Log;
        if (log == null || id == null) return QuestState.NotStarted;
        id = Canonical(id);
        if (log.c().Any(e => Same(e, id))) return QuestState.Active;
        if (log.a().Any(e => Same(e, id))) return QuestState.Completed;
        if (log.b().Any(e => Same(e, id))) return QuestState.Failed;
        return QuestState.NotStarted;
    }

    // The ids of the journal's active quests, newest first (as the game inserts them); empty with no game loaded.
    public static IList<string> Active { get { return Ids(l => l.c()); } }
    // The ids of completed quests, newest first; empty with no game loaded.
    public static IList<string> Completed { get { return Ids(l => l.a()); } }
    // The ids of failed quests; empty with no game loaded.
    public static IList<string> Failed { get { return Ids(l => l.b()); } }

    // One quest's definition (null if unknown).
    public static QuestInfo Info(string id)
    {
        var q = ao5.a(id);
        return q == null ? null : new QuestInfo { Id = q.Name, Group = q.Group, Text = Text.Get("quests/" + q.Name), Xp = q.ClassicExperience, OddityXp = q.OddityExperience, FromMod = IsModQuest(q.Name) };
    }

    // A quest's journal text as the journal shows it (the knowledge text, then $(...) and gender tokens
    // filled in as the game does).
    public static string JournalText(string id)
    {
        var text = Text.Get("quests/" + id);
        var game = bpo.GetService<cnk>();
        if (string.IsNullOrEmpty(text) || game == null || game.aqu() == null) return text ?? "";
        try { return eb2.a(game.aqu().e(), new Ouroboros.Common.Data.PropertyCollection(), text); } catch { return text; }
    }

    // Every quest the game knows (stock and mods').
    public static IList<QuestInfo> All
    {
        get
        {
            return ((Dictionary<string, eei>)Registry.GetValue(null)).Values.Select(q => new QuestInfo { Id = q.Name, Group = q.Group, Text = Text.Get("quests/" + q.Name), Xp = q.ClassicExperience, OddityXp = q.OddityExperience, FromMod = IsModQuest(q.Name) }).ToList();
        }
    }

    // ao5.a: the game's quest registry (a field sharing its name with methods: reflection).
    static readonly FieldInfo Registry = typeof(ao5).GetField("a", BindingFlags.Static | BindingFlags.Public);

    // The save's quest lists (bmw: active c(), completed a(), failed b()).
    internal static bmw Log { get { var game = bpo.GetService<cnk>(); return game == null || game.aqu() == null ? null : game.aqu().t(); } }
    static bool Same(eza e, string id) { return e.Name == id; }     // as the game's ek2 compares them
    static IList<string> Ids(Func<bmw, List<eza>> list) { var log = Log; return log == null ? new string[0] : list(log).Select(e => e.Name).ToArray(); }
}

// The game's texts by "category/key" in the player's language, mods' own texts, and counts with nouns.
public static class Text
{
    static readonly OwnedStack<string> added = Stacks.Make<string>("game text");

    // The game's text for "category/key" (e.g. "quests/jonaswatch", "ui/..."), in the player's language; "" if none.
    // Text a mod set (Text.Set) comes first.
    public static string Get(string path) { return qv.b(path) ?? ""; }

    // "1 turn", "3 turns": a count with its noun, plural with an s unless given (Count(n, "enemy", "enemies")).
    public static string Count(int n, string one, string many = null) { return n + " " + (n == 1 || n == -1 ? one : many ?? one + "s"); }

    // Text a mod adds (or replaces), in every language: "category/key". In memory only. Two mods setting one key: the
    // one later in the load order is used, the clash logged, the other's back when that mod is switched off or reloaded.
    public static void Set(WorksMod mod, string category, string key, string text) { Set(mod.Id, category, key, text); }
    internal static void Set(string category, string key, string text) { Set(ModScope.Current, category, key, text); }
    // Two mods setting one "category/key": the later in the load order wins, the clash logged, the other's back when
    // it goes (OwnedStack).
    internal static void Set(string owner, string category, string key, string text) { added.Set(owner ?? "", category + "/" + key, text); }
    internal static void Forget(string mod) { added.Forget(mod); }

    // The hook at the start of qv.b: Works' text first.
    internal static bool Lookup(string path, out string text) { if (added.Count == 0) { text = null; return false; } return added.TryGet(path ?? "", out text); }
}

// Messages for the player: lines in the game's log and feeds, and floating text over characters.
public static partial class Notify
{
    static readonly ConstructorInfo FloatingCtor = typeof(d53).GetConstructors().First(c => c.GetParameters().Length == 4);
    static readonly Color Default = new Color(230, 200, 120);

    // A line in the game's chat/log (where "New journal entry: ..." appears): one run of text in colour, starting a new
    // block in the Chat feed, as the game's own messages do. Intent-level: built on Notify.AddFeedLine (so, like every
    // line added that way, it doesn't raise Notify.FeedLineAdded). While a player on another machine acts
    // (PlayerScreens.Provider), it goes to their screen instead.
    public static void Log(string text, Color? color = null)
    {
        if (PlayerScreens.RouteMessage(text, color ?? Default)) return;     // for another player's screen (same colour)
        var line = new FeedLine { Feeds = new[] { "Chat" }, NewBlock = true };     // as the game's dx message: Chat, a new block
        line.Rows.Add(new List<FeedRun> { new FeedRun(text, color ?? Default) });
        AddFeedLine(line);
    }

    // Floating text over the player (always shown, like the game's own notices); big = enlarged.
    public static void OverPlayer(string text, Color? color = null, bool big = false) { Over(World.Player, text, color, big); }

    // Floating text over any character. Nothing without a game screen (the main menu, a zone change), or for a
    // character not in the world.
    public static void Over(Character who, string text, Color? color = null, bool big = false)
    {
        // Not without a game screen (the main menu, a zone change) or for one no longer in the world.
        if (who == null || text == null || bpo.GetService<ps>() == null || who.Area == null) return;
        bmj.a(who.Entity, (c3r)FloatingCtor.Invoke(new object[] { text, color ?? Default, null, big }));
    }
}

// The Harmony hooks behind this file, installed with the UI's.
static class ContentHooks
{
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        var lookup = typeof(qv).GetMethod("b", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string) }, null);
        harmony.Patch(lookup, prefix: new HarmonyLib.HarmonyMethod(typeof(ContentHooks).GetMethod("TextFirst", BindingFlags.Static | BindingFlags.NonPublic)));
        var start = typeof(dka).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).First(m => m.Name == "amu" && m.GetParameters().Length == 10);
        harmony.Patch(start, prefix: new HarmonyLib.HarmonyMethod(typeof(ContentHooks).GetMethod("DialogByName", BindingFlags.Static | BindingFlags.NonPublic)));
        // First, so Saves.QuestBefore / QuestHook (Quests.Changed) and mods' patches see the full name.
        var questName = new HarmonyLib.HarmonyMethod(typeof(ContentHooks).GetMethod("QuestName", BindingFlags.Static | BindingFlags.NonPublic)) { priority = HarmonyLib.Priority.First };
        foreach (var n in new[] { "atb", "atc", "atd" }) harmony.Patch(typeof(ek2).GetMethod(n, BindingFlags.Instance | BindingFlags.Public), prefix: questName);
    }

    // ek2.atb / atc / atd (string name, bool announce): the quest controller's start, complete and fail. Every way game
    // data names a quest ends there (dialog actions SQA / C33 / C34, jobs SQJ0 / CQJ0 / FQJ0, the trigger SQT; the
    // game's own code too): a mod quest's short id becomes its full name (Quests.ForGameData). Pass-through while no
    // mod defines a quest: returns at once.
    static void QuestName(ref string __0)
    { try {
        if (!Quests.HasShortIds) return;
        __0 = Quests.ForGameData(__0);
    } catch (Exception ex_) { PatchGuard.Failed("Content.QuestName", ex_); }
    }

    // dka.amu(name, initiator, target, actors, ignoreCombat, barkMode, face, temp, ?, ignoreHostility)
    static bool DialogByName(dka __instance, ref string __0, b0b __1, b0b __2, List<ble> __3, bool __4, bool __5, bool __6, PropertyCollection __7, bool __8, bool __9, ref bool __result)
    {
        try { return Dialogs.Prefix(__instance, ref __0, __1, __2, __3, __4, __5, __6, __7, __8, __9, ref __result); }
        catch (Exception ex) { Log.Warn("dialogs: " + ex); return true; }
    }

    static bool TextFirst(string __0, ref string __result)
    { try {
        string text;
        if (!Text.Lookup(__0, out text)) return true;
        __result = text;
        return false;
    } catch (Exception ex_) { PatchGuard.Failed("Content.TextFirst", ex_); return true; }
    }
}
}
