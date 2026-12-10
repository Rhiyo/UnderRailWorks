// UnderRailWorks: dialogs for mods. A mod describes a conversation with Works' builder; Works builds the game's own
// dialog model from it (azm, DialogModel: Question = an NPC line, Answer = a player option, junctions for branches)
// each time it is opened, and the game runs it in its own dialog window. What the game does, measured from its code:
// UnderRailWorks.md, "Dialogs". Dialog models are never written to saves, so Works' conditions and actions (plain C#)
// are safe; anything they change (variables, quests, items) goes through the stock systems.
//   var talk = Dialogs.Add(this, "stranger", d =>      // returns "mymod/stranger"
//   {
//       d.Line("start", "Got a minute?")
//        .Option("Who are you?", "who")
//        .Option("Need any help?", "job", Condition.Not(Condition.Flag(this, "jobGiven")))
//        .Option("Bye.", Dialog.End);
//       d.Line("who", "Nobody important.").Next("start");
//       d.Line("job", "Find my crate.", Outcome.SetFlag(this, "jobGiven"), Outcome.StartQuest("mymod.crate")).Next("start");
//   });
//   Dialogs.Start(character, talk);      or: Dialogs.Override(this, character, talk) (Talk opens it)
// Text may use the game's $(context.<variable>) tokens.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Ouroboros.Common.Data;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// A condition on game state, for options, branches and lines.
public sealed class Condition
{
    internal readonly Func<bool> Test;
    Condition(Func<bool> test) { Test = test; }

    // Your own test, run each time the game checks it. If it throws, it counts as false (logged).
    public static Condition Code(Func<bool> test) { return new Condition(test); }
    // Checks it now, as a dialog would (e.g. one from ContentPack.ParseCondition): true when it holds. A test that
    // throws counts as false (logged).
    public bool Holds() { try { return Test(); } catch (Exception ex) { Log.Warn("condition: " + ex.Message); return false; } }
    // mod's variable name has this bool value: the variable "<mod id, lower case>.<name>", as a content pack's
    // { "flag": "name" } names it, so two mods' "met" never meet. The intent-level form; Flag(variable) reads any
    // global variable by its full name. Throws ArgumentNullException without a mod.
    public static Condition Flag(WorksMod mod, string name, bool value = true) { return Flag(ModVariable(mod, name), value); }
    // mod's int variable name ("<mod id>.<name>", as Flag(mod, name)) is at least value.
    public static Condition AtLeast(WorksMod mod, string name, int value) { return AtLeast(ModVariable(mod, name), value); }
    internal static string ModVariable(WorksMod mod, string name) { if (mod == null) throw new ArgumentNullException("mod"); if (string.IsNullOrEmpty(name)) throw new ArgumentException("no variable name", "name"); return ModIds.Qualified(mod.Id, name); }
    // A global variable (Variables.Global) by its full name has this bool value; an unset one counts as false. The
    // game's own variables share this namespace: for a mod's own, Flag(mod, name).
    public static Condition Flag(string variable, bool value = true) { return new Condition(() => Variables.Global.Get(variable, false) == value); }
    // A global int variable is at least value; an unset one counts as 0.
    public static Condition AtLeast(string variable, int value) { return new Condition(() => Variables.Global.Get(variable, 0) >= value); }
    // A global string variable equals value (case matters); an unset one counts as null.
    public static Condition Equals(string variable, string value) { return new Condition(() => Variables.Global.Get<string>(variable, null) == value); }
    // A quest is in this state (Quests.State).
    public static Condition Quest(string id, QuestState state) { return new Condition(() => Quests.State(id) == state); }
    // Holds when c doesn't.
    public static Condition Not(Condition c) { return new Condition(() => !c.Test()); }
    // Holds when every one of c holds (none given: holds).
    public static Condition All(params Condition[] c) { return new Condition(() => c.All(x => x.Test())); }
    // Holds when at least one of c holds (none given: doesn't).
    public static Condition Any(params Condition[] c) { return new Condition(() => c.Any(x => x.Test())); }
}

// Something a line or option does when reached.
public sealed class Outcome
{
    internal readonly Action Run;
    Outcome(Action run) { Run = run; }

    // Your own code. If it throws, the conversation goes on (logged).
    public static Outcome Code(Action run) { return new Outcome(run); }
    // Does it now, as a dialog line would (e.g. one from ContentPack.ParseEffects). Throws what it throws.
    public void Apply() { Run(); }
    // Sets mod's bool variable name ("<mod id, lower case>.<name>", as Condition.Flag(mod, name) and content packs name
    // it). Throws ArgumentNullException without a mod.
    public static Outcome SetFlag(WorksMod mod, string name, bool value = true) { return SetFlag(Condition.ModVariable(mod, name), value); }
    // Sets mod's int variable name ("<mod id>.<name>").
    public static Outcome SetInt(WorksMod mod, string name, int value) { return SetInt(Condition.ModVariable(mod, name), value); }
    // Adds amount to mod's int variable name ("<mod id>.<name>"; unset counts as 0).
    public static Outcome AddInt(WorksMod mod, string name, int amount) { return AddInt(Condition.ModVariable(mod, name), amount); }
    // Sets a global bool variable (Variables.Global) by its full name (the game's own share the namespace: for a mod's
    // own, SetFlag(mod, name)).
    public static Outcome SetFlag(string variable, bool value = true) { return new Outcome(() => Variables.Global.Set(variable, value)); }
    // Sets a global int variable.
    public static Outcome SetInt(string variable, int value) { return new Outcome(() => Variables.Global.Set(variable, value)); }
    // Adds amount to a global int variable (an unset one counts as 0).
    public static Outcome AddInt(string variable, int amount) { return new Outcome(() => Variables.Global.Set(variable, Variables.Global.Get(variable, 0) + amount)); }
    // Sets a global string variable.
    public static Outcome SetString(string variable, string value) { return new Outcome(() => Variables.Global.Set(variable, value)); }
    // Starts a quest, announced (Quests.Start).
    public static Outcome StartQuest(string id) { return new Outcome(() => Quests.Start(id)); }
    // Completes an active quest, announced and with its XP (Quests.Complete).
    public static Outcome CompleteQuest(string id) { return new Outcome(() => Quests.Complete(id)); }
    // Fails an active quest, announced (Quests.Fail).
    public static Outcome FailQuest(string id) { return new Outcome(() => Quests.Fail(id)); }
    // A line in the game's log (Notify.Log).
    public static Outcome Log(string text) { return new Outcome(() => Notify.Log(text)); }
}

// Dialog constants: End, the goTo target that closes the conversation.
public static class Dialog
{
    // goTo target that ends the conversation.
    public const string End = null;
}

// An NPC line in a mod's conversation, with the player's options or the line that follows.
public sealed class DialogLine
{
    internal readonly string Id, Text;
    internal readonly Outcome[] Effects;
    internal readonly List<DialogOption> Options = new List<DialogOption>();
    internal string NextId;
    internal bool HasNext;
    internal DialogLine(string id, string text, Outcome[] effects) { Id = id; Text = text; Effects = effects; }

    // A player option. goTo: the line or branch it leads to, Dialog.End to close. then: run when it is chosen. A goTo
    // naming no line or branch fails the dialog (or the patch) as it is built (logged).
    public DialogLine Option(string text, string goTo, params Outcome[] then) { return Option(text, goTo, null, then); }
    // A player option shown only while when holds (null: always). goTo: the line or branch it leads to, Dialog.End to
    // close. then: run when it is chosen.
    public DialogLine Option(string text, string goTo, Condition when, params Outcome[] then)
    {
        Options.Add(new DialogOption { Text = text, GoTo = goTo, When = when, Effects = then }); return this;
    }
    // The same, but shown greyed out (not hidden) while the condition fails, as the game shows failed checks.
    public DialogLine OptionGrayed(string text, string goTo, Condition enabledWhen, params Outcome[] then)
    {
        Options.Add(new DialogOption { Text = text, GoTo = goTo, EnabledWhen = enabledWhen, Effects = then }); return this;
    }
    // No options: the game shows Continue and goes on to this line (Dialog.End: closes).
    public DialogLine Next(string goTo) { NextId = goTo; HasNext = true; return this; }
}

sealed class DialogOption
{
    public string Text, GoTo;
    public Condition When, EnabledWhen;
    public Outcome[] Effects;
}

// A silent choice between dialog lines by condition, made with DialogBuilder.Branch.
public sealed class DialogBranch
{
    internal readonly string Id;
    internal readonly List<KeyValuePair<Condition, string>> Cases = new List<KeyValuePair<Condition, string>>();
    internal DialogBranch(string id) { Id = id; }
    // The first case that holds is taken.
    public DialogBranch If(Condition when, string goTo) { Cases.Add(new KeyValuePair<Condition, string>(when, goTo)); return this; }
    // A case that always holds: put it last.
    public DialogBranch Else(string goTo) { Cases.Add(new KeyValuePair<Condition, string>(null, goTo)); return this; }
}

// Builds a mod's conversation (Dialogs.Add): its NPC lines, branches and where it starts.
public sealed class DialogBuilder
{ internal DialogBuilder() { }
    internal readonly Dictionary<string, object> Nodes = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);     // as JSON keys: case doesn't matter
    internal string StartId;
    internal bool CanCancel = true;

    // An NPC line (the first one added is where the conversation starts, unless Start says otherwise). effects run
    // when it is shown. Ids are unique, ignoring case: a second one with the same id throws.
    public DialogLine Line(string id, string text, params Outcome[] effects)
    {
        var line = new DialogLine(id, text, effects);
        Add(id, line);
        return line;
    }

    // A silent choice between lines, by condition (e.g. greet differently the second time). Its id shares the lines'
    // names (unique, ignoring case).
    public DialogBranch Branch(string id)
    {
        var branch = new DialogBranch(id);
        Add(id, branch);
        return branch;
    }

    // Where the conversation starts (default: the first line or branch added).
    public DialogBuilder Start(string id) { StartId = id; return this; }
    // Escape closes the conversation (default true).
    public DialogBuilder Cancellable(bool value) { CanCancel = value; return this; }

    void Add(string id, object node)
    {
        if (Nodes.ContainsKey(id)) throw new ArgumentException("two dialog nodes named " + id);
        Nodes[id] = node;
        if (StartId == null) StartId = id;
    }
}

// Arguments of Dialogs.Started and Ended: a conversation.
public sealed class DialogInfo
{
    internal DialogInfo() { }
    // The conversation's name (the one it opened with, after Dialogs.Starting's changes).
    public string Name { get; internal set; }
    // The character the player talks to (null when the game named none).
    public Character With { get; internal set; }
}

public static partial class Dialogs
{
    // A conversation about to open (Cancel(), or change Name to open another). Asked for: conversations opened by
    // name (talking to someone, scripts, Dialogs.Start). Not asked for: combat barks, and conversations a usable
    // object opens itself (terminals, vending machines); Dialogs.Started still runs for those.
    public static readonly Hook<Action<DialogStart>> Starting = new Hook<Action<DialogStart>>("Dialogs.Starting");
    // A conversation opened: DialogInfo.Name, and With, the character talked to.
    public static readonly Hook<Action<DialogInfo>> Started = new Hook<Action<DialogInfo>>("Dialogs.Started");
    // A conversation closed: DialogInfo.Name it opened with, and With as at Started.
    public static readonly Hook<Action<DialogInfo>> Ended = new Hook<Action<DialogInfo>>("Dialogs.Ended");
    // Every line any conversation shows (the player's own, or one held through TalkAs): who holds it, the line, the
    // answers. For showing it elsewhere (co-op players listening, a log). Dialogs.Ended when it closes.
    public static readonly Hook<Action<TalkLine>> LineShown = new Hook<Action<TalkLine>>("Dialogs.LineShown");

    static readonly Dictionary<string, Action<DialogBuilder>> defined = new Dictionary<string, Action<DialogBuilder>>(StringComparer.OrdinalIgnoreCase);
    static readonly ConditionalWeakTable<b0b, List<KeyValuePair<string, string>>> overrides = new ConditionalWeakTable<b0b, List<KeyValuePair<string, string>>>();

    // A conversation of the mod's: name is the mod's own (letters, digits, '_', '-'; no '.', ':', '\\', '/' or spaces).
    // Returns its full name, "<mod id>/<name>" with the mod id lower-cased ("mymod/stranger"): Dialogs.Start,
    // Override, Exists, Placement.Dialog and Dialogs.Started's Name use it. Mods' names never meet the game's dialogs
    // (paths such as "characters\\bigbret1") or another mod's; to put a conversation in place of a game one, use
    // Dialogs.Override (a character) or Dialogs.Starting (change Name). The plain name still finds it where the game's
    // data names a dialog (a campaign's own dialogs, maps and scripts through the data overlay): Dialogs.Resolve. The
    // same name again (a reload) replaces the builder. The builder runs each time the conversation opens, so it may
    // read game state (but conditions are the cleaner way). Throws ArgumentNullException without a mod or builder,
    // ArgumentException for a name that isn't one.
    public static string Add(WorksMod mod, string name, Action<DialogBuilder> build)
    {
        if (mod == null) throw new ArgumentNullException("mod");
        if (build == null) throw new ArgumentNullException("build");
        ModIds.CheckContentId("dialog", name);
        var full = FullName(mod.Id, name);
        Define(mod.Id, full, build);
        shortNames.Set(mod.Id, name, full);
        return full;
    }
    // "<mod id lower>/<name>": a mod's dialog's full name.
    internal static string FullName(string modId, string name) { return ModIds.Lower(modId) + "/" + name; }
    static readonly Dictionary<string, string> definedBy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    // A mod's dialogs by their plain names (what game data may write): two mods with one name, the later in the load
    // order is used, the clash logged (OwnedStack).
    static readonly OwnedStack<string> shortNames = Stacks.Make<string>("dialog short name");
    static void Define(string owner, string name, Action<DialogBuilder> build)
    {
        string had;
        if (definedBy.TryGetValue(name, out had) && !string.Equals(had, owner ?? "", StringComparison.OrdinalIgnoreCase))
            Log.Write("dialogs: " + (owner ?? "?") + " replaces " + (had.Length == 0 ? "another" : had + "'s") + " conversation " + name);
        defined[name] = build; definedBy[name] = owner ?? "";
    }
    internal static void ForgetDefined(string mod) { ForgetOverrides(mod); ForgetDefinedNames(mod); shortNames.Forget(mod); }
    static void ForgetDefinedNames(string mod) { foreach (var k in definedBy.Where(kv => string.Equals(kv.Value, mod, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList()) { defined.Remove(k); definedBy.Remove(k); } }

    // A mod's conversation by this full name exists ("<mod id>/<name>", as Dialogs.Add returns it; any case). The
    // game's own dialogs don't count, nor plain names.
    public static bool Exists(string name) { return name != null && defined.ContainsKey(name); }

    // The conversation a name opens, as Works finds it when anything opens one (a click on a character, the game's
    // data and scripts, Dialogs.Start): a mod's full name as it is; else a plain name (no '/' or '\\') that isn't one
    // of the game's dialogs (a file under data\dialogs, a mod's data folder's too) but is a mod dialog's own name
    // (any case) becomes that dialog's full name, so a campaign's data that names "talk" opens "mycampaign/talk"
    // (two mods with that name: the later in the load order; logged). Anything else as written. Null for null.
    public static string Resolve(string name)
    {
        if (name == null || defined.ContainsKey(name) || name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0 || shortNames.Count == 0) return name;
        string full;
        if (!shortNames.TryGet(name, out full) || IsGameDialog(name)) return name;
        bool first; lock (resolved) first = resolved.Add(name);
        if (first) Log.Debug("dialogs: \"" + name + "\" is " + full + " (" + shortNames.OwnerOf(name) + "'s)");
        return full;
    }
    static readonly HashSet<string> resolved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    // A dialog file the game would load by this name (its data\dialogs folder, mods' data folders laid over it).
    static bool IsGameDialog(string name)
    {
        var m = bpo.GetService<eve>();
        if (m == null) return false;
        try { return System.IO.File.Exists(DataOverlay.Resolve(System.IO.Path.Combine(m.y1(), name) + ".udlg")); }
        catch (Exception) { return false; }
    }

    // Talking to this character opens the named conversation (a mod's full name from Dialogs.Add, or a game dialog's
    // path such as "characters\\bigbret1"; looked up as Dialogs.Resolve when it opens), for mod. Kept in memory only:
    // the character's own dialog stays as saved. null: mod's override goes (its own again, or another mod's). When two
    // mods override one character, the later in the load order wins; a mod's overrides go when it is switched off or
    // reloaded. Nothing happens for a null npc. Throws ArgumentNullException without a mod.
    public static void Override(WorksMod mod, Character npc, string name)
    {
        if (mod == null) throw new ArgumentNullException("mod");
        if (npc == null) return;
        var by = overrides.GetValue(npc.Entity, e => new List<KeyValuePair<string, string>>());
        lock (by)
        {
            by.RemoveAll(kv => string.Equals(kv.Key, mod.Id, StringComparison.OrdinalIgnoreCase));
            if (name != null) by.Add(new KeyValuePair<string, string>(mod.Id, name));
        }
        lock (overridden) { overridden.RemoveAll(w => !w.IsAlive); if (!overridden.Any(w => w.Target == by)) overridden.Add(new WeakReference(by)); }
    }
    static readonly List<WeakReference> overridden = new List<WeakReference>();
    // The override in effect for an entity: the one from the mod latest in the load order.
    static string OverrideOf(b0b entity)
    {
        List<KeyValuePair<string, string>> by;
        if (entity == null || !overrides.TryGetValue(entity, out by)) return null;
        lock (by) return by.Count == 0 ? null : by.OrderBy(kv => { var m = ModLoader.Find(kv.Key); return m == null ? -1 : m.LoadIndex < 0 ? int.MaxValue : m.LoadIndex; }).Last().Value;
    }
    // A mod switched off or reloaded: its overrides go.
    internal static void ForgetOverrides(string mod)
    {
        List<WeakReference> list; lock (overridden) list = overridden.ToList();
        foreach (var w in list) { var by = w.Target as List<KeyValuePair<string, string>>; if (by != null) lock (by) by.RemoveAll(kv => string.Equals(kv.Key, mod, StringComparison.OrdinalIgnoreCase)); }
    }

    // The character's own conversation with the player, now and from where they stand (no walking over first, unlike a
    // click): its dialog as the game's Talk action takes it, Works' overrides included (also for a character with no
    // dialog of its own, such as one a mod placed). False: it has none and no override, or the game refuses (combat,
    // hostile, one already open).
    public static bool StartOwn(Character npc)
    {
        var e = npc == null ? null : npc.Entity as c5x;
        var talker = e == null ? null : e.GetAspect<j7>();
        var name = talker == null ? null : talker.fd();
        if (string.IsNullOrEmpty(name) && talker != null) name = OverrideOf(e);     // none of its own: the override's name (the hook would only swap a name that got that far)
        return !string.IsNullOrEmpty(name) && Start(npc, name);
    }

    // Opens the named conversation (a mod's full name from Dialogs.Add, or a game dialog's path; looked up as
    // Dialogs.Resolve) between the player and npc now. npc may be an object (World.ByEntityId gives a computer or a
    // machine as a Character): it has no talker of its own, so its lines show under its name without a portrait, as
    // the game's terminals do. False: no game, the game
    // refuses (combat, hostile, one already open), a Party rule or Dialogs.Starting stops it, or a mod's dialog fails
    // to build (logged).
    public static bool Start(Character npc, string name)
    {
        var player = World.Player;
        var screen = bpo.GetService<ps>();
        if (player == null || npc == null || screen == null) return false;
        var actors = Actors(player.Entity, npc.Entity);
        return screen.amu(name, player.Entity, npc.Entity, actors, false, false, true, null, false, false);
    }

    // As c9m (the Talk action) gathers them: both sides, then everyone in the area.
    static List<ble> Actors(b0b initiator, b0b target)
    {
        var list = new List<ble>();
        foreach (var e in new[] { initiator, target })
        {
            var c = e as c5x;
            var actor = c == null ? null : c.GetAspect<j7>();
            if (actor != null && !list.Contains(actor)) list.Add(actor);
        }
        // An object (no talker of its own: a computer, a machine): it speaks under its name, without a portrait, as
        // the game's own terminals do (their "interface" actor); without one the game shows its lines as the player's.
        var thing = target as c5x;
        if (thing != null && thing.GetAspect<j7>() == null)
        {
            var actor = new x4();
            actor.a(target); actor.a("interface"); actor.c(thing.y8());
            list.Add(actor);
        }
        if (target.Area != null) foreach (var a in a37.a(target.Area)) if (!list.Contains(a)) list.Add(a);
        return list;
    }

    // --- The hook: start of the game's "start dialog by name" (dka.amu) ---------------------------------------------

    internal static bool Prefix(dka screen, ref string name, ref b0b initiator, b0b target, List<ble> actors, bool ignoreCombat, bool barkMode, bool face,
        PropertyCollection temp, bool a8, bool ignoreHostility, ref bool result)
    {
        // A copy of another game: conversations are the real game's (Co-op shows the host's in its own window).
        if (Simulation.IsMirror && !Simulation.Applying && !barkMode) { Simulation.Refuses("a conversation (" + name + ")"); result = false; return false; }
        var over = OverrideOf(target);
        if (over != null) name = over;
        name = Resolve(name);
        if (name != null && !barkMode && initiator is c5x && !Party.Allows(PartyNeed.Talk, name, Character.Of(initiator))) { result = false; return false; }
        if (!barkMode) initiator = PartyHooks.TalkerFor(initiator, actors);     // Party.ObjectDialogsAreThePlayers
        if (Dialogs.Starting.Any && name != null && !barkMode)
        {
            var e = new DialogStart { Name = name, With = target == null ? null : Character.Of(target) };
            Dialogs.Starting.Run(h => h(e));
            if (e.Cancelled) { result = false; return false; }
            name = Resolve(e.Name);     // a handler may send it to another dialog
        }
        Action<DialogBuilder> build;
        if (name == null || !defined.TryGetValue(name, out build)) return true;     // the game's own dialog
        azm model;
        try { model = Build(name, build, ActorId(target, actors), ActorId(initiator)); }
        catch (Exception ex) { Log.Warn("dialogs: " + name + " failed to build: " + ex); result = false; return false; }
        result = screen.amv(model, initiator, target, actors, ignoreCombat, barkMode, face, temp, a8, ignoreHostility);
        return false;
    }

    static string ActorId(b0b e)
    {
        var c = e as c5x;
        var actor = c == null ? null : c.GetAspect<j7>();
        return actor == null ? "player" : actor.e9();
    }
    // The other side's actor id: its own talker's, else the actor the conversation was given for it (an object's
    // "interface" actor: Actors, or the game's own for an object's use), else as ActorId(e).
    static string ActorId(b0b e, List<ble> actors)
    {
        var c = e as c5x;
        if (c != null && c.GetAspect<j7>() == null && actors != null)
        {
            var given = actors.FirstOrDefault(a => a != null && ReferenceEquals(a.ActorEntity, e) && !string.IsNullOrEmpty(a.ActorId));
            if (given != null) return given.ActorId;
        }
        return ActorId(e);
    }

    // A fresh model each time (the game changes models after loading them).
    static azm Build(string name, Action<DialogBuilder> build, string npcId, string playerId)
    {
        var b = new DialogBuilder();
        build(b);
        if (b.StartId == null) throw new InvalidOperationException("the dialog has no lines");
        var model = new azm(name);
        var npc = new ax8(npcId); var player = new ax8(playerId);
        model.a().Add(player); model.a().Add(npc);
        model.b(b.CanCancel);
        var start = new a31("Start Element");
        start.PossibleNextSteps.Add(new NodeMaker(b, npc, player, null).Node(b.StartId));
        model.a(start);
        return model;
    }

    // Turns a builder's lines and branches into the game's nodes. external resolves ids the builder doesn't have
    // (a patch's "@..." references to the stock dialog's lines).
    internal sealed class NodeMaker
    {
        readonly DialogBuilder b;
        readonly ax8 npc, player;
        readonly Func<string, d55> external;
        readonly Dictionary<string, d55> made = new Dictionary<string, d55>();
        int index;
        internal NodeMaker(DialogBuilder b, ax8 npc, ax8 player, Func<string, d55> external) { this.b = b; this.npc = npc; this.player = player; this.external = external; }

        internal atr Option(DialogOption o)
        {
            var a = new atr("a" + (index++) + " (" + Guid.NewGuid() + ")");
            a.b(o.Text);
            if (o.When != null) a.CausingCondition = new WorksCondition(o.When);
            if (o.EnabledWhen != null) a.a(new WorksCondition(Condition.Not(o.EnabledWhen)));     // the game's "disabled when"
            if (o.Effects != null) foreach (var e in o.Effects) a.e().Add(new WorksAction(e));
            if (o.GoTo != null) a.PossibleNextSteps.Add(Node(o.GoTo));
            return a;
        }

        internal d55 Node(string id)
        {
            d55 n;
            if (made.TryGetValue(id, out n)) return n;
            object def;
            if (!b.Nodes.TryGetValue(id, out def))
            {
                n = external == null ? null : external(id);
                if (n == null) throw new ArgumentException("no dialog node named " + id);
                return n;
            }
            var line = def as DialogLine;
            if (line != null)
            {
                var q = new ad7(id + " (" + Guid.NewGuid() + ")") { Questioner = npc, Answerer = player };
                q.b(line.Text);
                made[id] = q;     // before its options: they may lead back to it
                foreach (var e in line.Effects) q.e().Add(new WorksAction(e));
                foreach (var o in line.Options) q.PossibleAnswers.Add(Option(o));
                if (line.HasNext && line.NextId != null) q.PossibleNextSteps.Add(Node(line.NextId));
                return q;
            }
            var branch = (DialogBranch)def;
            var j = new a31(id + " (" + Guid.NewGuid() + ")");
            made[id] = j;
            foreach (var c in branch.Cases)
            {
                // A junction per case carries the condition, so a line reached from several places isn't gated.
                var gate = new a31("case (" + Guid.NewGuid() + ")");
                if (c.Key != null) gate.CausingCondition = new WorksCondition(c.Key);
                if (c.Value != null) gate.PossibleNextSteps.Add(Node(c.Value));
                j.PossibleNextSteps.Add(gate);
            }
            return j;
        }
    }
}

// Works' condition and action nodes inside a dialog model (never saved: models aren't).
sealed class WorksCondition : dnh
{
    readonly Func<bq8, bq8, bool> test;
    public WorksCondition(Condition condition) { test = (c, t) => condition.Test(); }
    // A test that also reads the game's own condition (StockOption.HideWhen / GrayWhen combine theirs with it).
    public WorksCondition(Func<bq8, bq8, bool> test) { this.test = test; }
    public override bool cw(bq8 context, bq8 temp)
    {
        try { return test(context, temp); }
        catch (Exception ex) { Log.Warn("dialogs: a condition failed: " + ex.Message); return false; }
    }
}

sealed class WorksAction : esc
{
    readonly Outcome effect;
    public WorksAction(Outcome effect) { this.effect = effect; }
    public override int d5(bq8 context, bq8 temp)
    {
        try { effect.Run(); }
        catch (Exception ex) { Log.Warn("dialogs: an effect failed: " + ex.Message); }
        return 1;
    }
}
}
