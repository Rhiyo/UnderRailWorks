#!/usr/bin/env bash
# Co-op looting: the joiner (Mira, in the host's save) opens a container nobody owns (as a click on it). The joiner gets
# the game's own loot window with the host's contents; Take all there moves the items into Mira's bag on the host and
# on the joiner (no rebuild of the joiner's character); a click on the floor closes the window, as walking away does
# in the game; opening it again shows it empty. An item the host takes meanwhile goes from the joiner's window too,
# one the host puts in shows up there, and the joiner dragging an item from their bag into it is done on the host.
#   tools/smoketest/coop-loot.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Underrail}"
WORK="${WORK:-$HOME/.cache/underrail-test/cooploot}"; SAVE="${SAVE:-dgg}"; PORT=27672; OUT="${SHOTS:-}"; [ -n "$OUT" ] && mkdir -p "$OUT"
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=coopLh "$@"; }
j() { TEST_GAME="$JOIN" RUN=coopLj "$@"; }
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks.log" JL="$JOIN/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$HOST/Mods/WorksTest/menurun.txt"
printf 'wait 3\nwt.clone\nwait 2\nwt.unclone\n' > "$HA"
h timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1; waitfor "$HL" "unclone" 90; sleep 3
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
SAVES="$HOME/.cache/underrail-test/runs/coopLh/prefix/pfx/drive_c/users/steamuser/Documents/My Games/Underrail/Saves"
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
# findtext on the joiner: how many controls show that text ($1), and the first one's middle on screen ($2: "x y").
found() { printf 'works.findtext Take all\n' > "$JA"; sleep 2; grep "works.findtext Take all ->" "$JL" | tail -1; }
printf 'works.var wt_god true\nwt.goto 19 3\n' > "$HA"; sleep 4; printf 'wt.put Mira 13 3\n' > "$HA"; sleep 6
printf 'wt.addto 0101e9bb currency\\StygianCoin\n' > "$HA"; sleep 2     # two items in the footlocker
printf 'coop.lootnear free\n' > "$JA"; waitfor "$HL" "Mira: use" 20; sleep 8
j "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1; shot 1-open
OPEN=$(found)
# The host takes one while the joiner has it open: the joiner's copy follows.
printf 'wt.boxcount 0101e9bb\n' > "$JA"; sleep 2; printf 'wt.takefrom 0101e9bb\n' > "$HA"; sleep 3; printf 'wt.boxcount 0101e9bb\n' > "$JA"; sleep 2
OPEN=$(found)
xy=$(echo "$OPEN" | grep -o ' at [0-9]* [0-9]*' | head -1 | sed 's/ at //')
[ -n "$xy" ] && j "$SKILL/inp.sh" focus click $xy >/dev/null 2>&1
waitfor "$HL" "Mira took " 20; sleep 4; shot 2-took
printf 'wt.bagof Mira\n' > "$HA"; printf 'wt.bag\n' > "$JA"; sleep 3
printf 'coop.lootnear free\n' > "$JA"; sleep 10; AGAIN=$(found); shot 3-again
# The host puts something in while the joiner has it open: their window shows it. Then the joiner drags the coin from
# their bag (the inventory window) into it: done on the host.
printf 'wt.putin 0101e9bb\n' > "$HA"; sleep 3; printf 'wt.boxcount 0101e9bb\n' > "$JA"; sleep 2
j "$SKILL/inp.sh" focus key 0x49 sleep 2000 ldown 890 255 move 895 258 move 880 262 move 850 280 move 750 300 move 600 330 move 400 370 move 200 400 move 165 405 move 160 400 sleep 300 lup 160 400 >/dev/null 2>&1
waitfor "$HL" "Mira put " 20; sleep 3; shot 3b-put
printf 'wt.bagof Mira\nwt.boxcount 0101e9bb\n' > "$HA"; printf 'wt.bag\nwt.boxcount 0101e9bb\n' > "$JA"; sleep 3
j "$SKILL/inp.sh" focus key 0x49 >/dev/null 2>&1; sleep 2
j "$SKILL/inp.sh" focus click 760 260 >/dev/null 2>&1; sleep 4; WALKED=$(found); shot 4-walked
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$3" "$2" | cut -c1-160))"; else pass=$((pass+1)); fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-160))"; fi; }
check "the joiner got the world"                 "$HL" "Coop: tester is in the world"
check "the host's Mira opens the container"     "$HL" "Coop: Mira: use .*: going"
never "the host's game opens no window of its own" "$HL" "container opened by asd"
is    "the joiner has the game's loot window"     "$OPEN" "-> [1-9].*/c15/"
check "the host's take reaches the joiner (2 items, then 1)" "$JL" "wt.boxcount 0101e9bb -> items 2"
c=$(grep "wt.boxcount 0101e9bb ->" "$JL" | sed -n 2p); if echo "$c" | grep -q "items 1"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: after the host's take the joiner's footlocker has 1 item (got: $c)"; fi
check "Take all: done on the host"              "$HL" "Coop: Mira took .* from Footlocker"
check "the host's Mira has it"                   "$HL" "bagof Mira: .*"
check "the joiner's Mira has it"                 "$JL" "console: wt.bag -> .+"
afterward() { if awk -v m="$2" -v p="$3" 'f && $0 ~ p { bad=1 } $0 ~ m { f=1 } END { exit !bad }' "$4"; then fail=$((fail+1)); echo "FAIL: $1 ($3 after $2)"; else pass=$((pass+1)); fi; }
# From the joiner's first look in the footlocker on (its log has no line of its own for a take or put).
afterward "no rebuild of the joiner's character while looting (takes, puts)" "wt.boxcount 0101e9bb -> items 2" "Mira placed [(]own sheet[)]" "$JL"
grep -q "wt.boxcount 0101e9bb -> items 2" "$JL" || { fail=$((fail+1)); echo "FAIL: the joiner never saw 2 items (the check above needs it)"; }
is    "opening it again shows the window"         "$AGAIN" "-> [1-9].*/c15/"
check "the host puts one in"                     "$HL" "wt.putin 0101e9bb -> put .*; items 1"
check "the joiner's window gets the host's put"  "$JL" "wt.boxcount 0101e9bb -> items 1"
check "the joiner's drag in: done on the host"   "$HL" "Coop: Mira put .* in Footlocker"
c=$(grep "wt.boxcount 0101e9bb ->" "$HL" | tail -1); is "the host's footlocker has both" "$c" "items 2"
c=$(grep "wt.boxcount 0101e9bb ->" "$JL" | tail -1); is "the joiner's footlocker has both" "$c" "items 2"
c=$(grep "wt.bagof Mira ->" "$HL" | tail -1); is "the host's Mira gave it away" "$c" "-> 0 items"
is    "walking away closes it"                    "$WALKED" "-> 0:"
check "nothing failed"                           "$HL" "mods: [0-9]+ game members checked"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op loot test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
