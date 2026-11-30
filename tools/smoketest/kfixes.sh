#!/usr/bin/env bash
# The reviewer's fixes of Nov 30 2026 (branch k-fixes; WorksTest's KFixTest.cs, lines "kf: "):
# - On the main menu: ModLoader.SwitchOn of a mod whose requirement starts only with the game (WtLater: a "patcher",
#   off at the start): both switched on for the next start, the dependent not loaded now; a requirement still running
#   but switched off for the next start (EntryTest) switched on again by its dependent (WtNeedsEntry); Mods.Match's
#   backup profile not made the current one; WorksLog.Write with an empty / null source: LogLine.Source empty.
# - In a game: Dialogs.StockLines with a patch reading the same dialog (no endless recursion); statuses removing
#   themselves from their ModStatus.Ticked handlers (the next effect still ticks that round, one removal each, the
#   obsolete OnTick still raised); null item paths in Stores.Restocking / Loot.Rolling (null / false, no exception);
#   a recipe whose make function throws (reported as WorksTest's error); SoundHandle.Stop() once a sound finished.
# Usage: tools/smoketest/kfixes.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Underrail}"
WORK="${WORK:-$HOME/.cache/underrail-test/kfixes}"; SAVE="${SAVE:-dgg}"
export TEST_GAME="$WORK/game" RUN=kfixes EXTRA_MODS="EntryTest"
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks.log"; WT="$TEST_GAME/Mods/WorksTest"; AUTO="$WT/autorun.txt"; M="$TEST_GAME/Mods"
mkdir -p "$M/WtLater" "$M/WtNeedsLater" "$M/WtNeedsEntry"
# WtLater: a mod with a patcher (none in its folder: it's never started here), off at the start.
printf '{ "id": "WtLater", "name": "Wt later (test)", "version": "1.0.0", "works": "0.9", "patcher": "WtLater.Patcher" }\n' > "$M/WtLater/mod.json"
printf '{ "id": "WtNeedsLater", "name": "Wt needs later (test)", "version": "1.0.0", "works": "0.9", "requires": ["WtLater"] }\n' > "$M/WtNeedsLater/mod.json"
printf '{ "id": "WtNeedsEntry", "name": "Wt needs entry (test)", "version": "1.0.0", "works": "0.9", "requires": ["EntryTest"] }\n' > "$M/WtNeedsEntry/mod.json"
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
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "a requirement that starts with the game: both on for the next start" "kf: on WtNeedsLater: ok, with WtLater; WtNeedsLater loaded False enabled True; WtLater loaded False enabled True"
check "... logged as waiting for it"                     "mods: switched on WtNeedsLater for the next start \\(it needs WtLater"
check "an entry mod switched off for the next start"     "kf: off EntryTest: ok; EntryTest loaded True enabled False"
check "... switched on again by its dependent"           "kf: on WtNeedsEntry: ok, with EntryTest; EntryTest loaded True enabled True; WtNeedsEntry loaded True enabled True"
check "Mods.Match's backup isn't the current profile"    "kf: match backup saved True, current wt-kf, failed 0"
check "WorksLog.Write without a source: Source empty"    "kf: log sources \\[\\] \\[\\]"
check "Dialogs.StockLines from a patch of the same dialog" "kf: StockLines from a patch: inner [1-9][0-9]*, outer [1-9][0-9]*"
check "a status removing itself in Ticked: on until the round ends" "kf: A removes itself at frame [0-9]+, still on during the round True"
check "... the next one still ticks that round, one removal each, OnTick forwarded" "kf: ticks: A removed 1 \\(on False\\), B ticks [1-9][0-9]* \\(old event [1-9][0-9]*\\), B in A's round True, C removed 1 \\(on False\\)"
check "null item path in a store read"                   "kf: null paths: store add null, item (False|no shipment)"
check "null item path in a loot roll"                    "kf: null paths: loot add False"
check "a recipe's make that throws: the mod's error"     "mods: WorksTest: recipe WorksTest.kfboom's result failed: InvalidOperationException: kf boom"
check "SoundHandle.Stop once the sound finished: false"  "kf: sound finished: state (null|Stopped), stop False"
never "nothing failed"                                   "its Stores.Restocking handler failed|its Loot.Rolling handler failed|its ModStatus.Ticked .* handler failed|its StatusEffects.Ticked handler failed|StackOverflow"
echo "kfixes test: $pass passed, $fail failed (log: $LOG)"
[ $fail = 0 ]
