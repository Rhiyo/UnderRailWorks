#!/usr/bin/env bash
# A fresh install as a player makes it: the start files and the UnderRailWorks folder copied into the game folder (installing is
# copying: the start files start it, the launcher builds the patched game at the first start with UnderRailWorks.Patching.dll), and no mods at all (Works ships none). Works'
# own interface and features still start (the main menu's Mods button and screen, the config defaults, save hooks),
# and it makes the Mods folder. Once the mod loader returned before installing any of that when it found
# no mods. Not a test run (UNDERRAILWORKS_TEST=0): Works' test console commands are off. Also the start files <-> launcher handshake (UNDERRAILWORKS_START, version.txt) and files.txt.
# The Mods button itself: see menu.png. Also the graphics driver FNA3D used (FnaMode.ForceDriver, FnaMode.Ready: D3D11, from FNA's own "FNA3D Driver" line).
# Usage: tools/smoketest/nomods.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/nomods}"
export TEST_GAME="$WORK/game" RUN=nomods
[ -d "$DIST" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
rm -rf "$TEST_GAME/Mods"
# An older release's runtime left by updating over it (extracting the zip over the old install): the launcher removes
# version folders files.txt doesn't name (Launcher.RemoveOldRuntimes), never the ones it does.
mkdir -p "$TEST_GAME/UnderRailWorks/dotnet/shared/Microsoft.NETCore.App/10.0.1" "$TEST_GAME/UnderRailWorks/dotnet/host/fxr/10.0.1"
touch "$TEST_GAME/UnderRailWorks/dotnet/shared/Microsoft.NETCore.App/10.0.1/old.dll"
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
# As a player starts it: not a test run (UNDERRAILWORKS_TEST=0), so Works' test console commands are off.
UNDERRAILWORKS_TEST=0 timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "music: opened" 90; sleep 8
"$SKILL/shot.sh" "$WORK/menu.png" 100 >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $2)"; fi; }
check "no mods, said"                       "mods: none installed"
cmp -s "$TEST_GAME/underrail.exe" "$GAME/underrail.exe" && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: underrail.exe was changed"; }
check "Works' interface hooks in place"     "ui: hooks in place"
check "the config defaults ran"             "config: "
check "Works' test commands off for a player" "console: Works' test commands off \(not a test run\)"
[ -d "$TEST_GAME/Mods" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: the Mods folder made"; }
grep -q "UI hooks failed" "$LOG" && { fail=$((fail+1)); echo "FAIL: UI hooks failed"; } || pass=$((pass+1))
# The layout: Works' files in the UnderRailWorks folder, only the start files beside the game (and what Works writes:
# its ini, logs and the patched game, in that folder too).
for f in UnderRailWorks.dll UnderRailLauncher.exe UnderrailSteamHost.exe FNA.dll UnderRailWorks.log UnderRailWorks.ini UnderRailLauncher.log UnderRailWorks.cache dotnet x64; do
    [ -e "$TEST_GAME/$f" ] && { fail=$((fail+1)); echo "FAIL: $f in the game folder (belongs in UnderRailWorks/)"; } || pass=$((pass+1))
done
[ -f "$TEST_GAME/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe" ] && [ -f "$TEST_GAME/UnderRailWorks/config/UnderRailWorks.ini" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: no patched game in UnderRailWorks/ or ini in UnderRailWorks/config/"; }
# The graphics driver (FnaMode.ForceDriver / Ready): FNA's own log reaches Works' log ("fna: "), FNA3D says which driver
# it made the device with, and it is the one asked for: D3D11 unless FNA3D_FORCE_DRIVER was set for this run.
WANT="${FNA3D_FORCE_DRIVER:-D3D11}"
check "FNA's log in Works' log, FNA3D's driver line" "\] fna: FNA3D Driver: ${WANT}[[:space:]]*$"
check "Works' driver line after the device"   "graphics: FNA3D driver $WANT; requested $WANT "
grep -qE "graphics: FNA3D driver .*not the driver requested" "$LOG" && { fail=$((fail+1)); echo "FAIL: FNA3D used another driver than requested"; } || pass=$((pass+1))
# The Steam/GOG helper answers (without Steam, IsRunningOnWine is "error EntryPointNotFoundException"). Beside the
# stand-in mscoree.dll it died before answering, every call, and was started again for every call.
check "the Steam helper answered"           "helper: IsRunningOnWine -> .+"
grep -qE "helper: started process .* \(start 2\)|no Steam/GOG helper" "$LOG" && { fail=$((fail+1)); echo "FAIL: the helper died or was started again"; } || pass=$((pass+1))
# The start files <-> launcher handshake: the stand-in mscoree.dll started the launcher (UNDERRAILWORKS_START), which
# logs it with the version from version.txt; files.txt lists what the zip ships.
LLOG="$TEST_GAME/UnderRailWorks/UnderRailLauncher.log"
grep -qE "patched the game into UnderRailWorks.cache" "$LLOG" 2>/dev/null && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: the launcher didn't build the patched game at the first start (expected: patched the game into UnderRailWorks.cache in $LLOG)"; }
grep -qE "UnderRailWorks [0-9][^ ]*, started by mscoree.dll" "$LLOG" 2>/dev/null && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: the launcher's log doesn't say mscoree.dll started it, with the version (expected: UnderRailWorks <version>, started by mscoree.dll in $LLOG)"; }
grep -qx "UnderRailWorks/UnderRailWorks.dll" "$TEST_GAME/UnderRailWorks/files.txt" 2>/dev/null && grep -qx "mscoree.dll" "$TEST_GAME/UnderRailWorks/files.txt" && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: UnderRailWorks/files.txt missing or without the runtime and the start files"; }
[ ! -e "$TEST_GAME/UnderRailWorks/dotnet/shared/Microsoft.NETCore.App/10.0.1" ] && [ ! -e "$TEST_GAME/UnderRailWorks/dotnet/host/fxr/10.0.1" ] \
  && grep -q "removed dotnet/shared/Microsoft.NETCore.App/10.0.1: an older release's runtime" "$LLOG" && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: an older release's runtime folder wasn't removed (Launcher.RemoveOldRuntimes, $LLOG)"; }
for d in $(grep -oE "^UnderRailWorks/dotnet/(shared/[^/]+|host/fxr)/[^/]+/" "$TEST_GAME/UnderRailWorks/files.txt" | sort -u); do
  [ -d "$TEST_GAME/$d" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: $d (in files.txt) was removed"; }
done
echo "no-mods test: $pass passed, $fail failed (log: $LOG, screenshot: $WORK/menu.png)"
[ $fail = 0 ]
