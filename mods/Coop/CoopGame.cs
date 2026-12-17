// Co-op's own code on the game's internals (scrambled names: they change with game updates; Co-op is the one mod allowed
// them, mods/Coop/NOTES.md "Rules from the player"). Each piece was Works API added after Works 0.0.1 for Co-op and
// moved here on Dec 11 2026 before it was ever released (the owner: keep multiplayer plumbing in Co-op, promote to
// Works later what proves good). What each was in Works is named beside it. The patches are Co-op's own Harmony id
// ("mod.Coop"): Works removes them with the mod. Each does nothing while Co-op doesn't need it (not hosting, no handler).
//   InSight, SetFogOfWar, PlayScene                   Character.InSight, the World.FogOfWar setter, World.PlayScene
//   TeleportTo(c, area, x, y)                         Character.TeleportTo(Area, x, y)
//   UseAbilityOnItem                                  Character.UseAbility with an Item as its target
//   OrderTargetItemId                                 PlayerOrder.TargetItemId (read in a Simulation.PlayerOrdering handler)
//   LastLockOutcome / LockOutcome                     LockResult.Outcome (read in a Locks.Attempted handler)
//   CombatInitiator                                   CombatStart.Initiator (read in a Combat.Started handler)
//   Teleported / PartyTeleport                        Party.Teleported
//   ObjectDialogsAreThePlayers                        PartyRule.ObjectDialogsAreThePlayers
//   NoPickpocketing                                   part of PartyRule.Safeguards (moved Dec 14)
//   ShowCombat, the Mirror... prefixes (CoopCombat.cs) Simulation.ShowCombat, CombatViewHooks (moved Dec 14)
//   ReactionsCountMembers, FactionArmorCountsAnyMember, PartyRule's members of those names and Safeguards, with their
//   SpareFromScripts (CoopParty.cs)                   test commands works.reactions / works.armorcheck (moved Dec 14)
// Co-op's patches on Works' own methods (popups, keys, buttons for joiners) are in CoopWorks.cs, with their order.
// Order against Works' own patches on the same game methods (Works' are in place first):
// - tf.lj (a player order), crp.ahn (a fight starts): Co-op's prefix only notes an argument for its handler of Works'
//   event, which Works raises later in the same call (its prefix runs after Co-op's, Priority.First; its postfix after
//   every prefix).
// - d2b.a (a lock attempt): Co-op's postfix runs first (Priority.First) and notes the result before Works' postfix
//   raises Locks.Attempted.
// - dka.amu (a conversation by name): Co-op's prefix runs first (Priority.First): the player in the acting member's
//   place before Works' prefix builds or starts the conversation, and before Dialogs.Starting handlers, as in Works.
// - bim.a (an object's use): Co-op's prefix after Works' (default order): only when Works' let the use go on
//   (__runOriginal: a placement's OnUse said nothing against it).
// - ya.e/f/g/h (a map trigger): Co-op's prefix only notes who stepped onto an exit tile (SteppedOntoExit: the travel
//   rule, CoopTogether.cs; and Teleported).
// - dka.l (the pause count's effect, CoopPause.cs), the menus' open and close calls (e26, agw, ebm
//   n1/n2, dkk rd and a), crp.aho: Co-op's alone (Works patches none of them).
// - dka.am8 (the pickpocket window): Co-op's prefix after Works' (default order; Works' only counts the window for
//   its own window bookkeeping, and its finalizer counts back).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using UnderRailWorks;

// How a pick or hack ended (CoopGame.LastLockOutcome), in the order the game checks: the wrong tool for the lock, an
// electronic lock without power, not locked, a lock only a key opens, then the skill check. The names go to joiners
// (LOCK) and are what they show.
enum LockOutcome
{
    // It opened: the skill (with the tool's bonus) was enough.
    Opened = 0,
    // Too little skill for the lock's difficulty (the game's "Insufficient skill.").
    TooDifficult = 1,
    // A lock only a key opens (ObjectLock.Pickable false; the game's "This lock cannot be disabled.").
    NotPickable = 2,
    // It wasn't locked (the game's "It's already unlocked.").
    NotLocked = 3,
    // A pick on an electronic lock, or a hack on a mechanical one.
    WrongKind = 4,
    // An electronic lock whose door or container isn't powered (the game's "No power").
    NoPower = 5,
    // The game's attempt had no character with a sheet.
    NoCharacter = 6,
}

// A party member put somewhere else in the zone at once (CoopGame.Teleported): the member, at its new place, and where
// it was.
sealed class PartyTeleport
{
    // The member that was moved (the player or a character added). It is at its new place already.
    public Character Character;
    // Where it was (map tiles) at the game update before.
    public Vector3 From;
    // The area it was in then (Character.Area unless it was put into another area of the zone).
    public Area FromArea;
    // It went there through an exit tile it stepped onto (a blue exit within the zone), not by a script.
    public bool ByExit;
}

static partial class CoopGame
{
    internal static ModLog Log;
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static HarmonyLib.Harmony harmony;
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        CoopGame.harmony = harmony;
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(CoopGame).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
        Func<string, HarmonyLib.HarmonyMethod> first = n => { var h = m(n); h.priority = HarmonyLib.Priority.First; return h; };
        Action<MethodBase, string, Action> patch = (method, what, apply) => { if (method == null) Log.Warn("game: " + what + " wasn't found: " + what + " isn't handled as in co-op"); else apply(); };
        var order = typeof(tf).GetMethod("lj", Any, null, new[] { typeof(bad) }, null);
        patch(order, "the player's order", () => harmony.Patch(order, prefix: first("Ordering")));
        var fight = typeof(crp).GetMethod("ahn", Any);
        patch(fight, "the fight's start", () => harmony.Patch(fight, prefix: first("CombatStarting")));
        var lockTry = typeof(d2b).GetMethod("a", Any, null, new[] { typeof(amc), typeof(TimelapseVertigo.Playfield.Locale.LockType), typeof(int) }, null);
        patch(lockTry, "the lock attempt", () => harmony.Patch(lockTry, postfix: first("LockTried")));
        var useAction = typeof(b9t).GetMethod("fr", Any, null, new[] { typeof(TimeSpan), typeof(TimeSpan) }, null);
        var keyTry = typeof(d2b).GetMethod("a", Any, null, new[] { typeof(amc), typeof(bool) }, null);
        patch(useAction, "the use of an object", () => harmony.Patch(useAction, prefix: m("UseActing"), finalizer: m("UseActed")));
        patch(keyTry, "the lock's check on a use", () => harmony.Patch(keyTry, postfix: m("UseLockChecked")));
        var talk = typeof(dka).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault(x => x.Name == "amu" && x.GetParameters().Length == 10);
        patch(talk, "the conversation by name", () => harmony.Patch(talk, prefix: first("TalkStarting")));
        var use = typeof(bim).GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(x => x.Name == "a" && x.GetParameters().Length == 4 && x.GetParameters()[0].ParameterType == typeof(c5x) && x.ReturnType == typeof(bool));
        patch(use, "the object's use", () => harmony.Patch(use, prefix: m("Using")));
        foreach (var name in new[] { "e", "f", "g", "h" })
        {
            var t = typeof(ya).GetMethod(name, BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(b0b) }, null);
            patch(t, "the trigger's " + name, () => harmony.Patch(t, prefix: m("TriggerStarting")));
        }
        var speed = typeof(cnk).Assembly.GetType("d6f") == null ? null : typeof(cnk).Assembly.GetType("d6f").GetMethod("aq6", Any, null, new[] { typeof(int) }, null);
        patch(speed, "the game speed's setter", () => harmony.Patch(speed, prefix: m("SpeedChanging")));
        patch(TileRegister, "a tile's entities", () => harmony.Patch(TileRegister, prefix: m("TileRegistering")));
        var path = typeof(em1).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(czp), typeof(ale) }, null);
        patch(path, "a walk's path request", () => harmony.Patch(path, postfix: m("PathSetUp")));
        var pick = typeof(dka).GetMethod("am8", Any, null, new[] { typeof(b0b), typeof(object), typeof(csy) }, null);
        patch(pick, "the pickpocket window", () => harmony.Patch(pick, prefix: m("Pickpocketing")));
        // A joiner's copy: fights and turns are the host's (CoopCombat.cs).
        Func<string, HarmonyLib.HarmonyMethod> last = n => { var h = m(n); h.priority = HarmonyLib.Priority.Last; return h; };
        patch(fight, "the fight's start in a copy", () => harmony.Patch(fight, prefix: m("MirrorFightStarting")));
        var turnEnd = typeof(crp).GetMethod("ahq", Any);
        patch(turnEnd, "a turn's end in a copy", () => harmony.Patch(turnEnd, prefix: last("MirrorTurnEnding")));
        var fightEnd = typeof(crp).GetMethod("ahs", Any);
        patch(fightEnd, "the fight's end in a copy", () => harmony.Patch(fightEnd, prefix: m("MirrorFightEnding")));
        // The host's menus don't stop the world (CoopPause.cs).
        InstallPause(m, patch);
        // Co-op's own party rules (CoopParty.cs).
        InstallPartyRules(harmony, m, first, patch);
        var say = typeof(c0s).GetMethods().FirstOrDefault(x => x.Name == "a" && x.GetParameters().Length == 4 && x.GetParameters()[0].ParameterType == typeof(string));
        patch(say, "speech over a character's head", () => harmony.Patch(say, postfix: m("Speaking")));
        var attack = typeof(awq).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(amc), typeof(amc), typeof(cd1), typeof(bool) }, null);
        patch(attack, "an attack's terms", () => harmony.Patch(attack, postfix: m("AttackTerms")));
        Log.Info("game: Co-op's own hooks in place");
    }

    // --- Test probes (CoopTests.cs) -----------------------------------------------------------------------------------
    // aru.a(key, sound, volume, kind, loop, ...): an entity plays a sound (a door's open_close, a camera's "camera").
    static Action<string> soundListener; static DateTime soundUntil; static bool soundPatched;
    internal static void ListenSounds(double seconds, Action<string> to)
    {
        soundListener = to; soundUntil = DateTime.UtcNow.AddSeconds(seconds);
        PatchSounds();
    }
    static void PatchSounds()
    {
        if (soundPatched) return;
        soundPatched = true;
        var play = typeof(aru).GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(x => x.Name == "a" && x.GetParameters().Length == 6 && x.GetParameters()[1].ParameterType == typeof(string));
        if (play == null) { Log.Warn("game: the entity sound call wasn't found"); return; }
        harmony.Patch(play, postfix: new HarmonyLib.HarmonyMethod(typeof(CoopGame).GetMethod("SoundPlayed", BindingFlags.Static | BindingFlags.NonPublic)));
        // Every world sound (the zone's audio, dst.apt): passed on to joiners, and the test log.
        var world = typeof(dst).GetMethod("apt", BindingFlags.Instance | BindingFlags.Public);
        if (world == null) { Log.Warn("game: the zone's sound call wasn't found"); return; }
        harmony.Patch(world, prefix: new HarmonyLib.HarmonyMethod(typeof(CoopGame).GetMethod("WorldSoundStarting", BindingFlags.Static | BindingFlags.NonPublic)),
            postfix: new HarmonyLib.HarmonyMethod(typeof(CoopGame).GetMethod("WorldSoundPlayed", BindingFlags.Static | BindingFlags.NonPublic)));
    }

    // --- The world's sounds on a joiner's copy (#18) -------------------------------------------------------------------
    // Everything the world plays at a place goes through the zone's audio (dst.apt(key, entity, sound, volume, loop,
    // kind); only the interface's clicks go past it, e4z): an entity's sounds (aru), an attack's, a script's or a
    // conversation's (the elevator's buttons, "ElevatorPickFloor" on the Elevator object). A joiner's copy runs no
    // actions, AI or scripts, so it played none of those (measured in coop-elevator.sh: the host played the elevator's
    // two, the joiner none). The host passes each one-shot sound on (WorldSound: the entity, sound, volume, kind; loops
    // are an entity's own, which the copy starts itself: fans, buzzing lights) and the copy plays it on its copy of the
    // entity (PlayWorldSound), where its place makes it near or far as on the host. What the copy also plays itself (a
    // door set by DOOR, a camera's signal, a death playing out, a turret waking) counts once: the same sound on the same
    // entity within 1.5 s of the other is left out, whichever comes first.
    internal static Action<b0b, string, float, c9z> WorldSound;     // host: a one-shot world sound played here
    internal static bool MirrorSounds;                                // joiner: relayed sounds are coming (in the host's world)
    static bool playingRelayed;
    static readonly Dictionary<string, KeyValuePair<DateTime, bool>> recentSounds = new Dictionary<string, KeyValuePair<DateTime, bool>>();     // entity|sound -> when, relayed
    static bool RecentlyPlayed(string key, bool relayed)
    {
        KeyValuePair<DateTime, bool> was;
        return recentSounds.TryGetValue(key, out was) && was.Value == relayed && (DateTime.UtcNow - was.Key).TotalSeconds < 1.5;
    }
    static void NotePlayed(string key, bool relayed)
    {
        if (recentSounds.Count > 200) foreach (var k in recentSounds.Where(kv => (DateTime.UtcNow - kv.Value.Key).TotalSeconds >= 1.5).Select(kv => kv.Key).ToList()) recentSounds.Remove(k);
        recentSounds[key] = new KeyValuePair<DateTime, bool>(DateTime.UtcNow, relayed);
    }
    static bool WorldSoundStarting(b0b __1, string __2, bool __4, ref ef4? __result)
    {
        if (!MirrorSounds || __4 || __1 == null || __2 == null || !Simulation.IsMirror) return true;
        var key = __1.qe().ToString() + "|" + __2;
        if (playingRelayed) { NotePlayed(key, true); return true; }
        if (RecentlyPlayed(key, true)) { __result = null; Hear("left out (relayed a moment ago): " + __2); return false; }
        NotePlayed(key, false);
        return true;
    }
    internal static bool PlayWorldSound(b0b e, string sound, float volume, c9z kind)
    {
        if (e == null || e.Zone == null) return false;
        if (RecentlyPlayed(e.qe().ToString() + "|" + sound, false)) { Hear("relayed, left out (played here a moment ago): " + sound); return false; }
        var audio = e.Zone.GetAddon<ax1>();
        if (audio == null) return false;
        playingRelayed = true;
        try { audio.apu(e, sound, volume, false, kind); }
        finally { playingRelayed = false; }
        return true;
    }
    static void Hear(string line) { if (soundListener != null && DateTime.UtcNow <= soundUntil) soundListener(line); }
    static void WorldSoundPlayed(b0b __1, string __2, float __3, bool __4, c9z __5, ef4? __result)
    {
        try
        {
            if (WorldSound != null && !__4 && __1 != null && __2 != null && !Simulation.IsMirror) WorldSound(__1, __2, __3, __5);
            if (soundListener == null || DateTime.UtcNow > soundUntil) return;
            var at = __1 == null ? Vector3.Zero : __1.aj();
            soundListener("world " + (__1 == null ? "?" : __1.y8()) + " " + (__1 == null ? "" : __1.qe().ToString().Substring(0, 8)) + " @" + (int)at.X + "," + (int)at.Y + " " + __2 + (__4 ? " loop" : "") + " " + __5 + (playingRelayed ? " (relayed)" : "") + (__result.HasValue ? "" : " (not played)"));
        }
        catch (Exception ex) { Log.Warn("game: world sound: " + ex.Message); }
    }
    // Any entity of the current zone by its id (the game's own, as WorldObject.EntityId), null if none.
    internal static b0b AnyEntityById(string id)
    {
        Guid g; var zone = CurrentZone();
        if (zone == null || !Guid.TryParse(id, out g)) return null;
        foreach (var area in zone.Areas) if (area != null && area.Entities != null) foreach (var e in area.Entities) if (e.qe() == g) return e;
        return null;
    }
    // (tests) A character's sheet gender and the body's look (amc.am: "player", "player_female"...).
    internal static string LookText(Character c)
    {
        var e = c == null ? null : c.GameObject as c5x; var a = e == null ? null : e.GetAspect<amc>();
        if (a == null) return "none";
        var sheet = a.aa();
        return c.Name + ": sheet " + (sheet == null ? "none" : sheet.Gender.ToString()) + ", body " + a.am();
    }
    internal static string SetGender(Character c, string gender)
    {
        var e = c == null ? null : c.GameObject as c5x; var a = e == null ? null : e.GetAspect<amc>();
        if (a == null || a.aa() == null) return "none";
        a.aa().Gender = gender == "Female" ? TimelapseVertigo.Rules.Characters.Gender.Female : TimelapseVertigo.Rules.Characters.Gender.Male;
        return LookText(c);
    }
    static void SoundPlayed(aru __instance, string __0, string __1)
    {
        try
        {
            var e = __instance.a8();
            if (__0 == "camera" && CameraSound != null && e != null && !Simulation.IsMirror) CameraSound(e.qe().ToString(), __1);
            if (soundListener == null || DateTime.UtcNow > soundUntil) return;
            var at = e == null ? Vector3.Zero : e.aj(); soundListener((e == null ? "?" : e.y8()) + " " + (e == null ? "" : e.qe().ToString().Substring(0, 8)) + " @" + (int)at.X + "," + (int)at.Y + " " + __0 + " " + __1);
        }
        catch (Exception ex) { Log.Warn("game: sound: " + ex.Message); }
    }
    // The game's input switch (bcm.aaq: off while a workflow or a scene holds the input) and the in-game screen's
    // counters that switch parts of it off (dka: ac the HUD, ad the world view, ah the input holds, ai the fight's hold).
    internal static string InputText()
    {
        var input = bpo.GetService<bcm>(); var screen = bpo.GetService<ps>() as dka;
        var counters = screen == null ? "" : string.Join(" ", typeof(dka).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Where(f => (f.FieldType == typeof(int) || f.FieldType == typeof(bool)) && f.Name.Length <= 2 && string.CompareOrdinal(f.Name, "aa") >= 0 && string.CompareOrdinal(f.Name, "aj") <= 0).Select(f => f.Name + "=" + f.GetValue(screen)).ToArray());
        return "input " + (input == null ? "?" : input.aaq().ToString()) + "; " + counters;
    }
    // (tests) The player's area, a row of text per map row: '.' floor, '#' wall, '+' door, 'o' prop, ' ' nothing; floor
    // the player hasn't discovered ',' and anything else undiscovered '?'; '@' the player, 'A'-'Z' other characters by
    // their name's first letter.
    internal static List<string> MapRows()
    {
        var rows = new List<string>(); var p = World.Player; var area = p == null ? null : p.Area;
        if (area == null) return rows;
        var who = new Dictionary<Point, char>();
        foreach (var c in World.Characters.Where(c => !c.IsDead && c.Area == area)) who[new Point((int)Math.Round(c.Position.X), (int)Math.Round(c.Position.Y))] = c == p ? '@' : char.ToUpperInvariant((c.Name ?? "?").FirstOrDefault());
        for (int y = 0; y < area.Height; y++)
        {
            var row = new System.Text.StringBuilder(area.Width);
            for (int x = 0; x < area.Width; x++)
            {
                char ch;
                if (who.TryGetValue(new Point(x, y), out ch)) { row.Append(ch); continue; }
                var k = area.KindAt(x, y, false); bool known = area.KindAt(x, y, true) != TileKind.Nothing;
                row.Append(k == TileKind.Nothing ? ' ' : !known ? (k == TileKind.Floor ? ',' : '?') : k == TileKind.Floor ? '.' : k == TileKind.Wall ? '#' : k == TileKind.Door ? '+' : 'o');
            }
            rows.Add(row.ToString());
        }
        return rows;
    }
    // (tests) How the world view has an object: discovered and seen now by the view's observer (what it draws by under
    // the fog of war), its hidden flag (c5x.e) and opacity (c5x.ae).
    internal static string SeenText(string id)
    {
        var e = EntityById(id) as c5x;
        if (e == null) return "none";
        long observer = 1;
        try { var screen = bpo.GetService<ps>(); var who = screen == null || screen.akw() == null ? null : typeof(dnn).GetField("c").GetValue(screen.akw()) as bag; if (who != null) observer = who.d; } catch { }     // the view's observer, asked of the game itself
        var opacity = typeof(c5x).GetField("ae", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(e);
        return e.y8() + " @" + e.aj().X + "," + e.aj().Y + ": discovered " + ((b0b)e).b(observer) + ", seen now " + ((b0b)e).c(observer) + ", hidden flag " + e.e + ", opacity " + (opacity == null ? "own" : Convert.ToString(opacity, System.Globalization.CultureInfo.InvariantCulture)) + ", observer " + observer + ", drawn alpha " + Convert.ToString(e.ajl(), System.Globalization.CultureInfo.InvariantCulture) + ", sprite " + SpriteText(e);
    }
    // (tests) Follows one object through the world view's drawing for a moment: whether the view reaches it (a7m.vp),
    // with what, and whether its layers are built (c86.aiy), a line a second.
    static Guid drawWatch; static double drawWatchLog; static int drawCalls, drawBuilt, drawNull; static bool drawPatched; static string drawLast = "";
    internal static string DrawWatch(string id)
    {
        var h = harmony;
        var e = EntityById(id); if (e == null) return "none";
        drawWatch = e.qe(); drawCalls = drawBuilt = drawNull = 0;
        if (!drawPatched)
        {
            drawPatched = true;
            h.Patch(typeof(a7m).GetMethod("vp", BindingFlags.Instance | BindingFlags.Public), prefix: new HarmonyLib.HarmonyMethod(typeof(CoopGame).GetMethod("DrawVisit", BindingFlags.Static | BindingFlags.NonPublic)));
            h.Patch(typeof(a7m).GetMethod("a", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(cp9), typeof(a2f), typeof(bool), typeof(bkx) }, null), prefix: new HarmonyLib.HarmonyMethod(typeof(CoopGame).GetMethod("DrawLayerSeen", BindingFlags.Static | BindingFlags.NonPublic)));
            h.Patch(typeof(eg0).GetMethod("aiy", BindingFlags.Instance | BindingFlags.Public), postfix: new HarmonyLib.HarmonyMethod(typeof(CoopGame).GetMethod("DrawBuilt", BindingFlags.Static | BindingFlags.NonPublic)));
        }
        return "watching " + e.y8();
    }
    internal static string DrawWatchText() { return "visits " + drawCalls + ", layers built " + drawBuilt + ", none " + drawNull + "; " + drawLast + " || " + drawLayer; }
    static void DrawVisit(a7m __instance, b0b __0, bool __3)
    {
        if (__0 == null || __0.qe() != drawWatch) return;
        drawCalls++;
        try
        {
            const BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var drawn = (HashSet<Guid>)typeof(a7m).GetField("p", f).GetValue(__instance);
            var observer = typeof(dnn).GetField("c", f).GetValue(__instance) as bag;
            long o = observer == null ? -1 : observer.d;
            drawLast = "visit: already drawn " + drawn.Contains(__0.qe()) + ", observer " + o + ", discovered " + __0.b(o) + ", seen now " + __0.c(o) + ", A_3 " + __3 + ", an " + typeof(a7m).GetField("an", f).GetValue(__instance) + ", view " + __instance.GetType().Name;
        }
        catch (Exception ex) { drawLast = "visit: " + ex.Message; }
    }
    static int drawLayers; static string drawLayer = "";
    static void DrawLayerSeen(a2f __1, bool __2)
    {
        try
        {
            const BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var owner = __1 == null ? null : __1.n; var e = owner == null ? null : typeof(bym).GetField("b", f).GetValue(owner) as b0b;
            if (e == null || e.qe() != drawWatch) return;
            drawLayers++;
            Func<string, string> v = n => Convert.ToString(typeof(a2f).GetField(n, f).GetValue(__1), System.Globalization.CultureInfo.InvariantCulture);
            drawLayer = "layer drawn x" + drawLayers + ": tint " + v("e") + " f " + v("f") + " g " + v("g") + " alpha " + v("h") + " at " + v("m") + " source " + v("c") + " texture " + v("d") + " fade " + v("q") + " shader " + v("u") + " shaderPass " + __2 + " o " + v("o") + " b " + v("b") + "; entity colour " + e.ap() + " tile light " + string.Join("/", ((List<ak1>)typeof(b0b).GetField("l", f).GetValue(e)).Select(t => t.Lightning.ToString()).ToArray());
        }
        catch (Exception ex) { drawLayer = "layer: " + ex.Message; }
    }
    static void DrawBuilt(b0b __0, bym __result, a44 __3)
    {
        if (__0 == null || __0.qe() != drawWatch) return;
        if (__result == null) drawNull++; else drawBuilt++;
        drawLast += " | built " + (__result != null) + " with seen " + (__3 == null ? "?" : __3.b.ToString());
    }
    static string SpriteText(c5x e)
    {
        const BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Func<object, string, object> get = (o, n) => o == null ? null : o.GetType().GetField(n, f).GetValue(o);
        Func<object, string> text = o => Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture);
        var parts = new List<string>();
        var one = get(get(e, "o"), "b"); var many = get(get(e, "p"), "b");
        var sprites = new List<object>();
        if (one != null) sprites.Add(one);
        if (many != null) foreach (var x in (System.Collections.IEnumerable)get(many, "a")) sprites.Add(x);
        foreach (var x in sprites) parts.Add(text(get(x, "a")) + " frame " + text(get(x, "b")) + " alpha " + text(get(x, "d")) + " i " + text(get(x, "i")));
        string more = "";
        try
        {
            var tiles = (System.Collections.IList)typeof(b0b).GetField("l", f).GetValue(e);
            Func<ak1, IList<b0b>> held = t => ((SortedList<b0b, b0b>)typeof(ak1).GetField("c", f).GetValue(t)).Values;
            int on = 0; foreach (ak1 t in tiles) if (held(t).Contains(e)) on++;
            more += ", tiles " + tiles.Count + " (listed on " + on + ")";
            var at = e.Area == null ? null : e.Area.b((int)e.Location.X, (int)e.Location.Y);
            if (at != null) more += ", its tile holds " + string.Join("/", held(at).Select(x => (x == e ? "*" : "") + (x.y8() ?? "") + (x.IsFloor ? "(floor)" : "")).ToArray());
            more += ", x " + text(typeof(b0b).GetField("x", f).GetValue(e)) + ", j " + text(typeof(b0b).GetField("j", f).GetValue(e)) + ", aa " + text(typeof(b0b).GetField("aa", f).GetValue(e));
            var screen = bpo.GetService<ps>(); object view = screen == null ? null : screen.akw();     // the game's world view, asked of the game itself
            var maker = typeof(dnn).GetField("k", f).GetValue(view) as c86;
            var made = maker == null ? null : maker.aiy(e, (dnn)view, null, new a44(true, null, null));
            more += ", layers " + (made == null ? "none" : text(((System.Collections.ICollection)typeof(bym).GetField("a", f).GetValue(made)).Count) + " c " + text(typeof(bym).GetField("c", f).GetValue(made)) + " d " + text(typeof(bym).GetField("d", f).GetValue(made)) + " e " + text(typeof(bym).GetField("e", f).GetValue(made)));
            var i = typeof(dnn).GetField("i", f).GetValue(view); var h = typeof(dnn).GetField("h", f).GetValue(view);
            more += ", view i.a " + text(get(i, "a")) + " i.f " + text(get(i, "f")) + " h.a " + text(get(h, "a")) + " an " + text(typeof(a7m).GetField("an", f).GetValue(view));
        }
        catch (Exception ex) { more += ", probe: " + ex.GetType().Name + " " + ex.Message; }
        return (parts.Count == 0 ? "none" : string.Join(" | ", parts)) + more + ", layer " + e.Layer + ", d " + text(get(e, "d")) + ", ad " + text(get(e, "ad")) + ", ag " + text(get(e, "ag")) + ", size " + e.Size + ", area " + (e.Area == null ? "none" : "set");
    }
    static c1a CurrentZone() { var p = World.Player; var b = p == null ? null : p.GameObject as b0b; return b == null ? null : b.Zone; }
    internal static string QueueText()
    {
        var zone = CurrentZone(); var am = zone == null ? null : zone.ActionManager as ix;
        if (am == null) return "no zone";
        return string.Join(", ", am.g8().Where(i => !i.c && i.a != null).GroupBy(i => i.a is a4s && ((a4s)i.a).b() != null ? "a4s:" + ((a4s)i.a).b().GetType().Name : i.a.GetType().Name).Select(g => g.Key + " x" + g.Count()).ToArray());
    }
    internal static string SwitchesText()
    {
        var zone = CurrentZone();
        if (zone == null) return "no zone";
        var jobs = typeof(bsl).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Where(f => f.FieldType == typeof(cze)).ToList();
        var parts = new List<string>();
        foreach (var area in zone.Areas) if (area != null && area.Entities != null) foreach (var e in area.Entities.OfType<c5x>())
        {
            var power = e.GetAspect<axh>();
            if (power == null) continue;
            var sw = e.GetAspect<bim>() as bsl;
            var at = e.aj();
            parts.Add(e.qe().ToString().Substring(0, 8) + " " + e.y8() + " @" + (int)at.X + "," + (int)at.Y + " on " + power.i() + " powered " + power.f() + " grid " + power.h()
                + " aspects " + string.Join("/", e.Aspects.Select(x => x.GetType().Name).ToArray())
                + (sw == null ? "" : " lit " + sw.b() + " jobs " + string.Join("/", jobs.Select(f => { var j = f.GetValue(sw); return j == null ? "-" : j.GetType().Name; }).ToArray())));
        }
        return string.Join("; ", parts.ToArray());
    }
    // The zone's powered devices (dt5): name, place, powered (null: never refreshed), grids.
    internal static string DevicesText()
    {
        var zone = CurrentZone();
        if (zone == null) return "no zone";
        var parts = new List<string>();
        foreach (var area in zone.Areas) if (area != null && area.Entities != null) foreach (var e in area.Entities.OfType<c5x>())
        {
            var d = e.GetAspect<dt5>();
            if (d == null) continue;
            var at = e.aj();
            parts.Add(e.qe().ToString().Substring(0, 8) + " " + e.y8() + " @" + (int)at.X + "," + (int)at.Y + " " + (d.e().HasValue ? d.e().Value.ToString() : "?"));
        }
        return parts.Count + ": " + string.Join("; ", parts.ToArray());
    }

    // --- What a copy of the host's world doesn't do by itself ------------------------------------------------------
    // A security camera's signals (e5v: the light green/orange/red and its sound, "camera" CameraReset / CameraWarning /
    // CameraAlert) come from its behaviour (ezj), which a joiner's frozen copy never runs: the host passes each one on
    // (CameraSound: the camera's id, the sound) and the copy shows and plays it (CameraSignal). The sound plays only when
    // the light changes, as the game has it.
    internal static Action<string, string> CameraSound;
    internal static void WatchCameras() { PatchSounds(); }
    static readonly MethodInfo CameraLightIndex = typeof(e5v).GetMethod("a", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(c5x) }, null);
    internal static bool CameraSignal(string id, string sound)
    {
        var cam = EntityById(id);
        if (cam == null || cam.GetAspect<amc>() == null) return false;
        switch (sound)
        {
            case "CameraReset": e5v.d(cam); return true;
            case "CameraWarning": e5v.c(cam); return true;
            case "CameraAlert":
            {
                // e5v.b also turns the camera's faction on whoever it saw: the host's game does that (and its copy hears of it).
                // cam.p.b.a[i].c (names the compiler can't take here): the light's colour.
                var light = Path(cam, "p", "b", "a") as System.Collections.IList;
                if (CameraLightIndex == null || light == null) return false;
                var item = light[(int)CameraLightIndex.Invoke(null, new object[] { cam })];
                var colour = item == null ? null : item.GetType().GetField("c", Any);
                if (colour == null) return false;
                var was = colour.GetValue(item) as Color?;
                if (was != Color.Red) cam.c().a("camera", "CameraAlert");
                colour.SetValue(item, (Color?)Color.Red);
                return true;
            }
        }
        return false;
    }
    // The zone's lights (its lantern definitions, ah7: Enabled, by name). A light switch turns its lights on and off
    // through a map job (bzm, queued as a4s) that a joiner's frozen copy never runs: the switch and the power were
    // alike on both, the lit room wasn't (#10). The host passes on every light's state; the copy sets it (as bzm does).
    static readonly FieldInfo LanternsField = typeof(c1a).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).FirstOrDefault(f => f.FieldType == typeof(List<ah7>));
    internal static Dictionary<string, bool> Lights()
    {
        var all = new Dictionary<string, bool>();
        var zone = CurrentZone();
        var list = zone == null || LanternsField == null ? null : LanternsField.GetValue(zone) as List<ah7>;
        if (list != null) foreach (var l in list) if (l != null && !string.IsNullOrEmpty(l.Name)) all[l.Name] = l.Enabled;
        return all;
    }
    internal static bool SetLight(string name, bool on)
    {
        var zone = CurrentZone();
        var light = zone == null ? null : zone.i(name);
        if (light == null) return false;
        if (light.Enabled == on) return true;
        light.Enabled = on; light.d();
        return true;
    }

    // (tests) A security camera's signal as its behaviour gives it (e5v: warning / reset), on the camera whose id starts so.
    internal static string CameraTest(string idStart, string which)
    {
        var zone = CurrentZone(); if (zone == null) return "no zone";
        foreach (var area in zone.Areas) if (area != null && area.Entities != null) foreach (var e in area.Entities)
        {
            var cam = e as c5x;
            if (cam == null || cam.GetAspect<amc>() == null || !(idStart == "any" ? cam.y8() == "Security Camera" : cam.qe().ToString().StartsWith(idStart))) continue;
            if (which == "warning") e5v.c(cam); else e5v.d(cam);
            return "camera " + cam.qe().ToString().Substring(0, 8) + " " + which;
        }
        return "none";
    }
    // A door's own sound for opening or closing (b0e: the open sound n(), the close sound k(), key "open_close"), as its
    // use plays it: a joiner's copy sets the door's state quietly (DOOR), so it plays the sound too (#9).
    internal static bool DoorSound(string id, bool open)
    {
        var e = EntityById(id); var door = e == null ? null : e.GetAspect<bim>() as b0e;
        if (door == null) return false;
        var sound = open ? door.n() : door.k();
        if (string.IsNullOrEmpty(sound)) return false;
        var s = e.c();
        if (s == null) return false;
        s.a("open_close", false); s.a("open_close", sound);
        return true;
    }
    static object Path(object o, params string[] fields)
    {
        foreach (var f in fields)
        {
            if (o == null) return null;
            FieldInfo fi = null;
            for (var t = o.GetType(); t != null && fi == null; t = t.BaseType) fi = t.GetField(f, Any | BindingFlags.DeclaredOnly);
            o = fi == null ? null : fi.GetValue(o);
        }
        return o;
    }
    static c5x EntityById(string id)
    {
        Guid g; var zone = CurrentZone();
        if (zone == null || !Guid.TryParse(id, out g)) return null;
        foreach (var area in zone.Areas) if (area != null && area.Entities != null) foreach (var e in area.Entities) if (e.qe() == g) return e as c5x;
        return null;
    }
    // A player's XP on a copy, as the host has it (e3q, the player sheet's XP).
    internal static bool SetXp(Character c, int xp)
    {
        var body = c == null ? null : c.GameObject as c5x; var a = body == null ? null : body.GetAspect<amc>();
        var sheet = a == null ? null : a.aa() as e3q;
        if (sheet == null) return false;
        sheet.e(xp);
        return true;
    }

    // --- A downed player's tile doesn't stop anyone (#16) --------------------------------------------------------------
    // Each map tile keeps what the entities on it block (ak1.l: entity id -> its formation, registered by ak1.a(entity,
    // bool) whenever the entity's tiles are refreshed); path finding and walking ask it (ak1.f: all but the walker). A
    // downed player lying in a corridor stopped an enemy going for the players still standing (measured: an NPC walking
    // through a doorway waited at its edge while a player lay in it, and walked through with nobody there). A downed
    // player's entry is left out of its tiles (as the game's own scripts make a character walkable through, z = null),
    // in memory only: back when it gets up. Nothing of it is saved (a load rebuilds the tiles from the entities).
    static readonly HashSet<Guid> passable = new HashSet<Guid>();
    static readonly MethodInfo TileRegister = typeof(ak1).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(b0b), typeof(bool) }, null);
    static readonly FieldInfo EntityTiles = typeof(b0b).GetField("l", BindingFlags.Instance | BindingFlags.Public);     // its tiles
    static readonly FieldInfo TileBlocks = typeof(ak1).GetField("l", BindingFlags.Instance | BindingFlags.Public);      // what blocks it
    internal static void SetPassable(Character c, bool on)
    {
        var e = c == null ? null : c.GameObject as b0b;
        if (e == null) return;
        if (on ? !passable.Add(e.qe()) : !passable.Remove(e.qe())) return;
        // Its footprint too (b0b.z: what walking characters keep clear of), as the game's scripts do it: kept, and put
        // back when it gets up and around every save (FootprintsBack), so no save has a character without one.
        try
        {
            if (on) { footprints[e.qe()] = Footprint.GetValue(e); Footprint.SetValue(e, null); }
            else { object z; if (footprints.TryGetValue(e.qe(), out z)) { footprints.Remove(e.qe()); Footprint.SetValue(e, z); } }
        }
        catch (Exception ex) { Log.Warn("game: a downed player's footprint: " + ex.Message); }
        Retile(e);
        if (!on) e.ah();
    }
    static readonly FieldInfo Footprint = typeof(b0b).GetField("z", BindingFlags.Instance | BindingFlags.Public);
    static readonly Dictionary<Guid, object> footprints = new Dictionary<Guid, object>();
    // Around a save: the downed players' footprints back (true), then off again (false).
    internal static void FootprintsBack(bool back)
    {
        if (footprints.Count == 0) return;
        var zone = CurrentZone(); if (zone == null) return;
        foreach (var area in zone.Areas) if (area != null && area.Entities != null) foreach (var e in area.Entities)
        {
            object z;
            if (footprints.TryGetValue(e.qe(), out z)) Footprint.SetValue(e, back ? z : null);
        }
    }
    internal static void ClearPassable()
    {
        var ids = passable.ToList(); passable.Clear();
        var zs = new Dictionary<Guid, object>(footprints); footprints.Clear();
        var zone = CurrentZone();
        if (zone == null || ids.Count == 0) return;
        foreach (var area in zone.Areas) if (area != null && area.Entities != null) foreach (var e in area.Entities) if (ids.Contains(e.qe()))
        {
            object z; if (zs.TryGetValue(e.qe(), out z)) Footprint.SetValue(e, z);
            Retile(e); e.ah();
        }
    }
    static void Retile(b0b e)
    {
        try { var tiles = EntityTiles == null ? null : EntityTiles.GetValue(e) as List<ak1>; if (TileRegister != null && tiles != null) foreach (var t in tiles.ToList()) TileRegister.Invoke(t, new object[] { e, true }); }
        catch (Exception ex) { Log.Warn("game: a downed player's tiles: " + ex.Message); }
    }
    static bool TileRegistering(ak1 __instance, b0b __0)
    {
        if (passable.Count == 0 || __0 == null || !passable.Contains(__0.qe())) return true;
        var blocks = TileBlocks == null ? null : TileBlocks.GetValue(__instance) as Dictionary<Guid, bjp>;
        if (blocks == null) return true;
        blocks.Remove(__0.qe());
        return false;
    }

    static string KindText(Character c, int x, int y) { return c.Area == null ? "?" : c.Area.KindAt(x, y, false).ToString(); }

    // --- Where a character can go -------------------------------------------------------------------------------------
    // The tiles within radius of c that a walk from where c stands can reach, by the game's own path step (ale.p3, per
    // quarter-tile cell, as the path finder asks it; closed doors count as shut). A body is 3 x 3 cells from its
    // place's cell (a walk's start is Location * 4, its goal tile * 4, its size Size * 4 - 1: eiu): a place counts when
    // all 9 are passable, a tile when its place (x * 4, y * 4) joins c's through such places. Null: no way to ask
    // (not on a map). Works' tile kinds (World.FreeTilesNear) come from the objects on a tile; the path step from the
    // tile's blocking codes, and they disagree: Station Alpha's elevator tiles are "floor" to the first, every cell
    // shut to the second (#20: a joined character put there after the elevator never walked off it).
    internal static HashSet<Point> ReachableTiles(Character c, int radius)
    {
        var e = c == null ? null : c.GameObject as c5x; var a = e == null ? null : e.GetAspect<ale>();
        if (a == null || e.Area == null) return null;
        int area = e.Area.c();
        var at = c.Position; int sx = (int)Math.Floor(at.X * 4), sy = (int)Math.Floor(at.Y * 4);
        int tx = sx / 4, ty = sy / 4, minX = (tx - radius) * 4, maxX = (tx + radius) * 4 + 3, minY = (ty - radius) * 4, maxY = (ty + radius) * 4 + 3;
        var open = new Dictionary<Point, bool>();
        Func<int, int, bool> cell = (x, y) =>
        {
            var p = new Point(x, y); bool ok;
            if (open.TryGetValue(p, out ok)) return ok;
            ok = x >= 0 && y >= 0 && a.p3(new ee4(area, p), null).b == ac7.c;
            open[p] = ok; return ok;
        };
        Func<int, int, bool> body = (x, y) => { for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) if (!cell(x + i, y + j)) return false; return true; };
        var reached = new HashSet<Point> { new Point(sx, sy) }; var queue = new Queue<Point>(); queue.Enqueue(new Point(sx, sy));
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            foreach (var q in new[] { new Point(p.X + 1, p.Y), new Point(p.X - 1, p.Y), new Point(p.X, p.Y + 1), new Point(p.X, p.Y - 1) })
            {
                if (q.X < minX || q.X > maxX || q.Y < minY || q.Y > maxY || reached.Contains(q) || !body(q.X, q.Y)) continue;
                reached.Add(q); queue.Enqueue(q);
            }
        }
        var tiles = new HashSet<Point>();
        for (int y = ty - radius; y <= ty + radius; y++)
            for (int x = tx - radius; x <= tx + radius; x++)
                if (reached.Contains(new Point(x * 4, y * 4))) tiles.Add(new Point(x, y));
        return tiles;
    }
    // Whether a character like c could stand on tile x, y of its area (the path step's cells there, as ReachableTiles;
    // not whether it can get there). True when there's no way to ask.
    internal static bool CanStand(Character c, int x, int y)
    {
        var e = c == null ? null : c.GameObject as c5x; var a = e == null ? null : e.GetAspect<ale>();
        if (a == null || e.Area == null) return true;
        int area = e.Area.c();
        for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) if (a.p3(new ee4(area, new Point(x * 4 + i, y * 4 + j)), null).b != ac7.c) return false;
        return true;
    }
    // (tests) The path step on a tile for a character (ale.p3, centre of the tile): passable or not, and its cost.
    internal static string StepText(Character c, int x, int y)
    {
        var e = c == null ? null : c.GameObject as c5x; var a = e == null ? null : e.GetAspect<ale>();
        if (a == null || e.Area == null) return "none";
        var r = a.p3(new ee4(e.Area.c(), new Microsoft.Xna.Framework.Point(x * 4 + 1, y * 4 + 1)), null);
        var cells = new System.Text.StringBuilder();     // each quarter-tile cell of it, row by row
        for (int j = 0; j < 4; j++) { if (j > 0) cells.Append('/'); for (int i = 0; i < 4; i++) cells.Append(a.p3(new ee4(e.Area.c(), new Microsoft.Xna.Framework.Point(x * 4 + i, y * 4 + j)), null).b.ToString()); }
        return c.Name + " at " + x + "," + y + ": " + r.b + " cost " + r.a + " cells " + cells + " (lying there: " + passable.Count + "; tile " + KindText(c, x, y) + ")";
    }

    // --- Who opens doors on its way -------------------------------------------------------------------------------------
    // em1.a(czp, ale) sets a walk's path request up. Its p and q (the path options' b and c, d25) say whether the way may
    // lead through closed doors (tiles marked 512, 4194304), which the walk then opens as it gets there (dnf). For the
    // player both are the game's option "Automatically open doors" (a94.d); for anyone else p is the character's own
    // flag (d8o.d) and q is true. In co-op only one character per machine is the game's player, so a player's character
    // took any closed door on the other machines (#5: "doors randomly opening", "walked through a closed door": the
    // host's character's copy on a joiner's screen; and on the host a joined character opened doors whatever its
    // player's option said). Each player's character walks by its own player's option, on every machine (the owner's
    // decision of Dec 14 2026): OpensDoorsFor answers for a character by its id (the host: the joined characters, as
    // their players told it; a joiner: every player's character, as the host passed it on); null: not a player's, or
    // this machine's own player before anything is known: the game's own rule.
    internal static Func<string, bool?> OpensDoorsFor;
    // The game's option "Automatically open doors" on this machine.
    internal static bool PlayerOpensDoors { get { var g = bpo.GetService<cnk>(); var o = g == null ? null : g.aq1(); return o != null && o.c() != null && o.c().d(); } }
    // (tests) Sets that option for this run (as its tick box in the options does; nothing is written).
    internal static bool SetPlayerOpensDoors(bool on) { var g = bpo.GetService<cnk>(); var o = g == null ? null : g.aq1(); if (o == null || o.c() == null) return false; o.c().a(on); return true; }
    static void PathSetUp(czp __0, ale __1)
    {
        try
        {
            var ask = OpensDoorsFor; var who = __1 == null ? null : __1.a8();
            if (ask == null || __0 == null || who == null) return;
            var opens = ask(who.qe().ToString());
            if (opens == null) return;
            __0.p = __0.q = opens.Value;     // as the game sets a player's up
            var options = __0.l as d25;
            if (options != null) options.b = options.c = opens.Value;
        }
        catch (Exception ex) { Log.Warn("game: path request: " + ex.Message); }
    }

    // --- Game speed --------------------------------------------------------------------------------------------------
    // The game's speed (Speed Up / Slow Down, their keys and the HUD's buttons, apt.a/b): d6f.aq6(level), 0 to aq7() (4),
    // each level +25% (the world clock and everything in it). Not saved. A joiner's copy runs at the host's speed
    // (SPEED): while SpeedLocked, its own changes are refused (SpeedRefused is told) and only SetSpeed changes it.
    internal static bool SpeedLocked;
    internal static Action SpeedRefused;
    static bool settingSpeed;
    internal static int Speed { get { var g = bpo.GetService<cnk>(); return g == null ? 0 : g.aq5(); } }
    internal static void SetSpeed(int level)
    {
        var g = bpo.GetService<cnk>();
        if (g == null) return;
        settingSpeed = true;
        try { g.aq6(level); } finally { settingSpeed = false; }
    }
    static bool SpeedChanging()
    {
        if (!SpeedLocked || settingSpeed) return true;
        try { if (SpeedRefused != null) SpeedRefused(); } catch (Exception ex) { Log.Warn("game: speed: " + ex.Message); }
        return false;
    }

    // --- A character's pose ------------------------------------------------------------------------------------------
    // The game draws a character in the state of its current action (amc.af: an attack's Attack1/2, a throw, raising
    // the weapon, using something) at that action's frame (amc.x), else dead, else its fixed pose (amc.ap / amc.aq:
    // fields saved with it, e.g. an NPC sitting), stunned, idle. A joiner's copy runs no actions but walks (frozen), so
    // the host passes on the pose of each action (POSE) and the copy is drawn in it through the fixed pose, which goes
    // back to what it was after.
    static readonly FieldInfo PoseState = typeof(amc).GetField("ap", BindingFlags.Instance | BindingFlags.Public);
    static readonly FieldInfo PoseFrame = typeof(amc).GetField("aq", BindingFlags.Instance | BindingFlags.Public);
    // The state and frame of c's current action's own animation ("Attack1 3"), or null: no action with one, a plain walk, dying.
    internal static string ActionPose(Character c)
    {
        var e = c == null ? null : c.GameObject as c5x;
        var actions = e == null ? null : e.GetAspect<ny>();
        var now = actions == null ? null : actions.a();
        var state = now == null ? null : now.q1();
        // Move: only for a walk within a longer action (an attack's approach): a plain walk reaches the copy as WALK.
        if (state != null && state.Value == TimelapseVertigo.Playfield.Locale.CharacterState.Move && !(now is qy)) return null;
        if (state == null || state.Value == TimelapseVertigo.Playfield.Locale.CharacterState.Idle || state.Value == TimelapseVertigo.Playfield.Locale.CharacterState.Die) return null;
        var a = e.GetAspect<amc>();
        return a == null ? null : state.Value + " " + a.x();
    }
    sealed class Kept { public object State, Frame; }
    static readonly Dictionary<amc, Kept> keptPoses = new Dictionary<amc, Kept>();
    // c drawn in that state ("Attack1") at that frame; state null: its own pose again. False: no such state or character.
    internal static bool ShowPose(Character c, string state, int frame)
    {
        var e = c == null ? null : c.GameObject as c5x; var a = e == null ? null : e.GetAspect<amc>();
        if (a == null || PoseState == null || PoseFrame == null) return false;
        Kept kept;
        if (state == null)
        {
            if (!keptPoses.TryGetValue(a, out kept)) return true;
            keptPoses.Remove(a);
            PoseState.SetValue(a, kept.State); PoseFrame.SetValue(a, kept.Frame);
            return true;
        }
        TimelapseVertigo.Playfield.Locale.CharacterState s;
        if (!Enum.TryParse(state, out s)) return false;
        if (!keptPoses.ContainsKey(a)) keptPoses[a] = new Kept { State = PoseState.GetValue(a), Frame = PoseFrame.GetValue(a) };
        PoseState.SetValue(a, (TimelapseVertigo.Playfield.Locale.CharacterState?)s); PoseFrame.SetValue(a, (int?)frame);
        return true;
    }
    // c's current action and, for a sequence, its step under way ("btk/dsr"), for tests; "-": none.
    internal static string CurrentAction(Character c)
    {
        var e = c == null ? null : c.GameObject as c5x; var actions = e == null ? null : e.GetAspect<ny>();
        object now = actions == null ? null : actions.a();
        if (now == null) return "-";
        var seq = now as qy;
        object step = seq == null ? null : seq.aa();
        return now.GetType().Name + (step == null ? "" : "/" + step.GetType().Name);
    }
    // The state and frame the game draws c in now ("Attack1 3"; "Idle" without its frame).
    internal static string DrawnPose(Character c)
    {
        var e = c == null ? null : c.GameObject as c5x; var a = e == null ? null : e.GetAspect<amc>();
        if (a == null) return "?";
        var st = a.af();
        return st == TimelapseVertigo.Playfield.Locale.CharacterState.Idle ? "Idle" : st + " " + a.x();
    }
    // Forgets the poses kept (a new world loaded: those characters are gone).
    internal static void ForgetPoses() { keptPoses.Clear(); }

    // --- The action bar ----------------------------------------------------------------------------------------------
    // The HUD's action bar (ek7): per modifier key, the abilities and items on its slots (cl7), each an ability for "the
    // player" (dsx) with its item by id. The game keeps it in the game state (cyt's bau, written from the HUD at every
    // save, ps.amz) and puts it on the HUD when a game loads (dka.ank); a HUD built again for another player keeps it.
    // A joiner's copy loads the host's save at every zone change, which brought the host's bar onto the joiner's HUD:
    // the joiner's own goes into a file of theirs (the game's own serializer, as the game writes bau) before, and back
    // after.
    static ci3 Hud()
    {
        var s = bpo.GetService<ps>();
        var f = s == null ? null : s.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault(x => x.FieldType == typeof(ci3));
        return f == null ? null : f.GetValue(s) as ci3;
    }
    // bau's members share names (field a, the bar; static a(path) reads; b(path) writes; field b): by reflection.
    static readonly FieldInfo BarField = typeof(bau).GetField("a", BindingFlags.Instance | BindingFlags.Public);
    static readonly MethodInfo BarRead = typeof(bau).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string) }, null);
    static readonly MethodInfo BarWrite = typeof(bau).GetMethod("b", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
    // The HUD's bar into path. False: no HUD.
    internal static bool SaveActionBar(string path)
    {
        var s = bpo.GetService<ps>();
        var bar = s == null || Hud() == null ? null : s.amz();
        if (bar == null) return false;
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        var keep = new bau(); BarField.SetValue(keep, bar);
        BarWrite.Invoke(keep, new object[] { path });
        return true;
    }
    // The bar in path onto the HUD (its items found again by id, as after a load). False: no file or no HUD.
    internal static bool LoadActionBar(string path)
    {
        var hud = Hud();
        if (hud == null || hud.n() == null || !System.IO.File.Exists(path)) return false;
        var kept = BarRead.Invoke(null, new object[] { path });
        var bar = kept == null ? null : BarField.GetValue(kept) as cl7;
        if (bar == null) return false;
        hud.n().a(bar);
        return true;
    }
    // The bar's slots without a modifier key: "slot ability item" per slot holding something ("5 bd0 1a2b3c4d": the
    // item's id start, "none" without one, "unresolved" when it isn't found), for tests.
    internal static string ActionBarText()
    {
        var s = bpo.GetService<ps>();
        var bar = s == null || Hud() == null ? null : s.amz();
        List<av> slots;
        if (bar == null || bar.a == null || !bar.a.TryGetValue((Microsoft.Xna.Framework.Input.Keys)0, out slots) || slots == null) return "no bar";
        var parts = new List<string>();
        for (int i = 0; i < slots.Count; i++)
        {
            var v = slots[i];
            if (v == null) continue;
            object item = null; try { item = v.b9(); } catch { }
            var it = item as coh;
            parts.Add(i + " " + (v.p() == null ? "?" : v.p().GetType().Name) + " " + (v.h == null ? "none" : it == null ? "unresolved" : it.Id.ToString().Substring(0, 8)));
        }
        return parts.Count == 0 ? "empty" : string.Join("; ", parts.ToArray());
    }
    // Puts the player's item with that id (its first use) on slot i of the bar without a modifier key, for tests.
    internal static bool BindItem(int i, string itemId)
    {
        var hud = Hud(); var s = bpo.GetService<ps>();
        var bar = s == null || hud == null ? null : s.amz();
        var body = RealPlayerBody(); var data = body == null ? null : body.GetAspect<amc>();
        if (bar == null || bar.a == null || data == null) return false;
        Guid g; Guid.TryParse(itemId, out g);
        var item = data.aa().Bag.z2().FirstOrDefault(x => x.Id == g);
        var uses = item == null || item.Definition == null ? null : item.Definition.a2();
        var use = uses == null || uses.Count == 0 ? null : uses[0].Value;
        List<av> slots;
        if (use == null || !bar.a.TryGetValue((Microsoft.Xna.Framework.Input.Keys)0, out slots) || slots == null || i < 0 || i >= slots.Count) return false;
        slots[i] = ecf.a(use, new dsx(), item);
        hud.n().a(bar);
        return true;
    }

    // The player's character of this machine, also while a party member acts (World.Player is that member then;
    // Works' World.LocalPlayer): its entity.
    static c5x RealPlayerBody() { var p = World.LocalPlayer; return p == null ? null : p.GameObject as c5x; }
    static Character MemberOf(b0b body) { return body == null ? null : Party.Members.FirstOrDefault(m => ReferenceEquals(m.GameObject, body)); }
    // A party member other than the player (as Works' PartyHooks.IsMember).
    static bool IsMember(c5x body) { return body != null && !body.IsPlayer && MemberOf(body) != null; }

    // --- Sight, fog of war, scenes -------------------------------------------------------------------------------
    // The world view's observer (whose line of sight the fog of war draws by): dnn.c's d, 1 without one.
    static readonly FieldInfo ObserverField = typeof(dnn).GetField("c");
    static long Observer() { var screen = bpo.GetService<ps>(); var view = screen == null ? null : screen.akw(); var o = view == null ? null : ObserverField.GetValue(view) as bag; return o == null ? 1 : o.d; }

    // The player's side sees that character now (the game's line of sight for the world view's observer, which the fog
    // of war draws by), read from the game's sight state now. False when not in the world.
    internal static bool InSight(Character c)
    {
        try { var e = c == null ? null : c.GameObject as b0b; return e != null && c.Area != null && e.c(Observer()); }
        catch { return false; }
    }

    // false draws the whole map, the parts the player hasn't discovered too, as the game's own cutscenes do while their
    // camera shows a place away from the player (ps.anf); true puts the shroud back. Only how this machine's world
    // view draws: nothing is discovered by it, and nothing saved. A world view built again starts with the shroud on.
    // Nothing without a world view. (Read it with World.FogOfWar.)
    internal static void SetFogOfWar(bool on)
    {
        var screen = bpo.GetService<ps>();
        if (screen != null && screen.akw() != null) screen.anf(on ? edg.b : edg.a);
    }

    // Starts one of the game's scripted scenes by name, as its map jobs and scripts do: a cutscene, or a lift's ride
    // such as "Dc_ElevatorAscends" (the Deep Caverns exit lift). Open game windows close first, as the game does.
    // False: no game, or an unknown name (the game's compiled scenes only).
    internal static bool PlayScene(string name)
    {
        var screen = bpo.GetService<ps>();
        var game = bpo.GetService<cnk>();
        if (screen == null || game == null || game.aqu() == null || string.IsNullOrEmpty(name) || !SceneNames().Contains(name)) return false;
        screen.am3(name);
        return true;
    }
    // The game's compiled scene names (b06's table, filled from the [e79] classes when it starts).
    static ICollection<string> SceneNames()
    {
        var reg = bpo.GetService<bjk>();
        var f = reg == null ? null : reg.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic).FirstOrDefault(x => x.FieldType == typeof(Dictionary<string, Type>));
        var d = f == null ? null : f.GetValue(reg) as Dictionary<string, Type>;
        return d == null ? (ICollection<string>)new string[0] : d.Keys;
    }

    // --- Moving a character into another area of the zone ---------------------------------------------------------
    // The game's area of the current zone with that Works Area's name (null: none).
    static aud AreaOf(Area area)
    {
        var zone = CoopCopies.CurrentZone();
        return area == null || zone == null || zone.Areas == null ? null : zone.Areas.FirstOrDefault(a => a != null && a.y8() == area.Name);
    }
    // The Works Area for one of the current zone's game areas (null: none).
    static Area AreaOf(aud area)
    {
        if (area == null) return null;
        var name = area.y8();
        return World.ZoneAreas.FirstOrDefault(a => a.Name == name);
    }

    // As Character.TeleportTo(x, y), into an area of the current zone (World.ZoneAreas; a building's floors are areas):
    // the character leaves its own area and is put on tile x, y of that one, what it was doing called off (as the game's
    // scripts move a character between a zone's areas). Its own area: the same as TeleportTo(x, y). False: not on a map,
    // no area, or the tile is outside it. The tile isn't checked for floor.
    internal static bool TeleportTo(Character who, Area area, int x, int y)
    {
        var c = who == null ? null : who.GameObject as c5x;
        var game = AreaOf(area);
        if (c == null || who.Area == null || game == null || x < 0 || y < 0 || x >= area.Width || y >= area.Height) return false;
        who.StopWalk();     // a WalkTo under way would walk it back (as Character.TeleportTo(x, y) calls it off)
        a0l.a(c, game, new Vector3(x, y, 0), null, true);
        return true;
    }

    // --- Abilities aimed at an item --------------------------------------------------------------------------------
    // As Character.UseAbility(abilityId, itemId, target) with an item of the user's own bag or gear as the target (a
    // fusion cell's "recharge item" on a device): the ability as the game's own AI uses it (AP, cooldowns). False: no
    // such ability or item, the target isn't the user's, or not usable now.
    internal static bool UseAbilityOnItem(Character who, string abilityId, string itemId, Item target)
    {
        var c = who == null ? null : who.GameObject as c5x; var data = c == null ? null : c.GetAspect<amc>();
        var type = string.IsNullOrEmpty(abilityId) ? null : typeof(c3n).Assembly.GetType(abilityId);
        var cap = type == null ? null : dgk.c(type);
        if (data == null || cap == null || target == null) return false;
        var sheet = data.aa();
        var all = sheet.Bag.z2().Concat(sheet.Gear.d().Select(s => s.pp()).OfType<coh>()).ToList();
        coh item = null;
        if (!string.IsNullOrEmpty(itemId))
        {
            Guid g; Guid.TryParse(itemId, out g);
            item = all.FirstOrDefault(i => i.Id == g) ?? all.FirstOrDefault(i => i.Definition != null && i.Definition.a2() != null && i.Definition.a2().Any(u => u.Value == cap));
            if (item == null) return false;
        }
        // Its own item only (the game aims these at an item in the user's inventory window).
        Guid wantedId; Guid.TryParse(target.Id, out wantedId);
        var wanted = all.FirstOrDefault(i => i.Id == wantedId);
        if (wanted == null) return false;
        var proxy = ecf.a(cap, new eru(new Ouroboros.Playfield.References.EntityAspectReference<amc, amc>(data)), item);
        var aimed = proxy as eu7;
        if (aimed != null)
        {
            if (!aimed.yw()) { Log.Info("ability " + cap.GetType().Name + " for " + who.Name + ": not usable now (ready " + aimed.t() + ", allowed " + aimed.r() + ", cooled " + aimed.x() + ", in control " + data.aa().IsInControl + ", item " + (item != null) + ")"); return false; }
            if (cp.b(aimed, c, wanted) == null) { Log.Info("ability " + cap.GetType().Name + " for " + who.Name + ": refused at an item"); return false; }
            return true;
        }
        var toggle = proxy as bl6;
        if (toggle != null) return toggle.yw() && cp.a(toggle, c) != null;
        Log.Info("ability " + cap.GetType().Name + ": not an ability that can be used (" + (proxy == null ? "none" : proxy.GetType().Name) + ")");
        return false;
    }

    // tf.lj(order): the player's order, before Works' prefix raises Simulation.PlayerOrdering. An ability aimed at an
    // item (a fusion cell's "recharge item" on a device in the bag): that item's id (Item.Id); null for any other order.
    internal static string OrderTargetItemId;
    static void Ordering(bad __0)
    {
        OrderTargetItemId = null;
        try { if (__0 is du || __0 is e06) { var onItem = __0.a() as coh; if (onItem != null) OrderTargetItemId = onItem.Id.ToString(); } }
        catch (Exception ex) { Log.Warn("game: player order: " + ex.Message); }
    }

    // --- Locks -----------------------------------------------------------------------------------------------------
    // d2b.a(character, kind, bonus): the game's check of a pick or hack ended. How (for Locks.Attempted's handler: Works
    // raises it after this).
    internal static LockOutcome LastLockOutcome;
    // The game's result (c9b: a opened, b skill, c not pickable, d not locked, e the other kind of lock, g no power,
    // h no character; f is the key's "the door is open", never an attempt's).
    static void LockTried(c9b __result)
    {
        var r = __result;
        LastLockOutcome = r == c9b.a ? LockOutcome.Opened : r == c9b.c ? LockOutcome.NotPickable : r == c9b.d ? LockOutcome.NotLocked : r == c9b.e ? LockOutcome.WrongKind
            : r == c9b.g ? LockOutcome.NoPower : r == c9b.h ? LockOutcome.NoCharacter : LockOutcome.TooDifficult;
    }

    // b9t.fr: a character's use of an object (a plain click on a container, a door...) runs; on a locked one the game
    // checks the lock (d2b.a(character, false): a key opens it) and tells only its own player how it went: "Locked
    // (lockpicking 90)." (or the lock's own words) in the log and over the lock, with the lock's sound; "Unlocked." when
    // a key opened it; "No power" over an electronic lock without power. For a joined character nobody heard: LockedUse
    // (the character, the lock's object, the outcome: Locked, Unlocked or NoPower, the words over the lock, the line
    // for the log or null, mechanical) lets the host pass it on to their player.
    internal static Action<Character, string, string, string, string, bool> LockedUse;
    static readonly MethodInfo UseInitiator = typeof(b9t).GetMethod("d", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
    [ThreadStatic] static c5x usingMember;
    static void UseActing(b9t __instance)
    {
        usingMember = null;
        if (LockedUse == null || UseInitiator == null) return;
        try { var body = UseInitiator.Invoke(__instance, null) as c5x; if (IsMember(body)) usingMember = body; }
        catch (Exception ex) { Log.Warn("game: use: " + ex.Message); }
    }
    static Exception UseActed(Exception __exception) { usingMember = null; return __exception; }
    static void UseLockChecked(d2b __instance, amc __0, bool __1, c9b __result)
    {
        var body = usingMember;
        if (body == null || __1 || __0 == null || !ReferenceEquals(__0.a8(), body)) return;
        usingMember = null;     // once per use
        try
        {
            var lockBody = __instance.a8(); var member = MemberOf(body);
            if (lockBody == null || member == null || LockedUse == null) return;
            bool mech = __instance.j() == TimelapseVertigo.Playfield.Locale.LockType.Mechanical;
            string outcome, over, line;
            if (__result == c9b.b || __result == c9b.c)
            {
                // As the game words it (b9t): the lock's own text, with the skill it takes when it can be picked; else
                // "Locked (lockpicking 90)."
                var skill = __instance.e() ? " (" + (mech ? "lockpicking" : "hacking") + " " + __instance.p() + ")" : "";
                var own = __instance.i();
                outcome = "Locked"; over = line = string.IsNullOrEmpty(own) ? "Locked" + skill + "." : own + skill;
            }
            else if (__result == c9b.a) { outcome = "Unlocked"; over = "Unlocked"; line = "Unlocked."; }
            else if (__result == c9b.g) { outcome = "NoPower"; over = "No power"; line = null; }
            else return;
            LockedUse(member, lockBody.qe().ToString(), outcome, over, line, mech);
        }
        catch (Exception ex) { Log.Warn("game: use on a lock: " + ex.Message); }
    }
    // The lock's own "locked" sound (lock_unlock: LockedMech / LockedDigi) on this game's copy of the object.
    internal static bool LockedSound(string id, bool mech)
    {
        var e = EntityById(id); var s = e == null ? null : e.c();
        if (s == null) return false;
        s.a("lock_unlock", mech ? "LockedMech" : "LockedDigi");
        return true;
    }

    // --- The fight's start -------------------------------------------------------------------------------------------
    // crp.ahn(initiator, ...): a fight starts (or someone joins one). Who the game started it for, for Combat.Started's
    // handler (Works raises it in its postfix of the same call).
    static amc combatInitiator;
    static void CombatStarting(amc __0) { combatInitiator = __0; }
    // Who the game started the fight for: the first of the two who turned on each other (an NPC that noticed or attacked
    // someone, a character whose attack made an enemy: the game names only this one; an NPC's other side is usually
    // Ai.CurrentTarget), the player for the player's own combat key, the character given to Combat.Join. Null: the game
    // named nobody, or it isn't in the zone. Only in a Combat.Started handler.
    internal static Character CombatInitiator()
    {
        var e = combatInitiator == null ? null : combatInitiator.a8();
        return e == null ? null : World.Characters.FirstOrDefault(c => ReferenceEquals(c.GameObject, e));
    }

    // --- Teleported ----------------------------------------------------------------------------------------------------
    // A party member was put somewhere else in the zone at once instead of walking there: by one of the game's scripts (a
    // ladder, a conversation's or a cutscene's "place the player at", a script writing its position), or by a mod
    // (Character.TeleportTo, PlaceAt). Seen at the game update after the move: the member is more than 3 tiles from
    // where it was one update before (more than a walk covers in one), or in another area of the zone (also through an
    // exit tile walked onto: ByExit). Not for a change of zone, nor in a copy of another game (Simulation.IsMirror).
    internal static Action<PartyTeleport> Teleported;
    // Who set off an exit tile's trigger (b0j: to another area of the zone, cdo: to another zone) during this game
    // update: what moves it next is its own step onto the exit, not a script. Cleared every update (TeleportTick).
    static b0b exitStepped;
    // c stepped onto an exit tile during this game update (its next zone change is its own step, not a script's).
    internal static bool SteppedOntoExit(Character c) { return c != null && exitStepped != null && ReferenceEquals(exitStepped, c.GameObject); }
    static void TriggerStarting(ya __instance, b0b __0) { if (__instance is b0j || __instance is cdo) { exitStepped = __0; if (__instance is b0j && __0 != null) exitsTaken.Add(__0); } }
    // Members that set off an exit within the zone (b0j) since their last area change: the move into the other area can
    // come a few updates after the step (the game's transfer).
    static readonly HashSet<b0b> exitsTaken = new HashSet<b0b>();
    sealed class Stood { public aud Area; public Vector3 At; }
    static readonly Dictionary<b0b, Stood> stood = new Dictionary<b0b, Stood>();
    static DateTime stoodZone;
    const float JumpTiles = 3f, WalkTilesPerSecond = 15f;
    // Each game update (GameEvents.Update): every member's place against the update before.
    internal static void TeleportTick(double seconds)
    {
        var stepped = exitStepped; exitStepped = null;
        if (Teleported == null || Simulation.IsMirror) { if (stood.Count > 0) stood.Clear(); return; }
        if (stoodZone != World.ZoneLoadedAt) { stoodZone = World.ZoneLoadedAt; stood.Clear(); }     // another zone (or this one loaded again)
        var members = Party.Members;
        List<PartyTeleport> moved = null;
        foreach (var m in members)
        {
            var e = m.GameObject as b0b; var area = e == null ? null : e.Area;
            if (area == null) continue;
            var at = m.Position;
            Stood was;
            if (!stood.TryGetValue(e, out was)) { stood[e] = new Stood { Area = area, At = at }; continue; }
            float dx = at.X - was.At.X, dy = at.Y - was.At.Y;
            float far = Math.Max(JumpTiles, WalkTilesPerSecond * (float)seconds);
            // Into another area always counts, also through an exit tile (blue, within the zone): a copy shows one
            // area, so everyone's game must follow (#11).
            if (was.Area != area || (dx * dx + dy * dy > far * far && !ReferenceEquals(e, stepped)))
            {
                if (moved == null) moved = new List<PartyTeleport>();
                moved.Add(new PartyTeleport { Character = m, From = was.At, FromArea = AreaOf(was.Area), ByExit = ReferenceEquals(e, stepped) || exitsTaken.Contains(e) });
            }
            if (was.Area != area) exitsTaken.Remove(e);
            was.Area = area; was.At = at;
        }
        if (stood.Count > members.Count) foreach (var gone in stood.Keys.Where(k => !members.Any(m => ReferenceEquals(m.GameObject, k))).ToList()) stood.Remove(gone);
        if (moved != null) foreach (var t in moved) { try { Teleported(t); } catch (Exception ex) { Log.Warn("game: teleported: " + ex); } }
    }

    // --- An object's own conversation is the player's ---------------------------------------------------------------------
    // A conversation an object opens for whoever uses it (a personal computer, a terminal, a vending machine, an
    // elevator's panel) is the player's when one of the party's other members used it: the member walks there and uses
    // it as the game has it, and the conversation then opens with the player in the member's place (the player's
    // messages, access level, money and skill checks; Party.Acting is the member meanwhile). The objects that build their
    // conversation from their user are used again as the player for that, without the walk or the game's checks; a
    // conversation an object starts by name gets the player as the one who started it. Off: such a conversation opens
    // on this machine with the member as its talker. On while hosting.
    internal static bool ObjectDialogsAreThePlayers;

    // A joined player can't pickpocket while hosting (Coop.Listen sets it): the game's window for it opens for the
    // host's character, with the host's bag. Was Works' PartyRule.Safeguards until Dec 14.
    internal static bool NoPickpocketing;
    // dka.am8(thief, victim, handler): the pickpocket window.
    static bool Pickpocketing(b0b __0)
    {
        try
        {
            var b = __0 as c5x;
            if (!NoPickpocketing || !IsMember(b)) return true;
            var who = MemberOf(b);
            Log.Info("party: " + who.Name + " can't pickpocket (a joined player: the game's window for it is the host's)");
            Notify.Over(who, "Only the host can pickpocket in co-op.", Color.Orange);
            return false;
        }
        catch (Exception ex) { Log.Warn("game: pickpocket: " + ex.Message); return true; }
    }

    // The game's objects whose use opens a conversation they build themselves for their user (bim.mz calling dka.amv):
    // the power station console (ai9), the personal computer (cc4), a corpse with a conversation (ddh), the terminal
    // with access levels (yf), the vending machine (en8). Objects that start a conversation by name from their map
    // actions go through TalkStarting.
    static bool OpensOwnDialog(bim use) { return use is ai9 || use is cc4 || use is ddh || use is yf || use is en8; }
    [ThreadStatic] static bool asPlayer;     // Using's own call of the use for the player

    // bim.a(user, variant, skipCheck, skipDelay): an object is used. After Works' prefixes (Party.Acting is the member).
    static bool Using(bim __instance, c5x __0, string __1, ref bool __result, bool __runOriginal)
    {
        if (!__runOriginal) return false;     // Works' prefix refused it, or a placement's OnUse took it
        try
        {
            if (asPlayer || !ObjectDialogsAreThePlayers || !OpensOwnDialog(__instance) || !IsMember(__0)) return true;
            var body = RealPlayerBody();
            if (body == null || body == __0) return true;
            var member = MemberOf(__0); var player = MemberOf(body);
            Log.Info("party: " + (member == null ? "?" : member.Name) + " used " + (__instance.a8() == null ? "?" : __instance.a8().y8()) + ", which opens a conversation: opened for " + (player == null ? "?" : player.Name));
            asPlayer = true;
            try { __result = __instance.a(body, __1, true, true); } finally { asPlayer = false; }
            return false;
        }
        catch (Exception ex) { Log.Warn("game: object use: " + ex.Message); return true; }
    }

    // dka.amu(name, initiator, target, actors, ignoreCombat, barkMode, ...): a conversation started by name with the
    // acting party member as the one who started it (its use of an object whose map actions start one): the player in
    // its place, also among the conversation's actors. Not for barks, nor in a copy of another game (its conversations
    // are the real game's).
    static bool loggedTalker;
    static void TalkStarting(ref b0b __1, List<ble> __3, bool __5)
    {
        try
        {
            if (__5 || !ObjectDialogsAreThePlayers || Simulation.IsMirror) return;
            var acting = Party.Acting;
            if (acting == null || __1 == null || !ReferenceEquals(acting.GameObject, __1)) return;
            var body = RealPlayerBody(); var member = __1 as c5x;
            if (body == null || member == null || body == member) return;
            var mine = member.GetAspect<j7>(); var theirs = body.GetAspect<j7>();
            if (__3 != null && mine != null)
            {
                int i = __3.IndexOf(mine);
                if (i >= 0) { if (theirs != null && !__3.Contains(theirs)) __3[i] = theirs; else __3.RemoveAt(i); }
            }
            if (!loggedTalker) { loggedTalker = true; var player = MemberOf(body); Log.Info("party: a conversation " + acting.Name + " started by using something opens for " + (player == null ? "?" : player.Name) + " (logged once)"); }
            __1 = body;
        }
        catch (Exception ex) { Log.Warn("game: conversation: " + ex.Message); }
    }

    // (tests) A character's gear's ItemEquipped/ItemUnequipped handlers the game can't write into a save or export (not
    // its data-model methods: the HUD's weapon button, dvx, while the HUD is attached): their targets, attached or not,
    // and where their control's root is ("hud": the in-game screen, "current": the screen shown); "clean" without any.
    static readonly FieldInfo GearEquipped = typeof(acd).GetField("i", BindingFlags.Instance | BindingFlags.NonPublic), GearUnequipped = typeof(acd).GetField("j", BindingFlags.Instance | BindingFlags.NonPublic);
    internal static string GearHandlersText(Character c)
    {
        var e = c == null ? null : c.GameObject as c5x; var a = e == null ? null : e.GetAspect<amc>(); var k = a == null ? null : a.aa() as efk;
        if (k == null || k.Gear == null) return "none";
        var parts = new List<string>();
        var cur = bpo.GetService<bcm>() == null ? null : bpo.GetService<bcm>().aau(); var md = Hud();
        foreach (var f in new[] { GearEquipped, GearUnequipped })
        {
            var d = f.GetValue(k.Gear) as Delegate;
            if (d == null) continue;
            foreach (var x in d.GetInvocationList())
            {
                var names = typeof(dds).GetField("a", BindingFlags.Static | BindingFlags.Public).GetValue(null) as ei2;
                if (names != null && names.av6(x.Method) != null) continue;
                var ctl = x.Target as euz; euz root = ctl; while (root != null && root.Parent != null) root = root.Parent;
                parts.Add(f.Name + ":" + (x.Target == null ? "static" : x.Target.GetType().Name + "#" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(x.Target) % 10000) + (ctl == null ? "" : " active " + ctl.Activated + " root " + (root == null ? "?" : root.GetType().Name + "#" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(root) % 10000) + (root == cur ? " current" : "") + (root == md ? " hud" : "")));
            }
        }
        return parts.Count == 0 ? "clean (hud " + (md == null ? "none" : "#" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(md) % 10000) + ")" : string.Join("; ", parts.ToArray()) + " (hud " + (md == null ? "none" : "#" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(md) % 10000) + ", current " + (cur == null ? "none" : cur.GetType().Name) + ")";
    }

    // (tests) A character's melee hit chance on a target, as the game's builders make it (awq.b: the attack's parameters;
    // euf.a: the chance): the weapon, the parameters' f (the target's defence left out: a sneak attack, set when the
    // target's AI doesn't know the attacker, bm6.b) and j, and the chance's parts (g skill against defence, e, d, k, a).
    internal static string MeleeText(Character attacker, Character target)
    {
        var e = attacker == null ? null : attacker.GameObject as c5x; var t = target == null ? null : target.GameObject as c5x;
        var me = e == null ? null : e.GetAspect<amc>(); var them = t == null ? null : t.GetAspect<amc>();
        if (me == null || them == null) return "none";
        var w = me.aa().Offense.u();
        var p = awq.b(me, them, null);
        var r = euf.a(me.aa(), them.aa(), p, 1.0, (cd1)null);
        var mind = t.GetAspect<bm6>();
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        return (w == null ? "no weapon" : w.Definition.a5()) + ": unaware " + p.f + " (knows " + (mind == null ? "no mind" : mind.b(me, false).ToString()) + "), j " + p.j.ToString("0.##", ci)
            + ", g " + r.g.ToString("0.##", ci) + ", chance " + (r.a * 100).ToString("0.0", ci) + "%";
    }

    // --- Who has noticed a joined character (#13) --------------------------------------------------------------------
    // An attack on someone whose AI hasn't noticed the attacker is a sneak attack (awq.a: cmn.f), which ignores the
    // target's defence: a melee hit chance of 95% whatever the target's skill. On a joiner's copy no AI runs, so nobody
    // ever notices anyone there: their own screen showed 95% for every melee attack, while the host (who rolls it) had
    // the target's real defence (measured: host 10%, copy 95%, same attacker and target). The host sends who has noticed
    // each joined character (AWARE, Mirror.cs); the copy's attack terms use it for its own character's attacks.
    internal static string AwareOf(Character c)
    {
        var e = c == null ? null : c.GameObject as c5x; var me = e == null ? null : e.GetAspect<amc>();
        if (me == null) return null;
        var ids = new List<string>();
        foreach (var o in World.Characters)
        {
            var oe = o.GameObject as c5x; if (oe == null || oe == e) continue;
            var mind = oe.GetAspect<bm6>();
            if (mind != null && mind.b(me, false)) ids.Add(oe.qe().ToString());
        }
        ids.Sort(StringComparer.Ordinal);
        return string.Join(",", ids.ToArray());
    }
    static string awareFor; static HashSet<string> awareOfMe;
    // Joiner: the host's list for our own character (its entity id).
    internal static void SetAware(string characterId, string ids)
    {
        awareFor = characterId;
        awareOfMe = new HashSet<string>(string.IsNullOrEmpty(ids) || ids == "-" ? new string[0] : ids.Split(','));
    }
    internal static void ForgetAware() { awareFor = null; awareOfMe = null; }
    static void AttackTerms(amc __0, amc __1, cmn __result)
    {
        try
        {
            if (__result == null || awareOfMe == null || !Simulation.IsMirror || __0 == null || __1 == null) return;
            var a = __0.a8(); var t = __1.a8();
            if (a == null || t == null || a.qe().ToString() != awareFor || t.GetAspect<bm6>() == null) return;
            __result.f = !awareOfMe.Contains(t.qe().ToString());
        }
        catch (Exception ex) { Log.Warn("game: attack terms: " + ex.Message); }
    }

    // (tests) What a character's AI keeps of the characters it has seen (bzv: cn8's tracking): each one's awareness
    // level (cem: a unaware ... d detected) and value, whether it is in sight now, and the attitude; with its place,
    // sight range and facing.
    internal static string MemoryText(Character npc)
    {
        var e = npc == null ? null : npc.GameObject as c5x; var mind = e == null ? null : e.GetAspect<bm6>(); var a = e == null ? null : e.GetAspect<amc>();
        if (mind == null || a == null) return "no mind";
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var parts = new List<string>();
        foreach (var kv in new bzv(mind.y6()).a())
        {
            var who = kv.Value.e(); var name = who == null || who.a8() == null ? kv.Key.ToString().Substring(0, 8) : who.a8().y8();
            parts.Add(name + " " + kv.Value.a().f() + " " + kv.Value.a().c().ToString("0.##", ci) + (kv.Value.b() ? " insight" : " unseen") + " " + kv.Value.f());
        }
        return "at " + npc.Position.X.ToString("0.#", ci) + "," + npc.Position.Y.ToString("0.#", ci) + " sight " + a.aa().SightRange + " facing " + npc.Facing + ": " + (parts.Count == 0 ? "nobody" : string.Join("; ", parts.ToArray()));
    }

    // A character's cooldowns (the game's c40 on its sheet: an ability's code, the time left in ms, then its flags),
    // as one line ("" for none), sorted.
    static readonly FieldInfo CooldownLeft = typeof(ip).GetField("a", BindingFlags.Instance | BindingFlags.Public);     // (a method too)
    internal static string CooldownsText(Character c)
    {
        var e = c == null ? null : c.GameObject as c5x; var a = e == null ? null : e.GetAspect<amc>(); var k = a == null ? null : a.aa();
        if (k == null || k.Cooldowns == null) return "";
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        return string.Join(";", k.Cooldowns.b().OrderBy(kv => kv.Key).Select(kv => kv.Key + "=" + Math.Round((double)CooldownLeft.GetValue(kv.Value)).ToString(ci) + "/" + Math.Round(kv.Value.b).ToString(ci) + "/" + (kv.Value.c ? 1 : 0) + (kv.Value.d ? 1 : 0)).ToArray());
    }

    // Sets a character's cooldowns to what CooldownsText gave (another game's copy of it). False: not a character, or
    // not such a text.
    internal static bool SetCooldowns(Character c, string text)
    {
        var e = c == null ? null : c.GameObject as c5x; var a = e == null ? null : e.GetAspect<amc>(); var k = a == null ? null : a.aa();
        if (k == null || k.Cooldowns == null || text == null) return false;
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var want = new Dictionary<string, ip>();
        foreach (var part in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.LastIndexOf('='); var v = eq < 0 ? null : part.Substring(eq + 1).Split('/');
            double left, total;
            if (v == null || v.Length != 3 || v[2].Length != 2 || !double.TryParse(v[0], System.Globalization.NumberStyles.Float, ci, out left) || !double.TryParse(v[1], System.Globalization.NumberStyles.Float, ci, out total)) return false;
            var cd = new ip(total, v[2][0] == '1', v[2][1] == '1');
            CooldownLeft.SetValue(cd, left);
            want[part.Substring(0, eq)] = cd;
        }
        var have = k.Cooldowns.b();
        have.Clear();
        foreach (var kv in want) have[kv.Key] = kv.Value;
        return true;
    }

    // --- A container closed by a joined character (#25) -----------------------------------------------------------------
    // b0e.af5(closer): what the game does when the player's loot window on a container closes (the open-container action's
    // end, c7j): the container's closing sound and its map actions for "closed" (b0e's f), e.g. a bag of dropped items'
    // d3y, which takes the bag's container away and fades the bag out once it is empty. A joined character's opening is
    // cancelled on the host (its player's own screen shows the window, CoopLoot.cs), so this runs when they close it.
    static readonly MethodInfo CloseContainer = typeof(b0e).GetMethod("af5", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(c5x) }, null);
    internal static bool ContainerClosed(Character who, string containerId)
    {
        var box = EntityById(containerId); var c = who == null ? null : who.GameObject as c5x;
        var container = box == null ? null : box.GetAspect<bim>() as b0e;
        if (container == null || c == null || CloseContainer == null) return false;
        bool ok = false;
        Party.As(who, () => { CloseContainer.Invoke(container, new object[] { c }); ok = true; });
        return ok;
    }

    // --- Speech over a character's head (#22) ---------------------------------------------------------------------------
    // c0s.a(text, interrupt, colour, colour) queues a line a character says over its head: the game's barks, and a
    // conversation of one line without answers (a guard's "If you see any Lurkers, run.": zq.n1 says it there instead
    // of opening its window). Its update (c0s.r7) shows the queued line, puts it in the chat log when the player sees
    // the speaker and takes it away after its time; a copy of another game runs no entity's update (Simulation.Frozen),
    // and starts no conversation and runs no AI of its own, so it says nothing. The host passes each line on (Said),
    // and a joiner's copy says it (SayHere) and runs those speakers' speech updates itself (TickSpeech).
    internal static Action<Character, string, bool> Said;
    static bool sayingHere;
    static void Speaking(c0s __instance, string __0, bool __1)
    {
        try
        {
            var said = Said; var e = __instance.a8();
            if (said == null || sayingHere || e == null || string.IsNullOrEmpty(__0)) return;
            var c = World.ByEntityId(e.qe().ToString());
            if (c != null) said(c, __0, __1);
        }
        catch (Exception ex) { Log.Warn("game: speech: " + ex.Message); }
    }
    static readonly List<c0s> speaking = new List<c0s>();
    internal static bool SayHere(Character c, string text, bool interrupt)
    {
        var e = c == null ? null : c.GameObject as c5x; var speech = e == null ? null : e.GetAspect<c0s>();
        if (speech == null) return false;
        sayingHere = true;
        try { speech.a(text, interrupt, null, null); }
        finally { sayingHere = false; }
        if (!speaking.Contains(speech)) speaking.Add(speech);
        return true;
    }
    static TimeSpan speechClock;
    internal static void TickSpeech(double seconds)
    {
        if (speaking.Count == 0) return;
        if (!Simulation.Frozen) { speaking.Clear(); return; }     // the world's own update runs them
        var dt = TimeSpan.FromSeconds(seconds); speechClock += dt;
        var args = new eds(speechClock, dt);
        foreach (var s in speaking.ToList())
        {
            try { if (s.a8() == null || s.a8().Area == null) { speaking.Remove(s); continue; } s.r7(args); if (!s.h()) speaking.Remove(s); }
            catch (Exception ex) { speaking.Remove(s); Log.Warn("game: speech update: " + ex.Message); }
        }
    }

    // A game is loading or starting: the speakers belong to the game state being replaced.
    internal static void ForgetSpeech() { speaking.Clear(); }

    // (tests) A conversation started as the game starts its barks (a guard's lines as the player walks by): dka.amu
    // with bark mode on, which says a first line without answers over the speaker's head instead of opening the window.
    internal static bool Bark(Character npc, string dialog)
    {
        var player = World.Player; var screen = bpo.GetService<ps>() as dka;
        if (player == null || npc == null || screen == null) return false;
        var actors = new List<ble>();
        foreach (var e in new[] { player.GameObject as c5x, npc.GameObject as c5x }) { var t = e == null ? null : e.GetAspect<j7>(); if (t != null) actors.Add(t); }
        return screen.amu(dialog, player.GameObject as b0b, npc.GameObject as b0b, actors, false, true, true, null, false, false);
    }
}
