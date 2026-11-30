#!/usr/bin/env bash
# Status stacks and ticks, loot rolls and store restocks (Nov 30 2026; WorksTest's RollsTest.cs):
# - StatusEffects.Apply with stacks, for a ModStatus (capped at its MaxStacks, stacking on re-apply) and a stock effect
#   (herculeanWithdrawal: Strength -1 a stack); StatusEffect.Stacks / TurnsLeft set in place (stats rebuilt);
#   ModStatus.Apply replacing; StatusEffects.Ticked for a stock effect;
# - Loot.Rolling: a spawned NPC's roll emptied, a knife added equipped (Primary) and bandages into the bag;
# - Stores.Restocking: store bigbret's own shipments removed and one added; Works' AddRestock / AddOnce still there.
# Usage: tools/smoketest/rolls.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Underrail}"
WORK="${WORK:-$HOME/.cache/underrail-test/rolls}"; SAVE="${SAVE:-dgg}"
export TEST_GAME="$WORK/game" RUN=rolls
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 6

run 'wt.stacks'; waitfor "$LOG" "b1: ticked herculeanWithdrawal" 20
run 'wt.b1off'; sleep 1
run 'wt.b1loot' 'wt.b1spawn'; sleep 2
run 'wt.b1gear'; sleep 1
run 'wt.b1store' 'wt.merchant'; sleep 2
run 'wt.b1stock'; sleep 1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "a mod status applied with stacks"               "b1: glow x3 -> Applied, stacks 3 of 5"
check "... re-applied: stacks added, capped"           "b1: glow \\+4 -> AppliedAtMaxStacks, stacks 5"
check "... stacks and turns set in place"              "b1: glow set -> stacks 2, turns left 4"
check "ModStatus.Apply replaces (capped at MaxStacks)" "b1: glow intent x9 -> AppliedAtMaxStacks, stacks 5, turns left 6"
check "a stock effect with stacks: stats follow"        "b1: herculeanWithdrawal x3 -> Applied, stacks 3; strength ([0-9]+) -> "
STR="$(grep -oE 'b1: herculeanWithdrawal x3 -> Applied, stacks 3; strength [0-9]+ -> [0-9]+' "$LOG" | grep -oE '[0-9]+ -> [0-9]+$')"
B="${STR%% *}"; A="${STR##* }"
[ -n "$STR" ] && [ $((B - A)) = 3 ] && ok || bad "3 stacks take 3 Strength ($STR)"
STR1="$(grep -oE 'b1: herculeanWithdrawal set x1 -> stacks 1; strength [0-9]+' "$LOG" | grep -oE '[0-9]+$')"
[ -n "$STR1" ] && [ -n "$B" ] && [ $((B - STR1)) = 1 ] && ok || bad "set to 1 stack: Strength rebuilt to 1 below ($B -> ${STR1:-?})"
check "an unknown code"                                "b1: unknown -> UnknownCode, exists glow True"
check "Ticked for a stock effect"                      "b1: ticked herculeanWithdrawal on .* x1, "
check "OnTick still raised (Works' handler)"           "glow tick on "
check "off again"                                      "b1: off; strength "
check "Loot.Rolling for the spawned NPC"               "b1: rolling for .*knife True, bandages True; now .*Boning Knife"
check "... the knife equipped (full condition: NPCs)" "b1: gear B1Guy: primary boningKnife condition 1;"
check "... the bandages in the bag"                    "b1: gear B1Guy: .*bag .*bandage x2"
check "Stores.Restocking: the store's shipments"       "b1: store bigbret: [0-9]+ shipments .*removed [1-9][0-9]*, added b1:coins"
check "... Works' own shipments are in the list"       "b1: store bigbret: .*now works:WorksTest:.*; b1:coins"
check "... delivered: the added one"                    "b1: stock Trader: .*currency.sc x13"
check "... and Works' restock item"                     "b1: stock Trader: .*works.WorksTest.stim x3"
never "nothing failed"                                 "its Stores.Restocking handler failed|its Loot.Rolling handler failed|its StatusEffects.Ticked handler failed"
echo "rolls test: $pass passed, $fail failed (log: $LOG)"
[ $fail = 0 ]
