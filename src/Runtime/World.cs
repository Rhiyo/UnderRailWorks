// UnderRailWorks: the game world for mods, in Works' own types. Mods never hold the game's scrambled classes: those
// change between game versions and need the game exe to compile against. What the game's data means (which objects are
// walls, what the shroud hides, which exits are open, who the player can see) is decided here, once, from the game's
// own code, so every mod agrees with the game and with each other.
//   World.Player              the player's character (null on the main menu)
//   World.Visible             the characters the game drew last frame (in sight, not stealthed), not the player
//   World.FogOfWar            the game's fog of war is on (undiscovered parts hidden under the shroud)
//   character.Area            its area: Width, Height, KindAt(x, y), Exits
//   character.Position, Attitude, OutlineColor (its Tab outline colour; SetOutlineColor gives it one), Name, IsPlayer
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// What a tile holds, as a map would show it.
public enum TileKind
{
    Nothing = 0,    // no floor, or not discovered yet while the fog of war is on
    Floor = 1,      // floor or ground with nothing solid on it
    Wall = 2,       // unnamed solid scenery: the rooms' outlines
    Prop = 3,       // named solid objects standing on floor: desks, shelves, barrels, lockers
    Door = 4,       // a door (wins over the wall it stands in)
}

// A resistance to one damage type (a character's or an item's): its threshold and percentage.
public struct Resistance
{
    // The damage threshold: a flat amount (the game's DT).
    public int Threshold { get; set; }
    // The damage resistance, in percent (the game's DR).
    public int Percent { get; set; }
}

// An exit of an area: its tiles, and whether it leads to another zone or another area.
public struct Exit
{
    public Rectangle Tiles { get; set; }      // the transition's tiles (map units)
    public bool ToOtherZone { get; set; }     // to another map (zone), else another area of this one
    // The colour the game draws its tiles in: blue to another area, red to another map.
    public Color GameColor { get { return ToOtherZone ? World.ZoneExitColor : World.AreaExitColor; } }
}

public sealed partial class Character
{
    internal readonly b0b Entity;
    Character(b0b entity) { Entity = entity; }

    static readonly ConditionalWeakTable<b0b, Character> Wrappers = new ConditionalWeakTable<b0b, Character>();
    // One wrapper per game character, so == and dictionaries work across frames.
    internal static Character Of(b0b entity) { return entity == null ? null : Wrappers.GetValue(entity, e => new Character(e)); }
    // Low-level: the game's own object behind this Character (its entity: a character, or an object such as a door),
    // for mods that work below the API by reflection or GameCode (a campaign editor's runtime finds what it needs by
    // its types and members). Its type and members are the game's scrambled ones and change with game updates; prefer
    // the API's members, and Character.EntityId / World.ByEntityId to tell characters apart or find one again. Never
    // null.
    public object GameObject { get { return Entity; } }

    // The character the player controls now (the game's IsPlayer); false for every other character and object.
    public bool IsPlayer { get { return Entities.IsPlayer(Entity); } }
    // How opaque its body is drawn, 0 to 1 (1: normally). The game's scripts hide a character by setting it to 0 (the
    // player in cutscenes, with the "hidePlayer" flag); fades and stealth effects lower it too.
    public float Opacity { get { var e = Entity as c5x; var a = e == null ? null : e.ajl(); return a.HasValue ? a.Value : 1f; } }
    // Hostile or unfriendly to the player, not passive (red and orange outlines).
    public bool IsHostile { get { return Entities.IsHostile(Entity); } }
    // Map position (tiles; fractional while moving).
    public Vector3 Position { get { return Entities.MapPosition(Entity); } }
    // Keeps near leader (within distance tiles, at least 1) out of combat; null stops it. For spawned allies, pets,
    // escorts. Ends by itself when either dies or the follower leaves the world. Never saved.
    public void Follow(Character leader, int distance = 3) { World.SetFollow(this, leader, distance); }
    // travels: a spawned follower of the player comes along to other zones (spawned again next to the player, with its
    // health; Party.FollowerArrived gives the new character). Never saved: a loaded game has none.
    public void Follow(Character leader, int distance, bool travels) { World.SetFollow(this, leader, distance, travels); }
    // Stops a Follow: Works orders it no more walks towards the leader.
    public void StopFollowing() { World.SetFollow(this, null, 0); }
    // It follows someone through Follow (not the game's own companions' following).
    public bool IsFollowing { get { return World.IsFollowing(this); } }
    // The area it is in, or null (not in the world).
    public Area Area { get { return Area.Of(Entities.AreaOf(Entity)); } }
    // Where it was drawn on screen in the last frame (interface units, as Ui positions), or null (not drawn).
    public Rectangle? ScreenBounds { get { return World.ScreenBoundsOf(Entity); } }
    // How it stands towards the player: its own override for the player's faction, else the faction table (as the Tab
    // outline's colour is chosen). None for non-characters, Neutral when no game is loaded.
    public Attitude Attitude { get { return Entities.AttitudeOf(Entity); } }
    // The colour holding Tab outlines it in: one a mod gave it first (SetOutlineColor), else the game's: gold for the
    // player (or any player sheet), sandy brown if passive, else by attitude.
    public Color OutlineColor { get { var p = OwnOutlineColor; return p ?? Entities.OutlineColor(Entity); } }
    // The outline colour a mod gave it with SetOutlineColor, or null: none (OutlineColor is then the game's).
    public Color? OwnOutlineColor
    {
        get
        {
            lock (outlineColors)
            {
                Color k;
                if (outlineColors.TryGetValue(this, out k)) return k;
                return null;
            }
        }
    }
    // Gives it an outline colour of its own, used wherever its colour shows instead of the game's: its Tab outline in
    // the world (white, the game's for a hovered or targeted character, stays) and OutlineColor, which mods read for
    // their own drawing (a minimap's dot, a name). E.g. one colour per companion or per player. null takes it away.
    // Not saved, and gone with the game (a load, the main menu). It belongs to mod: another mod's colour for the same
    // character is replaced (logged), and the colours a mod set go when it is switched off or reloaded. Throws
    // ArgumentNullException without a mod.
    public void SetOutlineColor(WorksMod mod, Color? color)
    {
        if (mod == null) throw new ArgumentNullException("mod");
        lock (outlineColors)
        {
            string had;
            if (color.HasValue && outlineColorBy.TryGetValue(this, out had) && !string.Equals(had, mod.Id, StringComparison.OrdinalIgnoreCase))
                Log.Write("outlines: " + mod.Id + " replaces " + had + "'s colour for " + Name);
            if (color.HasValue) { outlineColors[this] = color.Value; outlineColorBy[this] = mod.Id; } else { outlineColors.Remove(this); outlineColorBy.Remove(this); }
        }
    }
    static readonly Dictionary<Character, Color> outlineColors = PerGame.Track(new Dictionary<Character, Color>(), "outline colours");
    // Who set each colour (SetOutlineColor's mod).
    static readonly Dictionary<Character, string> outlineColorBy = PerGame.Track(new Dictionary<Character, string>(), "outline colours' mods");
    // A mod switched off or reloaded: the colours it set go.
    internal static void ForgetOutlineColors(string mod)
    {
        lock (outlineColors)
        {
            var mine = outlineColorBy.Where(kv => string.Equals(kv.Value, mod, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList();
            foreach (var c in mine) { outlineColors.Remove(c); outlineColorBy.Remove(c); }
            if (mine.Count > 0) Log.Write("outlines: " + mod + " is gone: its " + mine.Count + " outline colour(s) too");
        }
    }
    // --- Character data (efk), as the game's own console commands read and change it ---------------------------
    internal efk GameData { get { return Data; } }
    efk Data { get { var c = Entities.Character(Entity); return c == null ? null : c.GetAspect<amc>().aa(); } }
    efk Need { get { var d = Data; if (d == null) throw new InvalidOperationException("not a character"); return d; } }
    // A read by a name the game doesn't know (Skill("Lockpick")): 0 as before, and one warning per name and kind in the
    // log, so the typo shows.
    static readonly HashSet<string> warnedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static int Unknown(string kind, string name)
    {
        lock (warnedNames) if (!warnedNames.Add(kind + ":" + name)) return 0;
        Log.Warn("Character." + kind + ": the game has no " + kind.ToLowerInvariant() + " \"" + name + "\" (read as 0; names are the game's English ones: SkillNames, AbilityNames)");
        return 0;
    }

    // It has the game's character data (stats, level, health, bag: the player, NPCs, creatures, robots). False: a
    // placed object wrapped as a Character (World.Placed, World.ByEntityId: a turret's base, a prop). On one, members
    // that read character data return neutral values (Level, Health, Skill... 0; IsInCombat, HasFeat... false; Faction
    // null; lists empty) and members that change it (Faction's setter, SetBaseSkill, Kill...) throw
    // InvalidOperationException. HasPlayerSheet: a whole player sheet besides.
    public bool HasStats { get { return Data != null; } }
    // It can be talked to (has the dialog aspect the game's Talk uses).
    public bool CanTalk { get { var c = Entity as c5x; return c != null && c.GetAspect<j7>() != null && HasStats && !IsDead; } }
    // The game's template id (null for a placed object, empty for a character spawned from a blueprint).
    public string Id { get { var d = Data; return d == null ? null : d.Id; } }
    // The blueprint it was made for sure (no guess): Works' placement path, else the one the game recorded (a6p: every
    // creature blueprint has the game keep it), normalized as NormBlueprint; null when neither. Content packs'
    // "character" filters match this (CharacterFilter).
    internal string KnownBlueprint { get { var p = World.PlacementOf(Entity); if (p != null && p.Blueprint != null && (p.Blueprint.Contains("\\") || p.Blueprint.Contains("/"))) return NormBlueprint(p.Blueprint); return BlueprintOf(Entity); } }
    // The game's record of the blueprint an entity was made from (normalized), or null.
    internal static string BlueprintOf(b0b entity)
    {
        var u = entity == null ? null : entity.GetAspect<a6p>();
        var path = u == null ? null : u.b();
        return string.IsNullOrEmpty(path) ? null : NormBlueprint(path);
    }
    // A blueprint path as Character.Blueprint gives it: '/' as '\\', lower case, without a leading "locale\\".
    internal static string NormBlueprint(string path)
    {
        if (path == null) return null;
        var p = path.Replace('/', '\\').Trim('\\').ToLowerInvariant();
        return p.StartsWith("locale\\") ? p.Substring(7) : p;
    }
    // Its template id, or its name when it has none: what mod statuses' save entries from before the per-character id
    // name their owner by (ModStatus.Restore's fallback). Not public: names repeat and are translated; a mod remembers
    // a character by EntityId (this very character, in this save) or Id (its template).
    internal string LegacyKey { get { var d = Data; var id = d == null ? null : d.Id; return string.IsNullOrEmpty(id) ? Name : id; } }
    // Still in the world: false once it was removed, or after a load or a new game (a wrapper held from before points
    // at the old world: look the character up again).
    public bool IsInWorld { get { try { return Area != null; } catch { return false; } } }
    // Its shown name (translated if the game has a translation), or a placed object's internal name. Setting it changes
    // the character data's name and the entity's (the hover label); characters only.
    public string Name { get { var d = Data; return d == null ? Entities.Name(Entity) : d.LocalizedName ?? d.Name; } set { Need.Name = value; ((c5x)Entity).q(value); } }     // the data's name and the entity's (the hover label)
    // Its character level.
    public int Level { get { var d = Data; return d == null ? 0 : d.Level; } }
    // Its faction id, which the faction table's attitudes go by; settable.
    public string Faction { get { var d = Data; return d == null ? null : d.FactionId; } set { Need.FactionId = value; } }
    // The game's passive flag (sandy brown outline, not counted as hostile); settable.
    public bool Passive { get { var d = Data; return d != null && d.Passive; } set { Need.Passive = value; } }
    // Dead (the character data's Dead flag); false for non-characters.
    public bool IsDead { get { var d = Data; return d != null && d.Dead; } }
    // Its own "in combat" flag (a timer set by hostility, running down per turn). Note: in a fight the whole zone
    // is turn-based and every character with an AI is in the turn order (the fight registers each one when it becomes
    // active), flag or not: for "is there a fight" use Combat.InCombat, for "is it in the fight"
    // Combat.IsFighting(c).
    public bool IsInCombat { get { var d = Data; return d != null && d.IsInCombat; } }
    // Kills it now through the game's own death (no attacker). Nothing for one already dead (the game would run
    // its death a second time: loot, scripts, mods' death events).
    public void Kill() { if (!IsDead) Need.a((cwt)null, (cru)null, false); }

    // Its AI can see where other stands now: the game's own field of view (walls and all), as enemies notice the player
    // (the AI's own test for a tile: in a fight the tiles the fight worked out it sees, else its vision's visible
    // points). False for one without an AI, or in another area.
    public bool CanSee(Character other)
    {
        var me = Entity as c5x;
        var ai = me == null ? null : me.GetAspect<bm6>();
        var area = other == null ? null : other.Area;
        if (ai == null || area == null || Area == null || area.Game != Area.Game) return false;
        var at = other.Position;
        var tile = Areas.Tile(area.Game, (int)Math.Round(at.X), (int)Math.Round(at.Y));
        return tile != null && ai.a(tile);
    }

    // How far it sees (tiles): its sheet's SightRange, what its AI's vision uses.
    public float SightRange { get { var d = Data; return d == null ? 0 : d.SightRange; } }
    // Its AI has detected other (the game's own awareness: unaware -> suspicious -> detected). What makes
    // characters join a fight. False for one without an AI.
    public bool HasNoticed(Character other)
    {
        var me = Entity as c5x; var them = other == null ? null : other.Entity as c5x;
        var ai = me == null ? null : me.GetAspect<bm6>();
        var target = them == null ? null : them.GetAspect<amc>();
        return ai != null && target != null && ai.e(target);
    }

    // Its current hit points. Setting it on a dead character does nothing (it would get hit points and stay dead).
    public float Health { get { var d = Data; return d == null ? 0 : d.Defense.q().zo(); } set { if (!IsDead) Need.Defense.q().zp(value); } }
    // Its maximum hit points.
    public float MaxHealth { get { var d = Data; return d == null ? 0 : d.Defense.q().zm(); } }
    // Damage threshold (flat, subtracted first) and resistance (percent) per damage type, as combat uses them (its
    // defense's values per type). Keys: Mechanical, Heat, Cold, Electricity, Acid, Energy, Bio (the names Combat's
    // damage parts use).
    public IDictionary<string, Resistance> Resistances
    {
        get
        {
            var result = new Dictionary<string, Resistance>();
            if (Data == null) return result;
            foreach (var kv in Need.Defense.af()) result[kv.Key.ToString()] = new Resistance { Threshold = kv.Value.a(), Percent = (int)Math.Round(kv.Value.c() * 100) };
            return result;
        }
    }
    // How well it notices sneaking characters (compared with their Stealth).
    public int Detection { get { var d = Data; return d == null ? 0 : d.Detection; } }

    // A base ability by name (Strength, Dexterity, Agility, Constitution, Perception, Will, Intelligence: AbilityNames
    // has them as constants), with bonuses; 0 for an unknown name.
    public int Ability(string name) { var d = Data; if (d == null) return 0; var s = d.BaseAbilities.a(name); return s == null ? Unknown("Ability", name) : s.g(); }
    // A base ability's own value, without bonuses; 0 for an unknown name.
    public int BaseAbility(string name) { var d = Data; if (d == null) return 0; var s = d.BaseAbilities.a(name); return s == null ? Unknown("Ability", name) : s.f(); }
    // Sets a base ability's own value and works its stats out again. ArgumentException for an unknown name.
    public void SetBaseAbility(string name, int value) { var s = Need.BaseAbilities.a(name); if (s == null) throw new ArgumentException("no ability " + name); s.a(value); Need.bl(); }
    // A skill by name (Guns, Persuasion, Mercantile...: SkillNames has them as constants), with bonuses; 0 for an
    // unknown name.
    public int Skill(string name) { var d = Data; if (d == null) return 0; var s = d.Skills.a(name); return s == null ? Unknown("Skill", name) : s.g(); }
    // A skill's base value, without bonuses; 0 for an unknown name.
    public int BaseSkill(string name) { var d = Data; if (d == null) return 0; var s = d.Skills.a(name); return s == null ? Unknown("Skill", name) : s.f(); }
    // Sets a skill's base value and works its stats out again. ArgumentException for an unknown name.
    public void SetBaseSkill(string name, int value) { var s = Need.Skills.a(name); if (s == null) throw new ArgumentException("no skill " + name); ((TimelapseVertigo.Rules.Characters.Stat<int>)s).a(value); Need.bl(); }
    // The names of its skills (as Skill/SetBaseSkill take them).
    public IList<string> SkillNames { get { var d = Data; return d == null ? new List<string>() : d.Skills.Select(k => k.Name).ToList(); } }
    // Unspent skill points (spent on the game's level-up screen). Player sheets only (the player, or a character from
    // SpawnFromCharacterFile): 0 for others, and setting it does nothing there. Set values below 0 count as 0.
    public int SkillPoints { get { var p = Data as e3q; return p == null ? 0 : p.h(); } set { var p = Data as e3q; if (p != null) p.d(Math.Max(0, value)); } }
    // Unspent ability points, as SkillPoints (player sheets only, 0 for others, at least 0).
    public int AbilityPoints { get { var p = Data as e3q; return p == null ? 0 : p.g(); } set { var p = Data as e3q; if (p != null) p.b(Math.Max(0, value)); } }
    // Unspent feat points, as SkillPoints (player sheets only, 0 for others, at least 0).
    public int FeatPoints { get { var p = Data as e3q; return p == null ? 0 : p.j(); } set { var p = Data as e3q; if (p != null) p.f(Math.Max(0, value)); } }
    // The keys of the feats it has (as Feats.Give, HasFeat and TakeFeat take them; a mod's feat: "<mod id>.<id>"). The
    // name a player sees: Feats.NameOf(key).
    public IList<string> Feats { get { var d = Data; return d == null ? new List<string>() : d.Feats.Select(f => ck.a(f.GetType())).ToList(); } }
    // Has the XP for its next level (the game's own check, as the level-up button lights up). Player sheets only.
    public bool CanLevelUp { get { var p = Data as e3q; return p != null && c2h.a(p); } }
    // Takes the next level as the game's level-up screen does when it opens (the level, its ability/skill/feat
    // points, the XP it costs); the points are then spent with RaiseAbility, RaiseSkill, TakeFeat. Progression.LeveledUp
    // runs for it at once (for the player too: the level-up screen's Accept then doesn't tell of that level again).
    // False: not enough XP, not a player sheet, or refused on a mirror (Simulation).
    public bool GainLevel()
    {
        var p = Data as e3q;
        if (p == null || !c2h.a(p) || Simulation.Refuses("GainLevel")) return false;
        p.k();
        ProgressHooks.LevelRose(this);
        return true;
    }
    // Spends one ability point on a base ability, as the character screen's + button would (an ability point left; at
    // most 99, or CharacterRules.AbilityMaxAtCreation at level 1; Intelligence not while the sheet has the game's
    // player-mutant flag). Player sheets only. False: the screen wouldn't allow it, or refused on a mirror (Simulation).
    public bool RaiseAbility(string name) { var p = Data as e3q; return p != null && !Simulation.Refuses("RaiseAbility") && PointRules.RaiseAbility(p, name); }
    // Spends one skill point on a skill (one the skills page shows), up to the skill cap for its level. Player
    // sheets only. False: no point left, at the cap, unknown or hidden skill, or refused on a mirror (Simulation).
    public bool RaiseSkill(string name) { var p = Data as e3q; return p != null && !Simulation.Refuses("RaiseSkill") && PointRules.RaiseSkill(p, name); }
    // Spends one feat point on a feat (display name or key) that the level-up list offers it (Feats.CanTake: its
    // requirements met, not taken yet, its DLC owned), given with Feats.Give. Player sheets only. False: no point left,
    // not offered, or refused on a mirror.
    public bool TakeFeat(string name)
    {
        var p = Data as e3q;
        if (p == null || p.j() <= 0 || Simulation.Refuses("TakeFeat")) return false;
        var feat = PointRules.Find(p, name);
        var key = feat == null ? null : ck.a(feat.GetType());
        if (key == null || !UnderRailWorks.Feats.CanTake(this, key) || !UnderRailWorks.Feats.Give(this, key)) return false;
        p.f(p.j() - 1);
        return true;
    }
    // The names of its base abilities (as Ability/RaiseAbility take them).
    public IList<string> AbilityNames { get { var d = Data; return d == null ? new List<string>() : d.BaseAbilities.Select(a => a.Name).ToList(); } }
    // It has the feat, by display name or key (the game's internal name, or a mod feat's ModFeat.Key); any case.
    public bool HasFeat(string name) { var d = Data; return d != null && d.Feats.Any(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(ck.a(f.GetType()), name, StringComparison.OrdinalIgnoreCase)); }

    // The player's XP (0 for others) and the game's way to award it (Intelligence factor, notice, level-up).
    internal e3q PlayerData { get { return Data as e3q; } }
    // Its XP. Player sheets only (the player, or a character from SpawnFromCharacterFile): 0 for others.
    public int Xp { get { var p = Data as e3q; return p == null ? 0 : p.i(); } }
    // XP as the game gives it (its notice, level-ups): the player, or a character with a player sheet.
    // Does nothing for other characters, or when refused on a mirror (Simulation).
    public void GiveXp(int amount, string reason = null)
    {
        if (Simulation.Refuses("GiveXp")) return;
        if (IsPlayer) { awq.a(amount, reason); return; }
        var a = (Entity as c5x) == null ? null : ((c5x)Entity).GetAspect<amc>();
        if (a != null && a.aa() is e3q) a.a(amount, reason);
    }

    // Its bag: the items it carries (not what it wears; that's Equipment).
    public Inventory Inventory { get { return inventory ?? (inventory = new Inventory(() => Data)); } }
    // What it wears and wields; equip and unequip.
    public Equipment Equipment { get { return equipment ?? (equipment = new Equipment(() => Data)); } }
    Equipment equipment;
    internal bool HasGear(acd gear) { var d = Data; return d != null && ReferenceEquals(d.Gear, gear); }
    Inventory inventory;

    // Its Name, or "?" (none, or no longer readable).
    public override string ToString() { try { return Name ?? "?"; } catch { return "?"; } }
    // How it stands towards another character (its own override for the other's faction, else the faction table),
    // e.g. whether an enemy would fight the player's ally. None for non-characters, Neutral when either has no faction.
    public Attitude AttitudeTo(Character other)
    {
        try
        {
            var me = Entities.Character(Entity); var them = other == null ? null : Entities.Character(other.Entity);
            if (me == null || them == null) return Attitude.None;
            var game = bpo.GetService<cnk>();
            var table = game == null || game.aqu() == null ? null : game.aqu().ac();     // the game state's faction table
            var a = me.GetAspect<amc>().aa().a(table, them.GetAspect<amc>().aa().FactionId);
            return ToAttitude(a);
        }
        catch { return Attitude.Neutral; }
    }
    // Its own attitude to everyone of a faction ("player", "playerNativeAlly", a faction id as Faction shows),
    // whatever the faction table says. None: back to the table.
    public void SetAttitudeToFaction(string faction, Attitude attitude)
    {
        if (attitude == Attitude.None) { Need.c(faction); return; }
        Need.a(faction, (h)((int)attitude - 1));
    }
    static Attitude ToAttitude(h a) { return a == global::h.a ? Attitude.Hostile : a == global::h.b ? Attitude.Unfriendly : a == global::h.d ? Attitude.Friendly : a == global::h.e ? Attitude.Ally : Attitude.Neutral; }
    // Its own attitude to the player's faction (SetAttitudeToFaction with the game's player faction), whatever
    // the faction table says. None: back to the table.
    public void SetAttitudeToPlayer(Attitude attitude)
    {
        if (attitude == Attitude.None) { Need.c(asp.a); return; }
        Need.a(asp.a, (h)((int)attitude - 1));
    }

    // Puts it on a side by the rules World.Spawn uses (low-level parts: Faction, Passive, SetAttitudeToPlayer,
    // SetAttitudeToFaction):
    // - Neutral: passive, its own attitude to the player neutral (none to playerNativeAlly);
    // - Hostile: not passive, hostile to the player and to the player's allies (playerNativeAlly: companions, a co-op
    //   partner), as the game's own enemies are; its faction stays;
    // - PlayerOnly: fights the player and nobody else (a duel, an arena: a station's guards stay out of it): not
    //   passive, a faction of its own that no table knows ("works_spawn": everyone is neutral to it) and its own
    //   attitude hostile to the player (giving it the player's own faction instead turned the whole station on the
    //   player);
    // - Ally: not passive, the game's own faction for what the player brings into a fight (playerNativeAlly, its force
    //   fields' and its checks for the player's side), no attitudes of its own. Its Attitude still reads Neutral: the
    //   faction table has no row for playerNativeAlly.
    // A character's attitude to a faction is its own override, else the faction table, else neutral; the
    // game copies its override for the player to playerNativeAlly as it updates the character. Ally and PlayerOnly replace
    // its faction, which a later SetSide doesn't put back. A game character's faction and overrides are saved with it
    // (plain strings, which the stock game reads).
    public void SetSide(Side side)
    {
        switch (side)
        {
            case Side.Neutral: Passive = true; SetAttitudeToPlayer(Attitude.Neutral); SetAttitudeToFaction("playerNativeAlly", Attitude.None); break;
            case Side.Hostile: Passive = false; SetAttitudeToPlayer(Attitude.Hostile); SetAttitudeToFaction("playerNativeAlly", Attitude.Hostile); break;
            case Side.PlayerOnly: Passive = false; Faction = "works_spawn"; SetAttitudeToPlayer(Attitude.Hostile); SetAttitudeToFaction("playerNativeAlly", Attitude.None); break;
            case Side.Ally: Passive = false; Faction = "playerNativeAlly"; SetAttitudeToPlayer(Attitude.None); SetAttitudeToFaction("playerNativeAlly", Attitude.None); break;
        }
    }

    // Says a line over its head, as the game's barks do (floating speech; the game also puts it in the chat log
    // when the player can see the speaker). interrupt: replace what it is saying now. False if it can't speak (no
    // speech aspect: only characters Works placed get one added, game characters keep theirs as saved).
    public bool Say(string text, bool interrupt = true)
    {
        var c = Entity as c5x;
        if (c == null) return false;
        var speech = c.GetAspect<c0s>();
        if (speech == null && World.IsPlaced(c)) { speech = new c0s(c); c.SetAspect(speech); }
        if (speech == null) return false;
        SayMethod.Invoke(speech, new object[] { text, interrupt, null, null });
        return true;
    }
    static readonly System.Reflection.MethodInfo SayMethod = typeof(c0s).GetMethods().First(m => m.Name == "a" && m.GetParameters().Length == 4 && m.GetParameters()[0].ParameterType == typeof(string));

    // Its status effects (the game's br5), and the shop it runs (null if it isn't a merchant).
    internal br5 Effects { get { return Need.StatusEffects; } }
    // The status effects on it now (a new list each time).
    public IList<StatusEffect> StatusEffects { get { if (Data == null) return new List<StatusEffect>(); var b = Need.StatusEffects; return b.d().Select(e => new StatusEffect(e, b)).ToList(); } }
    // It has a status effect with this code (StatusEffect.Code, a ModStatus's Code; any case).
    public bool HasStatusEffect(string code) { var d = Data; return d != null && d.StatusEffects.d().Any(e => string.Equals(e.Code, code, StringComparison.OrdinalIgnoreCase)); }
    // Its shop (the game's merchant aspect: what MakeMerchant gives): the store it runs, its stock and markup. Null:
    // it doesn't trade. A new Merchant each time, reading the character as it is then.
    public Merchant Merchant { get { var c = Entity as c5x; return c != null && c.GetAspect<dvp>() != null ? new Merchant(this) : null; } }
    // Makes a placed character a merchant with one of the game's stores (data/Rules/Stores/<name>.store, e.g.
    // "bigbret"), as the game's scripts do (the merchant aspect, the store name, a restock), and returns its
    // Character.Merchant. Only characters Works placed (they are never saved); null otherwise.
    public Merchant MakeMerchant(string store)
    {
        var c = Entity as c5x;
        if (c == null || !World.IsPlaced(c)) return null;
        var m = c.GetAspect<dvp>();
        if (m == null) { m = new dvp(c); c.SetAspect(m); }
        // The barter screen also takes the merchant's dialog aspect (dka.amw: new aim(..., j7)): every game merchant has one.
        if (c.GetAspect<j7>() == null) c.SetAspect((j7)new bn5(c));
        m.b(store);
        m.aqc();
        return Merchant;
    }

    // Its own variables (the game's per-character CustomProperties, saved with it).
    public Variables Variables { get { return variables ?? (variables = new Variables(() => { var c = Entities.Character(Entity); return c == null || c.GetAspect<amc>().aa() == null ? null : c.GetAspect<amc>().aa().CustomProperties; })); } }
    Variables variables;
}

// An area of the current zone: its name, size, open exits and what each tile holds.
public sealed class Area
{
    internal readonly aud Game;
    Area(aud game) { Game = game; }
    static readonly ConditionalWeakTable<aud, Area> Wrappers = new ConditionalWeakTable<aud, Area>();
    internal static Area Of(aud area) { return area == null ? null : Wrappers.GetValue(area, a => new Area(a)); }

    // The area's name, as the game holds it.
    public string Name { get { return Game.y8(); } }
    // Its size in tiles (map units), across: tile x runs from 0 to Width - 1.
    public int Width { get { return Areas.Width(Game); } }
    // Its size in tiles (map units), down: tile y runs from 0 to Height - 1.
    public int Height { get { return Areas.Height(Game); } }

    // What tile x, y holds. With the fog of war on, only what the player has discovered counts (as the world view draws
    // it); discoveredOnly: false shows everything. Nothing outside the area.
    public TileKind KindAt(int x, int y, bool discoveredOnly = true)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return TileKind.Nothing;
        bool shroud = discoveredOnly && World.FogOfWar;
        long observer = World.Observer;
        var kind = TileKind.Nothing;
        foreach (var e in Areas.On(Areas.Tile(Game, x, y)))
        {
            if (shroud && !Entities.Discovered(e, observer)) continue;
            if (Entities.IsFloor(e) || Entities.IsGround(e)) { if (kind == TileKind.Nothing) kind = TileKind.Floor; continue; }
            var solid = Entities.Solid(e);
            // Doors win over walls (a door stands in a wall's line), walls over props.
            if (solid == TileKind.Door) kind = TileKind.Door;
            else if (solid == TileKind.Wall && kind != TileKind.Door) kind = TileKind.Wall;
            else if (solid == TileKind.Prop && kind != TileKind.Door && kind != TileKind.Wall) kind = TileKind.Prop;
        }
        return kind;
    }

    // The exits the game currently allows (their condition holds).
    public IList<Exit> Exits { get { return new List<Exit>(Areas.Exits(Game)); } }
}

public static partial class World
{
    // The player's character, as the game finds it (the current game's player data, its entity); null on the main
    // menu. While a party member acts (Party.As), that character instead (World.LocalPlayer is this machine's own
    // then too).
    public static Character Player
    {
        get
        {
            var acting = Party.Acting;
            if (acting != null) return acting;     // a party member's action: mods see that character as the player
            return LocalPlayer;
        }
    }
    // This machine's player character, whoever is acting: the same as Player, except while a party member acts
    // (Party.As, Party.Acting), when Player is that member and this is still the character the game itself has as its
    // player (the one the HUD and the camera belong to). Null on the main menu.
    public static Character LocalPlayer
    {
        get
        {
            var game = bpo.GetService<cnk>();
            var data = game == null ? null : game.aqu();
            var player = data == null || data.v() == null ? null : data.v().b();
            return Character.Of(player);
        }
    }

    // The characters the game drew in the last frame, the player excepted: the ones in sight (stealthed or out of sight
    // characters aren't drawn). Updated at the end of each world pass. The first call starts the tracking, so it is
    // empty until the next frame; empty without a world view (main menu).
    public static IList<Character> Visible { get { tracking = true; return View == null ? new Character[0] : visible; } }

    // The game's fog of war is on: undiscovered parts are hidden under the shroud.
    public static bool FogOfWar { get { var v = View; return v != null && WorldViews.Shroud(v); } }

    // The colour the game draws exit tiles to another area of the zone in (dark blue).
    public static readonly Color AreaExitColor = new Color(0, 0, 150);
    // The colour the game draws exit tiles to another zone in (dark red).
    public static readonly Color ZoneExitColor = new Color(150, 0, 0);

    // --- Fed by the drawing hooks (WorldDrawHooks) ----------------------------------------------------------------
    // The world view: the in-game screen's map (ps.akw(), the game's own way to it; null on the main menu).
    static a7m View { get { var screen = bpo.GetService<ps>(); return screen == null ? null : screen.akw(); } }
    static readonly HashSet<b0b> drawing = new HashSet<b0b>();
    static IList<Character> visible = new Character[0];
    static bool tracking;     // only once a mod has asked for Visible (a lookup per drawn layer otherwise)
    internal static long Observer { get { var v = View; return v == null ? 1 : WorldViews.Observer(v); } }

    internal static void LayerDrawn(a2f layer)
    {
        if (!tracking) return;
        var e = Layers.Entity(layer);
        if (e == null || Entities.Character(e) == null) return;
        if (!Entities.IsPlayer(e)) drawing.Add(e);
        var id = Layers.Id(layer);
        if (id == "SHD" || id == "marker") return;     // shadows and markers reach past the body
        var r = Layers.Bounds(layer);
        Rectangle had;
        boundsNow[e] = boundsNow.TryGetValue(e, out had) ? Rectangle.Union(had, r) : r;
    }

    internal static void WorldDone()
    {
        if (!tracking) return;
        var list = new List<Character>(drawing.Count);
        foreach (var e in drawing) list.Add(Character.Of(e));
        visible = list.AsReadOnly();
        drawing.Clear();
        var t = boundsLast; boundsLast = boundsNow; boundsNow = t; boundsNow.Clear();
    }
    static Dictionary<b0b, Rectangle> boundsNow = new Dictionary<b0b, Rectangle>(), boundsLast = new Dictionary<b0b, Rectangle>();
    // A new game, a load, the main menu: nothing of the last world's drawing is kept.
    internal static void ForgetDrawn() { visible = new Character[0]; boundsNow.Clear(); boundsLast.Clear(); lock (drawing) drawing.Clear(); }
    // Where a character was drawn in the last frame (interface units, as Ui elements; null: not drawn, e.g. out of
    // sight). The first call starts the tracking, so it answers from the next frame on.
    internal static Rectangle? ScreenBoundsOf(b0b e) { tracking = true; Rectangle r; return e != null && boundsLast.TryGetValue(e, out r) ? r : (Rectangle?)null; }
}
}
