// UnderRailWorks: content packs, mods written as data instead of code (the way Cataclysm DDA, RimWorld and Caves of Qud
// take most of their mods). Any mod folder may hold content/*.json; a mod needs no DLL for it. Each file can have:
//   "text":       { "quests/my_quest": "Journal text", "ui/my_key": "..." }
//   "quests":     [ { "id": "my_quest", "group": "South Gate Station", "text": "...", "xp": 50, "oddityXp": 1 } ]
//   "dialogs":    { "talk": { "start": "hello", "nodes": {
//                     "hello":  { "text": "Hi.", "do": [ effects ], "options": [
//                                   { "text": "Bye.", "goto": null },
//                                   { "text": "Pay (10)", "goto": "paid", "if": { "money": 10 }, "do": [ { "takeMoney": 10 } ] } ] },
//                     "paid":   { "text": "Thanks.", "next": null },
//                     "choose": { "branch": [ { "if": { "flag": "met" }, "goto": "again" }, { "goto": "hello" } ] } } } }
//   "placements": [ { "id": "my_npc", "zone": "LU-SouthGateStation-N", "area": "LU-SouthGateStation-N", "x": 14, "y": 21,
//                     "blueprint": "creatures\\generichumans\\foundryworker", "name": "Stranger", "dialog": "talk",
//                     "store": "bigbret", "when": { condition } } ]
//   "items":      [ { "id", "base": stock path, "name", "description", "value", "weight", "icon": png, "stats": {...} } ]
//   "itemEdits":  [ { "path", "name", "value", "critChance", "critDamage", "actionPoints", "minStrength", "armorPenalty",
//                     "damage": [ { "type", "min", "max" } ], "resistances": { "Heat": [threshold, percent] } } ]
//   "stores":     [ { "store", "item", "count", "once" } ]     "loot": [ { "item", "chance", "count", "character", "container" } ]
//   "music":      [ { "replace" | "add": id, "file": ogg } ]   "sounds": [ { "id", "file": wav } ]
//   "recipes":    [ { "id", "name", "category", "result", "count", "known", "slots": [ { "label", "code"|"codes", "skill", "count", "optional" } ] } ]
//   "statuses":   [ { "id", "name", "description", "icon": game icon name or png, "maxStacks", "bonuses": [ { "ability" | "skill" | "stat", "by" } ] } ]
// Conditions (one key each, combinable): flag, atLeast [var, n], equals [var, text], quest + "state"
// (notstarted/active/completed/failed), money n, has item code or path + "count", skill / ability name + "min", level n,
// not {..}, all [..], any [..]. Variable names and quest ids are the pack's mod's own ("met" -> "<mod id>.met", the
// id lower-cased; "<other mod id>.met" another mod's, "game:x" the game's x: ModIds.PackName).
// Effects: setFlag (+ "to"), setInt + "to", addInt + "by", setString + "to", startQuest, completeQuest, failQuest,
// give item code or path + "count", take item code or path + "count", giveMoney n, takeMoney n, xp n, log text, say text (over the
// player), effect status code + "turns".
//   "dialogPatches": { "characters\\bigbret1": { "add": [ { "at": "passed all the tests", "text": "Heard anything odd?",
//                     "goto": "odd", "if": {..}, "do": [..] } ], "nodes": { "odd": { "text": "...", "options": [
//                     { "text": "Anyway...", "goto": "@" } ] } }, "change": [ { "at": "passed all the tests", "option": "Bye",
//                     "hideIf": {..}, "grayIf": {..}, "move": 0, "remove": true } ] } }
//                     ("@": back to the stock line; "@text": a stock line; "change": the game's own options on matching lines)
//   "triggers":   [ { "id": "welcome", "on": "zoneEntered", "zone": "LU-SouthGateStation-N", "firstVisit": true,
//                     "if": { condition }, "do": [ effects ], "once": true } ]
//   Events and their filters: zoneEntered (zone, firstVisit), questChanged (quest, state), levelUp (level: at least),
//   itemAdded (item code), equipped (item code), statusApplied (status code; the player's), characterDied (character:
//   id or name), dialogEnded (dialog), combatStarted, combatEnded, gameLoaded, newGame. "once": only the first time in
//   each game (kept as a variable in the save).
// More conditions: equipped item code, status code (the player has it), zone id, inCombat true/false, expansion
// "Expedition" / "Heavy Duty" (installed and in use).
// Code mods add their own for packs, named "<mod id>.<name>": ContentPack.AddCondition(this, "MyMod.check", args => () => ...)
// and ContentPack.AddEffect(this, "MyMod.effect", args => () => ...), used as { "MyMod.check": ..., other args };
// ContentPack.AddTrigger(this, "MyMod.event", t => ...) for "on": "MyMod.event"; ContentPack.AddSection(this,
// "MyMod.section", s => ...) for a top-level "MyMod.section". Works' own sections and trigger events are registered
// through the same two calls (their names have no '.').
// ContentPack.ParseCondition / ParseEffects build pack conditions and effects from code.
// Checked at load (Warn, with the file and the entry; also on the mod's card and in the main menu's problems): JSON,
// sections, each entry's keys (an unknown key is a warning: a typo used to be ignored), dialogs' and dialog patches'
// node links ("goto", "next", "start"), every condition and effect in them (so item paths in "give" are checked with
// the rest), trigger events and their filters, damage types. A bad entry is left out; the rest of the pack loads.
// Packs load after every mod's code. Everything goes through Works' API, so packs get the same save rules: placed
// characters are never saved, quests and variables stay stock-loadable.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// A condition's or effect's arguments, for ContentPack.AddCondition / AddEffect.
public sealed class PackArgs
{
    internal readonly Dictionary<string, object> Values;
    internal PackArgs(Dictionary<string, object> values) { Values = values; }
    // The condition's or effect's JSON object has this key (any case; the condition's or effect's own key counts too).
    public bool Has(string key) { return Values.ContainsKey(key); }
    // The value as text (numbers and bools converted); fallback when missing or null.
    public string Text(string key, string fallback = null) { object v; return Values.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : fallback; }
    // The value as a number (a JSON number, or text that parses as one); fallback when missing or null. Throws
    // FormatException for any other value (e.g. true, "abc").
    public double Number(string key, double fallback = 0) { object v; return Values.TryGetValue(key, out v) && v != null ? (v is double ? (double)v : double.Parse(Convert.ToString(v, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)) : fallback; }
    // Number cut to an int (towards zero: 2.7 is 2); fallback when missing or null. Throws as Number.
    public int Int(string key, int fallback = 0) { return (int)Number(key, fallback); }
    // The value as parsed JSON, for values that aren't a plain text or number (a condition or effect list to pass to
    // ContentPack.ParseCondition / ParseEffects): a Dictionary<string, object> for an object, a List<object> for a
    // list, a string, a double or a bool; null when missing or null.
    public object Raw(string key) { object v; return Values.TryGetValue(key, out v) ? v : null; }
    // The value as a bool: a JSON bool, or true for a value whose text is "1" or "true" (any case; the number 1 too),
    // anything else false; fallback when missing or null.
    public bool Bool(string key, bool fallback = false) { object v; if (!Values.TryGetValue(key, out v) || v == null) return fallback; return v is bool ? (bool)v : Text(key) == "1" || string.Equals(Text(key), "true", StringComparison.OrdinalIgnoreCase); }
}

// Conditions, effects, trigger events and sections a code mod adds for content packs (mods written as data in
// content/*.json) to use, and parsing pack conditions and effects from code. Works' own conditions, effects, trigger
// events and sections are the built-in ones, named without a '.'; a mod's are named "<mod id>.<name>" (enforced), so
// no later built-in can ever take a mod's name, nor two mods each other's. What a mod adds goes when it is reloaded or
// switched off.
public static class ContentPack
{
    internal static readonly Dictionary<string, Func<PackArgs, Func<bool>>> Conditions = new Dictionary<string, Func<PackArgs, Func<bool>>>(StringComparer.OrdinalIgnoreCase);
    internal static readonly Dictionary<string, Func<PackArgs, Action>> Effects = new Dictionary<string, Func<PackArgs, Action>>(StringComparer.OrdinalIgnoreCase);
    internal static readonly Dictionary<string, Action<PackTrigger>> Triggers = new Dictionary<string, Action<PackTrigger>>(StringComparer.OrdinalIgnoreCase);
    internal static readonly Dictionary<string, Action<PackSection>> Sections = new Dictionary<string, Action<PackSection>>(StringComparer.OrdinalIgnoreCase);
    // key -> its mod, per kind ("condition", "effect", "trigger event", "section"); Works' built-ins are "UnderRailWorks".
    static readonly Dictionary<string, string> owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    const string Works = "UnderRailWorks";
    sealed class Owner : IModOwned
    {
        public void RemoveOwner(string mod)
        {
            lock (owners)
                foreach (var kv in owners.Where(o => string.Equals(o.Value, mod, StringComparison.OrdinalIgnoreCase)).ToList())
                {
                    owners.Remove(kv.Key);
                    var colon = kv.Key.IndexOf(':'); var kind = kv.Key.Substring(0, colon); var key = kv.Key.Substring(colon + 1);
                    if (kind == "condition") Conditions.Remove(key); else if (kind == "effect") Effects.Remove(key);
                    else if (kind == "trigger event") Triggers.Remove(key); else Sections.Remove(key);
                }
        }
    }
    static ContentPack()
    {
        lock (ModScope.Hooks) ModScope.Hooks.Add(new Owner());
        ContentPacks.AddBuiltIns();
    }
    // Registers key for mod in one of the four tables; false (logged) when it's one of Works' built-ins. A mod's key
    // must be "<its id>.<name>": ArgumentException otherwise.
    static bool Claim<T>(string mod, string kind, string key, Dictionary<string, T> table, T value, bool builtInList)
    {
        if (string.IsNullOrEmpty(key)) throw new ArgumentException("a content pack " + kind + " needs a key");
        if (mod != Works && (!key.StartsWith(mod + ".", StringComparison.OrdinalIgnoreCase) || key.Length == mod.Length + 1))
            throw new ArgumentException("a content pack " + kind + " a mod adds is named \"<mod id>.<name>\" (\"" + mod + "." + key + "\", not \"" + key + "\"): Works' own names and other mods' can't meet it");
        string had;
        lock (owners)
        {
            owners.TryGetValue(kind + ":" + key, out had);
            if (builtInList || (had == Works && mod != Works)) { Log.Write("content: " + mod + ": \"" + key + "\" is a built-in " + kind + ": not added (name it after the mod)"); return false; }
            if (had != null && !string.Equals(had, mod, StringComparison.OrdinalIgnoreCase)) Log.Write("content: " + mod + " replaces the " + kind + " " + key + " " + had + " added");
            owners[kind + ":" + key] = mod;
            table[key] = value;
        }
        if (mod != Works) Log.Write("content: " + mod + " adds the " + kind + " " + key);
        return true;
    }

    // A condition packs can use as { "key": ... }: make reads the arguments once (at load) and returns the check.
    // key: "<mod id>.<name>" ("MyMod.reputation"), else ArgumentException.
    public static void AddCondition(WorksMod mod, string key, Func<PackArgs, Func<bool>> make)
    {
        if (mod == null || make == null) throw new ArgumentNullException(mod == null ? "mod" : "make");
        Claim(mod.Id, "condition", key, Conditions, make, Array.Exists(ContentPacks.CondMains, k => k.Equals(key, StringComparison.OrdinalIgnoreCase)));
    }
    // An effect packs can use in "do" lists: make reads the arguments and returns what to do. key: "<mod id>.<name>",
    // else ArgumentException.
    public static void AddEffect(WorksMod mod, string key, Func<PackArgs, Action> make)
    {
        if (mod == null || make == null) throw new ArgumentNullException(mod == null ? "mod" : "make");
        Claim(mod.Id, "effect", key, Effects, make, Array.Exists(ContentPacks.EffectMains, k => k.Equals(key, StringComparison.OrdinalIgnoreCase)));
    }
    // A trigger event packs can use as "on": "key" in their "triggers" section. start runs once per trigger that uses
    // it, while the pack loads: it reads the trigger's filters (trigger.Args, trigger.Matches) and adds a handler for
    // its event, owned by trigger.Mod, that calls trigger.Fire() when they match. Fire checks the trigger's "if" and
    // "once" and runs its "do" effects. Works' own events (zoneEntered, questChanged...) are built this way. key:
    // "<mod id>.<name>", else ArgumentException.
    public static void AddTrigger(WorksMod mod, string key, Action<PackTrigger> start)
    {
        if (mod == null || start == null) throw new ArgumentNullException(mod == null ? "mod" : "start");
        Claim(mod.Id, "trigger event", key, Triggers, start, false);
    }
    // A section packs can have at their file's top level ("key": ...). load runs for each file that has it, after
    // every mod's code has loaded, with its value (section.Value; section.Each / EachNamed go through a list or an
    // object entry by entry, each error reported with the file and entry). Works' own sections (items, quests,
    // dialogs...) are built this way. key: "<mod id>.<name>", else ArgumentException.
    public static void AddSection(WorksMod mod, string key, Action<PackSection> load)
    {
        if (mod == null || load == null) throw new ArgumentNullException(mod == null ? "mod" : "load");
        Claim(mod.Id, "section", key, Sections, load, false);
    }
    internal static void AddSection(string key, Action<PackSection> load) { Claim(Works, "section", key, Sections, load, false); }
    internal static void AddTrigger(string key, Action<PackTrigger> start) { Claim(Works, "trigger event", key, Triggers, start, false); }
    // The keys known now (built-in and mods'), for messages.
    internal static string Known<T>(Dictionary<string, T> table) { lock (owners) return string.Join(", ", table.Keys.ToArray()); }

    // A pack condition (as in "if", "when", "enabledIf") built from code: json is the parsed JSON (an object, as from
    // PackArgs.Raw or a PackSection's Value) or JSON text ("{ \"flag\": \"met\" }"). Throws FormatException for a bad
    // or unknown condition (whatever went wrong reading it), its message starting with where (e.g. "MyMod/quests.json,
    // quest 3") when given. Item paths it names join Works' check of the packs' item paths (made once, when the game's
    // item data is first there), reported under where, else the pack file being loaded, else "code". Variable names
    // and quest ids in it are the mod's own as in a pack ("met" is "<mod id>.met"; docs/ContentPacks.md, "Ids and
    // names"), for the mod whose code is running (its Load, a hook handler, a console command); outside any mod's
    // code, as written. Use it in dialogs, or check it now with Condition.Holds().
    public static Condition ParseCondition(object json, string where)
    {
        return Parsing(where, () => ContentPacks.Cond(json is string ? Json.Parse((string)json) : json));
    }
    // Pack effects (as in "do") built from code: json is a list of effect objects, one effect object, or JSON text of
    // either; null gives none. Run them with each Outcome's Apply(). Throws as ParseCondition.
    public static Outcome[] ParseEffects(object json, string where)
    {
        return Parsing(where, () =>
        {
            var v = json is string ? Json.Parse((string)json) : json;
            if (v == null) return new Outcome[0];
            var one = v as Dictionary<string, object>;
            if (one != null) return new[] { ContentPacks.Effect(one) };
            var list = v as List<object>;
            if (list == null) throw new FormatException("effects must be a list [ { ... } ] or one object { ... }");
            return list.Select(o => { var d = o as Dictionary<string, object>; if (d == null) throw new FormatException("an effect must be an object { ... }"); return ContentPacks.Effect(d); }).ToArray();
        });
    }
    static T Parsing<T>(string where, Func<T> parse)
    {
        // Where item paths it names are noted (CheckReferences): where, else the pack file being loaded, else "code".
        var was = ContentPacks.Where;
        ContentPacks.Where = where ?? was ?? "code";
        try { return parse(); }
        catch (FormatException) when (where == null) { throw; }
        catch (Exception ex) when (ex is FormatException || ex is InvalidCastException || ex is ArgumentException || ex is IndexOutOfRangeException || ex is KeyNotFoundException || ex is NullReferenceException)
        { throw new FormatException(where == null ? ex.Message : where + ": " + ex.Message, ex); }     // (ArgumentOutOfRangeException is an ArgumentException)
        finally { ContentPacks.Where = was; }
    }
}

// One trigger of a content pack using an event added with ContentPack.AddTrigger: its filters and firing it.
public sealed class PackTrigger
{
    readonly Action fire;
    internal PackTrigger(WorksMod mod, string id, string on, PackArgs args, Action fire) { Mod = mod; Id = id; On = on; Args = args; this.fire = fire; }
    // The pack's mod (a stand-in for a pack without code): add the event's handler with it, so it goes with the pack.
    public WorksMod Mod { get; private set; }
    // The trigger's "id"; null when it has none.
    public string Id { get; private set; }
    // Its "on": the event's key as the pack wrote it.
    public string On { get; private set; }
    // The trigger's JSON object (its filters: e.g. "zone", "item").
    public PackArgs Args { get; private set; }
    // True when the trigger has no such filter, or it equals value (any case).
    public bool Matches(string key, string value)
    {
        var want = Args.Text(key);
        return want == null || string.Equals(want, value, StringComparison.OrdinalIgnoreCase);
    }
    // The event happened and the filters matched: checks "once" (only the first time in each game, a variable in the
    // save) and "if", then runs the "do" effects (one failing effect is logged, the others still run).
    public void Fire() { fire(); }
}

// One section of one content pack file, for a loader added with ContentPack.AddSection.
public sealed class PackSection
{
    internal PackSection(WorksMod mod, string key, object value, string where) { Mod = mod; Key = key; Value = value; Where = where; }
    // The pack's mod (a stand-in for a pack without code): pass it to the API calls the section makes, so what it
    // adds is the pack's (and goes with it).
    public WorksMod Mod { get; private set; }
    // The section's key as the file wrote it.
    public string Key { get; private set; }
    // Its value, parsed JSON (as PackArgs.Raw: Dictionary<string, object>, List<object>, string, double, bool or null).
    public object Value { get; private set; }
    // The file, for messages ("MyMod/content/things.json").
    public string Where { get; private set; }
    // How many entries the section loaded (logged per file); Each and EachNamed count theirs; add yours.
    public int Entries { get; set; }
    // Each object of a list section in turn (what: the entry's name in messages, e.g. "quest"). An entry that throws
    // is logged with the file, its number and its "id", and the rest still load; a section that isn't a list is
    // logged. Counts the loaded ones in Entries.
    public void Each(string what, Action<PackArgs> load)
    {
        Entries += ContentPacks.Each(Value, Where, what, d => load(new PackArgs(d)));
    }
    // Each "name": { ... } of an object section in turn; errors and counting as Each.
    public void EachNamed(string what, Action<string, PackArgs> load)
    {
        Entries += ContentPacks.EachNamed(Value, Where, what, (n, d) => load(n, new PackArgs(d)));
    }
}

static class ContentPacks
{
    internal static void Load(ModInfo mod)
    {
        var dir = Path.Combine(mod.Folder, "content");
        if (!Directory.Exists(dir)) return;
        try { LoadFiles(mod, dir); }
        finally { Where = null; }     // outside a pack's load: ContentPack.ParseCondition from code must not note its items under the last file
    }
    static void LoadFiles(ModInfo mod, string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var where = mod.Id + "/content/" + Path.GetFileName(file);
            Where = where;
            Dictionary<string, object> root;
            try { root = Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>; }
            catch (Exception ex) { Problem(where, "not valid JSON: " + ex.Message); continue; }
            if (root == null) { Problem(where, "the file must be a JSON object"); continue; }
            int count = 0;
            foreach (var kv in root)
            {
                Action<PackSection> load;
                if (!ContentPack.Sections.TryGetValue(kv.Key, out load)) { Problem(where, "unknown section \"" + kv.Key + "\" (" + ContentPack.Known(ContentPack.Sections) + ")"); continue; }
                var section = new PackSection(Mod(mod), kv.Key, kv.Value, where);
                var was = ModScope.Current; ModScope.Current = mod.Id;
                try { load(section); }
                catch (Exception ex) { Problem(where, kv.Key + ": " + ex.Message); }
                finally { ModScope.Current = was; Where = where; }
                count += section.Entries;
            }
            Log.Write("content: " + where + ": " + count + " entries");
        }
    }

    // A pack's error: Warn in the log (file, what), and on the mod's card / the main menu's problems (ModProblems).
    internal static void Problem(string where, string what)
    {
        Log.Warn("content: " + where + ": " + what);
        var slash = where == null ? -1 : where.IndexOf('/');
        if (slash > 0) ModProblems.ContentError(where.Substring(0, slash), "content pack " + where.Substring(slash + 1) + ": " + what, false);
    }
    // A pack's warning (the entry still loads): Warn in the log and a note on the mod's card, not in the main menu's
    // problems (ModProblems.ContentWarning).
    internal static void Warning(string where, string what)
    {
        Log.Warn("content: " + where + ": " + what);
        var slash = where == null ? -1 : where.IndexOf('/');
        if (slash > 0) ModProblems.ContentWarning(where.Substring(0, slash), "content pack " + where.Substring(slash + 1) + ": " + what);
    }
    // An entry's keys Works doesn't know: a warning (likely a typo), the entry still loads.
    internal static void Keys(Dictionary<string, object> d, string what, params string[] known)
    {
        if (d == null) return;
        var unknown = d.Keys.Where(k => !known.Any(x => x.Equals(k, StringComparison.OrdinalIgnoreCase))).ToList();
        if (unknown.Count > 0) Warning(Where, what + ": unknown key" + (unknown.Count > 1 ? "s " : " ") + string.Join(", ", unknown.Select(k => "\"" + k + "\"").ToArray()) + " (it takes " + string.Join(", ", known) + ")");
    }

    // Works' own sections and trigger events, registered through ContentPack.AddSection / AddTrigger as a mod's would be.
    internal static void AddBuiltIns()
    {
        ContentPack.AddSection("text", s => s.Entries += LoadText(s.Value as Dictionary<string, object>, s.Mod));
        ContentPack.AddSection("quests", s => s.Each("quest", q => LoadQuest(s.Mod, q.Values)));
        ContentPack.AddSection("dialogs", s => s.EachNamed("dialog", (name, d) => LoadDialog(s.Mod, name, d.Values)));
        ContentPack.AddSection("placements", s => s.Each("placement", p => LoadPlacement(p.Values)));
        ContentPack.AddSection("dialogPatches", s => s.EachNamed("dialog patch", (name, d) => LoadDialogPatch(s.Mod, name, d.Values)));
        ContentPack.AddSection("triggers", s => s.Each("trigger", t => LoadTrigger(s.Mod, t.Values)));
        ContentPack.AddSection("items", s => s.Each("item", i => LoadItem(s.Mod, i.Values)));
        ContentPack.AddSection("itemEdits", s => s.Each("item edit", i => LoadItemEdit(s.Mod, i.Values)));
        ContentPack.AddSection("stores", s => s.Each("store entry", i => LoadStore(s.Mod, i.Values)));
        ContentPack.AddSection("loot", s => s.Each("loot rule", i => LoadLoot(s.Mod, i.Values)));
        ContentPack.AddSection("music", s => s.Each("song", i => LoadMusic(s.Mod, i.Values)));
        ContentPack.AddSection("sounds", s => s.Each("sound", i => LoadSound(s.Mod, i.Values)));
        ContentPack.AddSection("recipes", s => s.Each("recipe", i => LoadRecipe(s.Mod, i.Values)));
        ContentPack.AddSection("statuses", s => s.Each("status", i => LoadStatus(s.Mod, i.Values)));

        ContentPack.AddTrigger("zoneEntered", t =>
        {
            bool? first = t.Args.Has("firstVisit") ? Bool(t.Args.Raw("firstVisit")) : (bool?)null;
            GameEvents.ZoneLoaded.Add(t.Mod, e => { if (t.Matches("zone", e.Zone) && (first == null || first == e.FirstVisit)) t.Fire(); });
        });
        ContentPack.AddTrigger("questChanged", t => { var quest = PackName(t.Args.Text("quest"), t.Mod.Id); Quests.Changed.Add(t.Mod, e => { if ((quest == null || string.Equals(quest, e.Quest, StringComparison.OrdinalIgnoreCase)) && t.Matches("state", e.State.ToString())) t.Fire(); }); });
        ContentPack.AddTrigger("levelUp", t => { int min = Int(t.Args.Values, "level"); Progression.LeveledUp.Add(t.Mod, e => { if (e.Level >= min) t.Fire(); }); });
        ContentPack.AddTrigger("itemAdded", t => Inventory.ItemAdded.Add(t.Mod, e => { if (t.Matches("item", e.Item.Code)) t.Fire(); }));
        ContentPack.AddTrigger("equipped", t => Equipment.Equipped.Add(t.Mod, e => { if (e.Character.IsPlayer && t.Matches("item", e.Item.Code)) t.Fire(); }));
        ContentPack.AddTrigger("statusApplied", t =>
        {
            var want = t.Args.Text("status") == null ? null : StatusRef(t.Args.Text("status"), t.Mod.Id);
            StatusEffects.Applied.Add(t.Mod, s => { if (s.Character != null && s.Character.IsPlayer && (want == null || string.Equals(want(), s.Code, StringComparison.OrdinalIgnoreCase))) t.Fire(); });
        });
        ContentPack.AddTrigger("characterDied", t =>
        {
            var who = new CharacterFilter(t.Args.Text("character"), false, t.Mod.Id + "'s trigger " + (t.Id ?? "characterDied"));
            Combat.Died.Add(t.Mod, e => { if (who.Matches(e.Character)) t.Fire(); });
        });
        ContentPack.AddTrigger("dialogEnded", t => { var dialog = PackDialog(t.Args.Text("dialog"), t.Mod.Id); Dialogs.Ended.Add(t.Mod, e => { if (dialog == null || string.Equals(dialog, e.Name, StringComparison.OrdinalIgnoreCase)) t.Fire(); }); });
        ContentPack.AddTrigger("combatStarted", t => Combat.Started.Add(t.Mod, e => t.Fire()));
        ContentPack.AddTrigger("combatEnded", t => Combat.Ended.Add(t.Mod, e => t.Fire()));
        ContentPack.AddTrigger("gameLoaded", t => GameEvents.GameLoaded.Add(t.Mod, e => t.Fire()));
        ContentPack.AddTrigger("newGame", t => GameEvents.NewGame.Add(t.Mod, e => t.Fire()));
    }

    // Each entry on its own: a bad one is reported (file, which entry) and the rest still load.
    // Item paths the packs name (give, stores, loot, recipe results, new items' bases), checked once every pack and code
    // mod has loaded (CheckReferences): a typo is said at start, with its file, not found out in game.
    internal static string Where;
    static readonly List<KeyValuePair<string, string>> itemRefs = new List<KeyValuePair<string, string>>();
    // An item path for a pack's item: a path as it is (one with '\\' or '/'), a code ("med.bandage") the path of the
    // item with that code (any case; Items.All, so mods' items too); null: no such item.
    static Dictionary<string, string> pathsByCode;
    static string ItemPath(string item)
    {
        if (string.IsNullOrEmpty(item)) return null;
        if (item.IndexOf('\\') >= 0 || item.IndexOf('/') >= 0) { var p = item.Replace('/', '\\'); return Items.Exists(p) ? p : null; }
        string path;
        if (pathsByCode == null || !pathsByCode.TryGetValue(item, out path))
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Items.All()) { var c = Items.Code(p); if (!string.IsNullOrEmpty(c) && !map.ContainsKey(c)) map[c] = p; }
            pathsByCode = map;
            if (!map.TryGetValue(item, out path)) return null;
        }
        return path;
    }
    static string ItemRef(string path) { if (!string.IsNullOrEmpty(path)) itemRefs.Add(new KeyValuePair<string, string>(path, Where ?? "?")); return path; }
    internal static void CheckReferences()
    {
        int bad = 0;
        foreach (var r in itemRefs.Distinct().ToList())
        {
            bool known;
            try { known = ItemPath(r.Key) != null; } catch { continue; }     // can't tell now: not reported
            if (!known) { bad++; Problem(r.Value, "no item \"" + r.Key + "\" (an item path or code, as works.content lists them)"); }
        }
        itemRefs.Clear();
        if (bad > 0) Log.Warn("content: " + bad + " unknown item path(s) (see above)");
    }

    internal static int Each(object list, string where, string what, Action<Dictionary<string, object>> load)
    {
        int n = 0, i = 0;
        if (list != null && !(list is List<object>)) { Problem(where, "the " + what + " section must be a list [ ... ]"); return 0; }
        foreach (var o in (list as List<object>) ?? new List<object>())
        {
            i++;
            var d = o as Dictionary<string, object>;
            object id = null; if (d != null) d.TryGetValue("id", out id);
            try { if (d == null) throw new FormatException("must be an object { ... }"); load(d); n++; }
            catch (Exception ex) { Problem(where, what + " " + i + (id != null ? " (\"" + id + "\")" : "") + ": " + ex.Message); }
        }
        return n;
    }
    internal static int EachNamed(object map, string where, string what, Action<string, Dictionary<string, object>> load)
    {
        int n = 0;
        var d = map as Dictionary<string, object>;
        if (map != null && d == null) { Problem(where, "the " + what + " section must be an object { \"name\": { ... } }"); return 0; }
        foreach (var kv in d ?? new Dictionary<string, object>())
        {
            try { var v = kv.Value as Dictionary<string, object>; if (v == null) throw new FormatException("must be an object { ... }"); load(kv.Key, v); n++; }
            catch (Exception ex) { Problem(where, what + " \"" + kv.Key + "\": " + ex.Message); }
        }
        return n;
    }

    // --- Sections --------------------------------------------------------------------------------------------------

    static int LoadText(Dictionary<string, object> text, WorksMod mod)
    {
        int n = 0;
        foreach (var kv in text ?? new Dictionary<string, object>())
        {
            int slash = kv.Key.IndexOf('/');
            if (slash <= 0) throw new FormatException("text keys are \"category/key\": " + kv.Key);
            var category = kv.Key.Substring(0, slash); var key = kv.Key.Substring(slash + 1);
            if (string.Equals(category, "quests", StringComparison.OrdinalIgnoreCase)) key = PackName(key, mod.Id);     // a quest's journal text: its id as the pack names it
            Text.Set(mod, category, key, Str(kv.Value)); n++;
        }
        return n;
    }

    static void LoadQuest(WorksMod mod, Dictionary<string, object> q)
    {
        Keys(q, "quest", "id", "group", "text", "xp", "oddityXp");
        // Its own ("find_crate" -> "<mod id>.find_crate") or named as another mod's ("Other.find_crate"): PackName.
        Quests.Define(mod.Id, PackName(Req(q, "id"), mod.Id), Opt(q, "group") ?? "", Req(q, "text"), Int(q, "xp"), Int(q, "oddityXp"));
    }

    // A pack's own quest ids and variable names belong to its mod: "met_bob" is stored as "<mod id>.met_bob" (the id
    // lower-cased). "<mod id>.<name>" is another mod's ("OtherMod.met_bob" -> "othermod.met_bob"; installed or not);
    // "game:" names the game's own ("game:global_xpbl_x" -> "global_xpbl_x"); any other dotted name is an error. The
    // game names its variables and quests with letters, digits and '_' only, so neither '.' nor ':' meets one of
    // them. mod: the mod the pack belongs to (null: ModScope.Current, the pack being loaded or the mod whose code
    // parses it; none: as written). The rules are ModIds.PackName.
    internal const string GameMarker = ModIds.GameMarker;
    internal static string PackName(string name, string mod = null) { return ModIds.PackName(name, mod ?? ModScope.Current); }

    // A dialog as a pack names it (a placement's "dialog", the dialogEnded trigger's filter): "game:<path>" the game's;
    // a name with '/' or '\\' as written (a game dialog's path, "characters\\bigbret1", or another mod's full name,
    // "othermod/talk"); a plain name the pack's own mod's dialog ("<mod id>/<name>", Dialogs.Add). Null for null.
    internal static string PackDialog(string name, string mod)
    {
        if (string.IsNullOrEmpty(name)) return name;
        if (name.StartsWith(GameMarker, StringComparison.OrdinalIgnoreCase)) return name.Substring(GameMarker.Length);
        if (name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0 || string.IsNullOrEmpty(mod)) return name;
        return Dialogs.FullName(mod, name);
    }

    static void LoadPlacement(Dictionary<string, object> p)
    {
        Keys(p, "placement", "id", "zone", "area", "x", "y", "blueprint", "name", "dialog", "store", "friendly", "when");
        World.Place(ModScope.Current, new Placement
        {
            Id = Req(p, "id"), Zone = Req(p, "zone"), Area = Opt(p, "area") ?? Req(p, "zone"), X = Int(p, "x"), Y = Int(p, "y"),
            Blueprint = Req(p, "blueprint"), Name = Opt(p, "name"), Dialog = PackDialog(Opt(p, "dialog"), ModScope.Current), Store = Opt(p, "store"),
            Friendly = !p.ContainsKey("friendly") || Bool(p["friendly"]),
            When = p.ContainsKey("when") ? Cond(p["when"]) : null,
        });
    }

    static void LoadDialog(WorksMod mod, string name, Dictionary<string, object> d)
    {
        if (d == null) throw new FormatException("dialog " + name + " must be an object");
        var nodes = d.ContainsKey("nodes") ? d["nodes"] as Dictionary<string, object> : null;
        if (nodes == null || nodes.Count == 0) throw new FormatException("dialog " + name + " has no nodes");
        // Parsed once into a plan; the builder runs it each time the dialog opens (conditions are checked then).
        var start = Opt(d, "start");
        bool cancellable = !d.ContainsKey("cancellable") || Bool(d["cancellable"]);
        Keys(d, "dialog " + name, "start", "nodes", "cancellable");
        CheckNodes("dialog " + name, nodes, false);
        if (start != null && !nodes.ContainsKey(start)) throw new FormatException("dialog " + name + ": \"start\" names no node \"" + start + "\"");
        Dialogs.Add(mod, name, b => InMod(mod.Id, () =>     // built when it opens: its names are still the pack's mod's
        {
            b.Cancellable(cancellable);
            AddNodes(b, nodes);
            if (start != null) b.Start(start);
        }));
    }

    // A dialog's (or a patch's) nodes, at load: their keys, the nodes "goto" / "next" lead to ("@..." for a patch: the
    // game's own lines), and every condition and effect parsed once (errors and unknown item paths now, not when the
    // dialog opens). Throws FormatException for a link to no node; unknown keys are warnings.
    static void CheckNodes(string what, Dictionary<string, object> nodes, bool patch)
    {
        foreach (var kv in nodes)
        {
            var n = kv.Value as Dictionary<string, object>;
            if (n == null) throw new FormatException(what + ": node \"" + kv.Key + "\" must be an object { ... }");
            var at = what + ": node " + kv.Key;
            if (n.ContainsKey("branch"))
            {
                Keys(n, at, "branch");
                var cases = n["branch"] as List<object>;
                if (cases == null) throw new FormatException(at + ": \"branch\" must be a list");
                foreach (var c in cases)
                {
                    var cd = c as Dictionary<string, object>;
                    if (cd == null) throw new FormatException(at + ": each branch case must be an object { \"if\", \"goto\" }");
                    Keys(cd, at + ": branch case", "if", "goto");
                    if (cd.ContainsKey("if")) Cond(cd["if"]);
                    CheckLink(at, nodes, cd, "goto", patch);
                }
                continue;
            }
            Keys(n, at, "text", "do", "options", "next");
            Effects(n);
            CheckLink(at, nodes, n, "next", patch);
            var options = n.ContainsKey("options") ? n["options"] as List<object> : null;
            if (n.ContainsKey("options") && options == null) throw new FormatException(at + ": \"options\" must be a list");
            foreach (var o in options ?? new List<object>())
            {
                var od = o as Dictionary<string, object>;
                if (od == null) throw new FormatException(at + ": each option must be an object { \"text\", \"goto\" }");
                Keys(od, at + ": option", "text", "goto", "if", "enabledIf", "do");
                Req(od, "text");
                if (od.ContainsKey("if")) Cond(od["if"]);
                if (od.ContainsKey("enabledIf")) Cond(od["enabledIf"]);
                Effects(od);
                CheckLink(at, nodes, od, "goto", patch);
            }
        }
    }
    static void CheckLink(string at, Dictionary<string, object> nodes, Dictionary<string, object> d, string key, bool patch)
    {
        if (!d.ContainsKey(key)) return;
        var to = Opt(d, key);
        if (to == null || (patch && to.StartsWith("@", StringComparison.Ordinal))) return;
        if (nodes == null || !nodes.ContainsKey(to)) throw new FormatException(at + ": \"" + key + "\": no node \"" + to + "\"" + (patch ? " (\"@\" goes back to the game's line)" : ""));
    }

    static void AddNodes(DialogBuilder b, Dictionary<string, object> nodes)
    {
        foreach (var kv in nodes)
        {
            var n = kv.Value as Dictionary<string, object>;
            if (n == null) continue;
            if (n.ContainsKey("branch"))
            {
                var br = b.Branch(kv.Key);
                foreach (var c in (n["branch"] as List<object>) ?? new List<object>())
                {
                    var cd = (Dictionary<string, object>)c;
                    if (cd.ContainsKey("if")) br.If(Cond(cd["if"]), Opt(cd, "goto")); else br.Else(Opt(cd, "goto"));
                }
                continue;
            }
            var line = b.Line(kv.Key, Str(n.ContainsKey("text") ? n["text"] : ""), Effects(n));
            foreach (var o in (n.ContainsKey("options") ? n["options"] as List<object> : null) ?? new List<object>())
            {
                var od = (Dictionary<string, object>)o;
                var go = od.ContainsKey("goto") ? Opt(od, "goto") : Dialog.End;
                if (od.ContainsKey("enabledIf")) line.OptionGrayed(Req(od, "text"), go, Cond(od["enabledIf"]), Effects(od));
                else line.Option(Req(od, "text"), go, od.ContainsKey("if") ? Cond(od["if"]) : null, Effects(od));
            }
            if (n.ContainsKey("next")) line.Next(Opt(n, "next"));
        }
    }

    // "dialogPatches": { "characters\\abram": { "add": [ { "at": "line text", "text": "...", "goto": "node" or "@",
    //   "if" / "enabledIf": condition, "do": [effects] } ], "nodes": { lines and branches, as in dialogs },
    //   "change": [ { "at": "line text", "option": "option text", "hideIf": condition, "grayIf": condition,
    //   "move": index, "remove": true } ] } }
    // "change" works on the game's own options (DialogPatch.StockLines, StockOption): on every stock line matching "at"
    // (its node name, any case; only when no line has that name, its text containing it: Dialogs.Pick), every option of
    // its own matching "option" the same way is
    // hidden while hideIf holds, greyed while grayIf holds, moved to index (0 first), or taken off (remove), in that
    // order. Changes run before the "add" options go in, so an index counts the game's options (and earlier mods').
    static void LoadDialogPatch(WorksMod mod, string dialog, Dictionary<string, object> d)
    {
        if (d == null || (!d.ContainsKey("add") && !d.ContainsKey("change"))) throw new FormatException("a dialog patch needs \"add\" or \"change\"");
        var adds = d.ContainsKey("add") ? ((List<object>)d["add"]).Cast<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
        foreach (var a in adds) { Req(a, "at"); Req(a, "text"); }
        var changes = new List<OptionChange>();
        if (d.ContainsKey("change"))
            foreach (var c in ((List<object>)d["change"]).Cast<Dictionary<string, object>>())
            {
                var change = new OptionChange { At = Req(c, "at"), Option = Req(c, "option"), HideIf = c.ContainsKey("hideIf") ? Cond(c["hideIf"]) : null,
                    GrayIf = c.ContainsKey("grayIf") ? Cond(c["grayIf"]) : null, Move = c.ContainsKey("move") ? WholeNum(c["move"]) : (int?)null, Remove = c.ContainsKey("remove") && Bool(c["remove"]) };
                if (change.HideIf == null && change.GrayIf == null && change.Move == null && !change.Remove) throw new FormatException("a change needs \"hideIf\", \"grayIf\", \"move\" or \"remove\"");
                changes.Add(change);
            }
        var nodes = d.ContainsKey("nodes") ? d["nodes"] as Dictionary<string, object> : null;
        Keys(d, "dialog patch " + dialog, "add", "nodes", "change");
        foreach (var a in adds) { Keys(a, "dialog patch " + dialog + ": add", "at", "text", "goto", "if", "enabledIf", "do"); CheckLink("dialog patch " + dialog, nodes, a, "goto", true); if (a.ContainsKey("if")) Cond(a["if"]); if (a.ContainsKey("enabledIf")) Cond(a["enabledIf"]); Effects(a); }
        if (d.ContainsKey("change")) foreach (var c in ((List<object>)d["change"]).Cast<Dictionary<string, object>>()) Keys(c, "dialog patch " + dialog + ": change", "at", "option", "hideIf", "grayIf", "move", "remove");
        if (nodes != null) CheckNodes("dialog patch " + dialog, nodes, true);
        Dialogs.Patch(mod, dialog, p => InMod(mod.Id, () =>
        {
            if (nodes != null) AddNodes(p.Builder, nodes);
            foreach (var c in changes) ChangeOptions(mod, dialog, p, c);
            foreach (var a in adds)
            {
                var go = a.ContainsKey("goto") ? Opt(a, "goto") : Dialog.End;
                if (a.ContainsKey("enabledIf")) p.AddOptionGrayed(Opt(a, "at"), Opt(a, "text"), go, Cond(a["enabledIf"]), Effects(a));
                else p.AddOption(Opt(a, "at"), Opt(a, "text"), go, a.ContainsKey("if") ? Cond(a["if"]) : null, Effects(a));
            }
        }));
    }
    // Runs build with ModScope.Current set to mod: a pack's names (PackName) resolve for it whenever it runs.
    static void InMod(string mod, Action build)
    {
        var was = ModScope.Current; ModScope.Current = mod;
        try { build(); } finally { ModScope.Current = was; }
    }

    sealed class OptionChange { public string At, Option; public Condition HideIf, GrayIf; public int? Move; public bool Remove; }
    // "at" and "option" pick by node name first, by text only when no node has that name (Dialogs.Pick).
    static void ChangeOptions(WorksMod mod, string dialog, DialogPatch p, OptionChange c)
    {
        int n = 0; bool byText;
        var lines = Dialogs.Pick(p.StockLines, l => l.Name, l => l.Text, c.At, out byText);
        if (byText && lines.Count > 0) Dialogs.ToldByText(mod.Id, dialog, c.At, lines.Select(l => l.Name));
        foreach (var line in lines)
        {
            bool optionByText;
            var options = Dialogs.Pick(line.Options, o => o.Name, o => o.Text, c.Option, out optionByText);
            if (optionByText && options.Count > 0) Dialogs.ToldByText(mod.Id, dialog, c.Option, options.Select(o => o.Name));
            foreach (var o in options)
            {
                if (c.HideIf != null) o.HideWhen(c.HideIf);
                if (c.GrayIf != null) o.GrayWhen(c.GrayIf);
                if (c.Move.HasValue) o.Index = c.Move.Value;
                if (c.Remove) o.Remove();
                n++;
            }
        }
        if (n == 0) Log.Write("dialogs: " + mod.Id + "'s patch of " + dialog + " found no option \"" + c.Option + "\" on a line \"" + c.At + "\" to change");
    }

    // A pack's "character" filter (loot rules, the characterDied trigger; docs/ContentPacks.md, "Picking lines and
    // characters"): the game's internal ids first, the shown name only as a fallback. A value with '\\' or '/' is a
    // blueprint path (Character.Blueprint without its guess, any case, "locale\\" optional; one not among the game's blueprints is a
    // warning at load): it matches that blueprint only. Anything else matches the character's template id
    // (Character.Id) or, failing that, its shown name (equal; for loot, containing it): fragile (a game patch renaming
    // it, names shared by many, like "Guard", another language), so the first character it picks by name is logged with
    // its blueprint and id. No value: every character.
    sealed class CharacterFilter
    {
        readonly string want, blueprint, where; readonly bool contains; bool told;
        internal CharacterFilter(string want, bool contains, string where)
        {
            this.want = string.IsNullOrEmpty(want) ? null : want; this.contains = contains; this.where = where;
            if (this.want != null && (want.IndexOf('\\') >= 0 || want.IndexOf('/') >= 0))
            {
                blueprint = Character.NormBlueprint(want);
                try { if (!World.Blueprints.Any(b => Character.NormBlueprint(b) == blueprint)) Warning(Where, where + ": no blueprint \"" + want + "\" (the blueprint paths are in UnderRailWorks-content.txt, works.content)"); }
                catch (Exception ex) { Log.Write("content: couldn't check blueprint " + want + ": " + ex.Message); }
            }
        }
        internal bool Matches(Character c)
        {
            if (want == null) return true;
            if (c == null) return false;
            if (blueprint != null) return c.KnownBlueprint == blueprint;
            if (string.Equals(c.Id, want, StringComparison.OrdinalIgnoreCase)) return true;
            var name = c.Name ?? "";
            bool byName = contains ? name.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0 : string.Equals(name, want, StringComparison.OrdinalIgnoreCase);
            if (byName && !told)
            {
                told = true;
                Log.Write("content: " + where + " picked \"" + name + "\" by its shown name \"" + want + "\" (fragile: renamed by a game patch, shared by others, other languages); its blueprint: "
                    + (c.KnownBlueprint ?? "none recorded") + (string.IsNullOrEmpty(c.Id) ? "" : ", its id: " + c.Id));
            }
            return byName;
        }
    }

    // A WorksMod stand-in for packs without code and for mod.json "entry" mods (ModLoader.CallEntry: their handle and
    // Instance; the APIs take a mod for its id and folder).
    sealed class PackMod : WorksMod { }
    static readonly Dictionary<string, WorksMod> packMods = new Dictionary<string, WorksMod>(StringComparer.OrdinalIgnoreCase);
    internal static WorksMod Mod(ModInfo info)
    {
        if (info.Instance != null) return info.Instance;
        WorksMod m;
        if (!packMods.TryGetValue(info.Id, out m)) packMods[info.Id] = m = new PackMod { Info = info, Log = new ModLog(info.Id) };
        return m;
    }

    // "items": [ { "id": "stim", "base": "consumables\\medicine\\healthhypo", "name": "...", "description": "...",
    //   "value": 300, "weight": 0.2, "icon": "art/stim.png", "stats": { ... as itemEdits } } ]
    static void LoadItem(WorksMod mod, Dictionary<string, object> i)
    {
        Keys(i, "item", "id", "base", "name", "description", "value", "weight", "icon", "stats", "maxStack", "actionPoints", "critChance", "critDamage", "minStrength", "armorPenalty", "damage", "resistances");
        CheckEdit(i); if (i.ContainsKey("stats")) { var st = i["stats"] as Dictionary<string, object>; if (st == null) throw new FormatException("\"stats\" must be an object"); Keys(st, "item stats", EditKeys); CheckEdit(st); }
        var icon = Opt(i, "icon");
        var path = Items.Add(mod, Req(i, "id"), ItemRef(Req(i, "base")), d => { Edit(d, i); if (i.ContainsKey("stats")) Edit(d, (Dictionary<string, object>)i["stats"]); });
        if (icon != null) Icons.SetItemIcon(mod, ModIds.ItemCode(mod.Id, Req(i, "id")), icon);
        Log.Write("content: " + mod.Id + " item " + path);
    }

    // "itemEdits": [ { "path": "weapons\\...", "name": "...", "value": 500, "critChance": 0.1, "damage": [ { "type": "Mechanical", "min": 10, "max": 20 } ],
    //   "resistances": { "Heat": [5, 20] } } ]
    static void LoadItemEdit(WorksMod mod, Dictionary<string, object> i)
    {
        Keys(i, "item edit", new[] { "path" }.Concat(EditKeys).ToArray());
        CheckEdit(i);
        Items.EditDefinition(mod, Req(i, "path"), d => Edit(d, i));
    }
    static readonly string[] EditKeys = { "name", "description", "value", "weight", "maxStack", "actionPoints", "critChance", "critDamage", "minStrength", "armorPenalty", "damage", "resistances" };
    // What Edit will apply, checked at load (Edit itself runs when the game loads the definition): damage types, the
    // shapes of "damage" and "resistances".
    static void CheckEdit(Dictionary<string, object> v)
    {
        if (v.ContainsKey("damage"))
        {
            var list = v["damage"] as List<object>;
            if (list == null) throw new FormatException("\"damage\" must be a list of { \"type\", \"min\", \"max\" }");
            foreach (var x in list)
            {
                var dx = x as Dictionary<string, object>;
                if (dx == null) throw new FormatException("each \"damage\" entry must be an object { \"type\", \"min\", \"max\" }");
                Keys(dx, "damage", "type", "min", "max");
                ItemDefinition.DamageTypeOf(Req(dx, "type"));     // throws for a type that isn't a damage type
            }
        }
        if (v.ContainsKey("resistances"))
        {
            var r = v["resistances"] as Dictionary<string, object>;
            if (r == null) throw new FormatException("\"resistances\" must be an object { \"Heat\": [threshold, percent] }");
            foreach (var kv in r) { ItemDefinition.DamageTypeOf(kv.Key); var a = kv.Value as List<object>; if (a == null || a.Count != 2) throw new FormatException("resistance " + kv.Key + ": [threshold, percent]"); }
        }
    }

    static void Edit(ItemDefinition d, Dictionary<string, object> v)
    {
        if (v.ContainsKey("name")) d.Name = Str(v["name"]);
        if (v.ContainsKey("description")) d.Description = Str(v["description"]);
        if (v.ContainsKey("value")) d.Value = Num(v["value"]);
        if (v.ContainsKey("weight")) d.Weight = Num(v["weight"]);
        if (v.ContainsKey("maxStack")) d.MaxStack = WholeNum(v["maxStack"]);
        if (v.ContainsKey("actionPoints")) d.ActionPoints = WholeNum(v["actionPoints"]);
        if (v.ContainsKey("critChance")) d.CritChance = Num(v["critChance"]);
        if (v.ContainsKey("critDamage")) d.CritDamage = Num(v["critDamage"]);
        if (v.ContainsKey("minStrength")) d.MinStrength = WholeNum(v["minStrength"]);
        if (v.ContainsKey("armorPenalty")) d.ArmorPenalty = Num(v["armorPenalty"]);
        if (v.ContainsKey("damage"))
            d.Damage = ((List<object>)v["damage"]).Cast<Dictionary<string, object>>().Select(x => new DamageRange { Type = Req(x, "type"), Min = Int(x, "min"), Max = Int(x, "max") }).ToList();
        if (v.ContainsKey("resistances"))
            foreach (var kv in (Dictionary<string, object>)v["resistances"]) { var a = (List<object>)kv.Value; d.SetResistance(kv.Key, WholeNum(a[0]), WholeNum(a[1])); }
    }

    // "stores": [ { "store": "bigbret", "item": "path", "count": 3, "once": false } ]
    static void LoadStore(WorksMod mod, Dictionary<string, object> s)
    {
        Keys(s, "store entry", "store", "item", "count", "once");
        var path = ItemRef(Req(s, "item")); int n = Math.Max(1, Int(s, "count"));
        if (s.ContainsKey("once") && Bool(s["once"])) Stores.AddOnce(mod, Req(s, "store"), path, n); else Stores.AddRestock(mod, Req(s, "store"), path, n);
    }

    // "loot": [ { "item": "path", "chance": 0.5, "count": 2, "character": "creatures\\rathound" (a blueprint path; or a
    //   template id, or as a fallback text the shown name contains: CharacterFilter), "container": true } ]
    static void LoadLoot(WorksMod mod, Dictionary<string, object> l)
    {
        Keys(l, "loot rule", "item", "chance", "count", "character", "container");
        var who = new CharacterFilter(Opt(l, "character"), true, mod.Id + "'s loot rule for " + Opt(l, "item")); bool boxes = l.ContainsKey("container") && Bool(l["container"]);
        Loot.Add(mod, r => r.Container != null ? boxes : r.Character != null && who.Matches(r.Character),
            ItemRef(Req(l, "item")), l.ContainsKey("chance") ? Num(l["chance"]) : 1.0, Math.Max(1, Int(l, "count")));
    }

    // "music": [ { "replace": "Junkyard", "file": "music/junk.ogg" } or { "add": "myTrack", "file": "..." } ]
    static void LoadMusic(WorksMod mod, Dictionary<string, object> m)
    {
        Keys(m, "song", "replace", "add", "file");
        if (m.ContainsKey("replace")) Music.Replace(mod, Req(m, "replace"), Req(m, "file")); else Music.Add(mod, Req(m, "add"), Req(m, "file"));
    }

    // "sounds": [ { "id": "Interface.ButtonClick", "file": "sounds/click.wav" } ]
    static void LoadSound(WorksMod mod, Dictionary<string, object> m) { Keys(m, "sound", "id", "file"); Sound.Replace(mod, Req(m, "id"), Req(m, "file")); }

    // "recipes": [ { "id", "name", "category": "Medicine", "result": item path, "count": 1, "known": true,
    //   "slots": [ { "label", "code" | "codes": [...], "skill": 0, "count": 1, "optional": false } ] } ]
    static void LoadRecipe(WorksMod mod, Dictionary<string, object> r)
    {
        Keys(r, "recipe", "id", "name", "category", "result", "count", "known", "slots");
        var slots = r.ContainsKey("slots") ? ((List<object>)r["slots"]).Cast<Dictionary<string, object>>().Select(s =>
        {
            var codes = s.ContainsKey("codes") ? ((List<object>)s["codes"]).Select(Str).ToArray() : new[] { Req(s, "code") };
            var slot = RecipeSlot.AnyOf(Req(s, "label"), codes, Int(s, "skill"), Math.Max(1, Int(s, "count")));
            return s.ContainsKey("optional") && Bool(s["optional"]) ? slot.AsOptional() : slot;
        }).ToArray() : new RecipeSlot[0];
        var recipe = Crafting.AddRecipe(mod, Req(r, "id"), Req(r, "name"), Opt(r, "category") ?? "Devices", ItemRef(Req(r, "result")), slots);
        if (r.ContainsKey("count")) recipe.Count = Math.Max(1, Int(r, "count"));
        if (r.ContainsKey("known")) recipe.KnownByDefault = Bool(r["known"]);
    }

    // "statuses": [ { "id": "focused", "name": "Focused", "description": "...", "icon": "Status.PsiBoost" or "art/focused.png",
    //   "maxStacks": 2, "bonuses": [ { "ability": "Perception", "by": 1 }, { "skill": "Guns", "by": 5 }, { "stat": "carryCapacity", "by": 20 } ] } ]
    // A ModStatus (StatusEffects.Add) of the pack's mod: code "mod:<mod id>:<id>".
    static void LoadStatus(WorksMod mod, Dictionary<string, object> d)
    {
        Keys(d, "status", "id", "name", "description", "icon", "maxStacks", "bonuses");
        var id = ModIds.CheckContentId("status", Req(d, "id"));
        var icon = Req(d, "icon");
        var ext = System.IO.Path.GetExtension(icon).ToLowerInvariant();
        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg") icon = Icons.Add(mod, "status." + id, icon);     // a picture in the mod's folder
        var bonuses = new List<StatBonus>();
        if (d.ContainsKey("bonuses"))
        {
            var list = d["bonuses"] as List<object>;
            if (list == null) throw new FormatException("\"bonuses\" must be a list of { \"ability\" | \"skill\" | \"stat\": name, \"by\": amount }");
            foreach (var x in list) bonuses.Add(Bonus(x as Dictionary<string, object>));
        }
        int stacks = d.ContainsKey("maxStacks") ? WholeNum(d["maxStacks"]) : 1;
        var status = StatusEffects.Add(mod, id, Opt(d, "name") ?? id, Opt(d, "description") ?? "", icon, bonuses.ToArray());
        status.MaxStacks = stacks;
        Log.Write("content: " + mod.Id + " status " + status.Code + " (" + status.Name + ", " + bonuses.Count + " bonus" + (bonuses.Count == 1 ? "" : "es") + ", at most " + status.MaxStacks + " stack" + (status.MaxStacks == 1 ? "" : "s") + ")");
    }

    static readonly string[] AbilityNames = { "Strength", "Dexterity", "Agility", "Constitution", "Perception", "Will", "Intelligence" };
    static readonly Dictionary<string, Func<int, StatBonus>> StatBonuses = new Dictionary<string, Func<int, StatBonus>>(StringComparer.OrdinalIgnoreCase)
    {
        { "evasion", StatBonus.Evasion }, { "dodge", StatBonus.Dodge }, { "fortitude", StatBonus.Fortitude }, { "resolve", StatBonus.Resolve },
        { "initiative", StatBonus.Initiative }, { "detection", StatBonus.Detection }, { "health", StatBonus.Health },
        { "carryCapacity", StatBonus.CarryCapacity }, { "psi", StatBonus.Psi }, { "psiRegeneration", StatBonus.PsiRegeneration },
    };
    // One bonus: { "ability": "Strength" | "skill": "Guns" | "stat": "carryCapacity", "by": 2 } (negative lowers it).
    static StatBonus Bonus(Dictionary<string, object> b)
    {
        if (b == null) throw new FormatException("each bonus must be an object { \"ability\" | \"skill\" | \"stat\": name, \"by\": amount }");
        Keys(b, "bonus", "ability", "skill", "stat", "by");
        var kinds = new[] { "ability", "skill", "stat" }.Where(b.ContainsKey).ToList();
        if (kinds.Count != 1) throw new FormatException("a bonus names one of \"ability\", \"skill\" or \"stat\"");
        if (!b.ContainsKey("by")) throw new FormatException("missing \"by\"");
        int by = WholeNum(b["by"]);
        var name = Req(b, kinds[0]);
        if (kinds[0] == "ability")
        {
            var ability = AbilityNames.FirstOrDefault(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (ability == null) throw new FormatException("unknown ability \"" + name + "\" (" + string.Join(", ", AbilityNames) + ")");
            return StatBonus.Ability(ability, by);
        }
        if (kinds[0] == "skill") return StatBonus.Skill(name, by);     // the game's skill names (Guns, Stealth, Persuasion...)
        Func<int, StatBonus> make;
        if (!StatBonuses.TryGetValue(name, out make)) throw new FormatException("unknown stat \"" + name + "\" (" + string.Join(", ", StatBonuses.Keys.ToArray()) + ")");
        return make(by);
    }

    // A status effect named in a pack ("effect", the "status" condition, the statusApplied trigger's filter): the
    // pack's own by its id ("focused": "mod:<mod id>:focused" once the mod has a status of that id), another mod's as
    // "<mod id>.<id>" (split at the first '.': mod ids have none), a ModStatus's full code ("mod:<mod id>:<id>"; the
    // mod id in any case), else the game's code as written ("agilityBoost"; "game:" in front names the game's even when
    // the mod has a status of that id). Resolved when used, so a status may be defined after the trigger that names it.
    static Func<string> StatusRef(string name, string mod = null)
    {
        if (string.IsNullOrEmpty(name)) return () => name;
        if (name.StartsWith("mod:", StringComparison.OrdinalIgnoreCase))
        {
            int colon = name.IndexOf(':', 4);
            var full = colon < 0 ? name : ModIds.StatusCode(name.Substring(4, colon - 4), name.Substring(colon + 1));
            return () => full;
        }
        if (name.StartsWith(GameMarker, StringComparison.OrdinalIgnoreCase)) { var game = name.Substring(GameMarker.Length); return () => game; }
        int dot = name.IndexOf('.');
        if (dot > 0) { var other = ModIds.StatusCode(name.Substring(0, dot), name.Substring(dot + 1)); return () => other; }
        mod = mod ?? ModScope.Current;
        if (string.IsNullOrEmpty(mod)) return () => name;
        var own = ModIds.StatusCode(mod, name);
        return () => StatusEffects.Exists(own) ? own : name;
    }

    // A trigger: its event's start (ContentPack.AddTrigger; Works' own events are built in the same way) adds the
    // handler, which calls Fire when its filters match.
    static void LoadTrigger(WorksMod mod, Dictionary<string, object> t)
    {
        var on = Req(t, "on");
        Action<PackTrigger> start;
        if (!ContentPack.Triggers.TryGetValue(on, out start)) throw new FormatException("unknown trigger event \"" + on + "\" (" + ContentPack.Known(ContentPack.Triggers) + ")");
        // Works' own events' filters are known; an event a code mod added takes whatever keys it reads.
        string[] filters;
        if (TriggerFilters.TryGetValue(on, out filters)) Keys(t, "trigger " + (Opt(t, "id") ?? on), new[] { "id", "on", "if", "do", "once" }.Concat(filters).ToArray());
        var id = Opt(t, "id");
        if (id != null) ModIds.CheckContentId("trigger", id);
        bool once = t.ContainsKey("once") && Bool(t["once"]);
        if (once && id == null) throw new FormatException("a trigger with \"once\" needs an \"id\"");
        var when = t.ContainsKey("if") ? Cond(t["if"]) : null;
        var effects = Effects(t);
        var onceVar = ModIds.OnceRecord(mod.Id, id);     // a game variable: "works_once:<mod id>:<id>"
        Action fire = () =>
        {
            if (once && Variables.Global.Get(onceVar, false)) return;
            if (when != null && !when.Test()) return;
            if (once) Variables.Global.Set(onceVar, true);
            foreach (var e in effects)
            {
                try { e.Run(); }     // one failing effect doesn't stop the others (nor, after ten, the trigger)
                catch (Exception ex) { Log.Warn("content: " + mod.Id + ": trigger " + (id ?? on) + ": an effect failed: " + ex.Message); }
            }
        };
        start(new PackTrigger(mod, id, on, new PackArgs(t), fire));
    }

    // The filters each of Works' own trigger events reads (an unknown one is a warning: it used to match everything).
    static readonly Dictionary<string, string[]> TriggerFilters = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        { "zoneEntered", new[] { "zone", "firstVisit" } }, { "questChanged", new[] { "quest", "state" } }, { "levelUp", new[] { "level" } },
        { "itemAdded", new[] { "item" } }, { "equipped", new[] { "item" } }, { "statusApplied", new[] { "status" } },
        { "characterDied", new[] { "character" } }, { "dialogEnded", new[] { "dialog" } }, { "combatStarted", new string[0] },
        { "combatEnded", new string[0] }, { "gameLoaded", new string[0] }, { "newGame", new string[0] },
    };

    // --- Conditions and effects ------------------------------------------------------------------------------------

    // One condition or effect per object: { "flag": "a", "money": 5 } is an error (it used to check only the first),
    // and keys that belong to none are reported (a typo was ignored).
    internal static readonly string[] CondMains = { "not", "all", "any", "flag", "atLeast", "equals", "quest", "money", "has", "skill", "ability", "level", "equipped", "status", "zone", "inCombat", "expansion" };
    static readonly string[] CondParams = { "state", "count", "min" };
    internal static readonly string[] EffectMains = { "setFlag", "setInt", "addInt", "setString", "startQuest", "completeQuest", "failQuest", "give", "take", "giveMoney", "takeMoney", "xp", "log", "say", "effect" };
    static readonly string[] EffectParams = { "to", "by", "count", "turns" };
    static void OneKey(Dictionary<string, object> d, string what, string[] mains, string[] parms, ICollection<string> modKeys)
    {
        Func<string, string[], bool> isIn = (k, list) => Array.Exists(list, x => x.Equals(k, StringComparison.OrdinalIgnoreCase));
        var found = d.Keys.Where(k => isIn(k, mains) || modKeys.Contains(k)).ToList();
        if (found.Count > 1) throw new FormatException("one " + what + " per object (" + string.Join(", ", found.ToArray()) + "): put them in a list" + (what == "condition" ? " under \"all\"" : ""));
        if (found.Count == 1 && isIn(found[0], mains))
        {
            var unknown = d.Keys.Where(k => !k.Equals(found[0], StringComparison.OrdinalIgnoreCase) && !isIn(k, parms)).ToList();
            if (unknown.Count > 0) throw new FormatException("\"" + found[0] + "\" doesn't take " + string.Join(", ", unknown.ToArray()));
        }
    }

    internal static Condition Cond(object o)
    {
        var d = o as Dictionary<string, object>;
        if (d == null || d.Count == 0) throw new FormatException("a condition must be an object like { \"flag\": \"name\" }");
        OneKey(d, "condition", CondMains, CondParams, ContentPack.Conditions.Keys);
        if (d.ContainsKey("not")) return Condition.Not(Cond(d["not"]));
        if (d.ContainsKey("all")) return Condition.All(((List<object>)d["all"]).Select(Cond).ToArray());
        if (d.ContainsKey("any")) return Condition.Any(((List<object>)d["any"]).Select(Cond).ToArray());
        if (d.ContainsKey("flag")) { if (d.ContainsKey("state")) throw new FormatException("\"flag\" doesn't take state: { \"not\": { \"flag\": ... } } for a flag that isn't set"); return Condition.Flag(PackName(Str(d["flag"])), true); }
        if (d.ContainsKey("atLeast")) { var a = (List<object>)d["atLeast"]; return Condition.AtLeast(PackName(Str(a[0])), WholeNum(a[1])); }
        if (d.ContainsKey("equals")) { var a = (List<object>)d["equals"]; return Condition.Equals(PackName(Str(a[0])), Str(a[1])); }
        if (d.ContainsKey("quest")) { var id = PackName(Str(d["quest"])); QuestState s; if (!Enum.TryParse(Opt(d, "state") ?? "active", true, out s)) throw new FormatException("quest state: notstarted, active, completed, failed"); return Condition.Quest(id, s); }
        if (d.ContainsKey("money")) { int n = WholeNum(d["money"]); return Condition.Code(() => World.Player != null && World.Player.Inventory.Money >= n); }
        if (d.ContainsKey("has")) { var code = Str(d["has"]); int n = d.ContainsKey("count") ? WholeNum(d["count"]) : 1; return Condition.Code(() => World.Player != null && World.Player.Inventory.Has(code, n, true)); }
        if (d.ContainsKey("skill")) { var s = Str(d["skill"]); int min = WholeNum(d["min"]); return Condition.Code(() => World.Player != null && World.Player.Skill(s) >= min); }
        if (d.ContainsKey("ability")) { var s = Str(d["ability"]); int min = WholeNum(d["min"]); return Condition.Code(() => World.Player != null && World.Player.Ability(s) >= min); }
        if (d.ContainsKey("level")) { int n = WholeNum(d["level"]); return Condition.Code(() => World.Player != null && World.Player.Level >= n); }
        if (d.ContainsKey("equipped")) { var code = Str(d["equipped"]); return Condition.Code(() => World.Player != null && World.Player.Equipment.All.Values.Any(i => string.Equals(i.Code, code, StringComparison.OrdinalIgnoreCase))); }
        if (d.ContainsKey("status")) { var code = StatusRef(Str(d["status"])); return Condition.Code(() => World.Player != null && World.Player.HasStatusEffect(code())); }
        if (d.ContainsKey("zone")) { var zone = Str(d["zone"]); return Condition.Code(() => string.Equals(World.ZoneId, zone, StringComparison.OrdinalIgnoreCase)); }
        if (d.ContainsKey("inCombat")) { bool want = Bool(d["inCombat"]); return Condition.Code(() => Combat.InCombat == want); }
        if (d.ContainsKey("expansion")) { var x = Str(d["expansion"]); return Condition.Code(() => Expansions.Has(x)); }
        foreach (var kv in ContentPack.Conditions) if (d.ContainsKey(kv.Key)) { var check = kv.Value(new PackArgs(d)); return Condition.Code(check); }
        throw new FormatException("unknown condition: " + string.Join(", ", d.Keys));
    }

    // Packs' flags and variables are the game's global variables, by their full names (PackName: a pack's own are
    // "<mod id>.<name>"), so two mods' own never meet. A pack writing another mod's (named with a '.') or the game's
    // ("game:") meets that one's writers: two mods' packs writing one name is logged once as a clash, naming both.
    static readonly Dictionary<string, string> variableWriters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static void NoteVariable(string name)
    {
        var mod = ModScope.Current;
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(mod)) return;
        string had;
        lock (variableWriters)
        {
            if (!variableWriters.TryGetValue(name, out had)) { variableWriters[name] = mod; return; }
            if (had.Split(',').Contains(mod, StringComparer.OrdinalIgnoreCase)) return;
            variableWriters[name] = had + "," + mod;
        }
        Log.Write("clash: game variable " + name + " is set by the content packs of " + had.Replace(",", ", ") + " and " + mod + ": they share it (one of them names it explicitly, as another mod's or the game's)");
    }

    static Outcome[] Effects(Dictionary<string, object> node)
    {
        if (!node.ContainsKey("do")) return new Outcome[0];
        return ((node["do"] as List<object>) ?? new List<object>()).Select(o => Effect((Dictionary<string, object>)o)).ToArray();
    }

    internal static Outcome Effect(Dictionary<string, object> d)
    {
        OneKey(d, "effect", EffectMains, EffectParams, ContentPack.Effects.Keys);
        // No player yet (a newGame trigger runs before the character exists): effects on the player do nothing.
        Func<Character> p = () => World.Player;
        Func<Action<Character>, Outcome> onPlayer = run => Outcome.Code(() => { var pl = p(); if (pl != null) run(pl); });
        if (d.ContainsKey("setFlag")) { var n = PackName(Str(d["setFlag"])); NoteVariable(n); bool v = !d.ContainsKey("to") || Bool(d["to"]); return Outcome.SetFlag(n, v); }
        if (d.ContainsKey("setInt")) { var n = PackName(Str(d["setInt"])); NoteVariable(n); return Outcome.SetInt(n, WholeNum(d["to"])); }
        if (d.ContainsKey("addInt")) { var n = PackName(Str(d["addInt"])); NoteVariable(n); return Outcome.AddInt(n, d.ContainsKey("by") ? WholeNum(d["by"]) : 1); }
        if (d.ContainsKey("setString")) { var n = PackName(Str(d["setString"])); NoteVariable(n); return Outcome.SetString(n, Str(d["to"])); }
        if (d.ContainsKey("startQuest")) return Outcome.StartQuest(PackName(Str(d["startQuest"])));
        if (d.ContainsKey("completeQuest")) return Outcome.CompleteQuest(PackName(Str(d["completeQuest"])));
        if (d.ContainsKey("failQuest")) return Outcome.FailQuest(PackName(Str(d["failQuest"])));
        if (d.ContainsKey("give")) { var item = ItemRef(Str(d["give"])); int n = d.ContainsKey("count") ? WholeNum(d["count"]) : 1; return onPlayer(pl => { var path = ItemPath(item); if (path != null) pl.Inventory.Add(path, n); }); }
        if (d.ContainsKey("take")) { var code = Str(d["take"]); int n = d.ContainsKey("count") ? WholeNum(d["count"]) : 1; return onPlayer(pl => pl.Inventory.Take(code, n)); }
        if (d.ContainsKey("giveMoney")) { int n = WholeNum(d["giveMoney"]); return onPlayer(pl => pl.Inventory.AddMoney(n)); }
        if (d.ContainsKey("takeMoney")) { int n = WholeNum(d["takeMoney"]); return onPlayer(pl => pl.Inventory.TakeMoney(n)); }
        if (d.ContainsKey("xp")) { int n = WholeNum(d["xp"]); return onPlayer(pl => pl.GiveXp(n)); }
        if (d.ContainsKey("log")) return Outcome.Log(Str(d["log"]));
        if (d.ContainsKey("say")) { var t = Str(d["say"]); return Outcome.Code(() => Notify.OverPlayer(t)); }
        if (d.ContainsKey("effect")) { var code = StatusRef(Str(d["effect"])); double turns = d.ContainsKey("turns") ? Num(d["turns"]) : 0; return onPlayer(pl => StatusEffects.Apply(pl, code(), turns)); }
        foreach (var kv in ContentPack.Effects) if (d.ContainsKey(kv.Key)) { var run = kv.Value(new PackArgs(d)); return Outcome.Code(run); }
        throw new FormatException("unknown effect: " + string.Join(", ", d.Keys));
    }

    // --- Values ----------------------------------------------------------------------------------------------------
    static string Str(object o) { return o == null ? null : Convert.ToString(o, CultureInfo.InvariantCulture); }
    // A number (JSON's, or text "1.5"; never a thousands separator), a whole one where one is needed.
    static double Num(object o)
    {
        if (o is double) return (double)o;
        double d;
        if (!double.TryParse(Str(o), NumberStyles.Float, CultureInfo.InvariantCulture, out d) || double.IsNaN(d) || double.IsInfinity(d)) throw new FormatException("\"" + Str(o) + "\" isn't a number");
        return d;
    }
    static int WholeNum(object o) { var d = Num(o); if (d != Math.Floor(d)) throw new FormatException(d.ToString(CultureInfo.InvariantCulture) + " isn't a whole number"); return (int)d; }
    static bool Bool(object o)
    {
        if (o is bool) return (bool)o;
        var t = (Str(o) ?? "").Trim().ToLowerInvariant();
        if (t == "1" || t == "true" || t == "yes" || t == "on") return true;
        if (t == "0" || t == "false" || t == "no" || t == "off") return false;
        throw new FormatException("\"" + Str(o) + "\" isn't true or false");
    }
    static string Opt(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) ? Str(v) : null; }
    static string Req(Dictionary<string, object> d, string k) { var v = Opt(d, k); if (string.IsNullOrEmpty(v)) throw new FormatException("missing \"" + k + "\""); return v; }
    static int Int(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) ? WholeNum(v) : 0; }
}
}
