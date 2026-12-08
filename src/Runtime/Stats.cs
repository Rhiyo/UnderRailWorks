// UnderRailWorks: changing how the game computes characters' stats.
// - The game rebuilds every stat in efk.bl(): it gathers static effects (d3e) from feats (ai8.cy) and from the
//   character's list z (gear, status effects; not saved) and applies them in phases (abilities, skills, the rest).
//   Stats.Modify handlers add StatBonuses for a character during that rebuild: Works puts them into z for the
//   rebuild and takes them out again, so they are never saved. A handler sees the stats as they were before this
//   rebuild (an ability-based bonus follows a changed ability at the next rebuild).
// - A skill's value is its points x (1 + the best of its related abilities' weight x the ability's factor), plus
//   synergies from other skills; each skill class names those in fi() / fj(). Skills.SetAbilities / SetSynergies
//   replace them for a skill.
//   Stats.Modify.Add(this, s => { if (s.Character.Ability("Strength") >= 8) s.Add(StatBonus.CarryCapacity(20)); });
//   Skills.SetAbilities(this, "Throwing", new Dictionary<string, float> { { "Dexterity", 1f }, { "Strength", 0.5f } });
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TimelapseVertigo.Rules.Characters;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Arguments of Stats.Modify: the character whose stats are being rebuilt; Add gives it a bonus for this rebuild.
    public sealed class StatRebuild
    { internal StatRebuild() { }
        // The character whose stats are being rebuilt (its stats as they were before this rebuild).
        public Character Character { get; internal set; }
        internal readonly List<StatBonus> Added = new List<StatBonus>();
        // Gives the character this bonus for this rebuild only (never saved); null is ignored.
        public void Add(StatBonus bonus) { if (bonus != null) Added.Add(bonus); }
    }

    // How the game computes characters' stats: mods' bonuses during each rebuild (Modify), and rebuilding now.
    public static class Stats
    {
        // A character's stats are being rebuilt (as the game does after any change to them): handlers add
        // StatBonuses for it with StatRebuild.Add. Not run again for a rebuild started inside a handler.
        public static readonly Hook<Action<StatRebuild>> Modify = new Hook<Action<StatRebuild>>("Stats.Modify");
        // Rebuilds a character's stats now (after a mod's rule changed what its handler would add).
        public static void Refresh(Character c) { var d = c == null ? null : c.GameData; if (d != null) d.bl(); }
    }

    // The game's base ability names, as Character.Ability / BaseAbility / SetBaseAbility, CharacterCreation.BaseAbility,
    // StatBonus.Ability and Skills.SetAbilities take them (the game's English names, the same in every language). A
    // misspelt string compiles and reads 0 (with one log line); these don't compile when misspelt. Mods' own abilities
    // (CustomStats.AddBaseAbility) are named by their ids. Constants: a mod compiles the text in.
    public static class AbilityNames
    {
        // "Strength".
        public const string Strength = "Strength";
        // "Dexterity".
        public const string Dexterity = "Dexterity";
        // "Agility".
        public const string Agility = "Agility";
        // "Constitution".
        public const string Constitution = "Constitution";
        // "Perception".
        public const string Perception = "Perception";
        // "Will".
        public const string Will = "Will";
        // "Intelligence".
        public const string Intelligence = "Intelligence";
    }

    // The game's skill names, as Character.Skill / BaseSkill / SetBaseSkill, CharacterCreation.BaseSkill,
    // StatBonus.Skill and Skills.SetAbilities / SetSynergies take them (the game's English names, some with a space:
    // "Heavy Guns"). A misspelt string compiles and reads 0 (with one log line); these don't compile when misspelt.
    // Mods' own skills (CustomStats.AddSkill) are named by their ids. Constants: a mod compiles the text in.
    public static class SkillNames
    {
        // "Guns".
        public const string Guns = "Guns";
        // "Heavy Guns".
        public const string HeavyGuns = "Heavy Guns";
        // "Throwing".
        public const string Throwing = "Throwing";
        // "Crossbows".
        public const string Crossbows = "Crossbows";
        // "Melee".
        public const string Melee = "Melee";
        // "Dodge".
        public const string Dodge = "Dodge";
        // "Evasion".
        public const string Evasion = "Evasion";
        // "Stealth".
        public const string Stealth = "Stealth";
        // "Hacking".
        public const string Hacking = "Hacking";
        // "Lockpicking".
        public const string Lockpicking = "Lockpicking";
        // "Pickpocketing".
        public const string Pickpocketing = "Pickpocketing";
        // "Traps".
        public const string Traps = "Traps";
        // "Mechanics".
        public const string Mechanics = "Mechanics";
        // "Electronics".
        public const string Electronics = "Electronics";
        // "Chemistry".
        public const string Chemistry = "Chemistry";
        // "Biology".
        public const string Biology = "Biology";
        // "Tailoring".
        public const string Tailoring = "Tailoring";
        // "Thought Control" (psi).
        public const string ThoughtControl = "Thought Control";
        // "Psychokinesis" (psi).
        public const string Psychokinesis = "Psychokinesis";
        // "Metathermics" (psi).
        public const string Metathermics = "Metathermics";
        // "Temporal Manipulation" (psi).
        public const string TemporalManipulation = "Temporal Manipulation";
        // "Persuasion".
        public const string Persuasion = "Persuasion";
        // "Intimidation".
        public const string Intimidation = "Intimidation";
        // "Mercantile".
        public const string Mercantile = "Mercantile";
    }

    // The game's damage type names, as Combat.Damage takes them and DamagePart.Type, IncomingDamage and
    // Character.Resistances give them. Combat.Damage throws ArgumentException for a name not among these.
    // Constants: a mod compiles the text in.
    public static class DamageTypes
    {
        // "Mechanical" (bullets, blades, blunt hits; Combat.Damage's default).
        public const string Mechanical = "Mechanical";
        // "Heat".
        public const string Heat = "Heat";
        // "Cold".
        public const string Cold = "Cold";
        // "Electricity".
        public const string Electricity = "Electricity";
        // "Acid".
        public const string Acid = "Acid";
        // "Energy".
        public const string Energy = "Energy";
        // "Bio".
        public const string Bio = "Bio";
    }

    // Skill rules: which abilities and which other skills raise a skill.
    public static class Skills
    {
        // Skill -> weights, per mod: the mod later in the load order wins (the clash logged); a mod's rules go when it
        // is reloaded or switched off, and the next one's come back (OwnedStack).
        internal static readonly OwnedStack<Dictionary<string, float>> Abilities = Stacks.Make<Dictionary<string, float>>("skill abilities");
        internal static readonly OwnedStack<Dictionary<string, float>> Synergies = Stacks.Make<Dictionary<string, float>>("skill synergies");
        internal static void Forget(string mod) { Abilities.Forget(mod); Synergies.Forget(mod); }
        // Which abilities raise a skill, and how much (the game's weights are 1 or less; the best one counts). Another
        // mod's rule for the same skill: the one later in the load order is used (logged). Gone when the mod is reloaded
        // or switched off. Throws ArgumentNullException without a mod, skill or weights.
        public static void SetAbilities(WorksMod mod, string skill, IDictionary<string, float> weights)
        {
            if (mod == null) throw new ArgumentNullException("mod"); if (skill == null) throw new ArgumentNullException("skill"); if (weights == null) throw new ArgumentNullException("weights");
            Abilities.Set(mod.Id, skill, new Dictionary<string, float>(weights, StringComparer.OrdinalIgnoreCase)); Log.Write("stats: " + mod.Id + " sets " + skill + "'s abilities");
        }
        // Which other skills add to it (a share of their points, up to the level's cap). As SetAbilities: the later
        // mod's wins, gone with the mod. Throws ArgumentNullException without a mod, skill or weights.
        public static void SetSynergies(WorksMod mod, string skill, IDictionary<string, float> weights)
        {
            if (mod == null) throw new ArgumentNullException("mod"); if (skill == null) throw new ArgumentNullException("skill"); if (weights == null) throw new ArgumentNullException("weights");
            Synergies.Set(mod.Id, skill, new Dictionary<string, float>(weights, StringComparer.OrdinalIgnoreCase)); Log.Write("stats: " + mod.Id + " sets " + skill + "'s synergies");
        }
    }
}

namespace UnderRailWorks.Internal
{
    static class StatHooks
    {
        static readonly FieldInfo Effects = typeof(efk).GetField("z", BindingFlags.Instance | BindingFlags.NonPublic);
        // Characters in a rebuild now: a handler that rebuilds one again (Stats.Refresh, Feats.Give...) gets the game's
        // rebuild without Works' additions (no endless recursion), and nested rebuilds keep their own lists (__state).
        static readonly HashSet<efk> rebuilding = new HashSet<efk>();

        static void Rebuilding(efk __instance, ref List<RequirementRestrictedElementContainer<d3e>> __state)
        {
            __state = null;
            if (!Stats.Modify.Any || !rebuilding.Add(__instance)) return;
            try
            {
                var c = Combat.OfData(__instance);
                if (c == null) return;
                var r = new StatRebuild { Character = c };
                Stats.Modify.Run(h => h(r));
                if (r.Added.Count == 0) return;
                // bl() starts with ak(), which makes a new effect list when the character's isn't built yet (after every
                // load): build it first, or the additions would go into the list it throws away.
                __instance.ak();
                var list = (List<RequirementRestrictedElementContainer<d3e>>)Effects.GetValue(__instance);
                __state = r.Added.Select(b => new RequirementRestrictedElementContainer<d3e>(b.Make())).ToList();
                list.AddRange(__state);
            }
            catch (Exception ex) { Log.Warn("stats: " + ex.Message); }
            finally { rebuilding.Remove(__instance); }
        }

        static Exception Rebuilt(efk __instance, List<RequirementRestrictedElementContainer<d3e>> __state, Exception __exception)
        {
            if (__state != null) try { var list = (List<RequirementRestrictedElementContainer<d3e>>)Effects.GetValue(__instance); foreach (var x in __state) list.Remove(x); } catch (Exception ex) { Log.Warn("stats: " + ex.Message); }
            return __exception;
        }

        // The seven abilities' classes (bn2's properties: Strength d3m, Dexterity cwu, Agility dqg, Perception eav,
        // Constitution axa, Intelligence av8, Will axr).
        internal static readonly Dictionary<string, Type> AbilityTypes = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            { "Strength", typeof(d3m) }, { "Dexterity", typeof(cwu) }, { "Agility", typeof(dqg) }, { "Perception", typeof(eav) },
            { "Constitution", typeof(axa) }, { "Intelligence", typeof(av8) }, { "Will", typeof(axr) },
        };
        // Skill classes by name: their [a1("Guns")] attribute.
        internal static readonly Dictionary<string, Type> SkillTypes = typeof(csn).Assembly.GetTypes()
            .Where(t => typeof(csn).IsAssignableFrom(t) && !t.IsAbstract)
            .Select(t => new { t, a = t.GetCustomAttributes(typeof(a1), false).OfType<a1>().FirstOrDefault() })
            .Where(x => x.a != null && x.a.Name != null).GroupBy(x => x.a.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().t, StringComparer.OrdinalIgnoreCase);

        static void AbilityBonuses(csn __instance, ref Dictionary<Type, float> __result)
        { try {
            Dictionary<string, float> w;
            if (Skills.Abilities.Count == 0 || !Skills.Abilities.TryGet(__instance.Name, out w)) return;
            var d = new Dictionary<Type, float>();
            foreach (var kv in w) { Type t; if (AbilityTypes.TryGetValue(kv.Key, out t)) d[t] = kv.Value; }
            __result = d;
        } catch (Exception ex_) { PatchGuard.Failed("Stats.AbilityBonuses", ex_); }
    }

        static void SkillSynergies(csn __instance, ref Dictionary<Type, float> __result)
        { try {
            Dictionary<string, float> w;
            if (Skills.Synergies.Count == 0 || !Skills.Synergies.TryGet(__instance.Name, out w)) return;
            var d = new Dictionary<Type, float>();
            foreach (var kv in w) { Type t; if (SkillTypes.TryGetValue(kv.Key, out t)) d[t] = kv.Value; }
            __result = d;
        } catch (Exception ex_) { PatchGuard.Failed("Stats.SkillSynergies", ex_); }
    }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            const BindingFlags inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(StatHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(efk).GetMethod("bl", inst, null, Type.EmptyTypes, null), prefix: m("Rebuilding"), finalizer: m("Rebuilt"));
            // fi() / fj() are virtual: patch the base and every skill class that overrides them.
            foreach (var t in typeof(csn).Assembly.GetTypes().Where(t => typeof(csn).IsAssignableFrom(t)))
            {
                var fi = t.GetMethod("fi", inst | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                var fj = t.GetMethod("fj", inst | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                if (fi != null && !fi.IsAbstract) harmony.Patch(fi, postfix: m("AbilityBonuses"));
                if (fj != null && !fj.IsAbstract) harmony.Patch(fj, postfix: m("SkillSynergies"));
            }

        }
    }
}
