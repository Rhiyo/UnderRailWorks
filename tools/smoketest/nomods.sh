#!/usr/bin/env bash
# A fresh install as a player makes it: Works' files copied into the game folder (no patcher run; the start files
# start it, the launcher makes the patched game at the first start), and no mods at all (Works ships none). Works'
# own interface and features still start (the main menu's Mods button and screen, the config defaults, save hooks),
# and it makes the Mods folder. Until Nov 30 2026 the mod loader returned before installing any of that when it found
# no mods.
# The Mods button itself: see menu.png.
# Usage: tools/smoketest/nomods.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Underrail}"
WORK="${WORK:-$HOME/.cache/underrail-test/nomods}"
export TEST_GAME="$WORK/game" RUN=nomods
[ -d "$DIST" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
NOPATCHER=1 gamecopy "$TEST_GAME" || exit 1
rm -rf "$TEST_GAME/Mods"
LOG="$TEST_GAME/UnderRailWorks.log"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "music: opened" 90; sleep 8
"$SKILL/shot.sh" "$WORK/menu.png" 100 >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $2)"; fi; }
check "no mods, said"                       "mods: none installed"
[ ! -e "$TEST_GAME/underrail.exe.backup" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: underrail.exe was replaced"; }
check "Works' interface hooks in place"     "ui: hooks in place"
check "the config defaults ran"             "config: "
[ -d "$TEST_GAME/Mods" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: the Mods folder made"; }
grep -q "UI hooks failed" "$LOG" && { fail=$((fail+1)); echo "FAIL: UI hooks failed"; } || pass=$((pass+1))
echo "no-mods test: $pass passed, $fail failed (log: $LOG, screenshot: $WORK/menu.png)"
[ $fail = 0 ]
