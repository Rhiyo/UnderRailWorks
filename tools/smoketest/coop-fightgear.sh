#!/usr/bin/env bash
# Co-op gear in a fight (Waylon turned hostile): the game charges the player AP for an item from the bag into a weapon
# or quick slot, only with the AP for it. A joiner's equip happens on their copy (not in the fight) and goes to the
# host as a move (MOVE): off their turn it's refused; on their turn the host makes it as the game makes the player's
# (Works' ItemMoves.MoveAs: the game's checks and AP cost (Mira's knife: 50 AP, as the host paid; unspent AP carries over, up to 10). Her next turn starts with her full AP and MP, and her attack spends AP
# (the fight still finds her after her sheet was swapped).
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
# Until Mira's turn number $1 has started (the host ends its own; the joiner ends theirs when told).
untilmine() { local want=$1 n=0; until [ "$(turns)" -ge $want ] || [ $n -ge 90 ]; do grep -E 'turn: ' "$HL" | tail -1 | grep -q 'turn: asd' && h "$SKILL/inp.sh" focus move 640 300 key 0x20 >/dev/null 2>&1; sleep 3; n=$((n+3)); done; }
# The joiner's inventory open (I toggles it: only when its Sort button isn't there).
inv() { printf 'works.findtext Sort\n' > "$JA"; sleep 2; grep 'works.findtext Sort ->' "$JL" | tail -1 | grep -q -- '-> [1-9]' || { j "$SKILL/inp.sh" focus move 640 300 key 0x49 >/dev/null 2>&1; sleep 3; }; }
knife() { printf 'wt.bag\n' > "$JA"; sleep 2; local p=$(grep 'wt.bag ->' "$JL" | tail -1 | sed 's/.*-> //' | tr ',' '\n' | grep -n boningKnife | cut -d: -f1); echo $(( 890 + 42 * (${p:-1} - 1) )); }
printf 'works.var wt_god true\nwt.goto 19 3\n' > "$HA"; sleep 4; printf 'wt.put Mira 17 3\n' > "$HA"; sleep 5
printf 'wt.giveto Mira weapons\\boningknife 1\n' > "$HA"; sleep 2; printf 'wt.giveto Mira armor\\jkktacticalvest 1\n' > "$HA"; sleep 3
# Until the joiner has them (the host's sheet with the gifts rebuilds their character: not in the middle of a drag).
n=0; until grep 'wt.bag ->' "$JL" 2>/dev/null | tail -1 | grep -q 'jkkTacticalVest' || [ $n -ge 30 ]; do printf 'wt.bag\n' > "$JA"; sleep 3; n=$((n+3)); done; sleep 2
printf 'wt.anger Waylon\n' > "$HA"; sleep 5
# Off her turn first: on the host's turn (it waits for the host; hers is ended if it comes first), the knife from the
# bag into the slot, refused.
n=0; until grep -E 'turn: ' "$HL" | tail -1 | grep -q 'turn: asd' || [ $n -ge 90 ]; do grep -E 'turn: ' "$HL" | tail -1 | grep -q 'turn: Mira' && printf 'coop.end\n' > "$JA"; sleep 3; n=$((n+3)); done
inv; drag j $(knife) 255 720 410; sleep 9
printf 'wt.bagof Mira\n' > "$HA"; printf 'wt.bag\n' > "$JA"; sleep 3; shot 1-offturn
# On her turn: the same costs the game's AP.
untilmine $(( $(turns) + 1 )); sleep 2
inv; drag j $(knife) 255 720 410; sleep 8
printf 'wt.ap Mira\nwt.bagof Mira\n' > "$HA"; sleep 2; shot 2-mine
printf 'coop.end\n' > "$JA"; sleep 3
# Her next turn: her full AP and MP (her sheet was swapped twice in the fight), and her attack spends AP.
untilmine $(( $(turns) + 1 )); sleep 2; printf 'wt.ap Mira\n' > "$HA"; sleep 2; printf 'coop.attack Waylon\n' > "$JA"; sleep 8; printf 'wt.ap Mira\n' > "$HA"; sleep 2
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
never() { if grep -qE "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$3" "$2" | cut -c1-160))"; else pass=$((pass+1)); fi; }
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-160))"; fi; }
check "the joiner got the world"                     "$HL" "Coop: tester is in the world"
check "Mira gets a turn"                             "$HL" "Coop: Mira's turn \\(tester\\)"
check "on her turn the host makes the move (the game's own)" "$HL" "Coop: Mira: move bag:boningKnife[^ ]* -> slot:[0-9]+: done"
is    "... the host's Mira holds it"                 "$(grep 'bagof Mira:' "$HL" | sed -n 2p)" "PrimaryWeapon=boningKnife"
num() { tr -dc '0-9'; }
start=$(grep "Mira's turn (tester)" "$HL" | sed -n 2p | sed 's/.*(AP \([0-9]*\),.*/\1/' | num)
left=$(grep 'wt.ap Mira ->' "$HL" | sed -n 1p | sed 's/.*ap Mira //' | num)
if [ -n "$start" ] && [ -n "$left" ] && [ "$left" -lt "$start" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: ... the game charges her AP for it (turn $start, left $left)"; fi
check "off her turn the knife is refused"            "$HL" "Coop: Mira: move bag:boningKnife[^ ]* -> slot:[0-9]+: wait for your turn"
check "... the joiner is told"                       "$JL" "can't move that: wait for your turn"
is    "... the host's Mira has it in her bag"        "$(grep 'bagof Mira:' "$HL" | sed -n 1p)" "bag .*boningKnife"
is    "... and so does the joiner's copy"            "$(grep 'wt.bag ->' "$JL" | tail -1)" "boningKnife"
c=$(grep "Mira's turn (tester)" "$HL" | tail -1); is "her next turn starts with her full AP and MP (sheets swapped in the fight)" "$c" "AP ([5-9][0-9]), MP 30"
c1=$(grep 'wt.ap Mira ->' "$HL" | sed -n 2p | sed 's/.*ap Mira //' | num); c2=$(grep 'wt.ap Mira ->' "$HL" | sed -n 3p | sed 's/.*ap Mira //' | num)
if [ -n "$c1" ] && [ -n "$c2" ] && [ "$c2" -lt "$c1" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: her attack spends AP: the fight still finds her ($c1 -> $c2)"; fi
never "the joined character can always be exported (no window left holding it)" "$HL" "can.t export"
check "nothing failed"                               "$HL" "mods: [0-9]+ game members checked"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op fight gear test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
