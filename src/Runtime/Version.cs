using UnderRailWorks;
using UnderRailWorks.Internal;
// UnderRailWorks' version (docs/Versioning.md): one number, major.minor.patch. The patching (src/Installer) writes the
// version of the UnderRailWorks.dll it builds against into the patched game, and FixStartup.Run compares the two at
// launch, so a patched game and a DLL from different builds are caught. Internal: mods read it as WorksApi.Version
// (the patching and the tools read Value from the DLL's metadata, which internal doesn't hide).
static partial class FixVersion
{
    // The last release's number ("0.0.0": nothing released yet). release.sh sets it and commits it with the release (its
    // tag, v<Release>, is on that commit). build.sh makes this build's version from it (build/gen/BuildVersion.cs:
    // Value and Dev): this number on the release's tag, else the next release's with "-dev.<commits since the tag>"
    // and "+g<commit>" (0.0.2-dev.14+g638ab07).
    internal const string Release = "0.0.0";
    // The game version this Works was made and checked for (release.sh checks it against the game exe).
    internal const string ForGame = "1.3.1.2";
    // The version as Works shows it: "0.0.2", or "0.0.2-dev.14+g638ab07 (dev build)".
    internal static string Shown { get { return Value + (Dev ? " (dev build)" : ""); } }
    // This build's version, parsed (for comparing with mods' "works" and the update check).
    internal static WorksVersion Parsed { get { return WorksVersion.Parse(Value); } }
}
