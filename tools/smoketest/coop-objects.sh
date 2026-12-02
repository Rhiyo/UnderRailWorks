#!/usr/bin/env bash
# Co-op objects: what the host changes on the map reaches the joiner's copy (which has the map as the save had it): a
# lock picked open (the host's character with a lockpick, the game's own pick), a light switch flipped (the game's own
# toggle: what it lights follows), an object taken off the map (as one destroyed or set off), and a monitor the joiner's
# character uses showing its camera view on the joiner's screen.
#   tools/smoketest/coop-objects.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/coopobjects}"; need_save; PORT=27689; OUT="${SHOTS:-}"; [ -n "$OUT" ] && mkdir -p "$OUT"
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=coopOh "$@"; }
j() { TEST_GAME="$JOIN" RUN=coopOj "$@"; }
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks/UnderRailWorks.log" JL="$JOIN/UnderRailWorks/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"
coophost coopOh     # the host at its menu, hosting the save with Mira (gamecopy.sh)
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
h "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1; j "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1
shot() { h "$SKILL/shot.sh" "$OUT/$1-host.png" 50 >/dev/null; j "$SKILL/shot.sh" "$OUT/$1-join.png" 50 >/dev/null; }
shot() { [ -z "$OUT" ] && return; h "$SKILL/shot.sh" "$OUT/$1-host.png" 50 >/dev/null; j "$SKILL/shot.sh" "$OUT/$1-join.png" 50 >/dev/null; }
printf 'works.var wt_god true\nwt.goto 19 3\n' > "$HA"; sleep 4; printf 'wt.put Mira 17 3\n' > "$HA"; sleep 3
printf 'wt.objs\n' > "$JA"; sleep 2
# A lock: the locker at 10,8 (mechanical, unguarded), picked by the host.
printf 'wt.giveto asd devices\\lockpick 1\n' > "$HA"; sleep 2; printf 'wt.skill Lockpicking 150\n' > "$HA"; sleep 1; printf 'wt.goto 11 8\n' > "$HA"; sleep 6
printf 'wt.useon asd lockpick 1293e6cc\n' > "$HA"; waitfor "$HL" "lock attempt (opened|failed)" 20; sleep 2
# A monitor (16,1): used by the joiner's character, its camera view on the joiner's screen (the game shows it only to
# the player; the host passes it on).
printf 'wt.put Mira 17 2\n' > "$HA"; sleep 3; printf 'works.usables 15\n' > "$HA"; sleep 2
MON=$(grep 'usables:' "$HL" | tail -1 | tr ';' '\n' | grep '6acd573d' | grep -oE '[0-9a-f-]{36}'); printf 'coop.use %s\n' "$MON" > "$JA"; waitfor "$JL" "view: " 20; sleep 2
# A switch, and an object gone (the power box at 16,3).
printf 'wt.switch 83e3abe6\n' > "$HA"; sleep 2; printf 'wt.objremove 8b4e1ffb\n' > "$HA"; sleep 3
printf 'wt.objs\n' > "$HA"; printf 'wt.objs\n' > "$JA"; sleep 3
# A computer's dialog (the medical computer's; no speaker, its text built up over lines without their own, answers
# between "::" marks): on the joiner's screen, the host navigating.
printf 'wt.talk Mira interfacing\\sgs_medicalcomputer\n' > "$HA"; waitfor "$JL" "conversation: .*Welcome to South Gate" 15; sleep 1
h "$SKILL/inp.sh" focus key 0x31 >/dev/null 2>&1; waitfor "$JL" "conversation: .*Patient records" 15
h "$SKILL/inp.sh" focus key 0x33 >/dev/null 2>&1; sleep 2; h "$SKILL/inp.sh" focus key 0x33 >/dev/null 2>&1; waitfor "$HL" "dialog ended sgs_medicalComputer" 10     # back, exit
# The host's own character changes gear: a joiner's copy of it follows (HOSTSHEET).
printf 'wt.giveto asd armor\\jkktacticalvest 1\n' > "$HA"; sleep 2; printf 'wt.moveas asd bag:jkkTacticalVest|6000|1 slot:8\n' > "$HA"; sleep 9
printf 'wt.bagof asd\n' > "$JA"; sleep 3
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-200))"; fi; }
isnt() { if [ -n "$2" ] && ! echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-200))"; fi; }
j0=$(grep 'objs:' "$JL" | head -1); hN=$(grep 'objs:' "$HL" | tail -1); jN=$(grep 'objs:' "$JL" | tail -1)
check "the joiner got the world"                    "$HL" "Coop: tester is in the world"
is    "the joiner's copy starts with the locker locked and the switch off" "$j0" "1293e6cc Locker locked.*|83e3abe6 Light Switch off"
check "the host picks the locker"                   "$HL" "lock attempt opened"
is    "... and it's open on the joiner"             "$jN" "1293e6cc Locker open"
check "the host flips the switch"                   "$HL" "wt.switch 83e3abe6 -> switch Light Switch: True, now on"
is    "... and it's on on the joiner"               "$jN" "83e3abe6 Light Switch on"
isnt  "the power box is gone on the host"           "$hN" "8b4e1ffb"
isnt  "... and on the joiner"                       "$jN" "8b4e1ffb"
check "the joiner's character watches the monitor on the host" "$HL" "Coop: Mira watches Surveillance Monitor: shown to tester"
check "... and the joiner's screen shows its camera view" "$JL" "Coop: view: Surveillance Monitor True"
is    "the host's character's new gear shows on the joiner's copy" "$(grep 'bagof asd:' "$JL" | tail -1)" "Armor=jkkTacticalVest"
check "a computer's text reaches the joiner"       "$JL" "Coop: conversation: : ::Welcome to South Gate Station Medical Database"
check "... and follows the host's answer"          "$JL" "Coop: conversation: : ::Patient records:: \(3 answers\)"
check "... and ends with it"                       "$HL" "dialog ended sgs_medicalComputer"
check "nothing failed"                              "$HL" "mods: [0-9]+ game members checked"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op objects test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
