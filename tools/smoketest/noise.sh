#!/usr/bin/env bash
# Noises and investigations (Nov 30 2026; WorksTest's NoiseTest.cs, group J) with the Noisemaker example:
# - Ai.CanInvestigate for spawned Ironhead gunners (soldier AI: true) and a rathound (no noise branch: false);
#   Ai.Investigate refused for the player, tiles outside the area, a rathound;
# - Stealth.MakeNoise at a tile 5 tiles from the player, radius 10: two neutral gunners 6-9 tiles from it and a hostile
#   one that hasn't seen the player (the player at Stealth 250) are sent, the far one (14+ tiles) isn't;
#   Ai.InvestigatingAt; the three walk towards the tile (the hostile one still unaware, no fight), the far one stays
#   (positions every second; screenshots noise-before.png, noise-walking.png, noise-after.png);
# - ItemUse.Tile and Items.UseAt with a stock flare (cancelled in Items.Using);
# - the Noisemaker example thrown with Items.UseAt: the game's whole throw (Items.Landing a flight's time after the use,
#   not at once), the noise made where it lands, one used up, no burning flare left (World.ObjectIds; screenshot
#   noise-landed.png) where a stock flare thrown the same way leaves one (noise-flare.png);
# - in a fight (a hostile rathound, god mode): the Noisemaker thrown on the player's turn costs AP.
# Usage: tools/smoketest/noise.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Underrail}"
WORK="${WORK:-$HOME/.cache/underrail-test/noise}"; SAVE="${SAVE:-dgg}"
export TEST_GAME="$WORK/game" RUN=noise EXTRA_MODS="Noisemaker ${EXTRA_MODS:-}"
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] && [ -d "$MODS/Noisemaker" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 3
# The world only fades in while the game's window is active: a click into it, then the save loaded again (drawing.sh).
timeout 30 "$SKILL/inp.sh" focus click 640 216 >/dev/null 2>&1; sleep 3
printf 'wt.load %s\n' "$SAVE" > "$AUTO"; sleep 2; timeout 30 "$SKILL/inp.sh" focus >/dev/null 2>&1
n=0; until [ "$(grep -c 'saves: zone loaded' "$LOG")" -ge 2 ] || [ $n -ge 60 ]; do sleep 1; n=$((n+1)); done; sleep 8

run 'wt.jsounds tick' 'wt.jcodes'; sleep 1
run 'wt.jsetup hostile'; sleep 3
run 'wt.jrefuse'; sleep 1
"$SKILL/shot.sh" "$WORK/noise-before.png" 50 >/dev/null 2>&1
run 'wt.jnoise 10' 'wt.jtrack 15'; sleep 5
"$SKILL/shot.sh" "$WORK/noise-walking.png" 50 >/dev/null 2>&1
waitfor "$LOG" "j: track done" 40
"$SKILL/shot.sh" "$WORK/noise-after.png" 50 >/dev/null 2>&1
run 'wt.jflare'; sleep 2
run 'wt.jthrow'; waitfor "$LOG" "Noisemaker: noisemaker landed" 15; sleep 1
"$SKILL/shot.sh" "$WORK/noise-landed.png" 50 >/dev/null 2>&1
run 'wt.jafter' 'wt.jtrack 4'; waitfor "$LOG" "j: track done" 20
run 'wt.jflare live'; waitfor "$LOG" "j: landing flare" 15; sleep 2
"$SKILL/shot.sh" "$WORK/noise-flare.png" 50 >/dev/null 2>&1
run 'wt.jafter'; sleep 1
# The Noisemaker shares the flare's cooldown ("throwFlare", 5 s; it stands still in a fight): a fight started within
# 5 s of the flare's throw refused the Noisemaker (UseAt False). Wait it out.
sleep 6
run 'wt.jcombat'; waitfor "$LOG" "j: landing works.Noisemaker.noisemaker .* AP [0-9]" 40; sleep 1
run 'wt.jafter'; sleep 1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
# moved NAME: its distance to the tile in the first track after the noise, and its least: "first least".
moved() { sed -n '/j: noise at/,/j: track done/p' "$LOG" | grep -oE "$1 [0-9.]+ " | awk '{d=$2+0; if (NR==1) f=d; if (NR==1 || d<m) m=d} END {print f, m}'; }
closer() { read -r f m <<< "$(moved "$1")"; if [ -n "$f" ] && awk -v f="$f" -v m="$m" 'BEGIN{exit !(m <= f - 1.5)}'; then ok; else bad "$1 walked towards the tile (from ${f:-?} to ${m:-?})"; fi; }
stayed() { read -r f m <<< "$(moved "$1")"; if [ -n "$f" ] && [ "$f" = "$m" ]; then ok; else bad "$1 stayed (from ${f:-?} to ${m:-?})"; fi; }
check "the components' codes"                     "j: code components.devices.digitaltimer = digitalTimer .*"
check "... "                                      "j: code components.scraps.electronicscraps = electronicScraps "
check "the Noisemaker's sound exists"             "j: sounds 'tick' [0-9]+: .*\bExplosiveTick\b"
check "gunners can investigate"                   "j: spawned JNear at .*attitude Neutral, can investigate True"
check "... far one too"                           "j: spawned JFar at .* 1[4-9]\.[0-9] from the tile, .*can investigate True"
check "... a hostile one"                         "j: spawned JFoe at .*attitude Hostile, can investigate True"
check "a rathound can't"                          "j: spawned JHound at .*can investigate False"
check "Investigate refuses"                       "j: refuse: player False \(can False\), outside the area False, [0-9]+ across False, null False / False, rathound False \(can False\); JNear investigating none"
check "MakeNoise sent the three in range"         "j: noise at [0-9]+,[0-9]+ radius 10: sent 3 \[(JNear|JNear2|JFoe)(, (JNear|JNear2|JFoe)){2}\]"
check "... InvestigatingAt the tile"              "j: JNear [0-9.]+ from it, investigating [0-9]+,[0-9]+"
check "... not the far one"                       "j: JFar 1[4-9]\.[0-9] from it, investigating none"
closer JNear; closer JNear2; closer JFoe; stayed JFar
check "the hostile one walked over unaware"       "j: track .*JFoe [0-9.]+ walking -> [0-9]+,[0-9]+ unaware"
never "... and no fight started"                  "j: track .*COMBAT"
check "ItemUse.Tile for a stock flare (UseAt)"    "j: using flare by .*, action Throw Flare, tile [0-9]+,[0-9]+, target null"
check "... cancelled, kept; outside refused"      "j: flare UseAt False .*outside the area False; flares left 1"
check "the Noisemaker thrown (UseAt queues it)"   "j: noisemaker \[works.Noisemaker.noisemaker\] Noisemaker, icon works:Noisemaker:item.works.Noisemaker.noisemaker, UseAt True, count 2 -> "
check "... it flies: lands 200+ ms after the use" "j: landing works.Noisemaker.noisemaker by .* at [0-9]+,[0-9]+ \(aimed [0-9]+,[0-9]+\), ([2-9][0-9]{2}|[0-9]{4,}) ms after the use"
check "... the noise where it landed"             "Noisemaker: noisemaker landed at [0-9]+,[0-9]+ \(radius 10\): 3 going to look"
check "... one used up, no flare left"            "j: after [0-9]+ ms: works.Noisemaker.noisemaker count 1, AP none \(not in combat\), new objects 0"
check "a stock flare lands too, leaves one"       "j: after [0-9]+ ms: flare count 0, AP none \(not in combat\), new objects 1 "
# ItemUse.Tile in Items.Landing is where the game put the burning flare.
landed=$(grep -oE "j: landing flare by .* at [0-9]+,[0-9]+ " "$LOG" | grep -oE "[0-9]+,[0-9]+ $" | head -1)
lying=$(grep -oE "j: after [0-9]+ ms: flare count .*\[[^]]* at [0-9]+,[0-9]+\]" "$LOG" | grep -oE "[0-9]+,[0-9]+\]$" | tr -d ']' | head -1)
if [ -n "$landed" ] && [ "${landed% }" = "$lying" ]; then ok; else bad "the flare lies on Items.Landing's tile (landing ${landed:-?}, flare at ${lying:-?})"; fi
check "in a fight: thrown, AP spent"              "j: combat throw: AP [0-9]+ -> [0-9]+ at once, UseAt True"
check "... landed with less AP"                   "j: landing works.Noisemaker.noisemaker by .*, AP [0-9]+, count 0"
never "nothing failed"                            "j: .*Exception|noisemaker.*Exception|PatchGuard"
echo "noise test: $pass passed, $fail failed (log: $LOG; shots: $WORK/noise-before.png, noise-walking.png, noise-after.png, noise-landed.png, noise-flare.png)"
[ $fail = 0 ]
