// UnderRailWorks: copies of map objects in another game (WorldObject.Snapshot, World.SpawnCopy) and the scenery state
// the game's map scripts change in place (WorldObject.SceneryState). For a co-op joiner's copy of the host's world: a
// trap laid on the host, or scenery a script added there, exists only in the host's game, and packing the entity with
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
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;

namespace UnderRailWorks.Internal
{
    static class ObjectCopies
    {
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

        internal static c5x Spawn(string snapshot)
        {
            try
            {
                var recs = snapshot.Split('|').Select(Words).ToList();
                var head = recs.FirstOrDefault(r => r[0] == "W");
                var place = recs.FirstOrDefault(r => r[0] == "P");
                Guid id;
                if (head == null || place == null || head.Length < 5 || head[1] != Version || !Guid.TryParse(head[2], out id)) { Log.Write("world: SpawnCopy: not a snapshot of this build"); return null; }
                var zone = Areas.CurrentZone();
                if (zone == null || zone.Areas == null) return null;
                var area = zone.Areas.FirstOrDefault(a => a != null && a.y8() == head[3]);
                if (area == null) { Log.Write("world: SpawnCopy: no area " + head[3] + " in this zone"); return null; }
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
                    if (t == null || !Copied(t)) { Log.Write("world: SpawnCopy: left out " + r[2]); continue; }
                    var a = Make(t, e, r);
                    if (a == null) continue;
                    if (r[0] == "L") { if (look != null) ((List<cd0>)LookParts.GetValue(look)).Add((cd0)a); continue; }
                    var key = GameType(r[1]) ?? t;
                    SetAspectAs.Invoke(e, new object[] { a, key });
                    if (a is alv) look = (alv)a;
                }
                AddToArea.Invoke(area, new object[] { e });
                World.AdoptObject(e);
                return e;
            }
            catch (Exception ex) { Log.Warn("world: SpawnCopy failed: " + ex.Message); return null; }
        }

        // An aspect of type t for e (its constructor taking the entity), its simple fields set from the record.
        static object Make(Type t, c5x e, string[] r)
        {
            var ctor = t.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(c5x) }, null);
            if (ctor == null) { Log.Write("world: SpawnCopy: no way to make " + t.Name); return null; }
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
            try { f.SetValue(o, Dec(text, f.FieldType)); } catch (Exception ex) { Log.Write("world: SpawnCopy: " + f.Name + ": " + ex.Message); }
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
            catch (Exception ex) { Log.Write("world: SetSceneryState: " + ex.Message); return false; }
        }
    }
}
