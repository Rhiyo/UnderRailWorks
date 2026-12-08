#!/bin/bash
# The stock game re-saving a save made with mods, then Works loading it again:
#   1. Works: the player wears The Prospector's Lucky Pick (a content-pack item), has Works Grit (a mod feat) and
#      WorksTest's save-data probe; saved as "quicksave";
#   2. the stock game (no Works): Resume Last Saved loads it, plays a few seconds, F5 quicksaves over the same slot
#      (the game deletes the folder: UnderRailWorks.json goes, the copy inside global.dat stays);
#   3. Works loads that save: the mods' data comes back from the copy inside the save, and the item, the feat and the
#      probe are all there (wt.rscheck).
# Every save is a copy in this test's folders; the player's own saves are never read or written.
# Usage: tools/smoketest/resave.sh   (after ./build.sh and tools/savecheck/check-saves.sh once: its stock game copy)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"
WORK="${WORK:-$CACHE/resave}"; need_save
STOCK="${STOCK:-$CACHE/savecheck/stock}"
[ -f "$STOCK/underrail.exe" ] && [ ! -e "$STOCK/mscoree.dll" ] || { echo "no stock game copy at $STOCK (run tools/savecheck/check-saves.sh once)" >&2; exit 1; }
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] && [ -d "$MODS/TheProspector" ] || { echo "run ./build.sh first" >&2; exit 1; }
DOCS="pfx/drive_c/users/steamuser/Documents/My Games/Underrail"
export TEST_GAME="$WORK/game" RUN=resave EXTRA_MODS="TheProspector"
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; WT="$TEST_GAME/Mods/WorksTest"; AUTO="$WT/autorun.txt"
SAVES="$CACHE/runs/$RUN/prefix/$DOCS/Saves"
FAKE="$WORK/fakepfx"     # stands in for the player's prefix: launch.sh copies saves from here
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
pass=0; fail=0
ok() { pass=$((pass+1)); }
bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG"; then ok; else bad "$1 (expected: $2)"; fi; }

# 1. Works makes the save.
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$WT/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
closenotice "$LOG" 40
waitfor "$LOG" "zone loaded" 150; sleep 6
run 'wt.rsprep'
check "the player wears the Lucky Pick and has Works Grit" "rs: prep added True, worn True, feat True"
run 'wt.save quicksave'; waitfor "$LOG" "saves: saving quicksave" 30; sleep 6
rm -rf "$FAKE"; mkdir -p "$FAKE/$DOCS/Saves"
cp -r "$SAVES/quicksave" "$FAKE/$DOCS/Saves/" 2>/dev/null
[ -f "$FAKE/$DOCS/Saves/quicksave/UnderRailWorks.json" ] && ok || bad "Works wrote the save with UnderRailWorks.json"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

# 2. The stock game loads it and quicksaves over it.
STOCKLOG="$WORK/stock.log"
before=$(stat -c %Y "$FAKE/$DOCS/Saves/quicksave/info.dat")
( export TEST_GAME="$STOCK" RUN=rsstock REAL_PFX="$FAKE"
  SS="$CACHE/runs/$RUN/prefix/$DOCS/Saves"
  timeout 100 "$SKILL/launch.sh" --save quicksave 1024 768 > "$STOCKLOG" 2>&1     # the stock game opens at 1024x768 without a config.dat
  sleep 30; "$SKILL/inp.sh" focus click 768 442 >/dev/null 2>&1      # Resume Last Saved (the stock menu at 1024x768)
  sleep 45; "$SKILL/inp.sh" focus click 512 250 >/dev/null 2>&1; sleep 3
  "$SKILL/shot.sh" "$WORK/stock-loaded.png" 50 >/dev/null 2>&1
  "$SKILL/inp.sh" focus key 0x74 >/dev/null 2>&1                     # F5: quicksave
  for i in $(seq 30); do [ -f "$SS/quicksave/info.dat" ] && [ "$(stat -c %Y "$SS/quicksave/info.dat")" -gt "$before" ] && break; sleep 2; done; sleep 5
  "$SKILL/shot.sh" "$WORK/stock-saved.png" 50 >/dev/null 2>&1
  rm -rf "$WORK/stock-saved"; cp -r "$SS/quicksave" "$WORK/stock-saved" 2>/dev/null
  timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1 )
R="$WORK/stock-saved"
if [ -f "$R/info.dat" ] && [ "$(stat -c %Y "$R/info.dat")" -gt "$before" ]; then ok; else bad "the stock game quicksaved over the save (screens: $WORK/stock-loaded.png, stock-saved.png)"; fi
[ -f "$R/info.dat" ] && [ ! -e "$R/UnderRailWorks.json" ] && ok || bad "the stock game's save has no UnderRailWorks.json (it deletes the folder)"
rm -rf "$FAKE/$DOCS/Saves/quicksave"; cp -r "$R" "$FAKE/$DOCS/Saves/quicksave"

# 3. Works loads the stock game's save.
export REAL_PFX="$FAKE"
printf 'wait 8\nwt.load quicksave\n' > "$WT/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save quicksave 1280 720 >/dev/null 2>&1
closenotice "$LOG" 40
waitfor "$LOG" "zone loaded" 150; sleep 6
check "the mods' data comes back from the copy inside the save" "quicksave: its UnderRailWorks.json is missing or unreadable.*restored from the copy inside the save"
run 'wt.rscheck'
check "the Lucky Pick still worn, Works Grit and the probe back" "rs: worn True, in bag False, feat True, probe v"
grep -E "rs: worn" "$LOG" | tail -1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
echo "resave test: $pass passed, $fail failed (log: $LOG; stock: $STOCKLOG, $WORK/stock-*.png)"
[ "$fail" = 0 ]
