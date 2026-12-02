// UnderRailWorks: what exists in the game's data, and what the player has studied.
//   Items.All()                       every item path (game data, then mods' items), e.g. "oddities\abominationbrain"
//   Progression.StudiedOddities       oddity item code -> times studied (the Oddities window's numbers)
//   World.Blueprints                  every entity blueprint path (for World.Spawn / placements)
//   someone.Blueprint                 a character's blueprint (Works' placement, the game's record, else a guess by name)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{
    static class DataFiles
    {
        // Paths under data\<dir> without the extension, backslashes, sorted.
        internal static List<string> Under(string dir, string ext)
        {
            var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", dir);
            if (!Directory.Exists(root)) return new List<string>();
            return Directory.GetFiles(root, "*" + ext, SearchOption.AllDirectories)
                .Select(f => f.Substring(root.Length + 1, f.Length - root.Length - 1 - ext.Length).Replace('/', '\\'))
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    public static partial class Items
    {
        static List<string> paths;
        internal static List<string> GamePaths { get { return paths ?? (paths = DataFiles.Under(Path.Combine("rules", "items"), ".item")); } }
    }

    // Levelling: XP gains, XP needed and points per level (changeable by mods), the level cap and studied oddities.
    public static partial class Progression
    {
        static readonly FieldInfo StudiedField = typeof(e3q).GetField("h", BindingFlags.Instance | BindingFlags.NonPublic) ?? typeof(e3q).GetField("m_h", BindingFlags.Instance | BindingFlags.NonPublic);
        // The oddities the player has studied (item code -> times), as the Oddities window counts them. Empty without a game.
        public static IDictionary<string, int> StudiedOddities
        {
            get
            {
                var p = World.Player == null ? null : World.Player.PlayerData;
                var d = p == null || StudiedField == null ? null : StudiedField.GetValue(p) as Dictionary<string, int>;
                return d == null ? new Dictionary<string, int>() : new Dictionary<string, int>(d, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    // The game world for mods: the player, the current zone's characters, containers and doors, blueprints and
    // spawning.
    public static partial class World
    {
        static List<string> blueprints;
        // Every entity blueprint (creatures, objects...) as World.Spawn and placements take them.
        public static IList<string> Blueprints { get { return (blueprints ?? (blueprints = DataFiles.Under(Path.Combine("meta", "playfield", "blueprints", "locale"), ".upeb"))).ToList(); } }     // a copy

        // A creature blueprint whose file name is the character's name (letters and digits, any case: "Ironhead
        // Gunner" -> ...\ironheadgunner). Entities don't keep their blueprint, so this is a guess; null if none matches.
        internal static string BlueprintFor(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var key = new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            return Blueprints.Where(b => b.StartsWith("creatures", StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault(b => string.Equals(Path.GetFileName(b), key, StringComparison.OrdinalIgnoreCase));
        }
    }

    // A character in the world (the player, NPCs, creatures): its stats, feats, bag, gear, status effects and actions.
    // Members that read its character data (Level, Health, Skill...) throw InvalidOperationException for a placed
    // object that isn't a character (HasStats false).
    public sealed partial class Character
    {
        // Its blueprint path, as UnderRailWorks-content.txt lists blueprints ("creatures\\rathound": lower case, without
        // the game's "locale\\"; World.Spawn takes it): for a character Works spawned or placed from a blueprint path,
        // that one; else the one the game recorded when it made the character (it does for every creature blueprint,
        // and keeps it in the save); else a guess, the creature blueprint whose file name matches its name. Null: none.
        // Content packs' "character" filters use only the first two, never the guess (docs/ContentPacks.md, "Picking
        // lines and characters").
        public string Blueprint { get { return KnownBlueprint ?? World.BlueprintFor(Name); } }
    }
}
