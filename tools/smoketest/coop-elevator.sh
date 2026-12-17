#!/usr/bin/env bash
# Co-op test: arriving with the host by Station Alpha's elevator, and what the joiner hears (two game copies,
# headless, without Steam; the host and the joiner, Mira, in a co-op save in Station Alpha's level 5).
# 1. The joined character's look is its own sheet's (#24): with the host's character of the other gender, a body
#    made for Mira (on the host after travel, on the joiner from her sheet) has Mira's gender.
# 2. A world sent twice in quick succession (two area changes a moment apart, #21): the joiner loads the newer one,
#    no "Failed to load the saved game".
# 3. The elevator down to another level of the station (#20): the joined character arrives on a tile it can walk
#    from (not the elevator's own tile, which the game's path step refuses), on both screens.
# 4. What the joiner hears (#18): a fight's sounds and the elevator's on the joiner as on the host (the host passes its
#    world's one-shot sounds on; what the copy plays itself too counts once).
# 5. A map job's change to an object without a name (the game leaves many unnamed) reaches the joiner's copy
#    (OBJSTATE; its log line threw on the null name: 16 "message OBJSTATE" errors in a tester's log).
#   tools/smoketest/coop-elevator.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/coopelevator}"; need_save
PORT=27697     # its own (co-op scripts can run at once); not Co-op's default 27650, so a real game here is never joined
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=coopelh "$@"; }
j() { TEST_GAME="$JOIN" RUN=coopelj "$@"; }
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
last() { grep -E "$2" "$1" | tail -1; }

coophost coopelh
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
hi focus move 640 300; ji focus move 640 300
hrun 'works.var wt_god true'; hrun 'wt.linelog'
hrun 'coop.sounds 900'; jrun 'coop.sounds 900'
endfight() { local n; n=$(grep -c "WorksTest: combat ended" "$HL"); for k in 1 2 3 4 5; do hi focus key 0x0D; waitcount "$HL" "WorksTest: combat ended" $((n + 1)) 4; [ "$(grep -c "WorksTest: combat ended" "$HL")" -gt "$n" ] && break; done; sleep 1; }

# --- 1. The look: the host's character made the other gender (its body stays), then Mira's body made again ---
hrun 'coop.look asd'; hrun 'coop.look Mira'; jrun 'coop.look Mira'
g=$(last "$HL" "Coop: look: Mira: sheet" | sed -E 's/.*sheet ([A-Za-z]+),.*/\1/'); other=Male; [ "$g" = Male ] && other=Female
body=player; [ "$g" = Female ] && body=player_female
hrun "coop.gender asd $other"

# --- 5. A scripted change on an object without a name reaches the joiner (OBJSTATE) ---
hrun 'coop.nonames 31 24 6'; nn=$(last "$HL" "Coop: nonames: [1-9]" | sed -E 's/.*: [0-9]+: ([0-9a-f]{8}).*/\1/')
[ -n "$nn" ] && { hrun "coop.stfm $nn 0,1,2"; sleep 2; hrun "coop.stfm $nn none"; sleep 2; }

# --- 2. The world sent twice in quick succession ---
w=$(grep -c "tester is in the world" "$HL")
printf 'coop.teleport asd 2 2 room\nwait 0.4\ncoop.teleport asd 31 24 StationAlpha-Level5\n' > "$HA"
waitcount "$HL" "tester is in the world" $((w + 1)) 40; sleep 6
jrun 'wt.near'; jn=$(last "$JL" "WorksTest: near:")

# --- 3. The elevator down to level 9 (answer 8) with Mira near the host ---
hrun 'wt.goto 25 2'; sleep 2; hrun 'wt.put Mira 23 3'; sleep 2
nl=$(grep -c "WorksTest: line" "$HL"); w=$(grep -c "tester is in the world" "$HL")
hrun 'wt.use asd 2b06d453'; waitcount "$HL" "WorksTest: line" $((nl + 1)) 15; sleep 2
hi focus key 0x38; waitfor "$HL" "saves: zone loaded: StationAlpha-Level9" 60
waitcount "$HL" "tester is in the world" $((w + 1)) 40; sleep 4; shot 2-level9
at=$(last "$HL" "Coop: tester plays Mira at" | sed -E 's/.* at ([0-9]+),([0-9]+).*/\1 \2/')
hrun "coop.step Mira $at"; hrun 'wt.near'; hrun 'coop.map'
hlook=$(hrun 'coop.look Mira'; last "$HL" "Coop: look: Mira:"); jlook=$(jrun 'coop.look Mira'; last "$JL" "Coop: look: Mira:")
a0=$(hrun 'wt.at Mira'; last "$HL" "WorksTest: at Mira"); hrun 'wt.farwalk Mira'; sleep 5; a1=$(hrun 'wt.at Mira'; last "$HL" "WorksTest: at Mira")
sleep 4; jrun 'wt.near'; j9=$(last "$JL" "WorksTest: near:")

# --- 4a. A fight's sounds, last (it turns the station on the players): the joiner's unarmed attack on Malcom, out of
# combat (an attack asked in a fight's turn didn't swing in this script: not what this test is about) ---
hrun 'wt.unwear Mira PrimaryWeapon'; hrun 'wt.unwear Mira SecondaryWeapon'; sleep 1
hrun 'wt.put Mira 8 5'; sleep 3
hrun 'wt.put Mira 8 5'; sleep 3
jrun 'coop.attack Malcom'; sleep 12; shot 3-fight
hrun 'works.health'
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$3" "$2" | cut -c1-200))"; else pass=$((pass+1)); fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-300))"; fi; }
check "the joiner got the world"                    "$HL" "Coop: tester is in the world"
# 1. the look (#24)
check "the host's character made the other gender" "$HL" "Coop: gender: asd: sheet $other"
is    "Mira's body made on the host after travel has her own sheet's look" "$hlook" "sheet $g, body $body([^_]|$)"
is    "... and on the joiner's (from her sheet)"    "$jlook" "sheet $g, body $body([^_]|$)"
# 2. the world twice (#21)
never "the joiner never failed to load a world"     "$JL" "Failed to load (the saved game|game 'coop-join')|Save game not found|Failed to load bulk storage"
check "... the newer world loaded after the one loading" "$JL" "mirror: a newer world comes while one loads|the world for tester not sent: a newer one follows"
is    "... the joiner is back in the first area with the host" "$jn" "Mira at \{X:(29|30|31|32|33) Y:2[1-6] Z:0\}.*asd at \{X:31 Y:24 Z:0\}|asd at \{X:31 Y:24 Z:0\}.*Mira at \{X:(29|30|31|32|33) Y:2[1-6] Z:0\}"
# 3. the elevator (#20)
check "the elevator took everyone to level 9"       "$HL" "saves: zone loaded: StationAlpha-Level9"
check "... Mira isn't put on the elevator's own tile (shut to walking)" "$HL" "Coop: Mira not put at [0-9]+,[0-9]+: asd's walk doesn't reach it"
check "... her tile is one the path step lets her stand on" "$HL" "Coop: step: Mira at [0-9]+,[0-9]+: c "
check "... she walks off it"                         "$HL" "WorksTest: farwalk: Mira from [0-9]+,[0-9]+ to [0-9]+,[0-9]+ \(([2-9]|[1-9][0-9]) steps\): True"
if [ -n "$a0" ] && [ "$a0" != "$a1" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: ... and moves ($a0 / $a1)"; fi
n=$(grep -c "mirror: Mira stopped at .*put where the host has it" "$JL"); if [ "$n" -lt 20 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: the joiner's copy put back over and over ($n times)"; fi
# 4. sounds (#18)
check "the fight's sounds on the host"              "$HL" "Coop: sound: world Mira [0-9a-f]{8} @"
check "... are heard on the joiner"                 "$JL" "Coop: sound: world Mira [0-9a-f]{8} @.*\(relayed\)"
check "the elevator's sounds are heard on the joiner" "$JL" "Coop: sound: world Elevator .* ElevatorPickFloor .*\(relayed\)"
never "no message failed on the joiner"             "$JL" "Coop: message [A-Z]+: "
# 5. OBJSTATE on an object without a name
if [ -n "$nn" ]; then check "a nameless object's scripted change reaches the joiner" "$JL" "mirror: scenery $nn changed as on the host"; else echo "note: no nameless object near 31,24"; fi
check "nothing failed to start (host)"              "$HL" "parts that didn't start: none"
never "no patch failed (host)"                      "$HL" "UnderRailWorks: patch .* failed"
never "no patch failed (joiner)"                    "$JL" "UnderRailWorks: patch .* failed"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "sounds: host $(grep -c 'Coop: sound: world' "$HL"), joiner $(grep -c 'Coop: sound: world' "$JL") ($(grep -c 'Coop: sound: world.*(relayed)' "$JL") relayed, $(grep -c 'left out' "$JL") left out); Sentry Bot: host $(grep -c 'sound: world Sentry Bot' "$HL"), joiner $(grep -c 'sound: world Sentry Bot' "$JL")"
echo "co-op elevator test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
