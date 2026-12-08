#!/usr/bin/env bash
# The hooks' contract, with WorksTest's HooksTest.cs:
# - a veto sticks (wt.sticky): of two Commands.Running handlers, the first cancels, the last still runs, sees
#   Cancelled and can't take it back; the probe command doesn't run; CancelledBy names WorksTest; a hook WorksTest makes
#   with CancellableHookValue<int> and with an argument class of its own (Cancellable's protected constructor) vetoes too;
# - Equipment.Equip / ToQuickSlot, Container.TakeAs and Crafting.CraftAs ask Equipping, ItemTaking and Attempting
#   (refused once, nothing changes; then allowed), CraftAs raises Crafted (wt.pairs, in the game);
# - callback registrations asked again and again have a Remove (wt.removes: EditTooltip, Music.Choosing,
#   GameLighting, Loot.Add, Outlines.Request / PickThrough);
# - failures in a row (wt.hookfail): 9 failures, a success, 9 more: the handler stays; the 10th in a row switches it
#   off. Its first 3 failures are logged in full, the rest as a count. On the main menu: the Mods button counts it
#   ("Mods (1 problem)"), the notice names WorksTest (notice.png), its card on the Mods screen says which handler
#   (mods-card.png). In a game (a copy of save SAVE): once in the game's log. Lights.GameLighting and
#   Outlines.Request asks follow the same rule (wt.requestfail, in the game).
# Usage: tools/smoketest/hooks.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/hooks}"; need_save
export TEST_GAME="$WORK/game" RUN=hooks
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; WT="$TEST_GAME/Mods/WorksTest"; AUTO="$WT/autorun.txt"
SHOTS="$WORK/shots"; rm -rf "$SHOTS"; mkdir -p "$SHOTS"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }

printf 'wait 1\nwt.sticky\nwt.removes\nwt.hookfail Flaky\n' > "$WT/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "console: wt.hookfail Flaky ->" 150
waitfor "$LOG" "mods: told the player" 30; sleep 2
"$SKILL/shot.sh" "$SHOTS/notice.png" >/dev/null 2>&1
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
printf 'wt.modsscreen WorksTest\n' > "$WT/menurun.txt"; waitfor "$LOG" "console: wt.modsscreen WorksTest" 30; sleep 3
"$SKILL/shot.sh" "$SHOTS/mods-card.png" >/dev/null 2>&1
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
printf 'wt.load %s\n' "$SAVE" > "$WT/menurun.txt"
waitfor "$LOG" "zone loaded" 150; sleep 6
run 'wt.hookfail InGame' 'wt.pairs' 'wt.requestfail'
sleep 2
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
count() { local n; n=$(grep -cE "$2" "$LOG"); [ "$n" = "$3" ] && ok || bad "$1 (expected $3, found $n: $2)"; }
# A veto sticks.
check "the veto stuck, the later handler saw it"   "sticky: later handler ran True, saw Cancelled True, public setter False, Cancel takes a value False, probe ran False, cancelled by WorksTest; mod hook: value 20, cancelled True by WorksTest, own class cancelled True"
never "the cancelled probe didn't run"              "sticky: the probe ran"
check "the cancelled line logged"                   "console: wt.stickyprobe: cancelled by WorksTest's Commands.Running handler"
# Callback registrations can be taken back.
check "each callback registration has a Remove"      "removes: each added True, each taken back True"
# Failures in a row.
check "a success starts the count again; the 10th in a row switches it off" "hookfail: Flaky: after 9 failures, a success and 9 more: present True \\(ran 1 fine\\); after the 10th in a row: present False"
check "switched off, logged as an error"            "mods: WorksTest: its WorksTest.Flaky handler failed 10 times in a row and was switched off"
count "the first 3 failures in full, then a count"  "its WorksTest.Flaky handler failed \\([0-9]+ in a row\\)" 3
check "... the rest as one count"                   "its WorksTest.Flaky handler failed 15 more time\\(s\\) since"
check "the Mods button counts it"                   "mods: the main menu's button says \"Mods \\(5 problems\\)\""     # (and WorksTest's 4 content pack mistakes, on purpose)
check "the notice names WorksTest"                  "mods: told the player: .*Part of it kept failing and was switched off until a restart \\(the rest still runs\\): Works test keys"
check "its card on the Mods screen"                 "console: wt.modsscreen WorksTest -> mods screen open"
check "in a game: also switched off"                "hookfail: InGame: after 9 failures, a success and 9 more: present True \\(ran 1 fine\\); after the 10th in a row: present False"
check "... told once in the game's log"             "mods: told the player in the game: Mod Works test keys: part of it kept failing and was switched off"
# Lights and Outlines requests: the same rule (not dropped at the first throw).
check "light and outline requests: 10 in a row switch one off, not the first" "requestfail: light: after 1 failure present True, after 9, a success and 9 more present True, after the 10th in a row present False \\(asked 20\\); outline: after 1 failure present True, after 9, a success and 9 more present True, after the 10th in a row present False \\(asked 20\\)"
check "... switched off, logged as an error"        "mods: WorksTest: its Lights.GameLighting handler failed 10 times in a row and was switched off"
# -ing events on the code paths too.
check "Equip, ToQuickSlot, TakeAs, CraftAs ask their -ing events" "pairs: equip refused True \\(still in bag True\\), then allowed True; quick slot refused True, then allowed True; take refused True \\(still True\\), then allowed True; craft refused \"refused by WorksTest \\(Crafting.Attempting\\)\" \\(bandages kept True\\), then crafted"
check "... with the character, and Crafted for CraftAs" "pairs: .*asked: equipping jkkTacticalVest by .*crafting works_workstest_c1tonic by .*crafted [0-9]+ by"
echo "hooks test: $pass passed, $fail failed (log: $LOG, shots: $SHOTS)"
[ $fail = 0 ]
