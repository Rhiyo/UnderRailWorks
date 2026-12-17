// UnderRailWorks: characters with a whole player sheet (stats, skills, feats, inventory, look, XP) besides the player:
// co-op partners, a second protagonist. A sheet comes from a .char file, the game's own character export (what a new
// game's Import reads):
//   var buddy = World.SpawnFromCharacterFile(path, x, y);    // built as the game builds the player, standing there
//   buddy.ExportTo(path);                                     // its sheet as it is now, as a .char
//   Session.MakePlayer(buddy);                                // this machine's player is now that character (HUD...)
// The game's side: the player's sheet is an au2 (cyt.v(), saved as "TG:PC"); d6f.a(au2) builds the player's body
// (amc with a dsx provider = "whatever cyt.v() is", sight observer c6g on the sheet's own fog bag, faction "player");
// au2.a(body) links the sheet to its body; the IsPlayer flag is e2b.d in c5x.g, set from amc.h(true). An exported .char
// is an ajk (version, DLC list, the sheet a, date, difficulty d), written by ajk.b(path), read by ajk.a(path).
// A body here gets the game's StandAloneProvider holding its own sheet instead of dsx, so it isn't the player.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Ouroboros.Common;
using Ouroboros.Common.Data;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    public static partial class World
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly Type GameType = typeof(cnk).Assembly.GetType("d6f");     // internal: by reflection
        static readonly MethodInfo BuildBody = GameType == null ? null : GameType.GetMethod("a", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(au2) }, null);
        static readonly MethodInfo AddEntityToArea = typeof(aud).GetMethod("a", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(b0b) }, null);
        static readonly PropertyInfo LocationProp = typeof(b0b).GetProperty("Location"), FacingProp = typeof(b0b).GetProperty("VisualDirection");
        internal static readonly FieldInfo FileSheet = typeof(ajk).GetField("a", Inst | BindingFlags.DeclaredOnly), FileVersion = typeof(ajk).GetField("b", Inst | BindingFlags.DeclaredOnly),
            FileDate = typeof(ajk).GetField("c", Inst | BindingFlags.DeclaredOnly), FileDifficulty = typeof(ajk).GetField("d", Inst | BindingFlags.DeclaredOnly), FileDlcs = typeof(ajk).GetField("e", Inst | BindingFlags.DeclaredOnly);
        internal static readonly MethodInfo ReadFile = typeof(ajk).GetMethod("a", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string) }, null),
            WriteFile = typeof(ajk).GetMethod("b", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
        internal static readonly FieldInfo SheetProvider = typeof(amc).GetField("m_m", Inst) ?? typeof(amc).GetFields(Inst).FirstOrDefault(f => f.FieldType == typeof(IProvider<efk>));
        static readonly MethodInfo SetEntityId = typeof(cae).GetMethod("h", Inst | BindingFlags.DeclaredOnly, null, new[] { typeof(Guid) }, null);
        static readonly FieldInfo UidField = typeof(efk).GetField("m_c", Inst | BindingFlags.DeclaredOnly) ?? typeof(efk).GetFields(Inst | BindingFlags.DeclaredOnly).FirstOrDefault(f => f.Name == "c" && f.FieldType == typeof(Guid));
        static readonly FieldInfo Flags = typeof(c5x).GetField("g", Inst | BindingFlags.DeclaredOnly);
        static readonly FieldInfo Footprint = typeof(b0b).GetFields(Inst | BindingFlags.DeclaredOnly).FirstOrDefault(f => f.Name == "z" && f.FieldType == typeof(Vector2?));

        // A character built from a .char file as the game builds the player (its look, sheet, inventory), standing at
        // tile x, y of the player's area, facing south. Not the player: its sheet is its own, and its AI runs unless a mod
        // takes it (CharacterControl). Like Spawn it's never saved (taken out around saves) and stays in this zone.
        // Null: no player in a game, no such file, not a player sheet, or refused on a mirror (Simulation) (the tile
        // isn't checked for room).
        public static Character SpawnFromCharacterFile(string path, int x, int y)
        {
            if (Simulation.Refuses("SpawnFromCharacterFile")) return null;
            var game = bpo.GetService<cnk>();
            var player = Player; var area = player == null ? null : player.Area;
            if (game == null || area == null || BuildBody == null || SheetProvider == null || AddEntityToArea == null || !System.IO.File.Exists(path)) return null;
            var file = ReadFile.Invoke(null, new object[] { path });
            var sheet = file == null ? null : FileSheet.GetValue(file) as au2;
            if (sheet == null) { Log.Write("world: " + path + " has no player sheet"); return null; }
            // A sheet copied from a character here (an import of this game's player) has its id: who-did-what (the blow's
            // attacker, recorded by this id) would find the other one. A new id then.
            if (UidField != null && Characters.Any(other => other.GameData != null && other.GameData.Uid == sheet.Uid)) sheet.Uid = Guid.NewGuid();
            // This game's experience system (Classic / Oddity), as the player's: one game, one rule.
            var playerSheet = game.aqu() == null ? null : game.aqu().v();
            if (playerSheet != null && sheet.e() != playerSheet.e()) sheet.a(playerSheet.e());
            var body = (c5x)BuildBody.Invoke(game, new object[] { sheet });
            // The game builds every player body with the player's one fixed entity id (aju.a): its scripts find the
            // player by it, and AI memory, targets and references go by entity id. A second body with it was the same
            // entity to the game (an enemy that noticed one never noticed the other). A new id, before it's in an area.
            if (SetEntityId != null) SetEntityId.Invoke(body, new object[] { Guid.NewGuid() });
            var aspect = body.GetAspect<amc>();
            SheetProvider.SetValue(aspect, new StandAloneProvider<efk>(sheet));
            aspect.h(false);
            SetPlayerFlag(body, false);
            sheet.a((b0b)body);
            // Its look again from its own sheet (amc.at: the body's gender look, a vehicle's): the game's body builder
            // runs it while the body still reads the game's player sheet (its provider, dsx, is set only above), so the
            // body took the player's gender (measured: a male sheet's body "player_female" beside a female player).
            aspect.at();
            LocationProp.SetValue(body, new Vector3(x, y, 0), null);
            FacingProp.SetValue(body, Ouroboros.Playfield.Space.HorizontalDirection.South, null);
            AddEntityToArea.Invoke(area.Game, new object[] { body });
            var c = Character.Of(body);
            Adopt(c, "sheet:" + sheet.Name);
            return c;
        }

        // A sheet with no body yet (character creation's) written as a .char, as Character.ExportTo writes a body's.
        internal static bool WriteSheet(au2 sheet, string path, DateTime made)
        {
            var game = bpo.GetService<cnk>();
            if (sheet == null || game == null || game.aqu() == null) return false;
            var file = new ajk();
            FileVersion.SetValue(file, (Version)dm9.d.Clone());
            FileDlcs.SetValue(file, new System.Collections.Generic.List<string>(dk2.b()));
            FileSheet.SetValue(file, sheet);
            FileDate.SetValue(file, made);
            FileDifficulty.SetValue(file, game.aqu().m());
            var dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            // Creation's sheet still has the creation screen's handlers on it (its events), which can't be written (the game's
            // own export takes a body's handlers off first, as ExportTo does): every handler in the sheet comes off while
            // it's written and goes back after.
            var detached = DetachHandlers(sheet);
            try { WriteFile.Invoke(file, new object[] { path }); }
            catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
            finally { foreach (var d in detached) d.Key.Key.SetValue(d.Key.Value, d.Value); }
            return true;
        }

        // Every delegate field in an object graph set to null; returned (field, owner) -> the delegate, to put back.
        static List<KeyValuePair<KeyValuePair<FieldInfo, object>, object>> DetachHandlers(object root)
        {
            var found = new List<KeyValuePair<KeyValuePair<FieldInfo, object>, object>>();
            var seen = new HashSet<object>(ReferenceEquality.Instance);
            var todo = new Stack<object>();
            todo.Push(root);
            while (todo.Count > 0 && seen.Count < 200000)
            {
                var o = todo.Pop();
                if (o == null || o is string || o is Delegate || o.GetType().IsPrimitive || o.GetType().IsEnum || !seen.Add(o)) continue;
                var arr = o as Array;
                if (arr != null) { if (!arr.GetType().GetElementType().IsPrimitive) foreach (var e in arr) if (e != null && !e.GetType().IsValueType) todo.Push(e); continue; }
                for (var t = o.GetType(); t != null && t != typeof(object); t = t.BaseType)
                    foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (f.IsNotSerialized || f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType == typeof(string) || f.FieldType.IsValueType) continue;
                        var v = f.GetValue(o);
                        if (v == null) continue;
                        if (v is Delegate) { found.Add(new KeyValuePair<KeyValuePair<FieldInfo, object>, object>(new KeyValuePair<FieldInfo, object>(f, o), v)); f.SetValue(o, null); }
                        else todo.Push(v);
                    }
            }
            return found;
        }
        sealed class ReferenceEquality : IEqualityComparer<object>
        {
            internal static readonly ReferenceEquality Instance = new ReferenceEquality();
            public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
            public int GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
        }

        internal static void SetPlayerFlag(c5x e, bool on)
        {
            if (Flags == null) return;
            var f = (e2b)Flags.GetValue(e);
            Flags.SetValue(e, on ? f | e2b.d : f & ~e2b.d);
        }
    }


    public sealed partial class Character
    {
        // Swaps in the sheet from a .char file (its items, XP, skills, level...) in place: the same body, where it
        // stands, its health kept. For a character from SpawnFromCharacterFile (not the player: for the player the
        // HUD's portrait and some views stayed on the old sheet; build a new body and MakePlayer instead). Cheaper than
        // a new body. When the new sheet's level is higher than the old one's, Progression.LeveledUp runs for it (once,
        // with the new level). False: not such a character, or the file has no sheet.
        public bool ReplaceSheet(string path)
        {
            int levelBefore = Level;
            var body = Entity as c5x; var aspect = body == null ? null : body.GetAspect<amc>();
            var old = aspect == null ? null : aspect.aa() as au2;
            if (old == null || IsPlayer || !System.IO.File.Exists(path) || World.SheetProvider == null || Simulation.Refuses("ReplaceSheet")) return false;
            var file = World.ReadFile.Invoke(null, new object[] { path });
            var sheet = file == null ? null : World.FileSheet.GetValue(file) as au2;
            if (sheet == null) return false;
            float health = Health;
            sheet.Uid = old.Uid;     // the same character to the game (who did what)
            sheet.a((b0b)body);
            World.SheetProvider.SetValue(aspect, new StandAloneProvider<efk>(sheet));
            // Its stats worked out on this body (efk.bl(), as the game does after any change): a sheet read from a file
            // isn't, and a fight's turn takes its AP and MP from them (measured: AP 10, MP 0 the turn after a swap).
            sheet.bl();
            Health = Math.Min(health, MaxHealth);
            FightKeepsUp(old, sheet);
            if (Level > levelBefore) ProgressHooks.LevelRose(this);
            return true;
        }

        // In a fight the game finds each fighter's entry (turn, AP, MP) by its character data (crp's Dictionary<efk, d4n>,
        // filled and emptied through amc.aa()): a new sheet must take over the old one's entry, or the fighter loses its
        // AP and turn (measured: AP 0 after a co-op joiner equipped a knife on their turn).
        static readonly System.Reflection.FieldInfo Fighters = typeof(crp).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).FirstOrDefault(f => f.FieldType == typeof(Dictionary<efk, d4n>));
        static void FightKeepsUp(efk old, efk now)
        {
            var m = Combat.Manager; var fighters = m == null || Fighters == null ? null : Fighters.GetValue(m) as Dictionary<efk, d4n>;
            d4n entry;
            if (fighters == null || !fighters.TryGetValue(old, out entry)) return;
            fighters.Remove(old); fighters[now] = entry;
        }

        // It has a whole player sheet (the player, or a character from SpawnFromCharacterFile).
        public bool HasPlayerSheet { get { var a = (Entity as c5x) == null ? null : ((c5x)Entity).GetAspect<amc>(); return a != null && a.aa() is au2; } }

        // Writes its sheet as it is now to a .char file (the game's export format; a new game's Import reads it). False:
        // it has no player sheet.
        public bool ExportTo(string path) { return ExportTo(path, DateTime.Now); }
        // With the date the file says it was made (the import dialog shows it): a fixed one gives the same bytes for the same
        // sheet, to tell whether it changed.
        public bool ExportTo(string path, DateTime made)
        {
            var body = Entity as c5x;
            var aspect = body == null ? null : body.GetAspect<amc>();
            var sheet = aspect == null ? null : aspect.aa() as au2;
            var game = bpo.GetService<cnk>();
            if (sheet == null || game == null || game.aqu() == null) return false;
            var file = new ajk();
            World.FileVersion.SetValue(file, (Version)dm9.d.Clone());
            World.FileDlcs.SetValue(file, new System.Collections.Generic.List<string>(dk2.b()));
            World.FileSheet.SetValue(file, sheet);
            World.FileDate.SetValue(file, made);
            World.FileDifficulty.SetValue(file, game.aqu().m());
            var dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            // As the game's own export (d6f.arv): the HUD's and the body's handlers on the sheet come off while it's written
            // (BinaryFormatter would try to write them), and go back on after.
            // Only the player's sheet carries the HUD's handlers: another character's export leaves the HUD (and the open windows
            // it rebinds) alone; rebinding failed under an open barter window. The player's sheet is the game's (cnk.aqu().v()),
            // not the body's player flag: the flag is off while the body is out of an area (a zone change between unloading
            // and loading), and an export then failed on the HUD's weapon button (dvx: "Failed to retrieve method element
            // name ... dvx", co-op's host sheet in a tester's log).
            var screens = body.IsPlayer || ReferenceEquals(game.aqu().v(), sheet) ? bpo.GetService<ps>() : null;
            var su = body.GetAspect<su>();
            bool live = body.Initialized;
            if (screens != null) screens.amy();
            try
            {
                if (live) { aspect.al(); if (su != null) su.l(); }
                try { World.WriteFile.Invoke(file, new object[] { path }); }
                finally { if (live) { aspect.w(); if (su != null) su.n(); } }
            }
            finally { if (screens != null) screens.amx(); }
            return true;
        }
    }
}
