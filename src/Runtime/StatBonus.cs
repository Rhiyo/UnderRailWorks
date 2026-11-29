// UnderRailWorks: stat bonuses as the game's own modifier objects (the "static effects" its feats, gear and status
// effects carry; efk.bl() rebuilds every stat from them). For mod feats and mod status effects.
//   Feats.Add(this, "brawny", "Brawny", "...", bonuses: new[] { StatBonus.Ability("Strength", 1), StatBonus.CarryCapacity(20) });
using System;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // A stat bonus (an ability, a skill, carry capacity...), for mod feats, mod status effects and Stats.Modify.
    public sealed class StatBonus
    {
        internal readonly Func<d3e> Make;
        // A short description of the bonus ("Strength 1", "Carry capacity 20"), for logs and lists.
        public string Text { get; private set; }
        StatBonus(string text, Func<d3e> make) { Text = text; Make = make; }

        // A bonus to a base ability by name: Strength, Dexterity, Agility, Constitution, Perception, Will,
        // Intelligence.
        public static StatBonus Ability(string ability, int amount) { return new StatBonus(ability + " " + amount, () => new ax6(ability, amount)); }
        // A bonus to a skill by name (Guns, Stealth, Persuasion, Lockpicking...).
        public static StatBonus Skill(string skill, int amount) { return new StatBonus(skill + " " + amount, () => new dpw(skill, amount)); }
        // Flat Evasion (a6z), what Character.Defense.Evasion shows; negative lowers it.
        public static StatBonus Evasion(int amount) { return new StatBonus("Evasion " + amount, () => new a6z(amount)); }
        // Flat Dodge (bel), what Character.Defense.Dodge shows; negative lowers it.
        public static StatBonus Dodge(int amount) { return new StatBonus("Dodge " + amount, () => new bel(amount)); }
        // Flat Fortitude (ddl), what Character.Defense.Fortitude shows; negative lowers it.
        public static StatBonus Fortitude(int amount) { return new StatBonus("Fortitude " + amount, () => new ddl(amount)); }
        // Flat Resolve (ciw), what Character.Defense.Resolve shows; negative lowers it.
        public static StatBonus Resolve(int amount) { return new StatBonus("Resolve " + amount, () => new ciw(amount)); }
        // Flat Initiative (b5x), what Character.Initiative shows; negative lowers it.
        public static StatBonus Initiative(int amount) { return new StatBonus("Initiative " + amount, () => new b5x(amount)); }
        // Flat Detection (ds1), what Character.Detection shows; negative lowers it.
        public static StatBonus Detection(int amount) { return new StatBonus("Detection " + amount, () => new ds1(amount)); }
        // Flat health (dxd, the game's ModifyHealthFlat effect); negative lowers it.
        public static StatBonus Health(int amount) { return new StatBonus("Health " + amount, () => new dxd(amount)); }
        // Carry capacity (bgl); negative lowers it.
        public static StatBonus CarryCapacity(int amount) { return new StatBonus("Carry capacity " + amount, () => new bgl(amount)); }
        // Flat psi points (d72); negative lowers them.
        public static StatBonus Psi(int amount) { return new StatBonus("Psi " + amount, () => new d72(amount)); }
        // Flat psi regeneration (emn); negative lowers it.
        public static StatBonus PsiRegeneration(int amount) { return new StatBonus("Psi regeneration " + amount, () => new emn(amount)); }
    }
}
