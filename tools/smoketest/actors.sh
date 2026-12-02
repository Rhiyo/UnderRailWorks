#!/usr/bin/env bash
# Feats, shots, notice, mod abilities, spawning, traps and mod skills for any character (WorksTest's
# ActorsTest.cs, group B2):
# - Feats.Give / Remove (ModFeat.Lost, Strength back), Character.TakeFeat with a point, Feats.CanTake with its reason,
#   Feats.SetIcon on a stock feat;
# - World.Spawn with an area and facing, Side.PlayerOnly, Character.SetSide through every side; a spawn into
#   another area of lu-b22u (its other levels);
# - Combat.ShotBreakdown NPC -> player; Stealth.Notice / NoticesAt NPC -> NPC;
# - ModAbility.CanUse / UseAs as an NPC, CooldownLeft set, OnBar off with Ui.AbilityIcon (screenshot: actors-hud.png);
# - ModSkill.ValueFor an NPC; Trap.Reveal for the player (discovered) and an NPC.
# Usage: tools/smoketest/actors.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/actors}"; need_save
export TEST_GAME="$WORK/game" RUN=actors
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

run 'wt.b2feat'; sleep 1
run 'wt.b2spawn'; sleep 2
run 'wt.b2side' 'wt.b2look' 'wt.b2skill'; sleep 1
run 'wt.b22'; waitfor "$LOG" "zone loaded: lu-b22u" 90; sleep 8
run 'wt.b2spawn'; sleep 2
run 'wt.b2trap'; sleep 1
run 'wt.b2ability'; sleep 2
"$SKILL/shot.sh" "$WORK/actors-hud.png" 50 >/dev/null 2>&1
run 'wt.b2bar'; sleep 1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "a feat given and removed: Strength back"   "b2: grit give True Strength ([0-9]+) -> [0-9]+; remove True -> \\1, has False; remove again False"
check "... Lost ran"                               "b2: grit lost by "
check "TakeFeat with a point (CanTake first)"     "b2: grit can take True \\(-\\); took with a point True, points left 0, has True; can take now False \\(has it already\\)"
check "CanTake refuses with the reason"           "b2: nimble can take False \\(needs [A-Za-z]+ [0-9]+\\); no such feat False \\(no feat noSuchFeat\\)"
check "SetIcon on a stock feat"                   "b2: nimble icon set True, no such feat False"
never "... its file found"                        "feat icon nimble: no file"
check "spawned with facing, neutral"              "b2: spawned B2Gun in .* facing 2, faction .*, passive True, attitude Neutral"
check "spawned PlayerOnly, facing"                "b2: spawned B2Pal in .* facing 4, faction works_spawn, passive False, attitude Hostile"
check "SetSide Neutral"                           "b2: side Neutral: faction works_spawn, passive True, attitude Neutral"
check "SetSide Hostile"                           "b2: side Hostile: faction works_spawn, passive False, attitude Hostile"
check "SetSide Ally (no row in the faction table)" "b2: side Ally: faction playerNativeAlly, passive False, attitude Neutral"
check "a spawn into another area of the zone"     "b2: far spawn into ([^:]+): B2Far in \\1 at .* facing 6, in characters True"
check "shot breakdown NPC -> player"              "b2: shot B2Gun -> player: ranged [0-9.]+, distance [0-9.]+, close [0-9.]+, lit [0-9.]+; player -> B2Gun: .*; same null"
check "notice NPC -> NPC"                         "b2: notice B2Gun -> B2Pal: distance [0-9.]+, sight [0-9.]+, .*at 0,0 False"
check "notice NPC -> player still works"          "b2: notice B2Gun -> player: distance [0-9.]+.*; same null"
check "skill value: player, NPC 0, the formula"   "b2: survival player ([0-9]+) \\(Value \\1\\); B2Gun 0, with 10 points 1[0-9]+ .*; no one 10"
check "trap revealed for the player"              "b2: trap at .*: known False, discovered False; reveal True -> known True, discovered True; again False"
check "... and for an NPC"                        "b2: trap B2Gun known False; reveal True -> True"
check "ability CanUse as an NPC"                  "b2: zap can use as B2Gun True; without a target False \\(Zap: point at a target\\)"
check "UseAs: Used ran, cooldown started"         "b2: zap used as B2Gun: done, .* cooldown 2; again: Zap: ready in 2 turns; CanUse False"
check "... Zap's handler"                         "ability: zap .* for "
check "cooldown set"                              "b2: zap cooldown set 0 -> 0, set 1 -> 1, set 9 \\(max 2\\) -> 2; player Use: Zap: ready in 2 turns"
check "off the bar, icon on the HUD"              "b2: wind off the bar True"
never "nothing failed"                            "b2: .*Exception|abilities: |PatchGuard"
echo "actors test: $pass passed, $fail failed (log: $LOG; HUD shot: $WORK/actors-hud.png)"
[ $fail = 0 ]
