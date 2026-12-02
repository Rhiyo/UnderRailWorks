// UnderRailWorks: zones of mods' own on the game's world map. The game knows a zone only through its world map
// (data\Maps\World\SouthUnderrail.world: a locale per zone, by id); travelling to a zone it doesn't list fails
// ("Zone transition failed."). Every mod's data\Maps\World\*.world (except SouthUnderrail.world, which the data overlay
// already replaces whole) is merged in when the game loads the map: a locale with the id of one already there replaces
// it, so a later mod in the load order wins (files laid in with DataOverlay.Add count too). Read once, when the game starts or loads (d6f.q), as the game reads its own.
// Campaigns made with klowd92's campaign editor bring their zones in such a file (Maps\World\campaign.world).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnderRailWorks.Internal
{
static class ModWorldMap
{
    internal static void Install(HarmonyLib.Harmony harmony)
    {
        var load = typeof(cnk).Assembly.GetType("d6f", true).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Single(m => m.ReturnType == typeof(dse) && m.GetParameters().Length == 0);
        harmony.Patch(load, postfix: new HarmonyLib.HarmonyMethod(typeof(ModWorldMap).GetMethod("Loaded", BindingFlags.Static | BindingFlags.NonPublic)));
    }

    // Zones a mod's world map added (not one of the game's own locales): zone id -> the mod whose file added it last
    // (Zones.OwnerOf). Replaced whole at each load of the map.
    internal static Dictionary<string, string> AddedBy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    // dse._Localities (List<bfc>), field m_a / a by type.
    static readonly FieldInfo List = typeof(dse).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single(f => f.FieldType == typeof(List<bfc>));

    static void Loaded(dse __result)
    { try {
        if (__result == null) return;
        var locales = (List<bfc>)List.GetValue(__result);
        int added = 0, replaced = 0;
        var game = new HashSet<string>(locales.Where(x => x != null && x.Id != null).Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
        var addedBy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Every mod's *.world file under data\Maps\World (a data folder's or DataOverlay.Add's), in load order.
        foreach (var e in DataOverlayFiles.AllUnder("Maps\\World", ".world"))
        {
            string mod = e[0], file = e[2];
            if (string.Equals(Path.GetFileName(e[1]), "SouthUnderrail.world", StringComparison.OrdinalIgnoreCase)) continue;
            dse map;
            try { map = eoq.DeserializeFromBinaryFileCompressed<dse>(file, dds.a(), tryToRetrieveDataModelVersion: true); }
            catch (Exception ex) { Log.Warn("world map: " + mod + ": " + Path.GetFileName(file) + " unreadable: " + ex.Message); continue; }
            if (map == null) continue;
            foreach (var l in (List<bfc>)List.GetValue(map))
            {
                if (l == null || l.Id == null) continue;
                int at = locales.FindIndex(x => x != null && string.Equals(x.Id, l.Id, StringComparison.OrdinalIgnoreCase));
                if (at >= 0) { locales[at] = l; replaced++; } else { locales.Add(l); added++; }
                if (!game.Contains(l.Id)) addedBy[l.Id] = mod;
            }
            Log.Write("world map: " + mod + ": " + Path.GetFileName(e[1]));
        }
        AddedBy = addedBy;
        if (added + replaced > 0) Log.Write("world map: " + added + " zone(s) added, " + replaced + " replaced by mods");
    } catch (Exception ex_) { PatchGuard.Failed("ModWorldMap.Loaded", ex_); }
    }
}
}
