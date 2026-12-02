// UnderRailWorks: the character-building rules (points at creation and per level, the ability range at creation).
// The game's numbers are constants (aiy: static readonly, which .NET compiles into the methods using them, so they
// can't be changed in place); Works applies a mod's numbers as differences after the game's own steps:
// - e3q.b(): a new character's points (abilities aiy.t, skills aiy.ak * aiy.ai, feats aiy.al) -> postfix adds
//   (rule - game) to the counters m_c / m_d / m_e (saved as plain numbers: the stock game reads them).
// - e3q.a(): each level up (an ability point every aiy.u levels below aiy.bk, aiy.ai skill points, a feat every
//   aiy.am levels) -> postfix adds the difference.
// - The creation screen's ability rows (c3p): "can raise" stops at aiy.x at level 1 (postfix c3p.a()); the minimum is
//   aiy.y when creating (set by e44.a(e3q): postfix sets the rule's).
//   CharacterRules.SkillPointsPerLevel = 50; CharacterRules.AbilityMaxAtCreation = 12;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // The character-building rules mods can change: points at creation and per level, and the ability range at
    // creation.
    public static class CharacterRules
    {
        static int G(string field) { var f = typeof(aiy).GetField(field, BindingFlags.Static | BindingFlags.Public); return f == null ? 0 : (int)f.GetValue(null); }
        internal static readonly int GameAbilityPoints = G("t"), GameSkillPoints = G("ak") * G("ai"), GameFeats = G("al"), GameSkillPerLevel = G("ai"),
            GameAbilityEvery = G("u"), GameFeatEvery = G("am"), GameAbilityMin = G("y"), GameAbilityMax = G("x"), AbilityLevelCap = G("bk");

        // Each rule remembers the mod that set it: two mods setting one rule is logged (the later wins), and a mod's
        // rules go back to the game's when it's reloaded or fails to load.
        static readonly Dictionary<string, KeyValuePair<string, int>> set = new Dictionary<string, KeyValuePair<string, int>>();
        static int Get(string rule, int game) { KeyValuePair<string, int> v; return set.TryGetValue(rule, out v) ? v.Value : game; }
        static void Set(string rule, int value)
        {
            var mod = ModScope.Current ?? "";
            KeyValuePair<string, int> had;
            if (set.TryGetValue(rule, out had) && had.Key != mod && had.Key != "") Log.Write("rules: " + mod + " changes CharacterRules." + rule + " that " + had.Key + " set (" + had.Value + " -> " + value + ")");
            set[rule] = new KeyValuePair<string, int>(mod, value);
        }
        internal static void Forget(string mod) { foreach (var k in set.Where(kv => string.Equals(kv.Value.Key, mod, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList()) set.Remove(k); }

        // A new character's unspent points (the game: 5 ability points over abilities starting at 5, 120 skill points, 2 feats).
        // Each takes effect for characters made after it's set. AbilityPointsAtCreation: the ability points.
        public static int AbilityPointsAtCreation { get { return Get("AbilityPointsAtCreation", GameAbilityPoints); } set { Set("AbilityPointsAtCreation", value); } }
        // A new character's skill points (the game: 120).
        public static int SkillPointsAtCreation { get { return Get("SkillPointsAtCreation", GameSkillPoints); } set { Set("SkillPointsAtCreation", value); } }
        // A new character's feat points (the game: 2).
        public static int FeatsAtCreation { get { return Get("FeatsAtCreation", GameFeats); } set { Set("FeatsAtCreation", value); } }
        // Each level (the game: 40 skill points, an ability point every 4 levels, a feat every 2), applied at each
        // level-up after it's set. SkillPointsPerLevel: skill points per level-up.
        public static int SkillPointsPerLevel { get { return Get("SkillPointsPerLevel", GameSkillPerLevel); } set { Set("SkillPointsPerLevel", value); } }
        // An ability point at every level divisible by this (the game: 4); 0 or less: none. As in the game, none at or
        // above its ability level cap.
        public static int AbilityPointEveryLevels { get { return Get("AbilityPointEveryLevels", GameAbilityEvery); } set { Set("AbilityPointEveryLevels", value); } }
        // A feat point at every level divisible by this (the game: 2); 0 or less: none.
        public static int FeatEveryLevels { get { return Get("FeatEveryLevels", GameFeatEvery); } set { Set("FeatEveryLevels", value); } }
        // The range of each ability on the creation screen (the game: 3 to 10). AbilityMinAtCreation: the lowest a new
        // character's ability can be lowered to (its rows are built with it).
        public static int AbilityMinAtCreation { get { return Get("AbilityMinAtCreation", GameAbilityMin); } set { Set("AbilityMinAtCreation", value); } }
        // The highest a level-1 character's ability can be raised to on the creation screen (the game: 10).
        public static int AbilityMaxAtCreation { get { return Get("AbilityMaxAtCreation", GameAbilityMax); } set { Set("AbilityMaxAtCreation", value); } }
    }
}

namespace UnderRailWorks.Internal
{
    static class CharacterRuleHooks
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        // The decompile's m_c / m_d / m_e (ILSpy adds m_ to names that clash): c, d, e in the game itself, declared on e3q.
        static FieldInfo Field(string name) { const BindingFlags d = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly; return typeof(e3q).GetField("m_" + name, d) ?? typeof(e3q).GetField(name, d); }
        static readonly FieldInfo AbilityPoints = Field("c"), SkillPoints = Field("d"), FeatPoints = Field("e");
        static void Add(FieldInfo f, e3q c, int delta) { if (delta != 0) f.SetValue(c, (int)f.GetValue(c) + delta); }

        static void Created(e3q __instance)
        {
            try
            {
                Add(AbilityPoints, __instance, CharacterRules.AbilityPointsAtCreation - CharacterRules.GameAbilityPoints);
                Add(SkillPoints, __instance, CharacterRules.SkillPointsAtCreation - CharacterRules.GameSkillPoints);
                Add(FeatPoints, __instance, CharacterRules.FeatsAtCreation - CharacterRules.GameFeats);
            }
            catch (Exception ex) { Log.Warn("rules: creation points: " + ex); }
        }

        static void LeveledUp(e3q __instance)
        {
            try { LevelPoints(__instance); } catch (Exception ex) { Log.Warn("rules: level points: " + ex); }
        }
        static void LevelPoints(e3q __instance)
        {
            int level = __instance.Level;
            Func<int, bool> every = n => n > 0 && level % n == 0;
            int gameAbility = level < CharacterRules.AbilityLevelCap && every(CharacterRules.GameAbilityEvery) ? 1 : 0;
            int ruleAbility = level < CharacterRules.AbilityLevelCap && every(CharacterRules.AbilityPointEveryLevels) ? 1 : 0;
            Add(AbilityPoints, __instance, ruleAbility - gameAbility);
            Add(SkillPoints, __instance, CharacterRules.SkillPointsPerLevel - CharacterRules.GameSkillPerLevel);
            Add(FeatPoints, __instance, (every(CharacterRules.FeatEveryLevels) ? 1 : 0) - (every(CharacterRules.GameFeatEvery) ? 1 : 0));
        }

        // c3p.a(): may this ability be raised now (level 1: up to the creation maximum, while points are left).
        static void CanRaise(c3p __instance, ref bool __result)
        {
            if (CharacterRules.AbilityMaxAtCreation == CharacterRules.GameAbilityMax) return;
            try
            {
                var stat = __instance.j();
                var c = stat == null || stat.e() == null ? null : stat.e().re() as e3q;
                if (c == null || c.Level != 1) return;
                if (stat is av8 && c.b(d8o.t)) return;     // the game's exception (Intelligence for some origins), as it decides
                __result = stat.f() < CharacterRules.AbilityMaxAtCreation && c.g() > 0;
            }
            catch (Exception ex) { Log.Warn("rules: " + ex.Message); }
        }

        static readonly Type AbilityTab = typeof(c3p).Assembly.GetType("e44");     // internal to the game: by name
        static readonly FieldInfo Rows = AbilityTab.GetField("m_a", Inst) ?? AbilityTab.GetField("a", Inst);
        static readonly MethodInfo Mode = AbilityTab.GetMethods(Inst).FirstOrDefault(m => m.Name == "d" && m.GetParameters().Length == 0 && m.ReturnType == typeof(a9m));
        // The lowest an ability's row on this screen goes (bbk.v(), what its minus checks in bbk.s()): at creation
        // aiy.y (CharacterRules.AbilityMinAtCreation when a mod set it), on a level-up the value the row was built
        // with (e44 sets each row's minimum to the ability's base when the tab is made: the screen's open or its last
        // rebuild). Null: no ability tab or no row for it on the screen.
        internal static int? RowMinimum(euz screen, to ability)
        {
            if (Rows == null || screen == null || ability == null) return null;
            var stack = new Stack<euz>(); stack.Push(screen);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                if (AbilityTab.IsInstanceOfType(c))
                {
                    var rows = Rows.GetValue(c) as List<c3p>;
                    var row = rows == null ? null : rows.FirstOrDefault(r => ReferenceEquals(r.j(), ability));
                    if (row != null) return row.v();
                }
                foreach (euz child in c.Controls) stack.Push(child);
            }
            return null;
        }

        // e44.a(e3q) built the ability rows: the creation minimum.
        static void RowsBuilt(object __instance)
        {
            if (CharacterRules.AbilityMinAtCreation == CharacterRules.GameAbilityMin || Mode == null) return;
            try
            {
                if ((a9m)Mode.Invoke(__instance, null) != a9m.c) return;
                var rows = Rows.GetValue(__instance) as List<c3p>;
                if (rows != null) foreach (var r in rows) r.e(CharacterRules.AbilityMinAtCreation);
            }
            catch (Exception ex) { Log.Warn("rules: " + ex.Message); }
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(CharacterRuleHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(e3q).GetMethod("b", Inst, null, Type.EmptyTypes, null), postfix: m("Created"));
            harmony.Patch(typeof(e3q).GetMethod("a", Inst, null, Type.EmptyTypes, null), postfix: m("LeveledUp"));
            harmony.Patch(typeof(c3p).GetMethod("a", Inst, null, Type.EmptyTypes, null), postfix: m("CanRaise"));
            harmony.Patch(AbilityTab.GetMethod("a", Inst, null, new[] { typeof(e3q) }, null), postfix: m("RowsBuilt"));
            Log.Write("rules: the game's: abilities " + CharacterRules.GameAbilityPoints + " points, " + CharacterRules.GameAbilityMin + "-" + CharacterRules.GameAbilityMax
                + "; skills " + CharacterRules.GameSkillPoints + " + " + CharacterRules.GameSkillPerLevel + "/level; feats " + CharacterRules.GameFeats + ", every " + CharacterRules.GameFeatEvery
                + " levels; an ability point every " + CharacterRules.GameAbilityEvery + " levels");
        }
    }
}
