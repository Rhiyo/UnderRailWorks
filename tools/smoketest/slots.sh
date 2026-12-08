#!/usr/bin/env bash
# Mods' equipment slots (EquipmentSlots, Ui.ItemSlot, Windows.Opened): WorksTest's "charm" slot (anything but
# money) placed in the inventory window by the mod. An item put in is worn (Equipment.Worn, Equipped), out of the bag;
# money is refused; a slot on an NPC (Waylon) too; it stays through a zone change and a save + load; the save, as the stock game reads it, has the item
# in the bag (tools/savecheck). The item: a steel plate (given first).; taking it out puts it back in the bag. Works' own moves of the item around the save and the load raise no
# Inventory.ItemRemoved. Inventory.Put returns the bag's item that holds what was put (wt.put: bandages, which stack).
# Usage: tools/smoketest/slots.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/slots}"; need_save
export TEST_GAME="$WORK/game" RUN=slots
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
SAVES="$RUN_DIR/prefix/$GAME_DOCS/Saves"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 6
run 'wt.giveto asd components\\metalplates\\steel 1' 'wt.giveto asd currency\\StygianCoin 5'; sleep 2
run 'wt.charm put steel'; sleep 1
run 'wt.charm coin'; sleep 1
run 'wt.open Inventory'; sleep 3
"$SKILL/shot.sh" "$WORK/inventory.png" 100 >/dev/null 2>&1
run 'wt.open Inventory'; sleep 1
run 'wt.giveto Waylon components\\metalplates\\steel 1'; sleep 1
run 'wt.charmof Waylon put Steel'; sleep 1
SAVE_FROM=$(wc -l < "$LOG")
run 'wt.save slotsave'; sleep 5
rm -rf "$WORK/slotsave"; cp -r "$SAVES/slotsave" "$WORK/" 2>/dev/null
run 'wt.charm'; sleep 1
run 'wt.travelto lu-southgatestation elevatorEntrance'; waitfor "$LOG" "zone loaded: lu-southgatestation" 90; sleep 6
run 'wt.charm'; sleep 1
run 'wt.load slotsave'; waitfor "$LOG" "slots: .* back in mods' slots" 120; sleep 6
run 'wt.charm'; sleep 1
run 'wt.charmof Waylon'; sleep 1
TAKE_AT=$(wc -l < "$LOG")
run 'wt.charm take'; sleep 1
run 'wt.put'; sleep 1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $2)"; fi; }
check "put in: worn, out of the bag, Equipped" "charm put [^?]*: True"
check "... the slot's state"                  "charm: [^e][^,]*, worn list has it True, in bag False"
check "... Equipped fired"                    "equipped: [^C].* on asd"
check "money refused (the mod's rule)"        "charm put coin: False"
check "the mod placed its slot when the inventory opened" "charm slot placed in the inventory"
check "back after the save was written (still in the slot)" "console: wt.charm -> charm: [^e][^,]*, worn list has it True, in bag False"
check "back in the slot after loading the save (the player's and an NPC's)" "slots: 2 item\\(s\\) back in mods' slots"
check "an NPC's slot after the load"          "console: wt.charmof Waylon -> charmof Waylon: Steel Plates, worn list has it True"
check "taken out: in the bag again"           "charm take: [A-Z]"
check "Inventory.Put returns the bag's item holding it (merged: a stack, not the passed item; merge false: the item itself)" \
      "put: merged held in bag True, the passed item in bag False; unmerged is the same item True, in bag True"
# Works' own moves of the slots' items around the save and the load (out to the bag and back) aren't the bag's
# "removed" (Inventory.ItemRemoved).
if sed -n "$((SAVE_FROM+1)),${TAKE_AT}p" "$LOG" | grep -qE "inventory: removed"; then fail=$((fail+1)); echo "FAIL: no ItemRemoved for the slots' items at the save and load (found: $(sed -n "$((SAVE_FROM+1)),${TAKE_AT}p" "$LOG" | grep -m1 -E 'inventory: removed' | cut -c1-160))"; else pass=$((pass+1)); fi
[ "$(grep -cE 'console: wt.charm -> charm: [^e][^,]*, worn list has it True' "$LOG")" -ge 3 ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: in the slot after the save, the zone change and the load (3 times): $(grep -c 'console: wt.charm -> charm' "$LOG")"; }
echo "the stock game's loader on the save:"
bash "$REPO/tools/savecheck/check-saves.sh" --only "$WORK/slotsave" 2>&1 | tail -3
echo "slots test: $pass passed, $fail failed (log: $LOG, screenshot: $WORK/inventory.png)"
[ $fail = 0 ]
