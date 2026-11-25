#!/usr/bin/env bash
# Co-op downed players and game over: the host (asd) and the joiner (Mira) in the host's save, Waylon turned hostile,
# both players just end their turns (Space). Each one Waylon takes to 0 is downed (stays incapacitated through the
# rest of a burst); a downed player's turn passes at once, the host's too; when both are down every screen shows the
# game's own death screen, and nobody gets up behind it. The host then loads a save: the joiner is back in that world.
#   tools/smoketest/coop-down.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Underrail}"
WORK="${WORK:-$HOME/.cache/underrail-test/coopdown}"; SAVE="${SAVE:-dgg}"; PORT=27675; OUT="${SHOTS:-}"; [ -n "$OUT" ] && mkdir -p "$OUT"
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=coopDh "$@"; }
j() { TEST_GAME="$JOIN" RUN=coopDj "$@"; }
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks.log" JL="$JOIN/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$HOST/Mods/WorksTest/menurun.txt"
printf 'wait 3\nwt.clone\nwait 2\nwt.unclone\n' > "$HA"
h timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1; waitfor "$HL" "unclone" 90; sleep 3
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
SAVES="$HOME/.cache/underrail-test/runs/coopDh/prefix/pfx/drive_c/users/steamuser/Documents/My Games/Underrail/Saves"
printf 'wait 8\n' > "$HOST/Mods/WorksTest/menurun.txt"
h timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1; sleep 20
python3 "$HERE/coopsave.py" "$SAVES/$SAVE" Mira "$HOST/Mods/WorksTest/clone.char" >/dev/null
printf 'coop.hostsave %s %s\n' "$SAVE" "$PORT" > "$HOST/Mods/WorksTest/menurun.txt"; sleep 5
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
h "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1; j "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1
shot() { [ -z "$OUT" ] && return; h "$SKILL/shot.sh" "$OUT/$1-host.png" 50 >/dev/null; j "$SKILL/shot.sh" "$OUT/$1-join.png" 50 >/dev/null; }
printf 'works.var wt_god false\nwt.goto 19 3\n' > "$HA"; sleep 4; printf 'wt.put Mira 20 4\n' > "$HA"; sleep 6
printf 'wt.anger Waylon\n' > "$HA"; waitfor "$HL" "turn: " 30
# Each player's turn: End Turn (Space) on their own game, until everyone is down (or 3 minutes).
for i in $(seq 1 36); do
  grep -q "everyone is down" "$JL" && break
  turn=$(grep -E "WorksTest: turn: " "$HL" | tail -1 | sed 's/.*turn: \([^ ]*\).*/\1/')
  # (not for a player who is down: their turn must pass by itself)
  case "$turn" in asd) grep -q "asd is down" "$JL" || h "$SKILL/inp.sh" focus key 0x20 >/dev/null 2>&1 ;; Mira) grep -q "you're down" "$JL" || j "$SKILL/inp.sh" focus key 0x20 >/dev/null 2>&1 ;; esac
  sleep 5
done
sleep 6
printf 'works.findtext Load\n' > "$HA"; printf 'works.findtext Load\n' > "$JA"; sleep 3; shot 1-over
# The host loads a save from there (as its Load button would): everyone comes back into the new world.
n=$(grep -c "tester is in the world" "$HL")
printf 'wt.load %s\n' "$SAVE" > "$HA"; waitfor "$HL" "WorksTest: game loaded" 60
for k in $(seq 1 60); do [ "$(grep -c "tester is in the world" "$HL")" -gt "$n" ] && break; sleep 2; done; sleep 8
printf 'works.findtext Load\n' > "$JA"; sleep 3; shot 2-loaded
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE -- "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE -- "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E -- "$3" "$2" | cut -c1-160))"; else pass=$((pass+1)); fi; }
check "the joiner got the world"               "$HL" "Coop: tester is in the world"
check "the fight started"                       "$HL" "WorksTest: combat started"
check "a player went down"                      "$JL" "Coop: (asd is|you're) down until the fight is over"
# A downed player's turn passes at once (the next turn starts within 2 s; the test doesn't press End Turn for them).
dturn=$(awk -v down="$(grep -m1 -oE '^[0-9:]+ mods: Coop: asd is down' "$JL" | cut -c1-8)" 'function sec(t,  p) { split(t, p, ":"); return p[1] * 3600 + p[2] * 60 + p[3] } at != "" && /WorksTest: turn: / { print (sec($1) - sec(at) <= 2 ? "passed" : "waited"); exit } $1 > down && /WorksTest: turn: asd/ { at = $1 }' "$HL")
if [ "$dturn" != passed ]; then fail=$((fail+1)); echo "FAIL: the downed host's turn passes at once"; else pass=$((pass+1)); fi
check "everyone down: the joiner is told"       "$JL" "everyone is down: the game is over"
check "the host's death screen"                 "$HL" "works.findtext Load -> [1-9]"
check "the joiner's death screen"               "$JL" "works.findtext Load -> [1-9]"
never "nobody gets up behind the death screen"  "$JL" "is back up"
inworld=$(grep -c "tester is in the world" "$HL")
if [ "$inworld" -ge 2 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: after the host's load the joiner is back in the world (in the world $inworld time(s))"; fi
last=$(grep "works.findtext Load ->" "$JL" | tail -1)
if echo "$last" | grep -q -- "-> 0:"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: the joiner's death screen is gone after the load (got: $(echo "$last" | cut -c1-120))"; fi
check "nothing failed"                          "$HL" "mods: [0-9]+ game members checked"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op down test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
