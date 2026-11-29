#!/usr/bin/env bash
# A game version Works can't patch (after a game update, before Works is updated; simulated with
# UNDERRAILWORKS_TEST_UNPATCHABLE=1): the launcher tells the player (how to play without Works meanwhile) and the game
# doesn't start, as SMAPI does. Never the last patched game: that would be the old game version on the new game's data.
# Usage: tools/smoketest/unpatchable.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Underrail}"
WORK="${WORK:-$HOME/.cache/underrail-test/unpatchable}"
export TEST_GAME="$WORK/game" RUN=unpatch
[ -d "$DIST" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
NOPATCHER=1 gamecopy "$TEST_GAME" || exit 1
LL="$TEST_GAME/UnderRailLauncher.log"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
UNDERRAILWORKS_TEST_UNPATCHABLE=1 timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LL" "not starting" 90; sleep 10     # (the message to the player is skipped in this test)
running=0; game_pid >/dev/null && running=1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$2" "$LL" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $2)"; fi; }
check "the patch failed"                    "couldn't patch the game: test"
check "said why it doesn't start"          "not starting: this game version can't be patched"
grep -q "running the last patched game" "$LL" && { fail=$((fail+1)); echo "FAIL: ran the last patched game"; } || pass=$((pass+1))
[ ! -s "$TEST_GAME/UnderRailWorks.log" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: Works ran (UnderRailWorks.log written)"; }
[ "$running" = 0 ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: a game process was still running"; }
echo "unpatchable test: $pass passed, $fail failed (log: $LL)"
[ $fail = 0 ]
