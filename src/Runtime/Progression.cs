// UnderRailWorks: levelling rules, changeable by mods (ToME's and sfall's progression hooks, in small).
// The game's side (measured from its code):
// - XP for the next level: c2h.a(level, system, intelligence) gives what reaching `level` costs (Classic XP or Oddity
//   points); the level-up check (c2h.b) and the deduction on level-up (e3q.a) both use it, so one change moves both.
// - Points per level: e3q's private a() adds the level's ability, skill and feat points (and specialisation points);
//   level 1 (character creation) goes through b() instead and is left alone.
// - XP gained: e3q.c(amount) (Classic scales it by intelligence there); Oddity points arrive the same way.
// Points and XP are plain numbers in the save, so a save made with a rule changed still loads in the stock game.
//   Progression.ModifyXpNeeded.Add(this, x => x.Needed = x.Needed * 3 / 4);         // levels come faster
//   Progression.ModifyLevelPoints.Add(this, p => p.Skill += 5);                    // 5 more skill points a level
using System;
using System.Reflection;
using TimelapseVertigo.Rules.Characters;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// Arguments of Progression.ModifyXpNeeded: the XP the next level costs, to change.
public sealed class XpNeeded
{ internal XpNeeded() { }
    // The level being reached.
    public int Level { get; internal set; }
    // The game uses the Oddity system (else Classic XP).
    public bool UsesOdditySystem { get; internal set; }
    // What reaching Level costs (XP, or Oddity points); change it. Below 1 counts as 1.
    public int Needed { get; set; }
}

// Arguments of Progression.ModifyLevelPoints: the level just reached and the ability, skill and feat points it gives.
public sealed class LevelPoints
{ internal LevelPoints() { }
    // The level just reached.
    public int Level { get; internal set; }
    // The ability points it gives; change it (the character's unspent total never goes below 0).
    public int Ability { get; set; }
    // The skill points it gives; change it (as Ability).
    public int Skill { get; set; }
    // The feat points it gives; change it (as Ability).
    public int Feat { get; set; }
}

// Arguments of Progression.ModifyXp: who gets how much XP, and why.
public sealed class XpGain
{ internal XpGain() { }
    // The game uses the Oddity experience system (XP from studying oddities and quests, none for kills). Not whether
    // this XP is from an oddity: that's FromOddity.
    public bool UsesOdditySystem { get; internal set; }
    // Who gets it (the player, or another character with a player sheet); null for a sheet with no body in the world.
    public Character Character { get; internal set; }
    // Why, as the game says it ("studying an oddity: ...", a quest's reason, null for kills).
    public string Reason { get; internal set; }
    // For studying an oddity.
    public bool FromOddity { get { return Reason != null && Reason.StartsWith("studying an oddity", StringComparison.OrdinalIgnoreCase); } }
    // What it is about to get (Classic: before the game's intelligence bonus); change it. Below 0 counts as 0.
    public int Amount { get; set; }
}

// Arguments of Progression.XpGained: who gained how much XP, and why.
public sealed class XpGained
{
    internal XpGained() { }
    // Who gained it: the player, or another character with a player sheet in the world (a co-op partner).
    public Character Character { get; internal set; }
    // The amount added (Classic: after the game's intelligence bonus).
    public int Amount { get; internal set; }
    // Why, as the game says it ("studying an oddity: ...", a quest's reason; null for kills and when the game gave none).
    public string Reason { get; internal set; }
}
// Arguments of Progression.LevelUpAccepted: who accepted the character screen after a level-up.
public sealed class LevelUpAccept
{
    internal LevelUpAccept() { }
    // The player (World.Player when the screen closed with Accept).
    public Character Character { get; internal set; }
}
// Arguments of Progression.LeveledUp: who reached which level.
public sealed class LevelUp
{
    internal LevelUp() { }
    // Who levelled up: the player, or another character with a player sheet whose level Character.GainLevel or
    // Character.ReplaceSheet raised (for a party member, World.Player is that member meanwhile: Party.As).
    public Character Character { get; internal set; }
    // The new level.
    public int Level { get; internal set; }
}

public static partial class Progression
{
    // The player accepted the character screen after a level-up (the points they spent are in their character):
    // LevelUpAccept.Character.
    public static readonly Hook<Action<LevelUpAccept>> LevelUpAccepted = new Hook<Action<LevelUpAccept>>("Progression.LevelUpAccepted");
    // A character levelled up: LevelUp.Character and Level. The player: when the level-up screen closes with Accept
    // and the level changed. Any character with a player sheet (the player, a party member, e.g. a co-op partner):
    // when Character.GainLevel takes a level (once per level) or Character.ReplaceSheet brings a sheet of a higher
    // level; for a party member other than the player, World.Player is that member meanwhile (Party.As), as in
    // XpGained. A level a character other than the player gets any other way (the game's own code on its sheet) isn't
    // told.
    public static readonly Hook<Action<LevelUp>> LeveledUp = new Hook<Action<LevelUp>>("Progression.LeveledUp");
    // Any character with a player sheet in the world gained XP (the player, and characters like co-op
    // partners): XpGained.Character, Amount and Reason. For a party member other than the player, World.Player is
    // that member meanwhile (Party.As); check Character.IsPlayer for the player's own.
    public static readonly Hook<Action<XpGained>> XpGained = new Hook<Action<XpGained>>("Progression.XpGained");

    // Changes what reaching a level costs: both the level-up check and the deduction on level-up use it.
    public static readonly Hook<Action<XpNeeded>> ModifyXpNeeded = new Hook<Action<XpNeeded>>("Progression.ModifyXpNeeded");
    // Changes the ability, skill and feat points a level gives (not level 1, character creation).
    public static readonly Hook<Action<LevelPoints>> ModifyLevelPoints = new Hook<Action<LevelPoints>>("Progression.ModifyLevelPoints");
    // Changes XP about to be gained by any character with a player sheet, before the game adds it.
    public static readonly Hook<Action<XpGain>> ModifyXp = new Hook<Action<XpGain>>("Progression.ModifyXp");

    // What reaching a level costs now (with every mod's change), for the player's system and Intelligence. 0 without a
    // player.
    public static int XpFor(int level)
    {
        var p = World.Player;
        var data = p == null ? null : p.PlayerData;
        return data == null ? 0 : c2h.a(level, data.e(), data.BaseAbilities.Get<av8>().f());
    }
    // The level cap of this game (the base game's, or the expansion's / custom difficulty's).
    public static int MaxLevel { get { return c2h.a(); } }
    // The player is below the level cap (MaxLevel), so points freed now can be spent at a later level-up. Not whether
    // they have the XP for the next level: that's the player's Character.CanLevelUp.
    public static bool BelowLevelCap { get { var p = World.Player; return p != null && p.HasStats && p.Level < c2h.a(); } }
    // The player's game uses the Oddity experience system (else Classic XP); false without a player.
    public static bool UsesOdditySystem { get { var p = World.Player; var d = p == null ? null : p.PlayerData; return d != null && d.e() == ExperienceSystem.Oddity; } }
}

static class ProgressionHooks
{
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(ProgressionHooks).GetMethod(n, any));
        harmony.Patch(typeof(c2h).GetMethod("a", any, null, new[] { typeof(int), typeof(ExperienceSystem), typeof(int) }, null), postfix: m("Needed"));
        harmony.Patch(typeof(e3q).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null), prefix: m("PointsBefore"), postfix: m("PointsAfter"));
        harmony.Patch(typeof(e3q).GetMethod("c", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(int) }, null), prefix: m("Gain"));
        harmony.Patch(typeof(awq).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(int), typeof(string) }, null), prefix: m("Giving"), finalizer: m("Given"));
        harmony.Patch(typeof(amc).GetMethod("a", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(int), typeof(string) }, null), prefix: m("Giving"), finalizer: m("Given"));
    }

    static void Needed(int __0, ExperienceSystem __1, ref int __result)
    { try {
        if (!Progression.ModifyXpNeeded.Any) return;
        var x = new XpNeeded { Level = __0, UsesOdditySystem = __1 == ExperienceSystem.Oddity, Needed = __result };
        Progression.ModifyXpNeeded.Run(h => h(x));
        __result = Math.Max(1, x.Needed);     // 0 would level forever in c2h.b's loop
    } catch (Exception ex_) { PatchGuard.Failed("Progression.Needed", ex_); }
    }

    static void PointsBefore(e3q __instance, out int[] __state)
    { try {
        __state = Progression.ModifyLevelPoints.Any ? new[] { __instance.g(), __instance.h(), __instance.j() } : null;
    } catch (Exception ex_) { PatchGuard.Failed("Progression.PointsBefore", ex_); __state = default(int[]); }
    }

    static void PointsAfter(e3q __instance, int[] __state)
    {
        if (__state == null) return;
        try
        {
            var p = new LevelPoints { Level = __instance.Level, Ability = __instance.g() - __state[0], Skill = __instance.h() - __state[1], Feat = __instance.j() - __state[2] };
            int a = p.Ability, s = p.Skill, f = p.Feat;
            Progression.ModifyLevelPoints.Run(h => h(p));
            if (p.Ability != a) __instance.b(Math.Max(0, __state[0] + p.Ability));
            if (p.Skill != s) __instance.d(Math.Max(0, __state[1] + p.Skill));
            if (p.Feat != f) __instance.f(Math.Max(0, __state[2] + p.Feat));
        }
        catch (Exception ex) { Log.Warn("progression: " + ex.Message); }
    }

    // The reason the XP is given with (awq.a(int, string) for the player, amc.a(int, string) for any sheet), for e3q.c.
    [ThreadStatic] internal static string XpReason;
    static void Giving(string __1) { try { XpReason = __1; } catch (Exception ex_) { PatchGuard.Failed("Progression.Giving", ex_); }
    }
    static void Given() { XpReason = null; }

    static void Gain(e3q __instance, ref int __0)
    { try {
        if (!Progression.ModifyXp.Any) return;
        var sheet = __instance as au2; var body = sheet == null ? null : sheet.b() as c5x;
        var g = new XpGain { UsesOdditySystem = __instance.e() == ExperienceSystem.Oddity, Amount = __0, Character = body == null ? null : Character.Of(body), Reason = XpReason };
        Progression.ModifyXp.Run(h => h(g));
        __0 = Math.Max(0, g.Amount);
    } catch (Exception ex_) { PatchGuard.Failed("Progression.Gain", ex_); }
    }
}
}
