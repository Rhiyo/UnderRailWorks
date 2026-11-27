// UnderRailWorks: the game's character creation screen while it makes a new character (iw, kind a9m.c; level-ups use
// the same screen with a9m.b and aren't this). The character being made (e3q, iw.g()) holds its unspent points
// itself (abilities e3q.g()/b(n), skills h()/d(n), feats j()/f(n)); the screen's tabs change it directly:
// - an ability row (c3p) raises while points are left and the base is below aiy.x at level 1 (a mutant can't raise
//   av8), lowers down to aiy.y (CharacterRules' range when a mod changed it);
// - a skill row (b0a) raises while points are left and the base is below csn.a(level); the page (bda) lists a skill
//   only when its DLC is null or on (dk2.b);
// - the feat list (eis) offers a feat that is enabled, visible, purchasable, not veteran below aiy.bk, its DLC owned,
//   not barred for mutants, and whose requirements the character meets (ai8.d); taking one: an2.d(type), one feat less.
// After changes the screen is rebuilt (iw.f(): every tab made again from the character).
// Opened: after h1.a(), which makes a new game's screen and shows it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    [Preview("built for DevTools so far")]
    public sealed class CharacterCreation
    {
        internal readonly iw Screen;
        e3q Sheet { get { return Screen.g(); } }
        internal CharacterCreation(iw screen) { Screen = screen; }

        // The creation screen making a new character now, or null.
        public static CharacterCreation Current
        {
            get { var s = UiPopups.Screen() as iw; return s != null && s.h() == a9m.c ? new CharacterCreation(s) : null; }
        }

        public string Name { get { return Sheet.Name; } set { Sheet.Name = value ?? ""; } }
        public int Level { get { return Sheet.Level; } }
        public int AbilityPoints { get { return Sheet.g(); } }
        public int SkillPoints { get { return Sheet.h(); } }
        public int FeatPoints { get { return Sheet.j(); } }

        public IList<string> AbilityNames { get { return Sheet.BaseAbilities.Select(a => a.Name).ToList(); } }
        // The skills its page shows (an expansion's only while that expansion is on in this game).
        public IList<string> SkillNames { get { return Sheet.Skills.Where(Shown).Select(s => s.Name).ToList(); } }
        public int BaseAbility(string name) { var a = Ability(name); return a == null ? 0 : a.f(); }
        public int BaseSkill(string name) { var s = Skill(name); return s == null ? 0 : s.f(); }
        public IList<string> Feats { get { return Sheet.Feats.Select(f => f.Name).ToList(); } }

        // One point, as the row's + / - would (false: the screen wouldn't allow it).
        public bool RaiseAbility(string name)
        {
            var a = Ability(name);
            if (a == null || Sheet.g() <= 0 || (a is av8 && Sheet.b(d8o.t))) return false;
            if (a.f() >= (Sheet.Level != 1 ? 99 : CharacterRules.AbilityMaxAtCreation)) return false;
            ((TimelapseVertigo.Rules.Characters.Stat<int>)a).a(a.f() + 1); Sheet.b(Sheet.g() - 1); Sheet.bl();
            return true;
        }
        public bool LowerAbility(string name)
        {
            var a = Ability(name);
            if (a == null || a.f() <= CharacterRules.AbilityMinAtCreation) return false;
            ((TimelapseVertigo.Rules.Characters.Stat<int>)a).a(a.f() - 1); Sheet.b(Sheet.g() + 1); Sheet.bl();
            return true;
        }
        public bool RaiseSkill(string name)
        {
            var s = Skill(name);
            if (s == null || Sheet.h() <= 0 || s.f() >= SkillCap) return false;
            ((TimelapseVertigo.Rules.Characters.Stat<int>)s).a(s.f() + 1); Sheet.d(Sheet.h() - 1); Sheet.bl();
            return true;
        }
        // The highest base a skill can have at this level.
        public int SkillCap { get { return csn.a(Sheet.Level); } }

        // Feats the list would let it take now (display names), and taking one.
        public IList<string> FeatsAvailable { get { return Takeable().Select(f => f.Name).OrderBy(n => n).ToList(); } }
        public bool TakeFeat(string name)
        {
            if (Sheet.j() <= 0) return false;
            var feat = Takeable().FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(ck.a(f.GetType()), name, StringComparison.OrdinalIgnoreCase));
            if (feat == null || !Sheet.Feats.d(feat.GetType())) return false;
            Sheet.f(Sheet.j() - 1); Sheet.bl();
            return true;
        }

        // Shows the changes (every tab made again from the character). Changes made in CharacterCreationOpened are
        // shown without it.
        public void Refresh() { try { if (Rebuild != null) Rebuild.Invoke(Screen, null); } catch (Exception ex) { Log.Write("creation: refresh: " + (ex.InnerException ?? ex).Message); } }
        // Its Accept button (its checks: a name, every point spent; if they fail the game's own message shows).
        public void Accept() { try { if (AcceptClick != null) AcceptClick.Invoke(Screen, new object[] { null, null }); } catch (Exception ex) { Log.Write("creation: accept: " + (ex.InnerException ?? ex).Message); } }

        to Ability(string name) { return Sheet.BaseAbilities.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)); }
        csn Skill(string name) { return Sheet.Skills.FirstOrDefault(s => Shown(s) && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)); }
        static bool Shown(csn s) { return s.DLC == null || dk2.b(s.DLC); }     // as the skills page (bda) lists them
        IEnumerable<ai8> Takeable()
        {
            var c = Sheet;
            return ck.b().Where(f => f.Enabled && f.Visible && f.Purchasable && !c.Feats.a(f) && (c.Level > aiy.bk || !f.Veteran)
                && (f.DLC == null || dk2.b(f.DLC)) && (f.IsAvailableToMutant || !c.b(d8o.t)) && f.d(c));
        }

        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly MethodInfo Rebuild = typeof(iw).GetMethod("f", Inst, null, Type.EmptyTypes, null);
        static readonly MethodInfo AcceptClick = typeof(iw).GetMethod("b", Inst, null, new[] { typeof(object), typeof(b25) }, null);
    }

    public static partial class GameEvents
    {
        // The creation screen for a new character was just made (a new game, or World.OpenCharacterCreation). Change it
        // through the CharacterCreation given; the screen then shows the changes. Not for level-ups.
        [Preview("built for DevTools so far")] public static readonly Hook<Action<CharacterCreation>> CharacterCreationOpened = new Hook<Action<CharacterCreation>>("CharacterCreationOpened");
    }
}

namespace UnderRailWorks.Internal
{
    static class CreationHooks
    {
        // After h1.a() (a new game's creation: it makes the screen, iw kind a9m.c, and shows it). A postfix on iw's
        // constructor never ran (measured: patched, not called).
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            harmony.Patch(typeof(h1).GetMethod("a", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null),
                postfix: new HarmonyLib.HarmonyMethod(typeof(CreationHooks).GetMethod("Shown", BindingFlags.Static | BindingFlags.NonPublic)));
        }

        static void Shown()
        {
            if (!GameEvents.CharacterCreationOpened.Any) return;
            try
            {
                var c = CharacterCreation.Current;
                if (c == null) return;
                GameEvents.CharacterCreationOpened.Run(h => h(c));
                c.Refresh();
            }
            catch (Exception ex) { PatchGuard.Failed("CreationHooks.Shown", ex); }
        }
    }
}
