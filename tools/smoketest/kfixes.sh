#!/usr/bin/env bash
# The reviewer's fixes (branch k-fixes; WorksTest's KFixTest.cs, lines "kf: "):
# - On the main menu: ModLoader.SwitchOn of a mod whose requirement starts only with the game (WtLater: a "patcher",
#   off at the start): both switched on for the next start, the dependent not loaded now; a requirement still running
#   but switched off for the next start (EntryTest) switched on again by its dependent (WtNeedsEntry); Mods.Match's
#   backup profile not made the current one; WorksLog.Write with an empty / null source: LogLine.Source empty.
# - In a game: Dialogs.StockLines with a patch reading the same dialog (no endless recursion); statuses removing
#   themselves from their ModStatus.Ticked handlers (the next effect still ticks that round, one removal each); null
#   item paths in Stores.Loading / Loot.Rolling (null / false, no exception); a recipe whose make function throws
#   (reported as WorksTest's error); SoundHandle.Stop() once a sound finished.
# - The comment review's bugs: ModStatus.Apply refused by StatusEffects.Applying over one already on
#   (that one stays; Applying runs once per Apply); Zones.Add of an id again (the world index follows at once);
#   CharacterCreation.LowerAbility on the level-up screen (wt.kfxp, then S): refused at an ability's starting value,
#   as the row's minus (CharacterCreation.LevelUpScreen, RaiseAbility, AbilityPoints, Character.CanLevelUp).
# Usage: tools/smoketest/kfixes.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/kfixes}"; need_save
export TEST_GAME="$WORK/game" RUN=kfixes EXTRA_MODS="EntryTest"
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; WT="$TEST_GAME/Mods/WorksTest"; AUTO="$WT/autorun.txt"; M="$TEST_GAME/Mods"
mkdir -p "$M/WtLater" "$M/WtNeedsLater" "$M/WtNeedsEntry"
# WtLater: a mod with a patcher (none in its folder: it's never started here), off at the start.
printf '{ "id": "WtLater", "name": "Wt later (test)", "version": "1.0.0", "works": "0.0.1-dev", "patcher": "WtLater.Patcher" }\n' > "$M/WtLater/mod.json"
printf '{ "id": "WtNeedsLater", "name": "Wt needs later (test)", "version": "1.0.0", "works": "0.0.1-dev", "requires": ["WtLater"] }\n' > "$M/WtNeedsLater/mod.json"
printf '{ "id": "WtNeedsEntry", "name": "Wt needs entry (test)", "version": "1.0.0", "works": "0.0.1-dev", "requires": ["EntryTest"] }\n' > "$M/WtNeedsEntry/mod.json"
printf 'WtLater=0\nWtNeedsLater=0\nWtNeedsEntry=0\n' >> "$M/mods.ini"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
printf 'wait 8\nwt.kfmenu\nwait 2\nwt.kfseen\nwt.load %s\n' "$SAVE" > "$WT/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 6

run 'wt.kfdialog'; sleep 1
run 'wt.kfticks'; waitfor "$LOG" "kf: A removes itself" 30; sleep 12
run 'wt.kfticksdone'; sleep 1
run 'wt.kfnulls' 'wt.merchant' 'wt.b1spawn'; sleep 2
run 'wt.kfcraft'; sleep 1
run 'wt.kfsound'; waitfor "$LOG" "kf: sound finished" 20
run 'wt.kfrefuse' 'wt.kfzone'; sleep 1
# The level-up screen: the XP, then S (the character sheet opens in level-up mode); left open (the run ends here).
run 'wt.kfxp'; sleep 2
"$SKILL/inp.sh" focus move 640 300 key 0x53 >/dev/null 2>&1; sleep 4
run 'wt.kflower'; sleep 1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "a requirement that starts with the game: both on for the next start" "kf: on WtNeedsLater: ok, with WtLater; WtNeedsLater loaded False enabled True; WtLater loaded False enabled True"
check "... logged as waiting for it"                     "mods: switched on WtNeedsLater for the next start \\(it needs WtLater"
check "an entry mod switched off for the next start"     "kf: off EntryTest: ok; EntryTest loaded True enabled False"
check "... switched on again by its dependent"           "kf: on WtNeedsEntry: ok, with EntryTest; EntryTest loaded True enabled True; WtNeedsEntry loaded True enabled True"
check "ApplyProfile switches on a mod off for the next start but still running" "kf: profile while off for the next start: EntryTest loaded True enabled False, WtNeedsEntry loaded False enabled False; applied ok; EntryTest loaded True enabled True; WtNeedsEntry loaded True enabled True"
check "Mods.Match's backup isn't the current profile"    "kf: match backup saved True, current wt-kf, failed 0"
check "WorksLog.Write without a source: Source empty"    "kf: log sources \\[\\] \\[\\]"
check "Dialogs.StockLines from a patch of the same dialog" "kf: StockLines from a patch: inner [1-9][0-9]*, outer [1-9][0-9]*"
check "a status removing itself in Ticked: on until the round ends" "kf: A removes itself at frame [0-9]+, still on during the round True"
check "... the next one still ticks that round, one removal each" "kf: ticks: A removed 1 \\(on False\\), B ticks [1-9][0-9]*, B in A's round True, C removed 1 \\(on False\\)"
check "null item path in a store read"                   "kf: null paths: store add null, item (False|no shipment)"
check "null item path in a loot roll"                    "kf: null paths: loot add False"
check "a recipe's make that throws: the mod's error"     "mods: WorksTest: recipe workstest\\.kfboom's result failed: InvalidOperationException: kf boom"
check "SoundHandle.Stop once the sound finished: false"  "kf: sound finished: state (null|Stopped), stop False"
check "ModStatus.Apply refused over one on: that one stays" "kf: refuse: first Applied \\(10 turns left\\); refused Refused \\(10 turns left, removed 0\\); again Applied \\(20 turns left, removed 1\\); applying ran 3"
check "Zones.Add of an id again: the index updated at once" "zones: WorksTest updates zone workstest\\.wt_testzone \\(KF Zone Again\\)"
check "... and back"                                     "zones: WorksTest updates zone workstest\\.wt_testzone \\(Works Test Zone\\)"
check "the level-up screen opened"                       "kf: xp: level [0-9]+, can level up True"
check "LowerAbility on a level-up: refused at the start, back after a raise, then refused" "kf: lower: [A-Za-z]+ ([0-9]+): lowered at the start False \\(\\1\\); raised [A-Za-z]+ to [0-9]+, lowered True \\([0-9]+\\), again False"
never "nothing failed"                                   "its Stores.Loading handler failed|its Loot.Rolling handler failed|its ModStatus.Ticked .* handler failed|its StatusEffects.Ticked handler failed|StackOverflow"
echo "kfixes test: $pass passed, $fail failed (log: $LOG)"
[ $fail = 0 ]
