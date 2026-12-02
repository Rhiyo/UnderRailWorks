#!/usr/bin/env bash
# Mods' load contexts (REPORT.md 3.8: one AssemblyLoadContext per mod), with the test mods in tools/testmods:
#   LibUserA, LibUserB   each ship their own build of SameLib.dll (1.0.0.0 "one", 2.0.0.0 "two"): both load, each runs
#                        its own copy (versions, answers and call counts apart).
#   AlcBase, AlcUser     AlcUser references AlcBase.dll directly (requires AlcBase): after works.reload AlcBase, and after
#                        AlcBase is switched off and on again, AlcUser runs against AlcBase's current code (it is loaded
#                        again with it), never the old copy. AlcBase is built with its .pdb: reloaded (from memory), a
#                        stack trace from its code still has line numbers. Then a reload whose PostLoad fails
#                        (alcbase.failnext): AlcUser, which requires it, stops too ("needs ... (it failed to load)").
#   PatchClash           a raw Harmony postfix on the game's Update, which Works patches too (REPORT.md 4): the main
#                        menu's log lists the method with both owners, and the mod's card on the Mods screen says so.
#   ClashA, ClashB       the same game text, quest id and pack variable from two mods, and two feats whose keys met before
#                        ModIds.FeatKey (REPORT.md 4): the text
#                        of the one later in the load order is used and the other's comes back when it's switched off;
#                        the second quest isn't added (an error on its card) while the mod still loads; both feats
#                        are; the shared variable is logged. Both add the named script clash.script (Scripts.Add): the
#                        later one runs, the other's is back when it's switched off; ClashB's script with a game
#                        script's name runs instead of the game's until then, and the game's is back.
#   BadPack              a content pack with mistakes, each reported at load at Warn with its file (and on its card):
#                        a dialog link to no node (that dialog left out), an unknown option key, a give of an item that
#                        doesn't exist (inside a dialog: parsed at load now), an unknown trigger filter, an unknown
#                        damage type (an error, not Mechanical), an unknown quest key.
#   (all)                no mod has a data folder: the data overlay's rewrite of the game's file-reading methods isn't
#                        made (it costs a read of the whole exe and ~90 patches).
# Main menu only (no game loaded), one start.
# Usage: tools/smoketest/contexts.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/contexts}"
export TEST_GAME="$WORK/game" RUN=contexts
[ -d "$DIST" ] && [ -d "$MODS/AlcUser" ] || { echo "run ./build.sh first" >&2; exit 1; }
EXTRA_MODS="LibUserA LibUserB AlcBase AlcUser PatchClash ClashA ClashB BadPack"
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; WT="$TEST_GAME/Mods/WorksTest"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }

printf '%s\n' 'wait 1' 'liba.answer' 'libb.answer' 'liba.answer' 'alcbase.hello' 'alcuser.check' 'works.reload AlcBase' 'wait 3' \
    'alcbase.hello' 'alcuser.check' 'alcbase.where' 'works.mod off AlcBase' 'works.mod on AlcUser' 'alcbase.hello' 'alcuser.check' 'wt.modsscreen PatchClash' 'clash.text' 'clash.takegame' 'clash.script' 'wt.modsscreen ClashA_feat' 'works.mod off ClashA_feat' 'clash.text' 'clash.script' 'alcbase.failnext' 'works.reload AlcBase' 'wait 2' 'wt.modsscreen BadPack' > "$WT/menurun.txt"
timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "console: wt.modsscreen BadPack" 150; sleep 2
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "LibUserA loaded"                         "mods: loaded LibUserA"
check "LibUserB loaded (same library, other build)" "mods: loaded LibUserB"
check "LibUserA runs SameLib 1.0"               "console: liba.answer -> LibUserA: one 1\\.0\\.0\\.0 calls 1"
check "LibUserB runs SameLib 2.0, its own copy" "console: libb.answer -> LibUserB: two 2\\.0\\.0\\.0 calls 1"
check "LibUserA's copy counts only its calls"   "console: liba.answer -> LibUserA: one 1\\.0\\.0\\.0 calls 2"
# (the failure alcbase.failnext makes on purpose at the end isn't one)
if grep -E "LibUser[AB] (failed|not loaded)|AlcBase (failed|not loaded)|AlcUser (failed|not loaded)" "$LOG" | grep -qv "test: PostLoad fails"; then bad "no load failure (found: $(grep -E "LibUser[AB] (failed|not loaded)|AlcBase (failed|not loaded)|AlcUser (failed|not loaded)" "$LOG" | grep -v "test: PostLoad fails" | head -1 | cut -c1-160))"; else ok; fi
# AlcUser against AlcBase's code: the stamp AlcUser sees must be the running AlcBase's, at each of the three points.
mapfile -t hello < <(grep -oP "console: alcbase\\.hello -> AlcBase \\K[0-9]+" "$LOG")
mapfile -t seen < <(grep -oP "console: alcuser\\.check -> AlcUser sees AlcBase \\K[0-9]+" "$LOG")
[ "${#hello[@]}" = 3 ] && [ "${#seen[@]}" = 3 ] && ok || bad "three alcbase.hello and alcuser.check answers (got ${#hello[@]}, ${#seen[@]})"
for i in 0 1 2; do
    [ -n "${hello[$i]:-}" ] && [ "${hello[$i]}" = "${seen[$i]:-}" ] && ok || bad "AlcUser bound to the running AlcBase at step $((i+1)) (AlcBase ${hello[$i]:-?}, AlcUser sees ${seen[$i]:-?})"
done
[ "${hello[0]:-a}" != "${hello[1]:-a}" ] && [ "${hello[1]:-a}" != "${hello[2]:-a}" ] && ok || bad "AlcBase's code was loaded again each time (${hello[*]:-})"
check "the reload took AlcUser along"           "reloaded AlcBase .*also reloaded, as they use its code directly: AlcUser"
check "a reloaded mod's stack trace has line numbers (.pdb)" "console: alcbase.where -> AlcBase\\.cs:line [0-9]+"
check "switched off with its dependent"         "console: works.mod off AlcBase -> .*AlcBase switched off"
check "switched on with its requirement"        "console: works.mod on AlcUser -> .*AlcUser switched on"
# Two owners on one game method: logged, and on the mod's card.
check "the shared game method logged"           "patches:   tb\\.Update: Patch clash \\(test\\) postfix; UnderRailWorks postfix"
check "... on the mod's card"                   "mods screen: card PatchClash: .*Patches game code also patched by others .*tb\\.Update \\(also UnderRailWorks\\)"
# A reload whose PostLoad fails: the mod that requires it stops too, as at startup.
check "a reload's PostLoad failed"              "reload: AlcBase failed to load again: PostLoad failed: test: PostLoad fails"
check "... the mod requiring it stopped, with why" "mods: AlcUser unloaded: needs Referenced mod \\(test\\) \\(it failed to load\\)"
# A content pack's mistakes, at load, at Warn.
check "pack: a dialog link to no node"          "\\[Warn \\] content: BadPack/content/bad.json: dialog \"badpack/lost\": dialog badpack/lost: node hello: \"goto\": no node \"nowhere\""
check "pack: an unknown option key"             "\\[Warn \\] content: BadPack/content/bad.json: dialog badpack/typo: node hello: option: unknown key \"texts\""
check "pack: a give of no such item, at load"   "\\[Warn \\] content: BadPack/content/bad.json: no item \"weapons.NoSuchGun\""
check "pack: an unknown trigger filter"         "\\[Warn \\] content: BadPack/content/bad.json: trigger typo: unknown key \"zon\""
check "pack: an unknown damage type"            "\\[Warn \\] content: BadPack/content/bad.json: item edit 1: unknown damage type \"Laser\""
check "pack: an unknown quest key"              "\\[Warn \\] content: BadPack/content/bad.json: quest: unknown key \"xpp\""
check "pack: the errors on the mod's card"      "mods screen: card BadPack: .*content pack content/bad.json: .*no node"
check "pack: an unknown key only a note on it"  "mods screen: card BadPack: .*Note: content pack content/bad.json: .*unknown key"
# No mod lays files over the game's data here: the game's file-reading methods are left unpatched (9.2).
never "no data mod: no data overlay rewrite"      "game methods that read files rewritten"
# Two mods using one name.
check "both clash mods loaded"                  "mods: loaded ClashA_feat"
check "the text clash logged, the later wins"   "clash: game text ui/works_clash is set by ClashA and ClashA_feat: ClashA_feat's is used"
check "... ClashB's text in effect"             "console: clash.text -> text B"
check "... ClashA's back after ClashB went"     "console: clash.text -> text A"
check "the second quest refused, by name"       "mods: ClashA_feat: quest clasha\\.clash_quest not added: ClashA already has a quest with that id"
check "feat keys that used to meet both added"  "ClashA_feat: feat one added: True"
never "... no feat key clash"                   "feat one not added"
check "the shared pack variable logged"         "clash: game variable clasha\\.clash_flag is set by the content packs of ClashA and ClashA_feat"
check "the quest error on the mod's card"       "mods screen: card ClashA_feat: .*quest clasha\\.clash_quest not added"
check "named script: the clash logged, the later wins" "clash: named script clash\\.script is set by ClashA and ClashA_feat: ClashA_feat's is used"
check "... ClashB's runs, and its script for a game name" "console: clash\\.script -> clash\\.script ran B, by ClashA_feat; game script [^ ]+ ran B, by ClashA_feat"
check "... replacing the game's script logged"     "scripts: ClashA_feat's [^ ]+ replaces the game's script of that name"
check "... ClashA's back after ClashB went"        "console: clash\\.script -> clash\\.script ran A, by ClashA; game script [^ ]+ by the game, exists True"
check "... the game's back after ClashB went"      "scripts: the game's [^ ]+ is used again"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
echo "contexts test: $pass passed, $fail failed (log: $LOG)"
[ $fail = 0 ]
