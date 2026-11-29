// UnderRailWorks: where Works' own files are (its DLLs, FNA's natives in x64\, the name map, Harmony, the Steam helper),
// as opposed to the game's folder (AppDomain.BaseDirectory: data\, the game's own files, UnderRailWorks.ini and .log).
// The same folder for a normal install; a mod manager can keep Works elsewhere (its profile) and start the game with
// --works-root <folder>: the start files (src/Start) then run that folder's launcher, which tells Works here.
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
        internal static bool Separate { get { return !string.Equals(Path.GetFullPath(Folder).TrimEnd('\\', '/'), Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); } }
    }
}
