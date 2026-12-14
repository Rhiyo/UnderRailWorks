// UnderRailWorks: pieces for mods that show one game in another (e.g. a co-op mod, spectating): saving and loading on command,
// the game's own id for a character (kept in saves), exact placement and facing, the player's orders before they
// happen (to send them elsewhere), a camera that follows any character, and a frozen world (nothing moves by itself,
// so it can be set from outside).
//   SaveGames.SaveNow("checkpoint");  SaveGames.Load("checkpoint");
//   var c = World.ByEntityId(id);  c.PlaceAt(new Vector3(12.5f, 30, 0), facing);
//   Simulation.PlayerOrdering.Add(this, o => { if (o.Kind == PlayerOrderKind.Walk) { Send(o.X, o.Y); o.Cancel(); } });
//   Camera.Follow(myCharacter);  Simulation.SetFrozen(this, true);
// The game's side (UnderRail 1.3.1.2):
// - Saving: cnk.arg(folder) writes the save at once on the calling thread (the save workflow al1 queues the same call
//   behind its "Saving..." overlay); cnk.arh() is the game's "may save now" (not in combat, not disabled by a script).
//   Loading: cnk.arm() lists the saves (a3r), the LoadGameFromMainMenu / LoadGameFromLocale workflows load one.
// - Ids: every entity has a Guid (cae.qe(), saved as "E2:I"); aud.a(Guid) finds it in an area. Characters mods spawn
//   are new entities (new ids) every time they're spawned.
// - Orders: every player command (a click on the world: walk atl, attack mm, talk c5o, use buw, ability du, exit f3;
//   the attack key) goes through tf.lj(bad), which only runs it (bad.f1).
// - Camera: dka.akx() (amw, b88) follows an entity (ae0) or nothing (ae1); the game only takes it back for the player
//   when it follows nobody or the player.
// - Simulation: c1a ticks the zone's action manager ix.a(total, delta) (movement steps, attacks, every entity's
//   aspects including the AI), and bl1 ticks combat (crp.aho). Frozen skips both; drawing and the UI go on.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Ouroboros.Playfield.Space;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    public sealed partial class Character
    {
        // The game's own id for this character: kept in saves, so a loaded copy of the save has the same one (characters
        // mods spawn get a new one each time they're spawned). The key to remember this very character by (in SaveData,
        // a variable's name); Character.Id names its template, shared by every character made from it.
        public string EntityId { get { return Entity.qe().ToString(); } }
        // Which way it faces: 0 north, 1 north-east ... 7 north-west (map directions).
        public int Facing { get { return (int)Entity.VisualDirection; } }
        // Where it is walking to (the tile of its current walk order), or null (not walking somewhere).
        public Point? WalkTarget
        {
            get
            {
                var c = Entity as c5x;
                var walker = c == null ? null : c.GetAspect<ny>(); object now = walker == null ? null : walker.a();
                // Walking to something to use it (a container, a door: the click's walk-and-use, a sequence of steps):
                // the step under way.
                if (now is qy && !(now is em1)) now = ((qy)now).aa();
                var order = now as djk;
                var tile = order == null ? null : order.fm() as ak1;
                if (tile != null) return tile.Location;
                // A walk to an object: where its last step goes (the tile beside it the game chose). Once its path is
                // found, the walk is a sequence of moves (em1.m_l: bpr, each to a point in tiles).
                var walk = now as em1;
                var steps = walk == null || WalkSteps == null ? null : WalkSteps.GetValue(walk) as qy;
                var last = steps == null ? null : steps.ad().OfType<bpr>().LastOrDefault();
                if (last == null) return null;
                var end = last.f();
                return new Point((int)Math.Floor(end.X), (int)Math.Floor(end.Y));
            }
        }
        static readonly System.Reflection.FieldInfo WalkSteps = typeof(em1).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).FirstOrDefault(f => f.FieldType == typeof(qy));
        // It has a walk order (going somewhere or following someone).
        public bool IsWalking { get { var c = Entity as c5x; var w = c == null ? null : c.GetAspect<ny>(); object now = w == null ? null : w.a(); if (now is qy && !(now is em1)) now = ((qy)now).aa(); return now is em1; } }

        // Walks to the object with that EntityId (a door, lever, container, computer...) and uses it, as the player's click
        // does. False: no such object here, or it can't be used.
        public bool UseObject(string entityId)
        {
            var c = Entity as c5x; var area = Area; Guid g;
            var move = c == null ? null : c.GetAspect<ale>();
            if (move == null || area == null || !Guid.TryParse(entityId, out g)) return false;
            var target = area.Game.a(g) as c5x;
            var use = target == null ? null : target.GetAspect<bim>();
            if (use == null) return false;
            return move.b(target, use.t(), 1, use.y()) != null;
        }

        // Talks to npc as the player's click does (walks there, opens its conversation). For the player: the
        // ordinary conversation window. False: either can't talk (no dialog aspect), or refused on a mirror
        // (Simulation).
        public bool TalkTo(Character npc)
        {
            var me = Entity as c5x; var them = npc == null ? null : npc.Entity as c5x;
            var mine = me == null ? null : me.GetAspect<j7>(); var theirs = them == null ? null : them.GetAspect<j7>();
            if (mine == null || theirs == null || Simulation.Refuses("TalkTo")) return false;
            mine.a(theirs, false, null, false);
            return true;
        }

        // Uses an ability (a psi power, a feat's ability, an item's use: a grenade thrown, a hypo injected; a toggle such
        // as stealth) as this character, as the game's own AI does (walking into range, AP, cooldowns, the
        // character's own skills). abilityId: PlayerOrder.AbilityId (the capability's type); itemId: the item in its bag
        // or gear (PlayerOrder.ItemId; matched by id, else by the same kind of item), null for none; target: a
        // Character, a Point (a tile), or null (itself). False: no such ability or item, or not usable now.
        // Ability ids are the game's scrambled type names, which can change with a game update.
        public bool UseAbility(string abilityId, string itemId, object target)
        {
            var c = Entity as c5x; var data = c == null ? null : c.GetAspect<amc>(); var area = Area;
            var type = string.IsNullOrEmpty(abilityId) ? null : typeof(c3n).Assembly.GetType(abilityId);
            var cap = type == null ? null : dgk.c(type);
            if (data == null || cap == null || Simulation.Refuses("UseAbility")) return false;
            coh item = null;
            if (!string.IsNullOrEmpty(itemId))
            {
                Guid g; Guid.TryParse(itemId, out g);
                var sheet = data.aa();
                var all = sheet.Bag.z2().Concat(sheet.Gear.d().Select(s => s.pp()).OfType<coh>()).ToList();
                item = all.FirstOrDefault(i => i.Id == g) ?? all.FirstOrDefault(i => i.Definition != null && i.Definition.a2() != null && i.Definition.a2().Any(u => u.Value == cap));
                if (item == null) return false;
            }
            object at = c;
            if (target is Character) at = ((Character)target).Entity;
            else if (target is Point && area != null) at = Areas.Tile(area.Game, ((Point)target).X, ((Point)target).Y);
            var proxy = ecf.a(cap, new eru(new Ouroboros.Playfield.References.EntityAspectReference<amc, amc>(data)), item);
            var aimed = proxy as eu7;
            if (aimed != null)
            {
                if (!aimed.yw()) { Log.Write("ability " + cap.GetType().Name + " for " + Name + ": not usable now (ready " + aimed.t() + ", allowed " + aimed.r() + ", cooled " + aimed.x() + ", in control " + data.aa().IsInControl + ", item " + (item != null) + ")"); return false; }
                if (cp.b(aimed, c, at) == null) { Log.Write("ability " + cap.GetType().Name + " for " + Name + ": refused at " + (at is ak1 ? "a tile" : "a character")); return false; }
                return true;
            }
            var toggle = proxy as bl6;
            if (toggle != null) return toggle.yw() && cp.a(toggle, c) != null;
            Log.Write("ability " + cap.GetType().Name + ": not an ability that can be used (" + (proxy == null ? "none" : proxy.GetType().Name) + ")");
            return false;
        }

        // Reloads the weapon in hand from its bag, as the AI does (ammo or a battery). False: not a character,
        // refused on a mirror (Simulation), a weapon the AI doesn't reload (bolts), nothing in the bag that fits, or
        // the reload can't be used now.
        public bool Reload() { var a = (Entity as c5x) == null ? null : ((c5x)Entity).GetAspect<amc>(); if (a == null || Simulation.Refuses("Reload")) return false; return d3k.a(a.aa(), a) != null; }

        // Walks to the zone exit on tile x, y and takes it (as the player's click on an exit). The game then changes zone:
        // for everyone, as when the player leaves. False: no exit trigger on that tile, a mod switched it off
        // (Exits.Disable), or it can't move. The game's own exit conditions aren't checked here.
        public bool TakeExitAt(int x, int y)
        {
            var c = Entity as c5x; var area = Area;
            var move = c == null ? null : c.GetAspect<ale>();
            if (move == null || area == null || x < 0 || y < 0 || x >= area.Width || y >= area.Height || !Exits.IsEnabled(World.ZoneId, area.Name, x, y)) return false;
            var tile = Areas.Tile(area.Game, x, y);
            var triggers = tile.a(typeof(b0j));
            if (triggers == null || triggers.Count == 0) triggers = tile.a(typeof(cdo));
            if (triggers == null || triggers.Count == 0) return false;
            move.a(tile, triggers[0]);
            return true;
        }

        // Puts it there (map tiles, fractional allowed) at once, through the game's own placement (on a whole
        // tile that's taken it may go to a free one next to it), facing that way (0-7 as Facing; -1 or any other value:
        // as it is). False: not on a map.
        public bool PlaceAt(Vector3 at, int facing = -1)
        {
            var c = Entity as c5x;
            var area = Area;
            if (c == null || area == null) return false;
            a0l.a(c, area.Game, at, facing < 0 || facing > 7 ? (HorizontalDirection?)null : (HorizontalDirection)facing, false);
            return true;
        }
    }

    // A door in the player's area. IsOpen set: opens or closes it at once (passability too), quietly, without its
    // scripts; Toggle: as a character using it would (sound, scripts).
    public sealed class Door
    {
        internal readonly c5x Entity; internal readonly cnb Aspect;
        internal Door(c5x e, cnb a) { Entity = e; Aspect = a; }
        // The game's own id for the door (kept in saves), as Character.UseObject takes it.
        public string EntityId { get { return Entity.qe().ToString(); } }
        // Its map position (tiles).
        public Vector3 Position { get { return Entities.MapPosition(Entity); } }
        // It is open. Setting it opens or closes it at once (passability too), quietly, without its scripts.
        public bool IsOpen { get { return Aspect.q(); } set { if (Aspect.q() != value) Aspect.d(value); } }
        // Opens it if closed, closes it if open, as a use of it does (sound, scripts), with no character as the user.
        public void Toggle() { Aspect.b(!Aspect.q()); }
        // It has a lock and is locked now.
        public bool IsLocked { get { var l = Entity.GetAspect<d2b>(); return l != null && l.n(); } }
        // Its lock (difficulty, kind, whether picking it provokes owners), null if it has none.
        public ObjectLock Lock { get { var l = Entity.GetAspect<d2b>(); return l == null ? null : new ObjectLock(l); } }
    }

    public static partial class World
    {
        // The tiles of the player's area with an exit, to another area or another zone (what the player clicks to
        // leave; Character.TakeExitAt). Empty without a player.
        public static IList<Point> ExitTiles
        {
            get
            {
                var p = Player; var area = p == null ? null : p.Area;
                var list = new List<Point>();
                if (area == null) return list;
                for (int x = 0; x < area.Width; x++)
                    for (int y = 0; y < area.Height; y++)
                    {
                        var t = Areas.Tile(area.Game, x, y);
                        if (t == null) continue;
                        var a = t.a(typeof(b0j)); var b = a != null && a.Count > 0 ? a : t.a(typeof(cdo));
                        if (b != null && b.Count > 0) list.Add(new Point(x, y));
                    }
                return list;
            }
        }

        // The doors in the player's area (empty without a player).
        public static IList<Door> Doors
        {
            get
            {
                var p = Player; var area = p == null ? null : p.Area;
                var list = new List<Door>();
                if (area == null) return list;
                foreach (var e in area.Game.Entities.OfType<c5x>()) { var d = e.GetAspect<bim>() as cnb; if (d != null) list.Add(new Door(e, d)); }
                return list;
            }
        }

        // The entity with this EntityId in the player's area as a Character (an object too: check HasStats), or null
        // (none there, not an object or character, or not an id).
        public static Character ByEntityId(string id)
        {
            Guid g;
            var p = Player;
            var area = p == null ? null : p.Area;
            if (area == null || !Guid.TryParse(id, out g)) return null;
            var e = area.Game.a(g) as c5x;
            return e == null ? null : Character.Of(e);
        }
    }

    public static partial class Camera
    {
        // The camera keeps that character in view (as it keeps the player); null: back to the player.
        public static void Follow(Character c)
        {
            var game = bpo.GetService<ps>();
            var follow = game == null ? null : game.akx();
            if (follow == null) return;
            if (c == null || c.Entity == null) { follow.ae1(); var p = World.Player; if (p != null) follow.ae0(p.Entity, 3f, false); }
            else follow.ae0(c.Entity, 3f, false);
        }
    }

    // What a player order (Simulation.PlayerOrdering) is: walk, attack, talk, use, an ability, travel, end turn or
    // other.
    public enum PlayerOrderKind { Walk = 0, Attack = 1, Talk = 2, Use = 3, Ability = 4, Travel = 5, Other = 6, EndTurn = 7 }
    // The player ordered their character to do something (a click on the world, the attack key). Cancel: it doesn't.
    // EndTurn: the player's own combat turn is about to end by the End Turn button, its key or the game's automatic end
    // once AP and MP are spent (not by Character.EndTurn, a mod's call); Cancel: the turn goes on. No other field is set
    // for it.
    // Walk / Travel: X, Y the tile (Travel: the exit's tile). Attack / Talk: Target. Use: TargetEntityId (a door, lever,
    // container...; also set for Attack and Talk) and X, Y its tile.
    public sealed class PlayerOrder : Cancellable
    {
        // What the order is (Other: a command Works doesn't tell apart; only the target fields are set then).
        public PlayerOrderKind Kind { get; internal set; }
        // The tile's X: Walk, Travel, an Ability aimed at a tile, Use (the object's map position rounded); else 0.
        public int X { get; internal set; }
        // The tile's Y, as X.
        public int Y { get; internal set; }
        // The character the order is aimed at (Attack, Talk, an Ability on someone...); null when it isn't a character.
        public Character Target { get; internal set; }
        // The game's id (as Character.EntityId) of the thing the order is aimed at, for any kind; null without one.
        public string TargetEntityId { get; internal set; }
        // Ability: the capability (Character.UseAbility's id: its type's full name), the item it's used from (a grenade,
        // a hypo: the item's id in the user's bag or gear; null: none), and whether it targets a tile (X, Y) or itself.
        public string AbilityId { get; internal set; }
        // Ability: the id of the item it's used from (a grenade, a hypo); null: none.
        public string ItemId { get; internal set; }
        // Ability: aimed at a tile (X, Y).
        public bool TargetsTile { get; internal set; }
        // Ability: aimed at nothing or at the player character (World.Player).
        public bool TargetsSelf { get; internal set; }
    }

    // Arguments of Simulation.Refused: what a copy of another game (Simulation.IsMirror) just refused, and whose code
    // asked for it.
    public sealed class MirrorRefusal
    {
        internal MirrorRefusal() { }
        // What was refused: the Works member's name as Works logs it ("World.Travel", "Inventory.Put", "TeleportTo",
        // "UseAbility"...), or "a map trigger" for one of the map's triggers.
        public string What { get; internal set; }
        // The id of the mod whose code was running (Mods.Current: the mod that made the call); null when none was
        // (the game's own code: a map trigger).
        public string Mod { get; internal set; }
    }

    // Saves: listing, saving, loading and deleting them from code, and whether the game would let the player save now.
    public static class SaveGames
    {
        static cnk Game { get { return bpo.GetService<cnk>(); } }
        // The game would let the player save now: a game with a player, not in combat, and the current zone
        // doesn't have its SavingDisabled property set. Always false on a multiplayer mirror (Simulation.IsMirror).
        public static bool CanSave { get { var g = Game; return g != null && World.Player != null && g.arh(); } }
        // Writes the current game into the save folder name now (replacing it). False: not in a game, an empty name, or
        // no save came out (the game's save failed, e.g. a mod's object refused by Works' save guard: logged). Doesn't
        // check CanSave.
        public static bool SaveNow(string name)
        {
            var g = Game;
            if (g == null || World.Player == null || string.IsNullOrEmpty(name)) return false;
            try { g.arg(name); }
            catch (Exception ex) { Log.Warn("saves: saving " + name + " failed: " + ex.Message); return false; }
            return System.IO.File.Exists(System.IO.Path.Combine(Folder(name), "global.dat"));
        }
        // Deletes that save as the Load Game window's Delete does. False: no such save, or it couldn't be deleted.
        public static bool Delete(string name)
        {
            var g = Game;
            if (g == null || string.IsNullOrEmpty(name) || !System.IO.Directory.Exists(Folder(name))) return false;
            try { g.arn(name); }
            catch (Exception ex) { Log.Warn("saves: deleting " + name + ": " + ex.Message); }
            return !System.IO.Directory.Exists(Folder(name));
        }
        // The save (folder name, as Load and Names take it) the game running now (or the last one, back on the main
        // menu) was loaded from, set before GameEvents.GameLoaded runs; null for a game started new, and before any. Saving under another name
        // doesn't change it: it says where this session's game came from.
        public static string LoadedFrom { get { return Saves.LoadedFrom; } }
        // The save's folder on disk (it may not exist).
        public static string Folder(string name) { return d5x.d(name); }
        // Where saves go: null = the game's own Saves folder (what single-player Load Game lists), or the name of a folder
        // inside it (My Games\Underrail\Saves\<name>) for a mode whose saves shouldn't mix with single-player ones
        // (e.g. "Shared Saves"). The game lists only folders with an info.dat (every save has one), so the folder itself
        // never shows in Load Game, with or without Works, and Steam Cloud (UnderRail syncs everything under Saves)
        // keeps it. While set, everything the game does with saves uses it: saving, quicksave, autosave, Load Game,
        // Resume Last Saved, and Names / Load / Delete here. A change made while a save is loading applies after it.
        // The saves themselves are the game's own (the stock game loads one moved into its Saves folder).
        public static string Location { get { return SaveLocation.Wanted; } }
        // Sets Location: folder (a single folder name inside Saves) or null for the game's own. The location belongs to
        // the mod that set it: when that mod is switched off or reloaded, the game's own comes back. Throws
        // ArgumentNullException without a mod, ArgumentException for an empty name, one with path characters or only
        // dots, or the Saves folder's own name.
        public static void UseLocation(WorksMod mod, string folder)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            if (folder != null && (folder.Trim().Length == 0 || folder.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 || folder.Trim('.').Length == 0 || string.Equals(folder, d5x.u, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("a folder name (no slashes; not \"" + d5x.u + "\")", "folder");
            if (folder != null && locationBy != null && !string.Equals(locationBy, mod.Id, StringComparison.OrdinalIgnoreCase))
                Log.Write("saves: " + mod.Id + " moves the save location from " + locationBy + "'s");
            locationBy = folder == null ? null : mod.Id;
            SaveLocation.Set(folder);
        }
        static string locationBy;
        internal static void ForgetLocation(string mod)
        {
            if (locationBy == null || !string.Equals(locationBy, mod, StringComparison.OrdinalIgnoreCase)) return;
            Log.Write("saves: " + mod + " is gone: the game's own save location again");
            locationBy = null; SaveLocation.Set(null);
        }
        // The saves the Load Game window lists, newest first (folder names, as Load takes them); empty before the
        // game's services exist.
        public static IList<string> Names
        {
            get
            {
                var g = Game;
                if (g == null) return new List<string>();
                return g.arm().Where(s => !string.IsNullOrEmpty(s.FolderName)).OrderByDescending(s => s.SaveTime).Select(s => s.FolderName).ToList();
            }
        }
        // The difficulty a save was made with (as the Load Game window shows it), or null (no such save, or not recorded).
        public static string DifficultyOf(string name)
        {
            var g = Game;
            var save = g == null ? null : g.arm().FirstOrDefault(s => s.FolderName == name);
            return save == null || save.Difficulty == null ? null : save.Difficulty.Value.ToString();
        }
        // The expansions a save was made with (ids, as Expansions names them): the game loads it only with all of them.
        // Null: no such save.
        public static IList<string> ExpansionsOf(string name)
        {
            var g = Game;
            var save = g == null ? null : g.arm().FirstOrDefault(s => s.FolderName == name);
            return save == null ? null : (save.DLCs ?? new List<string>()).Select(x => x.ToLowerInvariant()).ToList();
        }
        // A mod's saved value (SaveData.Of(mod).Get(key)) from a save on disk, without loading it: e.g. a lobby showing
        // the characters a save has. Null: no such save, value, or data.
        public static object ModData(WorksMod mod, string save, string key)
        {
            if (mod == null) throw new ArgumentNullException("mod");
            var section = SaveFiles.Section(save, mod.Id) as Dictionary<string, object>;
            object v; return section != null && key != null && section.TryGetValue(key, out v) ? v : null;
        }
        // Loads that save (from the main menu or in game). False: there's no such save, or this game can't load it
        // (another major version, or DLC it doesn't have). The load happens over the next frames.
        public static bool Load(string name)
        {
            var g = Game;
            var save = g == null ? null : g.arm().FirstOrDefault(s => s.FolderName == name);
            if (save == null || ast.a(save.GameVersion, save.DLCs)) return false;
            bpo.GetServiceOrThrow<d4m>().avp(dla.a(World.Player != null ? TimelapseVertigo.Common.TimelapseWorkflows.LoadGameFromLocale : TimelapseVertigo.Common.TimelapseWorkflows.LoadGameFromMainMenu, save));
            return true;
        }
    }

    // Running a game as a copy of another (IsMirror, Apply), the player's orders before they happen (PlayerOrdering),
    // and a frozen world (Frozen).
    public static partial class Simulation
    {
        // The player ordered their character to do something (a click on the world, the attack key, ending their
        // combat turn: PlayerOrder.Kind), before it runs, in any game; Cancel() stops it (to ask the player first, to
        // refuse it, or to send it to the real game instead).
        public static readonly Hook<Action<PlayerOrder>> PlayerOrdering = new Hook<Action<PlayerOrder>>("Simulation.PlayerOrdering");

        // Nothing in the zone acts by itself (no AI, attacks, triggers, aspects, combat turns), while it is still drawn
        // and the UI works: for a world set from elsewhere (PlaceAt, Health). Walk orders still walk (MoveTo) and
        // deaths still play out to the game's corpse. On while any mod holds it (SetFrozen; Works itself for the game-over
        // screen); off on the main menu.
        public static bool Frozen { get { return FrozenHold.On; } }
        // mod holds Frozen (on: true) or lets it go (false). Frozen is on while any mod holds it; a mod's hold goes when
        // it is switched off or reloaded, and every hold on the main menu. Throws ArgumentNullException without a mod.
        public static void SetFrozen(WorksMod mod, bool on) { if (mod == null) throw new ArgumentNullException("mod"); FrozenHold.Set(mod.Id, on); }
        internal static readonly ModHold FrozenHold = new ModHold("Simulation.Frozen");

        // This game is a copy of another one, set from there (e.g. a co-op joiner's), so that other mods running on this
        // machine don't make things only it would see. The mod that keeps the copy makes its changes inside Apply. On
        // while any mod holds it (SetMirror); off on the main menu. Everything a copy refuses outside Apply (each
        // refusal logged once, as "mirror: ... refused"):
        // - Works' calls that change the world return false / null / 0 and do nothing: World.Spawn, SpawnObject,
        //   SpawnFromCharacterFile, Place, Despawn, Travel, Use; a character's TeleportTo, SwitchWeapons, Reload,
        //   TalkTo, UseAbility, ReplaceSheet, GainLevel, RaiseAbility, RaiseSkill, TakeFeat, GiveXp; items in and out
        //   of bags, containers and mod slots (Inventory.Put / Remove / Add / Take, Container.Add / Remove / TakeAs /
        //   Put / SetItems, Containers.DropOnGround / LootBagAt, ModSlot.Put / Take); ItemMoves.MoveAs / SplitAs /
        //   SetPlaces; Crafting.CraftAs; ObjectLock.SetLocked (inside Apply it sets the lock's state only, without the
        //   map's actions for it); WorldObject.Name's setter, SetSwitch, Remove; Monitors.Show / Close.
        // - The game itself: the map's triggers don't fire (their tiles' bookkeeping still runs), no conversation starts
        //   (barks do), World.Place's placements aren't placed when their zone loads, and the game can't save (Save
        //   Game greyed, quicksave does nothing). Fights aren't refused: with the world frozen (SetFrozen) nothing
        //   starts one, and what the player does there is the keeper's to cancel (PlayerOrdering).
        public static bool IsMirror { get { return MirrorHold.On; } }
        // mod holds IsMirror (on: true) or lets it go (false), as SetFrozen. Throws ArgumentNullException without a mod.
        public static void SetMirror(WorksMod mod, bool on) { if (mod == null) throw new ArgumentNullException("mod"); MirrorHold.Set(mod.Id, on); }
        internal static readonly ModHold MirrorHold = new ModHold("Simulation.IsMirror");
        // Runs changes with Works' world-changing calls allowed on a copy (IsMirror), on this thread; calls nest.
        public static void Apply(Action changes)
        {
            scope++;
            try { changes(); }
            finally { scope--; }
        }
        [ThreadStatic] static int scope;
        internal static bool Applying { get { return scope > 0; } }
        // This thread is inside Simulation.Apply: what happens now is a copy's keeper setting the copy, not the player
        // or another mod acting (e.g. a Harmony patch of the keeper's own that refuses something in a copy lets it
        // through meanwhile, as Works' refusals do).
        public static bool IsApplying { get { return scope > 0; } }
        // A copy (IsMirror) refused a world change outside Apply: every time one of the calls IsMirror lists returns
        // false / null / 0 for that reason, and for each map trigger that didn't fire. MirrorRefusal.What names it and
        // Mod the mod whose code asked (null: the game's own). After the refusal; nothing can be changed here. For the
        // copy's keeper to do the thing where the real game is instead (a mod's key or button that tried to change the
        // world: send it there). A refusal caused from inside a handler isn't reported to the handlers again.
        public static readonly Hook<Action<MirrorRefusal>> Refused = new Hook<Action<MirrorRefusal>>("Simulation.Refused");
        [ThreadStatic] static bool reporting;
        // A world-changing call now: refused (once logged per caller) when this is a mirror outside Apply.
        internal static bool Refuses(string what)
        {
            if (!IsMirror || scope > 0) return false;
            lock (logged) if (logged.Add(what)) Log.Write("mirror: " + what + " refused (this game is a copy of another; logged once)");
            if (Refused.Any && !reporting)
            {
                reporting = true;
                try { var e = new MirrorRefusal { What = what, Mod = ModScope.Current }; Refused.Run(h => h(e)); }
                finally { reporting = false; }
            }
            return true;
        }
        static readonly HashSet<string> logged = new HashSet<string>();
    }
}

namespace UnderRailWorks.Internal
{
    static class RemoteHooks
    {
        static bool Order(bad __0)
        {
            if (__0 == null || !Simulation.PlayerOrdering.Any) return true;
            try
            {
                var o = new PlayerOrder { Kind = PlayerOrderKind.Other };
                var target = __0.a();
                if (__0 is atl && target is ak1) { var at = ((ak1)target).Location; o.Kind = PlayerOrderKind.Walk; o.X = at.X; o.Y = at.Y; }
                else if (__0 is mm) o.Kind = PlayerOrderKind.Attack;
                else if (__0 is c5o) o.Kind = PlayerOrderKind.Talk;
                else if (__0 is buw) o.Kind = PlayerOrderKind.Use;
                else if (__0 is du || __0 is e06)
                {
                    o.Kind = PlayerOrderKind.Ability;
                    var proxy = ((em8)__0).ati();
                    var cap = proxy == null ? null : proxy.p();
                    o.AbilityId = cap == null ? null : cap.GetType().FullName;
                    var medium = proxy == null ? null : proxy.b9() as coh;
                    o.ItemId = medium == null ? null : medium.Id.ToString();
                    var t = target as ak1;
                    if (t != null) { o.TargetsTile = true; o.X = t.Location.X; o.Y = t.Location.Y; }
                    var me = World.Player;
                    o.TargetsSelf = target == null || (me != null && target == me.Entity);
                }
                else if (__0 is f3) { o.Kind = PlayerOrderKind.Travel; var t = target as ak1; if (t != null) { o.X = t.Location.X; o.Y = t.Location.Y; } }
                var e = target as b0b;
                if (e != null)
                {
                    o.TargetEntityId = e.qe().ToString();
                    var m = Entities.MapPosition(e); if (o.Kind == PlayerOrderKind.Use) { o.X = (int)Math.Round(m.X); o.Y = (int)Math.Round(m.Y); }
                    var ch = e as c5x;
                    if (ch != null && ch.GetAspect<amc>() != null) o.Target = Character.Of(ch);
                }
                Simulation.PlayerOrdering.Run(h => h(o));
                return !o.Cancelled;
            }
            catch (Exception ex) { Log.Warn("player order: " + ex.Message); return true; }
        }

        static bool Combat() { return !Simulation.Frozen; }

        // crp.ahq(entry, pass, ..., onlyCurrent): a fighter's turn ends. This machine's player's own turn, ended by the
        // game itself (the End Turn button, its key, the automatic end with AP and MP spent) and not by Works'
        // Character.EndTurn (EndingByCode): a PlayerOrder (EndTurn) first; cancelled: the turn goes on. Only when the
        // game would end the turn (as CombatHooks.TurnEnd: ahq returns at once for a fighter who isn't current, or
        // while a turn is ending).
        [ThreadStatic] internal static bool EndingByCode;
        static readonly FieldInfo TurnEnding = typeof(crp).GetField("i", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(crp).GetField("m_i", BindingFlags.Instance | BindingFlags.NonPublic);
        static bool EndTurnOrder(crp __instance, d4n __0, bool __1, bool __5)
        {
            if (EndingByCode || __0 == null || !__1 || !__5 || !Simulation.PlayerOrdering.Any) return true;
            try
            {
                if (__0 != __instance.ahe() || (TurnEnding != null && (bool)TurnEnding.GetValue(__instance))) return true;
                var me = World.LocalPlayer; var f = global::UnderRailWorks.Combat.Fighter(__0);
                if (me == null || f == null || Character.Of(f.a8()) != me) return true;
                var o = new PlayerOrder { Kind = PlayerOrderKind.EndTurn };
                Simulation.PlayerOrdering.Run(h => h(o));
                return !o.Cancelled;
            }
            catch (Exception ex) { Log.Warn("player order: end turn: " + ex.Message); return true; }
        }

        // A copy doesn't save (the game's "can save now", d6f.arh: the Escape menu's Save Game greyed, quicksave does
        // nothing): its world is another game's, which that game saves; a save of it would be a single-player copy of it.
        static void CanSave(ref bool __result) { if (__result && Simulation.IsMirror) __result = false; }

        // ix.a with the world frozen: only walking runs (the walk orders em1 and their steps qy / bpr / dnf / bsz), so a
        // character told to walk (MoveTo) walks with the game's own animation and speed; everything else (AI, attacks,
        // triggers, every entity's aspects) waits (in a copy, IsMirror, the trigger tiles' bookkeeping runs: below). The
        // rest is ix.a's own loop.
        static bool Tick(ix __instance, TimeSpan __0, TimeSpan __1)
        { try {
            if (!Simulation.Frozen) return true;
            var list = __instance.g8();
            bool mirror = Simulation.IsMirror;
            foreach (var item in list.ToList())
            {
                if (item.c) continue;
                var a = item.a;
                // Walking, and dying (d3q: the death animation, then the corpse; ad6 the body fading, c7 its removal), so
                // a death set from elsewhere plays out and leaves the game's corpse.
                // In a copy of another game (IsMirror) also the trigger tiles' bookkeeping (np: an entity entered a trigger's
                // tile, em5: it moved there): the trigger itself is refused there (Party's TriggerStarting), but the
                // proxy notes who stands on its tiles. Left waiting, a character walking off such a tile was never
                // noted on it ("Trigger proxy ... was notified of an entity exiting ..., but the entity was not being
                // tracked", the game's error), and the queue grew with every step onto one.
                if (!(a is em1 || a is qy || a is bpr || a is dnf || a is bsz || a is d3q || a is ad6 || a is c7 || (mirror && (a is np || a is em5)))) continue;
                var r = a.n(__0, __1);
                if (r != dc4.b && !item.c)
                {
                    if (item.b == atp.a || (r == dc4.e && item.b == atp.c)) list.Remove(item);
                    else a.v(__instance);
                }
            }
            return false;
        } catch (Exception ex_) { PatchGuard.Failed("Remote.Tick", ex_); return true; }
    }

        // bqt.c(tile, entity): a trigger's proxy told an entity left one of its tiles. In a copy (IsMirror) an entity can
        // leave a tile before the proxy noted it there: a character built again from its sheet is made on a tile and put
        // at its exact place in the same frame, while the game notes the arrival on the zone's queue for the next update
        // (np). The game then only logs an error ("... was notified of an entity exiting ..., but the entity was not
        // being tracked"); in a copy that is skipped (its triggers are refused anyway).
        static readonly FieldInfo ProxyOccupants = typeof(bqt).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).FirstOrDefault(f => f.FieldType == typeof(Dictionary<b0b, HashSet<ak1>>));
        static bool ProxyExit(bqt __instance, ak1 __0, b0b __1)
        { try {
            if (!Simulation.IsMirror || ProxyOccupants == null || __0 == null || __1 == null) return true;
            var occupants = ProxyOccupants.GetValue(__instance) as Dictionary<b0b, HashSet<ak1>>;
            HashSet<ak1> tiles;
            return occupants != null && occupants.TryGetValue(__1, out tiles) && tiles != null && tiles.Contains(__0);
        } catch (Exception ex_) { PatchGuard.Failed("Remote.ProxyExit", ex_); return true; }
    }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(RemoteHooks).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(typeof(tf).GetMethod("lj", Any, null, new[] { typeof(bad) }, null), prefix: m("Order"));
            harmony.Patch(typeof(ix).GetMethod("a", Any, null, new[] { typeof(TimeSpan), typeof(TimeSpan) }, null), prefix: m("Tick"));
            harmony.Patch(typeof(bqt).GetMethod("c", Any, null, new[] { typeof(ak1), typeof(b0b) }, null), prefix: m("ProxyExit"));
            harmony.Patch(typeof(crp).GetMethod("aho", Any, null, new[] { typeof(e6d) }, null), prefix: m("Combat"));
            // First among ahq's prefixes: an order a handler cancels is no turn ending (Combat.TurnEnding's prefix
            // reads __runOriginal).
            var endTurn = m("EndTurnOrder"); endTurn.priority = HarmonyLib.Priority.First;
            harmony.Patch(typeof(crp).GetMethod("ahq", Any), prefix: endTurn);
            harmony.Patch(typeof(cnk).Assembly.GetType("d6f").GetMethod("arh", Any, null, Type.EmptyTypes, null), postfix: m("CanSave"));     // d6f: internal
            Log.Write("remote: hooks in place");
        }
    }
}

namespace UnderRailWorks.Internal
{
    // SaveGames.Location: the game builds every save path from d5x.k() (the Saves folder) and d5x.d(name) (one save in
    // it; d5x.e(name), the "(previous)" copy, goes through d). Both are pointed at the chosen folder inside Saves. A
    // single-player save of that very name (a folder with info.dat) is never used as the location: " (2)" is added.
    static class SaveLocation
    {
        internal static string Wanted;
        static string active;
        internal static void Set(string folder)
        {
            if (Wanted == folder) return;
            Wanted = folder;
            Apply();
        }
        // Not in the middle of a load (its files come from one place).
        internal static void Apply()
        {
            if (active == Wanted || Saves.IsLoading) return;
            active = Wanted; root = null;
            if (active != null) try { System.IO.Directory.CreateDirectory(Root()); } catch (Exception ex) { Log.Warn("saves: " + ex.Message); }
            Log.Write("saves: the save folder is now " + (active ?? d5x.u));
        }
        static string root;
        static string Root() { return root ?? (root = Pick(active)); }
        static string Pick(string folder)
        {
            var saves = System.IO.Path.Combine(d5x.e(), d5x.u);
            var at = System.IO.Path.Combine(saves, folder);
            for (int n = 2; System.IO.File.Exists(System.IO.Path.Combine(at, "info.dat")); n++) at = System.IO.Path.Combine(saves, folder + " (" + n + ")");
            return at;
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            harmony.Patch(typeof(d5x).GetMethod("k", any, null, Type.EmptyTypes, null), prefix: new HarmonyLib.HarmonyMethod(typeof(SaveLocation).GetMethod("Folder", any)));
            harmony.Patch(typeof(d5x).GetMethod("d", any, null, new[] { typeof(string) }, null), prefix: new HarmonyLib.HarmonyMethod(typeof(SaveLocation).GetMethod("SaveFolder", any)));
        }
        static bool Folder(ref string __result) { if (active == null) return true; __result = Root(); return false; }
        static bool SaveFolder(string __0, ref string __result) { if (active == null) return true; __result = System.IO.Path.Combine(Root(), __0); return false; }
    }
}
