// UnderRailWorks: the party (the player and the characters a mod adds that count as players: companions a mod drives,
// other people's characters in a co-op mod), the party rules that count its members where the game counts only the
// player, and zone exits switched off. Mods that mean "the players" use Party.Members instead of World.Player, and so also work
// when a mod fills the party.
//   Party.Add(this, buddy);                                  // this character counts as a player
//   foreach (var c in Party.Members) c.Health = c.MaxHealth;  // any mod: everyone, not just this machine's player
//   Party.SetRule(this, PartyRule.FightsCountMembers, true);  // a fight goes on while an enemy has noticed any member
//   Exits.Disable(this, World.ZoneId, null, 9, 5);           // that exit tile (any area) does nothing until Enable
// A switched-off exit is refused where the game walks to it (ale.a(tile, trigger)), whoever walks, with a floating
// line over the character, as the game refuses. Nothing here is saved: mods set their rules in Load.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // Arguments of Party.FollowerArrived: a follower that travelled with the player.
    public sealed class FollowerArrival
    {
        internal FollowerArrival() { }
        // The follower as placed in the new zone (a new character: the game made a new body).
        public Character Follower { get; internal set; }
        // The follower as it was in the zone left (its body there; that zone is no longer loaded).
        public Character Old { get; internal set; }
    }

    // The party rules a mod turns on with Party.SetRule (each property of Party with the same name says what it does).
    // The numbers 1, 2 and 4 are retired (FactionArmorCountsAnyMember, ReactionsCountMembers, Safeguards: one
    // multiplayer mod's own rules, moved into it in Dec 2026) and never used again.
    public enum PartyRule { TriggersCountMembers = 0, TrapsCountMembers = 3, FightsCountMembers = 5 }

    // The party: the player and the characters that count as players (Party.Add), and the rules that count them
    // (SetRule).
    public static class Party
    {
        // A travelling follower arrived in the new zone with the player: FollowerArrival.Follower (the new character)
        // and Old (the one left behind).
        public static readonly Hook<Action<FollowerArrival>> FollowerArrived = new Hook<Action<FollowerArrival>>("Party.FollowerArrived");

        static readonly Dictionary<Character, string> others = PerGame.Track(new Dictionary<Character, string>(), "party members");

        // The player and the characters added (living, in this zone).
        public static IList<Character> Members
        {
            get
            {
                var list = new List<Character>();
                var p = World.LocalPlayer;     // not World.Player: while a member acts, that is the member
                if (p != null) list.Add(p);
                lock (others) foreach (var c in others.Keys.ToList()) { if (c.Area == null || c.IsDead) continue; if (!list.Contains(c)) list.Add(c); }
                return list;
            }
        }
        // The party member whose action is running (Party.As): World.Player is that character meanwhile, so mods written
        // for one player do for whoever acted what they'd do for the player. Null: the player's own.
        public static Character Acting { get { return acting; } }
        [ThreadStatic] static Character acting;
        // Runs a with who as the acting player (World.Player), back after (nests). Only for a party member other than
        // the player (Contains); for anyone else a runs with World.Player as it was.
        public static void As(Character who, Action a)
        {
            var before = acting;
            acting = who != null && !who.IsPlayer && Contains(who) ? who : before;
            try { a(); } finally { acting = before; }
        }
        // As As, for a game step that starts and ends in two hooks (a prefix and a finalizer): Begin returns the previous.
        internal static Character Begin(Character who) { var before = acting; acting = who != null && !who.IsPlayer && Contains(who) ? who : before; return before; }
        internal static void End(Character before) { acting = before; }

        // The map's player-only triggers also fire for the party's other members: story and quest triggers, trigger barks,
        // dialog and music areas, the scripted triggers marked player-only (the game's triggers on stepping in, out and
        // around). For that moment the member counts as the player (its IsPlayer flag and player aspect set, then put
        // back); what the trigger then does to "the player" itself (a dialog job, a cutscene) is the player's. NPCs' own
        // reactions to the player (walking up to talk, guards, attacking on sight) still see only the player.
        public static bool TriggersCountMembers { get { return RuleHolds[PartyRule.TriggersCountMembers].On; } }
        // While a map trigger runs for a party member (TriggersCountMembers): that member (e.g. a conversation the
        // trigger starts was set off by them). Null otherwise.
        public static Character TriggeringCharacter { get; internal set; }

        // Spotting and disarming traps work for the party's other members as for the player: a trap a member spots is
        // revealed (the game's reveal and "Trap detected!" are the player's), and disarming one gives them its XP. For
        // the scan or the disarm the member counts as the player (as for triggers).
        public static bool TrapsCountMembers { get { return RuleHolds[PartyRule.TrapsCountMembers].On; } }
        // A fight doesn't end while a hostile combatant (not passive) has noticed any living member in the zone, as the
        // game keeps it going for the player (it asks only about the player): the end is refused, with the game's
        // "Cannot end combat at this time." over that member when the end was asked for out loud.
        public static bool FightsCountMembers { get { return RuleHolds[PartyRule.FightsCountMembers].On; } }

        // Turns a party rule on for mod (on: true) or lets it go (false). A rule is on while any mod has it on; a mod's
        // go when it is switched off or reloaded. The rules' properties above say what each does. Throws
        // ArgumentNullException without a mod, ArgumentOutOfRangeException for a rule that isn't one.
        public static void SetRule(WorksMod mod, PartyRule rule, bool on)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            if (!RuleHolds.ContainsKey(rule)) throw new ArgumentOutOfRangeException("rule");
            HoldRule(mod.Id, rule, on);
        }
        internal static void HoldRule(string mod, PartyRule rule, bool on) { RuleHolds[rule].Set(mod, on); }
        static readonly Dictionary<PartyRule, ModHold> RuleHolds = ((PartyRule[])Enum.GetValues(typeof(PartyRule))).ToDictionary(r => r, r => new ModHold("Party." + r));

        // Makes c a party member for mod: a character that counts as a player (a companion the mod drives, another
        // person's character). Until Remove, a
        // save loading or a new game, or the mod is switched off (not saved), that switches on:
        // - Members lists it while it is alive and in the zone; Contains is true for it.
        // - Party.As can run code with it as World.Player (Party.Acting), and Works does so in the handlers of what it
        //   does: Inventory.ItemAdded / ItemRemoved / StackChanged for its bag, Progression.XpGained and LeveledUp,
        //   its use of an object (a placement's OnUse and everything the use sets off: Containers.Opening /
        //   ItemTaking...), Equipment.Equipping, Crafting.CraftAs.
        // - Stealth.MakeNoise doesn't send it to look (as it doesn't send the player).
        // - Each party rule a mod switches on (SetRule) counts it.
        // An outline colour of its own (Character.SetOutlineColor) is separate: any character can have one.
        public static void Add(WorksMod mod, Character c) { if (c != null) lock (others) others[c] = mod.Id; }

        // Takes c out of the party (it stays in the world). Nothing for the player or a character not added.
        public static void Remove(Character c) { if (c != null) lock (others) others.Remove(c); }
        // c is the player or a character added with Add (also when dead or in another zone, unlike Members).
        public static bool Contains(Character c) { if (c == null) return false; if (c.IsPlayer) return true; lock (others) return others.ContainsKey(c); }

        // The members farther than distance tiles from who (straight-line map distance, X and Y; empty: everyone's
        // there), e.g. for a rule that the group must be together to leave the zone (Zones.Leaving) or to start a
        // conversation (Dialogs.Starting).
        public static IList<Character> Missing(Character who, float distance)
        {
            if (who == null) return new List<Character>();
            var at = who.Position;
            return Members.Where(c => c != who && Vector2.Distance(new Vector2(c.Position.X, c.Position.Y), new Vector2(at.X, at.Y)) > distance).ToList();
        }

        // A save is loading: the characters added belong to the world that's going away (a mod adds them again once
        // they're placed in the loaded one).
        internal static void ForgetMembers() { lock (others) others.Clear(); }

        internal static void Forget(string mod)
        {
            lock (others) foreach (var c in others.Where(kv => kv.Value == mod).Select(kv => kv.Key).ToList()) others.Remove(c);
        }
    }

    // Zone exits (the tiles World.ExitTiles lists) switched off and on. An exit that's off refuses the walk to it (the
    // player's click and Character.TakeExitAt alike). The game's own exits can also be closed by its map scripts (each
    // exit trigger has a condition); this is on top of that.
    public static class Exits
    {
        static readonly Dictionary<string, string> off = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);     // "zone|area|x|y" -> mod ("" area: any)
        static string Key(string zone, string area, int x, int y) { return (zone ?? "") + "|" + (area ?? "") + "|" + x + "|" + y; }
        static bool SameTile(string key, string zone, int x, int y) { var p = key.Split('|'); return p.Length == 4 && string.Equals(p[0], zone ?? "", StringComparison.OrdinalIgnoreCase) && p[2] == x.ToString() && p[3] == y.ToString(); }
        // Switches off the exit on tile x, y of a zone's area (zone id as World.ZoneId shows it, area as Area.Name; null:
        // that tile in every area of the zone, a building's floors each have their own grid): a walk to that tile is
        // refused and the walker says "That way is closed.". One tile only: an exit of several tiles needs each. Kept
        // until Enable or the mod is switched off or reloaded; not saved. Throws ArgumentNullException without a mod.
        public static void Disable(WorksMod mod, string zone, string area, int x, int y)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            lock (off) off[Key(zone, area, x, y)] = mod.Id;
        }
        // Switches the exit on tile x, y back on (whichever mod switched it off): the switch-off made for that area;
        // area null: every switch-off of that tile in the zone, for any area or one.
        public static void Enable(string zone, string area, int x, int y)
        {
            lock (off)
            {
                if (area != null) { off.Remove(Key(zone, area, x, y)); return; }
                foreach (var k in off.Keys.Where(k => SameTile(k, zone, x, y)).ToList()) off.Remove(k);
            }
        }
        // No mod has switched off the exit on that tile of the zone's area, nor that tile in every area (true also
        // where there is no exit; the game's own conditions aren't checked here: Area.Exits has those). area null:
        // no switch-off of that tile in any area.
        public static bool IsEnabled(string zone, string area, int x, int y)
        {
            lock (off)
            {
                if (off.Count == 0) return true;
                if (area != null) return !off.ContainsKey(Key(zone, null, x, y)) && !off.ContainsKey(Key(zone, area, x, y));
                return !off.Keys.Any(k => SameTile(k, zone, x, y));
            }
        }
        internal static void Forget(string mod) { lock (off) foreach (var k in off.Where(kv => kv.Value == mod).Select(kv => kv.Key).ToList()) off.Remove(k); }
    }
}

namespace UnderRailWorks.Internal
{
    static class PartyHooks
    {
        // ale.a(tile, trigger): a character's walk to an exit (the player's click, TakeExitAt).
        static bool ToExit(ale __instance, ak1 __0)
        {
            try
            {
                var who = __instance.a8() as c5x;
                var area = who == null ? null : Character.Of(who).Area;
                if (__0 == null || Exits.IsEnabled(World.ZoneId, area == null ? null : area.Name, __0.Location.X, __0.Location.Y)) return true;
                if (who != null) Combat.Float(Character.Of(who), "That way is closed.", Color.Orange);
                return false;
            }
            catch (Exception ex) { Log.Warn("exits: " + ex.Message); return true; }
        }

        // crp.ahs(silent, strict): may the fight end? The game refuses while a hostile combatant has detected the player
        // (aqu().v() only); with Party.FightsCountMembers the party's other members count the same way, so a fight
        // doesn't end while enemies are after one of them.
        static bool MayEnd(bool __0, ref bool __result)
        {
            if (!Party.FightsCountMembers) return true;
            try
            {
                var members = Party.Members.Where(c => !c.IsPlayer && !c.IsDead && c.Area != null).ToList();
                if (members.Count == 0) return true;
                foreach (var m in members)
                {
                    var foe = World.CharactersNear(m.Position, 200).FirstOrDefault(e => e != m && !e.Passive && e.AttitudeTo(m) == Attitude.Hostile && e.HasNoticed(m));
                    if (foe == null) continue;
                    if (!__0) Combat.Float(m, "Cannot end combat at this time.", Color.Orange);
                    __result = false;
                    return false;
                }
            }
            catch (Exception ex) { Log.Warn("party: " + ex.Message); }
            return true;
        }

        // ya.e/f/g/h(entity): a trigger's enter / leave / move / step for an entity. A party member counts as the player
        // for the call (Party.TriggersCountMembers).
        sealed class AsPlayerState { public c5x Body; public amc Aspect; public bool WasPlayer, WasAspect; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ya, object> logged = new System.Runtime.CompilerServices.ConditionalWeakTable<ya, object>();
        static bool TriggerStarting(ya __instance, b0b __0, out AsPlayerState __state)
        {
            __state = null;
            // A copy of another game (Simulation.IsMirror): the map's triggers are the real game's to run (they start
            // conversations, cutscenes, quests there); here they'd run a second time, out of step.
            if (Simulation.IsMirror && !Simulation.Applying) { Simulation.Refuses("a map trigger"); return false; }
            try
            {
                var body = __0 as c5x;
                if (!Party.TriggersCountMembers || body == null || body.IsPlayer) return true;
                var c = Character.Of(body);
                if (c == null || !Party.Contains(c)) return true;
                var aspect = body.GetAspect<amc>();
                __state = new AsPlayerState { Body = body, Aspect = aspect, WasPlayer = false, WasAspect = aspect != null && aspect.@as() };
                World.SetPlayerFlag(body, true);
                if (aspect != null) aspect.h(true);
                Party.TriggeringCharacter = c;
                object seen;
                if (!logged.TryGetValue(__instance, out seen)) { logged.Add(__instance, c); Log.Write("party: " + c.Name + " counts as the player for a trigger (" + __instance.GetType().Name + ")"); }
            }
            catch (Exception ex) { Log.Warn("party: trigger: " + ex.Message); }
            return true;
        }
        static Exception TriggerDone(Exception __exception, AsPlayerState __state)
        {
            if (__state != null)
            {
                Party.TriggeringCharacter = null;
                try { World.SetPlayerFlag(__state.Body, __state.WasPlayer); if (__state.Aspect != null) __state.Aspect.h(__state.WasAspect); }
                catch (Exception ex) { Log.Warn("party: trigger restore: " + ex.Message); }
            }
            return __exception;
        }

        // --- Traps ----------------------------------------------------------------------------------------------------
        static bool IsMember(c5x body) { if (body == null || body.IsPlayer) return false; var c = Character.Of(body); return c != null && Party.Contains(c); }
        static AsPlayerState AsPlayer(c5x body)
        {
            var aspect = body.GetAspect<amc>();
            var st = new AsPlayerState { Body = body, Aspect = aspect, WasPlayer = false, WasAspect = aspect != null && aspect.@as() };
            World.SetPlayerFlag(body, true);
            if (aspect != null) aspect.h(true);
            return st;
        }
        // amc.a(List<ak1>): a character's trap and hidden-object scan; ds.fr: the disarm action.
        static void ScanStarting(amc __instance, out AsPlayerState __state)
        {
            __state = null;
            try { var b = __instance.a8() as c5x; if (Party.TrapsCountMembers && IsMember(b)) __state = AsPlayer(b); } catch (Exception ex) { Log.Warn("party: trap scan: " + ex.Message); }
        }
        static void DisarmStarting(ds __instance, out AsPlayerState __state)
        {
            __state = null;
            try { var b = __instance.vg() == null ? null : __instance.vg().q() as c5x; if (Party.TrapsCountMembers && IsMember(b)) __state = AsPlayer(b); } catch (Exception ex) { Log.Warn("party: disarm: " + ex.Message); }
        }
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
            Func<string, HarmonyLib.HarmonyMethod> hm = n => new HarmonyLib.HarmonyMethod(typeof(PartyHooks).GetMethod(n, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic));
            var scan = typeof(amc).GetMethod("a", all, null, new[] { typeof(List<ak1>) }, null);
            if (scan != null) harmony.Patch(scan, prefix: hm("ScanStarting"), finalizer: hm("TriggerDone")); else Log.Write("party: the trap scan wasn't found");
            var disarm = typeof(ds).GetMethod("fr", all, null, new[] { typeof(TimeSpan), typeof(TimeSpan) }, null);
            if (disarm != null) harmony.Patch(disarm, prefix: hm("DisarmStarting"), finalizer: hm("TriggerDone")); else Log.Write("party: the disarm action wasn't found");
            foreach (var name in new[] { "e", "f", "g", "h" })
            {
                var t = typeof(ya).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public, null, new[] { typeof(b0b) }, null);
                if (t != null) harmony.Patch(t, prefix: new HarmonyLib.HarmonyMethod(typeof(PartyHooks).GetMethod("TriggerStarting", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)),
                    finalizer: new HarmonyLib.HarmonyMethod(typeof(PartyHooks).GetMethod("TriggerDone", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            }
            var end = typeof(crp).GetMethod("ahs", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public, null, new[] { typeof(bool), typeof(bool) }, null);
            if (end != null) harmony.Patch(end, prefix: new HarmonyLib.HarmonyMethod(typeof(PartyHooks).GetMethod("MayEnd", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            var walk = typeof(ale).GetMethod("a", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public, null, new[] { typeof(ak1), typeof(ya) }, null);
            harmony.Patch(walk, prefix: new HarmonyLib.HarmonyMethod(typeof(PartyHooks).GetMethod("ToExit", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            Log.Write("party: hooks in place");
        }
    }
}
