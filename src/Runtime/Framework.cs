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
// names); missing keys fall back to english.json, then to the key. Mod.T("key", args). Another mod can translate it:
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
        SaveData(string mod) { this.mod = mod; }
        static readonly Dictionary<string, SaveData> stores = new Dictionary<string, SaveData>(StringComparer.OrdinalIgnoreCase);
        // The mod's data for the current game (the same object every call; WorksMod.SaveData is the same).
        public static SaveData Of(WorksMod mod) { return Store(mod.Id); }
        // Another mod's data for the current game, by its id (installed or not: a save keeps the sections of mods that
        // aren't here): to read what it saved. Changes made through it are saved as that mod's.
        public static SaveData Of(string modId) { if (string.IsNullOrEmpty(modId)) throw new ArgumentException("no mod id", "modId"); return Store(modId); }
        // The mod's data about the player character: saved with the game like SaveData, and carried into an exported
        // character (a side file next to the .char) and back into the game that imports it.
        public static SaveData CharacterOf(WorksMod mod) { return Store(CharacterFiles.Prefix + mod.Id); }
        static SaveData Store(string key) { SaveData s; if (!stores.TryGetValue(key, out s)) stores[key] = s = new SaveData(key); return s; }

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
        // numbers come back as double, converted to T where it can). Fallback when the key is missing, null, or can't
        // be converted to T.
        public T Get<T>(string key, T fallback = default(T))
        {
            object v;
            if (!Section.TryGetValue(key, out v) || v == null) return fallback;
            if (v is T) return (T)v;
            try { return (T)Convert.ChangeType(v, typeof(T), CultureInfo.InvariantCulture); } catch { return fallback; }
        }
        // The stored value as it is (double for numbers, List<object>, Dictionary<string, object>...); null: missing.
        public object Get(string key) { object v; return Section.TryGetValue(key, out v) ? v : null; }
        // Stores a value under key (replacing any): null, string, bool, a finite number (int, long, uint, short, byte,
        // float, double; not decimal), or lists and string-keyed dictionaries of those. Numbers are kept as double,
        // lists and dictionaries as their JSON copies (later changes to the passed object aren't seen). Throws
        // ArgumentNullException for a null key, ArgumentException for any other value (saying where in it the bad part
        // is).
        public void Set(string key, object value)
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
        public void Remove(string key) { Section.Remove(key); }
        // Every stored key (a copy).
        public IList<string> Keys { get { return Section.Keys.ToList(); } }
        // Everything, e.g. to migrate an older layout.
        public void Clear() { Section.Clear(); }
        // The version of the mod that wrote this data (the save's, as loaded; this version's once the game is saved).
        // Null: none yet, or a save from before Works recorded it. For migrating an older layout when the save loads:
        //   GameEvents.GameLoaded.Add(this, () => { var v = SaveData.WrittenBy; if (v != null && v < new Version(2, 0)) Migrate(); });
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

    // Between mods: another mod's API, named events any mod can raise, and comparing mod lists.
    public static class Mods
    {
        static readonly Dictionary<string, object> apis = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Hook<Action<object>>> events = new Dictionary<string, Hook<Action<object>>>(StringComparer.OrdinalIgnoreCase);

        // Is that mod loaded (the same as ModLoader.IsLoaded).
        internal static bool IsLoaded(string id) { return ModLoader.IsLoaded(id); }

        // Publishes this mod's API object (call in Load). Others get it by the mod's id.
        public static void Provide(WorksMod mod, object api) { apis[mod.Id] = api; }
        // A mod's code was loaded again (hot reload, HotReload=1 / works.reload) or switched on (the main menu's Mods screen): its id. A mod that keeps another's API
        // asks Mods.Api again here (the old object belongs to the old code).
        public static readonly Hook<Action<string>> Reloaded = new Hook<Action<string>>("Mods.Reloaded");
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
        // versions. Empty: the same mods and versions (order isn't compared: in co-op the host's game is the one that runs).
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

        // On the main menu: this game's mods made like another player's (co-op's "Match host"). theirs: Running(true)'s
        // form ("id@version", the mods that must match). Each of them switched on when it's here at that version; each
        // mod running here that isn't in theirs (by id) and isn't "multiplayer": "client" switched off; "client" mods
        // stay as they are. A mod here at another version is left as it is and listed as missing. Before anything
        // changes, the current set is saved as the profile backupProfile unless that profile already exists (so matching
        // twice keeps the player's own set; null: no backup); it doesn't become ModLoader.CurrentProfile.
        // RestoreProfile switches back to it. In a game nothing changes (Failed says why). Built on
        // ModLoader.SaveProfile / SwitchOff / SwitchOn (mods switched with another because of a requirement are listed
        // too).
        [Preview("multiplayer: built for Co-op so far")]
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
        [Preview("multiplayer: built for Co-op so far")]
        public static bool RestoreProfile(string name)
        {
            if (Hud.Exists || !ModLoader.HasProfile(name)) return false;
            var failed = ModLoader.ApplyProfile(name);
            if (failed == null) ModLoader.DeleteProfile(name);
            Log.Write("mods: profile " + name + " restored" + (failed == null ? "" : " (some mods couldn't switch)"));
            return failed == null;
        }

        // Moved: ModLoader.HasProfile (profiles live on ModLoader with the rest of the mod list).
        [Obsolete("Moved: ModLoader.HasProfile")]
        public static bool HasProfile(string name) { return ModLoader.HasProfile(name); }
    }

    // What Mods.Match did: mods switched on and off (names), mods missing here ("id@version": not installed, or another
    // version), and mods that couldn't switch ("Name: why"). Matched: nothing missing or failed.
    [Preview("multiplayer: built for Co-op so far")]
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

        internal static void NewGame() { Current = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase); Versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); }

        internal static void Load(string save)
        {
            Current = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            Versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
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
                double format = d != null && d.ContainsKey("format") ? Convert.ToDouble(d["format"], CultureInfo.InvariantCulture) : 1;
                if (format >= 2) Log.Warn("saves: " + save + ": mod data written by a newer UnderRailWorks (format " + format + "); read as well as this version can");
                Log.Write("saves: mod data for " + Current.Count + " mods from " + save);
            }
            catch (Exception ex)
            {
                // Unreadable (cut short by a crash, edited by hand): kept aside, so the next save doesn't quietly replace
                // the only copy of the mods' data.
                string kept = file + ".bad";
                try { if (File.Exists(kept)) File.Delete(kept); File.Move(file, kept); } catch { kept = "(couldn't move it)"; }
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
    internal sealed class SaveMods { internal List<string> Running; internal Dictionary<string, string> WithData = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); }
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

    internal static void Save(string save)
        {
            var dir = Folder(save);
            if (dir == null || !Directory.Exists(dir)) return;
            var file = Path.Combine(dir, FileName);
            try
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
                // stock game does; LoadWarning reads a missing file as "no mods").
                if (Current.Count == 0 && running.Count == 0) { if (File.Exists(file)) File.Delete(file); return; }
                var root = new Dictionary<string, object> { { "format", 1.0 }, { "works", FixVersion.Value }, { "mods", Current }, { "versions", versions }, { "running", running } };
                // Through a temporary file: a crash mid-write leaves the old file whole, never a cut one.
                var temp = file + ".tmp";
                File.WriteAllText(temp, Json.Write(root));
                if (File.Exists(file)) File.Replace(temp, file, null); else File.Move(temp, file);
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
            var m = ModLoader.Mods.FirstOrDefault(x => x.Instance != null && x.Instance.GetType().Assembly == t.Assembly);
            return m == null ? null : m.Id;
        }
        internal static void Report(string mod, string hook, Exception ex)
        {
            try
            {
                var info = ModLoader.Find(mod);
                if (info != null) { info.Failures++; info.LastFailure = hook + ": " + ex.GetType().Name + ": " + ex.Message; }
                Log.Error("mods: " + mod + ": " + hook + " failed: " + ex.GetType().Name + ": " + ex.Message);
                if (told.Add(mod)) Notify.Log("Mod " + (info == null ? mod : info.Name) + " had an error (details in UnderRailWorks.log; the mod keeps running).");
            }
            catch { }
        }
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
            try { if (CharacterCreation.Exporting.Any) CharacterCreation.Exporting.Run(h => h(__0)); } catch (Exception ex) { Log.Warn("export: " + ex.Message); }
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
                if (data.Count == 0) { if (File.Exists(side)) File.Delete(side); }
                else File.WriteAllText(side, Json.Write(new Dictionary<string, object> { { "format", 1.0 }, { "works", FixVersion.Value }, { "character", data } }));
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
            if (CharacterCreation.Imported.Any) CharacterCreation.Imported.Run(h => h());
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
