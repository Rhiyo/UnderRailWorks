// The game builds this Works was made and checked for, and whether the launcher may build the patched game for the
// player's underrail.exe (REPORT.md 9.1). Pure logic (no Cecil, no game): tests/Works.Tests covers it.
//   a known build (the exe's MD5 in Known): patched
//   an unknown exe whose own version (the one the main menu shows, read from the exe) is one Works supports, e.g. the
//     same game version from another store (GOG's exe may differ from Steam's): patched too, with a note; the name
//     check (GameRefs) and the patch points' Expect counts are what catch a real difference
//   anything else: refused, with the version found and the ones supported ("a Works update is needed")
using System;
using System.Collections.Generic;
using System.Linq;

static class GameBuilds
{
    // Exe MD5 (upper-case hex) -> the game build, as the player knows it. Add a line when a new game build is checked
    // (the works-game-update skill); release.sh checks the Steam copy's against it.
    internal static readonly Dictionary<string, string> Known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "0046FD2C81955DFF092F2CF00D1F60F8", "UnderRail 1.3.1.2 (Steam build 21973456, Feb 2026)" },
    };
    // The game versions (as the main menu shows them) this Works is made for.
    internal static readonly string[] Versions = { "1.3.1.2" };

    // The verdict for an exe: Ok (with a note for the launcher's log when it isn't a known build), or why not.
    internal sealed class Verdict
    {
        internal bool Ok;
        internal string Note;
        internal string Why;
    }

    // md5: the exe's MD5 (hex); version: the version read from it (null: not found). known / versions: the lists
    // above (tests pass their own).
    internal static Verdict Decide(string md5, string version, IDictionary<string, string> known, IList<string> versions)
    {
        string build;
        if (md5 != null && known.TryGetValue(md5, out build)) return new Verdict { Ok = true, Note = "game: " + build };
        if (version != null && versions.Contains(version))
            return new Verdict { Ok = true, Note = "game: UnderRail " + version + ", a build not in Works' list (md5 " + md5 + "): patched, as its version is supported; every name Works uses was checked" };
        return new Verdict { Ok = false, Why = "UnderRail " + (version ?? "of an unknown version") + " (md5 " + md5 + "); this Works supports " + string.Join(", ", versions.ToArray()) };
    }
    internal static Verdict Decide(string md5, string version) { return Decide(md5, version, Known, Versions); }
}
