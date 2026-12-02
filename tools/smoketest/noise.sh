#!/usr/bin/env bash
# Noises and investigations (WorksTest's NoiseTest.cs, group J) with the Noisemaker example:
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
# - its device (thrown at tiles next to the player, where the game's throw never scatters (at
#   2+ tiles it missed 1 in 3 and the device steps failed); World.SpawnObject, VisualEffects.Play; Seconds=15 in this copy's config/Noisemaker.ini): lying where
#   it landed while it ticks (noise-device.png); a gunner sent to look comes to its tile; blocking nothing: the player
#   walks onto it, a second one thrown onto the same tile (the player standing on it) ticks too, both devices there,
#   nothing moved, then a rathound walks onto it (WalkTo); each shorts out in the game's electricity effects
#   (noise-fizzle-1..6.png) and is gone (noise-gone.png); thrown onto a loot bag (the bag stays, unmoved) and onto the
#   player's own tile; a device put on a prop's tile directly (World.SpawnObject); the low-level SpawnObject at an
#   exact place and VisualEffects.Play with its refusals (wt.jlow);
# - then from the save again: a save made mid-tick with one of the game's effects playing (the device is back on the
#   map after it, noise-saved.png), loaded: no device, the ticking stopped, the effect still playing and finishing by
#   itself; the stock game's loader reads that save (tools/savecheck); a zone change mid-tick: ticking stopped, no
#   device.
# Usage: tools/smoketest/noise.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/noise}"; need_save
export TEST_GAME="$WORK/game" RUN=noise EXTRA_MODS="Noisemaker ${EXTRA_MODS:-}"
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] && [ -d "$MODS/Noisemaker" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
mkdir -p "$TEST_GAME/UnderRailWorks/config"; printf 'Radius=10\nSeconds=15\n' > "$TEST_GAME/UnderRailWorks/config/Noisemaker.ini"
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
SAVES="$RUN_DIR/prefix/$GAME_DOCS/Saves"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
# The commands, then until the last one answered (a new answer: the same command may have run before).
run() { local last="${!#}"; local pat="console: ${last//\\/\\\\} ->"; local n; n=$(grep -cE "$pat" "$LOG"); printf '%s\n' "$@" > "$AUTO"; local k=0; until [ "$(grep -cE "$pat" "$LOG")" -gt "$n" ] || [ $k -ge 160 ]; do sleep 0.25; k=$((k+1)); done; }
# A Noisemaker thrown at the current tile (wt.jthrow), back once it landed; LANDED: when (seconds, epoch).
throw() { local n; n=$(grep -c "noisemaker landed" "$LOG"); printf 'wt.jthrow\n' > "$AUTO"; local k=0; until [ "$(grep -c 'noisemaker landed' "$LOG")" -gt "$n" ] || [ $k -ge 80 ]; do sleep 0.25; k=$((k+1)); done; LANDED=$(date +%s.%N); sleep 0.3; }
# Sleep until S seconds after epoch time T.
until_after() { local w; w=$(python3 -c "import time; print(max(0.0, $1 + $2 - time.time()))"); sleep "$w"; }
zoneloads() { grep -c 'saves: zone loaded' "$LOG"; }
lines() { wc -l < "$LOG"; }
# Until PATTERN matches more often than COUNT times (a new match), at most SECONDS.
waitmore() { local k=0; until [ "$(grep -cE "$1" "$LOG")" -gt "$2" ] || [ $k -ge $((${3:-60} * 4)) ]; do sleep 0.25; k=$((k+1)); done; }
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
sleep 4     # the flare's cooldown (5 s), which the Noisemaker shares
run 'wt.jflare live'; waitfor "$LOG" "j: landing flare" 15; sleep 2
"$SKILL/shot.sh" "$WORK/noise-flare.png" 50 >/dev/null 2>&1
run 'wt.jafter'; sleep 1
# The Noisemaker shares the flare's cooldown ("throwFlare", 5 s; it stands still in a fight): a throw within 5 s of
# the last one is refused (UseAt False). Wait it out before every throw.
sleep 6
# The device: where it lands; the gunners sent to look come to it (distances to the landing tile: jtrack).
run 'wt.jtarget near'
throw; T1=$LANDED
run 'wt.jtarget landed' 'wt.jdevices'
"$SKILL/shot.sh" "$WORK/noise-device.png" >/dev/null 2>&1
TRACK_FROM=$(lines); m=$(grep -cE "j: track done" "$LOG"); run 'wt.jtrack 6'; waitmore "j: track done" "$m" 20; TRACK_TO=$(lines)
# Not in the way: a second one lands on the same tile while the first ticks; the player walks onto them, then a
# gunner no noise has sent anywhere (WalkTo).
DEVICE_FROM=$(lines)
run 'wt.jclear'
run 'wt.jtarget landed'; throw; T2=$LANDED
run 'wt.jdevices'
"$SKILL/shot.sh" "$WORK/noise-two.png" >/dev/null 2>&1
run 'wt.jwalk player 0 0'; sleep 4; run 'wt.jpos player 0 0'
run 'wt.jwalk player off'; sleep 3
run 'wt.jwalk JWalker 0 0'
m=$(grep -cE "noisemaker shorted out at .*; ticking 0" "$LOG")
until_after "$T2" 14.6
for i in 1 2 3 4 5 6; do "$SKILL/shot.sh" "$WORK/noise-fizzle-$i.png" >/dev/null 2>&1; done
run 'wt.jpos JWalker 0 0'
waitmore "noisemaker shorted out at .*; ticking 0" "$m" 20; sleep 2.5
run 'wt.jdevices'
"$SKILL/shot.sh" "$WORK/noise-gone.png" >/dev/null 2>&1
# Occupied tiles: a loot bag, the player's own tile, a prop (the game decides where a throw at a prop lands, or
# doesn't throw; a device put on the prop's tile directly).
run 'wt.jbag' 'wt.jtarget player' 'wt.jwalk player off'; sleep 4
run 'wt.jtarget bag'; throw; T3=$LANDED; run 'wt.jdevices'
"$SKILL/shot.sh" "$WORK/noise-bag.png" 50 >/dev/null 2>&1
until_after "$T3" 6
run 'wt.jtarget player'; throw; T3=$LANDED; run 'wt.jdevices'
until_after "$T3" 6
PROP_AT=$(lines)     # (a throw at a prop 2-5 tiles away may scatter: not counted with the ones next to the player)
run 'wt.jtarget prop'; throw; run 'wt.jdevices'
run 'wt.jobject objects\explosives\tnt-active' 'wt.jdevices'
"$SKILL/shot.sh" "$WORK/noise-prop.png" 50 >/dev/null 2>&1
DEVICE_TO=$(lines)
# The low-level members and their refusals.
run 'wt.jtileat 900 300' 'wt.jlow'; sleep 6; run 'wt.jgone'
m=$(grep -cE "noisemaker shorted out at .*; ticking 0" "$LOG"); waitmore "noisemaker shorted out at .*; ticking 0" "$m" 30; sleep 6
run 'wt.jtileat 900 300'
run 'wt.jcombat'; waitfor "$LOG" "j: landing works.noisemaker.noisemaker .* AP [0-9]" 40; sleep 1
run 'wt.jafter'; sleep 1
# From the save again (out of the fight): a save made while one ticks, loaded; then a zone change while one ticks.
n=$(zoneloads); printf 'wt.load %s\n' "$SAVE" > "$AUTO"; k=0; until [ "$(zoneloads)" -gt "$n" ] || [ $k -ge 90 ]; do sleep 1; k=$((k+1)); done; sleep 8
run 'wt.jtileat 900 300'; throw
run 'wt.jeffect electricitycreep 1 0 12'
SAVED_FROM=$(lines)
run 'wt.save nmtick'; sleep 5
run 'wt.jdevices'
"$SKILL/shot.sh" "$WORK/noise-saved.png" 50 >/dev/null 2>&1
rm -rf "$WORK/nmtick"; cp -r "$SAVES/nmtick" "$WORK/" 2>/dev/null
LOADED_FROM=$(lines)
n=$(zoneloads); run 'wt.load nmtick'; k=0; until [ "$(zoneloads)" -gt "$n" ] || [ $k -ge 90 ]; do sleep 1; k=$((k+1)); done; sleep 2
run 'wt.jdevices' 'wt.jgone'
sleep 25
EFFECT_FROM=$(lines)
run 'wt.jgone'
run 'wt.jtileat 900 300'; throw
ZONE_FROM=$(lines)
run 'wt.travelto lu-southgatestation elevatorEntrance'; waitfor "$LOG" "zone loaded: lu-southgatestation" 90; sleep 5
run 'wt.jdevices'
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
check "the Noisemaker thrown (UseAt queues it)"   "j: noisemaker \[works.noisemaker.noisemaker\] Noisemaker, icon works:Noisemaker:item.works.noisemaker.noisemaker, UseAt True, count 2 -> "
check "... it flies: lands 200+ ms after the use" "j: landing works.noisemaker.noisemaker by .* at [0-9]+,[0-9]+ \(aimed [0-9]+,[0-9]+\), ([2-9][0-9]{2}|[0-9]{4,}) ms after the use"
check "... the noise where it landed"             "Noisemaker: noisemaker landed at [0-9]+,[0-9]+ \(radius 10\): 3 going to look"
check "... one used up, no flare; its device lying there" "j: after [0-9]+ ms: works.noisemaker.noisemaker count 1, AP none \(not in combat\), new objects 1 \[Noisemaker at [0-9]+,[0-9]+\]"
check "a stock flare lands too, leaves one"       "j: after [0-9]+ ms: flare count 0, AP none \(not in combat\), new objects 1 "
# ItemUse.Tile in Items.Landing is where the game put the burning flare.
landed=$(grep -oE "j: landing flare by .* at [0-9]+,[0-9]+ " "$LOG" | grep -oE "[0-9]+,[0-9]+ $" | head -1)
lying=$(grep -oE "j: after [0-9]+ ms: flare count .*\[[^]]* at [0-9]+,[0-9]+\]" "$LOG" | grep -oE "[0-9]+,[0-9]+\]$" | tr -d ']' | head -1)
if [ -n "$landed" ] && [ "${landed% }" = "$lying" ]; then ok; else bad "the flare lies on Items.Landing's tile (landing ${landed:-?}, flare at ${lying:-?})"; fi
check "in a fight: thrown, AP spent"              "j: combat throw: AP [0-9]+ -> [0-9]+ at once, UseAt True"
check "... landed with less AP"                   "j: landing works.noisemaker.noisemaker by .*, AP ([0-9]|[1-4][0-9]), count [0-9]+"
# The device.
part() { sed -n "$(( $1 + 1 )),$2p" "$LOG"; }
in_part() { if grep -qE "$4" <<< "$(part "$2" "$3")"; then ok; else bad "$1 (expected: $4)"; fi; }
check "the device where it landed"                "j: devices 1 \[[0-9.]+,[0-9.]+\]; on [0-9]+,[0-9]+: [0-9]+ before, 0 moved or gone"
tracked=$(part "$TRACK_FROM" "$TRACK_TO" | grep "j: track" | grep -oE "J[A-Za-z0-9]+ [0-9.]+" | awk '{print $2}' | sort -n | head -1)
if [ -n "$tracked" ] && awk -v d="$tracked" 'BEGIN{exit !(d <= 1.0)}'; then ok; else bad "a gunner sent to look came to the device's tile (nearest ${tracked:-?})"; fi
in_part "the device's throws next to the player land where aimed" "$DEVICE_FROM" "$DEVICE_TO" "j: landing works.noisemaker.noisemaker by .* at ([0-9]+,[0-9]+) \(aimed \1\)"
if part "$DEVICE_FROM" "$PROP_AT" | grep -E "j: landing works.noisemaker.noisemaker by .* \(aimed " | grep -qvE " at ([0-9]+,[0-9]+) \(aimed \1\)"; then bad "every device throw next to the player hit its tile"; else ok; fi
in_part "a gunner to walk onto it"                "$DEVICE_FROM" "$DEVICE_TO" "j: clear: throwing [0-9]+, [0-9]+ despawned; JWalker at [0-9]+,[0-9]+"
in_part "a second on the same tile, both tick"    "$DEVICE_FROM" "$DEVICE_TO" "noisemaker landed at ([0-9]+,[0-9]+) .*; ticking 2"
in_part "... both devices there"                  "$DEVICE_FROM" "$DEVICE_TO" "j: devices 2 \[([0-9.]+,[0-9.]+) \1\]; on [0-9]+,[0-9]+: [0-9]+ before, 0 moved or gone"
in_part "... the player walks onto them"          "$DEVICE_FROM" "$DEVICE_TO" "j: pos asd [0-9.]+,[0-9.]+, 0\.[0-4][0-9] from"
in_part "... the gunner walks onto it"            "$DEVICE_FROM" "$DEVICE_TO" "j: walk JWalker from .*: ordered True"
in_part "... and gets there"                      "$DEVICE_FROM" "$DEVICE_TO" "j: pos JWalker [0-9.]+,[0-9.]+, 0\.[0-4][0-9] from"
in_part "it shorts out: effects, device removed"  "$DEVICE_FROM" "$DEVICE_TO" "noisemaker shorted out at [0-9]+,[0-9]+: effects True/True, device removed True; ticking 1"
in_part "... both"                                "$DEVICE_FROM" "$DEVICE_TO" "noisemaker shorted out at [0-9]+,[0-9]+: effects True/True, device removed True; ticking 0"
in_part "... no device left"                      "$DEVICE_FROM" "$DEVICE_TO" "console: wt.jdevices -> 0 devices"
in_part "on a loot bag: the bag stays, unmoved"   "$DEVICE_FROM" "$DEVICE_TO" "j: devices 1 .*; on [0-9]+,[0-9]+: [0-9]+ before, 0 moved or gone; bag listed True at ([0-9.]+,[0-9.]+) \(was \1\)"
in_part "on the player's tile"                    "$DEVICE_FROM" "$DEVICE_TO" "j: target player .*: on it asd .*"
in_part "... the player unmoved"                  "$DEVICE_FROM" "$DEVICE_TO" "j: devices [12] .* 0 moved or gone.* \| now asd "
in_part "a device put on a prop's tile"           "$DEVICE_FROM" "$DEVICE_TO" "j: object objects.explosives.tnt-active on [0-9]+,[0-9]+: kind Prop, TNT at"
if grep -qE "j: devices .* [1-9][0-9]* moved or gone" <<< "$(part "$DEVICE_FROM" "$DEVICE_TO")"; then bad "nothing on a device's tile moved"; else ok; fi
check "low-level: SpawnObject at its corner"      "j: low object .* \(asked [0-9.]+,[0-9.]+, its middle 0\.[0-4][0-9],0\.[0-4][0-9] further\), removed True; character null, unknown null"
check "... effects played, refusals"              "effects looped True, timed True, new objects 2; refused: both 0 False, no animation False, no name False, unknown False, no area False"
check "... the effects took themselves off"       "j: gone: 0 of 2 left"
in_part "saved mid-tick"                          "$SAVED_FROM" "$LOADED_FROM" "saves: saving nmtick"
in_part "... the device back after the save"      "$SAVED_FROM" "$LOADED_FROM" "j: devices 1 \[[0-9.]+,[0-9.]+\]"
in_part "loaded: ticking stopped"                 "$LOADED_FROM" "$EFFECT_FROM" "noisemaker: (game loaded|no player): 1 stopped, sounds playing 0"
in_part "... no device"                           "$LOADED_FROM" "$EFFECT_FROM" "console: wt.jdevices -> 0 devices"
in_part "... the game's effect kept, playing"     "$LOADED_FROM" "$EFFECT_FROM" "j: gone: 1 of 1 left"
in_part "... and over by itself"                  "$EFFECT_FROM" "$ZONE_FROM" "j: gone: 0 of 1 left"
in_part "zone change mid-tick: stopped"           "$ZONE_FROM" "$(lines)" "noisemaker: zone left: 1 stopped, sounds playing 0, devices on the map 0"
in_part "... no device"                           "$ZONE_FROM" "$(lines)" "console: wt.jdevices -> 0 devices"
never "nothing failed"                            "j: .*Exception|noisemaker.*Exception|PatchGuard"
echo "the stock game's loader on the mid-tick save:"
if [ -d "$WORK/nmtick" ]; then
    out=$(bash "$REPO/tools/savecheck/check-saves.sh" --only "$WORK/nmtick" 2>&1 | tail -4); echo "$out"
    grep -q "Save check passed" <<< "$out" && ok || bad "the stock game loads the mid-tick save"
else bad "the mid-tick save was copied"; fi
echo "noise test: $pass passed, $fail failed (log: $LOG; shots: $WORK/noise-before.png, noise-walking.png, noise-after.png, noise-landed.png, noise-flare.png, noise-device.png, noise-two.png, noise-fizzle-1..6.png, noise-gone.png, noise-bag.png, noise-prop.png, noise-saved.png)"
[ $fail = 0 ]
