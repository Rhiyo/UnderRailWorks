// UnderRailWorks: status effects defined by mods (tModLoader's ModBuff). The game's side (measured from its code;
// research notes, not in the repo: music-console-feats-ai.md section 5): a status effect is a saved object of a stock
// class; the food buff (c9i) is the one whose name, icon and description are plain data. A mod status is such an
// effect with the code "mod:<mod id>:<id>" (the mod id lower-cased: ModIds.StatusCode), shown in the status bar like any other; its behaviour is the mod's (ModStatus.Ticked,
// or Works' events and combat hooks checking Has).
// Saves: mod statuses never reach a save file. Works takes them out of every character's effects right before the game
// writes global data or stores a zone and puts them back after; their owner, time left and stacks go into the save's
// UnderRailWorks.json and are re-applied when it loads (the player's, and characters on the loaded map by their game id, else template id or name).
// Caveat: eating food removes every food effect in the game, mod statuses included (re-apply in Items.Used
// if that matters).
//   var bleeding = StatusEffects.Add(this, "bleeding", "Bleeding", "Losing 5 health every turn.", "Status.Poison");
//   bleeding.Ticked.Add(this, t => t.Character.Health -= 5 * t.Stacks);
//   bleeding.Apply(target, turns: 3);
// ModStatus.Apply is the intent-level way (one at a time: it replaces the one on). StatusEffects.Apply takes a
// ModStatus's code too, with the game's stacking rules (stacks add up to MaxStacks); StatusEffects.Ticked sees its
// ticks as it sees the stock effects', and ModStatus.Ticked runs from Works' own handler there.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // A status effect a mod added with StatusEffects.Add: its code, name, icon and bonuses.
    public sealed class ModStatus
    { internal ModStatus() { }
        internal WorksMod Owner;
        // The id of the mod that added it.
        public string Mod { get; internal set; }
        // The id the mod gave it in StatusEffects.Add (Code is the game's name for it).
        public string Id { get; internal set; }
        // Its shown name, as given to StatusEffects.Add.
        public string Name { get; internal set; }
        // Its description, as given to StatusEffects.Add.
        public string Description { get; internal set; }
        // The icon name given to StatusEffects.Add ("Status.Poison", or one from Icons.Add).
        public string Icon { get; internal set; }
        // The stat bonuses it gives while on (empty when none were given); taken when it is applied.
        public StatBonus[] Bonuses { get; internal set; }
        // The code the game sees (StatusChange.Code, Character.HasStatusEffect, StatusEffects.Apply): "mod:<mod id>:<id>",
        // the mod id lower-cased.
        public string Code { get { return ModIds.StatusCode(Mod, Id); } }
        // The most stacks it can have on one character (default 1: no stacking). Read when it is applied: the game
        // caps an application's stacks at it, and re-applying it with StatusEffects.Apply adds the stacks up to it.
        public int MaxStacks { get { return maxStacks; } set { maxStacks = Math.Max(1, value); } }
        int maxStacks = 1;
        // Each tick of this status on a character (as StatusEffects.Ticked has them: each owner's turn in combat, every
        // 5 s outside), with StatusTick: the character, its stacks and turns left, and the effect to change or remove.
        // Raised by Works' handler on StatusEffects.Ticked (which runs first there, so mods' StatusEffects.Ticked
        // handlers see what these did). Handlers run in load order, each as its mod; errors follow the hooks' rule
        // (reported as its mod's, removed after 10). The hook belongs to the status's mod: it goes, with every
        // handler, when that mod is reloaded or switched off.
        public Hook<Action<StatusTick>> Ticked { get { return ticked ?? (ticked = new Hook<Action<StatusTick>>(Owner, "ModStatus.Ticked (" + Id + ")")); } }
        Hook<Action<StatusTick>> ticked;
        internal void Tick(StatusTick t) { var h = ticked; if (h != null && h.Any) h.Run(x => x(t)); }

        // Puts it on a character for turns (5 s each outside combat; 0: no duration, Permanent) with 1 stack; applying
        // again replaces the one on (one at a time). NotACharacter for a non-character; StatusEffects.Applying can
        // refuse it (Refused; a refused re-apply leaves the one on as it was).
        public ApplyResult Apply(Character who, int turns) { return Apply(who, turns, 1); }
        // The same with stacks (capped at MaxStacks: AppliedAtMaxStacks). Built on StatusEffects.Apply. When it is on
        // already, StatusEffects.Applying is asked first (once: its answer is used for the application): refused, the
        // one on stays; otherwise the one on is taken off (StatusEffects.Removed runs), then this one applied with
        // refresh.
        public ApplyResult Apply(Character who, int turns, int stacks)
        {
            if (who == null || !who.HasStats) return ApplyResult.NotACharacter;
            stacks = Math.Max(1, stacks);
            if (Has(who))
            {
                var asked = ProgressHooks.Ask(who, Code, Name, Math.Max(0, turns), stacks);
                if (asked != null && asked.Cancelled) return ApplyResult.Refused;
                Remove(who);     // one at a time: replaced, not stacked
                ProgressHooks.Decided(asked);
            }
            try { return StatusEffects.Apply(who, Code, turns, stacks, true); }
            finally { ProgressHooks.Decided(null); }
        }
        // who has it on now.
        public bool Has(Character who) { return who != null && who.HasStatusEffect(Code); }
        // Takes it off who (nothing if it isn't on). Called while the game ticks who's effects (ModStatus.Ticked,
        // StatusEffects.Ticked), it comes off right after that round of ticks (StatusEffect.Remove).
        public void Remove(Character who) { ModStatusStore.Remove(this, who); }
    }

}

namespace UnderRailWorks.Internal
{
    static class ModStatusStore
    {
        internal static readonly Dictionary<string, ModStatus> Types = new Dictionary<string, ModStatus>(StringComparer.Ordinal);
        static readonly FieldInfo CodeField = typeof(els).GetField("m_c", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(els).GetField("c", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo OwnerField = typeof(br5).GetField("m_a", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(br5).GetField("a", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo ListField = typeof(br5).GetField("m_c", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(br5).GetField("c", BindingFlags.Instance | BindingFlags.NonPublic);

        static br5 Effects(Character who) { var c = who == null ? null : who.Entity as c5x; var a = c == null ? null : c.GetAspect<amc>(); return a == null || a.aa() == null ? null : a.aa().StatusEffects; }

        static readonly PropertyInfo MaxStacksProperty = typeof(els).GetProperty("MaxStacks");

        // A carrier for the status (a food effect, c9i: by code, refreshable) applied through the game's br5.a, so
        // its stacking rules apply. ms: duration (0: permanent). Null: not a character.
        internal static ea4? Apply(ModStatus s, Character who, double ms, int stacks, bool refresh)
        {
            var fx = Effects(who);
            if (fx == null) return null;
            var carrier = new c9i("works", s.Name, s.Icon, s.Bonuses.Select(b => b.Make()).ToArray(), null, s.Description);
            CodeField.SetValue(carrier, s.Code);
            carrier.Duration = (int)Math.Min(int.MaxValue, ms);
            carrier.TimeLeft = ms;
            var setMax = MaxStacksProperty.GetSetMethod(true);
            if (setMax != null) setMax.Invoke(carrier, new object[] { s.MaxStacks });
            carrier.Stacks = Math.Max(1, stacks);
            return fx.a(carrier, refresh, false, false);
        }

        internal static void Remove(ModStatus s, Character who)
        {
            var fx = Effects(who);
            if (fx == null) return;
            foreach (var e in fx.d().Where(e => e.Code == s.Code).ToList()) StatusEdit.Remove(e, fx);     // (after the round of ticks while one runs)
        }

        // Every mod status on the player and the characters of the loaded map, with its owner's effects. Found by code:
        // the game applies a copy of the effect it is given, so the carrier object itself isn't what it keeps.
        static IEnumerable<KeyValuePair<els, br5>> Live()
        {
            var seen = new HashSet<br5>();
            var people = new List<Character>();
            if (World.Player != null && World.Player.HasStats) people.Add(World.Player);
            try { people.AddRange(World.Characters); } catch { }
            foreach (var c in people)
            {
                var fx = Effects(c);
                if (fx == null || !seen.Add(fx)) continue;
                foreach (var e in ((List<els>)ListField.GetValue(fx)).ToList())
                    if (e != null && e.Code != null && e.Code.StartsWith("mod:", StringComparison.Ordinal)) yield return new KeyValuePair<els, br5>(e, fx);
            }
        }

        // --- Out of save files and back --------------------------------------------------------------------------
        [ThreadStatic] static List<KeyValuePair<els, br5>> stripped;
        internal static void Strip()
        {
            stripped = Live().ToList();
            foreach (var kv in stripped) ((List<els>)ListField.GetValue(kv.Value)).Remove(kv.Key);     // no events, no stat changes (carriers hold no stat effects)
        }
        internal static void PutBack()
        {
            var s = stripped; stripped = null;
            if (s == null) return;
            foreach (var kv in s) { var list = (List<els>)ListField.GetValue(kv.Value); if (!list.Contains(kv.Key)) list.Add(kv.Key); }
        }

        // Into the save's UnderRailWorks.json (before the files are written), and back after a load.
        internal static void Record()
        {
            var list = new List<object>();
            // Statuses of mods that aren't installed stay as they were (Restore skips them).
            object old;
            if (SaveFiles.Current.TryGetValue("UnderRailWorks.status", out old) && old is Dictionary<string, object> && ((Dictionary<string, object>)old).ContainsKey("list"))
                foreach (var e in (((Dictionary<string, object>)old)["list"] as List<object>) ?? new List<object>())
                {
                    var d = e as Dictionary<string, object>; object code;
                    if (d != null && d.TryGetValue("code", out code) && code is string && !Types.ContainsKey((string)code)) list.Add(d);
                }
            foreach (var kv in Live())
            {
                var who = Combat.OfData(OwnerField.GetValue(kv.Value) as efk);
                if (who == null) continue;
                // The owner by the game's unique id (names repeat: several "Lunatic"), its key as a fallback.
                var entry = new Dictionary<string, object> { { "code", kv.Key.Code }, { "owner", who.IsPlayer ? "player" : who.LegacyKey }, { "ms", kv.Key.TimeLeft }, { "stacks", (double)kv.Key.Stacks } };
                if (!who.IsPlayer && who.GameData != null) entry["uid"] = who.GameData.Uid.ToString();
                list.Add(entry);
            }
            if (list.Count > 0) SaveFiles.Current["UnderRailWorks.status"] = new Dictionary<string, object> { { "list", list } };
            else SaveFiles.Current.Remove("UnderRailWorks.status");
        }

        internal static void Restore()
        {
            object o;
            if (!SaveFiles.Current.TryGetValue("UnderRailWorks.status", out o) || !(o is Dictionary<string, object>)) return;
            var list = ((Dictionary<string, object>)o)["list"] as List<object>;
            if (list == null) return;
            foreach (var item in list)
            {
                var e = item as Dictionary<string, object>;
                if (e == null || !(e.ContainsKey("code") && e["code"] is string) || !(e.ContainsKey("owner") && e["owner"] is string)) continue;
                ModStatus s;
                if (!Types.TryGetValue((string)e["code"], out s)) continue;     // its mod isn't installed: the entry stays in the file (Record)
                var owner = (string)e["owner"];
                object uid; e.TryGetValue("uid", out uid);
                var who = owner == "player" ? World.Player
                    : (uid is string ? World.Characters.FirstOrDefault(c => c.GameData != null && c.GameData.Uid.ToString() == (string)uid) : null)
                      ?? World.Characters.FirstOrDefault(c => c.LegacyKey == owner);
                if (who != null) { Remove(s, who); Apply(s, who, Convert.ToDouble(e["ms"]), Convert.ToInt32(e["stacks"]), true); }
            }
        }

        // --- Ticks: Works' handler on StatusEffects.Ticked (ProgressHooks raises it) ----------------------------
        static void Ticked(StatusTick t)
        {
            ModStatus s;
            if (t.Character == null || t.Code == null || !t.Code.StartsWith("mod:", StringComparison.Ordinal) || !Types.TryGetValue(t.Code, out s)) return;
            s.Tick(t);     // (each handler runs as its own mod)
        }

        // Works' own handler, first, so mods' Ticked handlers see what ModStatus.Ticked did. Added with the first
        // ModStatus (Use), not at install: with no mod status, StatusEffects.Ticked has no handler and the tick patches
        // return at once (tools/smoketest/passthrough.sh).
        static bool handling;
        internal static void Use() { if (handling) return; handling = true; StatusEffects.Ticked.Add("UnderRailWorks", Ticked, HookOrder.First); }
        internal static void Install(HarmonyLib.Harmony harmony) { }
    }
}
