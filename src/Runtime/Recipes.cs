// UnderRailWorks: crafting recipes from mods. A game recipe is a blueprint class (cwp) with named component slots
// (cgo: a requirement, cb6, a label and a count) that builds its result in by(); the character knows blueprints by
// type, saved in the save (PC1:B), so a mod blueprint learned the game's way would break the save for the stock
// game. A mod recipe is Works' own instead: one blueprint object per recipe, added to the crafting window's lists
// when the window builds them (eed.c), known per save in the mod's save data. Crafting it runs the game's own
// crafting (skill checks, components used up, Crafting.Crafted).
//   var r = Crafting.AddRecipe(this, "stim", "Field Stim", "Medicine", "consumables\\medicine\\healthhypo",
//       RecipeSlot.Item("Syringe", "syringe", 20), RecipeSlot.Item("Herb", "cavehopperleg", 10, 2));
//   r.Known = true;            // or r.Learn() from a quest, a book...
// Low-level, the mod's code makes the result (any stock item, e.g. one made unique and edited):
//   Crafting.AddRecipe(this, "tonic", "Strong Tonic", "Medicine", c =>
//       { var i = Items.Create("consumables\\medicine\\healthhypo"); i.MakeUnique();
//         i.Definition.Name = "Strong Tonic"; i.Definition.Code = "mymod.strongtonic"; return i; },
//       RecipeSlot.Item("Syringe", "syringe", 20));
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using TimelapseVertigo.Rules.Crafting;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // A component slot of a mod recipe: one item code or any of several, the skill it needs, optional or not.
    public sealed class RecipeSlot
    { internal RecipeSlot() { }
        internal string Label; internal string[] Codes; internal int Skill, Count; internal bool Optional;
        // A component by item code (Item.Code, e.g. "syringe"), the crafting skill it needs, how many (at least 1).
        public static RecipeSlot Item(string label, string code, int skill = 0, int count = 1) { return new RecipeSlot { Label = label, Codes = new[] { code }, Skill = skill, Count = Math.Max(1, count) }; }
        // A component any of several item codes fill, the crafting skill it needs, how many (at least 1).
        public static RecipeSlot AnyOf(string label, string[] codes, int skill = 0, int count = 1) { return new RecipeSlot { Label = label, Codes = codes, Skill = skill, Count = Math.Max(1, count) }; }
        // Makes the slot optional (the recipe can be crafted with it empty); returns the same slot.
        public RecipeSlot AsOptional() { Optional = true; return this; }
    }

    // A crafting recipe a mod added with Crafting.AddRecipe: its result, category and whether it is known.
    public sealed class ModRecipe
    { internal ModRecipe() { }
        internal WorksMod Owner;
        // "<mod id>.<id>" (the id given to AddRecipe, prefixed with the mod's id, lower-cased).
        public string Id { get; internal set; }
        // The name the crafting window shows.
        public string Name { get; internal set; }
        // The crafting category, as the game's enum names it ("Medicine"...).
        public string Category { get; internal set; }
        // The item path crafting it makes (as Inventory.Add takes them); null when the mod's code makes the result
        // (AddRecipe with a make function).
        public string Result { get; internal set; }
        // How many of Result one craft makes (the result's stack size; default 1). Not used when the mod's code makes the
        // result: its item's own Stacks count.
        public int Count { get; set; } = 1;
        internal Func<RecipeCraft, Item> Make;
        // Whether it is known in a game that hasn't learned or forgotten it yet (default true).
        public bool KnownByDefault { get; set; } = true;
        internal RecipeSlot[] Slots;
        internal object Blueprint;
        string Key { get { return "works_recipe_" + Id; } }
        // Known in the current game (per save; KnownByDefault until learned or forgotten).
        public bool Known
        {
            get { var v = SaveData.Of(Owner).Get<object>(Key, null); return v == null ? KnownByDefault : Convert.ToBoolean(v); }
            set { SaveData.Of(Owner).SetOwn(Key, value); }
        }
        // Makes it known in the current game (saved), as Known = true.
        public void Learn() { Known = true; }
        // Makes it unknown in the current game (saved), as Known = false.
        public void Forget() { Known = false; }
    }

    // One crafting of a mod recipe whose result the mod's code makes (Crafting.AddRecipe with a make function): the
    // recipe, who crafts and the components in its slots.
    public sealed class RecipeCraft
    { internal RecipeCraft() { }
        // The recipe being crafted.
        public ModRecipe Recipe { get; internal set; }
        // The character crafting (null if the game names no one Works finds in the zone).
        public Character Crafter { get; internal set; }
        // The items in the recipe's slots, by slot label (empty optional slots left out). The game uses them up after the
        // result is made; read them, don't change or move them.
        public IDictionary<string, Item> Components { get; internal set; }
    }

    public static partial class Crafting
    {
        internal static readonly List<ModRecipe> Recipes = new List<ModRecipe>();
        // A new crafting recipe, shown in the crafting window while known (ModRecipe.Known). category: Weapons, Armor,
        // Grenades, Ammo, Medicine, Traps, Devices, Processing (any case; ArgumentException for anything else, the
        // crafting window's All filter and numbers included). result: an item
        // path, Count of it per craft. slots: its components (RecipeSlot.Item / AnyOf). Intent-level: built on the
        // overload with a make function (Items.Create(result, Count)).
        public static ModRecipe AddRecipe(WorksMod mod, string id, string name, string category, string result, params RecipeSlot[] slots)
        {
            ModRecipe r = null;
            r = AddRecipe(mod, id, name, category, c =>
            {
                var item = Items.Create(r.Result, Math.Max(1, r.Count));
                if (item == null) Log.Write("recipes: " + r.Id + ": no item " + r.Result);
                return item;
            }, slots);
            r.Result = result;
            return r;
        }
        // Low-level: a crafting recipe whose result make returns, each time it is crafted: a new item (Items.Create; it
        // may be made unique and edited, Item.MakeUnique) that is in no inventory yet. The game then sets its durability
        // to full, uses up the components and puts it in the crafter's bag, as for its own blueprints. The bag stacks
        // items by Code: an edited result keeping its base's code merges into stacks of the stock item, so
        // give it a code of its own (ItemDefinition.Code) after MakeUnique. Null: nothing is made (as with missing
        // components). make also runs for the crafting window's preview of the result (the window builds the result
        // each time its slots change: read from its code, not seen in game yet), so it must not change the game. It
        // runs as the mod; an exception is reported as the mod's error (ModErrors) and makes nothing.
        // Everything else as the overload with an item path; Result is null.
        public static ModRecipe AddRecipe(WorksMod mod, string id, string name, string category, Func<RecipeCraft, Item> make, params RecipeSlot[] slots)
        {
            // By name only: the game's enum also has All (the crafting window's "show all" filter, which no blueprint
            // has: a recipe in it would show under All only) and Enum.TryParse would also take numbers ("3", "99").
            var catName = Enum.GetNames(typeof(BlueprintCategory)).FirstOrDefault(n => n != "All" && string.Equals(n, (category ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (catName == null) throw new ArgumentException("unknown recipe category \"" + category + "\" (one of Weapons, Armor, Grenades, Ammo, Medicine, Traps, Devices, Processing)");
            var cat = (BlueprintCategory)Enum.Parse(typeof(BlueprintCategory), catName);
            if (make == null) throw new ArgumentNullException("make");
            ModIds.CheckContentId("recipe", id);
            var r = new ModRecipe { Owner = mod, Id = ModIds.Qualified(mod.Id, id), Name = name, Category = cat.ToString(), Make = make, Slots = slots ?? new RecipeSlot[0] };
            r.Blueprint = WorksBlueprint.Make(r, cat);
            Recipes.Add(r);
            Text.Set("ItemBlueprints", ((cwp)r.Blueprint).TechnicalName, name);
            return r;
        }
        // Every recipe the mods added (AddRecipe), known or not. A copy.
        public static IList<ModRecipe> ModRecipes { get { return Recipes.ToList(); } }
    }
}

namespace UnderRailWorks.Internal
{
    // The blueprint: an emitted subclass supplies the abstract properties (their getters have obfuscated names, so C#
    // can't override them by name); the rest is here.
    public abstract class WorksBlueprint : cwp
    {
        internal ModRecipe Recipe;
        internal BlueprintCategory Cat;
        public string RecipeName() { return Recipe.Name; }
        // "works_<mod id>_<id>" (ModRecipe.Id's lower-cased mod id): Recipe.Id for Crafting.CraftAs. Never saved (a
        // recipe's being known is in the mod's SaveData).
        public string RecipeTechnicalName() { return "works_" + Recipe.Id.Replace('.', '_'); }
        public cr1 RecipeQuality() { return cr1.c; }
        public BlueprintCategory RecipeCategory() { return Cat; }

        protected override coh by(efk A_0, Dictionary<string, coh> A_1, out string A_2)
        {
            A_2 = null;
            if (!b(A_1)) return null;
            try
            {
                var craft = new RecipeCraft
                {
                    Recipe = Recipe, Crafter = Combat.OfData(A_0),
                    Components = A_1 == null ? new Dictionary<string, Item>() : A_1.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => new Item(kv.Value)),
                };
                Item item = null;
                var mod = Recipe.Owner == null ? null : Recipe.Owner.Id;
                ModScope.As(mod, Recipe.Make, () => item = Recipe.Make(craft));     // as the mod (what it adds is its own)
                return item == null ? null : item.Game;
            }
            catch (Exception ex) { ModErrors.Report(Recipe.Owner == null ? null : Recipe.Owner.Id, "recipe " + Recipe.Id + "'s result", ex); return null; }
        }

        static Type impl;
        internal static object Make(ModRecipe r, BlueprintCategory cat)
        {
            if (impl == null) impl = Emit();
            var bp = (WorksBlueprint)Activator.CreateInstance(impl);
            bp.Recipe = r; bp.Cat = cat;
            foreach (var s in r.Slots)
                bp.Slots[s.Label] = new cgo(new eh0(s.Codes, s.Skill), s.Label, s.Optional, s.Count);
            return bp;
        }

        static Type Emit()
        {
            var module = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("UnderRailWorks.Recipes"), AssemblyBuilderAccess.Run).DefineDynamicModule("UnderRailWorks.Recipes");
            var tb = module.DefineType("WorksBlueprintImpl", TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class, typeof(WorksBlueprint));
            Action<string, string> over = (property, helper) =>
            {
                var getter = typeof(cwp).GetProperty(property, BindingFlags.Instance | BindingFlags.Public).GetGetMethod();
                var m = tb.DefineMethod(getter.Name, MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.Final, getter.ReturnType, Type.EmptyTypes);
                var il = m.GetILGenerator();
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Call, typeof(WorksBlueprint).GetMethod(helper));
                il.Emit(OpCodes.Ret);
                tb.DefineMethodOverride(m, getter);
            };
            over("Name", "RecipeName");
            over("TechnicalName", "RecipeTechnicalName");
            over("Quality", "RecipeQuality");
            over("Category", "RecipeCategory");
            tb.DefineDefaultConstructor(MethodAttributes.Public);
            return tb.CreateType();
        }
    }

    static class RecipeHooks
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly FieldInfo All = typeof(eed).GetField("i", Inst), Craftable = typeof(eed).GetField("j", Inst), Rows = typeof(eed).GetField("k", Inst);
        static readonly MethodInfo CanCraft = typeof(eed).GetMethod("a", Inst, null, new[] { typeof(cwp) }, null);
        static readonly MethodInfo Row = typeof(eed).GetMethod("c", Inst, null, new[] { typeof(cwp) }, null);

        // After eed.c() built the lists from the known blueprints: the known mod recipes, in name order.
        static void Built(eed __instance)
        {
            if (Crafting.Recipes.Count == 0) return;
            try
            {
                var all = (List<cwp>)All.GetValue(__instance);
                var craftable = (List<cwp>)Craftable.GetValue(__instance);
                var rows = (Dictionary<cwp, zt>)Rows.GetValue(__instance);
                foreach (var r in Crafting.Recipes.Where(x => x.Known).OrderBy(x => x.Name, StringComparer.Ordinal))
                {
                    var bp = (cwp)r.Blueprint;
                    if (all.Contains(bp)) continue;
                    int at = all.FindIndex(x => string.CompareOrdinal(x.Name, bp.Name) > 0);
                    all.Insert(at < 0 ? all.Count : at, bp);
                    if ((bool)CanCraft.Invoke(__instance, new object[] { bp })) craftable.Add(bp);
                    rows[bp] = (zt)Row.Invoke(__instance, new object[] { bp });
                }
            }
            catch (Exception ex) { Log.Warn("recipes: " + ex.Message); }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            harmony.Patch(typeof(eed).GetMethod("c", Inst, null, Type.EmptyTypes, null), postfix: new HarmonyLib.HarmonyMethod(typeof(RecipeHooks).GetMethod("Built", BindingFlags.Static | BindingFlags.NonPublic)));
        }
    }
}
