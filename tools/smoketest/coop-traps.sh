#!/usr/bin/env bash
# Co-op traps and mines set off by walking onto them, each against what single player does (the game's trap triggers
# don't look at who laid the trap: the player's own trap goes off on the player too; a mine hurts everyone near it, its
# layer counted as the attacker): a joined character walking (the joiner's own coop.go, Character.WalkTo on the host)
# onto a bear trap the host laid, one it laid itself and an NPC's bear trap and frag mine; the host walking onto the
# joined character's frag mine; an NPC walking onto the joined character's bear trap. On the joiner's screen the copy
# (CoopCopies.SpawnCopy) goes with the host's (OBJGONE), the hit is told and the health follows. wt_soft keeps everyone alive
# (a tenth of the damage); Traps skill 100 so frag mines can be laid. Tiles found with wt.freefrom away from Waylon.
#   tools/smoketest/coop-traps.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/cooptraps}"; need_save; PORT=27700; OUT="${SHOTS:-}"; [ -n "$OUT" ] && mkdir -p "$OUT"
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=coopTRh "$@"; }
j() { TEST_GAME="$JOIN" RUN=coopTRj "$@"; }
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks/UnderRailWorks.log" JL="$JOIN/UnderRailWorks/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"
coophost coopTRh     # the host at its menu, hosting the save with Mira (gamecopy.sh)
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
h "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1; j "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1
shot() { [ -z "$OUT" ] && return; h "$SKILL/shot.sh" "$OUT/$1-host.png" 50 >/dev/null; j "$SKILL/shot.sh" "$OUT/$1-join.png" 50 >/dev/null; }
hc() { printf '%s\n' "$@" > "$HA"; sleep 2; }
jc() { printf '%s\n' "$@" > "$JA"; sleep 2; }
free() { printf 'wt.freefrom %s %s\n' "$1" "$2" > "$HA"; waitfor "$HL" "freefrom $1,$2: " 10; grep "freefrom $1,$2: " "$HL" | tail -1 | sed -E 's/.*: free ([0-9]+) ([0-9]+).*/\1 \2/'; }
# Lay: that character next to the tile, then its trap or mine of that kind on it (UseAbility: a joiner's ability order).
# Waits (up to 30 s) until the zone lists a trap on that tile.
lay() { local who=$1 t=$2 kind=$3 n=0 at; at="@$(echo $t | tr ' ' ',')"; hc "wt.put $who $(free $t)"; sleep 2; hc "wt.settrap $who $t $kind"
    until [ $n -ge 15 ]; do hc 'coop.trapobjs'; grep 'console: coop.trapobjs' "$HL" | tail -1 | grep -q -- "$at " && break; n=$((n+1)); done; }
mark() { printf 'wt.logline === %s\n' "$1" > "$HA"; printf 'wt.logline === %s\n' "$1" > "$JA"; sleep 2; }
hc 'works.var wt_soft true' 'wt.skill Traps 100' 'wt.skillof Mira Traps 100'
hc 'wt.giveto asd traps\beartrap 2' 'wt.giveto asd traps\fragmine1 1' 'wt.giveto Mira traps\beartrap 2' 'wt.giveto Mira traps\fragmine1 1'
# Tiles each walk is known to reach (wt.freefrom's picks elsewhere in this zone were behind walls): a trap on A (29,24)
# walked onto from 29,22, B (25,22) from 25,20, C (24,18) from 24,16, D (24,12) from 24,10, E (32,20) from 30,20. A
# teleport of the host's character brings Mira along (forced movement): she is put in place after it.
step() { local who=$1 from=$2; hc "wt.put $who $from"; sleep 2; hc "wt.hp $who"; jc "wt.hp $who" 'coop.trapobjs'; }
after() { local who=$1; sleep 1; shot "$2"; sleep 7; hc "wt.at $who" "wt.hp $who" 'coop.trapobjs' 'wt.zoo'; jc "wt.hp $who" 'coop.trapobjs'; sleep 2; }
# (b) Mira walks (the joiner's order) onto the host's bear trap.
mark "b: Mira onto the host's bear trap"
lay asd "29 24" beartrap; hc 'wt.put asd 31 20'; step Mira "29 22"; hc 'coop.trapobjs asd Mira'
jc "coop.go 29 24"; after Mira b; sleep 12; hc 'wt.hp heal Mira'
# (c) Mira walks onto her own bear trap.
mark "c: Mira onto her own bear trap"
lay Mira "25 22" beartrap; step Mira "25 20"; hc 'coop.trapobjs asd Mira'
jc "coop.go 25 22"; after Mira c; sleep 12; hc 'wt.hp heal Mira'
# (d) The host walks onto Mira's frag mine.
mark "d: the host onto Mira's frag mine"
lay Mira "24 18" fragmine; step asd "24 16"; hc 'wt.put Mira 26 13'; hc 'coop.trapobjs asd Mira'
hc "wt.walkto asd 24 18"; after asd d; hc 'wt.hp asd,Mira'; jc 'wt.hp asd,Mira'; hc 'wt.hp heal asd,Mira'
# (a) An NPC's bear trap and frag mine (hidden from the players); Mira walks onto each: the bear trap with a real click
# on the joiner's screen where its tile is, the mine with coop.go.
mark "a: Mira onto an NPC's bear trap and frag mine"
hc "wt.neutral 30 10 creatures\\generichumans\\foundryworker Layer"
hc 'wt.giveto Layer traps\beartrap 1' 'wt.giveto Layer traps\fragmine1 1' 'wt.skillof Layer Traps 100'
lay Layer "32 20" beartrap; lay Layer "24 12" fragmine; hc 'wt.put Layer 30 10'; sleep 2
hc 'coop.trapobjs asd Mira Layer'
BT=$(grep 'console: coop.trapobjs asd Mira Layer' "$HL" | tail -1 | grep -oE '[0-9a-f]{8} Bear Trap @32,20' | cut -c1-8)
step Mira "30 20"; jc "wt.objscreen $BT"; sleep 1
PX=$(grep "console: wt.objscreen $BT" "$JL" | tail -1 | grep -oE ': [0-9]+ [0-9]+' | tail -1 | cut -c3-)
echo "the NPC's bear trap $BT on the joiner's screen at: $PX"
j "$SKILL/inp.sh" focus click $PX >/dev/null 2>&1; after Mira a1; sleep 12; hc 'wt.hp heal Mira'
step Mira "24 10"; jc "coop.go 24 12"; after Mira a2; hc 'wt.hp heal Mira'
# (e) An NPC walks onto Mira's bear trap.
mark "e: an NPC onto Mira's bear trap"
lay Mira "29 24" beartrap; hc 'wt.put Mira 26 13'; sleep 2
hc "wt.neutral 29 22 creatures\\generichumans\\foundryworker Walker"
hc 'wt.hp Walker,Mira'; hc "wt.walkto Walker 29 24"; after Walker e; hc 'wt.hp Walker,Mira'
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
# The part of a log between two marks (=== b: ... === c:); "end" for the last.
sec() { if [ "$3" = end ]; then sed -n "/=== $2:/,\$p" "$1"; else sed -n "/=== $2:/,/=== $3:/p" "$1"; fi; }
has() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
hb=$(sec "$HL" b c) jb=$(sec "$JL" b c) hcs=$(sec "$HL" c d) jcs=$(sec "$JL" c d) hd=$(sec "$HL" d a) jd=$(sec "$JL" d a)
ha=$(sec "$HL" a e) ja=$(sec "$JL" a e) he=$(sec "$HL" e end) je=$(sec "$JL" e end)
check "the joiner got the world"                      "$HL" "Coop: tester is in the world"
has "(b) the joiner's walk onto the host's bear trap sets it off: Mira hurt, the host's trap" "$hb" "resolved: Mira lost [0-9]+; attacker asd"
has "... she is caught (as the player in single player)" "$hb" "status applied trapped"
has "... the joiner is told"                          "$jb" "Coop: asd hit you for [0-9]+"
has "... and the copy goes on the joiner's screen"     "$jb" "mirror: Bear Trap \(player\) gone \(as on the host\)"
has "(c) her own bear trap goes off on her (as the player's own does)" "$hcs" "resolved: Mira lost [0-9]+; attacker Mira"
has "... the copy goes"                               "$jcs" "mirror: Bear Trap gone \(as on the host\)"
has "(d) the host walking onto the joined character's frag mine sets it off" "$hd" "resolved: asd lost [0-9]+"
has "... the mine is hers (Works: a player sheet's mine that isn't the player's)" "$hd" "resolved: asd lost [0-9]+; attacker Mira"
has "... the copy goes"                               "$jd" "mirror: Frag Mine gone \(as on the host\)"
has "... the host's health on the joiner's screen follows" "$jd" "hp: asd [0-8][0-9]/90"
has "(a) the joiner's click on the hidden NPC bear trap's tile walks her there" "$ha" "Mira: go 32,20: walking"
has "... it goes off on her (the NPC's)"              "$ha" "resolved: Mira lost [0-9]+; attacker Layer"
has "... the NPC's frag mine goes off on her"         "$(echo "$ha" | sed -n '/go 24,12/,$p')" "resolved: Mira lost [0-9]+; attacker Layer"
has "... the joiner is told"                          "$ja" "Coop: Layer hit you for [0-9]+"
has "... both copies go"                              "$(echo "$ja" | grep -c 'gone (as on the host)')" "^[2-9]"
has "... her health on the joiner's screen follows"   "$(echo "$ja" | grep 'console: wt.hp Mira' | tail -1)" "hp: Mira [0-8][0-9]/90"
has "(e) an NPC walking onto the joined character's bear trap sets it off: hers" "$he" "resolved: Walker lost [0-9]+; attacker Mira"
has "... the copy goes"                               "$je" "mirror: Bear Trap gone \(as on the host\)"
has "no trap left on the joiner's copy"               "$(grep 'console: coop.trapobjs' "$JL" | tail -1)" "traps: [[:space:]]*$"
check "nothing failed"                                "$HL" "mods: [0-9]+ game members checked"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op traps test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
