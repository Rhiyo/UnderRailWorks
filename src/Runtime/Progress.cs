// UnderRailWorks: status effect events (with a veto), the level-up event, per-save mod data, and a dump of the game's
// content ids. What the game does, measured from its code:
// - A character's status effects are its br5 (owner: its character data, field a); br5.a(effect, ...) applies one
//   (the game's stacking rules), br5.d(effect) removes one; removal, expiry and replacement all go through br5.c(effect).
// - Levelling up: the character screen iw in level-up mode (a9m.b) closes through amm.a(cku) (its base): cku.a is Accept (the
//   level stands), cku.b Cancel.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// Arguments of StatusEffects.Applying (Cancel: not applied): the effect about to be applied, its stacks and turns
// (both settable for this application).
public sealed class StatusApply : Cancellable
{ internal StatusApply() { }
    // The character it is on (null if the effects' owner isn't a character in the world).
    public Character Character { get; internal set; }
    // The effect's code (as StatusEffects.Apply and Character.HasStatusEffect take it).
    public string Code { get; internal set; }
    // The effect's shown name (translated if the game has a translation).
    public string Name { get; internal set; }
    // Its duration in turns (5 s each outside combat; 0: permanent). In StatusEffects.Applying: set it to change how
    // long this application lasts (a longer one already on the character still wins, as in the game).
    public double Turns { get { return turns; } set { turns = Math.Max(0, value); } }
    // Its stacks. In StatusEffects.Applying: the stacks this application adds (the game caps the total at the effect's
    // maximum).
    public int Stacks { get { return stacks; } set { stacks = Math.Max(1, value); } }
    internal double turns; internal int stacks;
}

// Arguments of StatusEffects.Applied and StatusEffects.Removed: the effect that was applied or taken off, with its
// stacks and turns at that moment.
public sealed class StatusChange
{ internal StatusChange() { }
    // The character it is on, or was on (null if the effects' owner isn't a character in the world).
    public Character Character { get; internal set; }
    // The effect's code (as StatusEffects.Apply and Character.HasStatusEffect take it).
    public string Code { get; internal set; }
    // The effect's shown name (translated if the game has a translation).
    public string Name { get; internal set; }
    // Its duration in turns (5 s each outside combat; 0: permanent), as it was applied (not the turns left).
    public double Turns { get; internal set; }
    // Its stacks.
    public int Stacks { get; internal set; }
}

// Arguments of StatusEffects.Ticked: the effect that ticked, on whom, with its stacks and turns left after the tick.
public sealed class StatusTick
{ internal StatusTick() { }
    // The character it is on (null if the effects' owner isn't a character in the world).
    public Character Character { get; internal set; }
    // The effect's code (as StatusEffects.Apply and Character.HasStatusEffect take it; "mod:<mod id>:<id>", the mod id lower-cased, for a ModStatus).
    public string Code { get; internal set; }
    // Its stacks at this tick.
    public int Stacks { get; internal set; }
    // Its turns left after this tick (a turn is 5 s outside combat; 0 or less: it ends now; 0 for permanent effects).
    public double TurnsLeft { get; internal set; }
    // The effect itself: set StatusEffect.Stacks or StatusEffect.TurnsLeft to change it, StatusEffect.Remove to end it
    // (it comes off once the game has ticked every effect, so the others still tick; one that expires on this tick
    // comes off once, as the game takes it off).
    public StatusEffect Effect { get; internal set; }
}

// Changing an effect that is on a character in place (StatusEffect.Stacks's setter), and taking one off.
static class StatusEdit
{
    // Inside the game's tick loops (ProgressHooks.LoopStart/LoopEnd), which go over the effect list by index: a
    // removal there would skip the next effect's tick, and an effect that expires on that tick would come off twice
    // (StatusEffects.Removed twice). Removals wait in Deferred until the outermost loop is done.
    internal static int Looping;
    static readonly List<KeyValuePair<els, br5>> Deferred = new List<KeyValuePair<els, br5>>();
    internal static void Remove(els e, br5 owner)
    {
        if (e == null || owner == null) return;
        if (Looping > 0) { if (!Deferred.Any(kv => kv.Key == e)) Deferred.Add(new KeyValuePair<els, br5>(e, owner)); return; }
        owner.d(e);     // (br5.d: only if it's still on)
    }
    internal static void LoopDone()
    {
        if (--Looping > 0) return;
        if (Looping < 0) Looping = 0;
        while (Deferred.Count > 0)
        {
            var list = Deferred.ToList(); Deferred.Clear();
            foreach (var kv in list) kv.Value.d(kv.Key);
        }
    }

    static readonly FieldInfo Owner = typeof(br5).GetField("m_a", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(br5).GetField("a", BindingFlags.Instance | BindingFlags.NonPublic);
    // efk.a(IEnumerable<d3e>) takes static effects off the character's list, efk.a(IEnumerable<d3e>, object, c6m) puts
    // them on (both internal: what br5 does when an effect comes off and goes on).
    static readonly MethodInfo Unregister = typeof(efk).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(IEnumerable<d3e>) }, null);
    static readonly MethodInfo Register = typeof(efk).GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(IEnumerable<d3e>), typeof(object), typeof(c6m) }, null);

    // The game's Stacks setter has the effect recompute its stack-dependent static effects (els.c8: it changes them in
    // place and may add new ones). The character's list holds the old set, so: off, new stacks, on again, rebuild.
    internal static void SetStacks(els e, br5 owner, int stacks)
    {
        int n = Math.Max(1, Math.Min(stacks, Math.Max(1, e.MaxStacks)));
        if (n == e.Stacks || !owner.d().Contains(e)) return;
        var data = Owner.GetValue(owner) as efk;
        if (data == null || Unregister == null || Register == null) { e.Stacks = n; return; }
        Unregister.Invoke(data, new object[] { e.StaticEffects.ToList() });
        e.Stacks = n;
        Register.Invoke(data, new object[] { e.StaticEffects, null, null });
        data.bl();
    }
}

static class ProgressHooks
{
    static readonly FieldInfo Owner = typeof(br5).GetField("m_a", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(br5).GetField("a", BindingFlags.Instance | BindingFlags.NonPublic);

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(ProgressHooks).GetMethod(n, any));
        harmony.Patch(typeof(br5).GetMethods(any).First(x => x.Name == "a" && x.ReturnType == typeof(ea4) && x.GetParameters().Length == 4), prefix: m("Applying"), postfix: m("Applied"));
        harmony.Patch(typeof(br5).GetMethod("c", any, null, new[] { typeof(els) }, null), postfix: m("Removed"));     // every removal: removed, expired, replaced
        // Ticks: els.o() (its owner's combat turn, every effect) and els.e(ms) (real time; true when its tick period passed).
        harmony.Patch(typeof(els).GetMethod("o", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null), postfix: m("TurnTick"));
        harmony.Patch(typeof(els).GetMethod("e", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(double) }, null), postfix: m("TimeTick"));
        // The loops that tick them (br5.b() each combat turn, br5.a(ms, bool) in real time) go by index over the
        // character's effects: Works' removals asked for meanwhile wait until the loop is done (StatusEdit.Remove).
        harmony.Patch(typeof(br5).GetMethod("b", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null), prefix: m("LoopStart"), finalizer: m("LoopEnd"));
        harmony.Patch(typeof(br5).GetMethod("a", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(double), typeof(bool) }, null), prefix: m("LoopStart"), finalizer: m("LoopEnd"));
        harmony.Patch(typeof(amm).GetMethods(any).First(x => x.Name == "a" && x.DeclaringType == typeof(amm) && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType == typeof(cku)), postfix: m("ScreenClosed"));     // amm: every window's close-with-result
    }

    static StatusApply Change(br5 effects, els e)
    {
        return new StatusApply { Character = Combat.OfData(Owner.GetValue(effects) as efk), Code = e.Code, Name = e.LocalizedName ?? e.Name, turns = e.Duration / 5000.0, stacks = e.Stacks };
    }
    static StatusChange Changed(br5 effects, els e)
    {
        return new StatusChange { Character = Combat.OfData(Owner.GetValue(effects) as efk), Code = e.Code, Name = e.LocalizedName ?? e.Name, Turns = e.Duration / 5000.0, Stacks = e.Stacks };
    }

    // ModStatus.Apply's answer from StatusEffects.Applying, asked before it took the one on off (Ask): used for its
    // own application instead of running the handlers a second time.
    [ThreadStatic] static StatusApply decided;

    // StatusEffects.Applying's answer for an application not made yet (ModStatus.Apply, before it takes the one on
    // off, so a refusal leaves that on): null when no handler is there. A change not refused is used by the
    // application that follows (Decided).
    internal static StatusApply Ask(Character who, string code, string name, double turns, int stacks)
    {
        if (!StatusEffects.Applying.Any) return null;
        var c = new StatusApply { Character = who, Code = code, Name = name, turns = Math.Max(0, turns), stacks = Math.Max(1, stacks) };
        try { StatusEffects.Applying.Run(h => h(c)); } catch (Exception ex) { Log.Warn("effects: " + ex.Message); }
        return c;
    }
    internal static void Decided(StatusApply c) { decided = c; }

    static bool Applying(br5 __instance, els __0, ref ea4 __result)
    {
        var known = decided; decided = null;
        if (known != null && __0 != null && known.Code == __0.Code && !known.Cancelled)
        {
            int kms = (int)Math.Round(known.turns * 5000);
            if (kms != __0.Duration) __0.Duration = kms;
            if (known.stacks != __0.Stacks) __0.Stacks = known.stacks;
            return true;
        }
        if (!StatusEffects.Applying.Any || __0 == null) return true;
        try
        {
            var c = Change(__instance, __0);
            StatusEffects.Applying.Run(h => h(c));
            if (c.Cancelled) { __result = ea4.d; return false; }     // refused, as the game reports one it won't take
            // A handler's duration and stacks for this application (els.Duration in ms, as its TimeLeft starts from it).
            int ms = (int)Math.Round(c.turns * 5000);
            if (ms != __0.Duration) __0.Duration = ms;
            if (c.stacks != __0.Stacks) __0.Stacks = c.stacks;
        }
        catch (Exception ex) { Log.Warn("effects: " + ex.Message); }
        return true;
    }

    static void Applied(br5 __instance, els __0, ea4 __result)
    {
        // Only when it was applied (ea4.a applied, ea4.c applied with its stacks capped at the maximum): not refused (d), nor kept out by a stronger one already
        // on (b).
        if (!StatusEffects.Applied.Any || __0 == null || (__result != ea4.a && __result != ea4.c)) return;
        try { var c = Changed(__instance, __0); StatusEffects.Applied.Run(h => h(c)); } catch (Exception ex) { Log.Warn("effects: " + ex.Message); }
    }

    static void Removed(br5 __instance, els __0)
    {
        if (!StatusEffects.Removed.Any || __0 == null) return;
        try { var c = Changed(__instance, __0); StatusEffects.Removed.Run(h => h(c)); } catch (Exception ex) { Log.Warn("effects: " + ex.Message); }
    }

    static void LoopStart() { StatusEdit.Looping++; }
    static Exception LoopEnd(Exception __exception)
    {
        try { StatusEdit.LoopDone(); } catch (Exception ex) { Log.Warn("effects: " + ex.Message); }
        return __exception;
    }

    static readonly PropertyInfo Context = typeof(els).GetProperty("Context", BindingFlags.Instance | BindingFlags.NonPublic);
    static void TurnTick(els __instance) { try { Tick(__instance); } catch (Exception ex_) { PatchGuard.Failed("StatusEffects.TurnTick", ex_); } }
    static void TimeTick(els __instance, bool __result) { try { if (__result) Tick(__instance); } catch (Exception ex_) { PatchGuard.Failed("StatusEffects.TimeTick", ex_); } }
    // The owner from the effect's context (ll, set when it was applied: its character data).
    static void Tick(els e)
    {
        if (!StatusEffects.Ticked.Any || e.Code == null) return;
        var ctx = Context == null ? null : Context.GetValue(e) as ll;
        var data = ctx == null ? null : ctx.a();
        if (data == null) return;
        var t = new StatusTick { Character = Combat.OfData(data), Code = e.Code, Stacks = e.Stacks, TurnsLeft = e.Duration == 0 ? 0 : e.TimeLeft / 5000.0, Effect = new StatusEffect(e, data.StatusEffects) };
        StatusEffects.Ticked.Run(h => h(t));
    }

    // iw.a(result): the character screen closes with cku.a (Accept) or cku.b (Cancel/Close). Accept on the level-up
    // screen (iw.h() == a9m.b) is a level-up.
    static int lastLevel;
    static void ScreenClosed(amm __instance, cku __0)
    {
        try
        {
            var screen = __instance as iw;
            var p = World.Player;
            if (screen == null || p == null || !p.HasStats || __0 != cku.a || screen.h() != a9m.b) return;
            int level = p.Level;
            if (level != lastLevel && Progression.LeveledUp.Any) { var e = new LevelUp { Character = p, Level = level }; Progression.LeveledUp.Run(h => h(e)); }
            lastLevel = level;
        }
        catch (Exception ex) { Log.Warn("levels: " + ex.Message); }
    }
    internal static void Known(int level) { lastLevel = level; }
    // c's level just rose by one of Works' own calls (Character.GainLevel, ReplaceSheet): Progression.LeveledUp for
    // it, a party member as World.Player meanwhile (as Progression.XpGained). The player's is noted, so the level-up
    // screen's Accept doesn't tell of the same level again.
    internal static void LevelRose(Character c)
    {
        if (c == null) return;
        int level = c.Level;
        if (c.IsPlayer) lastLevel = level;
        if (!Progression.LeveledUp.Any) return;
        var e = new LevelUp { Character = c, Level = level };
        Party.As(c, () => Progression.LeveledUp.Run(h => h(e)));
    }
}

// The game's content, listed for modders: item paths with their codes and names, entity blueprints, character
// templates, stores, dialogs with their lines' node names, zones and status effect codes. Written to UnderRailWorks-content.txt in Works' folder by ContentIndex.Write (the console
// command works.content calls it; WorksTest has a key).
public static class ContentIndex
{
    // Writes UnderRailWorks-content.txt into Works' folder (replacing it) and returns its full path. Reads the
    // game's data folder; a write error is thrown.
    public static string Write()
    {
        var data = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
        var sb = new StringBuilder();
        sb.Append("UnderRail content ids, written by UnderRailWorks ").Append(FixVersion.Value).Append('\n');
        Func<string, string, IEnumerable<string>> files = (dir, ext) => Directory.Exists(Path.Combine(data, dir))
            ? Directory.GetFiles(Path.Combine(data, dir), "*" + ext, SearchOption.AllDirectories).Select(f => f.Substring(Path.Combine(data, dir).Length + 1, f.Length - Path.Combine(data, dir).Length - 1 - ext.Length).Replace('/', '\\')).OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            : Enumerable.Empty<string>();
        sb.Append("\n[items] path = code (name): Inventory.Add takes the path, Has/Take the code\n");
        foreach (var path in files("rules/items", ".item")) sb.Append(path).Append(" = ").Append(Items.Code(path) ?? "?").Append(" (").Append(Items.Name(path) ?? "?").Append(")\n");
        sb.Append("\n[blueprints] for placements (creatures, objects...)\n");
        foreach (var path in files("meta/playfield/blueprints/locale", ".upeb")) sb.Append(path).Append('\n');
        sb.Append("\n[stores] for Placement.Store / MakeMerchant\n");
        foreach (var path in files("rules/stores", ".store")) sb.Append(path).Append('\n');
        sb.Append("\n[characters] the game's character templates (data/rules/characters; some characters carry theirs as Character.Id, the player \"player\"; many placed NPCs carry none). Content packs' \"character\" picks by a blueprint path above first\n");
        foreach (var path in files("rules/characters", ".char")) sb.Append(path).Append('\n');
        sb.Append("\n[dialogs] the game's conversations (Dialogs.Override can point a character at one)\n");
        var dialogs = files("dialogs", ".udlg").ToList();
        foreach (var path in dialogs) sb.Append(path).Append('\n');
        // Each dialog's named lines and options: dialog patches pick lines by these node names first ("at", "option",
        // Dialogs.Patch's AddOption), and by text only as a fallback (docs/ContentPacks.md, "Picking lines and characters").
        sb.Append("\n[dialog lines] node names of each dialog's NPC lines and player options (\"<start of the text> (<GUID>)\"): what dialog patches' \"at\" and \"option\" pick first, by the whole name or the GUID\n");
        foreach (var path in dialogs)
        {
            List<string> names;
            try { names = Dialogs.NodeNames(path); }
            catch (Exception ex) { sb.Append(path).Append(": couldn't read (").Append(ex.Message).Append(")\n"); continue; }
            if (names.Count == 0) continue;
            sb.Append(path).Append('\n');
            foreach (var n in names) sb.Append("  ").Append(n).Append('\n');
        }
        // Zones: the map files' names, in lower case as the files are; the game's own ids have capitals
        // (LU-SouthGateStation-N, read from the file). Their entry points aren't listed.
        sb.Append("\n[zones] zone ids by their map files (lower case; World.ZoneId gives the game's spelling, e.g. LU-SouthGateStation-N)\n");
        foreach (var kind in new[] { "locale", "events", "transports" })
            foreach (var zone in files("maps/" + kind + "/static", ".uz")) sb.Append(zone).Append(kind == "locale" ? "" : "   (" + kind + ")").Append('\n');
        sb.Append("\n[status effects] codes for StatusEffects.Apply\n");
        foreach (var code in StatusEffects.Codes) sb.Append(code).Append('\n');
        var file = WorksHome.File("UnderRailWorks-content.txt");
        File.WriteAllText(file, sb.ToString());
        Log.Write("content index: " + file);
        return file;
    }
}
}
