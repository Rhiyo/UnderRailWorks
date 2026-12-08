// UnderRailWorks: item definitions (stats), new items, tooltips. The game's side (measured from its code;
// research notes, not in the repo: items-stores.md):
// - Every stat is on the item's definition (bk3: weapons bke, armour eya...). Items made from a data file ("library"
//   items: stores, loot, scripts) share one cached definition per path (ez2's cache, filled by ez2.b(path, bool)) and
//   save only the path; crafted items carry their own copy (saved whole).
// - So editing a library definition reaches every such item and is never saved (Items.EditDefinition); a crafted copy
//   or an item made unique (Item.MakeUnique) keeps its own definition, saved as stock types.
// - New items (Items.Add): a definition cloned from a stock one, answered by ez2.b for the path works\<mod id>\<id> (the mod id lower-cased). A
//   save holds that path only; without the mod the stock game still loads it (the item shows as "Unknown" with no
//   stats), and keeps the path, so reinstalling the mod brings the item back.
// - Tooltips: cq4.a(item, viewer, ...) builds every item tooltip (inventory, trade, loot, crafting preview) as lines of
//   coloured sections (ecs / dl6); Items.EditTooltip adds lines.
//   Items.EditDefinition(this, "weapons\\pistols\\...", d => { d.CritChance += 0.05; d.Name = "Lucky Pistol"; });
//   var path = Items.Add(this, "stimpack", "consumables\\medicine\\healthhypo", d => { d.Name = "Stim"; d.Value = 300; });
//   Items.EditTooltip(this, tip => tip.AddLine("Sells for " + tip.Item.Value, Color.Gold));
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using TimelapseVertigo.Rules.Combat;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // A weapon's damage of one type, from Min to Max.
    public struct DamageRange
    {
        public string Type { get; set; }     // Mechanical, Heat, Cold, Electricity, Acid, Energy, Bio
        // The lowest damage of this type.
        public int Min { get; set; }
        // The highest damage of this type.
        public int Max { get; set; }
    }

    // An item's definition: what every item of its kind shares (a library definition), or one item's own copy.
    public sealed class ItemDefinition
    {
        internal readonly bk3 Game;
        // Two wrappers of the same game object are equal (Works makes a new one on each call): fine as dictionary keys.
        public override bool Equals(object obj) { var o = obj as ItemDefinition; return o != null && ReferenceEquals(o.Game, Game); }
        public override int GetHashCode() { return Game == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Game); }
        public static bool operator ==(ItemDefinition a, ItemDefinition b) { return ReferenceEquals(a, b) || (!ReferenceEquals(a, null) && a.Equals(b)); }
        public static bool operator !=(ItemDefinition a, ItemDefinition b) { return !(a == b); }
        internal ItemDefinition(bk3 d) { Game = d; }
        // The code the game counts and takes items by (e.g. "currency.sc"; Inventory.Count, Inventory.Take).
        public string Code { get { return Game.a5(); } set { Game.k(value); } }
        // The shown name ("Unknown" when the file has none).
        public string Name { get { return Game.az(); } set { Game.g(value); } }
        // The description text shown in its tooltip.
        public string Description { get { return Game.a0(); } set { Game.i(value); } }
        // The icon's name ("Atlas.cell" or an Icons.Add name). Reading it gives the name the game uses now: an
        // Icons.SetItemIconName (or SetItemIcon) for the definition's code comes first, so while one is set, setting this
        // shows no change. Setting it changes this definition only: every item sharing a library definition
        // (Items.EditDefinition, Items.Add; not saved), or one item's own copy (crafted, Item.MakeUnique), which a save
        // keeps with the name in it (give such a copy only the game's icon names: without the mod, the stock game
        // looks the name up in its own atlases). For every item with a code, use Icons.SetItemIconName instead: never
        // saved, gone when the mod is reloaded or switched off.
        public string Icon { get { return Game.a3(); } set { Game.f(value); } }
        // The value of one item in full condition (Item.Value scales it by condition). Null: the game works it out from
        // the definition instead (its value calculation).
        public double? Value { get { return Game.bf(); } set { Game.b(value); } }
        // The weight of one item (rounded to 2 decimals when set).
        public double Weight { get { return Game.a4(); } set { Game.h(value); } }
        // How many fit in one stack.
        public int MaxStack { get { return Game.be(); } set { Game.f(value); } }
        // Whether it's a weapon definition: the weapon stats below apply.
        public bool IsWeapon { get { return Game is bke; } }
        // Whether it's an armour definition: Resistances, SetResistance and ArmorPenalty apply.
        public bool IsArmor { get { return Game is eya; } }

        // Weapons (0 / empty otherwise): the damage ranges, one per damage type. Setting it on another kind of item
        // does nothing. Throws ArgumentException for a Type that isn't a damage type name (any case: Mechanical, Heat,
        // Cold, Electricity, Acid, Energy, Bio...), before anything changes.
        public IList<DamageRange> Damage
        {
            get { var w = Game as bke; return w == null ? new List<DamageRange>() : w.l().Select(a => new DamageRange { Type = a.DamageType.ToString(), Min = a.LowerBoundary, Max = a.UpperBoundary }).ToList(); }
            set
            {
                var w = Game as bke; if (w == null || value == null) return;
                var ranges = value.Select(r => new a1q { DamageType = DamageTypeOf(r.Type), LowerBoundary = r.Min, UpperBoundary = r.Max }).ToList();
                var list = w.l(); list.Clear(); list.AddRange(ranges);
            }
        }
        // A damage type by name, any case ("heat"); ArgumentException for any other text (a number too).
        internal static DamageType DamageTypeOf(string name)
        {
            DamageType t;
            if (string.IsNullOrEmpty(name) || char.IsDigit(name.Trim()[0]) || !Enum.TryParse(name.Trim(), true, out t) || !Enum.IsDefined(typeof(DamageType), t))
                throw new ArgumentException("unknown damage type \"" + name + "\" (" + string.Join(", ", Enum.GetNames(typeof(DamageType))) + ")");
            return t;
        }
        // Weapons (0 otherwise; setting does nothing): action points per attack.
        public int ActionPoints { get { var w = Game as bke; return w == null ? 0 : w.v(); } set { var w = Game as bke; if (w != null) w.a(value); } }
        // Weapons (0 otherwise; setting does nothing): critical hit chance as a fraction (0.05 = 5%).
        public double CritChance { get { var w = Game as bke; return w == null ? 0 : w.ai(); } set { var w = Game as bke; if (w != null) w.f(value); } }
        // Weapons (0 otherwise; setting does nothing): the critical damage bonus as the game stores it (WI:CDB, a
        // fraction; 1.0 when the file sets none).
        public double CritDamage { get { var w = Game as bke; return w == null ? 0 : w.y(); } set { var w = Game as bke; if (w != null) w.c(value); } }
        // Weapons (0 otherwise; setting does nothing): the strength it asks for (WI:MS).
        public int MinStrength { get { var w = Game as bke; return w == null ? 0 : w.i(); } set { var w = Game as bke; if (w != null) w.b(value); } }

        // Armour: threshold and resistance (percent) per damage type name (empty for other items). A copy: change it
        // with SetResistance.
        public IDictionary<string, Resistance> Resistances
        {
            get
            {
                var a = Game as eya; var r = new Dictionary<string, Resistance>();
                if (a != null) foreach (var d in a.i()) r[d.b().ToString()] = new Resistance { Threshold = d.a(), Percent = (int)Math.Round(d.c() * 100) };
                return r;
            }
        }
        // Armour: sets (or adds) the threshold and resistance (percent) for one damage type ("Heat"...). Does nothing
        // on other items; throws ArgumentException for an unknown damage type name (any case is taken).
        public void SetResistance(string type, int threshold, int percent)
        {
            var a = Game as eya; if (a == null) return;
            var t = DamageTypeOf(type);
            var list = a.i();
            int i = list.FindIndex(d => d.b() == t);
            var v = i >= 0 ? list[i] : new du2();
            v.a(t); ResistanceThreshold.Invoke(v, threshold, out v); v.a(percent / 100.0);
            if (i >= 0) list[i] = v; else list.Add(v);
        }
        // Armour: the armour penalty (percent; the game's encumbrance). 0 for other items, where setting does nothing.
        public double ArmorPenalty { get { var a = Game as eya; return a == null ? 0 : a.h() * 100; } set { var a = Game as eya; if (a != null) a.b(value / 100.0); } }
    }

    // An item's tooltip while it is built (Items.EditTooltip's argument): the item, and lines, values and separators a
    // mod adds.
    public sealed class ItemTooltip
    { internal ItemTooltip() { }
        internal ecs Game;
        // The item the tooltip is for.
        public Item Item { get; internal set; }
        // ecs.a (the lines) and dl6.a (a line's sections) clash with method names: read by reflection.
        static readonly FieldInfo LinesField = typeof(ecs).GetField("a");
        static readonly FieldInfo SectionsField = typeof(dl6).GetField("a");
        List<dl6> Lines { get { return (List<dl6>)LinesField.GetValue(Game); } }
        // Whether it is built while a trade is open (the game passes the merchant): then true for every item's tooltip,
        // the player's own too, not only the merchant's goods.
        public bool InTrade { get; internal set; }
        // How many lines it has so far (separators count).
        public int LineCount { get { return Lines.Count; } }
        // The text of a line (its sections joined).
        public string Line(int index) { var s = SectionsField.GetValue(Lines[index]) as System.Collections.IEnumerable; return s == null ? "" : string.Concat(s.Cast<bph>().Select(x => x.b)); }
        // Adds a line at the end, in the game's light grey (its tooltip text colour).
        public void AddLine(string text) { AddLine(text, Color.LightGray); }
        // Inserts a line before index (clamped to 0..LineCount), in the game's light grey.
        public void InsertLine(int index, string text) { InsertLine(index, text, Color.LightGray); }
        // Adds a line at the end in a colour of the mod's.
        public void AddLine(string text, Color color) { Lines.Add(cq4.a(text, color, null)); }
        // Inserts a line before index (clamped to 0..LineCount) in a colour of the mod's.
        public void InsertLine(int index, string text, Color color) { var l = Lines; l.Insert(Math.Max(0, Math.Min(index, l.Count)), cq4.a(text, color, null)); }
        // "label: value" in the game's two colours (grey label, white value).
        public void AddValue(string label, string value) { Lines.Add(cq4.a(label + ": ", Color.LightGray, value, Color.White)); }
        // Adds an empty line at the end (a gap between lines).
        public void AddSeparator() { Lines.Add(new dl6()); }
        // Removes the line at index; does nothing for an index out of range.
        public void RemoveLine(int index) { var l = Lines; if (index >= 0 && index < l.Count) l.RemoveAt(index); }
        // The first line containing text (-1: none), e.g. to insert after the value line.
        public int Find(string text) { for (int i = 0; i < Lines.Count; i++) if (Line(i).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0) return i; return -1; }
    }

    public static partial class Items
    {
        // The shared definition of the items made from path (loaded if needed); null if there's no such item. Edits
        // here reach every such item and last until the game closes; use EditDefinition to apply them every start.
        public static ItemDefinition Definition(string path) { var d = ez2.b(path); return d == null ? null : new ItemDefinition(d); }

        // Edits path's shared definition whenever the game loads it (and now, if it has). Never saved.
        public static void EditDefinition(WorksMod mod, string path, Action<ItemDefinition> edit) { ItemHooks.Edit(mod.Id, path, edit); }

        // A new kind of item: a copy of basePath's definition, edited, with the code "works.<mod id>.<id>" (the mod id
        // lower-cased). Returns its path ("works\<mod id>\<id>") for Inventory.Add, stores, loot and content packs. See
        // the file's header on saves. Throws ArgumentException for an id that is empty or has '.', ':', '\', '/' or
        // spaces.
        public static string Add(WorksMod mod, string id, string basePath, Action<ItemDefinition> edit) { return ItemHooks.Define(mod.Id, ModIds.CheckContentId("item", id), basePath, edit); }
        // The code a mod's item gets from Items.Add ("works.<mod id, lower case>.<id>"), for what takes a code
        // (Icons.SetItemIcon, Inventory.Count, RecipeSlot.Item, Item.Code). Needs no game data: usable in Load, also
        // before Items.Add. Throws ArgumentException for an id Items.Add would refuse.
        public static string CodeOf(WorksMod mod, string id) { if (mod == null) throw new ArgumentNullException("mod"); return ModIds.ItemCode(mod.Id, ModIds.CheckContentId("item", id)); }
        // The path a mod's item gets from Items.Add ("works\<mod id, lower case>\<id>"), as Items.Add returns it.
        public static string PathOf(WorksMod mod, string id) { if (mod == null) throw new ArgumentNullException("mod"); return ModIds.ItemPath(mod.Id, ModIds.CheckContentId("item", id)); }

        // A new item of path (a stock or mod path, as Inventory.Add takes them), stacks of it, in no inventory yet: for
        // Inventory.Put, Container.Put or a recipe's make function (Crafting.AddRecipe), after editing it if wanted
        // (Item.MakeUnique). Not Items.Add, which defines a new kind of item. Null for an unknown path or stacks below 1.
        public static Item Create(string path, int stacks = 1)
        {
            if (path == null || stacks < 1) return null;
            var item = ez2.a(path);
            if (item == null) return null;
            item.Stacks = stacks;
            return new Item(item);
        }

        // Edits every item tooltip as it's built (every window that shows them): edit gets the ItemTooltip (its Item,
        // InTrade), to add, insert or remove lines. Taken back with Items.RemoveTooltipEdit; gone when the mod is reloaded or switched
        // off. An edit that throws is reported as the mod's error; 10 failures in a row switch it off (as hook handlers).
        public static void EditTooltip(WorksMod mod, Action<ItemTooltip> edit) { ItemHooks.Tooltips.Add(mod, edit); }
        // Takes back an edit given to Items.EditTooltip (the same delegate). Nothing happens if it isn't there.
        public static void RemoveTooltipEdit(WorksMod mod, Action<ItemTooltip> edit) { if (mod == null) throw new ArgumentNullException("mod"); ItemHooks.Tooltips.Remove(edit); }

        // Every item path (as Inventory.Add takes them, e.g. "oddities\\abominationbrain"): the game's data, sorted,
        // then the mods' defined ones (Items.Added); optionally only one kind (paths whose definition doesn't load are
        // then left out). A copy: changing it changes nothing.
        public static IList<string> All(ItemKind? kind = null)
        {
            var paths = GamePaths.Concat(ItemHooks.Defined.Keys);
            if (kind == null) return paths.ToList();
            return paths.Where(p => { bk3 d; try { d = ez2.b(p); } catch { d = null; } return d != null && Item.KindOf(d) == kind; }).ToList();
        }

        // Every new item's path the mods defined.
        public static IList<string> Added { get { return ItemHooks.Defined.Keys.ToList(); } }
    }

    // What sort of item it is (weapon, armour, ammo, consumable...), from its definition.
    public enum ItemKind { Other = 0, Weapon = 1, Armor = 2, Shield = 3, Component = 4, Ammo = 5, Currency = 6, Throwable = 7, Consumable = 8 }

    public sealed partial class Item
    {
        // What sort of item it is (from the definition's class).
        public ItemKind Kind
        {
            get { return KindOf(Game.Definition); }
        }
        internal static ItemKind KindOf(bk3 d)
        {
            {
                if (d is bke) return ItemKind.Weapon;
                if (d is eya) return ItemKind.Armor;
                if (d is b3n) return ItemKind.Shield;
                if (d is a1k) return ItemKind.Component;
                if (d is dgr) return ItemKind.Ammo;
                if (d is a54) return ItemKind.Currency;
                if (d is cdk) return ItemKind.Throwable;
                if (d != null && d.bg()) return ItemKind.Consumable;
                return ItemKind.Other;
            }
        }
        // Quality tier 0 (junk) .. 5, as the game grades it; 0 without a definition.
        public int Tier { get { return Game.Definition == null ? 0 : (int)Game.Definition.bc(); } }
        // How worn it is: durability / max durability (0..1). 1 for anything but weapons, armour and shields, and for
        // indestructible gear.
        public double Condition
        {
            get
            {
                // Only gear wears (the game checks durability on worn and wielded items, skipping indestructible ones, a9());
                // other items keep MaxDurability at 1 and Durability at 0, which isn't "broken".
                var d = Game.Definition;
                var k = Kind;
                if (d == null || d.a9() || (k != ItemKind.Weapon && k != ItemKind.Armor && k != ItemKind.Shield)) return 1;
                var max = Game.MaxDurability;
                return max <= 0 ? 1 : Math.Max(0, Math.Min(1, Game.Durability / max));
            }
        }
        // What it can be used as: the names of the game's capabilities on its definition ("Food", "Medicine"...).
        public IList<string> Uses
        {
            get
            {
                var d = Game.Definition;
                var list = d == null ? null : d.a2();
                return list == null ? new List<string>() : list.Where(kv => kv.Value != null).Select(kv => kv.Value.Name).ToList();
            }
        }
        // mod's value kept on this one item under key (saved with it; the stock game keeps and ignores it); null if not
        // set. Each mod has its own keys (stored as "<mod id, lower case>.<key>"): two mods' "owner" don't meet.
        public object GetValue(WorksMod mod, string key) { return GetGameValue(ValueKey(mod, key)); }
        // Keeps mod's value on this item under key (null removes it), as GetValue. key: letters, digits, '_' and '-'
        // (ArgumentException otherwise). Saved inside the item (II:CP), so the stock game reads it back: only plain
        // values (a number, bool, string, DateTime, Guid); anything else throws ArgumentException (it would make the
        // save unloadable without the mod).
        public void SetValue(WorksMod mod, string key, object value) { SetGameValue(ValueKey(mod, key), value); }
        static string ValueKey(WorksMod mod, string key) { if (mod == null) throw new ArgumentNullException("mod"); return ModIds.Qualified(mod.Id, ModIds.CheckContentId("item value", key)); }
        // Low-level: a value in the item's own property bag by its exact key, the game's included ("Ticks", "Power",
        // "IsSpecialMerchandise": the game reads and changes these itself) and every mod's ("<mod id>.<key>"); null if
        // not set. Prefer GetValue(mod, key) for a mod's own values.
        public object GetGameValue(string key) { var p = Game.CustomProperties; return key == null || p == null || !p.HasProperty(key) ? null : p[key]; }
        // Low-level: sets a value in the item's property bag by its exact key (null removes it), as SetValue (plain
        // values only) but without a mod's prefix: to change one of the game's own values. A game key changes what the
        // game does with the item.
        public void SetGameValue(string key, object value)
        {
            if (key == null) throw new ArgumentNullException("key");
            if (value == null) { Game.CustomProperties.RemoveProperty(key); return; }
            var t = value.GetType();
            if (!(t.IsPrimitive || t == typeof(string) || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(Guid)))
                throw new ArgumentException("Item.SetValue: only plain values (numbers, bool, string, DateTime, Guid), not " + t.FullName);
            Game.CustomProperties[key] = value;
        }
        // Its definition: the shared library one, or its own copy (crafted or MakeUnique). Null if it has none.
        public ItemDefinition Definition { get { return Game.Definition == null ? null : new ItemDefinition(Game.Definition); } }
        // This one item gets its own copy of the definition (as crafted items have), to edit without touching others.
        // Saved whole, with stock types only: the stock game shows it as edited.
        public void MakeUnique() { Game.c(); }
    }
}

namespace UnderRailWorks.Internal
{
    static class ItemHooks
    {
        sealed class Edit_ { public string Mod; public Action<ItemDefinition> Edit; }
        static readonly Dictionary<string, List<Edit_>> edits = new Dictionary<string, List<Edit_>>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Dictionary<string, KeyValuePair<string, Action<ItemDefinition>>> Defined = new Dictionary<string, KeyValuePair<string, Action<ItemDefinition>>>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Hook<Action<ItemTooltip>> Tooltips = new Hook<Action<ItemTooltip>>("Items.EditTooltip");
        [ThreadStatic] static bool inside;

        static string Norm(string p) { return (p ?? "").Replace('/', '\\').Trim('\\'); }

        internal static void Forget(string mod) { foreach (var l in edits.Values) l.RemoveAll(e => e.Mod == mod); }
        internal static void Edit(string mod, string path, Action<ItemDefinition> edit)
        {
            List<Edit_> list;
            if (!edits.TryGetValue(Norm(path), out list)) edits[Norm(path)] = list = new List<Edit_>();
            list.Add(new Edit_ { Mod = mod, Edit = edit });
            // Reloaded code: definitions already loaded keep the first version's edit (edits may add to values).
            if (ModScope.Reloading == mod) return;
            // Already loaded: the cached definition(s) under any spelling of the path.
            foreach (var d in Cached(path)) Apply(mod, edit, d, path);
        }

        internal static string Define(string mod, string id, string basePath, Action<ItemDefinition> edit)
        {
            ModScope.Leaves(mod, "items");
            var path = ModIds.ItemPath(mod, id);
            var code = ModIds.ItemCode(mod, id);
            Defined[path] = new KeyValuePair<string, Action<ItemDefinition>>(Norm(basePath), d => { d.Code = code; if (edit != null) edit(d); });
            return path;
        }

        static void Apply(string mod, Action<ItemDefinition> edit, bk3 d, string path)
        {
            try { edit(new ItemDefinition(d)); }
            catch (Exception ex) { ModErrors.Report(mod, "item definition " + path, ex); }
        }

        static readonly FieldInfo CacheField = typeof(ez2).GetFields(BindingFlags.Static | BindingFlags.NonPublic).FirstOrDefault(f => typeof(System.Collections.IDictionary).IsAssignableFrom(f.FieldType));
        static IEnumerable<bk3> Cached(string path)
        {
            var cache = CacheField == null ? null : CacheField.GetValue(null) as System.Collections.IDictionary;
            if (cache == null) yield break;
            foreach (System.Collections.DictionaryEntry e in cache)
                if (string.Equals(Norm(e.Key as string), Norm(path), StringComparison.OrdinalIgnoreCase) && e.Value is bk3) yield return (bk3)e.Value;
        }

        // ez2.b(path, bool): reads a definition from its file (every load into the cache goes through it).
        static bool Load(string __0, ref bk3 __result)
        {
            KeyValuePair<string, Action<ItemDefinition>> def;
            if (__0 == null || !Defined.TryGetValue(Norm(__0), out def)) return true;
            if (inside) return true;
            inside = true;
            try
            {
                var b = ez2.b(def.Key, false);
                if (b == null) { Log.Write("items: " + __0 + ": no base item " + def.Key); return true; }
                var copy = b.tw();     // the definition's own clone (what crafting uses)
                def.Value(new ItemDefinition(copy));
                __result = copy;
                return false;
            }
            catch (Exception ex) { Log.Warn("items: " + __0 + ": " + ex.Message); return true; }
            finally { inside = false; }
        }

        static void Loaded(string __0, bk3 __result)
        { try {
            List<Edit_> list;
            if (__result == null || __0 == null || inside || !edits.TryGetValue(Norm(__0), out list)) return;
            foreach (var e in list) Apply(e.Mod, e.Edit, __result, __0);
        } catch (Exception ex_) { PatchGuard.Failed("ItemDefinitions.Loaded", ex_); }
    }

        static void Tooltip(coh __0, eg __5, ecs __result)
        { try {
            if (!Tooltips.Any || __0 == null || __result == null) return;
            var tip = new ItemTooltip { Game = __result, Item = new Item(__0), InTrade = __5 != null };
            Tooltips.Run(h => h(tip));
        } catch (Exception ex_) { PatchGuard.Failed("ItemDefinitions.Tooltip", ex_); }
    }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            const BindingFlags st = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(ItemHooks).GetMethod(n, st));
            harmony.Patch(typeof(ez2).GetMethod("b", st, null, new[] { typeof(string), typeof(bool) }, null), prefix: m("Load"), postfix: m("Loaded"));
            harmony.Patch(typeof(cq4).GetMethods(st).First(x => x.Name == "a" && x.ReturnType == typeof(ecs) && x.GetParameters().Length == 9), postfix: m("Tooltip"));
        }
    }

    static class ResistanceThreshold
    {
        static readonly MethodInfo Setter = typeof(du2).GetMethods().FirstOrDefault(x => x.Name == "a" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType == typeof(int));
        internal static void Invoke(du2 v, int threshold, out du2 result) { object boxed = v; if (Setter != null) Setter.Invoke(boxed, new object[] { threshold }); result = (du2)boxed; }
    }
}
