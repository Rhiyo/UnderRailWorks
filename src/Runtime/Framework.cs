// UnderRailWorks: per-save structured data, translations, and APIs between mods.
//
// Save data (as tModLoader's SaveData/LoadData, SMAPI's data API): each mod gets a JSON-like store per game, written
// next to the save as Saves/<save>/UnderRailWorks.json and read back when the save loads. The stock game never reads
// that file, so the save stays loadable without Works; the data of mods that aren't installed is kept and written back.
//   SaveData.Of(this).Set("kills", 12); var k = SaveData.Of(this).Get("kills", 0);
//   SaveData.Of(this).Set("visited", new List<object> { "zoneA", "zoneB" });
//
// Translations (tModLoader's .hjson, SMAPI's i18n folder): Mods/<mod>/i18n/<language>.json, flat "key": "text"
// ({0}, {1} for arguments). The language is the game's (English is "english"; others are their Localization folder
// names); missing keys fall back to english.json, then to the key. WorksMod.T("key", args). Another mod can translate it:
// Mods/<translator>/i18n/<mod id>/<language>.json, or Translations.AddFor from code.
//
// APIs between mods (SMAPI's GetApi, tModLoader's Mod.Call): a mod publishes an object (Mods.Provide) that others get
// by mod id (Mods.Api<T>, by an interface both compile against, or Mods.Call(id, name, args) without a shared DLL),
// and named events (Mods.Event(name)).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Linq;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // A mod's structured data saved with the game (next to the save, never in the game's files).
    public sealed class SaveData
    {
        readonly string mod;     // the section's key in UnderRailWorks.json: the mod id, or "character:<id>" (CharacterData)
        readonly bool readOnly;     // SaveData.Of(string): another mod's section, to read
        SaveData(string mod, bool readOnly) { this.mod = mod; this.readOnly = readOnly; }
        static readonly Dictionary<string, SaveData> stores = new Dictionary<string, SaveData>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, SaveData> views = new Dictionary<string, SaveData>(StringComparer.OrdinalIgnoreCase);
        // The mod's data for the current game (the same object every call; WorksMod.SaveData is the same).
        public static SaveData Of(WorksMod mod) { return Store(mod.Id); }
        // A mod's data for the current game, by its id (installed or not: a save keeps the sections of mods that aren't
        // here), read-only: to read what it saved (IsReadOnly; Set, Remove and Clear throw InvalidOperationException).
        // Only the mod itself writes its section (Of(WorksMod)); ask it through its own API to change something.
        public static SaveData Of(string modId)
        {
            if (string.IsNullOrEmpty(modId)) throw new ArgumentException("no mod id", "modId");
            SaveData s; if (!views.TryGetValue(modId, out s)) views[modId] = s = new SaveData(modId, true); return s;
        }
        // True for a view from SaveData.Of(string): reads only.
        public bool IsReadOnly { get { return readOnly; } }
        void Writing() { if (readOnly) throw new InvalidOperationException("SaveData.Of(\"" + mod + "\") is read-only: only the mod writes its own data"); }
        // The mod's data about the player character: saved with the game like SaveData, and carried into an exported
        // character (a side file next to the .char) and back into the game that imports it.
        public static SaveData CharacterOf(WorksMod mod) { return Store(CharacterFiles.Prefix + mod.Id); }
        static SaveData Store(string key) { SaveData s; if (!stores.TryGetValue(key, out s)) stores[key] = s = new SaveData(key, false); return s; }

        Dictionary<string, object> Section
        {
            get
            {
                object o;
                if (!SaveFiles.Current.TryGetValue(mod, out o) || !(o is Dictionary<string, object>)) SaveFiles.Current[mod] = o = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                return (Dictionary<string, object>)o;
            }
        }

        // A value: string, bool, a number, a List<object> or a Dictionary<string, object> of those (as Json reads them;
        // numbers come back as double), converted to T where it can: numbers to any number type, lists to List<X>,
        // IList<X> or X[], dictionaries to Dictionary<string, X> / IDictionary<string, X>, element by element (so
        // Get<List<string>>("seen") works after a load as before it). Fallback when the key is missing, null, or it
        // can't be converted to T (one element that can't is enough).
        public T Get<T>(string key, T fallback = default(T))
        {
            object v;
            if (!Section.TryGetValue(key, out v) || v == null) return fallback;
            if (v is T) return (T)v;
            object r;
            return ConvertTo(v, typeof(T), out r) ? (T)r : fallback;
        }
        static bool ConvertTo(object v, Type t, out object result)
        {
            result = null;
            if (v == null) return !t.IsValueType || Nullable.GetUnderlyingType(t) != null;
            if (t.IsInstanceOfType(v)) { result = v; return true; }
            var list = v as System.Collections.IList;
            var dict = v as IDictionary<string, object>;
            if (list != null && !(v is string))
            {
                Type e = t.IsArray ? t.GetElementType()
                    : t.IsGenericType && (t.GetGenericTypeDefinition() == typeof(List<>) || t.GetGenericTypeDefinition() == typeof(IList<>)
                        || t.GetGenericTypeDefinition() == typeof(IEnumerable<>) || t.GetGenericTypeDefinition() == typeof(ICollection<>)
                        || t.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)) ? t.GetGenericArguments()[0] : null;
                if (e == null) return false;
                var made = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(e));
                foreach (var x in list) { object c; if (!ConvertTo(x, e, out c)) return false; made.Add(c); }
                if (t.IsArray) { var a = Array.CreateInstance(e, made.Count); made.CopyTo(a, 0); result = a; } else result = made;
                return true;
            }
            if (dict != null)
            {
                if (!t.IsGenericType) return false;
                var g = t.GetGenericTypeDefinition();
                if ((g != typeof(Dictionary<,>) && g != typeof(IDictionary<,>) && g != typeof(IReadOnlyDictionary<,>)) || t.GetGenericArguments()[0] != typeof(string)) return false;
                var e = t.GetGenericArguments()[1];
                var made = (System.Collections.IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), e), StringComparer.OrdinalIgnoreCase);
                foreach (var kv in dict) { object c; if (!ConvertTo(kv.Value, e, out c)) return false; made[kv.Key] = c; }
                result = made;
                return true;
            }
            try { result = Convert.ChangeType(v, Nullable.GetUnderlyingType(t) ?? t, CultureInfo.InvariantCulture); return true; } catch { return false; }
        }
        // The stored value as it is (double for numbers, List<object>, Dictionary<string, object>...); null: missing.
        public object Get(string key) { object v; return Section.TryGetValue(key, out v) ? v : null; }
        // Stores a value under key (replacing any): null, string, bool, a finite number (int, long, uint, short, byte,
        // float, double; not decimal), or lists and string-keyed dictionaries of those. Numbers are kept as double,
        // lists and dictionaries as their JSON copies (later changes to the passed object aren't seen). Throws
        // ArgumentNullException for a null key, ArgumentException for a key starting with "works_" or "newgame." (Works'
        // own keys in the mod's section: SaveData.IsWorksKey) or any other value (saying where in it the bad part is).
        public void Set(string key, object value)
        {
            Writing();
            if (key == null) throw new ArgumentNullException("key");
            if (IsWorksKey(key)) throw new ArgumentException("save data: \"" + key + "\" starts with \"works_\" or \"newgame.\": those keys are Works' own (what it keeps for the mod: new-game options, recipes known, abilities' cooldowns, map markers, custom stats); use another name", "key");
            SetOwn(key, value);
        }
        // Works' own Set: the same, without the reserved-key check (Works keeps its "works_" / "newgame." keys for the mod
        // in the mod's section).
        internal void SetOwn(string key, object value)
        {
            if (key == null) throw new ArgumentNullException("key");
            Check(value, key);
            // Kept in the shape JSON reads it back in (lists as List<object>, numbers as double), so Get answers the same
            // before and after a save is loaded (a typed list read as List<object> came back null in the same session).
            if (value is int || value is long || value is float || value is short || value is byte || value is uint) value = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            else if (value is System.Collections.IEnumerable && !(value is string)) value = Json.Parse(Json.Write(value, false));
            Section[key] = value;
        }
        // Only what JSON can hold, all the way down: a bad value is refused here, where the mod can see it, instead of
        // failing the save's file later. Numbers are doubles (exact up to 2^53: keep larger ones, ids, ticks, as strings).
        static void Check(object v, string where)
        {
            if (v == null || v is string || v is bool) return;
            if (v is double || v is float || v is int || v is long || v is short || v is byte || v is uint)
            {
                double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                if (double.IsNaN(d) || double.IsInfinity(d)) throw new ArgumentException("save data: " + where + " is " + d + " (only finite numbers)");
                return;
            }
            if (v is System.Collections.IDictionary)
            {
                foreach (System.Collections.DictionaryEntry e in (System.Collections.IDictionary)v)
                {
                    if (!(e.Key is string)) throw new ArgumentException("save data: " + where + ": dictionary keys must be strings");
                    Check(e.Value, where + "." + e.Key);
                }
                return;
            }
            if (v is System.Collections.IEnumerable) { int i = 0; foreach (var e in (System.Collections.IEnumerable)v) Check(e, where + "[" + i++ + "]"); return; }
            throw new ArgumentException("save data: " + where + ": holds strings, bools, numbers, lists and dictionaries, not " + v.GetType().Name);
        }
        // The key is stored (even with a null value).
        public bool Has(string key) { return Section.ContainsKey(key); }
        // Removes the key; nothing happens if it isn't there.
        public void Remove(string key) { Writing(); Section.Remove(key); }
        // Every key the mod stored (a copy), without Works' own keys in the section (SaveData.IsWorksKey).
        public IList<string> Keys { get { return Section.Keys.Where(k => !IsWorksKey(k)).ToList(); } }
        // Removes every key the mod stored, e.g. to migrate an older layout. Works' own keys in the section
        // (SaveData.IsWorksKey: new-game options, recipes known, cooldowns, markers, custom stats) stay.
        public void Clear() { Writing(); foreach (var k in Section.Keys.Where(k => !IsWorksKey(k)).ToList()) Section.Remove(k); }
        // Whether key is one Works keeps for the mod in its section ("works_..." or "newgame...", any case): SaveData.Set
        // refuses those, SaveData.Keys and SaveData.Clear leave them out. Get, Has and Remove still take them.
        public static bool IsWorksKey(string key)
        {
            return key != null && (key.StartsWith("works_", StringComparison.OrdinalIgnoreCase) || key.StartsWith("newgame.", StringComparison.OrdinalIgnoreCase));
        }
        // The version of the mod that wrote this data (the save's, as loaded; this version's once the game is saved).
        // Null: none yet, or a save from before Works recorded it. For migrating an older layout when the save loads:
        //   GameEvents.GameLoaded.Add(this, g => { var v = SaveData.WrittenBy; if (v != null && v < new Version(2, 0)) Migrate(); });
        public Version WrittenBy { get { string v; return SaveFiles.Versions.TryGetValue(mod, out v) ? ModInfo.ParseVersion(v) : null; } }
    }

    // Mods' texts in the player's language: the game's language, a mod's text by key (WorksMod.T is built on
    // Translations.Text), and translations of one mod shipped by another.
    public static class Translations
    {
        // The game's language: "english", or its Localization folder name (e.g. "srpski").
        public static string Language { get { var l = ActiveField.GetValue(null) as evo; return l == null || string.IsNullOrEmpty(l.a) ? "english" : l.a.ToLowerInvariant(); } }
        static readonly System.Reflection.FieldInfo ActiveField = typeof(aji).GetField("a");     // aji.a: the active localization (a field/method name clash)

        static readonly Dictionary<string, Dictionary<string, string>> loaded = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);     // file -> its table
        sealed class Added { public string Translator, Mod, Language, File; }
        static readonly List<Added> added = new List<Added>();
        static readonly Dictionary<string, List<string>> sources = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);     // "mod|language" -> files, first asked first
        // Files read again, translators looked up again (works.reload, mods switched).
        internal static void Forget() { lock (loaded) { loaded.Clear(); sources.Clear(); } }
        // A mod reloaded or switched off: the translations it added go.
        internal static void Forget(string translator) { lock (loaded) { added.RemoveAll(x => x.Translator.Equals(translator, StringComparison.OrdinalIgnoreCase)); sources.Clear(); } }
        static readonly HashSet<string> warned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // A mod's text for key in one language, or null when there is none (the low-level way; WorksMod.T is the
        // intent-level one, with its fall-backs). modId: the mod whose text it is, installed or not; language: as
        // Translations.Language names them ("english", the game's Localization folder names). Looked up, the first
        // that has the key wins: files added for the mod with Translations.AddFor (the latest first), then other mods'
        // i18n/<modId>/<language>.json (translation-only mods; the latest in the load order first), then the mod's own
        // i18n/<language>.json. Each file is read once (works.reload reads them again).
        public static string Text(string modId, string language, string key)
        {
            if (string.IsNullOrEmpty(modId) || string.IsNullOrEmpty(language) || key == null) return null;
            foreach (var file in Sources(modId, language))
            {
                var v = Lookup(file, key);
                if (v != null) return v;
            }
            return null;
        }

        // Adds translator's file (a flat JSON "key": "text" table, as i18n/<language>.json; a path relative to the
        // translator's folder) as modId's texts in language: so a mod can translate another (or itself into a language
        // it doesn't ship). Without code, a mod's i18n/<modId>/<language>.json files are found the same way. Its keys
        // win over the translated mod's own file (Translations.Text). Gone when the translator is reloaded or switched
        // off. Throws ArgumentException for an empty modId or language, or a file outside the translator's folder; a
        // missing file is logged.
        public static void AddFor(WorksMod translator, string modId, string language, string file)
        {
            if (translator == null) throw new ArgumentNullException("translator");
            if (string.IsNullOrEmpty(modId)) throw new ArgumentException("no mod id", "modId");
            if (string.IsNullOrEmpty(language)) throw new ArgumentException("no language", "language");
            var path = ModFiles.Resolve(translator, file, "translation of " + modId + " (" + language + ")");
            lock (loaded) { added.Add(new Added { Translator = translator.Id, Mod = modId, Language = language.ToLowerInvariant(), File = path }); sources.Clear(); }
            Log.Write("i18n: " + translator.Id + " translates " + modId + " into " + language + " (" + file + ")");
        }

        static List<string> Sources(string modId, string language)
        {
            var k = modId + "|" + language;
            lock (loaded)
            {
                List<string> list;
                if (sources.TryGetValue(k, out list)) return list;
                list = new List<string>();
                for (int i = added.Count - 1; i >= 0; i--)
                    if (added[i].Mod.Equals(modId, StringComparison.OrdinalIgnoreCase) && added[i].Language.Equals(language, StringComparison.OrdinalIgnoreCase)) list.Add(added[i].File);
                foreach (var m in ModLoader.Mods.Where(m => m.Loaded && !m.Id.Equals(modId, StringComparison.OrdinalIgnoreCase)).OrderByDescending(m => m.LoadIndex))
                {
                    var f = Path.Combine(m.Folder, "i18n", modId, language + ".json");
                    if (File.Exists(f)) list.Add(f);
                }
                var own = ModLoader.Find(modId);
                if (own != null) list.Add(Path.Combine(own.Folder, "i18n", language + ".json"));
                sources[k] = list;
                return list;
            }
        }

        // WorksMod.T: the player's language, else english.json (or en.json), else the key; then the arguments.
        internal static string Get(WorksMod mod, string key, params object[] args)
        {
            string text = Text(mod.Id, Language, key) ?? Text(mod.Id, "english", key) ?? Text(mod.Id, "en", key);
            if (text == null)
            {
                if (warned.Add(mod.Id) && Directory.Exists(Path.Combine(mod.Info.Folder, "i18n")))
                    Log.Write("i18n: " + mod.Id + ": no text for \"" + key + "\" in i18n/" + (Language == "english" ? "" : Language + ".json or i18n/") + "english.json (shown: the key)");
                text = key;
            }
            if (args == null || args.Length == 0) return text;
            try { return string.Format(CultureInfo.InvariantCulture, text, args); } catch (FormatException) { return text; }
        }

        static string Lookup(string file, string key)
        {
            Dictionary<string, string> table;
            lock (loaded)
            {
                if (!loaded.TryGetValue(file, out table))
                {
                    table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    if (File.Exists(file))
                    {
                        try
                        {
                            var d = Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>;
                            if (d != null) foreach (var kv in d) table[kv.Key] = Convert.ToString(kv.Value, CultureInfo.InvariantCulture);
                        }
                        catch (Exception ex) { Log.Warn("i18n: " + file + ": " + ex.Message); }
                    }
                    loaded[file] = table;
                }
            }
            string v;
            return table.TryGetValue(key, out v) ? v : null;
        }
    }

    // Arguments of Mods.Reloaded: the mod whose code was loaded again or switched on.
    public sealed class ReloadedMod
    {
        internal ReloadedMod() { }
        // The mod's id.
        public string Id { get; internal set; }
        // True: switched on from the Mods screen (it wasn't loaded); false: its code was loaded again (hot reload,
        // works.reload).
        public bool SwitchedOn { get; internal set; }
    }

    // Between mods: another mod's API, named events any mod can raise, and comparing mod lists.
    public static class Mods
    {
        static readonly Dictionary<string, object> apis = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Hook<Action<object>>> events = new Dictionary<string, Hook<Action<object>>>(StringComparer.OrdinalIgnoreCase);

        // Is that mod loaded (the same as ModLoader.IsLoaded).
        internal static bool IsLoaded(string id) { return ModLoader.IsLoaded(id); }

        // The id of the mod whose code is running now on this thread: its Load, one of its hook handlers, its console
        // command, the click of a button it made (Ui.Button, Ui.Click), a popup's answer; null while none is (the
        // game's own code, Works' own). For code several mods reach (an API mod's method, a handler of
        // Simulation.Refused) to know for which one it runs. Works' own id ("UnderRailWorks") while Works runs one of
        // its own buttons.
        public static string Current { get { return ModScope.Current; } }

        // Publishes this mod's API object (call in Load). Others get it by the mod's id.
        public static void Provide(WorksMod mod, object api) { apis[mod.Id] = api; }
        // A mod's code was loaded again (hot reload, HotReload=1 / works.reload) or switched on (the main menu's Mods
        // screen): ReloadedMod.Id. A mod that keeps another's API asks Mods.Api again here (the old object belongs to
        // the old code).
        public static readonly Hook<Action<ReloadedMod>> Reloaded = new Hook<Action<ReloadedMod>>("Mods.Reloaded");
        internal static void Forget(string mod) { apis.Remove(mod); }

        // Another mod's API. T is best a public interface in your own mod listing the members you use (same names and
        // types as the other mod's API object): Works makes an object implementing it that forwards to the API, so
        // neither mod references the other's DLL (as SMAPI's GetApi). T may also be the API's own type, when you
        // reference its DLL. Null if the mod isn't loaded, provides none, or the interface doesn't fit (logged once,
        // naming the member). Call from PostLoad or later; after the other mod reloads, ask again.
        public static T Api<T>(string modId) where T : class
        {
            object o;
            if (modId == null || !apis.TryGetValue(modId, out o) || o == null) return null;
            var direct = o as T;
            if (direct != null || !typeof(T).IsInterface) return direct;
            return ApiProxy.For<T>(o, modId);
        }

        // Calls a public method of another mod's API by name, without referencing its DLL (tModLoader's Mod.Call).
        // Returns its result, or null if the mod, its API or the method is missing, no overload takes these arguments
        // (numbers are converted to a number or enum parameter), or the method throws (both logged); null for a void
        // method.
        public static object Call(string modId, string method, params object[] args)
        {
            object o;
            if (modId == null || method == null || !apis.TryGetValue(modId, out o) || o == null) return null;
            args = args ?? new object[0];
            // The overload whose parameters take these arguments (null fits any reference type; a number fits any number or
            // enum parameter, converted), the closest first.
            var candidates = o.GetType().GetMethods().Where(x => x.Name == method && !x.IsGenericMethodDefinition && x.GetParameters().Length == args.Length).ToList();
            var m = candidates.FirstOrDefault(x => x.GetParameters().Select((p, i) => args[i] == null ? !p.ParameterType.IsValueType || Nullable.GetUnderlyingType(p.ParameterType) != null
                    : p.ParameterType.IsInstanceOfType(args[i])).All(ok => ok))
                ?? candidates.FirstOrDefault(x => x.GetParameters().Select((p, i) => args[i] == null ? !p.ParameterType.IsValueType
                    : p.ParameterType.IsInstanceOfType(args[i]) || Numeric(args[i]) && (Numeric(p.ParameterType) || p.ParameterType.IsEnum)).All(ok => ok));
            if (m != null)
            {
                var ps = m.GetParameters(); args = (object[])args.Clone();
                for (int i = 0; i < args.Length; i++)
                    if (args[i] != null && !ps[i].ParameterType.IsInstanceOfType(args[i]))
                        args[i] = ps[i].ParameterType.IsEnum ? Enum.ToObject(ps[i].ParameterType, Convert.ToInt64(args[i], CultureInfo.InvariantCulture))
                            : Convert.ChangeType(args[i], ps[i].ParameterType, CultureInfo.InvariantCulture);
            }
            if (m == null) { Log.Write("mods: " + modId + " has no " + method + " taking (" + string.Join(", ", args.Select(a => a == null ? "null" : a.GetType().Name).ToArray()) + ")"); return null; }
            try { return m.Invoke(o, args); }
            catch (Exception ex) { var inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex; Log.Write("mods: " + modId + "." + method + " failed: " + inner); return null; }
        }

        static bool Numeric(object v) { return v != null && (Numeric(v.GetType()) || v.GetType().IsEnum); }
        static bool Numeric(Type t) { return t == typeof(int) || t == typeof(long) || t == typeof(float) || t == typeof(double) || t == typeof(short) || t == typeof(byte) || t == typeof(uint) || t == typeof(decimal); }

        // A named event any mod can raise and handle (e.g. "Bounties.Completed"; names ignore case), with one object of
        // data. Handle it with Add; raise it with Mods.Raise (the hook's own Run(mod, ...) refuses every mod: none made
        // it).
        public static Hook<Action<object>> Event(string name)
        {
            Hook<Action<object>> h;
            if (!events.TryGetValue(name, out h)) events[name] = h = new Hook<Action<object>>("event " + name);
            return h;
        }
        // Runs every handler of the named event (Event(name)) with data; nothing happens if it has none.
        public static void Raise(string name, object data = null) { var h = Event(name); if (h.Any) h.Run(x => x(data)); }

        // The mods running now, as "id@version" in load order, for comparing with another game (a save's list, another
        // player's): shared = only those every player of a multiplayer game needs (mod.json "multiplayer": "both").
        public static string[] Running(bool shared = false)
        {
            return ModLoader.Mods.Where(m => m.Loaded && (!shared || !m.ClientOnly)).OrderBy(m => m.LoadIndex).Select(m => m.Id + "@" + m.VersionText).ToArray();
        }

        // How the mods "theirs" (Running's form) differ from "mine", as lines for a player: missing here, only here, other
        // versions. Empty: the same mods and versions (order isn't compared).
        public static string[] Differences(IEnumerable<string> theirs, IEnumerable<string> mine, string theirName = "they have", string myName = "you have")
        {
            Func<IEnumerable<string>, Dictionary<string, string>> parse = l => (l ?? new string[0]).Where(x => !string.IsNullOrEmpty(x))
                .Select(x => { int at = x.LastIndexOf('@'); return at < 0 ? new[] { x, "" } : new[] { x.Substring(0, at), x.Substring(at + 1) }; })
                .GroupBy(p => p[0], StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First()[1], StringComparer.OrdinalIgnoreCase);
            var a = parse(theirs); var b = parse(mine);
            Func<string, string> name = id => { var m = ModLoader.Find(id); return m == null ? id : m.Name; };
            var lines = new List<string>();
            var missing = a.Keys.Where(k => !b.ContainsKey(k)).OrderBy(k => k).ToList();
            var extra = b.Keys.Where(k => !a.ContainsKey(k)).OrderBy(k => k).ToList();
            var other = a.Keys.Where(k => b.ContainsKey(k) && !LoadWarning.SameVersion(a[k], b[k])).OrderBy(k => k).ToList();
            if (missing.Count > 0) lines.Add("only " + theirName + ": " + string.Join(", ", missing.Select(k => name(k) + " " + a[k]).ToArray()));
            if (extra.Count > 0) lines.Add("only " + myName + ": " + string.Join(", ", extra.Select(k => name(k) + " " + b[k]).ToArray()));
            if (other.Count > 0) lines.Add("other versions: " + string.Join(", ", other.Select(k => name(k) + " " + a[k] + " / " + b[k]).ToArray()));
            return lines.ToArray();
        }

        // On the main menu: this game's mods made like another player's (e.g. joining their game). theirs: Running(true)'s
        // form ("id@version", the mods that must match). Each of them switched on when it's here at that version; each
        // mod running here that isn't in theirs (by id) and isn't "multiplayer": "client" switched off; "client" mods
        // stay as they are. A mod here at another version is left as it is and listed as missing. Before anything
        // changes, the current set is saved as the profile backupProfile unless that profile already exists (so matching
        // twice keeps the player's own set; null: no backup); it doesn't become ModLoader.CurrentProfile.
        // RestoreProfile switches back to it. In a game nothing changes (Failed says why). Built on
        // ModLoader.SaveProfile / SwitchOff / SwitchOn (mods switched with another because of a requirement are listed
        // too).
        public static ModMatch Match(IEnumerable<string> theirs, string backupProfile)
        {
            var r = new ModMatch();
            if (Hud.Exists) { r.failed.Add("mods are switched on and off from the main menu"); return r; }
            var want = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var x in theirs ?? new string[0])
            {
                if (string.IsNullOrEmpty(x)) continue;
                int at = x.LastIndexOf('@');
                want[at < 0 ? x : x.Substring(0, at)] = at < 0 ? "" : x.Substring(at + 1);
            }
            if (backupProfile != null && !ModLoader.HasProfile(backupProfile)) ModLoader.SaveProfileAside(backupProfile);     // not "In use": the matched set is
            foreach (var m in ModLoader.Mods.Where(m => m.Loaded && !m.ClientOnly && !want.ContainsKey(m.Id)).ToList())
            {
                if (!m.Loaded) continue;     // went with a mod switched off before it
                var also = new List<string>();
                var e = ModLoader.SwitchOff(m.Id, also);
                if (e != null) r.failed.Add(m.Name + ": " + e); else r.off.Add(m.Name);
                foreach (var x in also) r.off.Add(ModLoader.Find(x).Name);
            }
            foreach (var kv in want)
            {
                var m = ModLoader.Find(kv.Key);
                if (m == null || (kv.Value.Length > 0 && !LoadWarning.SameVersion(m.VersionText, kv.Value))) { r.missing.Add(kv.Key + "@" + kv.Value); continue; }
                if (m.Loaded) continue;
                var also = new List<string>();
                var e = ModLoader.SwitchOn(m.Id, also);
                foreach (var x in also) r.on.Add(ModLoader.Find(x).Name);
                if (e != null) r.failed.Add(m.Name + ": " + e); else r.on.Add(m.Name);
            }
            Log.Write("mods: matched another player's mods: on " + string.Join(", ", r.on.ToArray()) + "; off " + string.Join(", ", r.off.ToArray()) + "; missing " + string.Join(", ", r.missing.ToArray()) + (r.failed.Count > 0 ? "; failed " + string.Join("; ", r.failed.ToArray()) : ""));
            return r;
        }

        // On the main menu: going back after Match: the profile applied (ModLoader.ApplyProfile: each mod it names
        // switched on or off as it says, then its order) and, when every switch was made, deleted (ModLoader.DeleteProfile).
        // False: in a game, no such profile, or a mod couldn't switch (the profile is kept then).
        public static bool RestoreProfile(string name)
        {
            if (Hud.Exists || !ModLoader.HasProfile(name)) return false;
            var failed = ModLoader.ApplyProfile(name);
            if (failed == null) ModLoader.DeleteProfile(name);
            Log.Write("mods: profile " + name + " restored" + (failed == null ? "" : " (some mods couldn't switch)"));
            return failed == null;
        }
    }

    // What Mods.Match did: mods switched on and off (names), mods missing here ("id@version": not installed, or another
    // version), and mods that couldn't switch ("Name: why"). Matched: nothing missing or failed.
    public sealed class ModMatch
    {
        internal ModMatch() { }
        internal readonly List<string> on = new List<string>(), off = new List<string>(), missing = new List<string>(), failed = new List<string>();
        // Names of the mods Match switched on.
        public IList<string> SwitchedOn { get { return on.AsReadOnly(); } }
        // Names of the mods Match switched off (running here, not in their list, not "client" mods).
        public IList<string> SwitchedOff { get { return off.AsReadOnly(); } }
        // Their mods not installed here, or here at another version, as "id@version" (left as they are).
        public IList<string> Missing { get { return missing.AsReadOnly(); } }
        // Mods that couldn't switch, as "Name: why"; also one line when called in a game (only from the main menu).
        public IList<string> Failed { get { return failed.AsReadOnly(); } }
        // True when nothing is missing and nothing failed: this player's mods now match theirs.
        public bool Matched { get { return missing.Count == 0 && failed.Count == 0; } }
    }

    // A mod's main class: derive from it once per mod DLL; Works creates it and gives it its info, log, settings and
    // save data.
    public abstract partial class WorksMod
    {
        // This mod's text in the player's language (i18n/<language>.json, or a translation another mod added), else
        // English, else the key itself; args fill {0}, {1}... The intent-level way, built on Translations.Text.
        public string T(string key, params object[] args) { return Translations.Get(this, key, args); }
        // This mod's structured data for the current game.
        public SaveData SaveData { get { return SaveData.Of(this); } }
        // This mod's data about the player character: saved with the game, carried into exported characters and imports.
        public SaveData CharacterData { get { return SaveData.CharacterOf(this); } }
    }
}

namespace UnderRailWorks.Internal
{
    static class SaveFiles
    {
        internal const string FileName = "UnderRailWorks.json";
        internal static Dictionary<string, object> Current = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        internal static string Folder(string save) { try { return d5x.d(save); } catch { return null; } }

        // Section key -> the version of the mod that wrote it ("versions" in the file).
        internal static Dictionary<string, string> Versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // The loaded save's whole file as read (null: a new game, none, or unreadable): Save writes it back with Works'
        // own keys replaced, so what a later Works added stays (SideFile).
        internal static Dictionary<string, object> Root;
        // The keys of the file Works writes; any other is a later Works' and kept as read.
        internal static readonly string[] OwnKeys = { "format", "works", "mods", "versions", "running", "zone", "token" };

        // A copy of the file is also kept inside the save itself, as one game variable: the stock game deletes a save's
        // folder (and with it this file) when it saves over it, but keeps and re-saves the game's variables. So after
        // playing without Works, a save still has its mods' data as of its last save with Works (as SMAPI keeps mod data
        // inside Stardew Valley's save, not beside it). The file stays the main copy; the copy is used when the file is
        // missing or unreadable. "token" (new at each save) tells whether the two are from the same save.
        internal const string BackupVariable = "works_data";
        // Larger copies aren't kept (the file still is): the variable is written into every save.
        const int BackupLimit = 4 * 1024 * 1024;
        static string Token = "";

        // Into the game's variables just before global.dat is written (Saves.GlobalWriting).
        internal static void Embed(string save)
        {
            Token = Guid.NewGuid().ToString("N").Substring(0, 16);
            var root = Build(save);
            if (root == null) { Variables.Global.Remove(BackupVariable); return; }
            var text = Json.Write(root);
            if (text.Length > BackupLimit) { Variables.Global.Remove(BackupVariable); Log.Warn("saves: mod data is " + text.Length / 1024 + " KB: no copy kept inside the save (only " + FileName + ")"); return; }
            Variables.Global.Set(BackupVariable, text);
        }

        // After the game's files were read (Saves.LoadFinished, before anything uses the mods' data): the copy inside the
        // save, when the file was missing or unreadable.
        internal static void Recover(string save)
        {
            var text = Variables.Global.Get<string>(BackupVariable, null);
            if (string.IsNullOrEmpty(text)) return;
            Dictionary<string, object> d;
            try { d = Json.Parse(text) as Dictionary<string, object>; }
            catch (Exception ex) { Log.Warn("saves: the copy of the mods' data inside " + save + " can't be read: " + ex.Message); return; }
            if (d == null) return;
            object token, mine;
            if (Root != null)
            {
                if (Root.TryGetValue("token", out mine) && d.TryGetValue("token", out token) && !Equals(Convert.ToString(mine, CultureInfo.InvariantCulture), Convert.ToString(token, CultureInfo.InvariantCulture)))
                    Log.Warn("saves: " + save + ": " + FileName + " and the copy inside the save are from different saves; the file is used");
                return;
            }
            object v;
            if (d.TryGetValue("mods", out v) && v is Dictionary<string, object>)
                foreach (var kv in (Dictionary<string, object>)v) Current[kv.Key] = kv.Value;
            if (d.TryGetValue("versions", out v) && v is Dictionary<string, object>)
                foreach (var kv in (Dictionary<string, object>)v) Versions[kv.Key] = Convert.ToString(kv.Value, CultureInfo.InvariantCulture);
            Root = d;
            if (Current.Count == 0) return;
            Log.Write("saves: " + save + ": its UnderRailWorks.json is missing or unreadable (saved without UnderRailWorks, or the file removed): mod data for " + Current.Count + " mods restored from the copy inside the save");
            Notify.Log("UnderRailWorks: this save's mod data file was missing or unreadable (last saved without Works?). Mods' data was restored as it was at its last save with Works.");
        }
        // The file format this Works writes.
        internal const double Format = 1;

        internal static void NewGame() { Current = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase); Versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); Root = null; }

        internal static void Load(string save)
        {
            Current = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            Versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Root = null;
            var dir = Folder(save);
            var file = dir == null ? null : Path.Combine(dir, FileName);
            if (file == null || !File.Exists(file)) return;
            try
            {
                var d = Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>;
                if (d != null && d.ContainsKey("mods") && d["mods"] is Dictionary<string, object>)
                    foreach (var kv in (Dictionary<string, object>)d["mods"]) Current[kv.Key] = kv.Value;
                if (d != null && d.ContainsKey("versions") && d["versions"] is Dictionary<string, object>)
                    foreach (var kv in (Dictionary<string, object>)d["versions"]) Versions[kv.Key] = Convert.ToString(kv.Value, CultureInfo.InvariantCulture);
                Root = d;
                double format = SideFile.FormatOf(d);
                if (format > Format) Log.Warn("saves: " + save + ": mod data written by a newer UnderRailWorks (format " + format + "); read as well as this version can, and what it added is kept when saving");
                Log.Write("saves: mod data for " + Current.Count + " mods from " + save);
            }
            catch (Exception ex)
            {
                // Unreadable (cut short by a crash, edited by hand): kept aside, so the next save doesn't quietly replace
                // the only copy of the mods' data.
                string kept = file + ".bad";
                try { UnderRailWorks.Internal.FileRetry.MoveOver(file, kept); } catch { kept = "(couldn't move it)"; }
                Current.Clear(); Versions.Clear();
                Log.Error("saves: " + file + " can't be read (" + ex.Message + "): the mods' data of this save is missing; the file was kept as " + kept);
                Notify.Log("UnderRailWorks: this save's mod data couldn't be read (details in UnderRailWorks.log).");
            }
        }

        // One mod's section of a save on disk (null: none).
    internal static object Section(string save, string key)
    {
        var dir = Folder(save);
        var file = dir == null ? null : Path.Combine(dir, FileName);
        if (file == null || !File.Exists(file)) return null;
        try
        {
            var d = Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>;
            object mods, v;
            if (d == null || !d.TryGetValue("mods", out mods) || !(mods is Dictionary<string, object>)) return null;
            foreach (var kv in (Dictionary<string, object>)mods) if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            return null;
        }
        catch (Exception ex) { Log.Warn("saves: " + file + ": " + ex.Message); return null; }
    }

    // What a save on disk says about its mods: the mods running when it was saved (null: saved before Works kept that
    // list, or not with Works), and the mods that left data in it (section key -> version).
    // ZoneMod / ZoneModName / Zone / ZoneName: the zone the save was made in, when a mod added it (null: a game zone,
    // or saved before Works kept it).
    internal sealed class SaveMods { internal List<string> Running; internal Dictionary<string, string> WithData = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); internal string Zone, ZoneName, ZoneMod, ZoneModName; }
    internal static SaveMods Read(string save)
    {
        var r = new SaveMods();
        var dir = Folder(save);
        var file = dir == null ? null : Path.Combine(dir, FileName);
        if (file == null || !File.Exists(file)) return r;
        try
        {
            var d = Json.Parse(File.ReadAllText(file)) as Dictionary<string, object>;
            if (d == null) return r;
            object v;
            if (d.TryGetValue("running", out v) && v is List<object>) r.Running = ((List<object>)v).Where(x => x != null).Select(x => x.ToString()).ToList();
            var zone = d.TryGetValue("zone", out v) ? v as Dictionary<string, object> : null;
            if (zone != null)
            {
                Func<string, string> text = k => { object x; return zone.TryGetValue(k, out x) && x != null ? x.ToString() : null; };
                r.Zone = text("id"); r.ZoneName = text("name"); r.ZoneMod = text("mod"); r.ZoneModName = text("modName");
                if (r.Zone == null || r.ZoneMod == null) r.Zone = r.ZoneMod = null;
            }
            var versions = d.TryGetValue("versions", out v) ? v as Dictionary<string, object> : null;
            if (d.TryGetValue("mods", out v) && v is Dictionary<string, object>)
                foreach (var key in ((Dictionary<string, object>)v).Keys)
                {
                    var id = key.StartsWith(CharacterFiles.Prefix, StringComparison.Ordinal) ? key.Substring(CharacterFiles.Prefix.Length) : key;
                    object ver = null; if (versions != null) versions.TryGetValue(key, out ver);
                    r.WithData[id] = ver == null ? "" : Convert.ToString(ver, CultureInfo.InvariantCulture);
                }
        }
        catch (Exception ex) { Log.Warn("saves: " + file + ": " + ex.Message); }
        return r;
    }

    // What the save's file holds now (null: nothing to keep: no mod data, no mod running, nothing a later Works wrote).
        // Used for the file and for the copy kept inside the save (Embed).
        static Dictionary<string, object> Build(string save)
        {
                var empty = Current.Where(kv => kv.Value is Dictionary<string, object> && ((Dictionary<string, object>)kv.Value).Count == 0).Select(kv => kv.Key).ToList();
                foreach (var k in empty) Current.Remove(k);
                // Written with mod data or with mods running: the mods that were running, for the Load Game warning (LoadWarning).
                // Who wrote each section: installed mods their version now; a missing mod's data keeps the version it had.
                foreach (var key in Current.Keys)
                {
                    var id = key.StartsWith(CharacterFiles.Prefix, StringComparison.Ordinal) ? key.Substring(CharacterFiles.Prefix.Length) : key;
                    var m = ModLoader.Find(id);
                    if (m != null && m.Loaded && m.Version != null) Versions[key] = m.VersionText;
                }
                var versions = Versions.Where(kv => Current.ContainsKey(kv.Key)).ToDictionary(kv => kv.Key, kv => (object)kv.Value);
                var running = Mods.Running().Cast<object>().ToList();
                // No mod data and no mod running: no file (a game with Works and no mods leaves the save folder as the
                // stock game does; LoadWarning reads a missing file as "no mods"), unless the file read has a later
                // Works' keys.
                if (Current.Count == 0 && running.Count == 0 && !SideFile.HasOthers(Root, OwnKeys)) return null;
                var own = new Dictionary<string, object> { { "works", FixVersion.Value }, { "mods", Current }, { "versions", versions }, { "running", running }, { "token", Token } };
                // Saved inside a zone a mod added: that mod, for the Load Game warning (the game's own save can't say).
                var zone = World.ZoneId;
                var owner = Zones.OwnerOf(zone);
                if (owner != null)
                {
                    var m = ModLoader.Find(owner);
                    own["zone"] = new Dictionary<string, object> { { "id", zone }, { "name", Zones.NameOf(zone) ?? zone }, { "mod", owner }, { "modName", m == null ? owner : m.Name } };
                }
                // The file as it was read, with Works' own keys replaced: keys a later Works wrote are kept, and its
                // format number with them (never lowered).
                return SideFile.Merge(Root, own, OwnKeys, Format);
        }

        internal static void Save(string save)
        {
            var dir = Folder(save);
            if (dir == null || !Directory.Exists(dir)) return;
            var file = Path.Combine(dir, FileName);
            try
            {
                var root = Build(save);
                if (root == null) { UnderRailWorks.Internal.FileRetry.Delete(file); return; }
                object z; if (root.TryGetValue("zone", out z) && z is Dictionary<string, object>) { var zd = (Dictionary<string, object>)z; Log.Write("saves: " + save + " made in " + zd["mod"] + "'s zone " + zd["id"]); }
                // Through a temporary file: a crash mid-write leaves the old file whole, never a cut one.
                var temp = file + ".tmp";
                File.WriteAllText(temp, Json.Write(root));
                // Again for a moment when something holds the file (an antivirus, OneDrive syncing Documents: FileRetry).
                UnderRailWorks.Internal.FileRetry.Replace(temp, file);
            }
            catch (Exception ex) { Log.Warn("saves: " + file + ": " + ex.Message); }
        }
    }
}

namespace UnderRailWorks.Internal
{
    // A mod's handler failed: always written to UnderRailWorks.log (whatever Log= says), counted for the Mods tab, and
    // once per mod and session the player is told in the game's log line, so a broken mod doesn't fail silently.
    static class ModErrors
    {
        static readonly HashSet<string> told = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // The mod whose code a type is (by assembly), for errors in plain delegates; null for Works' own.
        internal static string ModOf(Type t)
        {
            if (t == null) return null;
            var id = ModCode.ModOf(t.Assembly);     // any DLL a mod brought (its libraries too)
            if (id != null && id != "?") return id;
            // (Not the stand-in of an entry mod or a pack, a type of Works' own.)
            var m = ModLoader.Mods.FirstOrDefault(x => x.Instance != null && x.Instance.GetType().Assembly == t.Assembly && t.Assembly != typeof(WorksMod).Assembly);
            return m == null ? null : m.Id;
        }
        // The mod whose code an exception came from: the frame nearest to where it was thrown (innermost exception
        // first) whose method is in a DLL a mod brought (ModCode), as "Type.Method" in where; null: no mod's code on
        // its stack. For exceptions Works didn't catch at a hook: from a mod's own Harmony patch, a game callback.
        internal static string Blame(Exception ex, out string where)
        {
            where = null;
            var chain = new List<Exception>();
            for (var e = ex; e != null && chain.Count < 8; e = e.InnerException) chain.Add(e);
            chain.Reverse();
            foreach (var e in chain)
            {
                System.Diagnostics.StackFrame[] frames = null;
                try { frames = new System.Diagnostics.StackTrace(e, false).GetFrames(); } catch { }
                if (frames == null) continue;
                foreach (var f in frames)
                {
                    var m = f.GetMethod();
                    var t = m == null ? null : m.DeclaringType;
                    var id = t == null ? null : ModCode.ModOf(t.Assembly);
                    if (id == null || id == "?") continue;
                    where = t.FullName + "." + m.Name;
                    return id;
                }
            }
            return null;
        }
        // The same from an exception written as text (the game's own catch writes ex.ToString() to its log): the first
        // "   at Namespace.Type.Method(" line whose type is in a mod's DLL.
        internal static string BlameText(string text, out string where)
        {
            where = null;
            if (text == null || text.IndexOf("   at ", StringComparison.Ordinal) < 0) return null;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (!line.StartsWith("at ", StringComparison.Ordinal)) continue;
                int paren = line.IndexOf('(');
                var full = paren < 0 ? line.Substring(3) : line.Substring(3, paren - 3);
                int dot = full.LastIndexOf('.');
                if (dot <= 0) continue;
                var typeName = full.Substring(0, dot);
                int generic = typeName.IndexOf('[');
                if (generic > 0) typeName = typeName.Substring(0, generic);
                foreach (var mod in ModLoader.Mods)
                {
                    List<Assembly> list;
                    if (!ModCode.Assemblies.TryGetValue(mod.Id, out list)) continue;
                    foreach (var a in list)
                    {
                        Type t = null;
                        try { t = a.GetType(typeName, false); } catch { }
                        if (t == null) continue;
                        where = full;
                        return mod.Id;
                    }
                }
            }
            return null;
        }
        // An exception from a mod's code that reached Works' guard (PatchGuard, a per-frame entry point), the game's own
        // catch (its log) or the launcher (a crash): counted on the mod's card, logged once per place with the mod
        // named. Returns " (from <mod>'s code: Type.Method)", or "" when no mod's code is on its stack.
        static readonly HashSet<string> blamed = new HashSet<string>(StringComparer.Ordinal);
        internal static string Attribute(Exception ex, string where, string text = null)
        {
            try
            {
                string at;
                var mod = ex != null ? Blame(ex, out at) : BlameText(text, out at);
                if (mod == null) return "";
                var info = ModLoader.Find(mod);
                if (info != null)
                {
                    info.Failures++;
                    info.LastFailure = "an error in its code (" + at + ")" + (where != null ? " " + where : "") + (ex != null ? ": " + ex.GetType().Name + ": " + ex.Message : "");
                }
                bool first;
                lock (blamed) first = blamed.Add(mod + "|" + at);
                if (first) Log.Error("mods: " + mod + ": an error in its code (" + at + ")" + (where != null ? " " + where : "") + (ex != null ? ": " + ex.GetType().Name + ": " + ex.Message : "") + " (logged once)");
                if (told.Add(mod)) Notify.Log("Mod " + (info == null ? mod : info.Name) + " had an error (details in UnderRailWorks.log).");
                return " (from " + (info == null ? mod : info.Name) + "'s code: " + at + ")";
            }
            catch { return ""; }
        }
        // The launcher's crash message (by reflection, src/Launcher): the mod whose code the crash came from, logged in
        // UnderRailWorks.log too. "" when none.
        internal static string Crash(Exception ex)
        {
            var r = Attribute(ex, "crashed the game");
            if (r.Length > 0) Log.Error("mods: the game stopped with an error" + r + ": " + ex);
            return r;
        }
        // log false: counted on the mod's card only (a handler failing again and again: HookBase logs a count instead).
        internal static void Report(string mod, string hook, Exception ex, bool log = true)
        {
            try
            {
                var info = ModLoader.Find(mod);
                if (info != null) { info.Failures++; info.LastFailure = hook + ": " + ex.GetType().Name + ": " + ex.Message; }
                if (log) Log.Error("mods: " + mod + ": " + hook + " failed: " + ex.GetType().Name + ": " + ex.Message);
                if (told.Add(mod)) Notify.Log("Mod " + (info == null ? mod : info.Name) + " had an error (details in UnderRailWorks.log; the mod keeps running).");
            }
            catch { }
        }
        // A handler of the mod's was switched off after failing again and again (HookBase): on its card on the Mods
        // screen and in the main menu's problems (told now if the main menu is up); in a game, once in the game's log.
        internal static void SwitchedOff(string mod, string hook, int times, Exception ex)
        {
            try
            {
                var info = ModLoader.Find(mod);
                var line = "its " + hook + " handler was switched off after " + times + " errors in a row (" + ex.GetType().Name + ": " + ex.Message + ")";
                if (info != null) lock (info.SwitchedOff) if (!info.SwitchedOff.Contains(line)) info.SwitchedOff.Add(line);
                if (Hud.Exists)
                {
                    if (!toldOff.Add(mod)) return;
                    var text = "Mod " + (info == null ? mod : info.Name) + ": part of it kept failing and was switched off (the Mods screen says which; details in UnderRailWorks.log).";
                    Notify.Log(text);
                    Log.Write("mods: told the player in the game: " + text);
                }
                else { ModProblems.Changed(); ModProblems.Tell(); }
            }
            catch (Exception e) { Log.Warn("mods: telling of a switched-off handler: " + e.Message); }
        }
        static readonly HashSet<string> toldOff = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }
}

namespace UnderRailWorks.Internal
{
    // Exported characters (My Games/Underrail/Characters/<name>.char: the game's ajk, BinaryFormatter like a save, read
    // by the stock game's import too): written with no mod statuses on them, and the mods' CharacterData beside them in
    // <name>.char.works.json; an import brings that data into the new game.
    static class CharacterFiles
    {
        internal const string Prefix = "character:";
        // The keys of <name>.char.works.json Works writes; any other is a later Works' and kept.
        static readonly string[] OwnKeys = { "format", "works", "character" };
        static readonly FieldInfo CharField = typeof(ajk).GetField("a", BindingFlags.Instance | BindingFlags.Public);     // ajk.a: a field and a method
        static e3q Char(ajk file) { return CharField.GetValue(file) as e3q; }
        static string Side(string charFile) { return charFile + ".works.json"; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<e3q, Dictionary<string, object>> imported = new System.Runtime.CompilerServices.ConditionalWeakTable<e3q, Dictionary<string, object>>();
        static Dictionary<string, object> pending; static string pendingName;

        // The file being written holds another character's sheet (Character.ExportTo on a co-op partner, say): the
        // current game's CharacterData is the player's, so none goes with it.
        [ThreadStatic] static bool othersSheet;
        // ajk.b(path): the export is being written.
        static void Writing(ajk __instance, string __0)
        {
            try
            {
                var sheet = Char(__instance); var player = World.Player;
                othersSheet = sheet != null && player != null && player.PlayerData != sheet && World.Characters.Any(c => c.PlayerData == sheet);
            }
            catch (Exception ex) { othersSheet = false; Log.Write("export: " + ex.Message); }
            try { if (CharacterCreation.Exporting.Any) { var e = new CharacterExport { Path = __0 }; CharacterCreation.Exporting.Run(h => h(e)); } } catch (Exception ex) { Log.Warn("export: " + ex.Message); }
            try { ModStatusStore.Strip(); } catch (Exception ex) { Log.Warn("export: statuses: " + ex.Message); }
            try { ModSlots.Strip(); } catch (Exception ex) { Log.Warn("export: slots: " + ex.Message); }
        }
        static Exception Written(string __0, Exception __exception)
        {
            try { ModStatusStore.PutBack(); } catch (Exception ex) { Log.Warn("export: statuses: " + ex.Message); }
            try { ModSlots.PutBack(); } catch (Exception ex) { Log.Warn("export: slots: " + ex.Message); }
            if (__exception != null) return __exception;
            if (othersSheet) { Log.Write("export: " + Path.GetFileName(__0) + " (another character's sheet: no character data)"); return null; }
            try
            {
                var data = SaveFiles.Current.Where(kv => kv.Key.StartsWith(Prefix, StringComparison.Ordinal) && kv.Value is Dictionary<string, object> && ((Dictionary<string, object>)kv.Value).Count > 0)
                    .ToDictionary(kv => kv.Key.Substring(Prefix.Length), kv => kv.Value);
                var side = Side(__0);
                // A file already there (an export of the same name): written back with Works' own keys replaced, so what a
                // later Works added stays (SideFile); none of those and no data: no file.
                Dictionary<string, object> had = null;
                if (File.Exists(side)) try { had = Json.Parse(File.ReadAllText(side)) as Dictionary<string, object>; } catch (Exception ex) { Log.Write("export: " + Path.GetFileName(side) + " unreadable, replaced: " + ex.Message); }
                if (data.Count == 0 && !SideFile.HasOthers(had, OwnKeys)) { if (File.Exists(side)) File.Delete(side); }
                else File.WriteAllText(side, Json.Write(SideFile.Merge(had, new Dictionary<string, object> { { "works", FixVersion.Value }, { "character", data.Count == 0 ? null : data } }, OwnKeys, SaveFiles.Format)));
                Log.Write("export: " + Path.GetFileName(__0) + (data.Count == 0 ? "" : ", character data of " + data.Count + " mods"));
            }
            catch (Exception ex) { Log.Warn("export: " + ex.Message); }
            return null;
        }

        // ajk.a(path): an exported character read (the import dialog's preview and choice).
        static void Read(string __0, ajk __result)
        {
            if (__result == null || Char(__result) == null) return;
            try
            {
                var side = Side(__0);
                if (!File.Exists(side)) return;
                var d = Json.Parse(File.ReadAllText(side)) as Dictionary<string, object>;
                var ch = d == null ? null : d.ContainsKey("character") ? d["character"] as Dictionary<string, object> : null;
                if (ch == null) return;
                imported.Remove(Char(__result));
                imported.Add(Char(__result), ch);
            }
            catch (Exception ex) { Log.Warn("import: " + Path.GetFileName(__0) + ": " + ex.Message); }
        }

        // iw.a(object, el5): the creation screen took an imported character (k = the file's e3q).
        static void Chosen(object __0)
        {
            try
            {
                var g = __0 == null ? null : __0.GetType().GetField("g", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(__0) as ajk;
                if (g == null) return;     // the dialog cancelled: the screen keeps the character it has (and its data)
                pending = null; pendingName = null;
                Dictionary<string, object> ch;
                var c = g == null ? null : Char(g);
                Clear();     // a character chosen before (or none): its data out
                if (c != null && imported.TryGetValue(c, out ch)) { pending = ch; pendingName = c.Name; Apply(ch); Log.Write("import: " + c.Name + ", character data of " + ch.Count + " mods"); }
            }
            catch (Exception ex) { Log.Warn("import: " + ex.Message); }
        }

        // The game makes its new-game state before the creation screen (so before an import is chosen): the data goes
        // in when the character is chosen, again if a new game's state is made after that, and
        // CharacterCreation.Imported fires when that game's first zone has loaded.
        static void Apply(Dictionary<string, object> ch) { foreach (var kv in ch) SaveFiles.Current[Prefix + kv.Key] = Json.Parse(Json.Write(kv.Value, false)); }
        static void Clear() { foreach (var k in SaveFiles.Current.Keys.Where(k => k.StartsWith(Prefix, StringComparison.Ordinal)).ToList()) SaveFiles.Current.Remove(k); }
        internal static void NewGame() { if (pending != null) Apply(pending); }
        internal static void Forget() { pending = null; pendingName = null; }     // a save loaded instead
        // The creation screen was cancelled (back to the main menu): an imported character's data goes with it.
        internal static void CreationCancelled() { if (pending != null) Log.Write("import: cancelled, " + pendingName + "'s data dropped"); Forget(); Clear(); }
        internal static void ZoneReady()
        {
            var ch = pending; pending = null;
            if (ch == null) return;
            Log.Write("import: " + pendingName + " started with its character data");
            if (CharacterCreation.Imported.Any) { var e = new CharacterImport { Name = pendingName }; CharacterCreation.Imported.Run(h => h(e)); }
        }

        // The import dialog's delete, confirmed (e7u.b.g0 "Y": m_b the .char path): the side file goes with it.
        static readonly Type DeleteConfirm = typeof(e7u).GetNestedType("b", BindingFlags.NonPublic);
        static readonly FieldInfo DeletePath = DeleteConfirm == null ? null : DeleteConfirm.GetField("m_b", BindingFlags.Instance | BindingFlags.NonPublic) ?? DeleteConfirm.GetField("b", BindingFlags.Instance | BindingFlags.NonPublic);
        static void Deleted(object __instance, string A_0)
        {
            if (A_0 != "Y" || DeletePath == null) return;
            try
            {
                var path = DeletePath.GetValue(__instance) as string;
                if (path != null && !File.Exists(path) && File.Exists(Side(path))) { File.Delete(Side(path)); Log.Write("export: deleted " + Path.GetFileName(Side(path)) + " with its character"); }
            }
            catch (Exception ex) { Log.Warn("export: " + ex.Message); }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(CharacterFiles).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(ajk).GetMethod("b", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null), prefix: m("Writing"), finalizer: m("Written"));
            harmony.Patch(typeof(ajk).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string) }, null), postfix: m("Read"));
            harmony.Patch(typeof(iw).GetMethods(any).First(x => x.Name == "a" && x.GetParameters().Length == 2 && x.GetParameters()[1].ParameterType == typeof(el5)), postfix: m("Chosen"));
            if (DeleteConfirm != null) harmony.Patch(DeleteConfirm.GetMethod("g0", BindingFlags.Instance | BindingFlags.Public), postfix: m("Deleted"));
            else Log.Write("export: the delete confirmation isn't where expected; side files stay after a delete");
        }
    }
}
