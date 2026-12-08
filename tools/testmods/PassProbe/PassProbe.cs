// PassProbe: the probe of tools/smoketest/passthrough.sh (test only, not shipped). It drives one scripted session by
// itself and writes what the game computed to Mods/PassProbe/dump.txt, so a run with Works' patches and one without
// (UNDERRAILWORKS_TEST_NOPATCHES=1) can be compared line by line.
// It must not depend on the patches it checks: a plain Harmony mod (OnLoad(Harmony, log), no WorksMod class), driven by
// its own postfix on the game's Update (GameCode "T08069" = tb, not Works' GameEvents.Update), registering no Works
// hook, command or content; it only reads through Works' API, and acts through members that call the game directly
// (World.Spawn, Character.MakeMerchant, StatusEffects.Apply, Crafting.CraftAs, SaveGames.Load). Status effects are
// ticked by calling the game's own tick loops (br5.a(ms, false) and br5.b(), found by signature) so every run ticks
// the same amounts.
// Randomness: before each step every static System.Random of the game (cuo.a, zp.a and ~20 more, found by type) gets
// the state of a new Random(seed), so the step's rolls are the same in every run (loot: ery's seed from cuo.a, then
// zp.a; stores: dvp's from cuo.a, then zp.a).
// Settings (written by passthrough.sh): save.txt in this folder, the save to load.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnderRailWorks;

public static class PassProbe
{
    static Action<string> log;
    static string folder, save;
    static readonly Stopwatch clock = Stopwatch.StartNew();
    static readonly StringBuilder dump = new StringBuilder();
    static int state, step;
    static double next = 20;     // the main menu is up after ~15-25 s
    static Character lootGuy, trader;

    public static void OnLoad(Harmony harmony, Action<string> logger)
    {
        log = logger;
        folder = Path.GetDirectoryName(typeof(PassProbe).Assembly.Location);
        try { save = File.ReadAllText(Path.Combine(folder, "save.txt")).Trim(); } catch { save = null; }
        var update = GameCode.Method("T08069", "Update");
        if (update == null) { log("probe: no game Update (T08069) in the name map: not running"); return; }
        harmony.Patch(update, postfix: new HarmonyMethod(typeof(PassProbe).GetMethod("Tick", BindingFlags.Static | BindingFlags.NonPublic)));
        log("probe: ready, save " + (save ?? "(none)"));
    }

    static void Tick()
    {
        double now = clock.Elapsed.TotalSeconds;
        if (now < next || state < 0) return;
        try
        {
            switch (state)
            {
                case 0:     // the main menu: load the save (retried until the game takes it)
                    if (save == null) { state = -1; return; }
                    if (SaveGames.Load(save)) { log("probe: loading " + save); state = 1; }
                    next = now + 5;
                    return;
                case 1:     // the zone: wait for the player, then a few seconds more
                    if (World.Player != null) { state = 2; next = now + 6; } else next = now + 1;
                    return;
                case 2:
                    Step(step++);
                    next = now + 1.5;
                    return;
            }
        }
        catch (Exception ex) { Line("error in state " + state + " step " + step + ": " + ex); log("probe: " + ex); }
    }

    static void Step(int i)
    {
        switch (i)
        {
            case 0: Seed(101); Section("characters"); foreach (var c in Party.Members) DumpCharacter(c, true); foreach (var c in World.Characters.Where(c => !Party.Members.Contains(c)).OrderBy(c => string.IsNullOrEmpty(c.Id) ? c.Name : c.Id).ThenBy(c => c.Name)) DumpCharacter(c, false); return;
            case 1: Seed(102); Section("xp per level"); for (int l = 1; l <= Math.Max(30, Progression.MaxLevel); l++) Line("level " + l + ": " + Progression.XpFor(l)); Line("max level " + Progression.MaxLevel + ", system " + Session.ExperienceSystemName); return;
            case 2:
                Seed(103); Section("items");
                foreach (var path in Items.All().OrderBy(p => p, StringComparer.Ordinal).Where((p, n) => n % 25 == 0).Take(60))
                {
                    var it = Items.Create(path, 1);
                    Line(path + ": " + (it == null ? "-" : ItemLine(it)));
                }
                return;
            case 3: Seed(104); Section("dialogs"); foreach (var d in new[] { "interfacing\\sgs_medicalcomputer", "characters\\cc_jyles" }) Line(Dialogs.Describe(d) ?? ("no dialog " + d)); return;
            case 4:
                Seed(105); Section("loot");
                lootGuy = SpawnNear("creatures\\generichumans\\foundryworker", 5, "ProbeLoot");
                return;
            case 5:
                Seed(106);
                if (lootGuy == null) { Line("no loot character"); return; }
                foreach (EquipSlot s in Enum.GetValues(typeof(EquipSlot))) { var it = lootGuy.Equipment[s]; Line("gear " + s + ": " + (it == null ? "-" : ItemLine(it))); }
                foreach (var it in Sorted(lootGuy.Inventory.Items)) Line("bag: " + ItemLine(it));
                return;
            case 6:
                Seed(107); Section("store");
                trader = SpawnNear("creatures\\generichumans\\foundryworker", 3, "ProbeTrader");
                if (trader == null) { Line("no trader"); return; }
                var shop = trader.MakeMerchant("bigbret");
                Line("merchant: " + (shop != null) + ", markup " + (shop == null ? 1f : shop.Markup).ToString("R"));
                if (shop != null) foreach (var it in Sorted(shop.Stock)) Line("stock: " + ItemLine(it) + ", price " + (it.Value * shop.Markup).ToString("R"));
                return;
            case 7: Seed(108); Section("status effects"); Effects(lootGuy); return;
            case 8: Seed(109); Section("crafting"); Craft(); return;
            case 9:
                Section("patches at the end");
                foreach (var l in Patches()) Line(l);
                File.WriteAllText(Path.Combine(folder, "dump.txt"), dump.ToString());
                log("probe: done, " + dump.ToString().Split('\n').Length + " lines in dump.txt");
                state = -1;
                return;
        }
    }

    static Character SpawnNear(string blueprint, int skip, string name)
    {
        var at = World.Player.Position;
        var t = World.FreeTilesNear((int)at.X, (int)at.Y, 4).Skip(skip).FirstOrDefault();
        var c = World.Spawn(blueprint, t.X, t.Y, Side.Neutral);
        if (c != null) c.Name = name;
        Line("spawned " + name + ": " + (c != null));
        return c;
    }

    static void DumpCharacter(Character c, bool party)
    {
        var sb = new StringBuilder();
        sb.Append(party ? "party " : "npc ").Append(c.Name).Append(" [").Append(string.IsNullOrEmpty(c.Id) ? c.Name : c.Id).Append("] level ").Append(c.Level).Append(" xp ").Append(c.Xp)
          .Append(" hp ").Append(c.Health.ToString("R")).Append('/').Append(c.MaxHealth.ToString("R"))
          .Append(" init ").Append(c.Initiative).Append(" detection ").Append(c.Detection).Append(" sight ").Append(c.SightRange.ToString("R"));
        sb.Append("; abilities"); foreach (var a in c.AbilityNames) sb.Append(' ').Append(a).Append('=').Append(c.BaseAbility(a)).Append('/').Append(c.Ability(a));
        sb.Append("; skills"); foreach (var s in c.SkillNames) sb.Append(' ').Append(s).Append('=').Append(c.BaseSkill(s)).Append('/').Append(c.Skill(s));
        sb.Append("; feats ").Append(string.Join(",", c.Feats.OrderBy(f => f, StringComparer.Ordinal).ToArray()));
        sb.Append("; resist"); foreach (var r in c.Resistances.OrderBy(k => k.Key, StringComparer.Ordinal)) sb.Append(' ').Append(r.Key).Append('=').Append(r.Value);
        if (party) sb.Append("; points ").Append(c.AbilityPoints).Append('/').Append(c.SkillPoints).Append('/').Append(c.FeatPoints);
        if (party) { sb.Append("; gear"); foreach (EquipSlot s in Enum.GetValues(typeof(EquipSlot))) { var it = c.Equipment[s]; sb.Append(' ').Append(s).Append('=').Append(it == null ? "-" : it.Code); } }
        if (party) { sb.Append("; bag"); foreach (var it in Sorted(c.Inventory.Items)) sb.Append(' ').Append(it.Code).Append('x').Append(it.Stacks).Append('@').Append(it.Value); }
        Line(sb.ToString());
    }

    static IEnumerable<Item> Sorted(IEnumerable<Item> items) { return items.OrderBy(i => i.Code, StringComparer.Ordinal).ThenBy(i => i.Stacks).ThenBy(i => i.Value); }
    static string ItemLine(Item it) { return it.Code + " \"" + it.Name + "\" x" + it.Stacks + " value " + it.Value + " stack " + it.StackValue + " tier " + it.Tier + " condition " + it.Condition.ToString("0.####") + " weight " + it.Weight.ToString("R") + " kind " + it.Kind; }

    // Stock effects on the loot character, ticked by the game's own loops: 3 combat turns, then 8 x 5 s of real time.
    static void Effects(Character c)
    {
        if (c == null) { Line("no character"); return; }
        var effects = typeof(Character).GetProperty("Effects", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(c, null);
        var realTime = effects.GetType().GetMethod("a", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(double), typeof(bool) }, null);
        var turn = effects.GetType().GetMethod("b", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
        foreach (var code in new[] { "bleedingWound", "poison", "burning", "crippled", "herculeanWithdrawal", "stunned" })
            Line("apply " + code + ": " + StatusEffects.Apply(c, code, 8, 2));
        Status(c, "applied");
        for (int k = 1; k <= 3; k++) { Seed(300 + k); turn.Invoke(effects, null); Status(c, "after turn " + k); }
        for (int k = 1; k <= 8; k++) { Seed(200 + k); realTime.Invoke(effects, new object[] { 5000.0, false }); Status(c, "after " + (k * 5) + " s"); }
    }
    static void Status(Character c, string when)
    {
        Line(when + ": hp " + c.Health.ToString("R") + "/" + c.MaxHealth.ToString("R") + "; " + string.Join(", ", c.AbilityNames.Select(a => a + "=" + c.Ability(a)).ToArray())
            + "; effects " + string.Join(", ", c.StatusEffects.OrderBy(e => e.Code, StringComparer.Ordinal).Select(e => e.Code + " x" + e.Stacks + " left " + e.TurnsLeft.ToString("R")).ToArray()));
    }

    // A stock recipe crafted by the player: caltrops from a steel plate (as Co-op's test crafts it).
    static void Craft()
    {
        var p = World.Player;
        var before = new HashSet<string>(p.Inventory.Items.Select(i => i.Id));
        Line("given: " + p.Inventory.Add("components\\metalplates\\steel", 1, false));
        var steel = p.Inventory.Items.FirstOrDefault(i => !before.Contains(i.Id) && i.Code == "steel") ?? p.Inventory.Items.FirstOrDefault(i => i.Code == "steel");
        Line("steel: " + (steel == null ? "-" : ItemLine(steel)));
        if (steel == null) return;
        var why = Crafting.CraftAs(p, "caltrops", new Dictionary<string, string> { { "metal", ItemMoves.KeyOf(steel) } });
        Line("craft caltrops: " + (why ?? "crafted"));
        foreach (var it in Sorted(p.Inventory.Items.Where(i => !before.Contains(i.Id)))) Line("made: " + ItemLine(it));
    }

    // Every static System.Random field of the game's types gets a fresh state from new Random(seed + its index).
    static List<FieldInfo> randoms;
    static readonly FieldInfo Impl = typeof(Random).GetField("_impl", BindingFlags.Instance | BindingFlags.NonPublic);
    static void Seed(int seed)
    {
        if (randoms == null)
        {
            var game = AccessTools.TypeByName("tb").Assembly;
            randoms = new List<FieldInfo>();
            foreach (var t in game.GetTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                if (t.ContainsGenericParameters) continue;
                foreach (var f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).OrderBy(f => f.Name, StringComparer.Ordinal))
                    if (f.FieldType == typeof(Random)) randoms.Add(f);
            }
            log("probe: " + randoms.Count + " static Random fields: " + string.Join(", ", randoms.Select(f => f.DeclaringType.Name + "." + f.Name).ToArray()) + (Impl == null ? "; no Random._impl: can't seed" : ""));
        }
        for (int n = 0; n < randoms.Count; n++)
        {
            var f = randoms[n];
            try
            {
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(f.DeclaringType.TypeHandle);
                var r = f.GetValue(null) as Random;
                if (r == null) { if (!f.IsInitOnly) f.SetValue(null, new Random(seed * 1000 + n)); continue; }
                Impl.SetValue(r, Impl.GetValue(new Random(seed * 1000 + n)));
            }
            catch (Exception ex) { log("probe: seeding " + f.DeclaringType.Name + "." + f.Name + ": " + ex.Message); }
        }
    }

    // Works' patches on the game now (as Works lists them at the main menu: PatchInventory.Lines).
    static List<string> Patches()
    {
        var lines = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var m in Harmony.GetAllPatchedMethods().ToList())
        {
            var info = Harmony.GetPatchInfo(m);
            if (info == null) continue;
            Action<string, IEnumerable<Patch>> add = (kind, ps) => { foreach (var p in ps) if (p.PatchMethod != null && p.PatchMethod.DeclaringType != null && p.PatchMethod.DeclaringType.Assembly.GetName().Name == "UnderRailWorks") lines.Add("patch: " + kind + " " + Name(m) + " <- " + p.PatchMethod.DeclaringType.Name + "." + p.PatchMethod.Name); };
            add("prefix", info.Prefixes); add("postfix", info.Postfixes); add("transpiler", info.Transpilers); add("finalizer", info.Finalizers);
        }
        return lines.ToList();
    }
    static string Name(MethodBase m) { return (m.DeclaringType == null ? "?" : m.DeclaringType.FullName.Replace('+', '/')) + "." + m.Name + "(" + string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType)).ToArray()) + ")"; }
    static string TypeName(Type t)
    {
        if (t.IsByRef) return TypeName(t.GetElementType()) + "&";
        if (t.IsArray) return TypeName(t.GetElementType()) + "[]";
        if (t.IsGenericType) return t.Name.Split('`')[0] + "<" + string.Join(",", t.GetGenericArguments().Select(TypeName).ToArray()) + ">";
        return t.Name;
    }

    static void Section(string name) { Line("== " + name); }
    static void Line(string s) { dump.Append(s).Append('\n'); }
}
