#!/usr/bin/env bash
# Node-level patches of a stock dialog and a recipe whose result the mod's code makes (Nov 30 2026; WorksTest's
# DialogCraftTest.cs, group C):
# - DialogPatch.StockLines on interfacing\sgs_medicalcomputer (Waylon talks to it): a line's text changed, an option
#   hidden (HideWhen), one removed, one moved (Index), one inserted (InsertOption, to a patch line that leads back
#   "@"), one greyed (GreyWhen), and AddOption by the line's text; the conversation shows them (Dialogs.LineShown;
#   screenshot dialog.png), choosing the inserted one (key 2) shows the patch line, and its Back (key 1) the patched
#   line again;
# - Crafting.AddRecipe with a make function: "C1 Tonic" (a health hypo made unique and edited) crafted from 2
#   bandages; its name, value and values in the bag, after a save and a load too; the stock game's loader reads the save;
#   the path overload (WorksTest's Field Kit) still crafts.
# Usage: tools/smoketest/dialogcraft.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Underrail}"
WORK="${WORK:-$HOME/.cache/underrail-test/dialogcraft}"; SAVE="${SAVE:-dgg}"
export TEST_GAME="$WORK/game" RUN=dialogcraft
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
SAVES="$RUN_DIR/prefix/$GAME_DOCS/Saves"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 6

run 'works.dialog interfacing\sgs_medicalcomputer'; sleep 1
cp "$TEST_GAME"/UnderRailWorks-dialog-interfacing_sgs_medicalcomputer.txt "$WORK/" 2>/dev/null
run 'wt.c1patch' 'wt.talk Waylon interfacing\sgs_medicalcomputer'; sleep 3
"$SKILL/shot.sh" "$WORK/dialog.png" 100 >/dev/null 2>&1
"$SKILL/inp.sh" key 0x32 >/dev/null 2>&1; sleep 2
"$SKILL/shot.sh" "$WORK/dialog-patchline.png" 100 >/dev/null 2>&1
"$SKILL/inp.sh" key 0x31 >/dev/null 2>&1; sleep 2
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
run 'wt.c1craft'; sleep 1
run 'wt.giveto asd consumables\\medicine\\bandage 2' 'wt.giveto asd devices\\flare 1' 'wt.craftas asd works_WorksTest_fieldkit Bandages=med.bandage Flare=flare'; sleep 1
run 'wt.save c1save'; sleep 5
rm -rf "$WORK/c1save"; cp -r "$SAVES/c1save" "$WORK/" 2>/dev/null
run 'wt.load c1save'; waitfor "$LOG" "console: wt.load c1save" 30; sleep 2; waitfor "$LOG" "zone loaded" 120; sleep 8
run 'wt.c1bag'; sleep 1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "the patch saw the line"                     "c1: line .* options before: 0:.* \\| 1:.* \\| 2:"
check "removed once, inserted at 1"                "c1: removed True, again False, removed index -1, inserted at 1, greyed at [0-9]+, OptionLines 1; after: \"\\[C1\\] "
# The patched line is the empty one after "Welcome... Main" (the game shows both texts with its options).
check "the line shown with its new text; hidden and removed ones gone, the moved one first, the inserted second, the greyed one greyed, AddOption's last" \
      "c1: shown \"::Welcome[^\"]*Main::\\[C1\\] \" answers: 0:\\[moved\\] ::Exit:: \\| 1:\\[C1\\] Inserted \\| 2:\\[C1\\] Greyed \\(greyed\\) \\| 3:\\[C1\\] Added by text \\| 4:\\[C1\\] Added on the line before"
check "the line before has no options, OptionLines the patched line" "c1: welcome has 0 options, OptionLines the patched line"
check "choosing the inserted one: the patch line"  "c1: shown \"\\[C1\\] A patch line.\" answers: 0:\\[C1\\] Back"
[ "$(grep -cE 'c1: shown "[^"]*\[C1\] " answers: 0:\[moved\]' "$LOG")" -ge 2 ] && ok || bad "the patch line's Back (\"@\") leads back to the patched line"
check "crafted, make ran once, bandages used up"   "c1: craft done, make calls 1, bandages left 0"
check "... the crafter and the components"         "c1: make #[0-9]+ WorksTest.c1tonic by asd from Bandages=med.bandagex2, Result null"
check "the path overload (built on the make one) still crafts" "console: wt.craftas asd works_WorksTest_fieldkit .*-> craftas asd works_WorksTest_fieldkit: crafted"
check "the result in the bag"                      "console: wt.c1craft -> c1craft: C1 Tonic works.c1tonic x2, value 777, by asd, parts Bandages=med.bandagex2, kind Consumable"
check "... after the load too, not merged with the Field Kit's stock hypo" "console: wt.c1bag -> c1bag: C1 Tonic works.c1tonic x2, value 777, by asd, parts Bandages=med.bandagex2"
never "nothing failed"                             "c1: .*Exception|dialogs: .*(failed|left out|found no line)|recipes: |PatchGuard"
echo "the stock game's loader on the save:"
bash "$REPO/tools/savecheck/check-saves.sh" --only "$WORK/c1save" 2>&1 | tail -3
echo "dialog/craft test: $pass passed, $fail failed (log: $LOG; shots: $WORK/dialog.png, $WORK/dialog-patchline.png)"
[ $fail = 0 ]
