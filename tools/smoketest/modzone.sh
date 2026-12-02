#!/bin/bash
# A save made inside a zone a mod added (the test mod ModZone, WorksTest's wt.modoff):
# - Zones.Add's zone modzone.mz_zone (ModZone, files named mz_zone; its map a copy of the game's wa-shop, put into the copy here, never committed):
#   travelled to, saved there: the save's UnderRailWorks.json records the zone and its mod ("zone"), the game's own
#   save files untouched (hard rule 2: the stock game refuses such a save with its own message, see UnderRailWorks.md).
# - Back on the main menu ModZone switched off (ModLoader.SwitchOff), the Load Game screen: selecting the save shows
#   "Made in Mod Zone (test)'s zone Test Hollow" (LoadWarning; zone.png), Load asks first naming the mod (ask.png);
#   Cancel keeps the screen.
# Usage: tools/smoketest/modzone.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/modzone}"; need_save
export TEST_GAME="$WORK/game" RUN=modzone EXTRA_MODS="ModZone"
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] && [ -d "$MODS/ModZone" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
mkdir -p "$TEST_GAME/Mods/ModZone/data/Maps"
cp "$GAME/data/maps/locale/static/wa-shop.uz" "$TEST_GAME/Mods/ModZone/data/Maps/mz_zone.uz"
cp "$GAME/data/maps/locale/static/wa-shop_l1.uzl" "$TEST_GAME/Mods/ModZone/data/Maps/mz_zone_L1.uzl"
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; WT="$TEST_GAME/Mods/WorksTest"; AUTO="$WT/autorun.txt"
SHOTS="$WORK/shots"; rm -rf "$SHOTS"; mkdir -p "$SHOTS"
SAVES="$CACHE/runs/$RUN/prefix/pfx/drive_c/users/steamuser/Documents/My Games/Underrail/Saves"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
shot() { "$SKILL/shot.sh" "$SHOTS/$1.png" >/dev/null 2>&1; }

printf 'wait 8\nwt.load %s\n' "$SAVE" > "$WT/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
closenotice "$LOG" 40
waitfor "$LOG" "zone loaded" 150; sleep 6
run 'wt.travelto modzone.mz_zone FromElevator'; waitfor "$LOG" "zone modzone\\.mz_zone" 90; sleep 6
run 'wt.save mzsave'; waitfor "$LOG" "saves: mzsave made in" 30; sleep 2
cp "$SAVES/mzsave/UnderRailWorks.json" "$WORK/mzsave.json" 2>/dev/null
run 'wt.tomenu'; sleep 12
printf 'wt.modoff ModZone\n' > "$WT/menurun.txt"; waitfor "$LOG" "console: wt.modoff ->" 30; sleep 5
shot menu
# The main menu's column (released mods + WorksTest, no lowlevel.txt): Load Game; then the newest save, the list's
# first row; then Load (bottom right).
"$SKILL/inp.sh" focus move 955 330 sleep 300 click 960 335 >/dev/null 2>&1; waitfor "$LOG" "screen: load game built" 15; sleep 2
shot list
"$SKILL/inp.sh" move 395 60 sleep 300 click 400 60 >/dev/null 2>&1; waitfor "$LOG" "load game: mzsave: " 10; sleep 1
shot zone
"$SKILL/inp.sh" move 895 666 sleep 300 click 900 666 >/dev/null 2>&1; waitfor "$LOG" "load: mzsave: " 10; sleep 2
shot ask
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
shot after
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "ModZone's zone added"                         "zones: ModZone adds zone modzone\\.mz_zone \\(Test Hollow\\)"
check "travelled into it"                            "zone modzone\\.mz_zone"
check "the save records the zone's mod"              "saves: mzsave made in ModZone's zone modzone\\.mz_zone"
if grep -q '"zone"' "$WORK/mzsave.json" 2>/dev/null && grep -q '"mod": *"ModZone"' "$WORK/mzsave.json" && grep -q '"name": *"Test Hollow"' "$WORK/mzsave.json"; then ok; else bad "UnderRailWorks.json has zone {mod ModZone, name Test Hollow} ($WORK/mzsave.json)"; fi
check "ModZone switched off on the main menu"        "modoff ModZone: ok, loaded False"
check "Load Game: the zone line"                     "load game: mzsave: Made in Mod Zone \\(test\\)'s zone Test Hollow \\(not running\\)"
check "Load asks first, naming the mod"              "load: mzsave: Made in Mod Zone \\(test\\)'s zone Test Hollow \\(Mod Zone \\(test\\) not running\\)"
never "the save wasn't loaded without the mod"       "Locale with id 'modzone\\.mz_zone' not found"
[ "${WITH_STEAM:-0}" = 1 ] || if grep -q "helper: InitSteam -> 1" "$LOG"; then bad "connected to Steam"; else ok; fi
echo "modzone test: $pass passed, $fail failed (log: $LOG; shots: $SHOTS)"
[ "$fail" -eq 0 ]
