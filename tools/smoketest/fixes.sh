#!/usr/bin/env bash
# Behaviour fixed once, kept fixed:
# - Containers.Opened isn't raised for an open a Containers.Opening handler cancelled (it was: a postfix runs even
#   when a prefix skipped the game's method);
# - a World.Place character taken out with World.Despawn stays out when another placement is made in the zone (it
#   came straight back: SpawnPlacements re-placed everything not in the world), and comes back on World.Place for it;
# - a quick slot asks Equipment.Equipping (ItemMoves.MoveAs into slot:0 while WorksTest blocks, then not);
# - World.ObjectUsed is raised for the container opened (Kind Container, its Container).
# Usage: tools/smoketest/fixes.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/fixes}"; need_save
export TEST_GAME="$WORK/game" RUN=fixes
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 6

# Containers: the first one in the zone, opened while blocked, then not.
run 'wt.containers'; sleep 1
BOX="$(grep -oE 'containers: [0-9a-f]{8}' "$LOG" | head -1 | cut -d' ' -f2)"
run 'wt.block' "wt.openbox $BOX"; sleep 2
OPENED_BLOCKED="$(grep -c 'container opened by' "$LOG")"
run 'wt.unblock' "wt.openbox $BOX"; sleep 2
OPENED_AFTER="$(grep -c 'container opened by' "$LOG")"

# Placements: a cat, despawned, then another placement in the zone, then the cat placed again.
run 'wt.petplace 3 0 a'; sleep 2
run 'wt.placed wt_pet_3_0_a' 'wt.despawnplaced wt_pet_3_0_a'; sleep 1
run 'wt.petplace 4 1 b'; sleep 2
run 'wt.placed wt_pet_3_0_a'; sleep 1
AFTER_OTHER="$(grep -E 'console: wt.placed wt_pet_3_0_a -> ' "$LOG" | tail -1)"
run 'wt.petplace 3 0 a'; sleep 2
run 'wt.placed wt_pet_3_0_a'; sleep 1
# Quick slots ask Equipment.Equipping too (they didn't: the check wanted the generic gear slot type itself).
run 'wt.giveto asd consumables\\medicine\\bandage 2'; sleep 2
run 'wt.block' 'wt.moveas asd bag:med.bandage|75|2 slot:0'; sleep 2
run 'wt.unblock' 'wt.moveas asd bag:med.bandage|75|2 slot:0'; sleep 2
# ItemMoves.Places' key for that slot ("slot:0 <the game's name>"), as MoveAs takes it: back to the bag.
run 'wt.moveplace asd 0'; sleep 2
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
[ -n "$BOX" ] && ok || bad "a container in the zone"
check "the blocked open was refused"              "blocked container"
check "World.ObjectUsed for the container opened" "used: Container $BOX by .* \\(container\\)"
[ "$OPENED_BLOCKED" = 0 ] && ok || bad "no Containers.Opened for the refused open (got $OPENED_BLOCKED)"
[ "$OPENED_AFTER" -ge 1 ] && ok || bad "Containers.Opened for the open that went through"
check "the cat was placed"                        "console: wt.placed wt_pet_3_0_a -> placed wt_pet_3_0_a: True"
check "despawned"                                 "console: wt.despawnplaced wt_pet_3_0_a -> despawn: True"
echo "$AFTER_OTHER" | grep -q ": False" && ok || bad "still away after another placement in the zone ($AFTER_OTHER)"
[ "$(grep -cE 'console: wt.placed wt_pet_3_0_a -> placed wt_pet_3_0_a: True' "$LOG")" -ge 2 ] && ok || bad "back after World.Place for it"
check "a quick slot refused while Equipping cancels"  "blocked equipping Bandage"
check "... and filled once it doesn't"           "moveas asd bag:med.bandage\\|75\\|2 -> slot:0: done"
check "a slot key from ItemMoves.Places works in MoveAs" "console: wt.moveplace asd 0 -> moveplace asd slot:0 [^ ]+ \\(med.bandage\\) -> bag: done"
echo "fixes test: $pass passed, $fail failed (log: $LOG)"
[ $fail = 0 ]
