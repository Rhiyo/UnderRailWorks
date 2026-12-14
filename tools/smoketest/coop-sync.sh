#!/usr/bin/env bash
# Co-op test: the joiner's copy agrees with the host's game (two game copies, headless, without Steam; the host and the
# joiner, Mira, in a co-op save in Station Alpha's level 5). Each part is a reported bug:
# 1. Game speed (#7): the joiner's Speed Up key (the game's own key, numpad +) doesn't speed up their copy; the host's
#    speed reaches the joiner (CoopGame.SpeedLocked, SPEED). coop.speed reads it on both.
# 2. Both characters sent to one tile at once (#5): the host's game has one of them short of it; the joiner's copy
#    must show the same places once both stop (a copy still walking when the host's last place came is put there after
#    it stops). The door on the way at 21,22 (wt.doors, coop.watch) is open/closed alike on both.
#    2b. A door only the copy would open (#5): the host's character's copy doesn't walk through a closed door the
#    host's own wouldn't (PATHS: the host's option "Automatically open doors"); a joined character walks by its own
#    player's option, on the host and on every copy (DOORS, coop.autodoors); and a door open on the copy only is set
#    back as the host has it (DOOR is kept). The host's menus (the Escape menu, the character sheet) don't stop the
#    world while a joiner is in it (CoopGame.MenusKeepWorldRunning, coop.pauses): the clock goes on, a joiner's order
#    runs; a conversation closes the host's menu (4); with nobody joined the Escape menu pauses as in single player (5).
# 3. The joiner's unarmed attack (#4, #6): on the joiner's own screen Mira is drawn in the attack's pose and walking
#    in its approach (POSE: CoopGame.ActionPose / ShowPose; coop.watch logs the pose drawn every frame), as on the
#    host's; the host leaves her where she struck (Works' settling of controlled characters moved her to a tile).
# 4. The action bar (#3): each player binds a bandage of their own to slot 6 (coop.bar); after the host takes the zone's
#    elevator (a zone change: the world is sent again) the joiner's slot 6 is still their own bandage.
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
# The joiner's own option "Automatically open doors" on (their character walks by it on the host: DOORS): part 2's
# walk leads through a door. 2b runs it off and on.
jrun 'coop.autodoors 1'; waitfor "$HL" "Coop: tester's character opens closed doors on its way" 10; sleep 1

# --- 1. Game speed ---
hrun 'coop.speed'; jrun 'coop.speed'
ji focus key 0x6B; sleep 2                      # the joiner's Speed Up (numpad +, the game's default key)
hrun 'coop.speed'; jrun 'coop.speed'
s1h=$(last "$HL" "Coop: speed: "); s1j=$(last "$JL" "Coop: speed: ")
hi focus key 0x6B; sleep 2                      # the host's Speed Up
hrun 'coop.speed'; jrun 'coop.speed'
s2h=$(last "$HL" "Coop: speed: "); s2j=$(last "$JL" "Coop: speed: ")
hi focus key 0x6D; sleep 2                      # and back (numpad -)
hrun 'coop.speed'; jrun 'coop.speed'
s3j=$(last "$JL" "Coop: speed: ")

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

# --- 2b. A door only the copy would open; the host's menus ---
# The closed door at 6,15 (west of the corridor): the host's character at 8,15, Mira at 8,16. The host's character's
# copy is told to walk through it on the joiner's copy only (the host's didn't walk), then the copy's door is toggled.
hrun 'wt.goto 8 15'; sleep 2; hrun 'wt.put Mira 8 16'; sleep 3
hrun 'wt.doors'; D6=$(last "$HL" "WorksTest: doors:" | grep -oE "[0-9a-f]{8} at \{X:6 Y:15 Z:0\}" | cut -c1-8)
b2=$(wc -l < "$JL")
jrun 'coop.sounds 20'; jrun 'wt.walkto asd 4 15'; sleep 5
w2b=$(tail -n +"$b2" "$JL" | grep -E "Coop: sound: Door $D6")
jrun "wt.toggledoor $D6"; sleep 4
hrun 'wt.doors'; jrun 'wt.doors'
d2bh=$(last "$HL" "WorksTest: doors:"); d2bj=$(last "$JL" "WorksTest: doors:")
# A joined character walks by its own player's option "Automatically open doors" (DOORS, PATHS): off, Mira's walk to
# 4,15 behind the closed door at 6,15 doesn't lead through it, on the host or on any copy; on, it does and the door is
# open on both.
jrun 'coop.autodoors 0'; waitfor "$HL" "Coop: tester's character doesn't walk through closed doors" 10; sleep 1
printf 'coop.go 4 15\n' > "$JA"; sleep 6
hrun 'wt.near'; jrun 'wt.near'; pd0h=$(last "$HL" "WorksTest: near:"); pd0j=$(last "$JL" "WorksTest: near:")
hrun 'wt.doors'; jrun 'wt.doors'; dd0h=$(last "$HL" "WorksTest: doors:"); dd0j=$(last "$JL" "WorksTest: doors:")
jrun 'coop.autodoors 1'; waitfor "$HL" "Coop: tester's character opens closed doors on its way" 10; sleep 1
printf 'coop.go 4 15\n' > "$JA"; sleep 7
hrun 'wt.near'; jrun 'wt.near'; pd1h=$(last "$HL" "WorksTest: near:"); pd1j=$(last "$JL" "WorksTest: near:")
hrun 'wt.doors'; jrun 'wt.doors'; dd1h=$(last "$HL" "WorksTest: doors:"); dd1j=$(last "$JL" "WorksTest: doors:")
hrun 'wt.put Mira 8 16'; sleep 3
# The host's menus leave the world running while a joiner is in it (CoopPause.cs): with the host's Escape menu open,
# then the character sheet (the game's default key, S), Mira walks a tile on the joiner's order and the host's world
# clock goes on (coop.pauses).
b2p=$(wc -l < "$JL")
hi focus key 0x1B; sleep 2
hrun 'coop.pauses'; pe1=$(last "$HL" "Coop: pauses:")
printf 'coop.go 9 16\n' > "$JA"; sleep 4
hrun 'coop.pauses'; pe2=$(last "$HL" "Coop: pauses:")
hrun 'wt.near'; p2bh=$(last "$HL" "WorksTest: near:"); shot 2b-escape
hi focus key 0x1B; sleep 2
hrun 'coop.pauses'; pe3=$(last "$HL" "Coop: pauses:")
hi focus key 0x53; sleep 2
hrun 'coop.pauses'; pc1=$(last "$HL" "Coop: pauses:")
printf 'coop.go 8 16\n' > "$JA"; sleep 4
hrun 'coop.pauses'; pc2=$(last "$HL" "Coop: pauses:")
hrun 'wt.near'; p2bh2=$(last "$HL" "WorksTest: near:"); shot 2b-sheet
hi focus key 0x1B; sleep 2
hrun 'coop.pauses'; pc3=$(last "$HL" "Coop: pauses:")
told2b=$(tail -n +"$b2p" "$JL" | grep -c "the host's game is paused")

# --- 3. The joiner's unarmed attack ---
hrun 'wt.unwear Mira PrimaryWeapon'; hrun 'wt.unwear Mira SecondaryWeapon'; sleep 1
# A: from a few tiles away (Waylon stands behind his counter: the walk stops short of him); B: next to him.
hrun 'wt.goto 24 6'; sleep 1; hrun 'wt.put Mira 23 4'; sleep 6
hrun 'coop.watch Mira 8'; jrun 'coop.watch Mira 8'
jrun 'coop.attack Waylon'; sleep 9
hrun 'wt.put Mira 20 3'; sleep 2
a3h=$(wc -l < "$HL")
hrun 'coop.watch Mira 10'; jrun 'coop.watch Mira 10'
jrun 'coop.attack Waylon'; sleep 6; shot 3-attack; sleep 4
# Where the host had her at the blow and where she stands once the watch ends (no jump to a tile after it: #4).
w3=$(tail -n +"$a3h" "$HL" | grep -E "watch: Mira " )
struck=$(echo "$w3" | grep -m1 -E " (Attack1|Attack2) " | grep -oE "Mira [0-9.]+,[0-9.]+")
stood=$(echo "$w3" | tail -1 | grep -oE "Mira [0-9.]+,[0-9.]+")
hrun 'wt.kill Waylon'; sleep 2
for k in 1 2 3 4 5; do hi focus key 0x0D; sleep 2; grep -q "WorksTest: combat ended" "$HL" && break; done

# --- 4. The action bar across a zone change ---
hrun 'wt.put'; hrun 'wt.giveto Mira consumables\medicine\bandage 2'; sleep 7
hrun 'coop.bar 5 med.bandage'; jrun 'coop.bar 5 med.bandage'
b0h=$(last "$HL" "Coop: bar: "); b0j=$(last "$JL" "Coop: bar: ")
hrun 'wt.goto 25 2'; sleep 1; hrun 'wt.put Mira 26 3'; sleep 2
nl=$(grep -c "WorksTest: line" "$HL"); w=$(grep -c "tester is in the world" "$HL")
hi focus key 0x53; sleep 2                      # the host's character sheet open: the conversation closes it
hrun 'wt.use asd 2b06d453'; waitcount "$HL" "WorksTest: line" $((nl + 1)) 15; sleep 2
hi focus key 0x31; waitfor "$HL" "saves: zone loaded: LU-SouthGateStation" 60     # answer 1: Level 1
waitcount "$HL" "tester is in the world" $((w + 1)) 40; sleep 5
hrun 'coop.bar'; jrun 'coop.bar'; sleep 3; jrun 'coop.bar'
b1h=$(last "$HL" "Coop: bar: "); b1j=$(last "$JL" "Coop: bar: ")
hrun 'works.health'
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
# --- 5. With nobody joined the host's Escape menu pauses the game, as in single player ---
waitfor "$HL" "Coop: tester (left|disconnected|is gone)" 20; sleep 2
# (Escape closes whatever else is open first: pressed until the menu is up, at most 3 times; a screenshot each time.)
for k in 1 2 3; do
    hi focus key 0x1B; sleep 2; shot 5-escape-$k
    hrun 'coop.pauses'; pa1=$(last "$HL" "Coop: pauses:"); echo "$pa1" | grep -q "requests 1" && break
done
sleep 3; hrun 'coop.pauses'; pa2=$(last "$HL" "Coop: pauses:")
hi focus key 0x1B; sleep 2
hrun 'coop.pauses'; pa3=$(last "$HL" "Coop: pauses:")
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$3" "$2" | cut -c1-200))"; else pass=$((pass+1)); fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-300))"; fi; }
same() { if [ -n "$2" ] && [ "$2" = "$3" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (host: $(echo "$2" | cut -c1-250); joiner: $(echo "$3" | cut -c1-250))"; fi; }
check "the joiner got the world"                    "$HL" "Coop: tester is in the world"
# 1. speed
is    "the joiner's Speed Up leaves the host at normal speed" "$s1h" "speed: 0([^0-9]|$)"
is    "... and the joiner's copy too (its own clock isn't sped up)" "$s1j" "speed: 0([^0-9]|$)"
check "... the joiner is told why"                  "$JL" "the host sets the game speed"
is    "the host's Speed Up: the host faster"        "$s2h" "speed: 1([^0-9]|$)"
is    "... and the joiner's copy with it"           "$s2j" "speed: 1([^0-9]|$)"
is    "... and back to normal on both"              "$s3j" "speed: 0([^0-9]|$)"
# 2. one tile
pos() { echo "$1" | grep -oE "$2 at \{X:[0-9.]+ Y:[0-9.]+" | head -1 | sed 's/.*at //'; }
is    "both walked: one of them reached 21,20 on the host" "$p2h" "(asd|Mira) at \{X:21 Y:20 "
same  "the host's character stands where the host has it, on the joiner's copy" "$(pos "$p2h" asd)" "$(pos "$p2j2" asd)"
same  "Mira stands where the host has her, on the joiner's copy" "$(pos "$p2h" Mira)" "$(pos "$p2j2" Mira)"
door() { echo "$1" | grep -oE "at \{X:21 Y:22 Z:0\} (open|closed)"; }
same  "the door at 21,22 is open/closed alike on both" "$(door "$d2h")" "$(door "$d2j")"
# 2b. a door only the copy would open; the host's menus
check "the joiner knows whether the host's character opens doors on its way" "$JL" "mirror: the host's character (opens closed doors on its way|doesn't walk through closed doors)"
is    "the host's character's copy doesn't open a closed door the host's didn't (its walk on the copy only)" "${w2b:-none}" "^none$"
check "a door opened on the copy only is closed again, as the host has it" "$JL" "mirror: the door at 6,15 was open here: closed, as the host has it"
door6() { echo "$1" | grep -oE "at \{X:6 Y:15 Z:0\} (open|closed)"; }
same  "the door at 6,15 is closed on both"          "$(door6 "$d2bh")" "$(door6 "$d2bj")"
is    "... closed"                                  "$(door6 "$d2bh")" "closed"
check "the joiner's option reaches the host (off)"   "$HL" "Coop: tester's character doesn't walk through closed doors \(their option\)"
check "... and comes back for every copy"           "$JL" "mirror: Mira doesn't walk through closed doors \(its player's option\)"
is    "option off: Mira's walk doesn't lead through the closed door at 6,15 (the host)" "$(pos "$pd0h" Mira)" "^\{X:([789]|1[0-9])[. ]"
same  "... she stands alike on the joiner's copy"   "$(pos "$pd0h" Mira)" "$(pos "$pd0j" Mira)"
same  "... the door at 6,15 alike on both"          "$(door6 "$dd0h")" "$(door6 "$dd0j")"
is    "... closed"                                  "$(door6 "$dd0h")" "closed"
check "the joiner's option reaches the host (on)"    "$JL" "mirror: Mira opens closed doors on its way \(its player's option\)"
is    "option on: Mira walks through the door to 4,15 (the host)" "$(pos "$pd1h" Mira)" "^\{X:4 Y:15"
same  "... she stands alike on the joiner's copy"   "$(pos "$pd1h" Mira)" "$(pos "$pd1j" Mira)"
same  "... the door at 6,15 alike on both"          "$(door6 "$dd1h")" "$(door6 "$dd1j")"
is    "... open"                                    "$(door6 "$dd1h")" "open"
clock() { echo "$1" | grep -oE "clock [0-9.]+" | cut -d' ' -f2; }
later() { if awk -v a="$(clock "$2")" -v b="$(clock "$3")" 'BEGIN { exit !(a != "" && b != "" && b - a >= 1) }'; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (before: $(echo "$2" | cut -c1-200); after: $(echo "$3" | cut -c1-200))"; fi; }
is    "the host's Escape menu open with a joiner in the world: the world runs" "$pe1" "the game says paused True, the world running, requests 1 \(menus 1\)"
later "... the host's world clock goes on"         "$pe1" "$pe2"
is    "... Mira walks on the joiner's order meanwhile" "$p2bh" "Mira at \{X:9 Y:16 "
is    "... closed: no request left"                 "$pe3" "paused False, the world running, requests 0 \(menus 0\)"
is    "the host's character sheet open: the world runs" "$pc1" "the game says paused True, the world running, requests 1 \(menus 1\)"
later "... the host's world clock goes on"         "$pc1" "$pc2"
is    "... Mira walks on the joiner's order meanwhile" "$p2bh2" "Mira at \{X:8 Y:16 "
is    "... closed: no request left"                 "$pc3" "paused False, the world running, requests 0 \(menus 0\)"
is    "the joiner isn't told of a pause for the host's menus" "$told2b" "^0$"
# 3. attack pose
check "the host draws Mira's attack"                "$HL" "watch: Mira [0-9.,]+ (walking|still) (Attack1|Attack2|RaiseWeapon)"
check "... the joiner's own screen too"             "$JL" "watch: Mira [0-9.,]+ (walking|still) (Attack1|Attack2|RaiseWeapon)"
same  "the host leaves Mira where she struck (no jump to a tile after the blow)" "$struck" "$stood"
check "the joiner sees her approach as a walk, not idle" "$JL" "watch: Mira [0-9.,]+ still Move "
# 4. action bar
check "the host's character sheet is closed when a conversation starts" "$HL" "Coop: a conversation started: the host's menu closed"
check "... and the conversation takes the host's answer key (the zone changes)" "$HL" "saves: zone loaded: LU-SouthGateStation"
is    "the host's bandage on its slot 6"            "$b0h" "bind med.bandage to 5: True; .*5 [a-z0-9]+ [0-9a-f]{8}"
is    "the joiner's bandage on their slot 6"        "$b0j" "bind med.bandage to 5: True; .*5 [a-z0-9]+ [0-9a-f]{8}"
slot() { echo "$1" | grep -oE "(^|; |: )5 [a-zA-Z0-9]+ [0-9a-f]{8}" | head -1 | sed 's/^[;: ]*//'; }
same  "after the zone change the joiner's slot 6 is still their own bandage" "$(slot "$b0j")" "$(slot "$b1j")"
same  "... and the host's is the host's"            "$(slot "$b0h")" "$(slot "$b1h")"
# 5. nobody joined
is    "with nobody joined the host's Escape menu pauses the game" "$pa1" "the game says paused True, the world stopped, requests 1 \(menus 1\)"
same  "... the world clock stands still"            "$(clock "$pa1")" "$(clock "$pa2")"
is    "... and the game goes on when it closes"     "$pa3" "paused False, the world running, requests 0"
never "no message failed on the joiner"             "$JL" "Coop: message (POSE|SPEED|JUMP)"
check "nothing failed to start (host)"              "$HL" "parts that didn't start: none"
never "no patch failed (host)"                      "$HL" "UnderRailWorks: patch .* failed"
never "no patch failed (joiner)"                    "$JL" "UnderRailWorks: patch .* failed"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op sync test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
