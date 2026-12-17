#!/usr/bin/env bash
# Co-op test: what a joiner sees and hears of the host's world (two game copies, headless, without Steam; the host and
# the joiner, Mira, in a co-op save in Station Alpha's level 5). Each part is a reported bug:
# 1. Doors and cameras (#9): a door the host opens and closes plays its sound on the joiner's copy too (DOOR:
#    CoopGame.DoorSound); a security camera's signal on the host (coop.camera: its warning and reset, e5v) reaches the
#    joiner's copy (CAMSND: CoopGame.CameraSignal), where cameras don't run. coop.sounds logs the sounds played.
# 2. Lights (#10): a light switch the host flips on and off (wt.switch) is on/off alike on the joiner's copy, and so are
#    the devices it powers and the zone's lights themselves (coop.switches, coop.devices, coop.lights: the switch's
#    map job that lights the room doesn't run on a copy; LIGHTS sends their state).
# 3. The attack preview (#13): Mira's hit chance against Waylon with her fists once he has seen her (the copy, where no
#    AI runs, made every melee attack a sneak attack: 95%; AWARE), and with a pistol at two distances, is the same on
#    the joiner's copy as on the host (coop.melee, coop.chance: Combat.ShotBreakdown). Her Stealth cooldown from being
#    placed counts down on the copy (#23: COOLDOWNS). A bark (coop.bark: a one-line conversation started as the game
#    starts barks) is said over Waylon's head on both games, without a conversation window (#22: SAY).
#    A door clicked right after the floor behind it (#19; the joiner's "open doors" option off): the door opens (the
#    walk to the floor, ordered again by Character.WalkTo while stopped at the door, cut the door's use off).
# 4. XP in a fight (#14): XP Mira gains during a fight (wt.xpto) shows on the joiner's copy at once (XP), not after it.
# 5. Clicks on or next to the host's character (#12): a click on the host's tile walks Mira to the free tile next to it
#    (the game walked her onto it: both on one tile, her next walk didn't start and Unstick jumped her a tile); no
#    jump over a tile in one frame (coop.watch), no "walks from" another tile; the joiner's copy isn't put where the
#    host has a character again and again when that tile is taken there (a tester's copy: 6889 times, seen as sliding).
# 6. A blue exit (#11): after the elevator to LU-SouthGateStation, Mira takes the exit within the zone at 15,8; the host
#    is brought along and the joiner gets the world again: both games show both characters in the new area.
#    The host's sheet exported during that zone change while its body is out of an area (the game's player flag off):
#    it exports (Character.ExportTo; a tester's host failed there on the HUD's handlers). The characters of the zone's
#    other areas aren't sent to the joiner (they were, as copies the joiner's area can't place: "not put at").
# 7. Another mod's key, button and popup for a joiner (run before 6; WorksTest knows nothing of co-op): the joiner
#    presses its gift key (U) and clicks its HUD button (wt.clickgift: Ui.Click): each is refused on the copy
#    (Simulation.Refused), sent to the host and done there with Mira as World.Player (the coins are given: "coins
#    True"). A popup the mod shows for Mira on the host (wt.askas Mira: Ui.Confirm inside Party.As) appears on the
#    joiner's screen; Enter there answers yes on the host. No "works: ... wasn't found" (a Works method Co-op patches).
#   tools/smoketest/coop-play.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/coopplay}"; need_save
PORT=27720     # its own (co-op scripts can run at once); not Co-op's default 27650, so a real game here is never joined
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=cplayh "$@"; }
j() { TEST_GAME="$JOIN" RUN=cplayj "$@"; }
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
from() { tail -n +"$2" "$1"; }

coophost cplayh     # the host at its menu, hosting the save with Mira (gamecopy.sh)
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
hi focus move 640 300; ji focus move 640 300
hrun 'works.var wt_god true'

# --- 1. Doors and cameras ---
hrun 'wt.goto 21 24'; sleep 1; hrun 'wt.put Mira 23 24'; sleep 2; hrun 'wt.doors'
door=$(last "$HL" "WorksTest: doors:" | grep -oE "[0-9a-f]{8} at \{X:21 Y:22 Z:0\}" | cut -c1-8)
j1=$(wc -l < "$JL")
jrun 'coop.sounds 30'
hrun "wt.toggledoor $door"; sleep 3; hrun "wt.toggledoor $door"; sleep 3
hrun 'coop.camera any warning'; sleep 2; hrun 'coop.camera any reset'; sleep 3
s1j=$(from "$JL" "$j1" | grep -E "sound: ")

# --- 2. Lights ---
hrun 'coop.switches'; jrun 'coop.switches'; hrun 'coop.devices'; jrun 'coop.devices'; hrun 'coop.lights'
o0h=$(last "$HL" "Coop: lights on:")
sw=$(last "$HL" "Coop: switches:" | grep -oE "[0-9a-f]{8} Light Switch[^;]*" | head -1 | cut -c1-8)
hrun "wt.switch $sw"; sleep 4
hrun 'coop.switches'; jrun 'coop.switches'; hrun 'coop.devices'; jrun 'coop.devices'; hrun 'coop.lights'; jrun 'coop.lights'
o1h=$(last "$HL" "Coop: lights on:"); o1j=$(last "$JL" "Coop: lights on:")
l1h=$(last "$HL" "Coop: switches:"); l1j=$(last "$JL" "Coop: switches:"); d1h=$(last "$HL" "Coop: devices:"); d1j=$(last "$JL" "Coop: devices:")
shot 2-on
hrun "wt.switch $sw"; sleep 4
hrun 'coop.switches'; jrun 'coop.switches'; hrun 'coop.devices'; jrun 'coop.devices'; hrun 'coop.lights'; jrun 'coop.lights'
o2h=$(last "$HL" "Coop: lights on:"); o2j=$(last "$JL" "Coop: lights on:")
l2h=$(last "$HL" "Coop: switches:"); l2j=$(last "$JL" "Coop: switches:"); d2h=$(last "$HL" "Coop: devices:"); d2j=$(last "$JL" "Coop: devices:")
shot 2-off

# --- 3. The attack preview: unarmed, next to Waylon once he has seen Mira; then with a pistol ---
sleep 1
hrun 'wt.goto 20 1'; sleep 1; hrun 'wt.put Mira 19 2'; sleep 8
hrun 'coop.memory Waylon'; hrun 'coop.melee Mira Waylon'; jrun 'coop.melee Mira Waylon'
m3h=$(last "$HL" "Coop: melee: Mira"); m3j=$(last "$JL" "Coop: melee: Mira")
jrun 'coop.cooldowns Mira'; cd3j=$(last "$JL" "Coop: cooldowns: Mira")
hrun 'coop.bark Waylon'; sleep 3
hrun 'wt.wear Mira weapons\beretta99 wep.beretta99'; sleep 1
hrun 'wt.goto 26 6'; sleep 1; hrun 'wt.put Mira 24 5'; sleep 6
hrun 'coop.chance Mira Waylon'; jrun 'coop.chance Mira Waylon'
c1h=$(last "$HL" "chance: Mira"); c1j=$(last "$JL" "chance: Mira")
hrun 'wt.put Mira 22 12'; sleep 6
hrun 'coop.chance Mira Waylon'; jrun 'coop.chance Mira Waylon'
c2h=$(last "$HL" "chance: Mira"); c2j=$(last "$JL" "chance: Mira")

# --- 3b. A door clicked right after the floor behind it (#19) ---
# Their "open doors" option off: the walk to the floor behind the closed door stops at it; the door's use right after
# opens it (the walk, ordered again by Character.WalkTo, cut the use off).
hrun 'wt.goto 25 19'; sleep 1; hrun 'wt.put Mira 29 20'; sleep 3
jrun 'coop.autodoors 0'; sleep 1; hrun 'coop.setlock 440bb31a 0'; sleep 1; hrun 'wt.doors'
d3a=$(last "$HL" "WorksTest: doors:" | grep -oE "440bb31a at [^;]*")
printf 'coop.go 26 18\ncoop.door 440bb31a\n' > "$JA"; sleep 7; hrun 'wt.doors'
d3b=$(last "$HL" "WorksTest: doors:" | grep -oE "440bb31a at [^;]*")
jrun 'coop.autodoors 1'; sleep 1

# --- 4. XP in a fight ---
hrun 'wt.goto 31 24'; sleep 1; hrun 'wt.put Mira 31 23'; sleep 3
printf 'wt.spawnat 33 22 creatures\\rathoundalpha\n' > "$HA"; waitfor "$HL" "WorksTest: combat started" 20; sleep 2
j4=$(wc -l < "$JL")
hrun 'wt.xpto Mira 25'; sleep 3
x4=$(from "$JL" "$j4" | grep -E "mirror: Mira's XP")
incombat=$(grep -c "WorksTest: combat ended" "$HL")
hrun 'wt.kill Rathound Alpha'; sleep 2
for k in 1 2 3 4 5; do hi focus key 0x0D; sleep 2; grep -q "WorksTest: combat ended" "$HL" && break; done
sleep 4

# --- 5. Clicks on or next to the host's character ---
# (as the reporter suggested: the host standing on open floor; the joiner clicks its tile, the floor beyond it, the
#  floor next to it; the start of the save: the host at 31,24, Mira at 31,23)
hrun 'wt.goto 31 24'; sleep 2; jrun 'coop.go 28 23'; sleep 5
h5=$(wc -l < "$HL")
hrun 'coop.watch Mira 24'; jrun 'coop.watch Mira 24'
jrun 'coop.go 31 24'; sleep 6      # onto the host's own tile
jrun 'coop.go 33 24'; sleep 6      # beyond it
jrun 'coop.go 30 24'; sleep 6      # next to it
hrun 'wt.near'; jrun 'wt.near'; sleep 2
for t in '28 23' '31 24' '33 24' '30 24' '32 24'; do hrun "coop.step Mira $t"; done
w5=$(from "$HL" "$h5" | grep -E "watch: Mira ")
jump5=$(echo "$w5" | awk '{ split($8, p, ","); if (n++ && ((p[1]-x)^2 + (p[2]-y)^2) > 1.2) { print "jump " x "," y " -> " p[1] "," p[2]; exit } x = p[1]; y = p[2] }')

# --- 7. Another mod's key, button and popup for a joiner (before the zone change) ---
h7=$(wc -l < "$HL"); j7=$(wc -l < "$JL")
ji focus key 0x55; waitfor "$HL" "tester pressed WorksTest/gift" 10; sleep 2
ji focus key 0x1B; sleep 1     # the gift window the key's handler opened on the joiner's own screen
jrun 'wt.clickgift'; sleep 3
hrun 'wt.askas Mira'; sleep 3; shot 7-popup
ji focus key 0x0D; sleep 3
s7h=$(from "$HL" "$h7"); s7j=$(from "$JL" "$j7")

# --- 6. A blue exit ---
hrun 'wt.goto 25 2'; sleep 1; hrun 'wt.put Mira 26 3'; sleep 2
nl=$(grep -c "WorksTest: line" "$HL"); w=$(grep -c "tester is in the world" "$HL")
hrun 'wt.use asd 2b06d453'; waitcount "$HL" "WorksTest: line" $((nl + 1)) 15; sleep 2
hi focus key 0x31; waitfor "$HL" "saves: zone loaded: LU-SouthGateStation" 60     # answer 1: Level 1
waitcount "$HL" "tester is in the world" $((w + 1)) 40; sleep 5
hrun 'wt.near'; jrun 'wt.near'; hrun 'wt.exits'
w=$(grep -c "tester is in the world" "$HL")
jrun 'coop.exit 15 8'; waitcount "$HL" "tester is in the world" $((w + 1)) 40; sleep 5
hrun 'wt.near'; jrun 'wt.near'; hrun 'coop.who'
n6h=$(last "$HL" "WorksTest: near:"); n6j=$(last "$JL" "WorksTest: near:")
shot 6-exit
hrun 'works.health'
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$3" "$2" | cut -c1-200))"; else pass=$((pass+1)); fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-300))"; fi; }
same() { if [ -n "$2" ] && [ "$2" = "$3" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (host: $(echo "$2" | cut -c1-250); joiner: $(echo "$3" | cut -c1-250))"; fi; }
check "the joiner got the world"                    "$HL" "Coop: tester is in the world"
# 1. doors and cameras
is    "the door the host opens plays its sound on the joiner's copy" "$s1j" "${door:-none} .* open_close [A-Za-z]*Open"
is    "... and its closing"                         "$s1j" "${door:-none} .* open_close [A-Za-z]*Close"
check "the host's camera warning is sent"           "$HL" "camera: camera [0-9a-f]{8} warning"
is    "... the joiner's camera plays it"            "$s1j" "camera CameraWarning"
is    "... and the reset"                           "$s1j" "camera CameraReset"
# 2. lights
lit() { echo "$1" | grep -oE "${sw:-none}[^;]*" | head -1; }
dev() { echo "$1" | sed 's/.*devices: //'; }
is    "the host's light switch turned on"           "$(lit "$l1h")" " on True "
same  "... on alike on the joiner's copy"           "$(lit "$l1h")" "$(lit "$l1j")"
same  "... the powered devices alike"               "$(dev "$d1h")" "$(dev "$d1j")"
on() { echo "$1" | sed 's/.*lights on: //'; }
if [ -n "$o1h" ] && [ "$(on "$o1h")" != "$(on "$o0h")" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: the switch turned lights on on the host (before: $(on "$o0h" | cut -c1-120); after: $(on "$o1h" | cut -c1-120))"; fi
same  "... the same lights on on the joiner's copy (the lit room)" "$(on "$o1h")" "$(on "$o1j")"
same  "off again: alike on the joiner's copy"       "$(lit "$l2h")" "$(lit "$l2j")"
same  "... the same lights on on the joiner's copy" "$(on "$o2h")" "$(on "$o2j")"
same  "... the powered devices alike"               "$(dev "$d2h")" "$(dev "$d2j")"
# 3. attack preview
pct() { echo "$1" | grep -oE "[0-9.]+% at [0-9.]+ tiles"; }
is    "Mira's pistol chance on the host"            "$c1h" "chance: Mira -> Waylon: [0-9.]+% .*ranged"
same  "... the same on the joiner's copy"           "$(pct "$c1h")" "$(pct "$c1j")"
same  "... and further away"                        "$(pct "$c2h")" "$(pct "$c2j")"
mel() { echo "$1" | grep -oE "unaware [A-Za-z]+ .*chance [0-9.]+%" | sed 's/ (knows [A-Za-z]*)//'; }
is    "Mira's fists against Waylon on the host: he has seen her, his defence counts" "$m3h" "unaware False \(knows True\).*chance [0-9.]+%"
same  "... the same terms and chance on the joiner's copy (it showed 95%: nobody notices anyone on a copy)" "$(mel "$m3h")" "$(mel "$m3j")"
is    "Mira's Stealth cooldown from her placement counts down on the joiner's copy (it stayed at 5 s)" "${cd3j:-none}" "cooldowns: Mira: " && is "... (no Stealth cooldown left 8 s after)" "$(echo "$cd3j" | grep -c 'SA.Stealth')" "^0$"
check "a bark (a conversation of one line) is said over Waylon's head on the host" "$HL" "bark: Waylon True, a conversation window up: False"
check "... and on the joiner's copy"                "$JL" "mirror: Waylon says \"If you see any Lurkers, run.\" \(as on the host\)"
never "... not as a conversation there"             "$JL" "conversation: Waylon: If you see any Lurkers"
never "... which then held up the joiner's clicks"  "$JL" "wait: a conversation is going"
is    "the door is closed and unlocked before Mira's clicks" "$d3a" "440bb31a at .* closed$"
is    "... a click on the floor behind it, then on it: the door opens" "$d3b" "440bb31a at .* open"
# 4. XP
is    "XP gained in a fight shows on the joiner's copy at once" "$x4" "mirror: Mira's XP [0-9]+ -> [0-9]+"
# 5. clicks by the host
is    "Mira walked on the host"                     "$w5" "watch: Mira [0-9.,]+ walking"
is    "... and moved"                                "$(echo "$w5" | awk '{print $8}' | sort -u | wc -l)" "^ *([3-9]|[1-9][0-9]+)$"
is    "... without a jump to another tile"          "${jump5:-none}" "^none$"
never "... nor a walk from another tile"            "$HL" "couldn't walk from .*: walks from"
check "a click on the host's tile walks Mira next to it" "$HL" "Mira: 31,24 is asd's tile: to [0-9]+,[0-9]+ next to it"
never "... not onto it"                             "$HL" "watch: Mira 31\.00,24\.00 "
rep=$(grep -oE "mirror: .* stopped at .*: put where the host has it, .*" "$JL" | sort | uniq -c | sort -rn | awk '$1 > 3' | head -1)
is    "... the joiner's copy isn't put on the same tile again and again (sliding, #12)" "${rep:-none}" "^none$"
# 6. blue exit
check "Mira took the exit within the zone"          "$HL" "Coop: Mira went into .* through an exit"
same  "both games show both in the same place after it" "$(echo "$n6h" | grep -oE "(asd|Mira) at \{X:[0-9]+ Y:[0-9]+" | sort | tr '\n' ' ')" "$(echo "$n6j" | grep -oE "(asd|Mira) at \{X:[0-9]+ Y:[0-9]+" | sort | tr '\n' ' ')"
check "the host's sheet exports while travelling (body out of an area)" "$HL" "export while travelling: asd's gear: .*; export ok"
check "... with the HUD's handlers on it then (what failed)" "$HL" "export while travelling: asd's gear: i:dvx"
never "... never failing"                           "$HL" "can't export asd|export while travelling: .*export failed"
# 7
c7() { if echo "$2" | grep -qE "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
check "a mod's world change is refused on the copy (Simulation.Refused)" "$JL" "WorksTest: refused: .* for WorksTest"
c7 "... sent to the host and pressed there"        "$s7h" "tester pressed WorksTest/gift"
c7 "... its handler ran with Mira as the player, with effect" "$s7h" "unaware key: Mira pressed the gift key: coins True"
c7 "the joiner's click on a mod's button (Ui.Click)" "$s7j" "click gift: True"
c7 "... clicked on the host"                       "$s7h" "tester clicked WorksTest/Test gift"
c7 "... with Mira as the player, with effect"      "$s7h" "unaware button: Mira clicked Test gift: coins True"
c7 "a mod's popup for Mira is shown (host: sent)"  "$s7h" "askas Mira: True"
c7 "... answered on the joiner's screen: yes on the host" "$s7h" "unaware: Mira said yes"
never "every Works method Co-op patches was found (host)" "$HL" "works: .* wasn't found"
never "... (joiner)"                                "$JL" "works: .* wasn't found"
never "other areas' characters aren't sent to the joiner" "$JL" "mirror: .* not put at"
never "no message failed on the joiner"             "$JL" "Coop: message (CAMSND|XP|DOOR|LIGHTS)"
never "no errors on the joiner"                     "$JL" "\[Error\]"
check "nothing failed to start (host)"              "$HL" "parts that didn't start: none"
never "no patch failed (host)"                      "$HL" "UnderRailWorks: patch .* failed"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op play test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
