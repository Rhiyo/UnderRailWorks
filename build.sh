#!/usr/bin/env bash
# Builds UnderRailWorks into dist/UnderRailWorks/, laid out as it goes into the game folder (the release zip's layout):
#   underrail.exe.config, UnderRailWorks.Start.dll, mscoree.dll   the start files (src/Start), beside underrail.exe
#   UnderRailWorks/                everything else of Works':
#     UnderRailWorks.dll             the runtime (engine fixes, mod loader, API), loaded by the patched game
#     UnderRailLauncher.*, dotnet/   the .NET 10 launcher (the start files run it) and the Windows .NET 10 runtime
#     FNA.dll, x64/, NVorbis.dll, UnderrailSteamHost.exe, 0Harmony.dll   the 64-bit game's libraries and the Steam helper
#     UnderRailWorks-names.tsv       the game name map (GameCode)
#     UnderRailWorks-Patcher.exe     Windows patcher (.NET Framework 4) + Mono.Cecil.dll
#     underrailworks-patcher, linux/ Linux patcher (single binary with the Mono runtime bundled)
#   (no Mods: each released mod is built into dist/mods/<name>/ and released on its own, release-mod.sh)
# ./build.sh install   also installs into the local Steam copy (with the patcher).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
git -C "$HERE" ls-files --error-unmatch .env >/dev/null 2>&1 && { echo "build.sh: .env is tracked by git: it holds this machine's paths and must never be committed (git rm --cached .env)" >&2; exit 1; }
. "$HERE/tools/env.sh"     # GAME, CECIL, DOTNET, NETFX_API: this machine's paths (tools/env.sh: the repo's .env, else the defaults)
OUT="$HERE/dist/UnderRailWorks"     # the game folder's view: the start files, and W
W="$OUT/UnderRailWorks"             # Works' folder (<game>\UnderRailWorks)
# .NET Framework 4.8's reference assemblies: what runs on .NET Framework (the start file, the Windows patcher, the Steam
# helper) is compiled against them, not Mono's class libraries (which have members .NET Framework lacks, e.g.
# String.Split(char, StringSplitOptions): "Method not found" on Windows). check-release.sh checks the result (RefCheck).
API="$NETFX_API"
NETFX=(-nostdlib -r:"$API/mscorlib.dll" -r:"$API/System.dll" -r:"$API/System.Core.dll")
rm -rf "$HERE/dist" && mkdir -p "$W" "$HERE/build"

# This build's version (docs/Versioning.md): src/Runtime/Version.cs holds the last release's number (0.0.0: none yet).
# On that release's tag (v<number>), or for release.sh (WORKS_RELEASE=1, which has just set the number), the build is that
# release. Anything else is a dev build of the next release: <next>-dev.<commits since the tag>+g<commit>; with no tag
# yet (nothing released), the commits are counted from the first one. Written into build/gen/BuildVersion.cs:
# FixVersion.Value (what Works shows, logs and the patcher checks), AssemblyVersion (numbers only: 0.0.2.0) and
# AssemblyInformationalVersion (the full string).
LAST="$(grep -oP 'const string Release = "\K[^"]+' "$HERE/src/Runtime/Version.cs")"
if [ -n "${WORKS_RELEASE:-}" ] || [ "$(git -C "$HERE" tag --points-at HEAD 2>/dev/null | grep -cx "v$LAST")" = 1 ]; then
    WORKS_VERSION="$LAST"; WORKS_DEV=false
else
    IFS=. read -r VMAJ VMIN VPAT <<<"$LAST"; NEXT="$VMAJ.$VMIN.$((VPAT + 1))"
    if git -C "$HERE" rev-parse -q --verify "refs/tags/v$LAST" >/dev/null; then COUNT="$(git -C "$HERE" rev-list --count "v$LAST..HEAD")"
    else COUNT="$(git -C "$HERE" rev-list --count HEAD 2>/dev/null || echo 0)"; fi
    WORKS_VERSION="$NEXT-dev.$COUNT+g$(git -C "$HERE" rev-parse --short=7 HEAD 2>/dev/null || echo unknown)"; WORKS_DEV=true
fi
WORKS_NUMBERS="${WORKS_VERSION%%[-+]*}"
mkdir -p "$HERE/build/gen"
cat > "$HERE/build/gen/BuildVersion.cs" <<CS
// Written by build.sh (src/Runtime/Version.cs, docs/Versioning.md).
[assembly: System.Reflection.AssemblyVersion("$WORKS_NUMBERS.0")]
[assembly: System.Reflection.AssemblyFileVersion("$WORKS_NUMBERS.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("$WORKS_VERSION")]
public static partial class FixVersion
{
    // This build's version: "0.0.2" (a release) or "0.0.2-dev.14+g638ab07" (a dev build).
    public const string Value = "$WORKS_VERSION";
    // True for a dev build (shown as "(dev build)" wherever the version is).
    internal static readonly bool Dev = $WORKS_DEV;
}
CS
# The same version on Works' other programs (the patcher, the Steam helper; the launcher gets it from dotnet publish
# below): their file properties and AssemblyInformationalVersion name the Works they came with.
cat > "$HERE/build/gen/BuildInfo.cs" <<CS
// Written by build.sh: this build's version on Works' programs other than UnderRailWorks.dll (BuildVersion.cs).
[assembly: System.Reflection.AssemblyVersion("$WORKS_NUMBERS.0")]
[assembly: System.Reflection.AssemblyFileVersion("$WORKS_NUMBERS.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("$WORKS_VERSION")]
[assembly: System.Reflection.AssemblyProduct("UnderRailWorks")]
CS
echo "UnderRailWorks $WORKS_VERSION$([ "$WORKS_DEV" = true ] && echo ' (dev build)')"
# The unit tests (tests/Works.Tests: Works' pure logic, such as comparing versions; xunit, dotnet test).
if ! DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 "$DOTNET" test "$HERE/tests/Works.Tests" --nologo >"$HERE/build/unit-tests.txt" 2>&1; then
    cat "$HERE/build/unit-tests.txt" >&2; echo "build.sh: the unit tests failed (above)" >&2; exit 1
fi
grep -E '^(Passed|Failed)!' "$HERE/build/unit-tests.txt" || true

# Compile the runtime against the stock game exe (the backup when the local copy is already patched).
REF="$GAME/underrail.exe"
[ -f "$GAME/underrail.exe.backup" ] && REF="$GAME/underrail.exe.backup"
# Our FNA (tools/fetch-fna.sh fills lib/fna once): the game runs on it, and Works and mods compile against it.
[ -f "$HERE/lib/fna/FNA.dll" ] || "$HERE/tools/fetch-fna.sh"
FNA="$HERE/lib/fna/FNA.dll"
# NVorbis 0.8.6 (Ms-PL, no dependencies): the Ogg Vorbis decoder for 64-bit music (Music.cs). Fetched from NuGet
# once and checked against a known hash, so the repo needn't hold a binary.
NVORBIS="$HERE/lib/NVorbis.dll"
NVORBIS_SHA=dd049b810f39240a5405ff9eda8525c6b74065f1a032a1fb8350762bd1be9c3b
if [ ! -f "$NVORBIS" ]; then
    mkdir -p "$HERE/lib" "$HERE/build/nvorbis"
    curl -fsSL https://www.nuget.org/api/v2/package/NVorbis/0.8.6 -o "$HERE/build/nvorbis/pkg.zip"
    unzip -qo "$HERE/build/nvorbis/pkg.zip" lib/net35/NVorbis.dll -d "$HERE/build/nvorbis"
    cp "$HERE/build/nvorbis/lib/net35/NVorbis.dll" "$NVORBIS"
fi
echo "$NVORBIS_SHA  $NVORBIS" | sha256sum -c --quiet - || { echo "NVorbis.dll doesn't match the expected hash" >&2; rm -f "$NVORBIS"; exit 1; }
# Mono.Cecil 0.11.1 (MIT): the official build from NuGet (lib/net40), never a distribution's: Mono's GAC build of the
# same version uses members Microsoft's .NET Framework lacks (Array.Reverse<T>: MissingMethodException in the Windows
# patcher, Dec 2026) and has another public key token, so everything that uses Cecil (the patchers, Works, mods'
# preloader patchers, the build's tools) is compiled against this file and it is the one shipped. Same fetch as NVorbis;
# the package and the DLL are both checked. CECIL (tools/env.sh) is lib/cecil/Mono.Cecil.dll unless .env says otherwise.
CECIL_PKG_SHA=27cfa8380fda2488ade279a167736e809291ba91e9f52822bd1654bcc1cffa30
CECIL_SHA=5b39caf5c7e489336a1c9585cfa89adfa12682887b799cc3e21e10ce9484e57d
if [ ! -f "$CECIL" ]; then
    [ "$CECIL" = "$HERE/lib/cecil/Mono.Cecil.dll" ] || { echo "build.sh: CECIL ($CECIL) doesn't exist (unset it in .env: the build fetches Mono.Cecil into lib/cecil)" >&2; exit 1; }
    mkdir -p "$HERE/lib/cecil" "$HERE/build/cecil"
    curl -fsSL https://www.nuget.org/api/v2/package/Mono.Cecil/0.11.1 -o "$HERE/build/cecil/pkg.zip"
    echo "$CECIL_PKG_SHA  $HERE/build/cecil/pkg.zip" | sha256sum -c --quiet - || { echo "The Mono.Cecil 0.11.1 package doesn't match the expected hash" >&2; exit 1; }
    unzip -qo "$HERE/build/cecil/pkg.zip" lib/net40/Mono.Cecil.dll -d "$HERE/build/cecil"
    cp "$HERE/build/cecil/lib/net40/Mono.Cecil.dll" "$CECIL"
fi
echo "$CECIL_SHA  $CECIL" | sha256sum -c --quiet - || { echo "build.sh: $CECIL isn't the official Mono.Cecil 0.11.1 (lib/net40 of the NuGet package): a distribution's build fails on Windows. Delete it (or unset CECIL in .env) and build again" >&2; exit 1; }
# Harmony 2.4.3 (MIT): runtime method patching for mods (ModLoader.cs, CoreCompat.cs). Its .NET Framework build to
# compile against, its .NET 10 build to ship. Same fetch as NVorbis.
HARMONY_PKG="$HERE/lib/harmony-2.4.3.nupkg"
HARMONY_SHA=f07af11a0d62447e7e1b6e3fcf1e28fc75d9f8d1abf2d6ee79aabcdc4db43e88
if [ ! -f "$HARMONY_PKG" ]; then
    mkdir -p "$HERE/lib"
    curl -fsSL https://www.nuget.org/api/v2/package/Lib.Harmony/2.4.3 -o "$HARMONY_PKG"
fi
echo "$HARMONY_SHA  $HARMONY_PKG" | sha256sum -c --quiet - || { echo "Lib.Harmony 2.4.3 doesn't match the expected hash" >&2; rm -f "$HARMONY_PKG"; exit 1; }
mkdir -p "$HERE/build/harmony"
unzip -qo "$HARMONY_PKG" lib/net452/0Harmony.dll lib/net10.0/0Harmony.dll -d "$HERE/build/harmony"
HARMONY="$HERE/build/harmony/lib/net452/0Harmony.dll"
# A reference copy of the game exe with its XNA references pointed at FNA (src/Build/Retarget.cs): Works and mods
# compile against it and FNA.dll directly, as the game runs.
GAMEREF="$HERE/build/ref/underrail.exe"
mcs -nologo -out:"$HERE/build/Retarget.exe" -r:"$CECIL" -r:System.Core.dll "$HERE/src/Build/Retarget.cs"
MONO_PATH="$(dirname "$CECIL")" mono "$HERE/build/Retarget.exe" "$REF" "$FNA" "$GAMEREF" >/dev/null
# The runtime (assembly UnderRailWorks), straight into dist.
WORKS="$W/UnderRailWorks.dll"
mcs -nologo -optimize+ -target:library -out:"$WORKS" -r:"$GAMEREF" -r:"$FNA" -r:"$NVORBIS" -r:"$HARMONY" -r:"$CECIL" -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Configuration.dll "$HERE"/src/Runtime/*.cs "$HERE/build/gen/BuildVersion.cs"
# The stable API (docs/Versioning.md: only members marked [Stable]; everything else is experimental) against the last
# release's (api/UnderRailWorks.api.txt): a stable type or member gone or changed fails the build (a renamed one keeps
# its old form as an [Obsolete] forwarder), and so does a game or third-party type anywhere in the public API.
mcs -nologo -out:"$HERE/build/ApiSurface.exe" -r:"$CECIL" "$HERE/tools/apicheck/ApiSurface.cs"
api=0; MONO_PATH="$(dirname "$CECIL")" mono "$HERE/build/ApiSurface.exe" --check "$WORKS" "$HERE/api/UnderRailWorks.api.txt" || api=$?
if [ "$api" -ne 0 ]; then echo "build.sh: the public API breaks the stable API's promise, or shows a game or third-party type (above; docs/Versioning.md)" >&2; exit 1; fi
# A mod is built by mod() (tools/modbuild.sh: the one definition, also used by tools/build-mod.sh).
. "$HERE/tools/modbuild.sh"
cp "$CECIL" "$W/"
# Works' logo (assets/logo/logo-256.png) as UnderRailWorks\logo.png: the Mods screen shows it for a mod without a logo of
# its own (ModIcons in src/Runtime/ModManager.cs). Not the game's window icon: the game keeps Styg's.
cp "$HERE/assets/logo/logo-256.png" "$W/logo.png"

# Harmony in Works' folder (its .NET 10 build).
cp "$HERE/build/harmony/lib/net10.0/0Harmony.dll" "$W/"
# The start files: how Works starts with the game's own underrail.exe left as it is (src/Start). Windows:
# underrail.exe.config + UnderRailWorks.Start.dll. Wine/Proton (which doesn't read the config): a stand-in mscoree.dll
# (32-bit, MinGW), which Wine takes from the game folder by itself. Shipped in dist beside the UnderRailWorks folder
# (they must be beside underrail.exe), and kept in build/start for tools/smoketest/profile.sh.
START="$HERE/build/start"; rm -rf "$START"; mkdir -p "$START"
mcs -nologo -target:library "${NETFX[@]}" -out:"$START/UnderRailWorks.Start.dll" "$HERE/src/Start/Start.cs"
cp "$HERE/src/Start/underrail.exe.config" "$START/underrail.exe.config"
command -v i686-w64-mingw32-gcc >/dev/null || { echo "build.sh: i686-w64-mingw32-gcc is needed for mscoree.dll (the start file for Linux / Steam Deck)" >&2; exit 1; }
# Its version information (src/Start/mscoree.rc: product UnderRailWorks, this build's version).
i686-w64-mingw32-windres -DVER_NUMS="${WORKS_NUMBERS//./,},0" -DVER_TEXT="\\\"$WORKS_VERSION\\\"" -o "$START/mscoree-res.o" "$HERE/src/Start/mscoree.rc"
i686-w64-mingw32-gcc -O2 -shared -municode -s -Wl,--kill-at -o "$START/mscoree.dll" "$HERE/src/Start/mscoree.c" "$HERE/src/Start/mscoree.def" "$START/mscoree-res.o"
cp "$START/mscoree.dll" "$START/UnderRailWorks.Start.dll" "$START/underrail.exe.config" "$OUT/"

# The game name map (stable names for the game's code: GameCode; made by tools/names, Remap --map) for the game build
# it compiles against, found by the exe's MD5. None: GameCode returns nothing until one is made (tools/names/README.md).
REFMD5=$(md5sum "$REF" | cut -d' ' -f1); rm -f "$W/UnderRailWorks-names.tsv"
for m in "$HERE"/tools/names/maps/names-*.tsv; do head -1 "$m" | grep -q "md5 $REFMD5" && cp "$m" "$W/UnderRailWorks-names.tsv"; done
[ -f "$W/UnderRailWorks-names.tsv" ] || echo "warning: no game name map for this game build (md5 $REFMD5): GameCode will be unavailable (tools/names/README.md)" >&2
# Test mods in the OnLoad(Harmony) form with the least a mod.json must have, "id" and "works" (tools/testmods):
# HarmonyOnly (patches the game's scrambled names, built against the game: smoke.sh) and BrokenMod (throws on load).
rm -rf "$HERE/build/Mods/HelloWorks" "$HERE/build/Mods/HelloItems"; mkdir -p "$HERE/build/Mods/HarmonyOnly" "$HERE/build/Mods/BrokenMod"
mcs -nologo -optimize+ -target:library -out:"$HERE/build/Mods/HarmonyOnly/HarmonyOnly.dll" -r:"$GAMEREF" -r:"$HARMONY" "$HERE/tools/testmods/HarmonyOnly/HarmonyOnly.cs"
mcs -nologo -optimize+ -target:library -out:"$HERE/build/Mods/BrokenMod/BrokenMod.dll" -r:"$HARMONY" "$HERE/tools/testmods/BrokenMod/BrokenMod.cs"
cp "$HERE/tools/testmods/HarmonyOnly/mod.json" "$HERE/build/Mods/HarmonyOnly/"; cp "$HERE/tools/testmods/BrokenMod/mod.json" "$HERE/build/Mods/BrokenMod/"
# StableNames (GameCode example: a Harmony patch by stable name) into build/ only.
mod StableNames "$HERE/build/Mods" "$HERE/examples/StableNames"

# The Win32 resources of Works' .NET Framework programs (src/Release/program.rc: version information and an asInvoker
# manifest, without which Windows takes a 32-bit program named "...Patcher..." for an installer and asks for
# administrator rights). winres <program name> <description>: build/res/<name>.res, for mcs -win32res.
winres() {
    local name="$1" d="$HERE/build/res"; mkdir -p "$d"; cp "$HERE/assets/logo/logo.ico" "$d/logo.ico"
    sed -e "s/@NAME@/UnderRailWorks.${name//[^A-Za-z0-9.]/}/" -e "s/@VERSION@/$WORKS_NUMBERS.0/" "$HERE/src/Release/program.manifest" > "$d/$name.manifest"
    sed -e "s/@NUMS@/${WORKS_NUMBERS//./,},0/" -e "s/@FILEVER@/$WORKS_NUMBERS.0/" -e "s/@VERSION@/$WORKS_VERSION/" -e "s/@PROGRAM@/$name/" \
        -e "s/@DESCRIPTION@/$2/" -e "s/@MANIFEST@/$name.manifest/" "$HERE/src/Release/program.rc" > "$d/$name.rc"
    (cd "$d" && i686-w64-mingw32-windres -O res -o "$name.res" "$name.rc")
}
# The game's libraries: FNA.dll with its native libraries in x64/, the music decoder and the 32-bit Steam helper.
OUT64="$W"
mkdir -p "$OUT64/x64"
cp "$NVORBIS" "$OUT64/"
# The helper also runs GOG Galaxy for the GOG version: compiled against the game's GalaxyCSharp.dll (loaded from the game
# folder at run time, only on GOG). It must stay out of the game folder (src/SteamHost/SteamHost.cs: the stand-in
# mscoree.dll would be its mscoree there, and it would die before answering).
# Against .NET Framework's reference assemblies, not Arch's Mono (whose mscorlib has types .NET keeps elsewhere:
# Queue<T> is in System.dll; built against Mono's, the helper died loading GalaxyRunner under Wine Mono).
winres UnderrailSteamHost "UnderRailWorks: the 32-bit helper for Steam and GOG Galaxy calls"
mcs -nologo -optimize+ -platform:x86 "${NETFX[@]}" -win32res:"$HERE/build/res/UnderrailSteamHost.res" -out:"$OUT64/UnderrailSteamHost.exe" -r:"$GAME/GalaxyCSharp.dll" "$HERE/src/SteamHost/SteamHost.cs" "$HERE/src/SteamHost/OnlineHost.cs" "$HERE/build/gen/BuildInfo.cs"
cp "$FNA" "$OUT64/"
cp "$HERE"/lib/fna/x64/*.dll "$OUT64/x64/"

# Works ships without mods (players add the ones they want). The released mods (mods/*: each its own GitHub release,
# release-mod.sh) into dist/mods/<name>/, the folder a player drops into the game's Mods folder.
MODS_OUT="$HERE/dist/mods"
rm -rf "$MODS_OUT"; mkdir -p "$MODS_OUT"
RELEASED=(); for d in "$HERE"/mods/*/; do RELEASED+=("$(basename "$d")"); done
for m in "${RELEASED[@]}"; do mod "$m" "$MODS_OUT" "$HERE/mods/$m"; done
# Every game name compiled into UnderRailWorks.dll must exist in the game exe (src/Installer/GameRefs.cs; the launcher
# checks the same against the player's exe), and the released mods must refer to the game not at all. The check's own
# test first: a stand-in game (assembly "underrail") and a probe using a member and a type the real game hasn't.
mcs -nologo -out:"$HERE/build/CheckGameRefs.exe" -r:"$CECIL" -r:System.Core.dll "$HERE/src/Build/CheckGameRefs.cs" "$HERE/src/Installer/GameRefs.cs"
mkdir -p "$HERE/build/namecheck"
printf 'public class tb { public static void WorksNameProbe() {} public static int a; } public class ZzNoSuchType {}\n' > "$HERE/build/namecheck/stub.cs"
mcs -nologo -target:library -out:"$HERE/build/namecheck/underrail.dll" "$HERE/build/namecheck/stub.cs"
printf 'public static class Probe { public static void Run() { tb.WorksNameProbe(); new ZzNoSuchType(); } }\n' > "$HERE/build/namecheck/probe.cs"
mcs -nologo -target:library -out:"$HERE/build/namecheck/probe.dll" -r:"$HERE/build/namecheck/underrail.dll" "$HERE/build/namecheck/probe.cs"
cp "$REF" "$HERE/build/namecheck/game.exe"
MONO_PATH="$(dirname "$CECIL")" mono "$HERE/build/CheckGameRefs.exe" --expect-missing "$HERE/build/namecheck/game.exe" "$HERE/build/namecheck/probe.dll" "tb::WorksNameProbe" "ZzNoSuchType" \
    || { echo "build.sh: the game name check didn't find the names a probe uses that the game hasn't (above)" >&2; exit 1; }
MONO_PATH="$(dirname "$CECIL")" mono "$HERE/build/CheckGameRefs.exe" "$REF" "$WORKS" "$(dirname "$FNA")" --no-game "$MODS_OUT"/*/*.dll \
    || { echo "build.sh: UnderRailWorks.dll uses game names the game hasn't, or a released mod uses the game's code (above)" >&2; exit 1; }
# Example mods (examples/: full mods kept as examples, not released): into build/Mods for testing and the test games
# (tools/smoketest/gamecopy.sh installs the ones listed in build/example-mods.txt).
EXAMPLE_MODS=(Minimap QuestTracker WordGetsAround DifficultyDial AfterActionReport ContractBoard VendorDirectory FairTrade NeuralReallocation MerchantLedger StatusBoard Loadouts Pacing WatchfulEyes ThePit Scanner FieldMedic BountyHunter Beastmaster Hunger Ambushes Scavenger CharacterBuilder HousePets PackMule WorkbenchPlanner ShotBreakdown StealthLens SurveyPins Gauntlet Grudges CollectorsChecklist Noisemaker)
for m in "${EXAMPLE_MODS[@]}"; do mod "$m" "$HERE/build/Mods" "$HERE/examples/$m"; done
# Content packs (JSON only, no code).
for m in CampfireCooking; do rm -rf "$HERE/build/Mods/$m"; mod "$m" "$HERE/build/Mods" "$HERE/examples/$m"; EXAMPLE_MODS+=("$m"); done
printf '%s\n' "${EXAMPLE_MODS[@]}" > "$HERE/build/example-mods.txt"
# HelloWorks (the smallest example: Load, the log, an event, a console command), into build/Mods for testing.
mod HelloWorks "$HERE/build/Mods" "$HERE/examples/HelloWorks"
# HelloUI (the UI toolkit and ModConfig example): built like Wall Vision, into build/Mods for testing.
mod HelloUI "$HERE/build/Mods" "$HERE/examples/HelloUI"
# HelloQuest (quests, dialogs, variables): built without the game, into build/Mods for testing.
mod HelloQuest "$HERE/build/Mods" "$HERE/examples/HelloQuest"
# TheStranger (a placed character, a dialog and a quest): built without the game, into build/Mods for testing.
mod TheStranger "$HERE/build/Mods" "$HERE/examples/TheStranger"
# TheProspector: a content pack (JSON only, no code), into build/Mods for testing.
rm -rf "$HERE/build/Mods/TheProspector"; cp -r "$HERE/examples/TheProspector" "$HERE/build/Mods/TheProspector"
# GameText (an API mod: one Harmony patch offered as a hook) and GameTextUser (built on it without referencing it):
# examples for docs/ModdingGuide.md "Making an API mod", into build/Mods for testing.
mod GameText "$HERE/build/Mods" "$HERE/examples/GameText"
mod GameTextUser "$HERE/build/Mods" "$HERE/examples/GameTextUser"
# The drawing examples (docs/Drawing.md): drawing.sh runs them with Wall Vision.
mod Lantern "$HERE/build/Mods" "$HERE/examples/Lantern"
mod Hologram "$HERE/build/Mods" "$HERE/examples/Hologram"
# WorksTest (test keys, never shipped): into build/Mods.
mod WorksTest "$HERE/build/Mods" "$HERE/tools/testmods/WorksTest"
# PassProbe (tools/smoketest/passthrough.sh's probe, never shipped): a plain Harmony mod reading through Works' API.
mkdir -p "$HERE/build/Mods/PassProbe"
mcs -nologo -optimize+ -target:library -out:"$HERE/build/Mods/PassProbe/PassProbe.dll" -r:"$HARMONY" -r:"$FNA" -r:"$WORKS" -r:System.Core.dll "$HERE/tools/testmods/PassProbe/PassProbe.cs"
cp "$HERE/tools/testmods/PassProbe/mod.json" "$HERE/build/Mods/PassProbe/"
mod HalfBroken "$HERE/build/Mods" "$HERE/tools/testmods/HalfBroken"
# ModZone (tools/smoketest/modzone.sh): a mod's zone, for the Load Game warning on saves made inside it.
mod ModZone "$HERE/build/Mods" "$HERE/tools/testmods/ModZone"
# The loader's own test mods (tools/smoketest/loader.sh): GuardProbe (a mod's object put into saved game state).
mod GuardProbe "$HERE/build/Mods" "$HERE/tools/testmods/GuardProbe"
# NativeProbe: a native 64-bit DLL (MinGW) and a library whose types can't all load (built against MissingBase.dll,
# which isn't shipped) beside the mod's own DLL.
NP="$HERE/tools/testmods/NativeProbe"; rm -rf "$HERE/build/Mods/NativeProbe"; mkdir -p "$HERE/build/Mods/NativeProbe" "$HERE/build/nativeprobe"
mcs -nologo -target:library -out:"$HERE/build/nativeprobe/MissingBase.dll" "$NP/MissingBase.cs"
mcs -nologo -target:library -out:"$HERE/build/Mods/NativeProbe/ProbeLib.dll" -r:"$HERE/build/nativeprobe/MissingBase.dll" "$NP/ProbeLib.cs"
mcs -nologo -target:library -out:"$HERE/build/Mods/NativeProbe/NativeProbe.dll" -r:"$FNA" -r:"$WORKS" "$NP/NativeProbe.cs"
cp "$NP/mod.json" "$HERE/build/Mods/NativeProbe/"
if command -v x86_64-w64-mingw32-gcc >/dev/null; then x86_64-w64-mingw32-gcc -O2 -shared -s -o "$HERE/build/Mods/NativeProbe/npnative.dll" "$NP/npnative.c"
else echo "warning: x86_64-w64-mingw32-gcc missing: NativeProbe has no native DLL (tools/smoketest/loader.sh fails)" >&2; fi
# XnaMod: built against a stand-in assembly named Microsoft.Xna.Framework (not shipped), as stock-game mods are.
mkdir -p "$HERE/build/xnastub" "$HERE/build/Mods/XnaMod"
mcs -nologo -target:library -out:"$HERE/build/xnastub/Microsoft.Xna.Framework.dll" "$HERE/tools/testmods/XnaMod/XnaStub.cs"
mcs -nologo -target:library -out:"$HERE/build/Mods/XnaMod/XnaMod.dll" -r:"$HERE/build/xnastub/Microsoft.Xna.Framework.dll" -r:"$HARMONY" "$HERE/tools/testmods/XnaMod/XnaMod.cs"
cp "$HERE/tools/testmods/XnaMod/mod.json" "$HERE/build/Mods/XnaMod/"
# Unpatcher (Harmony's UnpatchAll() with no id in its Unload: Works' patches put back).
mkdir -p "$HERE/build/Mods/Unpatcher"
mcs -nologo -target:library -out:"$HERE/build/Mods/Unpatcher/Unpatcher.dll" -r:"$HARMONY" -r:"$FNA" -r:"$WORKS" "$HERE/tools/testmods/Unpatcher/Unpatcher.cs"
cp "$HERE/tools/testmods/Unpatcher/mod.json" "$HERE/build/Mods/Unpatcher/"
mod NeedsGoneCode "$HERE/build/Mods" "$HERE/tools/testmods/NeedsGoneCode"
# Load contexts (tools/smoketest/contexts.sh): LibUserA and LibUserB ship two builds of one library (SameLib 1.0 and 2.0);
# AlcUser references AlcBase's DLL directly.
for x in A B; do
    rm -rf "$HERE/build/Mods/LibUser$x"; mkdir -p "$HERE/build/Mods/LibUser$x"
    mcs -nologo -target:library $([ $x = B ] && echo -d:V2) -out:"$HERE/build/Mods/LibUser$x/SameLib.dll" "$HERE/tools/testmods/SameLib/SameLib.cs"
    mcs -nologo -target:library -out:"$HERE/build/Mods/LibUser$x/LibUser$x.dll" -r:"$FNA" -r:"$WORKS" -r:"$HERE/build/Mods/LibUser$x/SameLib.dll" "$HERE/tools/testmods/LibUser$x/LibUser$x.cs"
    cp "$HERE/tools/testmods/LibUser$x/mod.json" "$HERE/build/Mods/LibUser$x/"
done
rm -rf "$HERE/build/Mods/AlcBase"; mkdir -p "$HERE/build/Mods/AlcBase"     # with its portable .pdb (Mono's csc; mcs writes .mdb): line numbers after a reload from memory
csc -nologo -debug:portable -target:library -out:"$HERE/build/Mods/AlcBase/AlcBase.dll" -r:"$FNA" -r:"$WORKS" -r:System.dll "$HERE/tools/testmods/AlcBase/AlcBase.cs"
cp "$HERE/tools/testmods/AlcBase/mod.json" "$HERE/build/Mods/AlcBase/"
mkdir -p "$HERE/build/Mods/AlcUser"
mcs -nologo -target:library -out:"$HERE/build/Mods/AlcUser/AlcUser.dll" -r:"$FNA" -r:"$WORKS" -r:"$HERE/build/Mods/AlcBase/AlcBase.dll" "$HERE/tools/testmods/AlcUser/AlcUser.cs"
cp "$HERE/tools/testmods/AlcUser/mod.json" "$HERE/build/Mods/AlcUser/"
# PatchClash: a raw Harmony postfix on a game method Works patches too (contexts.sh), throwing on demand (unpatchable.sh).
mkdir -p "$HERE/build/Mods/PatchClash"
mcs -nologo -target:library -out:"$HERE/build/Mods/PatchClash/PatchClash.dll" -r:"$FNA" -r:"$WORKS" -r:"$HARMONY" "$HERE/tools/testmods/PatchClash/PatchClash.cs"
cp "$HERE/tools/testmods/PatchClash/mod.json" "$HERE/build/Mods/PatchClash/"
# ClashA and ClashB (id ClashA_feat): the same text, quest, variable and feat key from two mods (contexts.sh).
for t in ClashA ClashB; do rm -rf "$HERE/build/Mods/$t"; mod $t "$HERE/build/Mods" "$HERE/tools/testmods/$t"; done
# BadPack: a content pack with mistakes reported at load (contexts.sh).
rm -rf "$HERE/build/Mods/BadPack"; cp -r "$HERE/tools/testmods/BadPack" "$HERE/build/Mods/BadPack"
# QuestShort: a pack quest whose short id WorksTest's pack uses too (dialogcraft.sh).
rm -rf "$HERE/build/Mods/QuestShort"; cp -r "$HERE/tools/testmods/QuestShort" "$HERE/build/Mods/QuestShort"
# mod.json "entry" (a plain Harmony mod) and "patcher" (preloader patchers in patchers/, against Works' Mono.Cecil):
# tools/smoketest/patchers.sh.
for t in EntryTest EntryBad; do
    mkdir -p "$HERE/build/Mods/$t"
    mcs -nologo -target:library -d:TRACE -out:"$HERE/build/Mods/$t/$t.dll" -r:"$HARMONY" "$HERE/tools/testmods/$t/$t.cs"     # TRACE: their Trace.WriteLine lines (else compiled out)
    cp "$HERE/tools/testmods/$t/mod.json" "$HERE/build/Mods/$t/"
done
# EntryWorks: an entry taking the mod's WorksMod handle (built against Works).
mod EntryWorks "$HERE/build/Mods" "$HERE/tools/testmods/EntryWorks"
for t in PatcherTest BadPatcher ShiftPatcher; do
    rm -rf "$HERE/build/Mods/$t"; mkdir -p "$HERE/build/Mods/$t/patchers"
    mcs -nologo -target:library -out:"$HERE/build/Mods/$t/patchers/$t.dll" -r:"$CECIL" -r:System.Core.dll "$HERE/tools/testmods/$t/$t.cs"
    cp "$HERE/tools/testmods/$t/mod.json" "$HERE/build/Mods/$t/"
done
mkdir -p "$HERE/build/stub" "$HERE/build/Mods/NeedsNewer"     # built against a stand-in for a newer Works (tools/testmods/NeedsNewer)
mcs -nologo -target:library -out:"$HERE/build/stub/UnderRailWorks.dll" "$HERE/tools/testmods/NeedsNewer/FutureWorks.cs"
mcs -nologo -target:library -out:"$HERE/build/Mods/NeedsNewer/NeedsNewer.dll" -r:"$HERE/build/stub/UnderRailWorks.dll" "$HERE/tools/testmods/NeedsNewer/NeedsNewer.cs"
cp "$HERE/tools/testmods/NeedsNewer/mod.json" "$HERE/build/Mods/NeedsNewer/"
for t in OldButFine GoneOverride; do     # an old "works" version using nothing changed (loads); an override of a gone method (refused)
    mkdir -p "$HERE/build/Mods/$t"
    mcs -nologo -target:library -out:"$HERE/build/Mods/$t/$t.dll" -r:"$HERE/build/stub/UnderRailWorks.dll" "$HERE/tools/testmods/$t/$t.cs"
    cp "$HERE/tools/testmods/$t/mod.json" "$HERE/build/Mods/$t/"
done
rm -rf "$HERE/build/Mods/WorksTest/content"; cp -r "$HERE/tools/testmods/WorksTest/content" "$HERE/build/Mods/WorksTest/"; cp -r "$HERE/tools/testmods/WorksTest/i18n" "$HERE/tools/testmods/WorksTest/music" "$HERE/tools/testmods/WorksTest/art" "$HERE/build/Mods/WorksTest/"

# The docs site's copies of the logo (mkdocs takes its logo and favicon from inside docs/): the same as assets/logo's.
cmp -s "$HERE/assets/logo/logo.svg" "$HERE/docs/assets/logo.svg" && cmp -s "$HERE/assets/logo/logo.ico" "$HERE/docs/assets/favicon.ico" \
    || { echo "build.sh: docs/assets/logo.svg or favicon.ico differ from assets/logo (copy them again: assets/logo/README.md)" >&2; exit 1; }
# The .NET 10 launcher (the start files run it; src/Launcher) and the Windows .NET 10 runtime it runs the game on
# (Microsoft.NETCore.App + Microsoft.WindowsDesktop.App, from Microsoft's releases, each checked against the SHA-512
# Microsoft publishes), in dotnet/.
DOTNET_VER=10.0.14
DOTNET_WIN="$HERE/lib/dotnet-win-$DOTNET_VER"
if [ ! -f "$DOTNET_WIN/dotnet.exe" ]; then
    rm -rf "$HERE/build/dotnet-zip" "$DOTNET_WIN"; mkdir -p "$HERE/build/dotnet-zip" "$DOTNET_WIN"
    for p in "Runtime/$DOTNET_VER/dotnet-runtime-$DOTNET_VER-win-x64.zip a176095f1db69b42c81acc60940744078d6bf2d2ac643e418342aa9c81889f4bd13e42f4621b131f9e77e4bc781ad46e375956219df9a4f979031d2a5a8d93cd" \
             "WindowsDesktop/$DOTNET_VER/windowsdesktop-runtime-$DOTNET_VER-win-x64.zip 3214913702264452ac4b283b6fb2f6c14ab748cea36c7561608245c4a7d8cc10436a160032038865d039a016eab4975f65f1ae906de7615953fbec760f764ac4"; do
        set -- $p
        zip="$HERE/build/dotnet-zip/$(basename "$1")"
        curl -fsSL -o "$zip" "https://builds.dotnet.microsoft.com/dotnet/$1"
        echo "$2  $zip" | sha512sum -c --quiet - || { echo "$(basename "$zip") doesn't match the expected hash" >&2; exit 1; }
        unzip -qo "$zip" -d "$DOTNET_WIN"
    done
fi
rm -rf "$W/dotnet"; cp -r "$DOTNET_WIN" "$W/dotnet"
# No WPF: the game and Works use WinForms only (tools/trim-runtime.py: measured, about 49 MB never referenced).
python3 "$HERE/tools/trim-runtime.py" "$W/dotnet"
DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 "$DOTNET" publish "$HERE/src/Launcher" -c Release -o "$HERE/build/launcher" \
    -p:AssemblyVersion="$WORKS_NUMBERS.0" -p:FileVersion="$WORKS_NUMBERS.0" -p:InformationalVersion="$WORKS_VERSION" \
    -p:IncludeSourceRevisionInInformationalVersion=false -p:Product=UnderRailWorks >/dev/null
for f in UnderRailLauncher.exe UnderRailLauncher.dll UnderRailLauncher.runtimeconfig.json UnderRailLauncher.deps.json System.Runtime.Serialization.Formatters.dll; do
    cp "$HERE/build/launcher/$f" "$W/"
done

# The Linux patcher bundles a Mono runtime: the Mono project's own Ubuntu 20.04 build of Mono 6.12 (baseline x86-64,
# glibc 2.29, so it runs on Ubuntu 20.04+, Debian 11+, SteamOS...), never the build machine's: that may need a newer
# glibc (Arch's: 2.38) or be built for newer CPUs (a distribution's x86-64-v4 mono has AVX-512, which crashed on Zen 3).
# Fetched once into lib/mono-generic, each package checked against its known hash.
MONO_URL=https://download.mono-project.com/repo/ubuntu/pool/main/m/mono
MONO_VER=6.12.0.200-0xamarin2+ubuntu2004b1
MONO_GENERIC="$HERE/lib/mono-generic"
if [ ! -f "$MONO_GENERIC/mono-sgen" ] || [ ! -f "$MONO_GENERIC/libmono-native.so" ]; then
    rm -rf "$HERE/build/mono-pkg"; mkdir -p "$HERE/build/mono-pkg/x" "$MONO_GENERIC"
    for p in "mono-runtime-sgen 1604a2a7f241be38265931dbe8af0ab6638bc98cf7d2dccf25e4f1fe7b357ce0" \
             "mono-runtime-common dc92fc399d9c75b97e4ce1e43de98837311504cd36dcdee538aae4875818c7f2"; do
        set -- $p
        deb="$HERE/build/mono-pkg/${1}_${MONO_VER}_amd64.deb"
        curl -fsSL -o "$deb" "$MONO_URL/${1}_${MONO_VER/+/%2B}_amd64.deb"
        echo "$2  $deb" | sha256sum -c --quiet - || { echo "$(basename "$deb") doesn't match the expected hash" >&2; exit 1; }
        (cd "$HERE/build/mono-pkg/x" && bsdtar -xOf "$deb" 'data.tar.*' | bsdtar -xf -)
    done
    cp "$HERE/build/mono-pkg/x/usr/bin/mono-sgen" "$MONO_GENERIC/mono-sgen"
    cp "$HERE/build/mono-pkg/x/usr/lib/libmono-native.so.0.0.0" "$MONO_GENERIC/libmono-native.so"
fi

# The patchers: Windows (.NET Framework 4) and Linux. The Linux one is the patcher, Cecil and the Mono runtime bundled
# into one executable (no Mono install needed), plus libmono-native.so (System.Native: file and console I/O), which
# mkbundle --simple can't load from inside the bundle. The launch script puts its own folder on the library path;
# src/Bundle/mono.config maps System.Native to the file.
patchers() {     # <dist folder> <Windows exe name> <Linux name> [mcs flags]
    local dir="$1" exe="$2" name="$3"; shift 3
    # Works' underrail.exe.config inside: written when the game folder's is another mod's (src/Installer/OtherConfig.cs).
    winres "${exe%.exe}" "UnderRailWorks patcher (installs into a game folder, uninstalls)"
    mcs -nologo -optimize+ "$@" "${NETFX[@]}" -win32res:"$HERE/build/res/${exe%.exe}.res" -out:"$dir/$exe" -r:"$CECIL" -resource:"$HERE/src/Start/underrail.exe.config",underrail.exe.config "$HERE"/src/Installer/*.cs "$HERE/src/Runtime/Json.cs" "$HERE/src/Runtime/ModIds.cs" "$HERE/src/Runtime/WorksVersion.cs" "$HERE/build/gen/BuildInfo.cs"
    mkdir -p "$dir/linux"
    mkbundle --simple --runtime "$MONO_GENERIC/mono-sgen" --i18n none --deps --machine-config /etc/mono/4.5/machine.config --config "$HERE/src/Bundle/mono.config" \
        -L "$(dirname "$CECIL")" -L /usr/lib/mono/4.5 -L /usr/lib/mono/4.5/Facades -o "$dir/linux/$name.bin" "$dir/$exe" "$dir/Mono.Cecil.dll" >/dev/null
    cp "$MONO_GENERIC/libmono-native.so" "$dir/linux/libmono-native.so"
    cat > "$dir/$name" <<SH
#!/bin/sh
# Linux patcher for UnderRailWorks. Usage: ./$name [game folder] [--uninstall [--remove-mods]]
here="\$(cd "\$(dirname "\$0")" && pwd)"
# No folder given: the game folder this script's UnderRailWorks folder is in (extracted into the Underrail folder).
case " \$* " in *" /"*|*" ."*|*" ~"*) ;; *) if [ -f "\$here/../underrail.exe" ]; then set -- "\$(cd "\$here/.." && pwd)" "\$@"; elif [ -f "\$here/underrail.exe" ]; then set -- "\$here" "\$@"; fi ;; esac
# TERM=dumb: Mono 6.12 can't read the newer terminfo format (ncurses 6.1+, e.g. xterm-256color) and crashes at the
# first console write (mono/mono#21862); with TERM=dumb it doesn't read terminfo at all. The patcher only prints lines.
TERM=dumb UNDERRAILWORKS_PATCHER_DIR="\$here" LD_LIBRARY_PATH="\$here/linux\${LD_LIBRARY_PATH:+:\$LD_LIBRARY_PATH}" exec "\$here/linux/$name.bin" "\$@"
SH
    chmod +x "$dir/$name" "$dir/linux/$name.bin"
    cp "$HERE/README.md" "$dir/"
}
# The cookbook's examples must build against the current API (not shipped), then docs/Cookbook.md from them.
mod Cookbook "$HERE/build/Mods" "$HERE/tools/cookbook/Cookbook.cs"
python3 "$HERE/tools/cookbook/cookbook.py" >/dev/null || echo "docs/Cookbook.md not written" >&2
# The API reference (docs/API.md) from the source comments.
MONO_PATH="$(dirname "$CECIL")" mono "$HERE/build/ApiSurface.exe" "$WORKS" "$HERE/build/api-now.txt" >/dev/null || echo "build/api-now.txt not written" >&2
MONO_PATH="$(dirname "$CECIL")" mono "$HERE/build/ApiSurface.exe" --docs "$WORKS" "$HERE/build/api-docs.txt" >/dev/null || echo "build/api-docs.txt not written" >&2
# Which API members a test run reaches (the test mods smoke.sh and drawing.sh load: their entry points, and the console
# commands a tools/smoketest script names), which only shipped mods use, which nothing: build/api-coverage.txt. A
# [Stable] member needs a test that runs (docs/Versioning.md; release.sh checks).
# Also build/test-map.txt: the API members each smoke script's run reaches (tools/smoketest/affected.sh picks the
# scripts a change needs by it).
# Both are removed first: a stale copy from an earlier build would let release.sh and affected.sh read old answers.
rm -f "$HERE/build/api-coverage.txt" "$HERE/build/test-map.txt" "$HERE/build/example-use.txt"
mcs -nologo -out:"$HERE/build/ApiUse.exe" -r:"$CECIL" "$HERE/tools/apicheck/ApiUse.cs" || { echo "ApiUse didn't build" >&2; exit 1; }
TESTED=(); for t in WorksTest HalfBroken OldButFine GameText GameTextUser Lantern Hologram; do TESTED+=("$HERE/build/Mods/$t/$t.dll"); done
MONO_PATH="$(dirname "$CECIL")" mono "$HERE/build/ApiUse.exe" "$WORKS" "$HERE/build/api-coverage.txt" --scripts "$HERE/tools/smoketest" --tested "${TESTED[@]}" --shipped "$MODS_OUT"/*/*.dll "$HERE"/build/Mods/{Minimap,QuestTracker,WordGetsAround,DifficultyDial,AfterActionReport,ContractBoard,VendorDirectory,FairTrade,NeuralReallocation,MerchantLedger,StatusBoard,Loadouts,Pacing,WatchfulEyes,ThePit,Scanner,FieldMedic,BountyHunter,Beastmaster,Hunger,Ambushes,Scavenger,CharacterBuilder,HousePets,PackMule,WorkbenchPlanner,ShotBreakdown,StealthLens,SurveyPins,Gauntlet,Grudges,CollectorsChecklist}/*.dll --map "$HERE/build/test-map.txt" --mapped "$HERE"/build/Mods/*/*.dll "$MODS_OUT"/*/*.dll \
    || { echo "build.sh: ApiUse failed: build/api-coverage.txt and build/test-map.txt not written (above)" >&2; exit 1; }
[ -s "$HERE/build/api-coverage.txt" ] && [ -s "$HERE/build/test-map.txt" ] || { echo "build.sh: ApiUse wrote no build/api-coverage.txt or build/test-map.txt" >&2; exit 1; }
# ...and the API rules (API-RULES.md): a new break of one fails the build. UnderRailWorks.xml beside the DLL: the same
# descriptions for IntelliSense (hover text in a mod's IDE; the SDK's reference finds it there).
rules=0; python3 "$HERE/tools/apidoc/apidoc.py" --xml "$W/UnderRailWorks.xml" >/dev/null || rules=$?
if [ "$rules" -eq 3 ]; then echo "build.sh: the public API breaks a rule (above; API-RULES.md)" >&2; exit 1; fi
[ "$rules" -eq 0 ] || echo "docs/API.md not written" >&2
# Every hook's name (the one the logs show) is its public Class.Member (tools/apidoc/hooknames.py).
python3 "$HERE/tools/apidoc/hooknames.py" --selftest && python3 "$HERE/tools/apidoc/hooknames.py" "$HERE/src/Runtime" \
    || { echo "build.sh: a hook's name differs from its API name (above; tools/apidoc/hooknames.py)" >&2; exit 1; }
patchers "$W" UnderRailWorks-Patcher.exe underrailworks-patcher
# The mod SDK in the release (docs/FirstMod.md): the build rules (UnderRailWorks\sdk\UnderRailWorks.Mod.targets, which
# every mod's project imports from the installed Works) and the template (UnderRailWorks\sdk\template), its mod.json
# asking for the Works it came with: this release, or on a dev build any build on the way to the next release
# ("0.0.2-dev").
rm -rf "$W/sdk"; mkdir -p "$W/sdk"; cp "$HERE/sdk/UnderRailWorks.Mod.targets" "$W/sdk/"; cp -r "$HERE/sdk/template" "$W/sdk/template"
SDK_WORKS="$WORKS_NUMBERS"; [ "$WORKS_DEV" = true ] && SDK_WORKS="$WORKS_NUMBERS-dev"
sed -i -E 's/"works": *"[^"]*"/"works": "'"$SDK_WORKS"'"/' "$W/sdk/template/mod.json"
# The mod SDK as shipped (UnderRailWorks/sdk/template) builds, deploys and packs every file a mod folder may hold
# (tools/sdk-test.sh).
DOTNET="$DOTNET" "$HERE/tools/sdk-test.sh" || { echo "build.sh: the mod SDK (sdk/) test failed" >&2; exit 1; }
# version.txt (this build's version, which the launcher logs) and files.txt (every file of the release's layout, relative
# to the game folder: what Works ships, for bug reports and tools that check an install). release.sh writes files.txt
# again the same way once it has added the licences (package).
echo "$WORKS_VERSION" > "$W/version.txt"
works_manifest() {     # <dist folder: the start files + UnderRailWorks/>
    local list; list="$(cd "$1" && { find . -type f -o -type l; echo ./UnderRailWorks/files.txt; } | sed 's|^\./||' | LC_ALL=C sort -u)"
    printf '%s\n' "$list" > "$1/UnderRailWorks/files.txt"
}
works_manifest "$OUT"
echo "Built $OUT (start files + UnderRailWorks/)"

if [ "${1:-}" = install ]; then
    if pgrep -ix 'underrail.exe' >/dev/null; then echo "Close Underrail first." >&2; exit 1; fi
    "$W/underrailworks-patcher" "$GAME"
    # The released mods too (mods' settings are in UnderRailWorks\config, never in a build).
    mkdir -p "$GAME/Mods"; cp -r "$MODS_OUT"/. "$GAME/Mods/"; echo "Mods updated in $GAME/Mods: ${RELEASED[*]}"
fi
