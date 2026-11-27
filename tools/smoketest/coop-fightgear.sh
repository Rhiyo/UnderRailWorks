#!/usr/bin/env bash
# Co-op gear in a fight (Waylon turned hostile): the game charges the player AP for an item from the bag into a weapon
# or quick slot, only with the AP for it. A joiner's equip happens on their copy (not in the fight) and goes to the
# host as their sheet: on their turn the host charges the game's cost (Mira's knife: 50 AP, as the host paid); off
# their turn it's refused, their copy put back. Taking their sheet keeps their place in the fight (their next turn's
# attack spends AP: the fight still finds them).
#   tools/smoketest/coop-fightgear.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Underrail}"
WORK="${WORK:-$HOME/.cache/underrail-test/coopfight}"; SAVE="${SAVE:-dgg}"; PORT=27680; OUT="${SHOTS:-}"; [ -n "$OUT" ] && mkdir -p "$OUT"
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=coopFh "$@"; }
j() { TEST_GAME="$JOIN" RUN=coopFj "$@"; }
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks.log" JL="$JOIN/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$HOST/Mods/WorksTest/menurun.txt"
printf 'wait 3\nwt.clone\nwait 2\nwt.unclone\n' > "$HA"
h timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1; waitfor "$HL" "unclone" 90; sleep 3
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
SAVES="$HOME/.cache/underrail-test/runs/coopFh/prefix/pfx/drive_c/users/steamuser/Documents/My Games/Underrail/Saves"
printf 'wait 8\n' > "$HOST/Mods/WorksTest/menurun.txt"
h timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1; sleep 20
python3 "$HERE/coopsave.py" "$SAVES/$SAVE" Mira "$HOST/Mods/WorksTest/clone.char" >/dev/null
printf 'coop.hostsave %s %s\n' "$SAVE" "$PORT" > "$HOST/Mods/WorksTest/menurun.txt"; sleep 5
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
h "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1; j "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1
shot() { h "$SKILL/shot.sh" "$OUT/$1-host.png" 50 >/dev/null; j "$SKILL/shot.sh" "$OUT/$1-join.png" 50 >/dev/null; }
shot() { [ -z "$OUT" ] && return; h "$SKILL/shot.sh" "$OUT/$1-host.png" 50 >/dev/null; j "$SKILL/shot.sh" "$OUT/$1-join.png" 50 >/dev/null; }
drag() { local who=$1; shift; $who "$SKILL/inp.sh" focus ldown $1 $2 move $(( $1 - 3 )) $(( $2 + 3 )) move $(( ($1 + $3) / 2 )) $(( ($2 + $4) / 2 )) move $(( $3 + 5 )) $(( $4 + 5 )) move $3 $4 sleep 300 lup $3 $4 >/dev/null 2>&1; }
turns() { grep -c "Mira's turn (tester)" "$HL"; }
# Until Mira's next turn (the host ends its own; the joiner ends theirs when told).
untilmine() { local want=$(( $(turns) + 1 )) n=0; until [ "$(turns)" -ge $want ] || [ $n -ge 90 ]; do grep -E 'turn: ' "$HL" | tail -1 | grep -q 'turn: asd' && h "$SKILL/inp.sh" focus move 640 300 key 0x20 >/dev/null 2>&1; sleep 3; n=$((n+3)); done; }
knife() { printf 'wt.bag\n' > "$JA"; sleep 2; local p=$(grep 'wt.bag ->' "$JL" | tail -1 | sed 's/.*-> //' | tr ',' '\n' | grep -n boningKnife | cut -d: -f1); echo $(( 890 + 42 * (${p:-1} - 1) )); }
printf 'works.var wt_god true\nwt.goto 19 3\n' > "$HA"; sleep 4; printf 'wt.put Mira 17 3\n' > "$HA"; sleep 5
printf 'wt.giveto Mira weapons\\boningknife 1\n' > "$HA"; sleep 2; printf 'wt.giveto Mira armor\\jkktacticalvest 1\n' > "$HA"; sleep 3
printf 'wt.anger Waylon\n' > "$HA"; sleep 3
untilmine; sleep 2
j "$SKILL/inp.sh" focus move 640 300 key 0x49 >/dev/null 2>&1; sleep 3; drag j $(knife) 255 720 410; sleep 8
printf 'wt.ap Mira\nwt.bagof Mira\n' > "$HA"; sleep 2; shot 1-mine
printf 'coop.end\n' > "$JA"; sleep 5
# Off their turn: the knife back into the bag (free), then into the slot again (refused).
drag j 720 410 1005 302; sleep 8; drag j $(knife) 255 720 410; sleep 9
printf 'wt.bagof Mira\n' > "$HA"; printf 'wt.bag\n' > "$JA"; sleep 3; shot 2-offturn
j "$SKILL/inp.sh" focus key 0x49 >/dev/null 2>&1
untilmine; sleep 2; printf 'wt.ap Mira\n' > "$HA"; sleep 2; printf 'coop.attack Waylon\n' > "$JA"; sleep 8; printf 'wt.ap Mira\n' > "$HA"; sleep 2
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-160))"; fi; }
check "the joiner got the world"                     "$HL" "Coop: tester is in the world"
check "Mira gets a turn"                             "$HL" "Coop: Mira's turn \\(tester\\)"
check "on her turn the knife costs the game's AP"    "$HL" "Coop: Mira: 1 weapon/quick slot\\(s\\) from the bag: [1-9][0-9]* AP"
is    "... the host's Mira holds it"                 "$(grep 'bagof Mira:' "$HL" | sed -n 1p)" "PrimaryWeapon=boningKnife"
is    "... and has the AP left after it"             "$(grep 'wt.ap Mira ->' "$HL" | sed -n 1p)" "ap Mira 0"
check "off her turn the knife is refused"            "$HL" "Coop: Mira: gear change refused: wait for your turn"
check "... the joiner is told"                       "$JL" "can't change weapons now: wait for your turn"
is    "... the host's Mira has it in her bag"        "$(grep 'bagof Mira:' "$HL" | tail -1)" "bag .*boningKnife"
is    "... and so does the joiner's copy"            "$(grep 'wt.bag ->' "$JL" | tail -1)" "boningKnife"
is    "her next turn starts with full AP"            "$(grep 'wt.ap Mira ->' "$HL" | sed -n 2p)" "ap Mira [1-9]"
c1=$(grep 'wt.ap Mira ->' "$HL" | sed -n 2p | grep -o '[0-9]*$'); c2=$(grep 'wt.ap Mira ->' "$HL" | sed -n 3p | grep -o '[0-9]*$')
if [ -n "$c1" ] && [ -n "$c2" ] && [ "$c2" -lt "$c1" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: her attack spends AP: the fight still finds her ($c1 -> $c2)"; fi
check "nothing failed"                               "$HL" "mods: [0-9]+ game members checked"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op fight gear test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
