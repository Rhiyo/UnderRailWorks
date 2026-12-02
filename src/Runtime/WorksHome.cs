// UnderRailWorks: where Works' own files are (its DLLs, FNA's natives in x64\, the name map, Harmony, the Steam helper)
// and what it writes (UnderRailWorks.ini, the logs, config\ with the mods' settings, the cache), as opposed to the game's
// folder (AppDomain.BaseDirectory: data\, the game's own files, Mods\). Normally <game>\UnderRailWorks; a mod manager
// keeps it in its profile and starts the game with --works-root <folder>. The start files (src/Start) run that folder's
// launcher, which tells Works here (UNDERRAILWORKS_HOME).
using System;
using System.IO;

namespace UnderRailWorks.Internal
{
    static class WorksHome
    {
        internal static readonly string Folder = Pick();
        static string Pick()
        {
            var home = Environment.GetEnvironmentVariable("UNDERRAILWORKS_HOME");
            return string.IsNullOrEmpty(home) || !Directory.Exists(home) ? AppDomain.CurrentDomain.BaseDirectory : home;
        }
        internal static string File(string name) { return Path.Combine(Folder, name); }
        // The game folder's own UnderRailWorks folder (not a mod manager's profile).
        internal static bool InGameFolder { get { return string.Equals(Path.GetFullPath(Folder).TrimEnd('\\', '/'), Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UnderRailWorks")).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); } }
        internal static bool Separate { get { return !string.Equals(Path.GetFullPath(Folder).TrimEnd('\\', '/'), Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); } }
    }
}
