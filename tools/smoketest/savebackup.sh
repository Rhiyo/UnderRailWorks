#!/bin/bash
# Mods' data survives a save rewritten without Works (SaveFiles.Embed / Recover):
# - a save made with Works holds the mods' data twice: UnderRailWorks.json in its folder, and a copy inside the save
#   (the game variable works_data, which the stock game keeps and re-saves);
# - the stock game saving over that slot deletes the folder, so UnderRailWorks.json goes: simulated by deleting it;
# - loading the save then restores the mods' data from the copy (WorksTest's wt.sd probe is back, a log line says so),
#   and the next save writes UnderRailWorks.json again;
# - the stock game's loader reads that save (check-saves.sh --only);
# - a save over a slot that fails puts the slot's old save back; a good one leaves no "(backup)" folder; a player's own save named
#   "<slot> (backup)" is never deleted.
# Usage: tools/smoketest/savebackup.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"
WORK="${WORK:-$CACHE/savebackup}"; need_save
export TEST_GAME="$WORK/game" RUN=savebackup EXTRA_MODS="GuardProbe"
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] && [ -d "$MODS/GuardProbe" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; WT="$TEST_GAME/Mods/WorksTest"; AUTO="$WT/autorun.txt"
SAVES="$CACHE/runs/$RUN/prefix/pfx/drive_c/users/steamuser/Documents/My Games/Underrail/Saves"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
pass=0; fail=0
ok() { pass=$((pass+1)); }
bad() { fail=$((fail+1)); echo "FAIL: $1"; }

printf 'wait 8\nworks.mod on GuardProbe\nwt.load %s\n' "$SAVE" > "$WT/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
closenotice "$LOG" 40
waitfor "$LOG" "zone loaded" 150; sleep 6
run 'wt.sd set'; sleep 1
run 'wt.save bk1'; waitfor "$LOG" "saves: saving bk1" 30; sleep 5
J="$SAVES/bk1/UnderRailWorks.json"
if grep -q '"probe"' "$J" 2>/dev/null; then ok; else bad "bk1's UnderRailWorks.json has WorksTest's probe"; fi
# The copy inside the save: the token in the file is in global.dat too (gzip'd after the game's header).
TOKEN=$(grep -oP '"token": *"\K[0-9a-f]+' "$J" 2>/dev/null)
if [ -n "$TOKEN" ] && python3 -I - "$SAVES/bk1/global.dat" "$TOKEN" <<'PY'
import sys, zlib
data = open(sys.argv[1], 'rb').read(); i = data.find(b'\x1f\x8b')
raw = zlib.decompress(data[i:], 16 + zlib.MAX_WBITS) if i >= 0 else data
sys.exit(0 if sys.argv[2].encode() in raw and b'works_data' in raw else 1)
PY
then ok; else bad "global.dat holds works_data with the file's token ($TOKEN)"; fi
# A save over bk1 that fails (GuardProbe puts its own object into the game's variables: SaveGuard refuses the
# write): the old bk1 is put back whole, and no "bk1 (backup)" is left; then a good save over it leaves none either.
run 'gp.stash' 'wt.save bk1' 'gp.unstash'; sleep 3
if grep -q "bk1 wasn't written: the previous save in that slot was put back" "$LOG" && [ -f "$SAVES/bk1/info.dat" ] && grep -q '"probe"' "$J"; then ok; else bad "a failed save over bk1 puts the old save back (info.dat and UnderRailWorks.json)"; fi
run 'wt.save bk1'; waitfor "$LOG" "saves: saving bk1" 30; sleep 5
if [ -f "$SAVES/bk1/info.dat" ] && [ ! -e "$SAVES/bk1 (backup)" ]; then ok; else bad "a good save over bk1 leaves no 'bk1 (backup)'"; fi
# A save the player named "bk1 (backup)" (no Works marker in it) is never taken for a leftover: kept as it is.
cp -r "$SAVES/bk1" "$SAVES/bk1 (backup)"; rm -f "$SAVES/bk1 (backup)/UnderRailWorks.backup"
run 'wt.save bk1'; sleep 8
if [ -f "$SAVES/bk1 (backup)/info.dat" ] && [ ! -e "$SAVES/bk1/UnderRailWorks.backup" ] && grep -q 'is a save of its own: bk1 is replaced' "$LOG"; then ok; else bad "a player's own 'bk1 (backup)' save is kept when bk1 is saved over"; fi
rm -rf "$SAVES/bk1 (backup)"
TOKEN=$(grep -oP '"token": *"\K[0-9a-f]+' "$J" 2>/dev/null)
# The stock game saving over the slot: the folder rewritten without UnderRailWorks.json.
rm -f "$J"
run 'wt.load bk1'; waitfor "$LOG" "restored from the copy inside the save" 60; waitfor "$LOG" "zone loaded" 90; sleep 6
if grep -q "bk1: its UnderRailWorks.json is missing or unreadable.*mod data for [0-9]* mods restored" "$LOG"; then ok; else bad "the load says the mods' data was restored from the copy"; fi
N=$(wc -l < "$LOG"); run 'wt.sd'; sleep 1
if tail -n +"$N" "$LOG" | grep -q "savedata probe=v"; then ok; else bad "WorksTest's probe is back after the load"; fi
run 'wt.save bk2'; waitfor "$LOG" "saves: saving bk2" 30; sleep 5
if grep -q '"probe"' "$SAVES/bk2/UnderRailWorks.json" 2>/dev/null; then ok; else bad "the next save writes UnderRailWorks.json with the probe again"; fi
if grep -q "\[Error\] .*saves:" "$LOG"; then bad "no saves: errors in the log"; else ok; fi

rm -rf "$WORK/bk2"; cp -r "$SAVES/bk2" "$WORK/bk2" 2>/dev/null
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
# The stock game's loader reads a save holding the copy (works_data).
if "$REPO/tools/savecheck/check-saves.sh" --only "$WORK/bk2" > "$WORK/stockload.txt" 2>&1; then ok; else bad "the stock loader reads bk2 ($WORK/stockload.txt)"; fi
echo "savebackup test: $pass passed, $fail failed (log: $LOG)"
[ $fail -eq 0 ]
