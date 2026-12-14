#!/usr/bin/env bash
# Co-op test: the group kept together (CoopTogether.cs; two game copies, headless, without Steam; the host and the
# joiner, Mira, in a co-op save in Station Alpha's level 5).
# 1. Forced movement moves everyone: the host's character put somewhere else at once (wt.goto / wt.put:
#    Character.TeleportTo, the call the game's scripts place a character with; CoopGame.Teleported) brings Mira onto a
#    free tile next to it, her walk called off, at once on the joiner's screen too (their view goes along); into
#    another area of the zone (coop.teleport: CoopGame.TeleportTo) the joiner gets the world again. Mira moved alone
#    brings nobody.
# 2. Gather on combat (Combat.Started, CoopGame.CombatInitiator): a fight the joiner starts brings the host's character
#    to Mira; one an enemy starts on the host brings Mira, on the side away from the enemy, before the first turn;
#    with everyone within 10 tiles nobody is moved; a downed Mira is brought too and gets up after the fight.
# 3. A script's zone change (the zone's elevator: its conversation's answer "Level 1" transfers the player) with
#    Mira 20 tiles away isn't refused (Co-op's travel rule asks only exits walked onto): everyone arrives together.
#    (TODO: the test zone has no exit tile to another zone, so the refused case, an exit walked onto with a player
#    far away: "party: asd can't EnterZone", isn't run here; coop-play.sh's exit at 15,8 is one within its zone.)
#   tools/smoketest/coop-together.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/cooptogether}"; need_save
PORT=27696     # its own (co-op scripts can run at once); not Co-op's default 27650, so a real game here is never joined
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=cooptgh "$@"; }
j() { TEST_GAME="$JOIN" RUN=cooptgj "$@"; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
# waitcount <file> <regex> <count> [seconds]: until that many lines match.
waitcount() { local n=0; until [ "$(grep -cE "$2" "$1" 2>/dev/null)" -ge "$3" ] || [ $n -ge ${4:-60} ]; do sleep 1; n=$((n+1)); done; }
shot() { [ -n "${SHOTS:-}" ] && { mkdir -p "$SHOTS"; h "$SKILL/shot.sh" "$SHOTS/$1-host.png" >/dev/null 2>&1; j "$SKILL/shot.sh" "$SHOTS/$1-join.png" >/dev/null 2>&1; }; return 0; }
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks/UnderRailWorks.log" JL="$JOIN/UnderRailWorks/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"
# hrun / jrun <console line>: one line on the host / the joiner, waiting for its result.
hrun() { local n; n=$(grep -c "console: " "$HL"); printf '%s\n' "$*" > "$HA"; waitcount "$HL" "console: " $((n + 1)) 15; }
jrun() { local n; n=$(grep -c "console: " "$JL"); printf '%s\n' "$*" > "$JA"; waitcount "$JL" "console: " $((n + 1)) 15; }
ji() { j timeout 30 "$SKILL/inp.sh" "$@" >/dev/null 2>&1; }
hi() { h timeout 30 "$SKILL/inp.sh" "$@" >/dev/null 2>&1; }

coophost cooptgh     # the host at its menu, hosting the save with Mira (gamecopy.sh)
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
hi focus move 640 300; ji focus move 640 300
hrun 'works.var wt_god true'; hrun 'wt.linelog'; jrun 'wt.linelog'
hrun 'wt.areas'; hrun 'wt.near'
# endfight: the host's combat key (Enter) until the fight is over.
endfight() { local n; n=$(grep -c "WorksTest: combat ended" "$HL"); for k in 1 2 3 4 5; do hi focus key 0x0D; waitcount "$HL" "WorksTest: combat ended" $((n + 1)) 4; [ "$(grep -c "WorksTest: combat ended" "$HL")" -gt "$n" ] && break; done; sleep 1; }
hnear() { hrun 'wt.near'; grep "WorksTest: near:" "$HL" | tail -1; }
jnear() { jrun 'wt.near'; grep "WorksTest: near:" "$JL" | tail -1; }

# --- 1. Forced movement ---
# Mira walks off (wt.farwalk: Character.WalkTo, what a joiner's click orders), and while she walks the host's
# character is put far away.
jrun 'wt.cam 31 22'; sleep 1; shot 0-start
printf 'wt.farwalk Mira\nwait 0.7\nwt.near\nwt.goto 12 22\n' > "$HA"; waitfor "$JL" "Coop: jump: Mira" 15; sleep 1; shot 1-moved
h0=$(grep "WorksTest: near:" "$HL" | tail -1)
h1=$(hnear); j1=$(jnear); jrun 'wt.cam'; sleep 3; h1b=$(hnear); j1b=$(jnear)
# Into another area of the zone (WorksTest's "room"), and back.
n=$(grep -c "tester is in the world" "$HL")
hrun 'coop.teleport asd 2 2 room'; waitcount "$HL" "tester is in the world" $((n + 1)) 30; sleep 4; shot 2-room
h2=$(hnear); j2=$(jnear)
hrun 'coop.teleport asd 31 24 StationAlpha-Level5'; waitcount "$HL" "tester is in the world" $((n + 2)) 30; sleep 4; shot 3-back
h3=$(hnear); j3=$(jnear)

# --- 2. Gather on combat ---
# A: the joiner starts it, the host far away. (Mira put next to Waylon: moved alone, nobody follows.)
hrun 'wt.put Mira 20 3'; sleep 2
jrun 'coop.attack Waylon'; waitfor "$HL" "Coop: a fight started" 20; waitfor "$HL" "WorksTest: turn: " 10; sleep 2; shot 4-fight-a
hA=$(hnear); jA=$(jnear)
hrun 'wt.kill Waylon'; sleep 2; endfight
# B: an enemy starts it on the host, Mira far away.
hrun 'wt.put Mira 31 23'; sleep 2
n=$(grep -c "Coop: a fight started" "$HL")
hrun 'wt.spawnat 21 2 creatures\rathoundalpha'; waitcount "$HL" "Coop: a fight started" $((n + 1)) 20; sleep 2; shot 5-fight-b
hB=$(hnear); jB=$(jnear)
hrun 'wt.kill Rathound Alpha'; sleep 2; endfight
# C: everyone near: nobody is moved.
hrun 'wt.spawnat 21 2 creatures\rathoundalpha'; waitcount "$HL" "Coop: a fight started" $((n + 2)) 20; sleep 2
hrun 'wt.kill Rathound Alpha'; sleep 2; endfight
# D: Mira down (out of a fight she gets up after 3 s) and far away when a fight starts.
hrun 'wt.put Mira 31 23'; sleep 2
printf 'wt.hurt Mira 9999\nwt.spawnat 21 2 creatures\\rathoundalpha\n' > "$HA"; waitcount "$HL" "Coop: a fight started" $((n + 3)) 20; sleep 5
hD=$(hnear)
hrun 'wt.kill Rathound Alpha'; sleep 2; endfight; sleep 2

refusals=$(grep -c "party: asd can't EnterZone" "$HL")

# --- 3. The zone's elevator (its conversation's transfer: a script's zone change) with Mira far away ---
hrun 'wt.goto 25 2'; sleep 2; hrun 'wt.put Mira 31 23'; sleep 2; hE=$(hnear)
nl=$(grep -c "WorksTest: line" "$HL"); w=$(grep -c "tester is in the world" "$HL")
hrun 'wt.use asd 2b06d453'; waitcount "$HL" "WorksTest: line" $((nl + 1)) 15; sleep 2; shot 6-elevator
hi focus key 0x31; waitfor "$HL" "saves: zone loaded: LU-SouthGateStation" 60     # answer 1: Level 1
waitcount "$HL" "tester is in the world" $((w + 1)) 40; sleep 3; shot 7-travelled
h4=$(hnear); j4=$(jnear)
hrun 'works.health'
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$3" "$2" | cut -c1-200))"; else pass=$((pass+1)); fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-300))"; fi; }
# inorder <name> <file> <first> <then>: both lines, the first one's first before the second one's first.
inorder() { local a b; a=$(grep -nE "$3" "$2" | head -1 | cut -d: -f1); b=$(grep -nE "$4" "$2" | head -1 | cut -d: -f1); if [ -n "$a" ] && [ -n "$b" ] && [ "$b" -gt "$a" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3, then: $4)"; fi; }
# msbetween <file> <first regex> <second regex>: milliseconds from the first line matching the first to the first matching the second.
msbetween() { awk -v a="$2" -v b="$3" 'function ms(t,  p) { split(t, p, ":"); return (p[1] * 3600 + p[2] * 60 + p[3]) * 1000 } !ta && $0 ~ a { ta = ms($1) } ta && !tb && $0 ~ b { tb = ms($1) } END { print (ta && tb) ? int(tb - ta) : -1 }' "$1"; }
check "the joiner got the world"                    "$HL" "Coop: tester is in the world"
check "the zone has a second area"                  "$HL" "WorksTest: area room 5x5"
# 1. forced movement
check "Mira was ordered to walk some way"            "$HL" "WorksTest: farwalk: Mira from 31,23 to [0-9]+,[0-9]+ \\(([4-9]|1[0-9]) steps\\): True"
is    "... and was on her way when the host's character was moved" "$h0" "Mira at \\{X:[0-9]+\\.[0-9]+ |Mira at \\{X:[0-9]+ Y:[0-9]+\\.[0-9]+ "
check "Co-op sees the host's character put somewhere at once" "$HL" "Coop: teleported: asd from 31,24 \\(StationAlpha-Level5\\) to 12,2[12] \\(StationAlpha-Level5\\)"
check "... Co-op brings everyone along"             "$HL" "Coop: the host's character was moved at once to 12,2[12] \\(from 31,24\\): everyone comes along"
check "... Mira onto a free tile next to it"        "$HL" "Coop: moved: Mira from [0-9]+,[0-9]+ to 1[123],2[0-3], next to asd at 12,2[12]"
is    "... on the host both stand there"            "$h1" "asd at \\{X:12 Y:2[12] Z:0\\}.*Mira at \\{X:1[123] Y:2[0-3] Z:0\\}"
is    "... 3 s later still (her walk was called off)" "$h1b" "Mira at \\{X:1[123] Y:2[0-3] Z:0\\}"
check "the joiner's copy is told at once"           "$JL" "Coop: jump: Mira to 1[123],2[0-3] \\(my character: the view goes along\\)"
ms=$(msbetween "$HL" "Coop: moved: Mira from" "x^"); t1=$(grep -m1 "Coop: moved: Mira from" "$HL" | cut -c1-12); t2=$(grep -m1 "Coop: jump: Mira" "$JL" | cut -c1-12)
d=$(awk -v a="$t1" -v b="$t2" 'function ms(t,  p) { split(t, p, ":"); return (p[1] * 3600 + p[2] * 60 + p[3]) * 1000 } BEGIN { print int(ms(b) - ms(a)) }')
if [ -n "$t1" ] && [ -n "$t2" ] && [ "$d" -ge 0 ] && [ "$d" -le 500 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: the joiner sees the move within 0.5 s (host $t1, joiner $t2)"; fi
is    "... both stand there on the joiner's copy"   "$j1" "Mira at \\{X:1[123] Y:2[0-3] Z:0\\}.*asd at \\{X:12 Y:2[12] Z:0\\}"
is    "... and 3 s later (no stale walk there either)" "$j1b" "Mira at \\{X:1[123] Y:2[0-3] Z:0\\}"
check "... the joiner's view went with Mira"        "$JL" "WorksTest: camera \\{X:1[1-4](\\.5)? Y:2[0-3](\\.5)?\\}"
check "... and the joiner is told why"              "$JL" "Coop: you were brought along with asd"
check "into another area: Co-op sees it"            "$HL" "Coop: teleported: asd from 12,2[12] \\(StationAlpha-Level5\\) to 2,2 \\(room\\)"
check "... Mira is brought into that area"          "$HL" "Coop: teleported: Mira from 1[123],2[0-3] \\(StationAlpha-Level5\\) to [0-4],[0-4] \\(room\\)"
is    "... both in the room on the host"            "$h2" "asd at \\{X:2 Y:2 Z:0\\}.*Mira at \\{X:[0-4] Y:[0-4] Z:0\\}"
is    "... and on the joiner's copy (the world sent again)" "$j2" "Mira at \\{X:[0-4] Y:[0-4] Z:0\\}.*asd at \\{X:2 Y:2 Z:0\\}"
is    "back into the first area: both there on the host" "$h3" "asd at \\{X:31 Y:24 Z:0\\}.*Mira at \\{X:(29|30|31|32|33) Y:2[1-6] Z:0\\}"
is    "... and on the joiner's copy"                "$j3" "Mira at \\{X:(29|30|31|32|33) Y:2[1-6] Z:0\\}.*asd at \\{X:31 Y:24 Z:0\\}"
check "Mira moved alone: the joiner is told, nobody follows" "$HL" "Coop: moved at once: Mira to 20,3"
never "... the host's character stays"              "$HL" "Coop: moved: asd"
# 2. gather on combat
check "A: the fight the joiner starts is Mira's"    "$HL" "Coop: combat started by Mira; order: "
check "... the host's character, far away, is brought to her" "$HL" "Coop: a fight started \\(Mira started it\\): asd \\([0-9]+ tiles\\) brought to Mira"
check "... onto a tile on the side away from Waylon" "$HL" "Coop: gathered: [0-9]+ free tiles next to Mira at 19,2, away from Waylon at 19,1: [0-9]+,3 "
check "... and B's Mira on the host's side away from the Rathound" "$HL" "Coop: gathered: Mira from 31,23 to 1[6-8],[1-4], next to asd"
is    "... they stand together"                     "$hA" "asd at \\{X:(1[89]|2[01]) Y:[1-4] Z:0\\}"
is    "... on the joiner's copy too"                "$jA" "asd at \\{X:(1[89]|2[01]) Y:[1-4] Z:0\\}"
check "... the joiner's copy was told at once"      "$JL" "Coop: jump: asd to "
never "... the host's own gathering isn't taken for a script's move" "$HL" "Coop: the host's character was moved at once to (1[89]|2[01]),[1-4] "
check "B: an enemy starts it on the host: Mira is brought" "$HL" "Coop: a fight started \\(Rathound Alpha started it on asd\\): Mira \\([0-9]+ tiles\\) brought to asd"
is    "... Mira stands by the host, on the side away from the enemy (at 21,2)" "$hB" "Mira at \\{X:1[6-9] Y:[1-4] Z:0\\}"
is    "... on the joiner's copy too"                "$jB" "Mira at \\{X:1[6-9] Y:[1-4] Z:0\\}"
check "... the joiner is told"                      "$JL" "Coop: a fight started: you were brought to asd"
# The gathering happens as the fight starts: before anyone's first turn (the turn order is rolled by then).
bad=$(awk '/Coop: a fight started/ { g = 1; next } /Coop: combat started by/ { if (!g) print "combat started before the gathering"; g = 0; s = 1; next } /WorksTest: turn: / { if (g) print "a turn before the fight was reported"; s = 0 }' "$HL")
if [ -z "$bad" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: gathered before the first turn ($bad)"; fi
check "... with the turn order already rolled"      "$HL" "Coop: combat started by Rathound Alpha; order: .*asd 15.*; first: "
check "C: everyone within 10 tiles: nobody is moved" "$HL" "Coop: a fight started \\(Rathound Alpha started it on asd\\): everyone is within 10 tiles of asd"
check "D: a downed Mira far away is brought too"    "$HL" "Coop: gathered: Mira from 31,23 to [0-9]+,[0-9]+, next to asd at [0-9,]+ \\(down\\)"
check "... the joiner was down when the fight started" "$JL" "Coop: you're down until the fight is over"
inorder "... and gets up when it ends"               "$JL" "Coop: you're down until the fight is over" "Coop: Mira is back up"
if [ "$(grep -c "WorksTest: combat ended" "$HL")" -ge 4 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: the four fights ended ($(grep -c "WorksTest: combat ended" "$HL"))"; fi
# 3. a script's zone change
is    "the elevator: Mira is far from the host's character" "$hE" "asd at \\{X:25 Y:2 Z:0\\}.*Mira at \\{X:31 Y:23 Z:0\\}"
check "... its conversation opens for the host"     "$HL" "WorksTest: dialog StationAlpha-Level3-elevator with Elevator"
check "... and its answer takes the group to the other zone" "$HL" "WorksTest: leaving StationAlpha-Level5 for LU-SouthGateStation/elevatorEntrance"
check "... which loads"                             "$HL" "saves: zone loaded: LU-SouthGateStation"
if [ "$(grep -c "party: asd can't EnterZone" "$HL")" -eq "$refusals" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: ... not refused for the group being apart ($(grep "party: asd can't EnterZone" "$HL" | tail -1 | cut -c1-200))"; fi
is    "... Mira arrives next to the host"           "$h4" "asd at \\{X:28 Y:26 Z:0\\}.*Mira at \\{X:2[6-9] Y:2[5-7] Z:0\\}"
is    "... on the joiner's copy too"                "$j4" "Mira at \\{X:2[6-9] Y:2[5-7] Z:0\\}.*asd at \\{X:28 Y:26 Z:0\\}"
never "no message failed on the joiner"             "$JL" "Coop: message JUMP"
check "nothing failed to start (host)"              "$HL" "parts that didn't start: none"
never "no patch failed (host)"                      "$HL" "UnderRailWorks: patch .* failed"
never "no patch failed (joiner)"                    "$JL" "UnderRailWorks: patch .* failed"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op together test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
