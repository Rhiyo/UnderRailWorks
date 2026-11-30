// UnderRailWorks: game variables, quests, text and notifications for mods, in Works' own types. What the game does,
// measured from its code (UnderRailWorks.md, "Quests and variables"):
// - Variables: named values in PropertyCollections: the game's global one (cnk.aqu().r(), saved in global.dat), each
//   zone's, each character's. Game scripts and dialogs keep all story state there (quests_*, frag_*, dun_*...).
// - Quests: defined in code at startup (b4m.a: ao5.a(group, name, xp, oddityXp, text)), no stages (a multi-step quest
//   is several quests), run by the quest controller (cnk.aqz(): start atb, complete atc (grants the XP), fail atd),
//   their state saved as name + state in global.dat. The journal's text comes from the knowledge table "quests/<name>".
// - Text: qv.b("category/key") (the language's .txt, then data/Knowledge/<category>.k). Works answers first for text
//   mods add (in memory only: never written anywhere).
//   Variables.Global.Set("mymod_metStranger", true);  Variables.Global.Get("mymod_metStranger", false)
//   Quests.Add(this, "mymod_findTheCrate", "South Gate Station", "Find the stranger's crate.", xp: 100);
//   Quests.Start("mymod_findTheCrate");  Quests.State(...)  Quests.Complete(...)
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
// every save, and these are saved with their owner.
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
public enum QuestState { NotStarted, Active, Completed, Failed }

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

// Quests: every quest the game knows, mods' new ones, and starting, completing and failing them.
public static class Quests
{
    // A quest changed state (started, completed, failed): its id and new state.
    public static readonly Hook<Action<string, QuestState>> Changed = new Hook<Action<string, QuestState>>("Quests.Changed");

    static readonly HashSet<string> modQuests = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal static IEnumerable<string> ModQuestIds { get { return modQuests; } }
    internal static bool IsModQuest(string id) { return id != null && modQuests.Contains(id); }

    // A new quest: id (unique: prefix it with the mod's id), the journal heading it's listed under (the game uses area
    // names: "South Gate Station"), its journal text, and the XP completing it gives (classic and oddity systems).
    // Call it from Load: the game resolves quest names once per save it loads. Throws without an id or text, or when
    // the id is taken (a stock quest or another mod's). The game gives no XP at all, oddity included, when xp is 0.
    public static void Add(WorksMod mod, string id, string group, string journalText, int xp = 0, int oddityXp = 0) { Define(mod.Id, id, group, journalText, xp, oddityXp); }
    static readonly Dictionary<string, string> questOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    internal static void Define(string owner, string id, string group, string journalText, int xp, int oddityXp)
    {
        ModScope.Leaves(owner, "quests");
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(journalText)) throw new ArgumentException("a quest needs an id and journal text");
        string had;
        // The same mod again (it was reloaded): the game's registry keeps the quest; its text is updated.
        if (modQuests.Contains(id) && questOwners.TryGetValue(id, out had) && string.Equals(had, owner, StringComparison.OrdinalIgnoreCase)) { Text.Set(owner, "quests", id, journalText); return; }
        if (ao5.a(id) != null) throw new InvalidOperationException("a quest named " + id + " already exists");
        questOwners[id] = owner;
        ao5.a(group ?? "", id, xp, oddityXp, journalText);     // the game's own registry (b4m adds the stock quests the same way)
        Text.Set(owner, "quests", id, journalText);             // the journal shows the knowledge text, not the definition's
        modQuests.Add(id);
    }

    static ex7 Controller { get { var game = bpo.GetService<cnk>(); return game == null || game.aqu() == null ? null : game.aqz(); } }

    // As the game's dialogs and scripts do: announce = the chat line ("New journal entry: ...") and, on completion,
    // the XP (none without announce). Each returns whether the quest changed state. Start: false for an unknown id
    // or one already in the journal (active, completed or failed: a quest never starts twice), or no game loaded.
    public static bool Start(string id, bool announce = true) { var c = Controller; id = Canonical(id); return c != null && id != null && c.atb(id, announce); }
    // The id as the quest was defined: the game finds definitions ignoring case but journal entries by exact name
    // ("findcrate" for "findCrate" started a second entry and couldn't complete the first).
    static string Canonical(string id) { if (id == null) return null; try { var d = ao5.a(id); return d == null || string.IsNullOrEmpty(d.Name) ? id : d.Name; } catch { return id; } }
    // Completes an active quest; false if it isn't active or no game is loaded.
    public static bool Complete(string id, bool announce = true)
    {
        id = Canonical(id);
        var c = Controller;
        if (c == null || State(id) != QuestState.Active) return false;
        c.atc(id, announce);     // always returns false in the game
        return State(id) == QuestState.Completed;
    }
    // Fails an active quest; false if it isn't active or no game is loaded.
    public static bool Fail(string id, bool announce = true)
    {
        id = Canonical(id);
        var c = Controller;
        if (c == null || State(id) != QuestState.Active) return false;
        c.atd(id, announce);
        return State(id) == QuestState.Failed;
    }
    // The game's way to "advance": complete one quest, start the next (started even if the first wasn't active).
    public static void Advance(string fromId, string toId, bool announce = true) { Complete(fromId, announce); Start(toId, announce); }

    // Where a quest stands in the loaded game's journal (id ignoring case); NotStarted with no game loaded.
    public static QuestState State(string id)
    {
        var log = Log;
        if (log == null) return QuestState.NotStarted;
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

    // A quest's journal text as the journal shows it (erf: the knowledge text, then $(...) and gender tokens
    // filled in by eb2 with the game's context).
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
    static bool Same(eza e, string id) { return string.Equals(e.Name, id, StringComparison.OrdinalIgnoreCase); }
    static IList<string> Ids(Func<bmw, List<eza>> list) { var log = Log; return log == null ? new string[0] : list(log).Select(e => e.Name).ToArray(); }
}

// The game's texts by "category/key" in the player's language, mods' own texts, and counts with nouns.
public static class Text
{
    static readonly Dictionary<string, string> added = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    // The game's text for "category/key" (e.g. "quests/jonaswatch", "ui/..."), in the player's language; "" if none.
    // Text a mod set (Text.Set) comes first.
    public static string Get(string path) { return qv.b(path) ?? ""; }

    // "1 turn", "3 turns": a count with its noun, plural with an s unless given (Count(n, "enemy", "enemies")).
    public static string Count(int n, string one, string many = null) { return n + " " + (n == 1 || n == -1 ? one : many ?? one + "s"); }

    // Text a mod adds (or replaces), in every language: "category/key". In memory only.
    public static void Set(WorksMod mod, string category, string key, string text) { Set(mod.Id, category, key, text); }
    internal static void Set(string category, string key, string text) { Set(ModScope.Current, category, key, text); }
    static readonly Dictionary<string, string> textOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    internal static void Set(string owner, string category, string key, string text) { added[category + "/" + key] = text; textOwners[category + "/" + key] = owner ?? ""; }
    internal static void Forget(string mod) { foreach (var k in textOwners.Where(kv => string.Equals(kv.Value, mod, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList()) { added.Remove(k); textOwners.Remove(k); } }

    // The hook at the start of qv.b: Works' text first.
    internal static bool Lookup(string path, out string text) { return added.TryGetValue(path ?? "", out text); }
}

// Messages for the player: lines in the game's log and feeds, and floating text over characters.
public static partial class Notify
{
    static readonly ConstructorInfo FloatingCtor = typeof(d53).GetConstructors().First(c => c.GetParameters().Length == 4);
    static readonly Color Default = new Color(230, 200, 120);

    // A line in the game's chat/log (where "New journal entry: ..." appears): one run of text in colour, starting a new
    // block in the Chat feed, as the game's own messages do. Intent-level: built on Notify.AddFeedLine (so, like every
    // line added that way, it doesn't raise Notify.FeedLineAdded). While another player acts (Co-op), it goes to their
    // screen instead.
    public static void Log(string text, Color? colour = null)
    {
        if (PlayerScreens.RouteMessage(text, colour ?? Default)) return;     // for another player's screen (same colour)
        var line = new FeedLine { Feeds = new[] { "Chat" }, NewBlock = true };     // as the game's dx message: Chat, a new block
        line.Rows.Add(new List<FeedRun> { new FeedRun(text, colour ?? Default) });
        AddFeedLine(line);
    }

    // Floating text over the player (always shown, like the game's own notices); big = enlarged.
    public static void OverPlayer(string text, Color? colour = null, bool big = false) { Over(World.Player, text, colour, big); }

    // Floating text over any character. Nothing without a game screen (the main menu, a zone change), or for a
    // character not in the world.
    public static void Over(Character who, string text, Color? colour = null, bool big = false)
    {
        // Not without a game screen (the main menu, a zone change) or for one no longer in the world.
        if (who == null || text == null || bpo.GetService<ps>() == null || who.Area == null) return;
        bmj.a(who.Entity, (c3r)FloatingCtor.Invoke(new object[] { text, colour ?? Default, null, big }));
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
    }

    // dka.amu(name, initiator, target, actors, ignoreCombat, barkMode, face, temp, ?, ignoreHostility)
    static bool DialogByName(dka __instance, ref string __0, b0b __1, b0b __2, List<ble> __3, bool __4, bool __5, bool __6, PropertyCollection __7, bool __8, bool __9, ref bool __result)
    {
        try { return Dialogs.Prefix(__instance, ref __0, __1, __2, __3, __4, __5, __6, __7, __8, __9, ref __result); }
        catch (Exception ex) { Log.Write("dialogs: " + ex); return true; }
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
