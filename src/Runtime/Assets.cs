// UnderRailWorks: mods' own pictures and sounds, and replacing the game's.
// The game's side (measured from its code): every texture is loaded by name ("Locale\\Creatures\\...", "Icons\\armors",
// "concept\\mm\\1p78", "Portraits\\...") through one resource manager (a4q, the cne service), which caches it in a
// dictionary of entries (b5s: b the object, a/c idle timers; c == -1 never expires). Works puts a mod's texture into
// that cache under the game's name, so the game draws it wherever it would draw its own: menu art, portraits,
// character and creature sprite sheets, icon atlases, floors, objects. The entries are kept from being unloaded, and
// the cache is made case-insensitive (the game asks for the same file in different cases).
// Item and ability icons are cells of icon atlases ("armors.12": Icons\armors, cell 12, 33x33); every icon lookup goes
// through ejh.b(name), usually with the item definition's icon name (bk3.a3()): Works answers its own icon names in
// ejh.b and gives registered item codes such a name in a3 (Icons). Saves keep the game's names (see ProxyIconCopied).
// Nothing here touches item, character or save data: remove the mod and the game draws its own again.
//   Assets.Replace(this, "Portraits\\Male\\m_01", "art/portrait.png");      // or just Mods/MyMod/textures/Portraits/Male/m_01.png
//   Icons.SetItemIcon(this, "med.bandage", "art/bandage.png");
//   MainMenu.SetBackground(this, "art/menu.png");
//   var hit = Assets.Sound(this, "sounds/hit.wav"); hit.Play();
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Mods' own pictures and sounds, loaded from their folders, and replacing the game's textures.
    public static class Assets
    {
        // A picture from the mod's folder (PNG or JPEG), loaded once; null before the game's graphics are up (use the
        // file-based Replace / Icons / MainMenu calls from Load: they load when needed) or if the file can't be read.
        public static Texture2D Texture(WorksMod mod, string file) { return AssetStore.Load(Path.Combine(mod.Info.Folder, file)); }

        // A sound from the mod's folder (16-bit PCM WAV), loaded once; null if the file can't be read (logged, not
        // tried again).
        public static SoundEffect Sound(WorksMod mod, string file) { return AssetStore.LoadSound(Path.Combine(mod.Info.Folder, file)); }

        // The game draws the mod's picture instead of its own texture gameAsset (its name under data, without the
        // extension, e.g. "Portraits\\Male\\m_01"; GameTextures lists them). Same size as the original for sprite
        // sheets and atlases (their cells and hit-test shapes stay the game's); any size for whole pictures. Two mods
        // replacing one texture: the one later in the load order is used, the clash logged, the other's back when that
        // mod is switched off or reloaded.
        public static void Replace(WorksMod mod, string gameAsset, string file) { AssetStore.Replace(mod.Id, gameAsset, Path.Combine(mod.Info.Folder, file)); }
        // The same with a texture the mod made: used as given (not premultiplied as pictures from files are). It is
        // never unloaded by the game's cache.
        public static void Replace(WorksMod mod, string gameAsset, Texture2D texture) { AssetStore.Replace(mod.Id, gameAsset, texture); }

        // The texture the game draws for gameAsset now (its name under data, without the extension, as Replace takes
        // it): asked from the game's resource cache as the game asks, so a mod's replacement (Replace, a texture pack,
        // a data folder's .xnb) comes back, not the original. Loads it into the cache if it isn't there yet. Null if it
        // isn't a texture, can't be loaded (logged), or the game's services aren't up yet. The game owns it: don't
        // dispose or change it (copy it to draw on it).
        public static Texture2D Game(string gameAsset) { return AssetStore.Game(gameAsset); }

        // Writes the texture the game draws for gameAsset (Assets.Game: a mod's replacement if there is one) to a PNG,
        // un-premultiplied (to edit for a replacement or a texture pack; folders made as needed). False if it isn't a
        // texture, it can't be loaded or written (logged), or the graphics aren't up.
        public static bool Export(string gameAsset, string pngFile) { return AssetStore.Export(gameAsset, pngFile); }

        // What the game's resource cache holds now, by name (to find the texture behind something on screen); empty
        // before the cache is ready.
        public static IList<string> Loaded { get { return AssetStore.LoadedNames(); } }

        // Every asset name in the game's data folder (each .xnb file, without the extension: textures, and sounds and
        // other content too), as Replace and Export take them.
        public static IList<string> GameTextures { get { return AssetStore.GameNames().ToList(); } }
    }

    // Icons: new icon names from pictures or textures, the game's icons replaced, and item icons by item code.
    public static class Icons
    {
        // A new icon name ("works:<mod>:<id>") for a picture in the mod's folder (drawn scaled into the icon's square):
        // use it wherever the game takes an icon name. Throws ArgumentException for no file or one outside the mod's
        // folder; a missing file is logged.
        public static string Add(WorksMod mod, string id, string file)
        {
            var name = "works:" + mod.Id + ":" + id;
            AssetStore.Icon(name, ModFiles.Resolve(mod, file, "icon " + id));
            return name;
        }
        // A new icon name ("works:<mod>:<id>") for a texture the mod has (made or loaded itself, or one of the game's
        // from Assets.Game): source, the part of it to show (null: all of it), drawn scaled into the icon's square.
        // The texture is used as given (not premultiplied), not copied: the mod keeps it alive (undisposed) while it
        // is loaded; the name goes when the mod is reloaded or switched off (a disposed texture draws nothing). Throws
        // ArgumentNullException for no texture.
        public static string Add(WorksMod mod, string id, Texture2D texture, Rectangle? source = null)
        {
            if (texture == null) throw new ArgumentNullException("texture");
            var name = "works:" + mod.Id + ":" + id;
            AssetStore.Icon(name, texture, source ?? new Rectangle(0, 0, texture.Width, texture.Height));
            return name;
        }

        // The game draws the picture wherever it asks for the icon gameIconName by name: an item atlas cell
        // ("armors.12", as an item definition names its icon), a feat's ("Feat.<key>"; Feats.SetIcon is built on this)
        // and other icons the game looks up by name. file: a picture in the mod's folder, drawn scaled into the
        // icon's square. Gone when the mod is reloaded or switched off. Two mods replacing one icon: the one later in the
        // load order is used, the clash logged. Throws ArgumentException for no file or one outside the mod's folder; a
        // missing file is logged.
        public static void Replace(WorksMod mod, string gameIconName, string file)
        {
            if (string.IsNullOrEmpty(gameIconName)) throw new ArgumentException("no icon name", "gameIconName");
            AssetStore.IconAlias(mod.Id, gameIconName, ModFiles.Resolve(mod, file, "icon " + gameIconName));
        }

        // Items with this code show the picture as their icon (inventory, quick slots, trade, containers, tooltips).
        // The intent-level way, built on Icons.Add and SetItemIconName. Throws as Add.
        public static void SetItemIcon(WorksMod mod, string itemCode, string file) { SetItemIconName(mod, itemCode, Add(mod, "item." + itemCode, file)); }
        // Items with this code show the icon of that name (the low-level way): one Icons.Add made (from a file or a
        // texture), or one of the game's ("armors.12", as another item definition names it). Saves keep the item's own
        // icon name (a quick slot holding it records the item definition's own name, not this one). Gone when the mod is reloaded or switched off.
        // Unlike setting ItemDefinition.Icon (one definition, kept in saves for an item's own copy), it covers every
        // definition with the code, crafted copies included, and is never saved: the way to give items a mod's icon.
        public static void SetItemIconName(WorksMod mod, string itemCode, string iconName)
        {
            if (string.IsNullOrEmpty(itemCode)) throw new ArgumentException("no item code", "itemCode");
            if (string.IsNullOrEmpty(iconName)) throw new ArgumentException("no icon name", "iconName");
            AssetStore.ItemIcon(itemCode, iconName, mod.Id);
        }
    }

    // The main menu: mods' buttons and pages on it, and its background picture.
    public static partial class MainMenu
    {
        // The picture behind the main menu (and the other full-screen menus that use the same art: options, loading a
        // game). Works' BackgroundFit setting decides between cropping and letterboxing it. file: a picture in the
        // mod's folder (a path relative to it), in place of every main menu picture the game picks from
        // (concept\*mm\...).
        public static void SetBackground(WorksMod mod, string file)
        {
            foreach (var name in AssetStore.GameNames().Where(n => n.StartsWith("concept\\", StringComparison.OrdinalIgnoreCase) && n.Split('\\').Length == 3 && n.Split('\\')[1].EndsWith("mm", StringComparison.OrdinalIgnoreCase)))
                Assets.Replace(mod, name, file);
        }
    }
}

namespace UnderRailWorks.Internal
{
    static class AssetStore
    {
        sealed class Pending { public string Mod, File; public Texture2D Texture; }
        // Game texture -> each mod's replacement; the one in effect is the mod's later in the load order (a clash logged),
        // the other's back when it goes (OwnedStack). Also game icon names a mod answers (Icons.Replace) and item codes'
        // icon names (Icons.SetItemIconName).
        static readonly OwnedStack<Pending> replaced = Stacks.Make<Pending>("texture");
        static readonly Dictionary<string, Texture2D> files = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, SoundEffect> sounds = new Dictionary<string, SoundEffect>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<Texture2D> ours = new HashSet<Texture2D>();
        static readonly Dictionary<string, string> iconFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, object> icons = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);     // name -> c3i
        static readonly OwnedStack<string> itemIcons = Stacks.Make<string>("item icon");
        static bool dirty = true;

        // --- The game's resource manager (a4q) ----------------------------------------------------------------------
        static object manager;
        static IDictionary cache;
        static Type entryType = typeof(c3i).Assembly.GetType("b5s");
        static FieldInfo entryObject = entryType.GetField("b"), entryIdle = entryType.GetField("a"), entryLimit = entryType.GetField("c");
        static ContentManager content;

        static bool Ready()
        {
            if (cache != null) return true;
            var m = dr3.a();
            if (m == null || m.GetType().Name != "a4q") return false;
            var t = m.GetType();
            var dictField = t.GetField("m_a", BindingFlags.Instance | BindingFlags.NonPublic) ?? t.GetField("a", BindingFlags.Instance | BindingFlags.NonPublic);
            content = t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => f.GetValue(m)).OfType<ContentManager>().FirstOrDefault();
            var old = dictField.GetValue(m) as IDictionary;
            if (old == null || content == null) return false;
            // Case-insensitive: the game asks for "Gui\\..." and "gui\\..." alike, and mods write names as they like.
            var dictType = typeof(Dictionary<,>).MakeGenericType(typeof(string), entryType);
            var fresh = (IDictionary)Activator.CreateInstance(dictType, StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry e in old) if (!fresh.Contains(e.Key)) fresh[e.Key] = e.Value;
            dictField.SetValue(m, fresh);
            manager = m; cache = fresh;
            Log.Write("assets: resource cache ready (" + fresh.Count + " entries)");
            return true;
        }

        internal static IList<string> LoadedNames()
        {
            if (!Ready()) return new List<string>();
            return cache.Keys.Cast<string>().Where(k => cache[k] != null && entryObject.GetValue(cache[k]) != null).OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        }

        internal static GraphicsDevice Device
        {
            get
            {
                if (content == null && !Ready()) return null;
                var s = content.ServiceProvider.GetService(typeof(IGraphicsDeviceService)) as IGraphicsDeviceService;
                return s == null ? null : s.GraphicsDevice;
            }
        }

        // Names of the game's textures (and sounds...), from data's .xnb files: "Portraits\\Male\\m_01".
        static List<string> gameNames;
        internal static IEnumerable<string> GameNames()
        {
            if (gameNames != null) return gameNames;
            var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
            gameNames = Directory.Exists(root) ? Directory.GetFiles(root, "*.xnb", SearchOption.AllDirectories)
                .Select(f => f.Substring(root.Length + 1, f.Length - root.Length - 5).Replace('/', '\\')).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList() : new List<string>();
            return gameNames;
        }

        // --- Loading a mod's files ---------------------------------------------------------------------------------
        internal static Texture2D Load(string path)
        {
            Texture2D t;
            if (files.TryGetValue(path, out t) && t != null && !t.IsDisposed) return t;
            DateTime failedAt;     // a missing or broken picture: tried again at most every 10 s (it may appear), logged once
            if (failed.TryGetValue(path, out failedAt) && (DateTime.UtcNow - failedAt).TotalSeconds < 10) return null;
            var g = Device;
            if (g == null) return null;
            try
            {
                using (var s = File.OpenRead(path)) t = Texture2D.FromStream(g, s);
                // The game's textures are premultiplied (its .xnb content); a PNG's aren't: premultiply so edges blend right.
                var px = new Color[t.Width * t.Height];
                t.GetData(px);
                for (int i = 0; i < px.Length; i++) { var c = px[i]; if (c.A < 255) px[i] = new Color(c.R * c.A / 255, c.G * c.A / 255, c.B * c.A / 255, c.A); }
                t.SetData(px);
                t.Name = path;
                files[path] = t; ours.Add(t); failed.Remove(path);
                return t;
            }
            catch (Exception ex)
            {
                if (!failed.ContainsKey(path)) Log.Write("assets: " + path + ": " + ex.Message);
                failed[path] = DateTime.UtcNow; files.Remove(path); return null;
            }
        }
        static readonly Dictionary<string, DateTime> failed = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        internal static SoundEffect LoadSound(string path)
        {
            SoundEffect s;
            if (sounds.TryGetValue(path, out s)) return s;
            try { using (var f = File.OpenRead(path)) s = SoundEffect.FromStream(f); }
            catch (Exception ex) { Log.Warn("assets: " + path + ": " + ex.Message); s = null; }
            sounds[path] = s;
            return s;
        }

        internal static Texture2D Game(string name)
        {
            if (Device == null) return null;
            Apply();     // a replacement made this frame is in the cache first
            var r = dr3.a();
            if (r == null) return null;
            try { return r.GetResource<Texture2D>(Norm(name)); }
            catch (Exception ex) { Log.Warn("assets: " + name + ": " + ex.Message); return null; }
        }

        internal static bool Export(string name, string png)
        {
            if (Device == null) return false;
            try
            {
                var t = Game(name);
                if (t == null) return false;
                // Content textures are premultiplied; a PNG for editing shouldn't be.
                var px = new Color[t.Width * t.Height];
                t.GetData(px);
                for (int i = 0; i < px.Length; i++) { var c = px[i]; if (c.A > 0 && c.A < 255) px[i] = new Color(Math.Min(255, c.R * 255 / c.A), Math.Min(255, c.G * 255 / c.A), Math.Min(255, c.B * 255 / c.A), c.A); }
                var copy = new Texture2D(Device, t.Width, t.Height);
                copy.SetData(px);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(png)));
                using (var f = File.Create(png)) copy.SaveAsPng(f, t.Width, t.Height);
                copy.Dispose();
                return true;
            }
            catch (Exception ex) { Log.Warn("assets: export " + name + ": " + ex.Message); return false; }
        }

        // --- Replacing the game's textures --------------------------------------------------------------------------
        // Reads every mod picture again from disk (works.reload): the files may have changed. Only loaded mods' packs, as
        // at startup. The old textures aren't disposed (the game's caches may still draw them this frame): a developer
        // command, a few MB per reload; a pack file deleted since keeps its old picture until a restart.
        internal static void ReloadFiles()
        {
            files.Clear(); icons.Clear();
            foreach (var p in replaced.AllValues) if (p.File != null) p.Texture = null;
            foreach (var mod in ModLoader.Mods.Where(m => m.Loaded && m.Foreign == null)) ScanTexturePack(mod);     // (as at the start: not mods made for the stock game, whose folder may be the game's)
            dirty = true;
        }

        internal static void Replace(string mod, string gameAsset, string file)
        {
            replaced.Set(mod, Norm(gameAsset), new Pending { Mod = mod, File = file });
            dirty = true;
        }

        internal static void Replace(string mod, string gameAsset, Texture2D texture)
        {
            if (texture != null) ours.Add(texture);
            replaced.Set(mod, Norm(gameAsset), new Pending { Mod = mod, Texture = texture });
            dirty = true;
        }

        static string Norm(string name) { return (name ?? "").Replace('/', '\\').Trim('\\'); }

        // Texture packs without code: Mods/<mod>/textures/<game asset>.png, each through Assets.Replace (a pack without
        // code gets ContentPacks' stand-in WorksMod).
        internal static void ScanTexturePack(ModInfo mod)
        {
            var dir = Path.Combine(mod.Folder, "textures");
            if (!Directory.Exists(dir)) return;
            int n = 0;
            var owner = ContentPacks.Mod(mod);
            foreach (var f in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)))
            {
                var name = f.Substring(dir.Length + 1, f.Length - dir.Length - 1 - Path.GetExtension(f).Length);
                Assets.Replace(owner, name, Path.Combine("textures", f.Substring(dir.Length + 1))); n++;
            }
            Log.Write("assets: " + mod.Id + ": " + n + " textures in its texture pack");
        }

        // Puts the replacements into the game's cache (each frame until all are in, then whenever one is added).
        internal static void Apply()
        {
            if (!dirty) return;
            // Nothing replaced: the game's cache stays the game's own (Ready swaps it for a case-insensitive copy), so
            // with no mod replacing a texture Works leaves the game's resource manager as it is.
            if (replaced.Count == 0) { dirty = false; return; }
            if (!Ready() || Device == null) return;
            dirty = false;
            foreach (var key in replaced.Keys)
            {
                Pending p;
                if (!replaced.TryGet(key, out p)) continue;
                var kv = new KeyValuePair<string, Pending>(key, p);
                if (p.Texture == null && p.File != null) p.Texture = Load(p.File);
                if (p.Texture == null) continue;
                object entry = cache.Contains(kv.Key) ? cache[kv.Key] : null;
                if (entry == null) { entry = Activator.CreateInstance(entryType, true); cache[kv.Key] = entry; }
                if (!ReferenceEquals(entryObject.GetValue(entry), p.Texture))
                {
                    entryObject.SetValue(entry, p.Texture);
                    entryLimit.SetValue(entry, -1.0); entryIdle.SetValue(entry, double.MaxValue);     // never unloaded
                    Log.Write("assets: " + p.Mod + " replaces " + kv.Key + " (" + p.Texture.Width + "x" + p.Texture.Height + ")");
                }
            }
        }

        // a4q's private static a(b5s): unloads (disposes) an entry. Not ours.
        static bool Unloading(object __0) { var t = __0 == null ? null : entryObject.GetValue(__0) as Texture2D; return t == null || !ours.Contains(t); }

        // --- Icons ---------------------------------------------------------------------------------------------------
        internal static void Icon(string name, string file) { iconFiles[name] = file; iconTextures.Remove(name); icons.Remove(name); }
        // An icon from a texture: the part of it to show.
        internal static void Icon(string name, Texture2D texture, Rectangle source) { iconTextures[name] = new KeyValuePair<Texture2D, Rectangle>(texture, source); iconFiles.Remove(name); icons.Remove(name); }
        static readonly Dictionary<string, KeyValuePair<Texture2D, Rectangle>> iconTextures = new Dictionary<string, KeyValuePair<Texture2D, Rectangle>>(StringComparer.OrdinalIgnoreCase);
        // A game icon name (e.g. "Feat.<key>", "armors.12") answered with a mod's picture (Icons.Replace).
        internal static void IconAlias(string mod, string name, string file) { if (aliases.Set(mod, name, file)) { iconFiles[name] = file; iconTextures.Remove(name); icons.Remove(name); } }
        static readonly OwnedStack<string> aliases = Stacks.Make<string>("game icon");     // name -> file
        static bool Ours(string name) { return name.StartsWith("works:", StringComparison.Ordinal) || aliases.Contains(name); }
        internal static void ItemIcon(string code, string icon, string mod) { itemIcons.Set(mod, code, icon); }

        // A mod switched off or reloaded: its texture replacements go back to the game's own (dropped from the game's
        // cache, so the next request loads the original), its item icons, replaced game icons and its own icon names
        // (Icons.Add) too. Reloaded: Load and the texture pack put them back.
        internal static void Forget(string mod)
        {
            // Another mod's replacement for the same texture comes back (Apply puts it in); none: the game's own.
            foreach (var c in replaced.Forget(mod))
            {
                if (c.HasValue || !Ready() || !cache.Contains(c.Key)) continue;
                var shown = entryObject.GetValue(cache[c.Key]);
                if (shown != null && (ours.Contains(shown as Texture2D) || files.Values.Contains(shown as Texture2D))) cache.Remove(c.Key);
            }
            itemIcons.Forget(mod);
            foreach (var c in aliases.Forget(mod)) { icons.Remove(c.Key); iconTextures.Remove(c.Key); if (c.HasValue) iconFiles[c.Key] = c.Value; else iconFiles.Remove(c.Key); }
            // Its own icon names (Icons.Add, "works:<mod>:<id>"): a texture it gave may be disposed with its code.
            var own = "works:" + mod + ":";
            foreach (var name in iconTextures.Keys.Concat(iconFiles.Keys).Concat(icons.Keys).Where(n => n.StartsWith(own, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList())
            { iconTextures.Remove(name); iconFiles.Remove(name); icons.Remove(name); }
            dirty = true;
        }
        internal static bool Replaces(string mod) { return replaced.Has(mod); }

        static readonly FieldInfo IconSize = typeof(c3i).GetField("a");
        static readonly ConstructorInfo PieceCtor = typeof(abu).GetConstructors().First(c => c.GetParameters().Length == 3);
        static object IconFor(string name)
        {
            object made;
            if (icons.TryGetValue(name, out made)) return made;
            string file;
            KeyValuePair<Texture2D, Rectangle> tex;
            Texture2D t; Rectangle part;
            if (iconTextures.TryGetValue(name, out tex)) { t = tex.Key; part = tex.Value; if (t == null || t.IsDisposed) return null; }
            else
            {
                if (!iconFiles.TryGetValue(name, out file)) return null;
                t = Load(file);
                if (t == null) return null;     // graphics not up yet: try again next time
                part = new Rectangle(0, 0, t.Width, t.Height);
            }
            var icon = new c3i();
            IconSize.SetValue(icon, new esj(33, 33));     // c3i.a: the game's icon cell (bj8.a); a field/method name clash
            icon.b.Add((abu)PieceCtor.Invoke(new object[] { t, part, 1f }));     // abu(Texture2D, Rectangle, float)
            icons[name] = icon;
            return icon;
        }

        // ejh.b(name): any icon by name.
        static bool IconByName(string __0, ref c3i __result)
        { try {
            if (__0 == null || !Ours(__0)) return true;
            __result = IconFor(__0) as c3i;
            return false;
        } catch (Exception ex_) { PatchGuard.Failed("Assets.IconByName", ex_); return true; }
    }

        // ejh.a(item): an item's icon.
        static bool ItemIconOf(coh __0, ref c3i __result)
        { try {
            string name;
            if (__0 == null || __0.Definition == null || itemIcons.Count == 0 || !itemIcons.TryGet(__0.Definition.a5() ?? "", out name)) return true;
            if (!Ours(name)) return true;     // a game icon name: the game looks it up (a3 below answers it)
            var icon = IconFor(name) as c3i;
            if (icon == null) return true;
            __result = icon;
            return false;
        } catch (Exception ex_) { PatchGuard.Failed("Assets.ItemIconOf", ex_); return true; }
    }

        // bk3.a3(): an item definition's icon name, which most of the game passes to ejh.b. The mod's icon for
        // registered item codes. The quick-slot proxy saves the name it copies in ejh.a(av) (CP:I): there the game's own
        // name is put back, so saves only ever hold stock icon names.
        [ThreadStatic] static bool stockName;
        static bool IconNameOf(bk3 __instance, ref string __result)
        { try {
            string name;
            if (stockName || itemIcons.Count == 0 || !itemIcons.TryGet(__instance.a5() ?? "", out name) || (Ours(name) && IconFor(name) == null)) return true;
            __result = name;
            return false;
        } catch (Exception ex_) { PatchGuard.Failed("Assets.IconNameOf", ex_); return true; }
    }

        static void ProxyIconCopied(av __0)
        {
            var item = __0 == null ? null : __0.b9() as coh;
            string given;
            if (item == null || item.Definition == null || __0.i == null) return;
            if (!__0.i.StartsWith("works:", StringComparison.Ordinal) && !(itemIcons.TryGet(item.Definition.a5() ?? "", out given) && given == __0.i)) return;     // a game icon name given with Icons.SetItemIconName: the item's own instead
            stockName = true;
            try { __0.i = item.Definition.a3(); } finally { stockName = false; }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(AssetStore).GetMethod(n, any));
            var unload = typeof(a4q).GetMethods(any).First(x => x.IsStatic && x.Name == "a" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType == entryType);
            harmony.Patch(unload, prefix: m("Unloading"));
            harmony.Patch(typeof(ejh).GetMethod("b", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string), typeof(cne) }, null), prefix: m("IconByName"));
            harmony.Patch(typeof(ejh).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(coh), typeof(cne) }, null), prefix: m("ItemIconOf"));
            harmony.Patch(typeof(bk3).GetMethod("a3", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null), prefix: m("IconNameOf"));
            harmony.Patch(typeof(ejh).GetMethods(BindingFlags.Static | BindingFlags.Public).First(x => x.Name == "a" && x.GetParameters().Length == 3 && x.GetParameters()[0].ParameterType == typeof(av)), postfix: m("ProxyIconCopied"));
            // Before a menu background is made (the main menu can be built before the first update).
            harmony.Patch(typeof(czo).GetMethods(any).First(x => x.IsStatic && x.Name == "a" && x.ReturnType == typeof(bg1) && x.GetParameters().Length == 1), prefix: m("BeforeBackground"));
        }

        static void BeforeBackground() { try { Apply(); } catch (Exception ex) { Log.Warn("assets: " + ex.Message); } }
    }
}

namespace UnderRailWorks.Internal
{
    // A file a mod names (an icon, a song, a sound): inside its own folder ("../" or an absolute path is refused: a
    // mod's content can't reach other files), and said at once when it isn't there (not only when it is first used).
    static class ModFiles
    {
        internal static string Resolve(WorksMod mod, string file, string what)
        {
            if (string.IsNullOrEmpty(file)) throw new ArgumentException(what + ": no file named");
            var root = System.IO.Path.GetFullPath(mod.Info.Folder).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
            var full = System.IO.Path.GetFullPath(System.IO.Path.Combine(mod.Info.Folder, file));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException(what + ": " + file + " is outside the mod's folder");
            if (!System.IO.File.Exists(full)) Log.Write("mods: " + mod.Id + ": " + what + ": no file " + file);
            return full;
        }
    }
}
