// Co-op: the host's fight in a joiner's copy of the game (a part of CoopGame: game internals, Co-op's own Harmony
// patches). Was Works' Simulation.ShowCombat and CombatViewHooks until Dec 14 2026, moved here before it was ever
// released (Works keeps Combat.View, the read-only snapshot the host sends, and the general PlayerOrder for the
// player ending their turn).
// The game's side: the combat manager (crp) keeps the turn order (d4n entries: fighter, AP, MP), the index of whose
// turn it is, its state (azz: a no fight, b running, c starting) and phase (bh3: b someone acting). The HUD reads only
// those: the turn panel (AP, MP, whose turn), the AP bar, the End Turn button; ps.am5 / am6 switch the HUD into and out
// of combat mode. In a copy nothing ticks the manager (Simulation.Frozen), so what ShowCombat puts there sits in it
// until the next.
// In a copy (Simulation.IsMirror) outside Simulation.Apply, by Co-op's prefixes below:
// - a fight doesn't start (crp.ahn) or end (crp.ahs: "no"): the host's game decides both;
// - no turn ends (crp.ahq). The player's own End Turn (button, key, the automatic end with AP and MP spent) is Works'
//   PlayerOrder (EndTurn), raised by Works' prefix on the same method before this one (Works': Priority.First; this:
//   Priority.Last), which Co-op's handler sends to the host (END) and cancels.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks;

static partial class CoopGame
{
    const BindingFlags AnyMember = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly FieldInfo FightOrder = typeof(crp).GetFields(AnyMember).FirstOrDefault(f => f.FieldType == typeof(List<d4n>));
    static readonly FieldInfo FightByData = typeof(crp).GetFields(AnyMember).FirstOrDefault(f => f.FieldType == typeof(Dictionary<efk, d4n>));
    static readonly FieldInfo FightState = typeof(crp).GetFields(AnyMember).FirstOrDefault(f => f.FieldType == typeof(azz));
    static readonly FieldInfo FightPhase = typeof(crp).GetFields(AnyMember).FirstOrDefault(f => f.FieldType == typeof(bh3));
    static readonly FieldInfo FightTurn = typeof(crp).GetFields(AnyMember).FirstOrDefault(f => f.FieldType == typeof(int));     // the first int: whose turn (measured: f)
    static readonly FieldInfo FightTurnEnded = typeof(crp).GetFields(AnyMember).Where(f => f.FieldType == typeof(bool)).Skip(1).FirstOrDefault();     // i: the current turn ended, waiting to pass
    // d4n's fields b (the fighter, amc), c (AP), d (MP) share names with methods: by reflection.
    static readonly FieldInfo EntryFighter = typeof(d4n).GetField("b"), EntryAp = typeof(d4n).GetField("c"), EntryMp = typeof(d4n).GetField("d");
    static readonly ConstructorInfo NewEntry = typeof(d4n).GetConstructor(new[] { typeof(crp), typeof(amc) });
    static bool loggedFightPieces;

    // True while ShowCombat is setting the copy's fight (what the game does meanwhile isn't the player's doing).
    internal static bool ShowingCombat { get { return showingCombat; } }
    [ThreadStatic] static bool showingCombat;

    // For a joiner's copy: the HUD shows this fight (turn panel, AP bar, End Turn) as the host has it (its
    // Combat.View, sent as COMBAT). Fighters not in this game are left out. Inactive: out of combat mode. Nothing
    // without a game running or for a null view; errors are logged, not thrown.
    internal static void ShowCombat(CombatView view)
    {
        var m = bpo.GetService<d02>() as crp;
        if (m == null || view == null) return;
        if (FightOrder == null || FightByData == null || FightState == null || FightPhase == null || FightTurn == null || FightTurnEnded == null || EntryFighter == null || EntryAp == null || EntryMp == null || NewEntry == null)
        {
            if (!loggedFightPieces) { loggedFightPieces = true; Log.Warn("game: the fight's pieces weren't found: the host's fight isn't shown on this machine"); }
            return;
        }
        try { Show(m, view); }
        catch (Exception ex) { Log.Warn("combat view: " + ex.Message); }
    }

    static void Show(crp m, CombatView view)
    {
        var ps = bpo.GetService<ps>();
        bool was = m.ahg();
        var order = (List<d4n>)FightOrder.GetValue(m);
        var map = (Dictionary<efk, d4n>)FightByData.GetValue(m);
        showingCombat = true;
        try
        {
            if (!view.Active)
            {
                if (!was) return;
                FightState.SetValue(m, azz.a); FightTurn.SetValue(m, -1);
                order.Clear(); map.Clear();
                if (ps != null) ps.am6();
                return;
            }
            var entries = new List<d4n>();
            int current = -1;
            for (int i = 0; i < view.Fighters.Count; i++)
            {
                var f = view.Fighters[i];
                var e = f.Character == null ? null : f.Character.GameObject as c5x;
                var a = e == null ? null : e.GetAspect<amc>();
                var data = a == null ? null : a.aa();
                if (data == null) continue;
                d4n entry;
                if (!map.TryGetValue(data, out entry) || EntryFighter.GetValue(entry) != a) entry = (d4n)NewEntry.Invoke(new object[] { m, a });
                EntryAp.SetValue(entry, (double)f.ActionPoints); EntryMp.SetValue(entry, (double)f.MovementPoints);
                if (i == view.Current) current = entries.Count;
                entries.Add(entry);
            }
            map.Clear();
            foreach (var e in entries) map[((amc)EntryFighter.GetValue(e)).aa()] = e;
            order.Clear(); order.AddRange(entries);
            FightTurn.SetValue(m, current);
            Combat.Round = view.Round;     // a copy's manager never ends a round itself
            FightPhase.SetValue(m, bh3.b);
            FightTurnEnded.SetValue(m, false);
            FightState.SetValue(m, azz.b);
            if (!was && ps != null) ps.am5();
        }
        finally { showingCombat = false; }
    }

    // crp.ahq (a turn ends), crp.ahn (a fight starts), crp.ahs (may the fight end?) in a copy: the host's to decide.
    static bool MirrorTurnEnding() { return !Simulation.IsMirror || Simulation.IsApplying || showingCombat; }
    static bool MirrorFightStarting() { return !Simulation.IsMirror || Simulation.IsApplying; }
    static bool MirrorFightEnding(ref bool __result) { if (!Simulation.IsMirror || Simulation.IsApplying) return true; __result = false; return false; }
}
