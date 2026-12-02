// Test mod (tools/smoketest/modzone.sh): adds the zone modzone.mz_zone with Zones.Add. Its map is a copy of the game's wa-shop
// (data\Maps\mz_zone.uz + mz_zone_L1.uzl: the mod's files keep its own id), put into the test copy by the script: game files, never committed. A save
// made inside it records this mod as the zone's owner (UnderRailWorks.json "zone"), and the Load Game screen warns
// when the mod isn't running.
using UnderRailWorks;

namespace ModZone
{
    public sealed class ModZoneMod : WorksMod
    {
        public override void Load()
        {
            Zones.Add(this, "mz_zone", "Test Hollow", "wa-shop");
        }
    }
}
