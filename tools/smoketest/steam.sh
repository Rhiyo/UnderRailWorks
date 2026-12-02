#!/usr/bin/env bash
# The Steam helper with Steam itself: the one test run that connects to Steam (WITH_STEAM=1; Steam must be running,
# and shows you playing UnderRail for the minute it takes). A copy-only install (the start files and the UnderRailWorks
# folder, as a player makes it), started as Steam starts it: the helper (UnderRailWorks\UnderrailSteamHost.exe, a
# 32-bit .NET program) must answer InitSteam with 1. Beside the stand-in mscoree.dll (the game folder) it died before
# answering every call: no achievements, no Steam Deck checks, no Steam networking, and no
# test without Steam could see it (they expect InitSteam -> 0).
# Usage: tools/smoketest/steam.sh   (after ./build.sh; Steam running)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/steam}"
export TEST_GAME="$WORK/game" RUN=steam WITH_STEAM=1
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
pgrep -x steam >/dev/null || pgrep -f 'steamrt64/steam' >/dev/null || { echo "Steam isn't running: start it first (this test connects to Steam)" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
NOPATCHER=1 gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "helper: InitSteam" 120; sleep 3
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $2)"; fi; }
check "the helper started"                  "helper: started process"
check "it answered (IsRunningOnWine)"       "helper: IsRunningOnWine -> .+"
check "Steam started in the helper"         "helper: InitSteam -> 1"
grep -qE "helper: started process .* \(start 2\)|no Steam/GOG helper" "$LOG" && { fail=$((fail+1)); echo "FAIL: the helper died or was started again"; } || pass=$((pass+1))
echo "steam test: $pass passed, $fail failed (log: $LOG)"
[ $fail = 0 ]
