// UnderRailWorks: combat for mods, in Works' own types. What the game does, measured from its code
// (UnderRailWorks.md, "Combat"):
// - The combat manager (crp, the d02 service) keeps one entry per fighter (d4n: amc, AP c, MP d), refilled at each
//   turn start (d4n.a()); turns start in crp.f(), end in crp.ahq(entry, real end, ...), rounds end in crp.c().
// - Hit chance: three builders (euf.a: melee, ranged, thrown) return the chance (bg3.a, 0.10-0.95), used by the UI
//   preview and the attack alike.
// - Every damage source ends in the target's combat component: nw.a(cwt attack) -> cru outcome (miss, shield, block,
//   threshold and resistance, HP change, death). cwt.b = hit, cwt.e = critical, cwt.f = damage per type, cwt.i = who
//   attacked (name, uid); cru.a = HP damage per type, cru.c = killed.
//   Combat.ModifyHitChance.Add(this, h => h.Chance *= 1.1);
//   Combat.ModifyIncomingDamage.Add(this, d => { if (d.Target.IsPlayer) d.Scale(0.8f); });
//   Combat.AttackResolved.Add(this, a => Log.Info(a.AttackerName + " -> " + a.Target.Name + ": " + a.HealthLost));
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using TimelapseVertigo.Rules.Combat;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// One part of an attack's damage (its type and amount), in IncomingDamage.Parts.
public sealed class DamagePart
{ internal DamagePart() { }
    public string Type { get; internal set; }      // the game's damage type name: Mechanical, Heat, Cold, Electricity, Acid, Energy, Bio
    // In ModifyIncomingDamage: set it (0 takes the part away). Parts added to the list, or removed from it, change nothing
    // but that: a removed part counts as 0.
    public int Amount { get; set; }
    internal int Index = -1;
    public override string ToString() { return Amount + " " + Type; }
}

// Arguments of Combat.ModifyIncomingDamage: the damage parts before shields, threshold and resistances (Cancel: the
// attack becomes a miss, no damage).
public sealed class IncomingDamage : Cancellable
{ internal IncomingDamage() { }
    // The character taking the damage (null: its character couldn't be found in the zone).
    public Character Target { get; internal set; }
    // Who attacked, as a character (null: no attacker, as for traps, or no longer in the area).
    public Character Attacker { get; internal set; }
    // The weapon the attack was made with (null: not made with a weapon: psi, traps, explosions...).
    public Item Weapon { get; internal set; }
    // The ammunition's type as the game names it (null: not made with a weapon).
    public string Ammo { get; internal set; }
    public string AttackerName { get; internal set; }     // as the game records it (no attacker for traps and the like: null)
    public bool ByPlayer { get; internal set; }           // the player attacked
    // The game rolled a hit. Damage handlers also see misses: Hit false.
    public bool Hit { get; internal set; }
    // The game rolled a critical hit.
    public bool Critical { get; internal set; }
    // The damage per type, as the game will apply it (before shields, threshold and resistances); change each part's
    // Amount. Parts added, removed (counts as 0) or with another Type are not taken.
    public IList<DamagePart> Parts { get; internal set; }
    // Multiplies every part's amount (0: no damage; Cancel() turns the attack into a miss).
    public void Scale(float factor) { foreach (var p in Parts) p.Amount = Math.Max(0, (int)Math.Round(p.Amount * factor)); }
}

// Arguments of Combat.AttackResolved: who attacked whom, whether it hit or was critical, and the health lost.
public sealed class AttackOutcome
{ internal AttackOutcome() { }
    // The character attacked (null: its character couldn't be found in the zone).
    public Character Target { get; internal set; }
    // Who attacked, as a character (null: no attacker, as for traps, or no longer in the area).
    public Character Attacker { get; internal set; }
    // The weapon the attack was made with (null: not made with a weapon: psi, traps, explosions...).
    public Item Weapon { get; internal set; }
    // The ammunition's type as the game names it (null: not made with a weapon).
    public string Ammo { get; internal set; }
    // The attacker's name as the game records it (null: no attacker, as for traps).
    public string AttackerName { get; internal set; }
    // The player made the attack (the attacker's id is the player's).
    public bool ByPlayer { get; internal set; }
    // It hit: the game rolled a hit and the target's defence gave an outcome (false: a miss).
    public bool Hit { get; internal set; }
    // The game rolled a critical hit (also set on a miss that was rolled critical: check Hit).
    public bool Critical { get; internal set; }
    // This attack killed the target (false when Combat.Dying cancelled the death).
    public bool Killed { get; internal set; }
    // The health the target lost: the sum of Parts.
    public int HealthLost { get; internal set; }
    public IList<DamagePart> Parts { get; internal set; }   // HP damage per type, after resistances
}

// What sort of attack a hit chance is for: melee, ranged or thrown (told apart by which of the game's three
// hit-chance builders ran).
public enum AttackKind { Melee = 0, Ranged = 1, Thrown = 2 }

// Arguments of Combat.ModifyHitChance: the attacker, the target, the kind of attack and the chance to change.
public sealed class HitChance
{ internal HitChance() { }
    // Who attacks (null: its character couldn't be found in the zone).
    public Character Attacker { get; internal set; }
    // Who is attacked (null: its character couldn't be found in the zone).
    public Character Target { get; internal set; }
    // Melee, ranged or thrown.
    public AttackKind Kind { get; internal set; }
    // 0..1 (the game clamps its own to 0.10-0.95; a mod's value is used as given, within 0..1).
    public double Chance { get; set; }
}

// Arguments of Combat.ModifyTurnPoints: a fighter's AP and MP for the turn starting, to change.
public sealed class TurnPoints
{ internal TurnPoints() { }
    // The fighter whose turn is starting.
    public Character Character { get; internal set; }
    // Its action points for the turn (the game's, rounded down). Set it to change them; below 0 counts as 0, and left
    // unchanged the game's own value (with fractions) stays.
    public int ActionPoints { get; set; }
    // Its movement points for the turn, as ActionPoints.
    public int MovementPoints { get; set; }
}

// Arguments of Combat.Started: who started the fight.
public sealed class CombatStart
{
    internal CombatStart() { }
    // Who the game started the fight for: the first of the two who turned on each other (an NPC that noticed or
    // attacked someone, a character whose attack made an enemy: the game names only this one; an NPC's other side is
    // usually Ai.CurrentTarget), the player for the player's own combat key, the character given to Combat.Join.
    // Null: the game named nobody, or it isn't in the zone.
    public Character Initiator { get; internal set; }
}
// Arguments of Combat.Ended: the fight that is ending.
public sealed class CombatEnd
{
    internal CombatEnd() { }
    // The round it ends in (Combat.Round).
    public int Round { get; internal set; }
}
// Arguments of Combat.TurnStarted and Combat.TurnEnding: the fighter whose turn it is.
public sealed class CombatTurn
{
    internal CombatTurn() { }
    // The fighter whose turn it is: the one starting it (Combat.TurnStarted) or about to end it (Combat.TurnEnding).
    public Character Character { get; internal set; }
}

// Arguments of Combat.RoundEnded: the round that ended.
public sealed class RoundEnd
{
    internal RoundEnd() { }
    // The number of the round that ended (Combat.Round is then the next one).
    public int Round { get; internal set; }
}

// Combat for mods: hit chances, incoming damage, AP and MP per turn, and turn and round events.
public static partial class Combat
{
    // A character (the player or an NPC's AI) is about to switch weapon sets (Cancel: it doesn't).
    public static readonly Hook<Action<WeaponSwitch>> WeaponSwitching = new Hook<Action<WeaponSwitch>>("Combat.WeaponSwitching");
    // A character in the zone is about to die (any cause: a blow, or a script, also one that kills without a blow):
    // DeathAttempt.Character and Killer. Its status effects and gear are still on. Cancel: it doesn't die; it's left
    // at 1 health (or at the health it has, for a scripted death). Not asked for a character that isn't in the zone
    // (World.Characters).
    public static readonly Hook<Action<DeathAttempt>> Dying = new Hook<Action<DeathAttempt>>("Combat.Dying");
    // A character about to reload or unload, before the game's own checks (wrong ammo, magazine full). Cancel: it
    // doesn't; the reload step ends as the game's failed ones do (nothing loaded).
    public static readonly Hook<Action<ReloadAttempt>> Reloading = new Hook<Action<ReloadAttempt>>("Combat.Reloading");
    // A reload went through (the reload step finished; also an unload: Ammo null).
    public static readonly Hook<Action<ReloadDone>> Reloaded = new Hook<Action<ReloadDone>>("Combat.Reloaded");
    // A character died (any cause, after Combat.Dying, when no handler refused it): Death.Character and Killer. Its
    // status effects are already cleared (the game clears them while it dies: none are left here); to read them,
    // use Combat.Dying with HookOrder.Last and check Cancelled.
    public static readonly Hook<Action<Death>> Died = new Hook<Action<Death>>("Combat.Died");
    // A fight started (one wasn't going before; not raised again when others join it): CombatStart.Initiator, who
    // started it. Raised as the game starts the fight: the turn order is already rolled (initiative doesn't look at
    // where anyone stands), nobody's first turn has begun.
    public static readonly Hook<Action<CombatStart>> Started = new Hook<Action<CombatStart>>("Combat.Started");
    // The fight ended (after the game ended it: Combat.InCombat is false, the fighters' turn state is reset):
    // CombatEnd.Round, the round it ended in.
    public static readonly Hook<Action<CombatEnd>> Ended = new Hook<Action<CombatEnd>>("Combat.Ended");

    // A fighter's turn started (the player's or an NPC's): CombatTurn.Character, whose turn it is now (Combat.Current).
    public static readonly Hook<Action<CombatTurn>> TurnStarted = new Hook<Action<CombatTurn>>("Combat.TurnStarted");
    // The current fighter's turn is about to end (only when the game really ends it, not for an ignored request). It
    // can't be cancelled: an NPC whose end was refused would ask again every update with nothing left to do. To keep a
    // fighter acting, give it points in Combat.ModifyTurnPoints or act in TurnStarted. CombatTurn.Character: the fighter.
    public static readonly Hook<Action<CombatTurn>> TurnEnding = new Hook<Action<CombatTurn>>("Combat.TurnEnding");
    // A round ended: RoundEnd.Round, the number of the round that ended (Combat.Round is then the next one).
    public static readonly Hook<Action<RoundEnd>> RoundEnded = new Hook<Action<RoundEnd>>("Combat.RoundEnded");
    // Change a fighter's AP and MP for the turn starting (after the game refilled them).
    public static readonly Hook<Action<TurnPoints>> ModifyTurnPoints = new Hook<Action<TurnPoints>>("Combat.ModifyTurnPoints");
    // Change a hit chance (also what the game's targeting preview shows).
    public static readonly Hook<Action<HitChance>> ModifyHitChance = new Hook<Action<HitChance>>("Combat.ModifyHitChance");
    // Change damage before the target's shields, threshold and resistances (every damage source). Not raised for a
    // target already dead, nor for damage dealt from inside damage handlers past 3 levels deep.
    public static readonly Hook<Action<IncomingDamage>> ModifyIncomingDamage = new Hook<Action<IncomingDamage>>("Combat.ModifyIncomingDamage");
    // After an attack or any damage was applied (misses too: Hit false). Not raised for an attack on a corpse (except
    // the one that killed it), nor past 3 levels of damage dealt from inside damage handlers.
    public static readonly Hook<Action<AttackOutcome>> AttackResolved = new Hook<Action<AttackOutcome>>("Combat.AttackResolved");

    // d4n's fields b (amc), c (AP), d (MP) share names with methods: by reflection.
    static readonly FieldInfo FighterField = typeof(d4n).GetField("b"), ApField = typeof(d4n).GetField("c"), MpField = typeof(d4n).GetField("d");
    internal static amc Fighter(d4n e) { return e == null ? null : FighterField.GetValue(e) as amc; }
    internal static double Ap(d4n e) { return (double)ApField.GetValue(e); }
    internal static void SetAp(d4n e, double v) { ApField.SetValue(e, v); }
    internal static double Mp(d4n e) { return (double)MpField.GetValue(e); }
    internal static void SetMp(d4n e, double v) { MpField.SetValue(e, v); }

    internal static crp Manager { get { return bpo.GetService<d02>() as crp; } }
    // A fight is on: the zone is turn-based. The one "is there a fight" check; IsFighting(c) asks whether one
    // character is in its turn order, and Character.IsInCombat is a character's own hostility timer.
    public static bool InCombat { get { var m = Manager; return m != null && m.ahg(); } }
    // Takes c out of the fight (as the game removes one who leaves the zone or dies: its place in the turn
    // order goes; on its turn the turn ends first). For a character the game brought in that a mod wants out (a co-op
    // partner far from the enemies). False: not in the fight.
    public static bool Leave(Character c)
    {
        var m = Manager;
        var e = c == null ? null : c.Entity as c5x;
        var a = e == null ? null : e.GetAspect<amc>();
        if (m == null || a == null || !m.ahg() || m.ahu(a.aa()) == null || Remove == null) return false;
        if (c.IsTakingTurn) c.EndTurn();
        Remove.Invoke(m, new object[] { a });
        return true;
    }
    static readonly System.Reflection.MethodInfo Remove = typeof(crp).GetMethod("a", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(amc) }, null);

    // Puts c in the fight (starting one if there's none), as the game does for an attacker (a new fight
    // with it, or it joins the running one and gets its place in the turn order). For characters whose AI doesn't
    // notice enemies itself (a co-op partner a mod drives). False: not a character, dead, or no combat manager.
    public static bool Join(Character c)
    {
        var m = Manager;
        var e = c == null ? null : c.Entity as c5x;
        var a = e == null ? null : e.GetAspect<amc>();
        if (m == null || a == null || c.IsDead) return false;
        if (IsFighting(c)) return true;
        m.ahn(a, false);
        return true;
    }
    // In the running fight's turn order (the fight's list of fighters): what decides whose turn it is. Not the
    // character's own IsInCombat flag, a timer that runs down while it still takes turns.
    public static bool IsFighting(Character c)
    {
        var m = Manager; var d = c == null ? null : c.GameData;
        if (m == null || d == null || !m.ahg()) return false;
        var f = FightersField == null ? null : FightersField.GetValue(m) as System.Collections.Generic.Dictionary<efk, d4n>;
        return f != null && f.ContainsKey(d);
    }
    static readonly System.Reflection.FieldInfo FightersField = typeof(crp).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).FirstOrDefault(f => f.FieldType == typeof(System.Collections.Generic.Dictionary<efk, d4n>));
    // Whose turn it is (null outside combat).
    public static Character Current { get { var m = Manager; var e = m == null || !m.ahg() ? null : m.ahe(); var f = Fighter(e); return f == null ? null : Character.Of(f.a8()); } }
    // The fight's round, from 1 when a fight starts; counted by Works (kept after the fight ends, until the next; 1
    // again when a game is loaded).
    public static int Round { get; internal set; }

    // What putting an item from the bag into a weapon or quick slot costs c in a fight (the game's FreeItemSlotControl,
    // less with a feat); moving between those slots is free. 0 outside a fight.
    public static int GearSwapCost(Character c) { var a = c == null || !(c.Entity is c5x) ? null : ((c5x)c.Entity).GetAspect<amc>(); return a == null || a.aa() == null || !InCombat ? 0 : euf.h(a.aa()); }
    // A fighter's AP (as the combat panel shows them, rounded down); 0 outside combat or when c isn't in the fight.
    public static int ActionPoints(Character c) { var e = Entry(c); return e == null ? 0 : (int)Ap(e); }
    // Sets a fighter's AP now (any fighter, not only the current one). Does nothing outside combat or when c isn't in
    // the fight.
    public static void SetActionPoints(Character c, int ap) { var e = Entry(c); if (e != null) SetAp(e, ap); }
    // A fighter's MP (as the combat panel shows them, rounded down); 0 outside combat or when c isn't in the fight.
    public static int MovementPoints(Character c) { var e = Entry(c); return e == null ? 0 : (int)Mp(e); }
    // Any fighter's entry (crp.ahu(character data)), not only the current one's.
    static d4n Entry(Character c)
    {
        var m = Manager;
        if (m == null || c == null || !m.ahg()) return null;
        var data = c.Entity is c5x ? ((c5x)c.Entity).GetAspect<amc>() : null;
        return data == null || data.aa() == null ? null : m.ahu(data.aa());
    }

    // A line in the combat feed (the log during fights; Notify.Log writes to the chat feed, which a fight hides), as the
    // game's own combat lines (shown when the player's side is involved). {0} in the text is the
    // actor's name (default: the player). Without an actor (no player either), it goes to Notify.Log.
    public static void Log(string text, Color? color = null, Character actor = null)
    {
        actor = actor ?? World.Player;
        var data = actor == null ? null : CharacterData(actor);
        if (data == null) { Notify.Log(text, color); return; }
        var line = (vr)CombatLineCtor.Invoke(new object[] { new ap9(data), null, text.Replace("{", "{{").Replace("}", "}}").Replace("{{0}}", "{0}"), color, null });
        bey.a(line, data, ((c5x)actor.Entity).GetAspect<amc>());
        a7v.a(line);
    }
    static readonly ConstructorInfo CombatLineCtor = typeof(vr).GetConstructors().First(c => c.GetParameters().Length == 5);
    static efk CharacterData(Character c) { var e = c.Entity as c5x; var a = e == null ? null : e.GetAspect<amc>(); return a == null ? null : a.aa(); }
    // Damage the game's way (as its traps and scripts do: Defense.a with a hit): resistances and thresholds when
    // resistances is true, shields, the combat log, death, and Works' damage events. type: Mechanical, Heat, Cold,
    // Electricity, Acid, Energy, Bio (DamageTypes; any other name throws ArgumentException). Returns the health it took (0 when
    // dead already, immune or absorbed, or amount <= 0).
    public static int Damage(Character target, int amount, string type = "Mechanical", Character source = null, bool resistances = true)
    {
        var data = target == null ? null : target.GameData;
        if (data == null || amount <= 0 || data.Dead) return 0;
        DamageType dt;
        if (!Enum.TryParse(type ?? "Mechanical", true, out dt) || !Enum.IsDefined(typeof(DamageType), dt)) throw new ArgumentException("unknown damage type " + type);     // ("6" parses too)
        var src = source == null ? null : source.GameData;
        var hit = new cwt { b = true, q = resistances, f = new List<csk> { new csk(dt, amount) }, i = src == null ? null : new ap9(src) };
        var result = data.Defense.a(hit);
        return result == null || result.a == null ? 0 : result.a.Sum(p => p.Amount);     // null: absorbed (a shield) or immune
    }

    internal static void Float(Character over, string text, Color? color = null, bool big = false) { Notify.Over(over, text, color, big); }

    // --- From character data (efk) to Works' Character: a scan of the zone, cached --------------------------------
    static readonly ConditionalWeakTable<efk, b0b> owners = new ConditionalWeakTable<efk, b0b>();
    internal static Character OfData(efk data)
    {
        if (data == null) return null;
        b0b e;
        if (owners.TryGetValue(data, out e))
        {
            // Still that character's entity, in the world? A zone change can give the same data a new entity (the
            // player's, measured: the old one no longer counted as the player and every hook saw a stranger).
            var c = e as c5x; var a = c == null ? null : c.GetAspect<amc>();
            if (a != null && a.aa() == data && c.Area != null) return Character.Of(e);
            owners.Remove(data);
        }
        var zone = Areas.CurrentZone();
        if (zone == null) return null;
        foreach (var area in zone.Areas)
            foreach (var x in area.Entities)
            {
                var c = x as c5x;
                var a = c == null ? null : c.GetAspect<amc>();
                if (a != null && a.aa() == data) { owners.Add(data, x); return Character.Of(x); }
            }
        return null;
    }
}

static class CombatHooks
{
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(CombatHooks).GetMethod(n, any));
        harmony.Patch(typeof(crp).GetMethod("f", any, null, Type.EmptyTypes, null), postfix: m("TurnStart"));
        harmony.Patch(typeof(crp).GetMethod("d", any, null, Type.EmptyTypes, null), postfix: m("TurnStartDone"));     // the next turn
        harmony.Patch(typeof(crp).GetMethod("g", any, null, Type.EmptyTypes, null), postfix: m("TurnStartDone"));     // the first
        harmony.Patch(typeof(crp).GetMethod("ahq", any), prefix: m("TurnEnd"));
        // The attack builders (euf.a -> cwt, with a cd1 weapon parameter that's null for "the weapon in hand"): the
        // weapon actually used, kept beside the attack (the game records only one passed in).
        foreach (var b in typeof(euf).GetMethods(any).Where(x => x.ReturnType == typeof(cwt) && x.GetParameters().Any(p => p.ParameterType == typeof(cd1)) && x.GetParameters()[0].ParameterType == typeof(efk)))
            harmony.Patch(b, postfix: m("Built"));
        harmony.Patch(typeof(crp).GetMethod("c", any, null, Type.EmptyTypes, null), postfix: m("RoundEnd"));
        harmony.Patch(typeof(crp).GetMethod("ahn", any), prefix: m("CombatStarting"), postfix: m("CombatStart"));
        harmony.Patch(typeof(d4n).GetMethod("a", any, null, Type.EmptyTypes, null), postfix: m("Refill"));
        // The three hit-chance builders (melee, ranged, thrown), told apart by their parameters.
        var builders = typeof(euf).GetMethods(any).Where(x => x.Name == "a" && x.ReturnType == typeof(bg3)).ToList();
        foreach (var b in builders) harmony.Patch(b, postfix: m("Chance"));
        harmony.Patch(typeof(nw).GetMethod("a", any, null, new[] { typeof(cwt) }, null), prefix: m("Incoming"), postfix: m("Resolved"), finalizer: m("DamageDone"));
        Log.Write("combat: hooks in place (" + builders.Count + " hit chance builders)");
    }

    static void Run(string what, Action a) { try { a(); } catch (Exception ex) { Log.Warn("combat: " + what + ": " + ex.Message); } }

    // crp.ahn also runs for every hostile attack in a fight already going (it adds the attacker): only a fight that
    // wasn't going starts the round count.
    static void CombatStarting(crp __instance, out bool __state) { __state = false; try { __state = __instance.ahg(); } catch { } }
    static void CombatStart(bool __state) { if (!__state) Combat.Round = 1; }
    static void TurnStart(crp __instance) { try { Run("turn start", () => { if (Combat.TurnStarted.Any) { var c = Combat.Current; if (c != null) { StartingTurn = true; try { var e = new CombatTurn { Character = c }; Combat.TurnStarted.Run(h => h(e)); } finally { StartingTurn = false; } } } }); } catch (Exception ex_) { PatchGuard.Failed("Combat.TurnStart", ex_); }
    }
    // A turn ended from TurnStarted: the game starts a turn (f) and only then clears its "turn ended" flag (crp.d sets
    // i = false after f), which undid an end made in between (measured: a downed co-op player's turn never passed).
    // Such an end is made once the turn start is over.
    [ThreadStatic] internal static bool StartingTurn;
    [ThreadStatic] internal static d4n EndAfterStart;
    static void TurnStartDone(crp __instance)
    {
        var e = EndAfterStart; EndAfterStart = null;
        if (e == null) return;
        try { if (__instance.ahg() && __instance.ahe() == e) e.f(); } catch (Exception ex) { Log.Warn("combat: ending a turn after its start: " + ex.Message); }
    }
    static readonly FieldInfo Ending = typeof(crp).GetField("i", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(crp).GetField("m_i", BindingFlags.Instance | BindingFlags.NonPublic);
    // Only when the game will end the turn (ahq returns at once for a fighter who isn't current, or while a turn is ending).
    static void TurnEnd(crp __instance, d4n __0, bool __1, bool __5) { try { if (__0 == null || (__5 && __0 != __instance.ahe()) || (Ending != null && (bool)Ending.GetValue(__instance))) return;
        if (__1 && Combat.Fighter(__0) != null && Combat.TurnEnding.Any) Run("turn end", () => { var e = new CombatTurn { Character = Character.Of(Combat.Fighter(__0).a8()) }; Combat.TurnEnding.Run(h => h(e)); }); } catch (Exception ex_) { PatchGuard.Failed("Combat.TurnEnd", ex_); }
    }
    static void RoundEnd() { Run("round end", () => { var r = Combat.Round++; if (Combat.RoundEnded.Any) { var e = new RoundEnd { Round = r }; Combat.RoundEnded.Run(h => h(e)); } }); }

    static void Refill(d4n __instance)
    { try {
        if (!Combat.ModifyTurnPoints.Any || Combat.Fighter(__instance) == null) return;
        Run("turn points", () =>
        {
            int ap = (int)Combat.Ap(__instance), mp = (int)Combat.Mp(__instance);
            var p = new TurnPoints { Character = Character.Of(Combat.Fighter(__instance).a8()), ActionPoints = ap, MovementPoints = mp };
            Combat.ModifyTurnPoints.Run(h => h(p));
            // Only what a handler changed (the game's points can have fractions: carried over, spent on moving).
            if (p.ActionPoints != ap) Combat.SetAp(__instance, Math.Max(0, p.ActionPoints));
            if (p.MovementPoints != mp) Combat.SetMp(__instance, Math.Max(0, p.MovementPoints));
        });
    } catch (Exception ex_) { PatchGuard.Failed("Combat.Refill", ex_); }
    }

    static void Chance(MethodBase __originalMethod, efk __0, efk __1, bg3 __result)
    { try {
        if (!Combat.ModifyHitChance.Any || __result == null) return;
        Run("hit chance", () =>
        {
            var ps = __originalMethod.GetParameters();
            var kind = ps.Length == 5 ? AttackKind.Melee : ps.Length == 11 ? AttackKind.Ranged : AttackKind.Thrown;
            var h = new HitChance { Attacker = Combat.OfData(__0), Target = Combat.OfData(__1), Kind = kind, Chance = __result.a };
            Combat.ModifyHitChance.Run(x => x(h));
            __result.a = Math.Max(0, Math.Min(1, h.Chance));
        });
    } catch (Exception ex_) { PatchGuard.Failed("Combat.Chance", ex_); }
    }

    // cwt.i (ap9, who attacked): its field a, the name, shares its name with a method.
    static readonly FieldInfo AttackerNameField = typeof(ap9).GetField("a");
    static string AttackerName(cwt a) { return a.i == null ? null : AttackerNameField.GetValue(a.i) as string; }
    // cwt.i.d: the attacker's unique id (efk.Uid).
    static readonly FieldInfo AttackerUidField = typeof(ap9).GetField("d");
    static bool ByPlayer(cwt a)
    {
        var game = bpo.GetService<cnk>();
        var p = game == null || game.aqu() == null ? null : game.aqu().v();
        return a.i != null && p != null && (Guid)AttackerUidField.GetValue(a.i) == p.Uid;
    }

    static Character Attacker(cwt a)
    {
        if (a.i == null) return null;
        var uid = (Guid)AttackerUidField.GetValue(a.i);
        return uid == Guid.Empty ? null : World.Characters.FirstOrDefault(x => x.GameData != null && x.GameData.Uid == uid);
    }
    // The weapon an attack was made with: the one the builder was given (cwt.ai, "AR2:CW") or else the attacker's in hand.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<cwt, cd1> weaponOf = new System.Runtime.CompilerServices.ConditionalWeakTable<cwt, cd1>();
    static void Built(object[] __args, cwt __result)
    { try {
        if (__result == null || __args.Length == 0) return;
        var given = __args.OfType<cd1>().FirstOrDefault();
        var attacker = __args[0] as efk;
        var w = given ?? (attacker == null ? null : attacker.Offense.u());
        if (w != null) { weaponOf.Remove(__result); weaponOf.Add(__result, w); }
    } catch (Exception ex_) { PatchGuard.Failed("Combat.Built", ex_); }
    }
    static Item Weapon(cwt a) { cd1 w; return weaponOf.TryGetValue(a, out w) ? new Item(w) : a.ai == null ? null : new Item(a.ai); }
    // cwt.x: the ammunition's type ("AR2:Y"), set only for attacks made by a weapon.
    static string Ammo(cwt a) { cd1 w; return weaponOf.TryGetValue(a, out w) || a.ai != null ? a.x.ToString() : null; }

    static List<DamagePart> Parts(List<csk> list) { return list == null ? new List<DamagePart>() : list.Select((p, i) => new DamagePart { Type = p.DamageType.ToString(), Amount = p.Amount, Index = i }).ToList(); }

    // Damage dealt from inside a damage handler ("5 more fire damage on every hit") comes back here: past a few levels
    // the handlers don't run again (an endless loop would end in a stack overflow, which nothing can catch).
    [ThreadStatic] static int depth;
    const int MaxDepth = 3;
    static Exception DamageDone(bool __state, Exception __exception) { if (__state) depth--; return __exception; }

    static void Incoming(nw __instance, cwt __0, out bool __state)
    { __state = false; try {
        depth++; __state = true;
        if (!Combat.ModifyIncomingDamage.Any || __0 == null || depth > MaxDepth) return;
        var target = __instance.a1();
        if (target == null || target.Dead) return;     // a corpse: the game does nothing, nor do the handlers
        Run("incoming damage", () =>
        {
            var d = new IncomingDamage { Target = Combat.OfData(__instance.a1()), Attacker = Attacker(__0), Weapon = Weapon(__0), Ammo = Ammo(__0), AttackerName = AttackerName(__0), ByPlayer = ByPlayer(__0), Hit = __0.b, Critical = __0.e, Parts = Parts(__0.f) };
            Combat.ModifyIncomingDamage.Run(h => h(d));
            if (d.Cancelled) { __0.b = false; return; }
            // Each of the game's parts takes the amount of the part made from it; one a handler removed counts as 0. Parts a
            // handler added, and changed types, aren't taken (the game's list is fixed by then).
            for (int i = 0; i < __0.f.Count; i++)
            {
                var mine = d.Parts.FirstOrDefault(x => x != null && x.Index == i);
                var p = __0.f[i]; p.Amount = mine == null ? 0 : Math.Max(0, mine.Amount); __0.f[i] = p;
            }
        });
    } catch (Exception ex_) { PatchGuard.Failed("Combat.Incoming", ex_); }
    }

    static void Resolved(nw __instance, cwt __0, cru __result)
    { try {
        if (!Combat.AttackResolved.Any || __0 == null || depth > MaxDepth) return;
        var target = __instance.a1();
        if (target == null || (target.Dead && (__result == null || !__result.c))) return;     // an attack on a corpse (not the one that killed it)
        Run("attack resolved", () =>
        {
            // A miss comes back with an outcome whose damage list is null (or none at all).
            var parts = __result == null ? new List<DamagePart>() : Parts(__result.a);
            var o = new AttackOutcome { Target = Combat.OfData(__instance.a1()), Attacker = Attacker(__0), Weapon = Weapon(__0), Ammo = Ammo(__0), AttackerName = AttackerName(__0), ByPlayer = ByPlayer(__0), Hit = __0.b && __result != null, Critical = __0.e, Killed = __result != null && __result.c, Parts = parts, HealthLost = parts.Sum(p => p.Amount) };
            Combat.AttackResolved.Run(h => h(o));
        });
    } catch (Exception ex_) { PatchGuard.Failed("Combat.Resolved", ex_); }
    }
}
}
