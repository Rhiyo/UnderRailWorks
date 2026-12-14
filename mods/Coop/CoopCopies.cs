// Co-op's own code on the game's internals (scrambled names: they change with game updates; Co-op is the one mod allowed
// them, mods/Coop/NOTES.md "Rules from the player"): copies of map objects on a joiner and the scenery state the game's
// map scripts change in place. Was Works' WorldObject.Snapshot / World.SpawnCopy / WorldObject.SceneryState /
// SetSceneryState / World.AllObjects / WorldObject.Trap / WorldObject.Area until Dec 11 2026 (never released): kept in
// Co-op until a promotion to Works is decided.
// A trap laid on the host, or scenery a script added there, exists only in the host's game, and packing the entity with
// the game's serializer fails (its events reach the live map's tiles and the field-of-vision system, dlx).
// What an object made during play is, read in the game:
// - a trap or mine (c11.a(tile, item, out made, ...)): a bare c5x with a name, Location, Size 1x1x0.2, IsGround,
//   VisualPriority, Layer, formation code 10, c5x.d set; its look (alv: a list of sprite records cd0, the blinking light
//   an etz), the trap (ed2 under the b4h key: difficulties c (detect) and d (disarm), its colour, discovered flag m_a,
//   who spotted it, its owner), jobs on use (anc), a container (bim). It goes off through a separate trigger (cos) on
//   its tile, not through the entity: a copy without the trigger never goes off.
// - b4h (a hidden entity) sets c5x.e (hidden) when it is initialised (bp1.mx) and, when discovered, opacity (c5x.ae)
//   from 0 up to 1.
// - The map scripts' scenery changes: tile formation codes (bcy "STFM", a42, a8q, al6: b0b.TileFormationModifiers, whose
//   setter tells the tiles, z()), opacity (an6 "SGV2": a group's or ids' c5x.ae; ca2, el3...), and new entities (al6,
//   c48: an effect or a wall made on a tile).
// A copy is made from the snapshot's simple values only (numbers, text, points, colours, formation codes): fields
// holding references (jobs, triggers, owners, items, who spotted a trap) are left out, so the copy does nothing.
// A copy is never saved and goes with the zone: taken out of the zone while the game stores it (a save: put back after;
// leaving the zone: forgotten), with Co-op's own patch on the game's zone store (bl1.yp), as Works does for its
// placements.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using UnderRailWorks;

// A non-character object of the current zone, read straight from the game (CoopCopies.AllObjects, ById, SpawnCopy).
sealed class CoopObject
{
    internal readonly c5x Entity;
    internal CoopObject(c5x e) { Entity = e; }
    // The game's id for it (as WorldObject.EntityId).
    public string EntityId { get { return Entity.qe().ToString(); } }
    // Its name, the label shown when hovered (as WorldObject.Name).
    public string Name { get { return Entity.y8(); } }
    // Its map position: the middle of its box (as WorldObject.Position).
    public Vector3 Position { get { return Entity.aj(); } }
    // The name of the zone's area it is in (null: off the map).
    public string AreaName { get { var a = Entity.Area; return a == null ? null : a.y8(); } }
    // Its trap (laid by a character or placed in the map), null if it isn't one.
    public CoopTrap Trap { get { var t = Entity.GetAspect<b4h>() as ed2; return t == null ? null : new CoopTrap(t); } }
    // What it looks like and how it stands, as one line of text (no tabs or line breaks), for CoopCopies.SpawnCopy in
    // another game of the same game and Co-op build: its id, area, name, place and size, how it is drawn (its sprites,
    // opacity, tint, draw order), what it blocks, and whether it is hidden until spotted, with a trap's difficulties and
    // whether the player has discovered it. Not in it: what it does (triggers, map actions, a container's items, lights,
    // a trap's owner and who has spotted it). Null if it is off the map.
    public string Snapshot() { return Entity.Area == null ? null : CoopCopies.Snapshot(Entity); }
    // The part of it the game's map scripts change in place, as one line of text: its map position, what it blocks (its
    // tile formation codes, which the game's walking, sight and shot checks read), its opacity (scripts hide and show
    // scenery by it: 0 hidden, empty the sprite's own) and the frames of its sprites (a gate open or shut).
    public string SceneryState { get { return CoopCopies.State(Entity); } }
    // Sets what SceneryState gave (from this object or its original in another game): its place, what it blocks (the
    // tiles under it are told, as the game's scripts do), opacity and frames. Parts already so are left alone. False: off
    // the map, or state not one of SceneryState's.
    public bool SetSceneryState(string state) { return Entity.Area != null && CoopCopies.SetState(Entity, state); }
}

// A trap in the world, read straight from the game (CoopObject.Trap).
sealed class CoopTrap
{
    readonly ed2 aspect;
    internal CoopTrap(ed2 t) { aspect = t; }
    static readonly FieldInfo DisarmField = typeof(ed2).GetField("d", BindingFlags.Instance | BindingFlags.Public);
    static readonly FieldInfo SpottedBy = typeof(ed2).GetField("a", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
    static readonly FieldInfo DetectField = typeof(ed2).GetField("c", BindingFlags.Instance | BindingFlags.Public);
    HashSet<Guid> Spotted { get { return (HashSet<Guid>)SpottedBy.GetValue(aspect); } }
    // The detection difficulty a character's trap detection score is against.
    public int DetectDifficulty { get { return (int)DetectField.GetValue(aspect); } }
    // The disarm difficulty, as saved.
    public int DisarmDifficulty { get { return (int)DisarmField.GetValue(aspect); } }
    // Shown to the player: the trap's discovered flag.
    public bool IsDiscovered { get { return aspect.j(); } }
    // Has this character spotted it (or laid it).
    public bool KnownTo(Character c) { var e = c == null ? null : c.GameObject as b0b; return e != null && Spotted.Contains(e.qe()); }
    // Marks it spotted by a character, as the game's trap scan does when it succeeds; for the player it is also
    // discovered (shown on the map). False: not a character, or it knew the trap already (and, for the player, it was
    // shown already). As Works' Trap.Reveal.
    public bool Reveal(Character who)
    {
        var c = who == null ? null : who.GameObject as c5x;
        if (c == null || c.GetAspect<amc>() == null) return false;
        bool added = Spotted.Add(c.qe());
        bool shown = who.IsPlayer && !aspect.j() && aspect.a(c, false);
        return added || shown;
    }
}

static class CoopCopies
{
    internal static ModLog Log;
    const string Version = "1";
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    // c5x's own fields (names shared with b0b's methods: read by reflection): d (set on traps), ac, ad (tint),
    // ae (opacity), af, ag.
    static readonly string[] EntityFields = { "d", "ac", "ad", "ae", "af", "ag" };
    static readonly FieldInfo Opacity = typeof(c5x).GetField("ae", Inst);
    // The look's list of sprite records (alv.a).
    static readonly FieldInfo LookParts = typeof(alv).GetField("a", Inst);
    static readonly FieldInfo Frame = typeof(cd0).GetField("b", Inst);
    static readonly MethodInfo AddToArea = typeof(aud).GetMethod("a", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(b0b) }, null);
    static readonly MethodInfo SetAspectAs = typeof(b0b).GetMethod("acz", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(cn7), typeof(Type) }, null);
    // bjp's code list (b; its c and d are a cached bit mask of them, made again when read): a name shared with a method.
    static readonly FieldInfo CodeList = typeof(bjp).GetField("b", Inst);
    static readonly PropertyInfo AspectTable = typeof(b0b).GetProperty("AspectsWithFacade");

    // The current zone (null: none loaded).
    internal static c1a CurrentZone() { var game = bpo.GetService<cnk>(); return game == null ? null : game.aqw(); }

    // Every object of the current zone that isn't a character (walls, floors, props, traps, loot bags...), in one pass.
    internal static List<CoopObject> AllObjects()
    {
        var list = new List<CoopObject>();
        var zone = CurrentZone();
        if (zone == null || zone.Areas == null) return list;
        foreach (var area in zone.Areas)
            if (area != null && area.Entities != null) foreach (var e in area.Entities)
            {
                var c = e as c5x;
                if (c != null && c.GetAspect<amc>() == null) list.Add(new CoopObject(c));
            }
        return list;
    }

    // An object of the current zone by id (any non-character), or null (none, not an id, or no player in a game): as
    // World.ObjectById.
    internal static CoopObject ById(string id)
    {
        Guid g; var p = World.Player; var area = p == null ? null : p.Area;
        if (area == null || !Guid.TryParse(id ?? "", out g)) return null;
        var zone = CurrentZone();
        if (zone == null || zone.Areas == null) return null;
        foreach (var a in zone.Areas) { var e = a == null ? null : a.a(g) as c5x; if (e != null && e.GetAspect<amc>() == null) return new CoopObject(e); }
        return null;
    }

    // Which aspects a copy gets: the look (a sprite, a list of them) and hidden entities / traps.
    static bool Copied(Type t) { return typeof(cd0).IsAssignableFrom(t) || typeof(alv).IsAssignableFrom(t) || typeof(b4h).IsAssignableFrom(t); }

    // --- Snapshot ------------------------------------------------------------------------------------------------
    internal static string Snapshot(c5x e)
    {
        var parts = new List<string>();
        parts.Add(Rec("W", Version, e.qe().ToString(), e.Area.y8(), e.y8() ?? ""));
        parts.Add(Rec("P", Enc(e.Location), Enc(e.Size), Enc(e.IsFloor), Enc(e.IsGround), Enc(e.VisualPriority), Enc(e.Layer), Enc(e.TileFormationModifiers)));
        parts.Add(Rec(new[] { "F" }.Concat(EntityFields.Select(n => n + "=" + Enc(typeof(c5x).GetField(n, Inst).GetValue(e)))).ToArray()));
        var table = AspectTable.GetValue(e) as System.Collections.IDictionary;
        if (table != null)
            foreach (System.Collections.DictionaryEntry kv in table)
            {
                var a = kv.Value as cn7; var key = kv.Key as Type;
                if (a == null || key == null || !Copied(a.GetType())) continue;
                parts.Add(AspectRec("A", key, a));
                var look = a as alv;
                if (look != null) { var list = LookParts.GetValue(look) as List<cd0>; if (list != null) foreach (var part in list) if (part != null) parts.Add(AspectRec("L", part.GetType(), part)); }
            }
        return string.Join("|", parts.ToArray());
    }

    static string AspectRec(string kind, Type key, object a)
    {
        var words = new List<string> { kind, key.FullName, a.GetType().FullName };
        foreach (var f in SimpleFields(a.GetType())) words.Add(f.DeclaringType.Name + "." + f.Name + "=" + Enc(f.GetValue(a)));
        return Rec(words.ToArray());
    }

    // The type's own fields and its bases' up to the game's aspect base: those of simple types, not static, not
    // marked NonSerialized (run-time state such as an animation's clock).
    static readonly Dictionary<Type, List<FieldInfo>> fieldCache = new Dictionary<Type, List<FieldInfo>>();
    static List<FieldInfo> SimpleFields(Type t)
    {
        List<FieldInfo> list;
        lock (fieldCache) if (fieldCache.TryGetValue(t, out list)) return list;
        list = new List<FieldInfo>();
        for (var x = t; x != null && x != typeof(object) && !(x.IsGenericType && x.Namespace != null && x.Namespace.StartsWith("Ouroboros")); x = x.BaseType)
            foreach (var f in x.GetFields(Inst))
                if (!f.IsNotSerialized && !f.IsLiteral && IsSimple(f.FieldType)) list.Add(f);
        lock (fieldCache) fieldCache[t] = list;
        return list;
    }
    static bool IsSimple(Type t)
    {
        var u = Nullable.GetUnderlyingType(t) ?? t;
        return u.IsPrimitive || u.IsEnum || u == typeof(string) || u == typeof(Point) || u == typeof(Vector2) || u == typeof(Vector3) || u == typeof(Color) || u == typeof(bjp);
    }

    // --- Values as text ------------------------------------------------------------------------------------------
    static string Rec(params string[] words) { return string.Join("&", words.Select(w => Uri.EscapeDataString(w ?? "")).ToArray()); }
    static string[] Words(string rec) { return rec.Split('&').Select(Uri.UnescapeDataString).ToArray(); }
    static string N(float v) { return v.ToString("R", CultureInfo.InvariantCulture); }
    static string Enc(object v)
    {
        if (v == null) return "~";
        if (v is bool) return (bool)v ? "1" : "0";
        if (v is float) return N((float)v);
        if (v is double) return ((double)v).ToString("R", CultureInfo.InvariantCulture);
        if (v is Point) { var p = (Point)v; return p.X + "," + p.Y; }
        if (v is Vector2) { var p = (Vector2)v; return N(p.X) + "," + N(p.Y); }
        if (v is Vector3) { var p = (Vector3)v; return N(p.X) + "," + N(p.Y) + "," + N(p.Z); }
        if (v is Color) return ((Color)v).PackedValue.ToString(CultureInfo.InvariantCulture);
        if (v is bjp) return ";" + string.Join(",", ((List<byte>)CodeList.GetValue((bjp)v)).Select(x => x.ToString(CultureInfo.InvariantCulture)).ToArray());     // ';' first: never "" or "~"
        if (v is Enum) return Convert.ToInt64(v, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        return Convert.ToString(v, CultureInfo.InvariantCulture);
    }
    static float F(string s) { return float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }
    static object Dec(string s, Type t)
    {
        if (s == "~") return null;
        var u = Nullable.GetUnderlyingType(t) ?? t;
        if (u == typeof(string)) return s;
        if (u == typeof(bool)) return s == "1";
        if (u == typeof(float)) return F(s);
        if (u == typeof(double)) return double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (u == typeof(Point)) { var p = s.Split(','); return new Point(int.Parse(p[0], CultureInfo.InvariantCulture), int.Parse(p[1], CultureInfo.InvariantCulture)); }
        if (u == typeof(Vector2)) { var p = s.Split(','); return new Vector2(F(p[0]), F(p[1])); }
        if (u == typeof(Vector3)) { var p = s.Split(','); return new Vector3(F(p[0]), F(p[1]), F(p[2])); }
        if (u == typeof(Color)) return new Color { PackedValue = uint.Parse(s, CultureInfo.InvariantCulture) };
        if (u == typeof(bjp)) return new bjp(s.TrimStart(';').Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => byte.Parse(x, CultureInfo.InvariantCulture)));
        if (u.IsEnum) return Enum.ToObject(u, long.Parse(s, CultureInfo.InvariantCulture));
        return Convert.ChangeType(s, u, CultureInfo.InvariantCulture);
    }

    // --- The copy ------------------------------------------------------------------------------------------------
    static Type GameType(string name) { return name == null ? null : typeof(c5x).Assembly.GetType(name); }

    // A passive copy of an object from a Snapshot (taken in another game of the same game and Co-op build), with the
    // original's id, so World.ObjectById finds it by the original's. Put in the area of the current zone the snapshot
    // names, drawn as the original was, blocking what it blocked, hidden until spotted as it was. It does nothing: no
    // triggers (a trap here never goes off), no map actions, no items; it is never saved (taken out around saves) and
    // is gone when the zone is left. An object with that id already in the zone is returned as it is. Null: no game, no
    // such area in the current zone, or a snapshot this build can't read.
    internal static CoopObject SpawnCopy(string snapshot)
    {
        if (string.IsNullOrEmpty(snapshot)) return null;
        var e = Spawn(snapshot);
        return e == null ? null : new CoopObject(e);
    }

    static c5x Spawn(string snapshot)
    {
        try
        {
            var recs = snapshot.Split('|').Select(Words).ToList();
            var head = recs.FirstOrDefault(r => r[0] == "W");
            var place = recs.FirstOrDefault(r => r[0] == "P");
            Guid id;
            if (head == null || place == null || head.Length < 5 || head[1] != Version || !Guid.TryParse(head[2], out id)) { Log.Info("copies: not a snapshot of this build"); return null; }
            var zone = CurrentZone();
            if (zone == null || zone.Areas == null) return null;
            var area = zone.Areas.FirstOrDefault(a => a != null && a.y8() == head[3]);
            if (area == null) { Log.Info("copies: no area " + head[3] + " in this zone"); return null; }
            foreach (var a in zone.Areas) { var had = a == null ? null : a.a(id) as c5x; if (had != null) return had; }
            var e = new c5x();
            e.i(id);
            e.q(head[4]);
            e.Location = (Vector3)Dec(place[1], typeof(Vector3));
            e.Size = (Vector3)Dec(place[2], typeof(Vector3));
            e.IsFloor = place[3] == "1";
            e.IsGround = place[4] == "1";
            e.VisualPriority = int.Parse(place[5], CultureInfo.InvariantCulture);
            e.Layer = int.Parse(place[6], CultureInfo.InvariantCulture);
            e.TileFormationModifiers = (bjp)Dec(place[7], typeof(bjp)) ?? new bjp();
            var fields = recs.FirstOrDefault(r => r[0] == "F");
            if (fields != null) foreach (var w in fields.Skip(1)) SetField(e, typeof(c5x).GetField(w.Substring(0, w.IndexOf('=')), Inst), w.Substring(w.IndexOf('=') + 1));
            alv look = null;
            foreach (var r in recs)
            {
                if (r[0] != "A" && r[0] != "L") continue;
                var t = GameType(r[2]);
                if (t == null || !Copied(t)) { Log.Info("copies: left out " + r[2]); continue; }
                var a = Make(t, e, r);
                if (a == null) continue;
                if (r[0] == "L") { if (look != null) ((List<cd0>)LookParts.GetValue(look)).Add((cd0)a); continue; }
                var key = GameType(r[1]) ?? t;
                SetAspectAs.Invoke(e, new object[] { a, key });
                if (a is alv) look = (alv)a;
            }
            // A trap can be clicked (the game gives a laid trap its usable aspect with k set, c11): without it the copy
            // was no target for the cursor, so a click on a trap the players see was a walk onto its tile, and it wasn't
            // shown through what stands in front as the host's is. The click is an order for the host (DISARM).
            if (e.GetAspect<b4h>() is ed2 && e.GetAspect<bim>() == null) { var usable = new bim(e); typeof(bim).GetField("k", BindingFlags.Instance | BindingFlags.Public).SetValue(usable, true); e.SetAspect(usable); }
            AddToArea.Invoke(area, new object[] { e });
            lock (copies) copies.Add(e);
            return e;
        }
        catch (Exception ex) { Log.Warn("copies: SpawnCopy failed: " + ex.Message); return null; }
    }

    // An aspect of type t for e (its constructor taking the entity), its simple fields set from the record.
    static object Make(Type t, c5x e, string[] r)
    {
        var ctor = t.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(c5x) }, null);
        if (ctor == null) { Log.Info("copies: no way to make " + t.Name); return null; }
        var a = ctor.Invoke(new object[] { e });
        var byName = SimpleFields(t).ToDictionary(f => f.DeclaringType.Name + "." + f.Name);
        foreach (var w in r.Skip(3))
        {
            int eq = w.IndexOf('=');
            FieldInfo f;
            if (eq > 0 && byName.TryGetValue(w.Substring(0, eq), out f)) SetField(a, f, w.Substring(eq + 1));
        }
        return a;
    }
    static void SetField(object o, FieldInfo f, string text)
    {
        if (f == null) return;
        try { f.SetValue(o, Dec(text, f.FieldType)); } catch (Exception ex) { Log.Info("copies: SpawnCopy: " + f.Name + ": " + ex.Message); }
    }

    // --- Never saved, gone with the zone -------------------------------------------------------------------------
    // The copies made (SpawnCopy). One taken off the map (WorldObject.Remove: OBJGONE) or left behind with its zone is
    // dropped from the list the next time the game stores a zone.
    static readonly List<c5x> copies = new List<c5x>();

    // bl1.yp(transition, zone, leaving): the game stores a zone (a save, or leaving it). The copies in it are taken out
    // first (undeployed and removed from their area, as the game does when it stores a zone), as Works does for its
    // placements (Saves.ZoneStoring).
    static void ZoneStoring(c1a __1, out List<KeyValuePair<c5x, aud>> __state)
    {
        __state = null;
        try
        {
            lock (copies)
            {
                copies.RemoveAll(e => e.Area == null);
                if (copies.Count == 0) return;
                foreach (var e in copies.ToList())
                {
                    var area = e.Area;
                    if (area == null || area.Zone != __1) continue;
                    e.an();
                    if (__state == null) __state = new List<KeyValuePair<c5x, aud>>();
                    __state.Add(new KeyValuePair<c5x, aud>(e, area));
                }
            }
            if (__state != null) Log.Info("copies: kept " + __state.Count + " copied object(s) out of the stored zone");
        }
        catch (Exception ex) { Log.Warn("copies: taking copies out of the stored zone: " + ex.Message); }
    }

    // After it (a finalizer: whatever happened): a save puts them back (the zone stays loaded); leaving forgets them.
    static Exception ZoneStored(bool __2, List<KeyValuePair<c5x, aud>> __state, Exception __exception)
    {
        if (__state == null) return __exception;
        try
        {
            if (__2) { lock (copies) foreach (var kv in __state) copies.Remove(kv.Key); return __exception; }
            foreach (var kv in __state)
                try { AddToArea.Invoke(kv.Value, new object[] { kv.Key }); }
                catch (Exception ex) { Log.Warn("copies: putting a copy back failed: " + ex.Message); }
        }
        catch (Exception ex) { Log.Warn("copies: after storing the zone: " + ex.Message); }
        return __exception;
    }

    // A game is loading or starting: the copies belong to the game state being replaced.
    internal static void ForgetAll() { lock (copies) copies.Clear(); }

    internal static void Install(HarmonyLib.Harmony harmony)
    {
        var store = typeof(bl1).GetMethod("yp", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Func<string, HarmonyLib.HarmonyMethod> m = n => new HarmonyLib.HarmonyMethod(typeof(CoopCopies).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
        if (store != null) harmony.Patch(store, prefix: m("ZoneStoring"), finalizer: m("ZoneStored"));
        else Log.Warn("copies: the game's zone store wasn't found: copied objects would be saved with the zone");
    }

    // --- Scenery state -------------------------------------------------------------------------------------------
    // Place|codes|opacity|frames (the single sprite's, then the look's parts', ';' between).
    internal static string State(c5x e)
    {
        var sb = new StringBuilder(64);
        sb.Append(Enc(e.Location)).Append('|').Append(Enc(e.TileFormationModifiers)).Append('|').Append(Enc(Opacity.GetValue(e))).Append('|');
        var one = e.GetAspect<cd0>();
        if (one != null) sb.Append(Enc(Frame.GetValue(one)));
        var look = e.GetAspect<alv>();
        var list = look == null ? null : LookParts.GetValue(look) as List<cd0>;
        if (list != null) foreach (var p in list) sb.Append(';').Append(p == null ? "~" : Enc(Frame.GetValue(p)));
        return sb.ToString();
    }

    internal static bool SetState(c5x e, string state)
    {
        var p = state == null ? null : state.Split('|');
        if (p == null || p.Length != 4) return false;
        try
        {
            var at = (Vector3)Dec(p[0], typeof(Vector3));
            if (at != e.Location) e.Location = at;
            if (Enc(e.TileFormationModifiers) != p[1]) e.TileFormationModifiers = (bjp)Dec(p[1], typeof(bjp)) ?? new bjp();     // the setter tells the tiles (z())
            var opacity = (float?)Dec(p[2], typeof(float?));
            if (!Equals(Opacity.GetValue(e), opacity)) Opacity.SetValue(e, opacity);
            var frames = p[3].Split(';');
            var one = e.GetAspect<cd0>();
            if (one != null && frames[0].Length > 0 && frames[0] != "~") Frame.SetValue(one, Dec(frames[0], typeof(Point)));
            var look = e.GetAspect<alv>();
            var list = look == null ? null : LookParts.GetValue(look) as List<cd0>;
            if (list != null) for (int i = 0; i < list.Count && i + 1 < frames.Length; i++) if (list[i] != null && frames[i + 1] != "~") Frame.SetValue(list[i], Dec(frames[i + 1], typeof(Point)));
            return true;
        }
        catch (Exception ex) { Log.Info("copies: SetSceneryState: " + ex.Message); return false; }
    }
}
