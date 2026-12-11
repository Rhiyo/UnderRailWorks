#!/usr/bin/env bash
# Co-op test: the joiner's copy agrees with the host's game (two game copies, headless, without Steam; the host and the
# joiner, Mira, in a co-op save in Station Alpha's level 5). Each part is a reported bug:
# 2. Both characters sent to one tile at once (#5): the host's game has one of them short of it; the joiner's copy
#    must show the same places once both stop (a copy still walking when the host's last place came is put there after
#    it stops). The door on the way at 21,22 (wt.doors, coop.watch) is open/closed alike on both.
#   tools/smoketest/coop-sync.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/coopsync}"; need_save
PORT=27710     # its own (co-op scripts can run at once); not Co-op's default 27650, so a real game here is never joined
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=csynch "$@"; }
j() { TEST_GAME="$JOIN" RUN=csyncj "$@"; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
waitcount() { local n=0; until [ "$(grep -cE "$2" "$1" 2>/dev/null)" -ge "$3" ] || [ $n -ge ${4:-60} ]; do sleep 1; n=$((n+1)); done; }
shot() { [ -n "${SHOTS:-}" ] && { mkdir -p "$SHOTS"; h "$SKILL/shot.sh" "$SHOTS/$1-host.png" >/dev/null 2>&1; j "$SKILL/shot.sh" "$SHOTS/$1-join.png" >/dev/null 2>&1; }; return 0; }
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks/UnderRailWorks.log" JL="$JOIN/UnderRailWorks/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"
hrun() { local n; n=$(grep -c "console: " "$HL"); printf '%s\n' "$*" > "$HA"; waitcount "$HL" "console: " $((n + 1)) 15; }
jrun() { local n; n=$(grep -c "console: " "$JL"); printf '%s\n' "$*" > "$JA"; waitcount "$JL" "console: " $((n + 1)) 15; }
ji() { j timeout 30 "$SKILL/inp.sh" "$@" >/dev/null 2>&1; }
hi() { h timeout 30 "$SKILL/inp.sh" "$@" >/dev/null 2>&1; }
last() { grep "$2" "$1" | tail -1; }

coophost csynch     # the host at its menu, hosting the save with Mira (gamecopy.sh)
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
hi focus move 640 300; ji focus move 640 300
hrun 'works.var wt_god true'; hrun 'wt.linelog'; jrun 'wt.linelog'

# --- 2. Both sent to one tile at once, through a door ---
# The corridor's door at 21,22: the host's character at 21,24, Mira at 21,23, both sent through it to 21,20.
hrun 'wt.goto 21 24'; sleep 1; hrun 'wt.put Mira 21 23'; sleep 2; hrun 'wt.doors'; jrun 'wt.doors'
hrun 'coop.watch Mira 14'; jrun 'coop.watch Mira 14'
printf 'wt.walkto asd 21 20\n' > "$HA"; printf 'coop.go 21 20\n' > "$JA"; sleep 12; shot 2-onetile
hrun 'wt.near'; jrun 'wt.near'
p2h=$(last "$HL" "WorksTest: near:"); p2j=$(last "$JL" "WorksTest: near:")
hrun 'wt.doors'; jrun 'wt.doors'
d2h=$(last "$HL" "WorksTest: doors:"); d2j=$(last "$JL" "WorksTest: doors:")
sleep 3; jrun 'wt.near'; p2j2=$(last "$JL" "WorksTest: near:")

hrun 'works.health'
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$3" "$2" | cut -c1-200))"; else pass=$((pass+1)); fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-300))"; fi; }
same() { if [ -n "$2" ] && [ "$2" = "$3" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (host: $(echo "$2" | cut -c1-250); joiner: $(echo "$3" | cut -c1-250))"; fi; }
check "the joiner got the world"                    "$HL" "Coop: tester is in the world"
# 2. one tile
pos() { echo "$1" | grep -oE "$2 at \{X:[0-9.]+ Y:[0-9.]+" | head -1 | sed 's/.*at //'; }
is    "both walked: one of them reached 21,20 on the host" "$p2h" "(asd|Mira) at \{X:21 Y:20 "
same  "the host's character stands where the host has it, on the joiner's copy" "$(pos "$p2h" asd)" "$(pos "$p2j2" asd)"
same  "Mira stands where the host has her, on the joiner's copy" "$(pos "$p2h" Mira)" "$(pos "$p2j2" Mira)"
door() { echo "$1" | grep -oE "at \{X:21 Y:22 Z:0\} (open|closed)"; }
same  "the door at 21,22 is open/closed alike on both" "$(door "$d2h")" "$(door "$d2j")"
never "no message failed on the joiner"             "$JL" "Coop: message (POSE|SPEED|JUMP)"
check "nothing failed to start (host)"              "$HL" "parts that didn't start: none"
never "no patch failed (host)"                      "$HL" "UnderRailWorks: patch .* failed"
never "no patch failed (joiner)"                    "$JL" "UnderRailWorks: patch .* failed"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op sync test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
