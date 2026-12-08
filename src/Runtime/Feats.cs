// UnderRailWorks: feats defined by mods (tModLoader's ModPlayer perks, RimWorld's traits). The game's side (measured
// from its code; research notes, not in the repo: music-console-feats-ai.md section 3):
// - A feat is a class deriving from ai8, found by the registry ck (a dictionary key -> instance, built from the game's
//   own classes). The level-up screen lists the registry; taking a feat stores its type in the character's feats.
// - A save keeps a feat as its registry key (a string). An unknown key is skipped by the game, so a save with a mod
//   feat loads in the stock game (the feat is just absent) and keeps the key; with the mod back, the feat is back.
// Works defines one class WorksFeat : ai8 (its overrides read the mod's definition) and, per mod feat, emits a tiny
// subclass at startup whose name is the save key ("mod_<mod id>__<id>", lower case, each part escaped so two mods' keys
// never meet: ModIds.FeatKey), registered in ck.
// A mod feat's effects are the mod's: Gained / Lost (no lasting side effects there: they would stay in the save),
// and Works' events and hooks checking Character.HasFeat(feat.Key). Requirements: abilities, skills and a minimum
// level, as the game shows them.
//   var f = Feats.Add(this, "packrat", "Pack Rat", "Carry 50 more weight.", requires: new FeatRequirements { Abilities = { ["Strength"] = 6 } });
//   if (World.Player.HasFeat(f.Key)) ...
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // What a feat needs on the level-up screen: abilities, skills and a level.
    public sealed class FeatRequirements
    {
        // Base abilities it needs: name (Strength, Dexterity...) -> minimum. Names the game doesn't know are left out.
        public Dictionary<string, int> Abilities { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);     // e.g. Strength, Dexterity
        // Skills it needs: name (Guns, Stealth...) -> minimum. Names the game doesn't know are left out.
        public Dictionary<string, int> Skills { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);        // e.g. Guns, Stealth
        // The level it needs (0: none).
        public int Level { get; set; }
    }

    // Arguments of ModFeat.Gained and Lost: the feat, and the character that gained or lost it.
    public sealed class FeatChange
    {
        internal FeatChange() { }
        // The feat.
        public ModFeat Feat { get; internal set; }
        // The character in the world that gained or lost it.
        public Character Character { get; internal set; }
    }

    // A feat a mod added with Feats.Add: its key, name, description, requirements and bonuses.
    public sealed class ModFeat
    { internal ModFeat() { }
        // The id of the mod that added it.
        public string Mod { get; internal set; }
        // The id the mod gave it in Feats.Add (Key is the game's name for it).
        public string Id { get; internal set; }
        // Its shown name (the level-up screen, the character sheet).
        public string Name { get; internal set; }
        // Its description, as given to Feats.Add.
        public string Description { get; internal set; }
        // The key the game (and a save) knows it by, for Character.HasFeat: "mod_<mod id>__<id>", lower case, with every
        // character but a-z and 0-9 in either part written as '_' and its hex code ("pack_rat" -> "pack_5frat"), so no two
        // mods' feats share a key. Letters, digits and '_' only: it is also a type name.
        public string Key { get { return ModIds.FeatKey(Mod, Id); } }
        // What it needs on the level-up screen (empty when none were given). Changes to it apply from then on.
        public FeatRequirements Requires { get; internal set; }
        // The stat bonuses it gives while held (empty when none were given).
        public StatBonus[] Bonuses { get; internal set; }
        // A character in the world gained it (FeatChange.Character). Taken on the creation screen: Gained runs once that
        // character is the player in the new game (unticked there: never). The hook belongs to the feat's mod: it goes,
        // with every handler, when that mod is reloaded or switched off.
        public Hook<Action<FeatChange>> Gained { get { return gained ?? (gained = new Hook<Action<FeatChange>>("ModFeat.Gained (" + Id + ")", Mod, true)); } }
        // A character in the world lost it (FeatChange.Character). The hook belongs to the feat's mod, as Gained.
        public Hook<Action<FeatChange>> Lost { get { return lost ?? (lost = new Hook<Action<FeatChange>>("ModFeat.Lost (" + Id + ")", Mod, true)); } }
        Hook<Action<FeatChange>> gained, lost;
        internal void RaiseGained(Character c) { if (gained != null && gained.Any) { var e = new FeatChange { Feat = this, Character = c }; gained.Run(h => h(e)); } }
        internal void RaiseLost(Character c) { if (lost != null && lost.Any) { var e = new FeatChange { Feat = this, Character = c }; lost.Run(h => h(e)); } }
        internal Type Type;
    }

    // Feats: mods' new feats, bonuses and requirements, and giving a feat to a character.
    public static class Feats
    {
        internal static readonly Dictionary<string, ModFeat> All = new Dictionary<string, ModFeat>(StringComparer.OrdinalIgnoreCase);
        // A new feat on the level-up screen (call in Load). icon: a PNG in the mod's folder (optional), set with
        // Feats.SetIcon (so it throws as that does for a file outside the mod's folder). Its key is ModFeat.Key
        // ("mod_<mod id>__<id>", lower case): feat ids are compared ignoring case, so null when this mod already has
        // the feat under another case of the id ("PackRat" after "packrat"): that feat isn't added, the clash is an
        // error naming both (the log, the mod's card on the Mods screen); the rest of the mod loads. Throws
        // ArgumentException for an id that is empty or has '.', ':', '\', '/' or spaces.
        public static ModFeat Add(WorksMod mod, string id, string name, string description, FeatRequirements requires = null, string icon = null, StatBonus[] bonuses = null)
        {
            ModIds.CheckContentId("feat", id);
            ModScope.Leaves(mod.Id, "feats");
            var f = new ModFeat { Mod = mod.Id, Id = id, Name = name, Description = description, Requires = requires ?? new FeatRequirements(), Bonuses = bonuses ?? new StatBonus[0] };
            ModFeat before;
            if (All.TryGetValue(f.Key, out before) && !(string.Equals(before.Mod, f.Mod, StringComparison.OrdinalIgnoreCase) && string.Equals(before.Id, f.Id, StringComparison.Ordinal)))
            {
                ModProblems.ContentError(mod.Id, "feat " + id + " not added: its key " + f.Key + " is also " + before.Mod + "'s feat " + before.Id + " (feat ids are compared ignoring case: give it another id)");
                return null;
            }
            if (before != null && before.Type != null)
            {
                // Reloaded code: the game already has this feat's type (a type name is made once); the new texts,
                // requirements and bonuses are used from now on.
                f.Type = before.Type; All[f.Key] = f;
                if (icon != null) SetIcon(mod, f.Key, icon);
                return f;
            }
            All[f.Key] = f;
            FeatRegistry.Register(f);
            if (icon != null) SetIcon(mod, f.Key, icon);
            return f;
        }
        // The picture a feat (a mod's or the game's, by key as Character.HasFeat takes it) shows as its icon, wherever
        // the game asks for its icon by name ("Feat.<key>": the level-up screen, the character sheet). file: a picture in
        // the mod's folder, drawn scaled into the icon's square: Icons.Replace of the feat's icon name, found from its key.
        // False: no such feat. Throws ArgumentException for no file or one outside the mod's folder (as Icons.Add); a
        // missing file is logged.
        public static bool SetIcon(WorksMod mod, string key, string file)
        {
            var path = ModFiles.Resolve(mod, file, "feat icon " + key);
            var feat = ck.a(key);
            if (feat == null) { Log.Write("feats: " + mod.Id + ": no feat " + key + " for an icon"); return false; }
            AssetStore.IconAlias(mod.Id, "Feat." + ck.a(feat.GetType()), path);     // as Icons.Replace("Feat.<type key>", file)
            return true;
        }
        // --- The game's own feats (by key, as Character.Feats lists them; mod feats work too) ----------------------
        // Requirements by feat key: each mod's kept, the one later in the load order used (a clash logged), the other's
        // back when that mod goes (OwnedStack). Bonuses: every mod's apply; each mod's go with it.
        internal static readonly OwnedStack<FeatRequirements> Requirements = Stacks.Make<FeatRequirements>("feat requirements");
        internal static readonly Dictionary<string, List<StatBonus>> Bonuses = new Dictionary<string, List<StatBonus>>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, List<KeyValuePair<string, StatBonus>>> bonusesBy = new Dictionary<string, List<KeyValuePair<string, StatBonus>>>(StringComparer.OrdinalIgnoreCase);
        // Replaces a feat's requirements (abilities, skills, level) on the level-up screen; key as Character.HasFeat
        // takes it. Ability and skill names the game doesn't know are left out; an unknown key is only logged. Two mods
        // setting one feat's: the one later in the load order is used (the clash logged). Gone when the mod is reloaded
        // or switched off (another mod's come back).
        public static void SetRequirements(WorksMod mod, string key, FeatRequirements requires) { Requirements.Set(mod.Id, key, requires ?? new FeatRequirements()); FeatRegistry.Ensure(key, true); }
        // Adds stat bonuses to what a feat (by key) gives while held; an unknown key is only logged. Every mod's add up;
        // a mod's go when it is reloaded or switched off.
        public static void AddBonuses(WorksMod mod, string key, params StatBonus[] bonuses)
        {
            List<StatBonus> l; if (!Bonuses.TryGetValue(key, out l)) Bonuses[key] = l = new List<StatBonus>();
            List<KeyValuePair<string, StatBonus>> mine; if (!bonusesBy.TryGetValue(mod.Id, out mine)) bonusesBy[mod.Id] = mine = new List<KeyValuePair<string, StatBonus>>();
            foreach (var b in bonuses ?? new StatBonus[0]) { l.Add(b); mine.Add(new KeyValuePair<string, StatBonus>(key, b)); }
            FeatRegistry.Ensure(key, false);
        }
        // Replaces a feat's description (by key; the level-up screen and the character sheet). False: no such feat. Two
        // mods setting one: the one later in the load order is used (Text.Set's rule; the clash logged). Gone when the
        // mod is reloaded or switched off.
        public static bool SetDescription(WorksMod mod, string key, string text)
        {
            var feat = ck.a(key);
            if (feat == null) return false;
            Text.Set(mod.Id, "Feats", feat.wn(), text);
            return true;
        }
        // A mod switched off or reloaded: its edits to feats (requirements, bonuses) go; its texts go with Text.Forget.
        internal static void Forget(string mod)
        {
            Requirements.Forget(mod);
            List<KeyValuePair<string, StatBonus>> mine;
            if (!bonusesBy.TryGetValue(mod, out mine)) return;
            bonusesBy.Remove(mod);
            foreach (var kv in mine) { List<StatBonus> l; if (Bonuses.TryGetValue(kv.Key, out l)) { l.Remove(kv.Value); if (l.Count == 0) Bonuses.Remove(kv.Key); } }
        }

        // A feat's shown name (translated if the game has a translation), by key (any case); null: no such feat.
        public static string NameOf(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            try { var f = ck.a(key); return f == null ? null : f.Name; } catch (Exception) { return null; }
        }

        // Gives a feat (a mod's or the game's, by key) to a character, as the game does (no feat point is spent, no
        // requirement checked: Feats.CanTake), and rebuilds its stats; a ModFeat's Gained runs. The low-level way;
        // Character.TakeFeat is the level-up screen's (a point, the requirements) built on it. False: no such feat, or
        // not a character (true when it had the feat already: nothing changes).
        public static bool Give(Character who, string key)
        {
            var feat = ck.a(key);
            var data = DataOf(who);
            if (feat == null || data == null) return false;
            GiveTo(data, feat);
            return true;
        }

        // Takes a feat (a mod's or the game's, by key) away from a character, as the game's own removal does (the
        // feat's own "lost" step, so a ModFeat's Lost runs), and rebuilds its stats (the feat's bonuses go). No
        // feat point is given back. False: no such feat, not a character, or it doesn't have the feat.
        public static bool Remove(Character who, string key)
        {
            var feat = ck.a(key);
            var data = DataOf(who);
            if (feat == null || data == null || !data.Feats.b(feat.GetType())) return false;
            data.bl();
            return true;
        }

        // Whether the level-up screen would offer a feat (by key) to a character: as the screen's list, it isn't held
        // yet, the game shows and sells it, a veteran feat only past the level the game sets, its expansion is
        // on, mutants only if the feat allows them, and each requirement (abilities, skills, level; Feats.SetRequirements
        // included) is met. Feat points aren't counted (Character.FeatPoints). Any character, not only the player.
        // False also for no such feat or not a character.
        public static bool CanTake(Character who, string key) { string why; return CanTake(who, key, out why); }
        // The same, with why not (e.g. "needs Strength 6", the game's own name for the requirement; null when it can).
        public static bool CanTake(Character who, string key, out string why)
        {
            var feat = ck.a(key);
            var data = DataOf(who);
            why = data == null ? "not a character" : feat == null ? "no feat " + key : WhyNot(data, feat);
            return why == null;
        }

        static efk DataOf(Character who) { return who == null ? null : (who.Entity as c5x)?.GetAspect<amc>()?.aa(); }

        // The level-up list's rules for one feat (PointRules.Takeable lists the feats this passes). Null: offered.
        internal static string WhyNot(efk c, ai8 f)
        {
            if (c.Feats.a(f)) return "has it already";
            if (!f.Enabled || !f.Visible || !f.Purchasable) return "not offered on the level-up screen";
            if (f.Veteran && c.Level <= aiy.bk) return "a veteran feat (after level " + aiy.bk + ")";
            if (f.DLC != null && !dk2.b(f.DLC)) return "needs the expansion " + f.DLC;
            if (!f.IsAvailableToMutant && c.b(d8o.t)) return "not for mutants";
            brl unmet;
            if (!f.a(c, out unmet)) return unmet == null ? "a requirement isn't met" : "needs " + unmet;
            return null;
        }
        // Adds the feat as the game does (an2.d: its "gained" step) and rebuilds the stats.
        internal static void GiveTo(efk data, ai8 feat) { data.Feats.d(feat.GetType()); data.bl(); }
    }
}

namespace UnderRailWorks.Internal
{
    // The game's feat with its behaviour taken from a ModFeat (the emitted subclass only names it).
    public abstract class WorksFeat : ai8
    {
        protected WorksFeat(string name) : base(name) { }
        ModFeat Def { get { ModFeat f; return Feats.All.TryGetValue(ck.a(GetType()), out f) ? f : null; } }
        public override List<brl> j0()
        {
            var d = Def;
            return d == null ? new List<brl>() : FeatRegistry.Build(d.Requires);
        }
        // While held: the bonuses, as the game's own modifiers (efk.bl() collects them from every feat).
        public override List<d3e> cy(efk A_0)
        {
            var list = new List<d3e>();
            var d = Def;
            if (d != null) foreach (var b in d.Bonuses) { try { list.Add(b.Make()); } catch (Exception ex) { Log.Warn("feats: " + d.Key + ": " + ex.Message); } }
            return list;
        }
        // Gained / lost by a character in the world: Gained / Lost now. On the creation screen (a character not in any
        // world yet): Gained waits until it is (the new game's player), and unticking it there drops it.
        public override void ar(efk A_0) { var d = Def; if (d == null) return; var c = Combat.OfData(A_0); if (c != null) d.RaiseGained(c); else FeatsWaiting.Add(d, A_0); }
        public override void @as(efk A_0) { var d = Def; if (d == null) return; var c = Combat.OfData(A_0); if (c != null) d.RaiseLost(c); else FeatsWaiting.Remove(d, A_0); }
    }

    // Mod feats taken on the creation screen: their Gained once that character is the player in a world.
    static class FeatsWaiting
    {
        static readonly List<KeyValuePair<ModFeat, efk>> waiting = new List<KeyValuePair<ModFeat, efk>>();
        internal static void Add(ModFeat f, efk who) { lock (waiting) waiting.Add(new KeyValuePair<ModFeat, efk>(f, who)); }
        internal static void Remove(ModFeat f, efk who) { lock (waiting) waiting.RemoveAll(kv => kv.Key == f && ReferenceEquals(kv.Value, who)); }
        internal static void Tick()
        {
            if (waiting.Count == 0) return;
            var p = World.Player;
            if (p == null) return;
            var data = p.GameData;
            List<ModFeat> now;
            lock (waiting) { now = waiting.Where(kv => ReferenceEquals(kv.Value, data)).Select(kv => kv.Key).ToList(); waiting.Clear(); }     // others: a creation that never became this game's player
            foreach (var f in now) f.RaiseGained(p);
        }
    }

    static class FeatRegistry
    {
        static ModuleBuilder module;
        static readonly FieldInfo Registry = typeof(ck).GetField("m_a", BindingFlags.Static | BindingFlags.NonPublic) ?? typeof(ck).GetField("a", BindingFlags.Static | BindingFlags.NonPublic);

        internal static void Register(ModFeat f)
        {
            if (module == null) module = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("UnderRailWorks.Feats"), AssemblyBuilderAccess.Run).DefineDynamicModule("UnderRailWorks.Feats");
            // The type's name is the registry key (ck.a(Type): no d29 attribute -> the type name, lower case).
            var tb = module.DefineType(f.Key, TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class, typeof(WorksFeat));
            var ctor = tb.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, Type.EmptyTypes);
            var il = ctor.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldstr, f.Name);
            il.Emit(OpCodes.Call, typeof(WorksFeat).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(string) }, null));
            il.Emit(OpCodes.Ret);
            f.Type = tb.CreateType();
            var feat = (ai8)Activator.CreateInstance(f.Type);
            var dict = (Dictionary<string, ai8>)Registry.GetValue(null);
            dict[ck.a(f.Type)] = feat;
            // Its texts: the screen asks qv.b("FeatNames/" + Name) and qv.a("Feats/" + wn(), args).
            Text.Set("FeatNames", f.Name, f.Name);
            Text.Set("Feats", feat.wn(), f.Description);
            Log.Write("feats: " + f.Mod + " adds " + f.Name + " (" + ck.a(f.Type) + ")");
        }

        // The game's requirement objects for a FeatRequirements (unknown ability and skill names left out).
        internal static List<brl> Build(FeatRequirements r)
        {
            var list = new List<brl>();
            foreach (var kv in r.Abilities) { var t = StatType(kv.Key, true); if (t != null) list.Add(new awr(t, kv.Value)); }
            foreach (var kv in r.Skills) { var t = StatType(kv.Key, false); if (t != null) list.Add(new bap(kv.Value, t)); }
            if (r.Level > 0) list.Add(new c6x(r.Level));     // the game's level requirement
            return list;
        }

        // The game's stat type for an ability or skill name (for requirements).
        // From fixed tables, not the player's data (there is no player on the creation screen, where feats are picked).
        internal static Type StatType(string name, bool ability)
        {
            Type t;
            return (ability ? StatHooks.AbilityTypes : StatHooks.SkillTypes).TryGetValue(name ?? "", out t) ? t : null;
        }

        // Only for the feat's own nearest j0 / cy: one that calls its base's (also patched) would get it twice.
        static readonly Dictionary<KeyValuePair<Type, bool>, Type> nearest = new Dictionary<KeyValuePair<Type, bool>, Type>();
        static bool Nearest(ai8 feat, MethodBase method, bool requirements)
        {
            Type found;
            var key = new KeyValuePair<Type, bool>(feat.GetType(), requirements);
            if (!nearest.TryGetValue(key, out found)) nearest[key] = found = Declaring(feat.GetType(), requirements);
            return found == method.DeclaringType;
        }
        static Type Declaring(Type type, bool requirements)
        {
            const BindingFlags inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (var t = type; t != null; t = t.BaseType)
            {
                var m = requirements ? t.GetMethod("j0", inst, null, Type.EmptyTypes, null) : t.GetMethod("cy", inst, null, new[] { typeof(efk) }, null);
                if (m != null && !m.IsAbstract) return t;
            }
            return null;
        }

        static void RequirementsOf(ai8 __instance, ref List<brl> __result, MethodBase __originalMethod)
        {
            if (Feats.Requirements.Count == 0 || !Nearest(__instance, __originalMethod, true)) return;
            FeatRequirements r;
            if (!Feats.Requirements.TryGet(ck.a(__instance.GetType()), out r)) return;
            __result = Build(r);
        }

        static void BonusesOf(ai8 __instance, ref List<d3e> __result, MethodBase __originalMethod)
        {
            if (Feats.Bonuses.Count == 0 || !Nearest(__instance, __originalMethod, false)) return;
            List<StatBonus> extra;
            if (!Feats.Bonuses.TryGetValue(ck.a(__instance.GetType()), out extra) || extra.Count == 0) return;
            var list = __result == null ? new List<d3e>() : new List<d3e>(__result);
            foreach (var b in extra) list.Add(b.Make());
            __result = list;
        }

        // j0 (requirements) and cy (static effects) are virtual: patched where a changed feat's class (or the nearest base
        // class) declares them, when a mod changes that feat (hundreds of feat classes: never all at startup).
        static HarmonyLib.Harmony harmony;
        static readonly HashSet<MethodBase> patched = new HashSet<MethodBase>();
        static readonly List<KeyValuePair<string, bool>> queued = new List<KeyValuePair<string, bool>>();
        internal static void Install(HarmonyLib.Harmony h) { harmony = h; foreach (var q in queued) Ensure(q.Key, q.Value); queued.Clear(); }
        internal static bool Ensure(string key, bool requirements)
        {
            if (harmony == null) { queued.Add(new KeyValuePair<string, bool>(key, requirements)); return true; }     // before Works' hooks: done at install
            var feat = ck.a(key);
            if (feat == null) { Log.Write("feats: no feat " + key); return false; }
            const BindingFlags inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (var t = feat.GetType(); t != null && typeof(ai8).IsAssignableFrom(t); t = t.BaseType)
            {
                var method = requirements ? t.GetMethod("j0", inst, null, Type.EmptyTypes, null) : t.GetMethod("cy", inst, null, new[] { typeof(efk) }, null);
                if (method == null || method.IsAbstract) continue;
                if (patched.Add(method))
                    harmony.Patch(method, postfix: new HarmonyLib.HarmonyMethod(typeof(FeatRegistry).GetMethod(requirements ? "RequirementsOf" : "BonusesOf", BindingFlags.Static | BindingFlags.NonPublic)));
                return true;
            }
            return false;
        }
    }
}
