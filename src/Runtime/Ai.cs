// UnderRailWorks: NPC decisions in combat (sfall's FINDTARGET / BESTWEAPON hooks, RimWorld's think-tree patches). The
// game's side (measured from its code; research notes, not in the repo: music-console-feats-ai.md section 4): an NPC's
// combat turn walks a tree of nodes, one per frame. Target selection is the node bq1 (it stores "PrimaryTarget" in
// the NPC's AI properties); every special attack, psi ability, item use and consumable goes through cp.b(proxy, user,
// target); the whole turn is stepped by e1k.avi() (false: still busy; true: the turn is over).
//   Ai.ChooseTarget.Add(this, c => c.Npc.Name.Contains("Rathound") ? World.Player : null);
//   Ai.Acting.Add(this, a => { if (a.Action == "Frag Grenade") a.Cancel(); });
//   Ai.TakingTurn.Add(this, t => { if (frozen.Contains(t.Npc.EntityId)) t.EndTurn = true; });
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Arguments of Ai.ChooseTarget: the NPC and the character the game chose to fight.
    public sealed class NpcTarget
    { internal NpcTarget() { }
        // The NPC choosing whom to fight.
        public Character Npc { get; internal set; }
        // What the game chose: the NPC's current target after the game's choice (null: nothing to fight).
        public Character Chosen { get; internal set; }
    }

    // Arguments of Ai.Acting: an NPC about to use an ability or item (Cancel stops it), with its target.
    public sealed class NpcAction : Cancellable
    { internal NpcAction() { }
        // The character about to act (any but the player: party followers too).
        public Character Npc { get; internal set; }
        public string Action { get; internal set; }     // the capability's name (a special attack, psi ability, item use...)
        public Item Item { get; internal set; }         // for item uses
        public object Target { get; internal set; }     // a Character, an Item or null
        // Cancel (Cancellable): the NPC doesn't do it (the game gets no action back, as when the use isn't possible)
    }

    // Arguments of Ai.ShouldFlee: the NPC and whether the game would have it flee.
    public sealed class NpcFlight
    { internal NpcFlight() { }
        // The NPC whose combat tactic is choosing a branch.
        public Character Npc { get; internal set; }
        public bool Fleeing { get; internal set; }     // the game's choice
    }

    // Arguments of Ai.TakingTurn: the NPC whose combat turn it is; EndTurn ends it.
    public sealed class NpcTurn
    { internal NpcTurn() { }
        // The NPC whose combat turn is being stepped.
        public Character Npc { get; internal set; }
        // True: the NPC's turn ends now, before it acts further. A setting, not a veto (NpcTurn isn't a Cancellable:
        // nothing is refused, the turn is cut short): handlers run in load order and the last one's value is used, so a
        // later handler can set it back to false.
        public bool EndTurn { get; set; }
    }

    // Arguments of Ai.IgnoresTarget: an NPC choosing whom to fight, and one character it could choose.
    public sealed class TargetCandidate
    {
        internal TargetCandidate() { }
        // The NPC choosing.
        public Character Npc { get; internal set; }
        // A character it has seen and could fight.
        public Character Candidate { get; internal set; }
    }

    // NPC decisions: in combat whom to fight, whether to flee, their actions and turns; out of it, investigating a spot.
    public static class Ai
    {
        // A handler may return another character to fight (null: keep the game's choice). The lowest mod in the load order that answers wins.
        // Not taken: a character that isn't one (no character data) or one Works placed (World.Place: never a saved
        // target).
        public static readonly Hook<Func<NpcTarget, Character>> ChooseTarget = new Hook<Func<NpcTarget, Character>>("Ai.ChooseTarget");
        // An NPC (any character but the player) is about to use a special attack, psi ability, item or consumable.
        // Cancel: it doesn't.
        public static readonly Hook<Action<NpcAction>> Acting = new Hook<Action<NpcAction>>("Ai.Acting");
        // Every step of an NPC's combat turn (the game steps a turn one node of its AI at a time, at most once per
        // frame), not once per turn. EndTurn true: the turn ends at that step.
        public static readonly Hook<Action<NpcTurn>> TakingTurn = new Hook<Action<NpcTurn>>("Ai.TakingTurn");
        // Whether an NPC flees this step (the game's reasons: fear, civilians in danger, Scrambled Cortex). A handler
        // returns true (flee), false (don't: it fights or acts normally) or null (the game's choice). The lowest mod in the load order that answers wins.
        public static readonly Hook<Func<NpcFlight, bool?>> ShouldFlee = new Hook<Func<NpcFlight, bool?>>("Ai.ShouldFlee");

        // Characters an NPC leaves out when it chooses whom to fight: a handler returns true to leave
        // TargetCandidate.Candidate out (any handler's true does; the rest aren't asked). The game's own choice then
        // runs on the rest: detected, hostile, nearest, in sight first. None left: it does what it does with no enemy.
        // Example: a co-op mod leaves out players who are down.
        public static readonly Hook<Func<TargetCandidate, bool>> IgnoresTarget = new Hook<Func<TargetCandidate, bool>>("Ai.IgnoresTarget");

        // The character an NPC's AI is after now (its memory's current target), or null (none, or npc has no AI).
        // SetCurrentTarget(npc, null): it chooses again.
        public static Character CurrentTarget(Character npc)
        {
            var ai = npc == null ? null : (npc.Entity as c5x)?.GetAspect<bm6>();
            var t = ai == null ? null : new bzv(ai.y6()).g();
            return t == null ? null : Character.Of(t.a8());
        }
        // Sets the character npc's AI is after (its memory's current target); null or a non-character clears it, and it
        // chooses again. Does nothing when npc has no AI. Unlike ChooseTarget, Works-placed characters are taken.
        public static void SetCurrentTarget(Character npc, Character target)
        {
            var ai = npc == null ? null : (npc.Entity as c5x)?.GetAspect<bm6>();
            if (ai == null) return;
            new bzv(ai.y6()).a(target == null ? null : (target.Entity as c5x)?.GetAspect<amc>());
        }

        // Whether npc's AI can be sent to investigate a spot (Ai.Investigate): its out-of-combat behaviour (named in
        // its blueprint) has the game's "FulfillNoiseBackupRequest" branch. In the game's code those are
        // "soldier" (most armed humans) and the behaviours built on it (soldierPatrol, turret, machineGunTurret...),
        // "dog" and "neutralAnimal"; "Rathound" and the rest have none and ignore noises.
        // Turrets have the branch but can't walk (not seen in game). False for the player, a dead character, one
        // without an AI, or one whose behaviour isn't built yet.
        public static bool CanInvestigate(Character npc) { return Noise.Behaviour(npc) != null; }

        // Low-level: sends npc to investigate tile in its own area, the way the game sends an enemy that half-noticed a
        // sneaking player to the spot (the AI's "noise backup request": its cortex property NoiseBackup_NextRequestLocation).
        // The game's AI then, when no branch it ranks higher applies (a fight, for one): barks its "heard a
        // noise" line (CombatSpeakEvent.Special_HeardNoise; not in some of the game's special states), treks to the tile
        // ("TrekToBackupLoc") and, on arrival or when it can't get there, forgets it and goes back to what
        // it did. A second request replaces the first. Nothing else changes: it doesn't become hostile or detect anyone.
        // The request is a stock type in the NPC's AI properties, so it is saved with the game and a stock game loads it.
        // False (nothing done) when npc can't investigate (Ai.CanInvestigate) or tile is outside its area. It stops
        // about 1 tile from the tile. Intent-level: Stealth.MakeNoise.
        public static bool Investigate(Character npc, Point tile)
        {
            var ai = Noise.Behaviour(npc) == null ? null : (npc.Entity as c5x).GetAspect<bm6>();
            var area = npc == null ? null : npc.Area;
            if (ai == null || area == null || tile.X < 0 || tile.Y < 0 || tile.X >= area.Width || tile.Y >= area.Height) return false;
            ai.y6()[ddq.an] = new bt4(area.Name, new Vector3(tile.X, tile.Y, 0));
            return true;
        }

        // The tile npc's AI is investigating (Ai.Investigate, or the game's own noise: on its way there), else the one
        // it was just sent to and hasn't taken up yet; null when neither, or npc has no AI. In npc's own area.
        public static Point? InvestigatingAt(Character npc)
        {
            var ai = npc == null ? null : (npc.Entity as c5x)?.GetAspect<bm6>();
            if (ai == null) return null;
            var tile = eth.g(ai) ?? eth.f(ai);
            return tile == null ? (Point?)null : tile.Location;
        }
    }
}

namespace UnderRailWorks.Internal
{
    // Ai.CanInvestigate / Investigate: the AI's out-of-combat behaviour (bm6's el7 field: a ua, a tree of c96 nodes with
    // pd containers) and whether it has the noise branch.
    static class Noise
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly FieldInfo BehaviourField = typeof(bm6).GetFields(Any).FirstOrDefault(f => f.FieldType == typeof(el7));
        internal const string Branch = "FulfillNoiseBackupRequest";

        // npc's behaviour when it has the noise branch, else null.
        internal static el7 Behaviour(Character npc)
        {
            var c = npc == null ? null : npc.Entity as c5x;
            if (c == null || npc.IsPlayer || npc.IsDead || !npc.HasStats) return null;
            var ai = c.GetAspect<bm6>();
            var b = ai == null || BehaviourField == null ? null : BehaviourField.GetValue(ai) as el7;
            return b != null && Has(b as c96) ? b : null;
        }

        static bool Has(c96 node)
        {
            if (node == null) return false;
            if (node.Name == Branch) return true;
            var box = node as pd;
            if (box == null || box.g() == null) return false;
            foreach (var child in box.g()) if (Has(child)) return true;
            return false;
        }
    }

    static class AiHooks
    {
        static readonly FieldInfo Found = typeof(bq1).GetField("b", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);

        // Ai.IgnoresTarget: the left-out candidates count as passive (the game skips passive ones) during bq1.f7 only.
        static void Hide(bq1 __instance, out List<efk> __state)
        {
            __state = null;
            if (!Ai.IgnoresTarget.Any) return;
            try
            {
                var tactic = __instance.b();
                var npc = Character.Of(tactic.g().a8());
                foreach (var seen in new bzv(tactic.c().y6()).a().Values)
                {
                    var data = seen == null || seen.e() == null ? null : seen.e().aa();
                    if (data == null || data.Passive) continue;
                    var who = Character.Of(seen.e().a8());
                    var candidate = new TargetCandidate { Npc = npc, Candidate = who };
                    bool ignore = Ai.IgnoresTarget.RunUntil(h => h(candidate));
                    if (!ignore) continue;
                    data.Passive = true;
                    (__state ?? (__state = new List<efk>())).Add(data);
                }
            }
            catch (Exception ex) { Log.Warn("ai: IgnoresTarget: " + ex.Message); }
        }
        static Exception Unhide(Exception __exception, List<efk> __state)
        {
            if (__state != null) foreach (var d in __state) d.Passive = false;
            return __exception;
        }

        static void Target(bq1 __instance, ref abg __result)
        {
            if (!Ai.ChooseTarget.Any) return;
            try
            {
                var tactic = __instance.b();
                var self = tactic.g();
                var props = new bzv(tactic.c().y6());
                var current = props.g();
                var choice = new NpcTarget { Npc = Character.Of(self.a8()), Chosen = current == null ? null : Character.Of(current.a8()) };
                Character pick = null;
                Ai.ChooseTarget.RunUntil(h => (pick = h(choice)) != null);
                if (pick == null || pick == choice.Chosen) return;
                var amc = (pick.Entity as c5x)?.GetAspect<amc>();
                if (amc == null || World.IsPlaced(pick.Entity)) return;     // Works-placed characters vanish around saves: never a saved target
                props.a(amc);
                __result = (abg)Found.GetValue(__instance);
            }
            catch (Exception ex) { Log.Warn("ai: " + ex.Message); }
        }

        static readonly FieldInfo Branches = typeof(fh).GetField("a", BindingFlags.Instance | BindingFlags.Public);
        static readonly FieldInfo Root = typeof(or).GetField("j", BindingFlags.Instance | BindingFlags.NonPublic), Flee = typeof(or).GetField("k", BindingFlags.Instance | BindingFlags.NonPublic);

        // The root selector of the game's combat tactic (or.j, a fh) picks branch or.k to flee.
        static void Choose(fh __instance, ref abg __result)
        {
            if (!Ai.ShouldFlee.Any) return;
            try
            {
                var tactic = __instance.b() as or;
                if (tactic == null || Root.GetValue(tactic) != __instance) return;
                var flee = (abg)Flee.GetValue(tactic);
                var self = tactic.g();
                if (self == null || flee == null) return;
                var q = new NpcFlight { Npc = Character.Of(self.a8()), Fleeing = __result == flee };
                bool? answer = null;
                Ai.ShouldFlee.RunUntil(h => (answer = h(q)) != null);
                if (answer == null || answer.Value == q.Fleeing) return;
                if (answer.Value) { __result = flee; return; }
                // Not fleeing: the selector's next branch whose condition holds.
                foreach (var item in (List<arr>)Branches.GetValue(__instance))
                    if (item.a != flee && (item.b == null || item.b(tactic))) { __result = item.a; return; }
            }
            catch (Exception ex) { Log.Warn("ai: " + ex.Message); }
        }

        static bool Act(eu7 __0, c5x __1, object __2, ref ad5 __result)
        {
            if (!Ai.Acting.Any || __1 == null || World.Player == null || __1 == World.Player.Entity) return true;
            try
            {
                var cap = __0.p();
                var a = new NpcAction
                {
                    Npc = Character.Of(__1), Action = cap == null ? null : cap.Name, Item = __0.b9() is coh ? new Item((coh)__0.b9()) : null,
                    Target = __2 is coh ? (object)new Item((coh)__2) : __2 is c5x ? Character.Of((c5x)__2) : null,
                };
                Ai.Acting.Run(h => h(a));
                if (a.Cancelled) { __result = null; return false; }
            }
            catch (Exception ex) { Log.Warn("ai: " + ex.Message); }
            return true;
        }

        static bool Turn(e1k __instance, ref bool __result)
        {
            if (!Ai.TakingTurn.Any) return true;
            try
            {
                var self = __instance.g();
                if (self == null) return true;
                var t = new NpcTurn { Npc = Character.Of(self.a8()) };
                Ai.TakingTurn.Run(h => h(t));
                if (t.EndTurn) { __result = true; return false; }
            }
            catch (Exception ex) { Log.Warn("ai: " + ex.Message); }
            return true;
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(AiHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(bq1).GetMethod("f7"), prefix: m("Hide"), postfix: m("Target"), finalizer: m("Unhide"));
            harmony.Patch(typeof(fh).GetMethod("f7"), postfix: m("Choose"));
            harmony.Patch(typeof(cp).GetMethod("b", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(eu7), typeof(c5x), typeof(object) }, null), prefix: m("Act"));
            harmony.Patch(typeof(e1k).GetMethod("avi", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic), prefix: m("Turn"));
        }
    }
}
