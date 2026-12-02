#!/usr/bin/env bash
# New state made by the game on .NET 10, saved, then loaded by the stock game (TODO.md "More save testing"): loading
# and re-saving the player's saves (check-saves.sh) only re-writes what .NET Framework once made; this makes new
# objects in a .NET 10 game and saves after each:
#   ns-craft  caltrops crafted from steel (the crafting code's products)
#   ns-trade  bought from a merchant (a store's item, money changing hands)
#   ns-trap   a status effect on the player and a bear trap set on the floor (a new map entity)
#   ns-fight  a fight started (if the game lets it save then)
#   ns-zone   another zone entered (South Gate Station: a new zone's state)
#   config.dat  the game's settings with a key binding changed, written by the game's own writer
# then every one of those save folders through the stock game's loader (tools/savecheck/check-saves.sh --only).
# Usage: tools/smoketest/newstate.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/newstate}"; need_save
export TEST_GAME="$WORK/game" RUN=newstate
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
SAVES="$RUN_DIR/prefix/$GAME_DOCS/Saves"; OUT="$WORK/saves"; rm -rf "$OUT"; mkdir -p "$OUT"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
saved() { run "wt.save $1"; sleep 4; [ -d "$SAVES/$1" ] && cp -r "$SAVES/$1" "$OUT/" && echo "saved $1" || echo "not saved: $1 ($(grep "wt.save $1 ->" "$LOG" | tail -1 | sed 's/.*-> //'))"; }

printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 6

run 'wt.giveto asd components\metalplates\steel 1' 'wt.craftas asd caltrops metal=steel'
saved ns-craft
run 'wt.merchant' 'wt.giveto asd currency\StygianCoin 500' 'wt.opentrade Trader'; sleep 4
run 'works.tradebuy *' 'works.tradeoffer currency.sc 50' 'wait 1' 'works.tradeaccept'; sleep 3
saved ns-trade
run 'wt.fx asd crippled' 'wt.goto 19 3'; sleep 3
run 'wt.giveto asd traps\beartrap 1' 'wt.settrap asd 20 3'; sleep 6
saved ns-trap
run 'wt.anger Waylon'; sleep 6
saved ns-fight
run 'wt.travelto lu-southgatestation elevatorEntrance'; waitfor "$LOG" "zone loaded: lu-southgatestation" 90; sleep 8
saved ns-zone
# config.dat written by the game on .NET 10 with a changed key binding (the game's own writer, as its options' Accept).
run 'works.saveconfig Inventory F11'; sleep 2
cp "$RUN_DIR/prefix/$GAME_DOCS/config.dat" "$OUT/config.dat" 2>/dev/null && echo "config.dat written" || echo "FAIL: no config.dat"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

grep -E "craftas|tradeaccept|settrap|wt.anger|wt.travelto|saveconfig" "$LOG" | grep 'console:' | sed 's/^/  /' | cut -c1-160
n=$(ls "$OUT" | wc -l); echo "$n new-state saves; the stock game's loader on them:"
[ "$n" -gt 0 ] || { echo "FAIL: no saves made"; exit 1; }
bash "$REPO/tools/savecheck/check-saves.sh" --only "$OUT"/* 2>&1 | tail -15
