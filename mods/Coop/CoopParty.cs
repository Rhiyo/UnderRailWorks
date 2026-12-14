// Co-op's own party rules on the game's internals (a part of CoopGame; Co-op's own Harmony patches, removed with the
// mod). Each was a Works party rule (PartyRule, Party.SetRule) that only Co-op used, moved here on Dec 14 2026 before it
// was ever released (Works keeps the rules any mod with companions could want: TriggersCountMembers,
// TrapsCountMembers, FightsCountMembers). On while hosting (Coop.Listen sets the switches); off, each patch returns
// at once and the game runs as it is.
//   ReactionsCountMembers         PartyRule.ReactionsCountMembers (2, retired)        test command coop.reactions
//   FactionArmorCountsAnyMember   PartyRule.FactionArmorCountsAnyMember (1, retired)  test command coop.armorcheck
//   SpareFromScripts              PartyRule.Safeguards (4, retired)
// Order against Works' patches on the same game methods:
// - amc.a(cwt, bool) (a character's death): Co-op's prefix is first (Priority.First), before Works' Saves.Dying, which
//   reads __runOriginal: a member spared is never put to Combat.Dying (measured Dec 10: with the default order the
//   lift's kill went to Combat.Dying and Co-op's downed rule downed the member instead of sparing them).
// - b64.acj / b64.aci / byh.aci (AI steps), cb2 / enj / e7c.jh (faction-armour conditions): Works has no patch there.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnderRailWorks;

static partial class CoopGame
{
    // --- Faction armour ---------------------------------------------------------------------------------------------
    // The game's faction-armour conditions (map data: "wearing CAU armor", "wearing Tchortist armor", "not wearing the
    // Gray Army uniform"; they read the player's gear) count the whole party: "wearing" if any member wears it, "not
    // wearing" only if none does. One disguised player is enough for the group.
    internal static bool FactionArmorCountsAnyMember;
    [ThreadStatic] static bool armorAlone;     // ArmorReport: asking the game about the player alone
    [ThreadStatic] static bool inArmor;
    // cb2 / enj ("wearing CAU / Tchortist armor") and e7c ("not wearing the Gray Army uniform"): each member's sheet in
    // turn as the player's (the game state's player sheet, swapped and back), the answers combined.
    static bool ArmorCheck(object __instance, object __0, ref bool __result)
    {
        if (inArmor || armorAlone || !FactionArmorCountsAnyMember) return true;
        try
        {
            var state = bpo.GetService<cnk>() == null ? null : bpo.GetService<cnk>().aqu();
            var saved = state == null ? null : state.v();
            if (saved == null) return true;
            var sheets = new List<au2>();
            foreach (var m in Party.Members)
            {
                var body = m.GameObject as c5x; var aspect = body == null ? null : body.GetAspect<amc>();
                var sheet = aspect == null ? null : aspect.aa() as au2;
                if (sheet != null && !sheets.Contains(sheet)) sheets.Add(sheet);
            }
            if (!sheets.Contains(saved)) sheets.Insert(0, saved);
            if (sheets.Count < 2) return true;
            bool wearing = !(__instance is e7c);     // e7c is the "not wearing" one: all must pass
            bool result = !wearing;
            inArmor = true;
            try
            {
                foreach (var sheet in sheets)
                {
                    state.a(sheet);
                    bool r = ((dth)__instance).jh(__0);
                    result = wearing ? result || r : result && r;
                }
            }
            finally { state.a(saved); inArmor = false; }
            __result = result;
            return false;
        }
        catch (Exception ex) { Log.Warn("party: armor check: " + ex.Message); inArmor = false; return true; }
    }

    // coop.armorcheck: each condition as the game asks it (the rule included), then for the player alone.
    internal static string ArmorReport()
    {
        Func<dth, string> both = d =>
        {
            bool party = d.jh(null);
            bool was = armorAlone; armorAlone = true;
            bool alone; try { alone = d.jh(null); } finally { armorAlone = was; }
            return party + " (player alone " + alone + ")";
        };
        var r = "armor: CAU " + both(new cb2()) + ", Tchortist " + both(new enj()) + ", not Gray Army " + both(new e7c()) + "; party rule " + (FactionArmorCountsAnyMember ? "on" : "off");
        Log.Info(r);
        return r;
    }

    // --- NPC reactions ----------------------------------------------------------------------------------------------
    // NPCs' own reactions to the player (walking up to talk, guards warning trespassers, attacking on sight, noticing a
    // sneaking player, idle comments: the AI steps whose code asks for the player's sheet) also react to the party's
    // other members: such a step is asked again with the player's body taken to be the member's (the sheet, so stats
    // and gear, stays the player's), and its action then runs for the member it passed for. Random steps that also
    // look at the player are asked once per member, so they come up a little more often.
    internal static bool ReactionsCountMembers;
    // b64.acj: an AI step's condition (its delegate a); b64/byh.aci: its action. A step "reads the player" if its
    // condition's code calls cyt.v() (the player's sheet): read once per method from its IL.
    const BindingFlags DeclaredInst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    static readonly FieldInfo StepCondition = typeof(b64).GetField("a", DeclaredInst);
    static readonly FieldInfo SheetBody = typeof(au2).GetFields(DeclaredInst).FirstOrDefault(f => f.FieldType == typeof(b0b));
    static readonly MethodInfo PlayerSheetCall = typeof(cyt).GetMethod("v", DeclaredInst, null, Type.EmptyTypes, null);
    static readonly Dictionary<MethodBase, bool> readsPlayer = new Dictionary<MethodBase, bool>();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<b64, b0b> passedFor = new System.Runtime.CompilerServices.ConditionalWeakTable<b64, b0b>();
    [ThreadStatic] static bool inReaction;
    // coop.reactions: steps found that read the player, how often they were asked again, passes for a member.
    static long reactionsAsked, reactionsPassed;
    static readonly HashSet<string> loggedPass = new HashSet<string>();
    internal static string ReactionReport()
    {
        int found; lock (readsPlayer) found = readsPlayer.Count(kv => kv.Value);
        var r = "reactions: " + (ReactionsCountMembers ? "on" : "off") + ", AI steps reading the player " + found + ", asked for members " + reactionsAsked + ", passed for a member " + reactionsPassed;
        Log.Info(r); return r;
    }
    static bool ReadsPlayer(MethodBase m)
    {
        bool r;
        if (m == null || PlayerSheetCall == null) return false;
        lock (readsPlayer) if (readsPlayer.TryGetValue(m, out r)) return r;
        try { r = HarmonyLib.PatchProcessor.ReadMethodBody(m).Any(kv => (kv.Key == System.Reflection.Emit.OpCodes.Call || kv.Key == System.Reflection.Emit.OpCodes.Callvirt) && Equals(kv.Value, PlayerSheetCall)); }
        catch { r = false; }
        lock (readsPlayer) readsPlayer[m] = r;
        return r;
    }
    static au2 PlayerSheet() { var g = bpo.GetService<cnk>(); var s = g == null ? null : g.aqu(); return s == null ? null : s.v(); }

    static bool ReactionCondition(b64 __instance, TimeSpan __0, double __1, ref bool __result)
    {
        if (inReaction || !ReactionsCountMembers || StepCondition == null || SheetBody == null) return true;
        try
        {
            var cond = StepCondition.GetValue(__instance) as Func<TimeSpan, double, bool>;
            if (cond == null || !ReadsPlayer(cond.Method)) return true;
            passedFor.Remove(__instance);
            var sheet = PlayerSheet();
            var own = sheet == null ? null : SheetBody.GetValue(sheet) as b0b;
            if (own == null) return true;
            inReaction = true;
            try
            {
                if (cond(__0, __1)) { __result = true; return false; }
                foreach (var m in Party.Members)
                {
                    var body = m.GameObject as b0b;
                    if (body == null || body == own || m.IsDead) continue;
                    SheetBody.SetValue(sheet, body);
                    bool ok;
                    reactionsAsked++;
                    try { ok = cond(__0, __1); } finally { SheetBody.SetValue(sheet, own); }
                    if (!ok) continue;
                    passedFor.Add(__instance, body); __result = true; reactionsPassed++;
                    var key = cond.Method.DeclaringType + "." + cond.Method.Name + "/" + m.Name;
                    lock (loggedPass) if (loggedPass.Add(key)) Log.Info("party: an NPC's AI step (" + (cond.Method.DeclaringType == null ? "?" : cond.Method.DeclaringType.Name) + ") reacts to " + m.Name);
                    return false;
                }
            }
            finally { inReaction = false; }
            __result = false;
            return false;
        }
        catch (Exception ex) { Log.Warn("party: reaction: " + ex.Message); inReaction = false; return true; }
    }
    sealed class ReactionState { public au2 Sheet; public b0b Own; }
    static void ReactionActing(b64 __instance, out ReactionState __state)
    {
        __state = null;
        b0b body;
        if (!ReactionsCountMembers || SheetBody == null || !passedFor.TryGetValue(__instance, out body)) return;
        var sheet = PlayerSheet(); var own = sheet == null ? null : SheetBody.GetValue(sheet) as b0b;
        if (own == null || body == null) return;
        SheetBody.SetValue(sheet, body);
        __state = new ReactionState { Sheet = sheet, Own = own };
    }
    static Exception ReactionActed(Exception __exception, ReactionState __state)
    {
        if (__state != null) try { SheetBody.SetValue(__state.Sheet, __state.Own); } catch { }
        return __exception;
    }

    // --- Scripts that clear a place ---------------------------------------------------------------------------------
    // Scripts that remove every non-player character in a place (the lift cutscenes kill whoever rides along) spare
    // joined players, before Works' Combat.Dying is asked (no handler sees such a death: it isn't one).
    internal static bool SpareFromScripts;
    // amc.a(cwt, bool) with no cause: a script's removal (the lifts).
    static bool ScriptDeath(amc __instance, cwt __0)
    {
        try
        {
            if (__0 != null || !SpareFromScripts) return true;
            var b = __instance.a8() as c5x;
            if (b == null || b.IsPlayer) return true;
            // Any party member, also one the game already marked dead on its way here (Party.Members lists the living).
            var who = MemberOf(b) ?? World.ByEntityId(b.qe().ToString());
            if (who == null || !Party.Contains(who)) return true;
            Log.Info("party: a script would have killed " + who.Name + " (a party member): spared");
            return false;
        }
        catch (Exception ex) { Log.Warn("party: script death: " + ex.Message); return true; }
    }

    static void InstallPartyRules(HarmonyLib.Harmony harmony, Func<string, HarmonyLib.HarmonyMethod> m, Func<string, HarmonyLib.HarmonyMethod> first, Action<MethodBase, string, Action> patch)
    {
        var death = typeof(amc).GetMethod("a", DeclaredInst, null, new[] { typeof(cwt), typeof(bool) }, null);
        patch(death, "a character's death (sparing players from scripts)", () => harmony.Patch(death, prefix: first("ScriptDeath")));
        if (StepCondition != null && SheetBody != null && PlayerSheetCall != null)
        {
            var cond = typeof(b64).GetMethod("acj", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(TimeSpan), typeof(double) }, null);
            patch(cond, "an AI step's condition", () => harmony.Patch(cond, prefix: m("ReactionCondition")));
            foreach (var t in new[] { typeof(b64), typeof(byh) })
            {
                var act = t.GetMethod("aci", DeclaredInst, null, new[] { typeof(TimeSpan), typeof(double) }, null);
                patch(act, "an AI step's action (" + t.Name + ")", () => harmony.Patch(act, prefix: m("ReactionActing"), finalizer: m("ReactionActed")));
            }
        }
        else Log.Warn("game: the AI step pieces weren't found: NPCs react to the host's character only");
        foreach (var t in new[] { typeof(cb2), typeof(enj), typeof(e7c) })
        {
            var check = t.GetMethod("jh", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(object) }, null);
            patch(check, "the faction-armour condition " + t.Name, () => harmony.Patch(check, prefix: m("ArmorCheck")));
        }
    }
}
