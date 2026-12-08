// Co-op deaths. Co-op 0.0.1 has one rule, "Get up after the fight": a player at 0 health is downed (incapacitated,
// 1 health; enemies leave them alone, their turns pass) and gets up at a third of their health when the fight ends (a
// few seconds later if there's no fight). The code for two more rules is kept for a later version, not offered:
//   Others revive them       downed until another player standing next to them revives them
//   Dead for good            they die, as in single player; a joined player then watches (no new character mid-game)
// The host's character follows the same rule. Game over (the game's own) only when every player is down or dead, or
// when the host is down or dead and nobody else is playing (the last one leaving ends it).
// Works: Combat.Dying (cancel: left at 1 health), GameEvents.GameEnding (cancel: the game goes on), Session.EndGame.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class Coop
{
    internal int deathRule;     // 0 get up after the fight, 1 others revive, 2 dead for good
    static readonly string[] DeathRules = { "Get up after the fight", "Others revive them", "Dead for good" };
    readonly HashSet<Character> downed = new HashSet<Character>();
    const float ReviveTiles = 2.5f;
    bool ending;

    void LoadDeath()
    {
        deathRule = 0;     // the only rule offered for now (not a host option; saves' "options" can't change it)

        Combat.Dying.Add(this, d =>
        {
            if (listener == null || d.Character == null || !Party.Contains(d.Character)) return;
            if (deathRule == 2) { Notify.Log("Co-op: " + d.Character.Name + " died", Bad); return; }
            d.Cancel();
            Down(d.Character);
        }, HookOrder.First);
        Combat.Died.Add(this, e =>
        {
            // Dead for good: a joined player's character is gone. No new character mid-game (players only join in the
            // lobby): they stay connected and see the game, or leave.
            if (listener == null || deathRule != 2 || e.Character == null) return;
            var seat = seats.Values.FirstOrDefault(s => s.Character == e.Character);
            if (seat == null) return;
            if (seat.Record != null) { records.Remove(seat.Record); }
            CharacterControl.Release(e.Character); Party.Remove(e.Character);
            seat.Character = null; seat.Record = null; seat.InWorld = false;
            seat.Peer.Send("SAID", e.Character.Name + " is dead. You can watch the others, or leave.");
            seat.Peer.Send("DIED");
            CheckGameOver();
        });
        // The game's game over (a death in the player's faction): only when nobody's left playing.
        GameEvents.GameEnding.Add(this, g => { if (listener != null && !ending && AnyoneStanding()) g.Cancel(); }, HookOrder.First);
        Combat.Ended.Add(this, e => { if (listener != null && deathRule == 0 && !ending) foreach (var c in downed.ToList()) Revive(c, null); });
        // Any damage wakes an incapacitated character (the game's rule: a hit clears incapacitation): a downed player
        // hit again (the rest of a burst, a bleed) lies down again at once.
        var knocked = new HashSet<Character>();
        StatusEffects.Removed.Add(this, s => { if (listener != null && s.Code == "incapacitated" && s.Character != null && downed.Contains(s.Character)) knocked.Add(s.Character); });
        double outOfFight = 0;
        GameEvents.Update.Add(this, e =>
        {
            if (knocked.Count > 0) { foreach (var c in knocked.ToList()) if (downed.Contains(c)) StatusEffects.Apply(c, "incapacitated", 0, true); knocked.Clear(); }
            if (listener == null || downed.Count == 0 || deathRule != 0 || Combat.InCombat || ending) { outOfFight = 0; return; }
            if ((outOfFight += e.Seconds) < 3) return;     // downed outside a fight (a trap, a fall): up again after a moment
            outOfFight = 0;
            foreach (var c in downed.ToList()) Revive(c, null);
        });
        // Enemies leave a downed player alone: not a candidate when they choose whom to fight (the game's own choice runs
        // on everyone else it has detected).
        Ai.IgnoresTarget.Add(this, e => listener != null && e.Candidate != null && downed.Contains(e.Candidate));
        // ...and any action aimed at a downed player is called off (the NPC's tree tries something else).
        Ai.Acting.Add(this, a => { var t = a.Target as Character; if (listener != null && t != null && downed.Contains(t)) a.Cancel(); }, HookOrder.First);
        // A downed player's turn passes, the host's too (down means out of the fight: the host could still attack at 1
        // health before), and the host's clicks do nothing while down.
        Combat.TurnStarted.Add(this, e => { var c = e.Character; if (listener != null && c != null && downed.Contains(c)) c.EndTurn(); });
        Simulation.PlayerOrdering.Add(this, o => { var me = World.Player; if (listener != null && me != null && downed.Contains(me)) o.Cancel(); }, HookOrder.First);
    }

    void Down(Character c)
    {
        if (!downed.Add(c)) return;
        c.Health = 1;
        StatusEffects.Apply(c, "incapacitated", 0, true);
        // Enemies after them drop them and choose again (IgnoresTarget leaves them out).
        foreach (var e in World.CharactersNear(c.Position, 60).Where(e => e != c && !e.IsDead && Ai.CurrentTarget(e) == c)) Ai.SetCurrentTarget(e, null);
        Notify.Log("Co-op: " + c.Name + " is down" + (deathRule == 1 ? ": another player can revive them (Revive, next to them)" : ": they'll get up when the fight is over"), Bad);
        foreach (var s in seats.Values.Where(x => x.Peer != null)) s.Peer.Send("SAID", (s.Character == c ? "you're" : c.Name + " is") + " down" + (deathRule == 1 ? " (another player can revive " + (s.Character == c ? "you" : "them") + ")" : " until the fight is over"));
        if (c.IsTakingTurn) c.EndTurn();
        CheckGameOver();
    }

    // By: who revives (null: the rule's own getting up).
    bool Revive(Character c, Character by)
    {
        if (c == null || !downed.Remove(c)) return false;
        foreach (var e in c.StatusEffects.Where(e => e.Code == "incapacitated").ToList()) e.Remove();
        c.Health = Math.Max(1, (int)(c.MaxHealth / 3));
        var text = c.Name + " is back up" + (by != null ? " (" + by.Name + ")" : "");
        Notify.Log("Co-op: " + text, Say);
        foreach (var s in seats.Values.Where(x => x.Peer != null)) s.Peer.Send("SAID", text);
        return true;
    }

    // A player reviving someone downed next to them (Others revive them).
    string ReviveNear(Character by)
    {
        if (deathRule != 1) return "players get up by themselves after the fight in this game";
        if (downed.Contains(by)) return "you're down yourself";
        if (Combat.InCombat && !by.IsTakingTurn) return "not your turn";
        var c = downed.FirstOrDefault(d => d != by && Dist(d, by) <= ReviveTiles);
        if (c == null) return "nobody down next to you";
        Revive(c, by);
        if (Combat.InCombat) by.EndTurn();     // reviving takes the turn
        return "";
    }

    bool AnyoneStanding()
    {
        foreach (var c in Party.Members) if (!c.IsDead && !downed.Contains(c)) return true;
        return false;
    }

    // Everyone down or dead, or the host down/dead with nobody else playing: the game's game over.
    void CheckGameOver()
    {
        if (listener == null || ending) return;
        var host = World.Player;
        bool hostOut = host == null || host.IsDead || downed.Contains(host);
        bool othersPlaying = seats.Values.Any(s => s.Character != null && !s.Character.IsDead);
        if (AnyoneStanding() && !(hostOut && !othersPlaying)) return;
        ending = true;
        Notify.Log("Co-op: everyone is down", Bad);
        foreach (var s in seats.Values.Where(x => x.Peer != null)) s.Peer.Send("GAMEOVER");
        Session.EndGame();
    }
}
