// UnderRailWorks: map markers from mods (quest targets, notes, caches): a place in a zone with a label and a colour,
// kept per save in the mod's save data (never in the game's files). Map mods (the Minimap) draw Markers.Here.
//   Markers.Add(this, "cache", "LU-SouthGateStation-N", 12, 30, "Hidden cache", Color.Gold);
//   Markers.Remove(this, "cache");
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    // A mod's map marker: a place in a zone with a label and a colour.
    public sealed class MapMarker
    { internal MapMarker() { }
        // The id of the mod whose marker it is.
        public string Mod { get; internal set; }
        // Its id within that mod (Markers.Add / Remove).
        public string Id { get; internal set; }
        // The zone it is in (as World.ZoneId shows it).
        public string Zone { get; internal set; }
        // The area it is in (Area.Name); null: any area of the zone (shown in whichever the player is in).
        public string Area { get; internal set; }
        // Its tile, across (map units).
        public int X { get; internal set; }
        // Its tile, down (map units).
        public int Y { get; internal set; }
        // The text a map shows for it.
        public string Label { get; internal set; }
        // The colour a map draws it in.
        public Color Color { get; internal set; }
    }

    // Map markers from mods (quest targets, notes, caches), kept per save; map mods draw Markers.Here.
    public static class Markers
    {
        const string Key = "works_markers";
        // Adds (or moves) the mod's marker id, kept in the mod's save data for this game. colour: null = a light blue;
        // area: null = any area of the zone. Raises Changed.
        public static void Add(WorksMod mod, string id, string zone, int x, int y, string label, Color? colour = null, string area = null)
        {
            var list = Raw(mod);
            list.RemoveAll(o => Field(o, "id") == id);
            var c = colour ?? new Color(110, 190, 255);
            list.Add(new Dictionary<string, object> { { "id", id }, { "zone", zone }, { "area", area }, { "x", x }, { "y", y }, { "label", label }, { "colour", c.R + "," + c.G + "," + c.B } });
            SaveData.Of(mod).Set(Key, list.Cast<object>().ToList());
            Raise();
        }
        // Removes the mod's marker id (nothing if it has none by that id). Raises Changed when one went.
        public static void Remove(WorksMod mod, string id)
        {
            var list = Raw(mod);
            if (list.RemoveAll(o => Field(o, "id") == id) == 0) return;
            SaveData.Of(mod).Set(Key, list.Cast<object>().ToList());
            Raise();
        }
        // The mod's own markers in this game.
        public static IList<MapMarker> Of(WorksMod mod) { return Raw(mod).Select(o => Read(mod.Id, o)).Where(m => m != null).ToList(); }
        // Every loaded mod's markers in this game.
        public static IList<MapMarker> All
        {
            get { return ModLoader.Mods.Where(m => m.Loaded && m.Instance != null).SelectMany(m => Of(m.Instance)).ToList(); }
        }
        // The markers in the current zone (and the player's area, for markers that name one).
        public static IList<MapMarker> Here
        {
            get
            {
                var zone = World.ZoneId; var p = World.Player; var area = p == null || p.Area == null ? null : p.Area.Name;
                return All.Where(m => string.Equals(m.Zone, zone, StringComparison.OrdinalIgnoreCase) && (m.Area == null || string.Equals(m.Area, area, StringComparison.OrdinalIgnoreCase))).ToList();
            }
        }
        // After a mod added or removed one, and after a load (the loaded game's markers).
        public static readonly Hook<Action> Changed = new Hook<Action>("MarkersChanged");
        internal static void Raise() { if (Changed.Any) Changed.Run(h => h()); }

        static List<Dictionary<string, object>> Raw(WorksMod mod)
        {
            // As stored this session (a list of dictionaries) or as read back from the save's JSON (List<object>).
            var v = SaveData.Of(mod).Get<object>(Key, null) as System.Collections.IEnumerable;
            return v == null ? new List<Dictionary<string, object>>() : v.OfType<Dictionary<string, object>>().ToList();
        }
        static string Field(Dictionary<string, object> o, string k) { object v; return o.TryGetValue(k, out v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : null; }
        static MapMarker Read(string mod, Dictionary<string, object> o)
        {
            try
            {
                var rgb = (Field(o, "colour") ?? "110,190,255").Split(',').Select(int.Parse).ToArray();
                return new MapMarker { Mod = mod, Id = Field(o, "id"), Zone = Field(o, "zone"), Area = Field(o, "area"), X = Convert.ToInt32(o["x"]), Y = Convert.ToInt32(o["y"]),
                    Label = Field(o, "label"), Color = new Color(rgb[0], rgb[1], rgb[2]) };
            }
            catch { return null; }
        }
    }
}
