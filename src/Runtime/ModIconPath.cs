// A mod's logo for the Mods screen: which file it is (mod.json "icon", else icon.png in the mod's folder, Thunderstore's
// own convention) and whether a file is a PNG small enough to load. Drawing it is ModIcons (ModManager.cs). No game or
// FNA here (tests/Works.Tests runs it).
using System;
using System.IO;

namespace UnderRailWorks.Internal
{
    static class ModIconPath
    {
        // The file every mod may have without naming it: Thunderstore's package icon (256 x 256 PNG).
        internal const string Default = "icon.png";
        // Larger than this (bytes, or pixels on a side) isn't loaded: a logo is drawn at a few dozen pixels.
        internal const long MaxBytes = 4 * 1024 * 1024;
        internal const int MaxSide = 2048;

        // The mod's logo file (full path), or null for none (the Works logo is shown). iconKey: mod.json "icon" (null:
        // not given), a path relative to the folder with / or \. problem: why the key wasn't used (outside the folder,
        // absolute, no such file), null when nothing is wrong; icon.png is then still tried. A mod switched off in a
        // mod manager has its files renamed *.old (r2modman): icon.png.old counts too.
        internal static string Resolve(string folder, string iconKey, out string problem)
        {
            problem = null;
            if (string.IsNullOrEmpty(folder)) return null;
            if (!string.IsNullOrWhiteSpace(iconKey))
            {
                var key = iconKey.Trim().Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
                string full = null;
                if (Path.IsPathRooted(key) || key.IndexOf(':') >= 0) problem = "icon \"" + iconKey + "\" isn't a path inside the mod's folder";
                else
                {
                    try
                    {
                        var root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                        full = Path.GetFullPath(Path.Combine(folder, key));
                        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) { problem = "icon \"" + iconKey + "\" is outside the mod's folder"; full = null; }
                    }
                    catch (Exception ex) { problem = "icon \"" + iconKey + "\": " + ex.Message; full = null; }
                }
                if (full != null)
                {
                    var found = Existing(full);
                    if (found != null) return found;
                    problem = "icon \"" + iconKey + "\": no such file";
                }
            }
            return Existing(Path.Combine(folder, Default));
        }

        static string Existing(string path)
        {
            if (File.Exists(path)) return path;
            if (File.Exists(path + ".old")) return path + ".old";
            return null;
        }

        // Width and height from a PNG's header (its first 24 bytes), or false when it isn't a PNG.
        internal static bool PngSize(byte[] head, out int width, out int height)
        {
            width = height = 0;
            byte[] sig = { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (head == null || head.Length < 24) return false;
            for (int i = 0; i < 8; i++) if (head[i] != sig[i]) return false;
            if (head[12] != 'I' || head[13] != 'H' || head[14] != 'D' || head[15] != 'R') return false;
            width = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
            height = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
            return width > 0 && height > 0;
        }

        // Null when the file can be loaded as a logo, else why not (for the log): not a PNG, too large, empty.
        internal static string Check(string path, out int width, out int height)
        {
            width = height = 0;
            try
            {
                var info = new FileInfo(path);
                if (info.Length == 0) return "the file is empty";
                if (info.Length > MaxBytes) return "the file is " + info.Length / 1024 + " KB (at most " + MaxBytes / 1024 + " KB)";
                var head = new byte[24];
                int read;
                using (var s = File.OpenRead(path)) read = s.Read(head, 0, head.Length);
                if (read < head.Length || !PngSize(head, out width, out height)) return "not a PNG picture";
                if (width > MaxSide || height > MaxSide) return width + " x " + height + " pixels (at most " + MaxSide + " on a side; 256 x 256 is the usual size)";
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
