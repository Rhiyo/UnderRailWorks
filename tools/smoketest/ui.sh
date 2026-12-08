#!/usr/bin/env bash
# Interface widgets driven by the mouse (WorksTest's wt.drag in WorksTest.cs):
# - Ui.Draggable / UiDraggable: a mod's window (whose own drag the UiDraggable takes over) dragged by its title bar
#   with the real mouse (inp.sh: press, move, release): UiDraggable.Moved with where from and to, Dragging false by
#   then, the same UiDraggable for the same element, the place remembered in the mod's settings; a press on the
#   window's body (not its handle) doesn't move it.
# Screenshots in $WORK. Usage: tools/smoketest/ui.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/ui}"; need_save
export TEST_GAME="$WORK/game" RUN=ui
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
rm -f "$TEST_GAME/UnderRailWorks/config/WorksTest.ini"     # no window place from an earlier run
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 10

# The window at 200,150 (interface units = game pixels at 1280x720, 100% scale); its title bar from the log.
run 'wt.drag'; sleep 2
read BX BY BW BH < <(grep -m1 -oE "drag: window at [0-9]+,[0-9]+, title bar [0-9]+,[0-9]+ [0-9]+x[0-9]+" "$LOG" | sed -E 's/.*title bar ([0-9]+),([0-9]+) ([0-9]+)x([0-9]+)/\1 \2 \3 \4/')
BX=${BX:-200}; BY=${BY:-150}; BW=${BW:-280}; BH=${BH:-22}
X=$((BX + 60)); Y=$((BY + BH / 2))
"$SKILL/shot.sh" "$WORK/before.png" 100 >/dev/null 2>&1
# Dragged by the title bar: 150 right, 80 down, in steps (the widget follows the mouse each frame).
"$SKILL/inp.sh" move $X $Y sleep 300 ldown $X $Y sleep 300 move $((X + 50)) $((Y + 30)) sleep 200 move $((X + 100)) $((Y + 60)) sleep 200 \
    move $((X + 150)) $((Y + 80)) sleep 400 lup $((X + 150)) $((Y + 80)) sleep 500 >/dev/null 2>&1
"$SKILL/shot.sh" "$WORK/after.png" 100 >/dev/null 2>&1
run 'wt.drag where'; sleep 1
# Pressed on its body (below the title bar) and moved: not the handle, so it stays.
BODYX=$((BX + 150 + 120)); BODYY=$((BY + 80 + BH + 60))
"$SKILL/inp.sh" move $BODYX $BODYY sleep 300 ldown $BODYX $BODYY sleep 300 move $((BODYX + 80)) $((BODYY + 40)) sleep 400 lup $((BODYX + 80)) $((BODYY + 40)) sleep 500 >/dev/null 2>&1
run 'wt.drag where'; sleep 1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "the window made draggable"             "drag: window at 200,150, title bar .*, the same draggable again True"
check "dragged by its title bar: Moved"       "drag: moved from 200,150 to 350,230, dragging False"
check "... and it is there"                   "console: wt.drag where -> drag window at 350,230"
MOVES=$(grep -c "drag: moved from" "$LOG"); [ "$MOVES" = 1 ] && ok || bad "a press on the body moved it (Moved ran $MOVES times)"
LAST=$(grep "console: wt.drag where ->" "$LOG" | tail -1); case "$LAST" in *"at 350,230"*) ok;; *) bad "a press on the body moved it ($LAST)";; esac
grep -q "^@window.dragtest=" "$TEST_GAME/UnderRailWorks/config/WorksTest.ini" 2>/dev/null && ok || bad "the window's place wasn't remembered (config/WorksTest.ini: Works' own line @window.dragtest)"
never "no errors"                             "ui: drag: |UiDraggable.Moved.*failed"
# Test runs never connect to Steam (run-underrail's common.sh; WITH_STEAM=1 only to test Steam itself).
if grep -q "helper: InitSteam -> 1" "$LOG" 2>/dev/null; then bad "the test connected to Steam"; else ok; fi
echo "ui test: $pass passed, $fail failed (log: $LOG, shots: $WORK)"
[ $fail = 0 ]
