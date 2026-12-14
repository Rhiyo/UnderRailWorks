#!/usr/bin/env bash
# Co-op and the game's scripted lift rides that clear their platform: the host (asd) and the joiner (Mira) travel to
# the Deep Caverns lift (zone dc-cve, entry FromElevator, as the game's own descent arrives), stand on the exit lift's
# platform (tiles 7..10 x 4..7, the ones its scene clears) with a neutral worker, and the host plays the game's exit
# scene "Dc_ElevatorAscends" (coop.scene: CoopGame.PlayScene, as the lift's map job starts it). The scene kills every character on the
# platform that isn't the player (the game's script death) and removes the objects, then sends the player to cv-dc.
# Expected: the worker dies; Mira is spared (Co-op's CoopGame.SpareFromScripts: "a script would have killed Mira ... spared"); both
# arrive in cv-dc, Mira next to the host and alive, and the joiner's game follows.
#   tools/smoketest/coop-lift.sh            (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/cooplift}"; need_save; PORT=27698
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=cliftH "$@"; }
j() { TEST_GAME="$JOIN" RUN=cliftJ "$@"; }
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
waitcount() { local n=0; until [ "$(grep -cE "$2" "$1" 2>/dev/null)" -ge "$3" ] || [ $n -ge ${4:-60} ]; do sleep 1; n=$((n+1)); done; }
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks/UnderRailWorks.log" JL="$JOIN/UnderRailWorks/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt"
hrun() { local n; n=$(grep -c "console: " "$HL"); printf '%s\n' "$*" > "$HA"; waitcount "$HL" "console: " $((n + 1)) 15; }
coophost cliftH     # the host at its menu, hosting the save with Mira (gamecopy.sh)
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
hrun 'works.var wt_god true'
# 1. To the Deep Caverns lift, as the game's descent arrives there.
w=$(grep -c "tester is in the world" "$HL")
hrun 'wt.travelto dc-cve FromElevator'; waitcount "$HL" "tester is in the world" $((w + 1)) 120; sleep 4
# 2. Everyone on the platform the scene clears, with a neutral worker.
hrun 'wt.put asd 9 5'; sleep 1; hrun 'wt.put Mira 8 6'; sleep 1
hrun 'wt.neutral 10 6 creatures\generichumans\foundryworker'; sleep 1
npc=$(grep "WorksTest: neutral at 10,6: " "$HL" | tail -1 | tr -d '\r' | sed 's/.*neutral at 10,6: //')
hrun "wt.alive asd,Mira,$npc"
# 3. The exit scene.
w=$(grep -c "tester is in the world" "$HL")
hrun 'coop.scene Dc_ElevatorAscends'
waitcount "$HL" "tester is in the world" $((w + 1)) 120; sleep 4
hrun 'wt.alive asd,Mira'
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE -- "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE -- "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E -- "$3" "$2" | cut -c1-160))"; else pass=$((pass+1)); fi; }
before=$(grep "console: wt.alive asd,Mira," "$HL" | head -1 | tr -d '\r'); after=$(grep "console: wt.alive asd,Mira ->" "$HL" | tail -1 | tr -d '\r')
echo "before the scene: ${before#*-> }"; echo "after it: ${after#*-> }"
check "the travel to the Deep Caverns lift: both there"   <(echo "$before") "asd alive at .* of dc-cve; Mira alive at .* of dc-cve"
check "... the worker on the platform"                    <(echo "$before") "alive at 10,6 in .* of dc-cve$"
check "the scene starts (CoopGame.PlayScene)"              "$HL" "console: coop.scene Dc_ElevatorAscends -> scene Dc_ElevatorAscends: True"
check "the scene kills the worker on the platform"        "$HL" "WorksTest: died: ${npc:-none}"
check "... and spares Mira (Co-op: SpareFromScripts)"       "$HL" "party: a script would have killed Mira \\(a party member\\): spared"
never "no player dies"                                    "$HL" "WorksTest: died: (asd|Mira)"
never "... nor goes down (spared before Combat.Dying)"    "$HL" "Coop: Mira is down|WorksTest: dying: Mira"
check "both arrive in cv-dc, alive"                       <(echo "$after") "asd alive at .* of cv-dc; Mira alive at .* of cv-dc"
d=$(echo "$after" | sed -E 's/.*asd alive at ([0-9.]+),([0-9.]+) .*Mira alive at ([0-9.]+),([0-9.]+) .*/\1 \2 \3 \4/' | awk 'NF == 4 { printf "%d", sqrt(($1-$3)^2 + ($2-$4)^2) }')
if [ -n "$d" ] && [ "$d" -le 10 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: Mira arrives next to the host (${d:-?} tiles)"; fi
loads=$(grep -c "Coop: loading the host's world" "$JL")
if [ "$loads" -ge 3 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: the joiner's game follows both zones (loaded the host's world $loads time(s), expected 3)"; fi
check "nothing failed"                                    "$HL" "mods: [0-9]+ game members checked"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op lift test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
