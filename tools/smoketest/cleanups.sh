#!/usr/bin/env bash
# Cleanups (group E; WorksTest's CleanupTest.cs and content/dialogchange.json):
# - Notify.Log built on Notify.AddFeedLine: the line in the Chat feed (screenshot feed.png, the feed opened), not
#   reported through Notify.FeedLineAdded;
# - Sound.Remap: seen through Sound.Start (a remap to an unknown id gives no handle), and dropped when WorksTest is
#   reloaded (its ownership kept with the remap);
# - content packs' "change" in dialogPatches: an option removed, one greyed, one moved first (blaineshopintercom), one
#   hidden (cc_advertisementconsole), one naming nothing logged; seen in works.dialog's outlines.
# Usage: tools/smoketest/cleanups.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/cleanups}"; need_save
export TEST_GAME="$WORK/game" RUN=cleanups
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
waitfor "$LOG" "zone loaded" 150; sleep 10

run 'wt.say A line from wt.say' 'wt.logline E-line in light blue'; sleep 2
"$SKILL/inp.sh" click 12 440 sleep 1500 move 640 300 sleep 500 >/dev/null 2>&1     # the feed's Chat tab (bottom left)
"$SKILL/shot.sh" "$WORK/feed.png" 100 >/dev/null 2>&1
run 'wt.remap' 'wt.remap leave'; sleep 1
printf 'works.reload WorksTest\n' > "$AUTO"; waitfor "$LOG" "console: works.reload WorksTest ->" 40; sleep 3
run 'wt.remap check'; sleep 1
rm -f "$TEST_GAME"/UnderRailWorks/UnderRailWorks-dialog-*.txt
run 'works.dialog interfacing\blaineshopintercom' 'works.dialog interfacing\cc_advertisementconsole'; sleep 1
# Content packs pick by the game's ids: characters' recorded blueprints (Character.Blueprint), the outline's
# node names, works.content's [characters] and [dialog lines].
run 'wt.who' 'works.content'; sleep 1
CONTENT="$TEST_GAME/UnderRailWorks/UnderRailWorks-content.txt"
INTERCOM="$TEST_GAME/UnderRailWorks/UnderRailWorks-dialog-interfacing_blaineshopintercom.txt"; ADS="$TEST_GAME/UnderRailWorks/UnderRailWorks-dialog-interfacing_cc_advertisementconsole.txt"
cp "$INTERCOM" "$ADS" "$WORK/" 2>/dev/null
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "Notify.Log ran"                             "e: logged E-line in light blue"
never "... not reported as one of the game's lines" "e: FeedLineAdded saw"
check "a remap to an unknown id: no handle, back again: plays" "e: remap: before True, remapped False, back True"
check "a remap left in place"                      "e: remap leave: plays False"
check "... dropped when WorksTest is reloaded"     "e: remap check: plays True"
# The intercom's line: "Leave." moved first, "Ring it." greyed (shown), "Ring twice..." removed.
OPTS="$(grep -A12 'intercom seems fully functional' "$INTERCOM" 2>/dev/null | grep -E '^    #[0-9]+ PLAYER' | sed -E 's/.*::(.*)::.*/\1/' | tr '\n' '|')"
[ "$OPTS" = "Leave.|Ring it.|" ] && ok || bad "intercom options moved / removed (got: $OPTS)"
grep -A12 'intercom seems fully functional' "$INTERCOM" | grep -qE 'PLAYER \[greyed if WorksCondition[^]]*\]: ::Ring it\.::' && ok || bad "the greyed option there, greyed by Works' condition"
grep -qE 'Ring twice' "$INTERCOM" && bad "the removed option is gone" || ok
grep -E 'PLAYER.*::Add advertisement to rotation::' "$ADS" | grep -qE '\[if [^]]*Works' && ok || bad "the hidden option has Works' condition ($(grep -m1 'Add advertisement' "$ADS" | cut -c1-120))"
check "a change naming no option is logged"        "dialogs: WorksTest's patch of interfacing.cc_advertisementconsole found no option \"No such option\""
check "characters carry the blueprint they were made from" "e: who: [0-9]+ characters, [1-9][0-9]* with a blueprint"
grep -qE '  #[0-9]+ NPC: ::This intercom seems fully functional\.::  \(node [^)]+\)' "$INTERCOM" && ok || bad "the outline names the line's node ($(grep -m1 'intercom seems' "$INTERCOM"))"
grep -q '^\[dialog lines\]' "$CONTENT" 2>/dev/null && grep -q '^\[characters\]' "$CONTENT" && grep -qx 'interfacing\\blaineshopintercom' "$CONTENT" && ok || bad "works.content lists characters and dialogs' node names ($CONTENT)"
never "node ids pick without the text fallback"      'picked "(9ff6c283|::Leave)'
check "picking by text is logged with the node name" 'picked "Ring it" by its text, not a node name .*node name: ::Ring it\.:: \(22389fdf'
check "the pack file loaded whole"                 "content: WorksTest/content/dialogchange.json: 2 entries"
never "nothing failed"                             "(^|[^m])e: .*Exception|content: WorksTest/content/dialogchange.json: [^0-9]|PatchGuard"
echo "cleanups test: $pass passed, $fail failed (log: $LOG; shot: $WORK/feed.png; outlines in $WORK)"
[ $fail = 0 ]
