#!/usr/bin/env bash
# Attack details in the damage hooks (Combat.ModifyIncomingDamage / AttackResolved): the attacker as a character, the
# weapon and the ammunition. A hostile gunner shoots the player (who takes no damage) for a turn; then damage without
# an attacker (Combat.Damage) has none of them.
# Usage: tools/smoketest/attacks.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/attacks}"; need_save
export TEST_GAME="$WORK/game" RUN=attacks
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 6
run 'wt.gunner'; sleep 4
run 'wt.endturn'; sleep 8
run 'wt.hurt Ironhead 3'; sleep 3
run 'wt.blessed'; sleep 2
run 'wt.longer'; sleep 2
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $2)"; fi; }
check "a shot names its attacker, weapon and ammo"     "incoming to asd from Ironhead Gunner: .*; attacker Ironhead Gunner, weapon [^-].* Weapon, ammo [A-Za-z]"
check "... after it, too (AttackResolved)"             "resolved: asd lost .*; attacker Ironhead Gunner, weapon [^-].* Weapon, ammo [A-Za-z]"
check "damage without an attacker has none"            "incoming to Ironhead Gunner from : .*; attacker -, weapon -, ammo -"
check "a marked worn item's bonus follows the gear (Stats.Modify)" "blessed: stealth ([0-9]+), marked and worn ([0-9]+), taken off \\1, worn again \\(True\\) \\2"
check "StatusApplying changes the duration (crippled: 3 turns asked, 6 given)" "longer: Applied, now .*crippled (5\\.[5-9]|6\\.0)"
echo "attacks test: $pass passed, $fail failed (log: $LOG)"
[ $fail = 0 ]
