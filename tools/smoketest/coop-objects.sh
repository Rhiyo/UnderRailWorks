#!/usr/bin/env bash
# Co-op objects: what the host changes on the map reaches the joiner's copy (which has the map as the save had it): a
# lock picked open (the host's character with a lockpick, the game's own pick), a light switch flipped (the game's own
# toggle: what it lights follows), an object taken off the map (as one destroyed or set off), and a monitor the joiner's
# character uses showing its camera view on the joiner's screen. Things made during play: a bear trap laid by the host's
# character and one by the joined character reach the joiner's copy (Co-op's CoopCopies.SpawnCopy from a Snapshot, the
# same id; shown: coop.trapobjs) and go when disarmed; the joiner disarms one with a real click on its copy (DISARM).
# Scenery changed in place by the game's own map job "set tile
# formation modifiers" (coop.stfm) and its opacity (SetSceneryState, coop.objstate): the same on the copy
# (SceneryState). A map character a script takes away is gone there too. And what happens to a joined
# character standing on a tile whose blocking a script switches on (measured and logged: wt.at).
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
# Things made during play: a bear trap laid by the host's character (15,6) and one by the joined character (20,3, the
# host runs it as Mira, as a joiner's ability order does), each copied to the joiner's game with its id; the host's
# disarmed: gone there too.
printf 'wt.giveto asd traps\\beartrap 1\n' > "$HA"; sleep 1; printf 'wt.giveto Mira traps\\beartrap 1\n' > "$HA"; sleep 1
printf 'wt.goto 16 6\n' > "$HA"; sleep 3; printf 'wt.settrap asd 15 6\n' > "$HA"; waitfor "$JL" "mirror: Bear Trap.* made at 15" 25
printf 'wt.put Mira 21 3\n' > "$HA"; sleep 3; printf 'wt.settrap Mira 20 3\n' > "$HA"; waitfor "$JL" "mirror: Bear Trap.* made at 20" 25; sleep 1
printf 'coop.trapobjs asd Mira\n' > "$HA"; printf 'coop.trapobjs\n' > "$JA"; sleep 2
printf 'wt.cam 15 6\n' > "$JA"; sleep 2; shot trap
# A joiner arriving later (the world sent again): the traps come with the host's save, shown, and aren't copied twice.
printf 'coop.sendworld tester\n' > "$HA"; n=0; until [ "$(grep -c 'Coop: tester is in the world' "$HL")" -ge 2 ] || [ $n -ge 60 ]; do sleep 1; n=$((n+1)); done; sleep 3
printf 'coop.trapobjs\n' > "$JA"; sleep 2
printf 'wt.disarm\n' > "$HA"; waitfor "$JL" "mirror: Bear Trap \(player\) gone" 25
printf 'coop.trapobjs\n' > "$JA"; sleep 2
made1=$(grep -c 'mirror: Bear Trap.* made at' "$JL")
# The joiner disarms a trap copied during play with a real click on it (the copy can be clicked: DISARM, the host's
# game disarms it as Mira). The host's character lays one at 15,6 again; Mira stands at 13,7; the click goes to the
# middle of the trap's picture on the joiner's screen (coop.drawwatch: where its layer is drawn).
printf 'wt.giveto asd traps\\beartrap 1\n' > "$HA"; sleep 1; printf 'wt.skillof Mira Traps 100\n' > "$HA"; sleep 1
c0=$(grep -c "mirror: Bear Trap.* made at 15" "$JL")
printf 'wt.goto 16 6\n' > "$HA"; sleep 3; printf 'wt.settrap asd 15 6\n' > "$HA"
n=0; until [ "$(grep -c 'mirror: Bear Trap.* made at 15' "$JL")" -gt "$c0" ] || [ $n -ge 25 ]; do sleep 1; n=$((n+1)); done
printf 'wt.put Mira 13 7\n' > "$HA"; sleep 3
printf 'coop.trapobjs\n' > "$HA"; sleep 2
CT=$(grep 'console: coop.trapobjs' "$HL" | tail -1 | grep -oE '[0-9a-f]{8} Bear Trap \(player\) @15,6' | cut -c1-8)
printf 'coop.drawwatch %s\n' "$CT" > "$JA"; sleep 2; printf 'coop.drawwatch\n' > "$JA"; sleep 2
DW=$(grep 'console: coop.drawwatch ->' "$JL" | tail -1)
CX=$(echo "$DW" | grep -oE 'at \{X:[0-9]+ Y:[0-9]+ Width:[0-9]+ Height:[0-9]+' | head -1 | sed -E 's/at \{X:([0-9]+) Y:([0-9]+) Width:([0-9]+) Height:([0-9]+)/\1 \2 \3 \4/' | awk '{print $1 + int($3 / 2) - 2, $2 + int($4 / 2) - 2}')
g0=$(grep -cE "mirror: Bear Trap \(player\) gone" "$JL")
j "$SKILL/inp.sh" focus move ${CX:-640 360} sleep 600 click ${CX:-640 360} >/dev/null 2>&1
n=0; until [ "$(grep -cE 'mirror: Bear Trap \(player\) gone' "$JL")" -gt "$g0" ] || [ $n -ge 25 ]; do sleep 1; n=$((n+1)); done
g1=$(grep -cE "mirror: Bear Trap \(player\) gone" "$JL")
# Scenery a map script changes in place: the footlocker at 17,6 hidden (opacity 0, as the game's "set group
# visibility" job does): the joiner's copy follows.
printf 'coop.objstate 90e4be1d\n' > "$HA"; sleep 1
ST=$(grep 'console: coop.objstate 90e4be1d' "$HL" | tail -1 | sed 's/.*: //'); HIDE=$(echo "$ST" | awk -F'|' '{print $1"|"$2"|0|"$4}')
printf 'coop.objstate 90e4be1d %s\n' "$HIDE" > "$HA"; waitfor "$JL" "mirror: Footlocker 90e4be1d changed as on the host" 10
printf 'coop.objstate 90e4be1d\n' > "$HA"; printf 'coop.objstate 90e4be1d\n' > "$JA"; sleep 2
# What a script's blocking does to a joined character standing there: Mira on a bucket's tile walks off it (the
# control), then stands on it again, the game's own "set tile formation modifiers" job makes the bucket solid (codes
# 0,1,2, as a gate shutting), and the joiner orders the same walk; then the job clears it again.
printf 'wt.goto 12 4\n' > "$HA"; sleep 2; printf 'wt.jobject objects\\items\\bucket\n' > "$HA"; waitfor "$HL" "j: object objects.items.bucket" 10
BL=$(grep 'j: object objects.items.bucket' "$HL" | tail -1); BID=$(echo "$BL" | grep -oE 'id [0-9a-f]{8}' | cut -c4-); BX=$(echo "$BL" | sed -E 's/.* on ([0-9]+),([0-9]+):.*/\1/'); BY=$(echo "$BL" | sed -E 's/.* on ([0-9]+),([0-9]+):.*/\2/')
printf 'wt.freefrom %s %s\n' "$BX" "$BY" > "$HA"; waitfor "$HL" "freefrom $BX,$BY: " 10
TO=$(grep "freefrom $BX,$BY: " "$HL" | tail -1 | sed -E 's/.*: free ([0-9]+) ([0-9]+).*/\1 \2/'); TOC=$(echo "$TO" | tr ' ' ',')
printf 'wt.put Mira %s %s\n' "$BX" "$BY" > "$HA"; sleep 3; printf 'coop.go %s\n' "$TO" > "$JA"; waitfor "$HL" "Mira: go $TOC: " 10; sleep 5
printf 'wt.at Mira\n' > "$HA"; sleep 1
printf 'wt.put Mira %s %s\n' "$BX" "$BY" > "$HA"; sleep 3; printf 'coop.stfm %s 0,1,2\n' "$BID" > "$HA"; waitfor "$JL" "mirror: Bucket $BID changed as on the host" 10
printf 'coop.objstate %s\n' "$BID" > "$JA"; sleep 2; printf 'coop.go %s\n' "$TO" > "$JA"; sleep 6
printf 'wt.at Mira\n' > "$HA"; sleep 1; printf 'coop.stfm %s none\n' "$BID" > "$HA"; waitfor "$JL" "mirror: Bucket $BID changed as on the host: [^ ]*\|;0,1,2\|" 10
printf 'coop.objstate %s\n' "$BID" > "$HA"; printf 'coop.objstate %s\n' "$BID" > "$JA"; sleep 2
# A map character a script takes away on the host: gone on the joiner's copy too.
printf 'wt.despawnnpc\n' > "$HA"; sleep 3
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
check "the host's bear trap is copied to the joiner's game" "$HL" "object made here, sent to tester: Bear Trap \(player\) at 15"
check "... made there with the host's id"          "$JL" "mirror: Bear Trap \(player\) made at 15.5,6.5 \(as on the host\)"
check "the joined character's trap is shown to everyone" "$HL" "Bear Trap at 20,3: shown to everyone"
check "... and copied too"                         "$JL" "mirror: Bear Trap made at 20.5,3.5 \(as on the host\)"
jt=$(grep 'console: coop.trapobjs' "$JL" | head -1)
is    "both are shown on the joiner's copy"        "$jt" "Bear Trap \(player\) @15,6 discovered.*Bear Trap @20,3 discovered|Bear Trap @20,3 discovered.*Bear Trap \(player\) @15,6 discovered"
is    "a joiner arriving later gets both with the world" "$(grep 'console: coop.trapobjs' "$JL" | sed -n 2p)" "Bear Trap \(player\) @15,6 discovered.*Bear Trap @20,3 discovered|Bear Trap @20,3 discovered.*Bear Trap \(player\) @15,6 discovered"
is    "... not copied again"                       "$made1" "^2$"
check "the host disarms its trap"                   "$HL" "disarm command: True"
check "... and it's gone on the joiner's copy"     "$JL" "mirror: Bear Trap \(player\) gone \(as on the host\)"
is    "a trap copied during play is drawn as something to click on the joiner's screen (shown through what stands in front)" "$DW" "layer drawn x[0-9]+: .* fade True "
check "the joiner's click on it is a disarm for the host" "$HL" "Coop: Mira: disarm the trap at 15,6: going"
check "... the host's game disarms it as Mira"     "$HL" "ai: Mira uses Disarm Trap on Bear Trap"
is    "... and the copy goes"                      "$((g1 - g0))" "^1$"
is    "... no walk onto its tile instead"          "$(grep -c 'Coop: Mira: go 15,6' "$HL")" "^0$"
isnt  "... and only that one"                       "$(grep 'console: coop.trapobjs' "$JL" | tail -1)" "@15,6"
hs=$(grep 'objstate 90e4be1d' "$HL" | tail -1 | sed 's/.*: //'); js=$(grep 'objstate 90e4be1d' "$JL" | tail -1 | sed 's/.*: //')
is    "a map object hidden on the host"            "$hs" "^[^|]*\|;[0-9,]*\|0\|"
same() { if [ -n "$2" ] && [ "$2" = "$3" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (host: $2, joiner: $3)"; fi; }
same  "... and on the joiner's copy"              "$hs" "$js"
check "the game's map job makes the bucket solid"  "$HL" "stfm $BID Bucket .* -> [^ ]*\|;0,1,2\|"
check "... and the joiner's copy of it"            "$JL" "objstate $BID Bucket: [^ ]*\|;0,1,2\|"
check "the job clears it again"                    "$HL" "stfm $BID Bucket .*\|;0,1,2\|.* -> [^ ]*\|;\|"
same  "... and on the joiner's copy"              "$(grep "objstate $BID" "$HL" | tail -1 | sed 's/.*: //')" "$(grep "objstate $BID" "$JL" | tail -1 | sed 's/.*: //')"
is    "a joined character walks off the bucket's tile (control)" "$(grep -m1 -E "Mira couldn't walk|Mira: go $TOC" "$HL")" "Mira: go $TOC: walking"
check "... and, once the tile is solid under it (the walk is taken but nothing moves), from the nearest free tile" "$HL" "Mira couldn't walk from $BX,$BY: walks from"
isnt  "... and is off it after"                    "$(grep 'console: wt.at Mira' "$HL" | tail -1)" "at Mira $BX\.00,$BY\.00"
echo "measured: a joined character on a tile made solid: $(grep -E "Mira: go $TOC|Mira couldn.t walk|console: wt.at Mira" "$HL" | sed 's/^[^ ]* \[[^]]*\] //' | tr '\n' ';')"
check "a script's character taken away on the host" "$HL" "despawnnpc .*: True"
check "... is gone on the joiner's copy"           "$JL" "mirror: .* gone \(as on the host\): True"
check "nothing failed"                              "$HL" "mods: [0-9]+ game members checked"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op objects test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
