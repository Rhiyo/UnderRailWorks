// UnderRailWorks: content packs, mods written as data instead of code (the way Cataclysm DDA, RimWorld and Caves of Qud
// take most of their mods). Any mod folder may hold content/*.json; a mod needs no DLL for it. Each file can have:
//   "text":       { "quests/my_quest": "Journal text", "ui/my_key": "..." }
//   "quests":     [ { "id": "my_quest", "group": "South Gate Station", "text": "...", "xp": 50, "oddityXp": 1 } ]
//   "dialogs":    { "my/dialog": { "start": "hello", "nodes": {
//                     "hello":  { "text": "Hi.", "do": [ effects ], "options": [
//                                   { "text": "Bye.", "goto": null },
//                                   { "text": "Pay (10)", "goto": "paid", "if": { "money": 10 }, "do": [ { "takeMoney": 10 } ] } ] },
//                     "paid":   { "text": "Thanks.", "next": null },
//                     "choose": { "branch": [ { "if": { "flag": "met" }, "goto": "again" }, { "goto": "hello" } ] } } } }
//   "placements": [ { "id": "my_npc", "zone": "LU-SouthGateStation-N", "area": "LU-SouthGateStation-N", "x": 14, "y": 21,
//                     "blueprint": "creatures\\generichumans\\foundryworker", "name": "Stranger", "dialog": "my/dialog",
//                     "store": "bigbret", "when": { condition } } ]
//   "items":      [ { "id", "base": stock path, "name", "description", "value", "weight", "icon": png, "stats": {...} } ]
//   "itemEdits":  [ { "path", "name", "value", "critChance", "critDamage", "actionPoints", "minStrength", "armorPenalty",
//                     "damage": [ { "type", "min", "max" } ], "resistances": { "Heat": [threshold, percent] } } ]
//   "stores":     [ { "store", "item", "count", "once" } ]     "loot": [ { "item", "chance", "count", "character", "container" } ]
//   "music":      [ { "replace" | "add": id, "file": ogg } ]   "sounds": [ { "id", "file": wav } ]
//   "recipes":    [ { "id", "name", "category", "result", "count", "known", "slots": [ { "label", "code"|"codes", "skill", "count", "optional" } ] } ]
// Conditions (one key each, combinable): flag (+ "is"), atLeast [var, n], equals [var, text], quest + "is"
// (notstarted/active/completed/failed), money n, has item code + "count", skill / ability name + "min", level n,
// not {..}, all [..], any [..].
// Effects: setFlag (+ "to"), setInt + "to", addInt + "by", setString + "to", startQuest, completeQuest, failQuest,
// give item path + "count", take item code + "count", giveMoney n, takeMoney n, xp n, log text, say text (over the
// player), effect status code + "turns".
//   "dialogPatches": { "characters\\bigbret1": { "add": [ { "at": "passed all the tests", "text": "Heard anything odd?",
//                     "goto": "odd", "if": {..}, "do": [..] } ], "nodes": { "odd": { "text": "...", "options": [
//                     { "text": "Anyway...", "goto": "@" } ] } }, "change": [ { "at": "passed all the tests", "option": "Bye",
//                     "hideIf": {..}, "greyIf": {..}, "move": 0, "remove": true } ] } }
//                     ("@": back to the stock line; "@text": a stock line; "change": the game's own options on matching lines)
//   "triggers":   [ { "id": "welcome", "on": "zoneEntered", "zone": "LU-SouthGateStation-N", "firstVisit": true,
//                     "if": { condition }, "do": [ effects ], "once": true } ]
//   Events and their filters: zoneEntered (zone, firstVisit), questChanged (quest, state), levelUp (level: at least),
//   itemAdded (item code), equipped (item code), statusApplied (status code; the player's), characterDied (character:
//   id or name), dialogEnded (dialog), combatStarted, combatEnded, gameLoaded, newGame. "once": only the first time in
//   each game (kept as a variable in the save).
// More conditions: equipped item code, status code (the player has it), zone id, inCombat true/false, expansion
// "Expedition" / "Heavy Duty" (installed and in use).
// Code mods add their own for packs: ContentPack.AddCondition(this, "myCheck", args => () => ...) and
// ContentPack.AddEffect(this, "myEffect", args => () => ...), used as { "myCheck": ..., other args };
// ContentPack.AddTrigger(this, "myEvent", t => ...) for "on": "myEvent"; ContentPack.AddSection(this, "mySection", s => ...)
// for a top-level "mySection". Works' own sections and trigger events are registered through the same two calls.
// ContentPack.ParseCondition / ParseEffects build pack conditions and effects from code.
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
// events and sections are the built-in ones: a mod can't replace them (name yours after the mod). What a mod adds goes
// when it is reloaded or switched off.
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
    // Registers key for mod in one of the four tables; false (logged) when it's one of Works' built-ins.
    static bool Claim<T>(string mod, string kind, string key, Dictionary<string, T> table, T value, bool builtInList)
    {
        if (string.IsNullOrEmpty(key)) throw new ArgumentException("a content pack " + kind + " needs a key");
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
    // Not a built-in key (Works' own come first, so it would never be reached); another mod's key: replaced, logged.
    public static void AddCondition(WorksMod mod, string key, Func<PackArgs, Func<bool>> make)
    {
        if (mod == null || make == null) throw new ArgumentNullException(mod == null ? "mod" : "make");
        Claim(mod.Id, "condition", key, Conditions, make, Array.Exists(ContentPacks.CondMains, k => k.Equals(key, StringComparison.OrdinalIgnoreCase)));
    }
    // An effect packs can use in "do" lists: make reads the arguments and returns what to do. Not a built-in key;
    // another mod's key: replaced, logged.
    public static void AddEffect(WorksMod mod, string key, Func<PackArgs, Action> make)
    {
        if (mod == null || make == null) throw new ArgumentNullException(mod == null ? "mod" : "make");
        Claim(mod.Id, "effect", key, Effects, make, Array.Exists(ContentPacks.EffectMains, k => k.Equals(key, StringComparison.OrdinalIgnoreCase)));
    }
    // A trigger event packs can use as "on": "key" in their "triggers" section. start runs once per trigger that uses
    // it, while the pack loads: it reads the trigger's filters (trigger.Args, trigger.Matches) and adds a handler for
    // its event, owned by trigger.Mod, that calls trigger.Fire() when they match. Fire checks the trigger's "if" and
    // "once" and runs its "do" effects. Works' own events (zoneEntered, questChanged...) are built this way. Not a
    // built-in key; another mod's key: replaced, logged.
    public static void AddTrigger(WorksMod mod, string key, Action<PackTrigger> start)
    {
        if (mod == null || start == null) throw new ArgumentNullException(mod == null ? "mod" : "start");
        Claim(mod.Id, "trigger event", key, Triggers, start, false);
    }
    // A section packs can have at their file's top level ("key": ...). load runs for each file that has it, after
    // every mod's code has loaded, with its value (section.Value; section.Each / EachNamed go through a list or an
    // object entry by entry, each error reported with the file and entry). Works' own sections (items, quests,
    // dialogs...) are built this way. Not a built-in key; another mod's key: replaced, logged.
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
    // item data is first there), reported under where, else the pack file being loaded, else "code". Use it in
    // dialogs, or check it now with Condition.Holds().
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
            catch (Exception ex) { Log.Warn("content: " + where + ": not valid JSON: " + ex.Message); continue; }
            if (root == null) { Log.Write("content: " + where + ": the file must be a JSON object"); continue; }
            int count = 0;
            foreach (var kv in root)
            {
                Action<PackSection> load;
                if (!ContentPack.Sections.TryGetValue(kv.Key, out load)) { Log.Write("content: " + where + ": unknown section \"" + kv.Key + "\" (" + ContentPack.Known(ContentPack.Sections) + ")"); continue; }
                var section = new PackSection(Mod(mod), kv.Key, kv.Value, where);
                var was = ModScope.Current; ModScope.Current = mod.Id;
                try { load(section); }
                catch (Exception ex) { Log.Warn("content: " + where + ": " + kv.Key + ": " + ex.Message); }
                finally { ModScope.Current = was; Where = where; }
                count += section.Entries;
            }
            Log.Write("content: " + where + ": " + count + " entries");
        }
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

        ContentPack.AddTrigger("zoneEntered", t =>
        {
            bool? first = t.Args.Has("firstVisit") ? Bool(t.Args.Raw("firstVisit")) : (bool?)null;
            GameEvents.ZoneLoaded.Add(t.Mod, (zone, firstVisit) => { if (t.Matches("zone", zone) && (first == null || first == firstVisit)) t.Fire(); });
        });
        ContentPack.AddTrigger("questChanged", t => Quests.Changed.Add(t.Mod, (quest, state) => { if (t.Matches("quest", quest) && t.Matches("state", state.ToString())) t.Fire(); }));
        ContentPack.AddTrigger("levelUp", t => { int min = Int(t.Args.Values, "level"); Progression.LeveledUp.Add(t.Mod, level => { if (level >= min) t.Fire(); }); });
        ContentPack.AddTrigger("itemAdded", t => Inventory.ItemAdded.Add(t.Mod, item => { if (t.Matches("item", item.Code)) t.Fire(); }));
        ContentPack.AddTrigger("equipped", t => Equipment.Equipped.Add(t.Mod, e => { if (e.Character.IsPlayer && t.Matches("item", e.Item.Code)) t.Fire(); }));
        ContentPack.AddTrigger("statusApplied", t => StatusEffects.Applied.Add(t.Mod, s => { if (s.Character != null && s.Character.IsPlayer && t.Matches("status", s.Code)) t.Fire(); }));
        ContentPack.AddTrigger("characterDied", t => Combat.CharacterDied.Add(t.Mod, c =>
        {
            var want = t.Args.Text("character");
            if (want == null || string.Equals(want, c.Key, StringComparison.OrdinalIgnoreCase) || string.Equals(want, c.Name, StringComparison.OrdinalIgnoreCase)) t.Fire();
        }));
        ContentPack.AddTrigger("dialogEnded", t => Dialogs.Ended.Add(t.Mod, d => { if (t.Matches("dialog", d)) t.Fire(); }));
        ContentPack.AddTrigger("combatStarted", t => Combat.Started.Add(t.Mod, t.Fire));
        ContentPack.AddTrigger("combatEnded", t => Combat.Ended.Add(t.Mod, t.Fire));
        ContentPack.AddTrigger("gameLoaded", t => GameEvents.GameLoaded.Add(t.Mod, t.Fire));
        ContentPack.AddTrigger("newGame", t => GameEvents.NewGame.Add(t.Mod, t.Fire));
    }

    // Each entry on its own: a bad one is reported (file, which entry) and the rest still load.
    // Item paths the packs name (give, stores, loot, recipe results, new items' bases), checked once every pack and code
    // mod has loaded (CheckReferences): a typo is said at start, with its file, not found out in game.
    internal static string Where;
    static readonly List<KeyValuePair<string, string>> itemRefs = new List<KeyValuePair<string, string>>();
    static string ItemRef(string path) { if (!string.IsNullOrEmpty(path)) itemRefs.Add(new KeyValuePair<string, string>(path, Where ?? "?")); return path; }
    internal static void CheckReferences()
    {
        int bad = 0;
        foreach (var r in itemRefs.Distinct().ToList())
        {
            bool known;
            try { known = Items.Exists(r.Key); } catch { continue; }     // can't tell now: not reported
            if (!known) { bad++; Log.Write("content: " + r.Value + ": no item \"" + r.Key + "\" (an item path, as works.content lists them)"); }
        }
        itemRefs.Clear();
        if (bad > 0) Log.Write("content: " + bad + " unknown item path(s) (see above)");
    }

    internal static int Each(object list, string where, string what, Action<Dictionary<string, object>> load)
    {
        int n = 0, i = 0;
        if (list != null && !(list is List<object>)) { Log.Write("content: " + where + ": the " + what + " section must be a list [ ... ]"); return 0; }
        foreach (var o in (list as List<object>) ?? new List<object>())
        {
            i++;
            var d = o as Dictionary<string, object>;
            object id = null; if (d != null) d.TryGetValue("id", out id);
            try { if (d == null) throw new FormatException("must be an object { ... }"); load(d); n++; }
            catch (Exception ex) { Log.Warn("content: " + where + ": " + what + " " + i + (id != null ? " (\"" + id + "\")" : "") + ": " + ex.Message); }
        }
        return n;
    }
    internal static int EachNamed(object map, string where, string what, Action<string, Dictionary<string, object>> load)
    {
        int n = 0;
        var d = map as Dictionary<string, object>;
        if (map != null && d == null) { Log.Write("content: " + where + ": the " + what + " section must be an object { \"name\": { ... } }"); return 0; }
        foreach (var kv in d ?? new Dictionary<string, object>())
        {
            try { var v = kv.Value as Dictionary<string, object>; if (v == null) throw new FormatException("must be an object { ... }"); load(kv.Key, v); n++; }
            catch (Exception ex) { Log.Warn("content: " + where + ": " + what + " \"" + kv.Key + "\": " + ex.Message); }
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
            Text.Set(mod, kv.Key.Substring(0, slash), kv.Key.Substring(slash + 1), Str(kv.Value)); n++;
        }
        return n;
    }

    static void LoadQuest(WorksMod mod, Dictionary<string, object> q)
    {
        Quests.Add(mod, Req(q, "id"), Opt(q, "group") ?? "", Req(q, "text"), Int(q, "xp"), Int(q, "oddityXp"));
    }

    static void LoadPlacement(Dictionary<string, object> p)
    {
        World.Place(new Placement
        {
            Id = Req(p, "id"), Zone = Req(p, "zone"), Area = Opt(p, "area") ?? Req(p, "zone"), X = Int(p, "x"), Y = Int(p, "y"),
            Blueprint = Req(p, "blueprint"), Name = Opt(p, "name"), Dialog = Opt(p, "dialog"), Store = Opt(p, "store"),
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
        Dialogs.Add(mod, name, b =>
        {
            b.Cancellable(cancellable);
            AddNodes(b, nodes);
            if (start != null) b.Start(start);
        });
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
                if (od.ContainsKey("enabledIf")) line.OptionGreyed(Req(od, "text"), go, Cond(od["enabledIf"]), Effects(od));
                else line.Option(Req(od, "text"), go, od.ContainsKey("if") ? Cond(od["if"]) : null, Effects(od));
            }
            if (n.ContainsKey("next")) line.Next(Opt(n, "next"));
        }
    }

    // "dialogPatches": { "characters\\abram": { "add": [ { "at": "line text", "text": "...", "goto": "node" or "@",
    //   "if" / "enabledIf": condition, "do": [effects] } ], "nodes": { lines and branches, as in dialogs },
    //   "change": [ { "at": "line text", "option": "option text", "hideIf": condition, "greyIf": condition,
    //   "move": index, "remove": true } ] } }
    // "change" works on the game's own options (DialogPatch.StockLines, StockOption): on every stock line matching "at"
    // (its text contains it, any case, or its node name), every option of its own matching "option" the same way is
    // hidden while hideIf holds, greyed while greyIf holds, moved to index (0 first), or taken off (remove), in that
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
                    GreyIf = c.ContainsKey("greyIf") ? Cond(c["greyIf"]) : null, Move = c.ContainsKey("move") ? WholeNum(c["move"]) : (int?)null, Remove = c.ContainsKey("remove") && Bool(c["remove"]) };
                if (change.HideIf == null && change.GreyIf == null && change.Move == null && !change.Remove) throw new FormatException("a change needs \"hideIf\", \"greyIf\", \"move\" or \"remove\"");
                changes.Add(change);
            }
        var nodes = d.ContainsKey("nodes") ? d["nodes"] as Dictionary<string, object> : null;
        Dialogs.Patch(mod, dialog, p =>
        {
            if (nodes != null) AddNodes(p.Builder, nodes);
            foreach (var c in changes) ChangeOptions(mod, dialog, p, c);
            foreach (var a in adds)
            {
                var go = a.ContainsKey("goto") ? Opt(a, "goto") : Dialog.End;
                if (a.ContainsKey("enabledIf")) p.AddOptionGreyed(Opt(a, "at"), Opt(a, "text"), go, Cond(a["enabledIf"]), Effects(a));
                else p.AddOption(Opt(a, "at"), Opt(a, "text"), go, a.ContainsKey("if") ? Cond(a["if"]) : null, Effects(a));
            }
        });
    }

    sealed class OptionChange { public string At, Option; public Condition HideIf, GreyIf; public int? Move; public bool Remove; }
    static bool Names(string text, string name, string want)
    {
        return (text ?? "").IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0 || string.Equals(name, want, StringComparison.OrdinalIgnoreCase);
    }
    static void ChangeOptions(WorksMod mod, string dialog, DialogPatch p, OptionChange c)
    {
        int n = 0;
        foreach (var line in p.StockLines.Where(l => Names(l.Text, l.Name, c.At)))
            foreach (var o in line.Options.Where(o => Names(o.Text, o.Name, c.Option)))
            {
                if (c.HideIf != null) o.HideWhen(c.HideIf);
                if (c.GreyIf != null) o.GreyWhen(c.GreyIf);
                if (c.Move.HasValue) o.Index = c.Move.Value;
                if (c.Remove) o.Remove();
                n++;
            }
        if (n == 0) Log.Write("dialogs: " + mod.Id + "'s patch of " + dialog + " found no option \"" + c.Option + "\" on a line \"" + c.At + "\" to change");
    }

    // A WorksMod stand-in for packs without code (the APIs take a mod for its id and folder).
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
        var icon = Opt(i, "icon");
        var path = Items.Add(mod, Req(i, "id"), ItemRef(Req(i, "base")), d => { Edit(d, i); if (i.ContainsKey("stats")) Edit(d, (Dictionary<string, object>)i["stats"]); });
        if (icon != null) Icons.SetItemIcon(mod, "works." + mod.Id + "." + Req(i, "id"), icon);
        Log.Write("content: " + mod.Id + " item " + path);
    }

    // "itemEdits": [ { "path": "weapons\\...", "name": "...", "value": 500, "critChance": 0.1, "damage": [ { "type": "Mechanical", "min": 10, "max": 20 } ],
    //   "resistances": { "Heat": [5, 20] } } ]
    static void LoadItemEdit(WorksMod mod, Dictionary<string, object> i) { Items.EditDefinition(mod, Req(i, "path"), d => Edit(d, i)); }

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
        var path = ItemRef(Req(s, "item")); int n = Math.Max(1, Int(s, "count"));
        if (s.ContainsKey("once") && Bool(s["once"])) Stores.AddOnce(mod, Req(s, "store"), path, n); else Stores.AddRestock(mod, Req(s, "store"), path, n);
    }

    // "loot": [ { "item": "path", "chance": 0.5, "count": 2, "character": "Rathound" (name contains), "container": true } ]
    static void LoadLoot(WorksMod mod, Dictionary<string, object> l)
    {
        var who = Opt(l, "character"); bool boxes = l.ContainsKey("container") && Bool(l["container"]);
        Loot.Add(mod, (c, box) => box != null ? boxes : c != null && (who == null || c.Name.IndexOf(who, StringComparison.OrdinalIgnoreCase) >= 0),
            ItemRef(Req(l, "item")), l.ContainsKey("chance") ? Num(l["chance"]) : 1.0, Math.Max(1, Int(l, "count")));
    }

    // "music": [ { "replace": "Junkyard", "file": "music/junk.ogg" } or { "add": "myTrack", "file": "..." } ]
    static void LoadMusic(WorksMod mod, Dictionary<string, object> m)
    {
        if (m.ContainsKey("replace")) Music.Replace(mod, Req(m, "replace"), Req(m, "file")); else Music.Add(mod, Req(m, "add"), Req(m, "file"));
    }

    // "sounds": [ { "id": "Interface.ButtonClick", "file": "sounds/click.wav" } ]
    static void LoadSound(WorksMod mod, Dictionary<string, object> m) { Sound.Replace(mod, Req(m, "id"), Req(m, "file")); }

    // "recipes": [ { "id", "name", "category": "Medicine", "result": item path, "count": 1, "known": true,
    //   "slots": [ { "label", "code" | "codes": [...], "skill": 0, "count": 1, "optional": false } ] } ]
    static void LoadRecipe(WorksMod mod, Dictionary<string, object> r)
    {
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

    // A trigger: its event's start (ContentPack.AddTrigger; Works' own events are built in the same way) adds the
    // handler, which calls Fire when its filters match.
    static void LoadTrigger(WorksMod mod, Dictionary<string, object> t)
    {
        var on = Req(t, "on");
        Action<PackTrigger> start;
        if (!ContentPack.Triggers.TryGetValue(on, out start)) throw new FormatException("unknown trigger event \"" + on + "\" (" + ContentPack.Known(ContentPack.Triggers) + ")");
        var id = Opt(t, "id");
        bool once = t.ContainsKey("once") && Bool(t["once"]);
        if (once && id == null) throw new FormatException("a trigger with \"once\" needs an \"id\"");
        var when = t.ContainsKey("if") ? Cond(t["if"]) : null;
        var effects = Effects(t);
        var onceVar = "cp_" + mod.Id + "_" + id;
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

    // --- Conditions and effects ------------------------------------------------------------------------------------

    // One condition or effect per object: { "flag": "a", "money": 5 } is an error (it used to check only the first),
    // and keys that belong to none are reported (a typo was ignored).
    internal static readonly string[] CondMains = { "not", "all", "any", "flag", "atLeast", "equals", "quest", "money", "has", "skill", "ability", "level", "equipped", "status", "zone", "inCombat", "expansion" };
    static readonly string[] CondParams = { "is", "count", "min" };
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
        if (d.ContainsKey("flag")) { var name = Str(d["flag"]); bool want = !d.ContainsKey("is") || Bool(d["is"]); return Condition.Flag(name, want); }
        if (d.ContainsKey("atLeast")) { var a = (List<object>)d["atLeast"]; return Condition.AtLeast(Str(a[0]), WholeNum(a[1])); }
        if (d.ContainsKey("equals")) { var a = (List<object>)d["equals"]; return Condition.Equals(Str(a[0]), Str(a[1])); }
        if (d.ContainsKey("quest")) { var id = Str(d["quest"]); QuestState s; if (!Enum.TryParse(Opt(d, "is") ?? "active", true, out s)) throw new FormatException("quest state: notstarted, active, completed, failed"); return Condition.Quest(id, s); }
        if (d.ContainsKey("money")) { int n = WholeNum(d["money"]); return Condition.Code(() => World.Player != null && World.Player.Inventory.Money >= n); }
        if (d.ContainsKey("has")) { var code = Str(d["has"]); int n = d.ContainsKey("count") ? WholeNum(d["count"]) : 1; return Condition.Code(() => World.Player != null && World.Player.Inventory.Has(code, n, true)); }
        if (d.ContainsKey("skill")) { var s = Str(d["skill"]); int min = WholeNum(d["min"]); return Condition.Code(() => World.Player != null && World.Player.Skill(s) >= min); }
        if (d.ContainsKey("ability")) { var s = Str(d["ability"]); int min = WholeNum(d["min"]); return Condition.Code(() => World.Player != null && World.Player.Ability(s) >= min); }
        if (d.ContainsKey("level")) { int n = WholeNum(d["level"]); return Condition.Code(() => World.Player != null && World.Player.Level >= n); }
        if (d.ContainsKey("equipped")) { var code = Str(d["equipped"]); return Condition.Code(() => World.Player != null && World.Player.Equipment.All.Values.Any(i => i.Code == code)); }
        if (d.ContainsKey("status")) { var code = Str(d["status"]); return Condition.Code(() => World.Player != null && World.Player.HasStatusEffect(code)); }
        if (d.ContainsKey("zone")) { var zone = Str(d["zone"]); return Condition.Code(() => string.Equals(World.ZoneId, zone, StringComparison.OrdinalIgnoreCase)); }
        if (d.ContainsKey("inCombat")) { bool want = Bool(d["inCombat"]); return Condition.Code(() => Combat.InCombat == want); }
        if (d.ContainsKey("expansion")) { var x = Str(d["expansion"]); return Condition.Code(() => Expansions.Has(x)); }
        foreach (var kv in ContentPack.Conditions) if (d.ContainsKey(kv.Key)) { var check = kv.Value(new PackArgs(d)); return Condition.Code(check); }
        throw new FormatException("unknown condition: " + string.Join(", ", d.Keys));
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
        if (d.ContainsKey("setFlag")) { var n = Str(d["setFlag"]); bool v = !d.ContainsKey("to") || Bool(d["to"]); return Outcome.SetFlag(n, v); }
        if (d.ContainsKey("setInt")) return Outcome.SetInt(Str(d["setInt"]), WholeNum(d["to"]));
        if (d.ContainsKey("addInt")) return Outcome.AddInt(Str(d["addInt"]), d.ContainsKey("by") ? WholeNum(d["by"]) : 1);
        if (d.ContainsKey("setString")) return Outcome.SetString(Str(d["setString"]), Str(d["to"]));
        if (d.ContainsKey("startQuest")) return Outcome.StartQuest(Str(d["startQuest"]));
        if (d.ContainsKey("completeQuest")) return Outcome.CompleteQuest(Str(d["completeQuest"]));
        if (d.ContainsKey("failQuest")) return Outcome.FailQuest(Str(d["failQuest"]));
        if (d.ContainsKey("give")) { var path = ItemRef(Str(d["give"])); int n = d.ContainsKey("count") ? WholeNum(d["count"]) : 1; return onPlayer(pl => pl.Inventory.Add(path, n)); }
        if (d.ContainsKey("take")) { var code = Str(d["take"]); int n = d.ContainsKey("count") ? WholeNum(d["count"]) : 1; return onPlayer(pl => pl.Inventory.Take(code, n)); }
        if (d.ContainsKey("giveMoney")) { int n = WholeNum(d["giveMoney"]); return onPlayer(pl => pl.Inventory.AddMoney(n)); }
        if (d.ContainsKey("takeMoney")) { int n = WholeNum(d["takeMoney"]); return onPlayer(pl => pl.Inventory.TakeMoney(n)); }
        if (d.ContainsKey("xp")) { int n = WholeNum(d["xp"]); return onPlayer(pl => pl.GiveExperience(n)); }
        if (d.ContainsKey("log")) return Outcome.Log(Str(d["log"]));
        if (d.ContainsKey("say")) { var t = Str(d["say"]); return Outcome.Code(() => Notify.OverPlayer(t)); }
        if (d.ContainsKey("effect")) { var code = Str(d["effect"]); double turns = d.ContainsKey("turns") ? Num(d["turns"]) : 0; return onPlayer(pl => StatusEffects.Apply(pl, code, turns)); }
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
