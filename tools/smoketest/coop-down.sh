#!/usr/bin/env bash
# Co-op downed players and game over: the host (asd) and the joiner (Mira) in the host's save, Waylon turned hostile,
# both players just end their turns (Space). Each one Waylon takes to 0 is downed (stays incapacitated through the
# rest of a burst); a downed player's turn passes at once, the host's too; when both are down every screen shows the
# game's own death screen, and nobody gets up behind it; the host's Load button answers a real mouse click (#17). The
# host then loads a save: the joiner is back in that world. A downed player doesn't block NPCs' paths (#16, part A).
# Before that, lasting damage on a downed player (wt.sting: WorksTest's Works Sting, 5 damage each tick through
# Combat.Damage, as a poison ticks): outside a fight she stays down while it ticks and gets up once after it; in a fight
# the ticks come on her turns, her death refused, and when the fight ends with it still on she stays down until it stops
# (Combat.AttackResolved, Combat.Ended, StatusEffects.Add, ModStatus.Ticked).
#   tools/smoketest/coop-down.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/coopdown}"; need_save; PORT=27675; OUT="${SHOTS:-}"; [ -n "$OUT" ] && mkdir -p "$OUT"
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=coopDh "$@"; }
j() { TEST_GAME="$JOIN" RUN=coopDj "$@"; }
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks/UnderRailWorks.log" JL="$JOIN/UnderRailWorks/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"
coophost coopDh     # the host at its menu, hosting the save with Mira (gamecopy.sh)
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
h "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1; j "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1
shot() { [ -z "$OUT" ] && return; h "$SKILL/shot.sh" "$OUT/$1-host.png" 50 >/dev/null; j "$SKILL/shot.sh" "$OUT/$1-join.png" 50 >/dev/null; }
# A. Lasting damage outside a fight: Mira downed with Works Sting on her (wt.sting: 5 Bio damage each tick, every 5 s
#    here, through the game's damage). She stays down while it ticks (each tick's death refused: 1 health), and gets up
#    once, 6 s after the last tick, not in between (before: up at 3 s, downed again at the next ticks).
#    While she lies in the open doorway at 21,22, a neutral NPC walks from one side of it to the other: straight over
#    her tile (#16: a downed player blocked an enemy's way; while she's down her tiles' blocking and her footprint are
#    off), not round by the other door at 18,22.
waitcount() { local n=0; until [ "$(grep -cE "$2" "$1" 2>/dev/null)" -ge "$3" ] || [ $n -ge ${4:-60} ]; do sleep 1; n=$((n+1)); done; }
hrun() { local n; n=$(grep -c "console: " "$HL"); printf '%s\n' "$*" > "$HA"; waitcount "$HL" "console: " $((n + 1)) 15; }
hrun 'works.var wt_god true'; hrun 'wt.goto 21 24'; sleep 3; hrun 'wt.doors'
door=$(grep "WorksTest: doors:" "$HL" | tail -1 | grep -oE "[0-9a-f]{8} at \{X:21 Y:22 Z:0\} closed" | cut -c1-8)
[ -n "$door" ] && hrun "wt.toggledoor $door"; sleep 1
hrun 'wt.goto 31 24'; sleep 3; hrun 'wt.put Mira 21 22'; sleep 2; hrun 'wt.near'
printf 'wt.hurt Mira 999\nwt.sting Mira 3\n' > "$HA"; waitfor "$HL" "Coop: Mira is down" 10; sleep 1
hrun 'wt.neutral 21 24 creatures\generichumans\foundryworker Walker'; sleep 1
hrun 'coop.step Walker 21 22'
hrun 'coop.watch Walker 10'; hrun 'wt.walkto Walker 21 20'; waitfor "$HL" "watch: done" 15
waitfor "$HL" "Coop: Mira is back up" 45; sleep 1
hrun 'wt.kill Walker'; sleep 1; hrun 'wt.put Mira 31 23'; sleep 3
# B. A fight that ends with it still on: a rathound by the players (the host can't be hurt), Mira downed and stung for 2
#    turns; the host ends turns, the rathound is killed; Mira stays down after the fight until the sting has stopped.
n=$(grep -c "Coop: Mira is back up" "$HL")
printf 'wt.spawnat 33 22 creatures\\rathoundalpha\n' > "$HA"; waitfor "$HL" "WorksTest: combat started" 20; sleep 2
printf 'wt.hurt Mira 999\nwt.sting Mira 2\n' > "$HA"; sleep 2
for i in 1 2 3 4; do grep -q "WorksTest: turn: asd" "$HL" && h "$SKILL/inp.sh" focus key 0x20 >/dev/null 2>&1; sleep 4; done
printf 'wt.slay\n' > "$HA"
for i in $(seq 1 8); do grep -q "WorksTest: combat ended" "$HL" && break; h "$SKILL/inp.sh" focus key 0x20 >/dev/null 2>&1; sleep 3; done
for k in $(seq 1 30); do [ "$(grep -c "Coop: Mira is back up" "$HL")" -gt "$n" ] && break; sleep 1; done; sleep 1
cp "$HL" "$WORK/host-lasting.log"
# C. The game over.
printf 'works.var wt_god false\nwt.goto 19 3\n' > "$HA"; sleep 4; printf 'wt.put Mira 20 4\n' > "$HA"; sleep 6
jdown0=$(grep -c "you're down" "$JL"); adown0=$(grep -c "asd is down" "$JL")     # (Mira was down in A and B)
printf 'wt.anger Waylon\n' > "$HA"; waitfor "$HL" "turn: " 30
# Each player's turn: End Turn (Space) on their own game, until everyone is down (or 3 minutes).
for i in $(seq 1 36); do
  grep -q "everyone is down" "$JL" && break
  turn=$(grep -E "WorksTest: turn: " "$HL" | tail -1 | sed 's/.*turn: \([^ ]*\).*/\1/')
  # (not for a player who is down: their turn must pass by itself)
  case "$turn" in asd) [ "$(grep -c "asd is down" "$JL")" -gt "$adown0" ] || h "$SKILL/inp.sh" focus key 0x20 >/dev/null 2>&1 ;; Mira) [ "$(grep -c "you're down" "$JL")" -gt "$jdown0" ] || j "$SKILL/inp.sh" focus key 0x20 >/dev/null 2>&1 ;; esac
  sleep 5
done
sleep 6
printf 'works.findtext Load\ncoop.input\n' > "$HA"; printf 'works.findtext Load\ncoop.input\n' > "$JA"; sleep 3; shot 1-over
# The host's death screen answers a real click (#17: after both went down, the host first, its buttons did nothing):
# its Load button, where works.findtext found it, opens the game's load window over it.
lxy=$(grep "works.findtext Load ->" "$HL" | tail -1 | grep -oE '/ci3/afb/zt "Load" at [0-9]+ [0-9]+' | grep -oE '[0-9]+ [0-9]+$')
# (pressed and released 0.2 s apart: a click within one frame can be missed by any game)
if [ -n "$lxy" ]; then h "$SKILL/inp.sh" focus move 640 300 sleep 300 move $lxy sleep 300 ldown $lxy sleep 200 lup $lxy >/dev/null 2>&1; sleep 3; fi
printf 'works.findtext Load\nwt.windows\ncoop.input\n' > "$HA"; sleep 3; shot 1-clicked
# The host loads a save from there (as its Load button would): everyone comes back into the new world.
n=$(grep -c "tester is in the world" "$HL")
printf 'wt.load %s\n' "$SAVE" > "$HA"; waitfor "$HL" "WorksTest: game loaded" 60
for k in $(seq 1 60); do [ "$(grep -c "tester is in the world" "$HL")" -gt "$n" ] && break; sleep 2; done; sleep 8
printf 'works.findtext Load\n' > "$JA"; sleep 3; shot 2-loaded
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE -- "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE -- "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E -- "$3" "$2" | cut -c1-160))"; else pass=$((pass+1)); fi; }
# inorder <what> <log> <first> <then>: a line matching then comes after one matching first.
inorder() { if awk -v a="$3" -v b="$4" '$0 ~ a { f=1; next } f && $0 ~ b { ok=1 } END { exit !ok }' "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 ($4 after $3)"; fi; }
check "the joiner got the world"               "$HL" "Coop: tester is in the world"
check "the fight started"                       "$HL" "WorksTest: combat started"
check "a player went down"                      "$JL" "Coop: (asd is|you're) down until the fight is over"
# A downed player's turn passes at once (the next turn starts within 2 s; the test doesn't press End Turn for them).
dturn=$(awk -v down="$(grep -m1 -oE '^[0-9:.]+ \[[A-Za-z ]+\] mods: Coop: asd is down' "$JL" | cut -c1-12)" 'function sec(t,  p) { split(t, p, ":"); return p[1] * 3600 + p[2] * 60 + p[3] } at != "" && /WorksTest: turn: / { print (sec($1) - sec(at) <= 2 ? "passed" : "waited"); exit } $1 > down && /WorksTest: turn: asd/ { at = $1 }' "$HL")
# (Not reached when the enemy downs both in one turn: the game is over before the host's next turn.)
if [ -z "$dturn" ]; then echo "note: the downed host's turn: not reached (both went down in one enemy turn)"
elif [ "$dturn" != passed ]; then fail=$((fail+1)); echo "FAIL: the downed host's turn passes at once"; else pass=$((pass+1)); fi
check "everyone down: the joiner is told"       "$JL" "everyone is down: the game is over"
check "the host's death screen"                 "$HL" "works.findtext Load -> [1-9]"
check "the joiner's death screen"               "$JL" "works.findtext Load -> [1-9]"
clicked=$(grep "works.findtext Load ->" "$HL" | sed -n 2p)
if [ -n "$lxy" ] && ! echo "$clicked" | grep -q "/ci3/afb/"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: a click on the host's Load button closes its death screen for the load window (button at ${lxy:-?}; after: $(echo "$clicked" | cut -c1-200))"; fi
if awk '/everyone is down/ { f=1 } f && /is back up/ { found=1 } END { exit !found }' "$JL"; then fail=$((fail+1)); echo "FAIL: nobody gets up behind the death screen"; else pass=$((pass+1)); fi
# A. lasting damage outside a fight (the host's log up to the fight's start)
L="$WORK/host-lasting.log"
a=$(awk '/WorksTest: combat started/ { exit } { print }' "$L")
check "a lasting effect on a downed player ticks, her death refused (1 health left)" <(echo "$a") "WorksTest: sting Mira: 1 -> 1,"
check "... she stays down while it ticks"           <(echo "$a") "Coop: Mira stays down: hurt"
downs=$(echo "$a" | grep -c "Coop: Mira is down"); ups=$(echo "$a" | grep -c "Coop: Mira is back up")
if [ "$downs" -eq 1 ] && [ "$ups" -eq 1 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: ... down once and up once outside the fight (down $downs, up $ups)"; fi
lastTick=$(echo "$a" | grep -n "WorksTest: sting Mira:" | tail -1 | cut -d: -f1); up=$(echo "$a" | grep -n "Coop: Mira is back up" | head -1 | cut -d: -f1)
if [ -n "$lastTick" ] && [ -n "$up" ] && [ "$up" -gt "$lastTick" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: ... up only after its last tick (last tick line ${lastTick:-none}, up line ${up:-none})"; fi
# B. a fight that ends with it still on
b=$(awk '/WorksTest: combat started/ { f=1 } f { print }' "$L")
check "in a fight her turns tick it, her death refused" <(echo "$b") "WorksTest: sting Mira: 1 -> 1,"
# (Measured: each tick's damage takes the game's incapacitation off and Co-op puts it back in the same frame.)
awake=$(echo "$b" | awk 'function ms(t,  p) { split(t, p, ":"); return (p[1] * 3600 + p[2] * 60 + p[3]) * 1000 }
  /WorksTest: died: Rathound/ { exit } /status removed incapacitated/ { off = ms($1) } off && /status applied incapacitated/ { d = ms($1) - off; if (d > m) m = d; off = 0 } END { print off ? 99999 : m + 0 }')
if [ "$awake" -le 100 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: ... the ticks don't wake her (incapacitation back within $awake ms)"; fi
inorder "the fight over: she stays down (hurt while down)" <(echo "$b") "WorksTest: died: Rathound" "Coop: Mira stays down: hurt"
inorder "... and gets up after it"                   <(echo "$b") "Coop: Mira stays down: hurt" "Coop: Mira is back up"
never "a lasting effect never kills a downed player" "$L" "WorksTest: died: Mira|Coop: Mira died"
inworld=$(grep -c "tester is in the world" "$HL")
if [ "$inworld" -ge 2 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: after the host's load the joiner is back in the world (in the world $inworld time(s))"; fi
last=$(grep "works.findtext Load ->" "$JL" | tail -1)
if echo "$last" | grep -q -- "-> 0:"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: the joiner's death screen is gone after the load (got: $(echo "$last" | cut -c1-120))"; fi
# A. the NPC's way over the downed player's tile
w16=$(grep -E "watch: Walker " "$HL")
over=$(echo "$w16" | awk '{ split($8, p, ","); if (p[1] > 20.4 && p[1] < 21.6 && p[2] > 21.5 && p[2] < 22.5) { print "over"; exit } }')
round=$(echo "$w16" | awk '{ split($8, p, ","); if (p[1] < 19.6) { print "round"; exit } }')
reached=$(echo "$w16" | tail -2 | grep -oE "Walker 21\.[0-9]+,20\.[0-9]+")
# (a step on her tile: the path finding's answer for the NPC; standing there she blocks it: "a", measured)
st=$(grep "step: Walker at 21,22" "$HL" | tail -1)
if echo "$st" | grep -q "step: Walker at 21,22: c "; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: a downed player's tile is a free step for an NPC (got: $(echo "$st" | cut -c1-200))"; fi
if grep -q "near: .*Mira at {X:21 Y:22 " "$HL" && [ "$over" = over ] && [ -z "$round" ] && [ -n "$reached" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: an NPC walks over the tile of a downed player in a doorway (over: ${over:-no}, round by the other door: ${round:-no}, reached: ${reached:-no}; $(grep "near: " "$HL" | head -1 | grep -oE "Mira at \{[^}]*\}"))"; fi
check "nothing failed"                          "$HL" "mods: [0-9]+ game members checked"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op down test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
