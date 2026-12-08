#!/usr/bin/env bash
# Node-level patches of a stock dialog and a recipe whose result the mod's code makes (WorksTest's
# DialogCraftTest.cs, group C):
# - DialogPatch.StockLines on interfacing\sgs_medicalcomputer (Waylon talks to it): a line's text changed, an option
#   hidden (HideWhen), one removed, one moved (Index), one inserted (InsertOption, to a patch line that leads back
#   "@"), one greyed (GrayWhen), and AddOption by the line's text; the conversation shows them (Dialogs.LineShown;
#   screenshot dialog.png), choosing the inserted one (key 2) shows the patch line, and its Back (key 1) the patched
#   line again;
# - Crafting.AddRecipe with a make function: "C1 Tonic" (a health hypo made unique and edited) crafted from 2
#   bandages; its name, value and values in the bag, after a save and a load too; the stock game's loader reads the save;
#   the path overload (WorksTest's Field Kit) still crafts; a category that isn't one of the game's eight (All, the
#   crafting window's filter; numbers) refused.
# - Quest ids with a dot (a content pack's: workstest.dotq...) through the game's own quest data objects
#   (QuestDotTest.cs, Quests.State, Quests.JournalText): in a conversation (WorksTest's dotquest, opened by its plain name) the game's
#   StartQuestAction starts it, a branch's Condition.Quest sees it active, the game's complete action completes it (its
#   XP given); the game's quest jobs start / fail / complete others and its fail action fails one (wt.dqjobs); data
#   naming a quest with the mod id's own case (WorksTest.dotq5) starts it but completes it only by its exact name; the
#   states and journal texts, after the save and load too (wt.dqstate).
# - Plain quest names (no mod id) in the game's data (wt.dqshort; EXTRA_MODS QuestShort): Works resolves a mod quest's
#   short id to its full name (any case: "DotQ6" completes workstest.dotq6); a short id two mods share (dotclash,
#   WorksTest's and QuestShort's) is logged as a clash and the later mod's is used; a pack quest named like a game quest
#   (TargetPracticeC) leaves game data naming it on the game's quest, with a warning in the log and on the mod's card.
# - Mods' dialogs, songs and sounds named "<mod id>/<name>" (wt.names): Dialogs.Add / Music.Add / Sound.Add return the
#   full name; a plain name (as a campaign's data writes it) resolves to the mod's, the later in the load order when
#   two mods have it (QuestShort's pack has a "dotquest" too: the clash logged); a game dialog's path stays as it is.
# Usage: tools/smoketest/dialogcraft.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/dialogcraft}"; need_save
export TEST_GAME="$WORK/game" RUN=dialogcraft
EXTRA_MODS="QuestShort"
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

run 'works.dialog interfacing\sgs_medicalcomputer'; sleep 1
cp "$TEST_GAME"/UnderRailWorks/UnderRailWorks-dialog-interfacing_sgs_medicalcomputer.txt "$WORK/" 2>/dev/null
run 'wt.c1patch' 'wt.talk Waylon interfacing\sgs_medicalcomputer'; sleep 3
"$SKILL/shot.sh" "$WORK/dialog.png" 100 >/dev/null 2>&1
"$SKILL/inp.sh" key 0x32 >/dev/null 2>&1; sleep 2
"$SKILL/shot.sh" "$WORK/dialog-patchline.png" 100 >/dev/null 2>&1
"$SKILL/inp.sh" key 0x31 >/dev/null 2>&1; sleep 2
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
# Dotted quest ids through the game's own quest actions and jobs (QuestDotTest.cs): Start, Complete, Bye.
run 'wt.talk Waylon dotquest'; sleep 3
"$SKILL/inp.sh" key 0x31 >/dev/null 2>&1; sleep 2
"$SKILL/inp.sh" key 0x31 >/dev/null 2>&1; sleep 2
"$SKILL/shot.sh" "$WORK/dotquest.png" 100 >/dev/null 2>&1
"$SKILL/inp.sh" key 0x31 >/dev/null 2>&1; sleep 2
run 'wt.dqjobs' 'wt.dqstate' 'wt.dqshort' 'wt.names'; sleep 1
run 'wt.c1craft'; sleep 1
run 'wt.giveto asd consumables\\medicine\\bandage 2' 'wt.giveto asd devices\\flare 1' 'wt.craftas asd works_workstest_fieldkit Bandages=med.bandage Flare=flare'; sleep 1
run 'wt.save c1save'; sleep 5
rm -rf "$WORK/c1save"; cp -r "$SAVES/c1save" "$WORK/" 2>/dev/null
run 'wt.load c1save'; waitfor "$LOG" "console: wt.load c1save" 30; sleep 2; waitfor "$LOG" "zone loaded" 120; sleep 8
run 'wt.c1bag' 'wt.dqstate'; sleep 1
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
for c in All 3 99; do check "AddRecipe refuses category $c" "c1: category $c refused: unknown recipe category \"$c\""; done
never "AddRecipe takes no other category" "c1: category .* accepted"
check "crafted, make ran once, bandages used up"   "c1: craft done, make calls 1, bandages left 0"
check "... the crafter and the components"         "c1: make #[0-9]+ workstest\\.c1tonic by asd from Bandages=med.bandagex2, Result null"
check "the path overload (built on the make one) still crafts" "console: wt.craftas asd works_workstest_fieldkit .*-> craftas asd works_workstest_fieldkit: crafted"
check "the result in the bag"                      "console: wt.c1craft -> c1craft: C1 Tonic works.c1tonic x2, value 777, by asd, parts Bandages=med.bandagex2, kind Consumable"
check "... after the load too, not merged with the Field Kit's stock hypo" "console: wt.c1bag -> c1bag: C1 Tonic works.c1tonic x2, value 777, by asd, parts Bandages=med.bandagex2"
check "dotted quest: the conversation offers it"  "dq: shown \"\\[DQ\\] Offer\" answers: 0:\\[DQ\\] Start"
check "... the game's StartQuestAction starts workstest.dotq" "dq: StartQuestAction on workstest\\.dotq: state Active, xp \\+0"
check "... the dialog's quest check sees it active" "dq: shown \"\\[DQ\\] Active\" answers: 0:\\[DQ\\] Complete"
# Its XP: 40 with the classic system, its oddityXp 1 with oddity (the save's system decides).
check "... the game's complete action completes it, with its XP" "dq: T00392 on workstest\\.dotq: state Completed, xp \\+(40|1)[[:space:]]*$"
check "... and the check sees it completed"      "dq: shown \"\\[DQ\\] Done\""
check "dotted quest: the game's quest jobs (start, fail, complete) and fail action" \
      "console: wt.dqjobs -> T01720 on workstest\\.dotq2: state Active, xp \\+0; T02064 on workstest\\.dotq2: state Failed, xp \\+0; T01720 on workstest\\.dotq3: state Active, xp \\+0; T00015 on workstest\\.dotq3: state Completed, xp \\+0; StartQuestAction on workstest\\.dotq4: state Active, xp \\+0; T04244 on workstest\\.dotq4: state Failed, xp \\+0; "
check "dotted quest named with the mod id's case: started, but completed only by the exact (lower-cased) name" \
      "; StartQuestAction on WorksTest\\.dotq5: state Active, xp \\+0; T00392 on WorksTest\\.dotq5: state Active, xp \\+0; T00392 on workstest\\.dotq5: state Completed, xp \\+0"
[ "$(grep -cE 'dq: state workstest\.dotq Completed "\[DQ\] A quest whose id has a dot[^"]*"; workstest\.dotq2 Failed "\[DQ\][^"]*"; workstest\.dotq3 Completed "\[DQ\][^"]*"; workstest\.dotq4 Failed "\[DQ\]' "$LOG")" -ge 2 ] && ok || bad "dotted quests' states and journal texts, before the save and after the load"
check "plain quest names in game data: resolved to the mod's quest, any case (SQA dotq6, CQJ0 DotQ6)" \
      "console: wt.dqshort -> StartQuestAction on dotq6: workstest\\.dotq6 state Active, xp \\+0; T00015 on DotQ6: workstest\\.dotq6 state Completed, xp \\+0; "
check "... the resolution logged"                  "quests: game data's \"dotq6\" is workstest\\.dotq6 \\(WorksTest's\\)"
check "a short id two mods define: the clash logged, the later mod's used" \
      "clash: quest short id dotclash is set by (QuestShort and WorksTest|WorksTest and QuestShort): WorksTest's is used"
check "... game data naming it acts on WorksTest's" "; StartQuestAction on dotclash: workstest\\.dotclash state Active, xp \\+0; questshort\\.dotclash state NotStarted; "
check "a pack quest named like a game quest: a warning" \
      "\\[Warn ?\\] mods: WorksTest: quest TargetPracticeC has the same name as a game quest: game data naming TargetPracticeC acts on the game's quest; write workstest\\.TargetPracticeC in your data"
check "... game data naming it acts on the game's quest, and the card says so" \
      "; StartQuestAction on TargetPracticeC: workstest\\.TargetPracticeC state NotStarted, xp \\+0; card: quest TargetPracticeC has the same name as a game quest"
check "mods' names are \"<mod id>/<name>\"; plain names resolve to the later mod's, game paths stay" \
      "console: wt.names -> dialog workstest/dotquest exists True, plain exists False, resolve dotquest workstest/dotquest, DOTQUEST workstest/dotquest, game characters\\\\bigbret1, unknown nosuchdialog; song workstest/workstest; sound workstest/blip played, plain played"
check "... the plain dialog name's resolution logged" "dialogs: \"dotquest\" is workstest/dotquest \(WorksTest's\)"
check "... two mods' dialogs of one plain name: the clash logged" \
      "clash: dialog short name dotquest is set by (QuestShort and WorksTest|WorksTest and QuestShort): WorksTest's is used"
never "nothing failed"                             "(c1|dq): .*Exception|dialogs: .*(failed|left out|found no line)|recipes: |PatchGuard"
echo "the stock game's loader on the save:"
bash "$REPO/tools/savecheck/check-saves.sh" --only "$WORK/c1save" 2>&1 | tail -3
echo "dialog/craft test: $pass passed, $fail failed (log: $LOG; shots: $WORK/dialog.png, $WORK/dialog-patchline.png)"
[ $fail = 0 ]
