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
    // The character creation screen while it makes a new character (Current), or the same screen on a level-up
    // (LevelUpScreen): its unspent points, abilities, skills and feats.
    [Preview("built for DevTools so far")]
    public sealed class CharacterCreation
    {
        // A new game's character creation was just accepted (see NewCharacter).
        [Preview("multiplayer: built for Co-op so far")] public static readonly Hook<Action<NewCharacter>> Accepted = new Hook<Action<NewCharacter>>("CharacterCreation.Accepted");
        // The creation screen for a new character was just made (a new game, or World.OpenCharacterCreation). Change it
        // through the CharacterCreation given; the screen then shows the changes. Not for level-ups.
        [Preview("built for DevTools so far")] public static readonly Hook<Action<CharacterCreation>> Opened = new Hook<Action<CharacterCreation>>("CharacterCreation.Opened");
        // A character file is about to be written (path: the .char; the game's export, NewCharacter.ExportTo or
        // Character.ExportTo): write what should travel with it into CharacterData. That data is the player's: it isn't
        // written next to another character's sheet (Character.ExportTo on someone else).
        public static readonly Hook<Action<string>> Exporting = new Hook<Action<string>>("CharacterCreation.Exporting");
        // A new game started with an imported character that brought mods' CharacterData (its .works.json side file):
        // the data is there now. Fires when that game's first zone has loaded; not for an import without such data.
        public static readonly Hook<Action> Imported = new Hook<Action>("CharacterCreation.Imported");

        internal readonly iw Screen;
        e3q Sheet { get { return Screen.g(); } }
        internal CharacterCreation(iw screen) { Screen = screen; }

        // The creation screen making a new character now, or null.
        public static CharacterCreation Current
        {
            get { var s = UiPopups.Screen() as iw; return s != null && s.h() == a9m.c ? new CharacterCreation(s) : null; }
        }

        // The same screen after a level-up (the player spending new points), or null. Its values start where the
        // character is; Accept needs every point spent, as the game's.
        [Preview("multiplayer: built for Co-op so far")]
        public static CharacterCreation LevelUpScreen
        {
            get
            {
                // In a game the screen is a child of the in-game screen (ci3.a(a9m): aox), not a screen of its own.
                var top = UiPopups.Screen();
                var s = top as iw ?? (top == null ? null : top.Controls.OfType<iw>().LastOrDefault());
                return s != null && s.h() == a9m.b ? new CharacterCreation(s) : null;
            }
        }
        // This is the level-up screen (LevelUpScreen), not a new character's.
        public bool IsLevelUp { get { return Screen.h() == a9m.b; } }

        // The character's name (setting null sets "").
        public string Name { get { return Sheet.Name; } set { Sheet.Name = value ?? ""; } }
        // The character's level (1 for a new character unless changed).
        public int Level { get { return Sheet.Level; } }
        // Unspent ability points.
        public int AbilityPoints { get { return Sheet.g(); } }
        // Unspent skill points.
        public int SkillPoints { get { return Sheet.h(); } }
        // Unspent feat points.
        public int FeatPoints { get { return Sheet.j(); } }

        // The names of the character's base abilities, as the game names them.
        public IList<string> AbilityNames { get { return Sheet.BaseAbilities.Select(a => a.Name).ToList(); } }
        // The skills its page shows (an expansion's only while that expansion is on in this game).
        public IList<string> SkillNames { get { return Sheet.Skills.Where(Shown).Select(s => s.Name).ToList(); } }
        // An ability's base value (before bonuses), by name (any case); 0: no such ability.
        public int BaseAbility(string name) { var a = Ability(name); return a == null ? 0 : a.f(); }
        // A skill's base value (points spent), by name (any case); 0: no such skill, or one the page doesn't show.
        public int BaseSkill(string name) { var s = Skill(name); return s == null ? 0 : s.f(); }
        // The display names of the feats the character has.
        public IList<string> Feats { get { return Sheet.Feats.Select(f => f.Name).ToList(); } }

        // One point into an ability, as the row's + would: false without ability points, at the cap (level 1:
        // CharacterRules.AbilityMaxAtCreation; later 99), for an unknown name, or the ability a mutant can't raise.
        public bool RaiseAbility(string name) { return PointRules.RaiseAbility(Sheet, name); }
        // One point back from an ability: false at CharacterRules.AbilityMinAtCreation or for an unknown name. Works
        // checks only that minimum, at any level (not where a level-up started).
        public bool LowerAbility(string name) { return PointRules.LowerAbility(Sheet, name); }
        // One point into a skill, as the row's + would: false without skill points, at SkillCap, or for a skill the
        // page doesn't show (an expansion's that's off) or an unknown name.
        public bool RaiseSkill(string name) { return PointRules.RaiseSkill(Sheet, name); }
        // The highest base a skill can have at this level.
        public int SkillCap { get { return csn.a(Sheet.Level); } }

        // Feats the list would let it take now (display names), and taking one.
        public IList<string> FeatsAvailable { get { return PointRules.Takeable(Sheet).Select(f => f.Name).OrderBy(n => n).ToList(); } }
        // Takes a feat from FeatsAvailable (by display name or id, any case), using one feat point. False: no feat
        // points, the feat isn't available now, or the game refused it.
        public bool TakeFeat(string name) { return PointRules.TakeFeat(Sheet, name); }

        // Shows the changes (every tab made again from the character). Changes made in CharacterCreation.Opened are
        // shown without it.
        public void Refresh() { try { if (Rebuild != null) Rebuild.Invoke(Screen, null); } catch (Exception ex) { Log.Write("creation: refresh: " + (ex.InnerException ?? ex).Message); } }
        // Its Accept button (its checks: a name, every point spent; if they fail the game's own message shows).
        public void Accept() { try { if (AcceptClick != null) AcceptClick.Invoke(Screen, new object[] { null, null }); } catch (Exception ex) { Log.Write("creation: accept: " + (ex.InnerException ?? ex).Message); } }

        to Ability(string name) { return PointRules.Ability(Sheet, name); }
        csn Skill(string name) { return PointRules.Skill(Sheet, name); }
        static bool Shown(csn s) { return PointRules.Shown(s); }

        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly MethodInfo Rebuild = typeof(iw).GetMethod("f", Inst, null, Type.EmptyTypes, null);
        static readonly MethodInfo AcceptClick = typeof(iw).GetMethod("b", Inst, null, new[] { typeof(object), typeof(b25) }, null);
    }

}

namespace UnderRailWorks.Internal
{
    // The character screen's own rules for spending points (creation and level-ups alike), on a player sheet (e3q):
    // an ability row (c3p) raises while points are left and the base is below aiy.x at level 1 (CharacterRules' when a
    // mod set it), 99 later (a mutant can't raise av8); lowers to aiy.y at creation; a skill row (b0a) raises while
    // points are left, below csn.a(level), on the skills the page shows; the feat list (eis) as Takeable.
    static class PointRules
    {
        internal static to Ability(e3q c, string name) { return c.BaseAbilities.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)); }
        internal static csn Skill(e3q c, string name) { return c.Skills.FirstOrDefault(s => Shown(s) && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)); }
        internal static bool Shown(csn s) { return s.DLC == null || dk2.b(s.DLC); }     // as the skills page (bda) lists them
        internal static bool RaiseAbility(e3q c, string name)
        {
            var a = Ability(c, name);
            if (a == null || c.g() <= 0 || (a is av8 && c.b(d8o.t))) return false;
            if (a.f() >= (c.Level != 1 ? 99 : CharacterRules.AbilityMaxAtCreation)) return false;
            ((TimelapseVertigo.Rules.Characters.Stat<int>)a).a(a.f() + 1); c.b(c.g() - 1); c.bl();
            return true;
        }
        internal static bool LowerAbility(e3q c, string name)
        {
            var a = Ability(c, name);
            if (a == null || a.f() <= CharacterRules.AbilityMinAtCreation) return false;
            ((TimelapseVertigo.Rules.Characters.Stat<int>)a).a(a.f() - 1); c.b(c.g() + 1); c.bl();
            return true;
        }
        internal static bool RaiseSkill(e3q c, string name)
        {
            var s = Skill(c, name);
            if (s == null || c.h() <= 0 || s.f() >= csn.a(c.Level)) return false;
            ((TimelapseVertigo.Rules.Characters.Stat<int>)s).a(s.f() + 1); c.d(c.h() - 1); c.bl();
            return true;
        }
        internal static IEnumerable<ai8> Takeable(efk c) { return ck.b().Where(f => Feats.WhyNot(c, f) == null); }
        // A feat by display name or key (any case); one the list offers first when two share a name.
        internal static ai8 Find(efk c, string name)
        {
            return ck.b().Where(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(ck.a(f.GetType()), name, StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => Feats.WhyNot(c, f) == null ? 0 : 1).FirstOrDefault();
        }
        // The creation / level-up screen's take on a sheet: a feat point, the list's rules (Feats.WhyNot), the feat
        // given (Feats.GiveTo), the point spent. Character.TakeFeat does the same through Feats.CanTake / Feats.Give.
        internal static bool TakeFeat(e3q c, string name)
        {
            if (c.j() <= 0) return false;
            var feat = Find(c, name);
            if (feat == null || Feats.WhyNot(c, feat) != null) return false;
            Feats.GiveTo(c, feat);
            c.f(c.j() - 1);
            return true;
        }
    }

    static class CreationHooks
    {
        // After h1.a() (a new game's creation: it makes the screen, iw kind a9m.c, and shows it). A postfix on iw's
        // constructor never ran (measured: patched, not called).
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            // The screen's result (amm.a(cku): cku.a when accepted), on a level-up's screen (iw kind a9m.b).
            harmony.Patch(typeof(amm).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(cku) }, null),
                postfix: new HarmonyLib.HarmonyMethod(typeof(CreationHooks).GetMethod("Closed", BindingFlags.Static | BindingFlags.NonPublic)));
            harmony.Patch(typeof(h1).GetMethod("a", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null),
                postfix: new HarmonyLib.HarmonyMethod(typeof(CreationHooks).GetMethod("Shown", BindingFlags.Static | BindingFlags.NonPublic)));
        }

        static void Closed(amm __instance, cku __0)
        {
            var screen = __instance as iw;
            if (screen == null || __0 != cku.a || screen.h() != a9m.b || !Progression.LevelUpAccepted.Any) return;
            try { var p = World.Player; if (p != null) Progression.LevelUpAccepted.Run(h => h(p)); }
            catch (Exception ex) { PatchGuard.Failed("CreationHooks.Closed", ex); }
        }

        static void Shown()
        {
            if (!CharacterCreation.Opened.Any) return;
            try
            {
                var c = CharacterCreation.Current;
                if (c == null) return;
                CharacterCreation.Opened.Run(h => h(c));
                c.Refresh();
            }
            catch (Exception ex) { PatchGuard.Failed("CreationHooks.Shown", ex); }
        }
    }
}
