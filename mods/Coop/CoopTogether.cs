// Co-op: the group is kept together where the single-player game moves or fights with its one player (host only).
// 0. Travel together (the host option TravelTogether): a zone change is refused while a player is farther than
//    TogetherTiles from whoever steps onto an exit (the floating "Everyone needs to be here (...)"), and from any other
//    joined character a script sends to a zone; not from the host's character sent by a script (a lift's conversation,
//    a ladder, a cutscene, World.Travel): that isn't the walker's choice, and refusing it could stop a scene half way.
//    Was Works' Party.NeedTogether(PartyNeed.EnterZone) until Dec 14 2026; now Co-op's handler of Zones.Leaving, first
//    among them (a refused leave reaches later handlers cancelled; Works packs no followers then).
// 1. Forced movement moves everyone. When the game's scripts put the host's character somewhere in the zone other
//    than by its own walking (a ladder, a conversation's or cutscene's "place the player at"; CoopGame.Teleported),
//    every other player's character is brought onto free tiles next to it, wherever in the zone
//    it was: downed ones too, dead ones not. A script that sends the host's character through the game's zone
//    change (a lift's conversation, a transfer to another place of the same zone) is travel: everyone arrives with
//    the host as after any exit, and the group needn't be together for it (0 asks it only of exits walked onto).
// 2. Gather on combat. When a fight starts (Works' Combat.Started), every player's character farther than
//    GatherTiles from the player the fight started on is brought next to that player, on the side away from the
//    enemies. Not on conversations.
// Each move goes to the joiners at once (JUMP): their copy puts the character there, calling off its walk, and their
// view goes with their own character. A move into another area of the zone sends them the world again instead (as
// after travel: a copy shows one area).
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class Coop
{
    // Gather on combat: players farther than this (tiles) from the player the fight started on are brought to them.
    const float GatherTiles = 10;
    // Brought characters go onto free tiles within this of whoever they are brought to.
    const int BesideTiles = 3;
    // Characters Co-op itself just moved (and when): CoopGame.Teleported reports those moves too, and they are nobody's script.
    readonly Dictionary<Character, DateTime> broughtAt = new Dictionary<Character, DateTime>();

    void LoadTogether()
    {
        CoopGame.Teleported += e => { if (listener != null && e.Character != null) Teleported(e); };
        GameEvents.Update.Add(this, e => CoopGame.TeleportTick(e.Seconds));
        Combat.Started.Add(this, e => { if (listener != null) GatherOnCombat(CoopGame.CombatInitiator()); });
        Zones.Leaving.Add(this, TravelTogetherCheck, HookOrder.First);
    }

    // Zones.Leaving: refused while the group isn't together (0 above). An error in the check is caught here and the
    // leave goes on: travel takes everyone along anyway (they arrive with the host), while a check that kept failing
    // and refused would shut every exit. Caught inside, so Works' hook never counts a failure and never switches the
    // rule's handler off (10 failures in a row would, for the rest of the session).
    int travelCheckErrors;
    void TravelTogetherCheck(ZoneLeave e)
    {
        try
        {
            var who = e.Character;
            if (!travelRule || e.Cancelled || who == null || !Party.Contains(who) || Party.Members.Count < 2) return;
            if (e.IsPlayer && !CoopGame.SteppedOntoExit(who)) return;     // the host's character sent by a script
            var missing = Party.Missing(who, TogetherTiles);
            if (missing.Count == 0) return;
            var names = string.Join(", ", missing.Select(c => c.Name).ToArray());
            Log.Info("party: " + who.Name + " can't EnterZone " + (e.To ?? "?") + ": " + names + " not within " + TogetherTiles + " tiles");
            e.Cancel();
            Notify.Over(who, "Everyone needs to be here (" + names + " isn't)", Color.Orange);
        }
        catch (Exception ex)
        {
            if (travelCheckErrors++ < 3) Log.Warn("party: the travel-together check failed" + (e.Cancelled ? "" : " (the leave goes on)") + ": " + ex);
        }
    }

    // The host's own character (World.Player is a joined character while its action runs).
    static Character HostCharacter() { return World.LocalPlayer; }

    // A party member was put somewhere else at once (CoopGame.Teleported).
    void Teleported(PartyTeleport e)
    {
        var c = e.Character;
        DateTime at;
        if (broughtAt.TryGetValue(c, out at)) { broughtAt.Remove(c); if ((DateTime.UtcNow - at).TotalSeconds < 1) return; }     // our own move, already sent
        // Within one area the joiners' copies put it there at once; into another area they get the world again
        // below (a copy shows one area: the tiles of another mean nothing there).
        bool crossed = e.FromArea != c.Area;
        if (!crossed) SendJump(c);
        // A joined player into another area of the zone (a blue exit, a ladder): everyone goes along, as with the
        // host's own (#11: a joiner's copy shows the host's area; theirs alone went there and walked by its tiles).
        if (!c.IsPlayer && crossed && seats.Values.Concat(orphans).Any(s => s.Character == c))
        {
            Log.Info(c.Name + " went into " + (c.Area == null ? "?" : c.Area.Name) + (e.ByExit ? " through an exit" : "") + " at " + Tile(c) + ": everyone comes along");
            var all = new List<Character>();
            var host = HostCharacter();
            if (host != null && host != c && !host.IsDead && host.Area != null) all.Add(host);
            all.AddRange(seats.Values.Concat(orphans).Select(s => s.Character).Where(m => m != null && m != c && !m.IsDead && m.Area != null && !all.Contains(m)));
            if (Bring(c, all, null, "moved", false) > 0) Notify.Log("Co-op: everyone was brought along with " + c.Name, Say);
            foreach (var s in seats.Values.Where(x => x.Character != null).ToList()) SendWorld(s);
            return;
        }
        if (!c.IsPlayer) { Log.Info("moved at once: " + c.Name + " to " + Tile(c) + " (from " + (int)Math.Round(e.From.X) + "," + (int)Math.Round(e.From.Y) + ")"); return; }
        Log.Info("the host's character was moved at once to " + Tile(c) + (e.FromArea != c.Area ? " in " + (c.Area == null ? "?" : c.Area.Name) : "") + " (from " + (int)Math.Round(e.From.X) + "," + (int)Math.Round(e.From.Y) + "): everyone comes along");
        var others = seats.Values.Concat(orphans).Select(s => s.Character).Where(m => m != null && m != c && !m.IsDead && m.Area != null).Distinct().ToList();
        int brought = Bring(c, others, null, "moved", !crossed);
        if (brought > 0) Notify.Log("Co-op: everyone was brought along", Say);
        if (crossed) foreach (var s in seats.Values.Where(x => x.Character != null).ToList()) SendWorld(s);
    }

    // A fight started: the players far from the one it started on are brought to them.
    void GatherOnCombat(Character initiator)
    {
        var host = HostCharacter();
        var players = new List<Character>();
        if (host != null && !host.IsDead && host.Area != null) players.Add(host);
        players.AddRange(seats.Values.Select(s => s.Character).Where(m => m != null && !m.IsDead && m.Area != null && !players.Contains(m)));
        if (players.Count < 2) return;
        // Who it started on: the player who started it; else the one the NPC that started it is after or has noticed
        // (the host's character if it is among them); with nobody named, the host's.
        Character anchor = null; string why;
        if (initiator != null && players.Contains(initiator)) { anchor = initiator; why = initiator.Name + " started it"; }
        else if (initiator != null)
        {
            var target = Ai.CurrentTarget(initiator);
            var noticed = players.Where(p => p == target || initiator.HasNoticed(p)).ToList();
            if (noticed.Contains(host)) anchor = host;
            else anchor = noticed.OrderBy(p => Dist(p, initiator)).FirstOrDefault() ?? players.OrderBy(p => p.Area == initiator.Area ? Dist(p, initiator) : float.MaxValue).First();
            why = initiator.Name + " started it on " + anchor.Name;
        }
        else { anchor = players[0]; why = "nobody named"; }
        var far = players.Where(p => p != anchor && (p.Area != anchor.Area || Dist(p, anchor) > GatherTiles)).ToList();
        Log.Info("a fight started (" + why + "): " + (far.Count == 0 ? "everyone is within " + GatherTiles + " tiles of " + anchor.Name
            : string.Join(", ", far.Select(p => p.Name + " (" + (p.Area != anchor.Area ? "another area" : Dist(p, anchor).ToString("0") + " tiles") + ")").ToArray()) + " brought to " + anchor.Name));
        if (far.Count == 0) return;
        // The enemies' side: the NPC that started it, else the nearest character hostile to the anchor.
        var foe = initiator != null && !players.Contains(initiator) && initiator.Area == anchor.Area ? initiator
            : World.CharactersNear(anchor.Position, 30).Where(x => !x.IsDead && !players.Contains(x) && x.Area == anchor.Area && x.AttitudeTo(anchor) == Attitude.Hostile).OrderBy(x => Dist(x, anchor)).FirstOrDefault();
        bool crossed = far.Any(p => p.Area != anchor.Area);
        int brought = Bring(anchor, far, foe, "gathered", !crossed);
        if (brought > 0) Notify.Log("Co-op: a fight started: " + string.Join(", ", far.Select(p => p.Name).ToArray()) + (far.Count == 1 ? " was" : " were") + " brought to " + anchor.Name, Say);
        if (crossed) foreach (var s in seats.Values.Where(x => x.Character != null).ToList()) SendWorld(s);
    }

    // Puts each of who on a free tile next to anchor (in its area), on the side away from awayFrom when given; their
    // walks are called off and, with jump, the joiners' copies told at once (not when someone changes area: the
    // caller sends the world again). How many were moved.
    int Bring(Character anchor, List<Character> who, Character awayFrom, string what, bool jump)
    {
        if (who.Count == 0 || anchor.Area == null) return 0;
        var tiles = TilesBeside(anchor, awayFrom == null ? (Vector3?)null : awayFrom.Position);
        if (awayFrom != null) Log.Info(what + ": " + tiles.Count + " free tiles next to " + anchor.Name + " at " + Tile(anchor) + ", away from " + awayFrom.Name + " at " + Tile(awayFrom) + ": " + string.Join(" ", tiles.Take(4).Select(t => t.X + "," + t.Y).ToArray()));
        int n = 0;
        foreach (var m in who)
        {
            if (tiles.Count == 0) { Log.Warn(what + ": no free tile next to " + anchor.Name + " for " + m.Name); continue; }
            var t = tiles[0]; tiles.RemoveAt(0);
            string from = Tile(m);
            broughtAt[m] = DateTime.UtcNow;
            if (!CoopGame.TeleportTo(m, anchor.Area, t.X, t.Y)) { broughtAt.Remove(m); Log.Warn(what + ": couldn't move " + m.Name); continue; }
            n++;
            Log.Info(what + ": " + m.Name + " from " + from + " to " + t.X + "," + t.Y + ", next to " + anchor.Name + " at " + Tile(anchor) + (downed.Contains(m) ? " (down)" : ""));
            if (jump) SendJump(m);
            var seat = seats.Values.FirstOrDefault(s => s.Character == m);
            if (seat != null && seat.Peer != null) seat.Peer.Send("SAID", what == "gathered" ? "a fight started: you were brought to " + anchor.Name : "you were brought along with " + anchor.Name);
        }
        return n;
    }

    static string Tile(Character c) { var p = c.Position; return (int)Math.Round(p.X) + "," + (int)Math.Round(p.Y); }

    // Free floor tiles within BesideTiles of c that connect to its tile through free floor (not the far side of a
    // wall) and that c's walk reaches (the game's path step: a "floor" tile can be shut to walking, #20), nearest
    // first; with away (where the enemies are), the tiles on the other side of c first.
    List<Point> TilesBeside(Character c, Vector3? away)
    {
        var at = c.Position; int ax = (int)Math.Round(at.X), ay = (int)Math.Round(at.Y);
        var free = new HashSet<Point>(World.FreeTilesNear(c.Area, ax, ay, BesideTiles));
        var reach = CoopGame.ReachableTiles(c, BesideTiles);
        if (reach != null) free.IntersectWith(reach);
        var depth = new Dictionary<Point, int>(); var queue = new Queue<Point>();
        var start = new Point(ax, ay); depth[start] = 0; queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            foreach (var d in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) })
            {
                var q = new Point(p.X + d.X, p.Y + d.Y);
                if (depth.ContainsKey(q) || !free.Contains(q)) continue;
                depth[q] = depth[p] + 1; queue.Enqueue(q);
            }
        }
        depth.Remove(start);
        // Whole tiles on both sides: with the positions part way through a step, tiles level with the anchor counted
        // as behind it (a test fight put the brought player at 20,2 beside Mira at 19,2, diagonally next to Waylon at
        // 19,1, before 19,3). Behind first, then the nearest, the most behind of those.
        int bx = 0, by = 0;
        if (away.HasValue) { bx = ax - (int)Math.Round(away.Value.X); by = ay - (int)Math.Round(away.Value.Y); }
        bool sided = bx != 0 || by != 0;
        Func<Point, int> behind = t => (t.X - ax) * bx + (t.Y - ay) * by;     // > 0: on the side away from the enemies
        return depth.Keys.OrderBy(t => sided && behind(t) <= 0 ? 1 : 0).ThenBy(t => depth[t]).ThenByDescending(t => sided ? behind(t) : 0)
            .ThenBy(t => (t.X - ax) * (t.X - ax) + (t.Y - ay) * (t.Y - ay)).ToList();
    }

    // JUMP <key> <x> <y> <z> <facing>: that character was put there at once (not a walk).
    void SendJump(Character c)
    {
        var key = KeyOf(c); if (key == null) return;
        var at = c.Position;
        foreach (var s in seats.Values.Where(x => x.InWorld && x.Peer != null && !x.Peer.Closed)) s.Peer.Send("JUMP", key, F(at.X), F(at.Y), F(at.Z), c.Facing);
    }

    // Joiner: the host's JUMP. The character stands there now, whatever it was doing here called off; our own: the
    // view goes with it.
    void JumpArrived(string[] w)
    {
        if (!inWorld || w.Length < 6) return;
        var c = w[1] == myKey ? World.Player : Local(w[1]);
        if (c == null || c.Area == null) return;
        float x = P(w[2]), y = P(w[3]), z = P(w[4]); int facing; int.TryParse(w[5], out facing);
        if (x < 0 || y < 0 || x > c.Area.Width - 1 || y > c.Area.Height - 1) return;     // not a tile of the area this copy shows
        Simulation.Apply(() => { c.TeleportTo((int)Math.Round(x), (int)Math.Round(y)); c.PlaceAt(new Vector3(x, y, z), facing); });
        hostPlaces[w[1]] = new HostPlace { At = new Vector3(x, y, z), Facing = facing }; settleTries.Remove(w[1]);
        Log.Info("jump: " + c.Name + " to " + F(x) + "," + F(y) + (w[1] == myKey ? " (my character: the view goes along)" : ""));
        if (w[1] == myKey) { Camera.Follow(c); Camera.CenterOn(c); }
    }
}
