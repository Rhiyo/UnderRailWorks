#!/usr/bin/env bash
# A game version Works can't patch (after a game update, before Works is updated; simulated with
# UNDERRAILWORKS_TEST_UNPATCHABLE=1: the launcher's known-builds gate (src/Installer/GameBuilds.cs) then knows no exe and
# supports only version 0.0.0.1): the launcher tells the player once per game version (the message box skipped in this
# test; its text logged as "told the player") and the start files start the stock game in its place (the launcher's
# StockGame exit code; under Proton the stand-in mscoree.dll starts underrail.exe again with Wine's own mscoree, as
# for --vanilla). Checked: the stock game process runs with Wine's mscoree and no file of Works' folder mapped, its
# main menu is reached and a save loads and plays (Resume Last Saved, then F5: the stock game writes a quicksave),
# UnderRailWorks.log stays empty, and a second start of the same version doesn't tell the player again (logged), a
# start a week after the last message does (the message names Works' latest release page).
# Never the last patched game: that would be the old game version on the new game's data.
# The same for a game that lacks a name UnderRailWorks.dll is compiled against (UNDERRAILWORKS_TEST_MISSINGNAME: the
# name check, src/Installer/GameRefs.cs): the stock game, the name in the log. An exe not in the known list whose
# version is supported (another store's build; UNDERRAILWORKS_TEST_UNKNOWNBUILD=1) is patched and runs, with a note.
# Then a patched game that can't be written (UnderRailWorks.cache read-only, as a read-only folder, a full disk or an
# antivirus would make it): told apart from an unknown game version, with the reason and the log's path
# (UNDERRAILWORKS_TEST_NOBOX=1 skips the message box; its text is in UnderRailLauncher.log).
# Last, a game that stops with an error (UNDERRAILWORKS_TEST_CRASH=1: an exception at the start of the game's Main):
# the player is told, with where the logs are (once only a line in UnderRailLauncher.log); and one from a mod's
# own Harmony patch (tools/testmods/PatchClash with boom.txt): the mod is named, also when the process ends while the
# game is disposed after the crash.
# Usage: tools/smoketest/unpatchable.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/unpatchable}"; need_save
export TEST_GAME="$WORK/game" RUN=unpatch
[ -d "$DIST" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
NOPATCHER=1 gamecopy "$TEST_GAME" || exit 1
LL="$TEST_GAME/UnderRailWorks/UnderRailLauncher.log"; SL="$TEST_GAME/UnderRailWorks/UnderRailWorks.start.log"
TOLD="$TEST_GAME/UnderRailWorks/UnderRailWorks.unsupported.txt"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
pass=0; fail=0
check() { if grep -qE "$2" "$LL" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $2)"; fi; }
ok() { pass=$((pass+1)); }
bad() { fail=$((fail+1)); echo "FAIL: $1"; }
# The stock game: underrail.exe in this run's prefix with Wine's own mscoree mapped (not the game folder's stand-in)
# and no file from Works' folder (UnderRailWorks.dll, FNA, Harmony, the cache...). Its PID, or nothing.
stock_pid() {
    local p
    for p in $(pgrep -f 'underrail.exe'); do
        tr '\0' '\n' 2>/dev/null < /proc/$p/environ | grep -Eqx "WINEPREFIX=$TEST_PFX/pfx/?" || continue
        grep -q "i386-windows/mscoree.dll" /proc/$p/maps 2>/dev/null && ! grep -q "$TEST_GAME/mscoree.dll" /proc/$p/maps 2>/dev/null || continue
        echo "$p"; return 0
    done
    return 1
}
QS="$TEST_PFX/$GAME_DOCS/Saves/quicksave"

# 1. The unsupported version: told, then the stock game; its main menu, a save loaded and played (F5 writes a quicksave).
rm -f "$TOLD"
UNDERRAILWORKS_TEST_UNPATCHABLE=1 timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LL" "starting the stock game" 90
n=0; until stock_pid >/dev/null || [ $n -ge 60 ]; do sleep 1; n=$((n+1)); done
pid=$(stock_pid) && ok || bad "the stock game didn't start (underrail.exe with Wine's mscoree)"
sleep 35; "$SKILL/shot.sh" "$WORK/stock-menu.png" 50 >/dev/null 2>&1
works_mapped=$(grep -c "$TEST_GAME/UnderRailWorks/" /proc/${pid:-0}/maps 2>/dev/null); works_mapped=${works_mapped:-0}
[ -n "$pid" ] && [ "$works_mapped" = 0 ] && ok || bad "the stock game has files of Works' folder mapped ($works_mapped)"
# Resume Last Saved. The stock game starts at 1024x768 in a fresh prefix (shown at 960x720 in the middle of the
# 1280x720 screen): the button at game pixels (770, 442) is (882, 414) on the screen.
"$SKILL/inp.sh" focus click 882 414 >/dev/null 2>&1
sleep 45; "$SKILL/shot.sh" "$WORK/stock-loaded.png" 50 >/dev/null 2>&1
"$SKILL/inp.sh" focus key 0x74 >/dev/null 2>&1          # F5: quicksave
n=0; until [ -f "$QS/global.dat" ] || [ $n -ge 30 ]; do sleep 1; n=$((n+1)); done
"$SKILL/shot.sh" "$WORK/stock-saved.png" 50 >/dev/null 2>&1
[ -f "$QS/global.dat" ] && ok || bad "the stock game didn't load the save and quicksave (no $QS/global.dat; screenshots: $WORK/stock-*.png)"
stock_pid >/dev/null && ok || bad "the stock game didn't keep running"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
check "the patch failed: the version gate"   "couldn't patch the game: this game version isn't supported \\(UnderRail 1\\.3\\.1\\.2 \\(md5 [0-9A-F]{32}\\); this Works supports 0\\.0\\.0\\.1\\)"
check "said it starts the stock game"        "this game version can't be patched: starting the stock game, without Works and mods"
check "the player told: the stock game starts" "told the player: UnderRailWorks doesn't support this version of UnderRail yet \\(UnderRail 1\\.3\\.1\\.2 .*\\)\\. \\| Starting the game without Works and mods; your saves are fine\\. Mods come back once Works is updated: get the newest at https://github\\.com/Rhiyo/UnderRailWorks/releases/latest \\| \\(This is said again in a week"
grep -q "running the last patched game" "$LL" && bad "ran the last patched game" || ok
grep -qE "^game 1\\.3\\.1\\.2 works [0-9A-F]{32}	$(date -u +%Y-%m-%d)[[:space:]]?$" "$TOLD" 2>/dev/null && ok || bad "the message wasn't remembered, with today's date, in $TOLD"
grep -qE "starting the stock game \\(a game version Works can't patch\\)" "$SL" 2>/dev/null && ok || bad "the stand-in didn't start the stock game (start log: $SL)"
grep -q "couldn't be started" "$SL" 2>/dev/null && bad "the stand-in said the stock game couldn't start" || ok
[ ! -s "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" ] && ok || bad "Works ran (UnderRailWorks.log written)"
[ -f "$TEST_GAME/mscoree.dll" ] && [ ! -e "$TEST_GAME/mscoree.dll.stock" ] && ok || bad "mscoree.dll not put back"
cp "$LL" "$WORK/unpatchable-launcher.log"; cp "$SL" "$WORK/unpatchable-start.log" 2>/dev/null

# 2. The same version again: not told again (logged), the stock game again.
rm -f "$SL"
UNDERRAILWORKS_TEST_UNPATCHABLE=1 timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LL" "starting the stock game" 90
n=0; until stock_pid >/dev/null || [ $n -ge 60 ]; do sleep 1; n=$((n+1)); done
sleep 10; stock_pid >/dev/null && ok || bad "second start: the stock game didn't start"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
check "second start: logged, not told again" "the player was told about game version 1\\.3\\.1\\.2 with this Works on $(date -u +%Y-%m-%d) \\(UnderRailWorks\\.unsupported\\.txt\\): not shown again before"
grep -q "told the player" "$LL" && bad "second start: the player was told again" || ok
check "second start: the reason logged again" "couldn't patch the game: this game version isn't supported"
[ ! -s "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" ] && ok || bad "second start: Works ran (UnderRailWorks.log written)"
cp "$LL" "$WORK/unpatchable-again-launcher.log"

# 2b. Told a week ago or longer: told again (weekly while the version stays unsupported), the date renewed.
sed -i "s/\t[0-9-]*/\t$(date -u -d '8 days ago' +%Y-%m-%d)/" "$TOLD"
rm -f "$SL"; : > "$LL"
UNDERRAILWORKS_TEST_UNPATCHABLE=1 timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LL" "starting the stock game" 90
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
check "a week later: told again" "told the player: UnderRailWorks doesn't support this version of UnderRail yet"
grep -qE "	$(date -u +%Y-%m-%d)[[:space:]]?$" "$TOLD" 2>/dev/null && ok || bad "a week later: the date wasn't renewed in $TOLD"

# The cache can't be written: not "unsupported version", but why, and where the log is.
mkdir -p "$TEST_GAME/UnderRailWorks/UnderRailWorks.cache"; chmod 555 "$TEST_GAME/UnderRailWorks/UnderRailWorks.cache"
rm -f "$TEST_GAME/UnderRailWorks/UnderRailWorks.log"
UNDERRAILWORKS_TEST_NOBOX=1 timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LL" "not starting" 90; sleep 10
running=0; game_pid >/dev/null && running=1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
chmod 755 "$TEST_GAME/UnderRailWorks/UnderRailWorks.cache"
check "unwritable: said so, with the reason" "not starting: couldn't build the patched game: no permission to write there"
grep -q "this game version can't be patched" "$LL" && { fail=$((fail+1)); echo "FAIL: unwritable cache told as an unsupported version"; } || pass=$((pass+1))
check "... the player told where the log is" "told the player: UnderRailWorks couldn't build its patched copy of the game in .*UnderRailWorks.cache: no permission.*Details: .*UnderRailLauncher.log"
[ ! -s "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: Works ran with no patched game"; }
[ "$running" = 0 ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: a game process was still running (unwritable)"; }

# A game name Works is compiled against is missing from the exe: an unsupported version, the name logged, told (the
# remembered message cleared first: the exe's real version is the one phase 1 remembered), the stock game started.
rm -rf "$TEST_GAME/UnderRailWorks/UnderRailWorks.cache" "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" "$TOLD"
UNDERRAILWORKS_TEST_NOBOX=1 UNDERRAILWORKS_TEST_MISSINGNAME="System.Void tb::WorksTestName()" timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LL" "starting the stock game" 90
n=0; until stock_pid >/dev/null || [ $n -ge 60 ]; do sleep 1; n=$((n+1)); done
sleep 10; stock_pid >/dev/null && ok || bad "missing name: the stock game didn't start"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
check "missing name: refused as a version Works doesn't support" "couldn't patch the game: this game version isn't supported \\(1 of the game's names Works uses are missing: System\\.Void tb::WorksTestName\\(\\) \\(test\\)\\)"
check "... the player told, the stock game starts"  "told the player: UnderRailWorks doesn't support this version of UnderRail yet \\(1 of the game's names .*Starting the game without Works and mods"
[ ! -s "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: Works ran (missing name)"; }

# An exe not in the known list, of a supported version (another store's build): patched, runs, with a note.
rm -rf "$TEST_GAME/UnderRailWorks/UnderRailWorks.cache"
UNDERRAILWORKS_TEST_NOBOX=1 UNDERRAILWORKS_TEST_UNKNOWNBUILD=1 timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" "mods: load order" 120
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
check "unknown build: patched, with a note"  "game: UnderRail 1\\.3\\.1\\.2, a build not in Works' list \\(md5 [0-9A-F]{32}\\): patched"
check "... every game name checked"          "game names: all [0-9]+ UnderRailWorks.dll uses resolved"
grep -q "mods: load order" "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: the game didn't start (unknown build)"; }

# A crash: told (the box skipped here), with both logs' paths. (The patched game rebuilt first: a known build.)
rm -rf "$TEST_GAME/UnderRailWorks/UnderRailWorks.cache"
UNDERRAILWORKS_TEST_NOBOX=1 UNDERRAILWORKS_TEST_CRASH=1 timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LL" "told the player" 90; sleep 5
running=0; game_pid >/dev/null && running=1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
check "known build: noted"                  "game: UnderRail 1\\.3\\.1\\.2 \\(Steam build"
check "crash: the exception logged"        "failed: System.InvalidOperationException: test: a crash"
check "crash: the player told, with the logs" "told the player: UnderRail stopped with an error: InvalidOperationException: test: a crash.*UnderRailLauncher.log and .*UnderRailWorks.log"
[ "$running" = 0 ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: a game process was still running (crash)"; }
# A crash from a mod's own Harmony patch (PatchClash's postfix on the game's Update, with boom.txt): the crash message
# and UnderRailWorks.log name the mod. Frame 30: early in the start, right after the game's Steam init.
modcrash() {     # modcrash <boom.txt> <what> <name>
    cp -r "$MODS/PatchClash" "$TEST_GAME/Mods/"; echo "$1" > "$TEST_GAME/Mods/PatchClash/boom.txt"
    : > "$LL"     # the crash phase's "told the player" must not end the wait before this run's launcher has emptied the log
    rm -f "$TEST_GAME/UnderRailWorks/UnderRailWorks.log"
    UNDERRAILWORKS_TEST_NOBOX=1 timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
    waitfor "$LL" "told the player" 120; sleep 3
    running=0; game_pid >/dev/null && running=1
    timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
    rm -rf "$TEST_GAME/Mods/PatchClash"
    check "mod crash ($2): the mod named to the player" "told the player: UnderRail stopped with an error: InvalidOperationException: PatchClash: boom \\(test\\) \\(from Patch clash \\(test\\)'s code: PatchClash\\.PatchClashMod\\.Updated\\)"
    grep -qE "mods: PatchClash: an error in its code \(PatchClash\.PatchClashMod\.Updated\) crashed the game" "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: UnderRailWorks.log doesn't name PatchClash for the crash ($2)"; }
    [ "$running" = 0 ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: a game process was still running (mod crash, $2)"; }
    cp "$LL" "$WORK/modcrash-$3-launcher.log"
}
modcrash 30 "early in the start" early
# The same, and the process ends while the game is disposed after it (no exception: as the GPU driver's
# vkDeviceWaitIdle ended it under Proton about 1 run in 25 when a crash came this early): the player was
# told and the logs have it before the game is disposed (the launcher's exception filter).
modcrash "30 kill" "the process ends while the game is disposed" kill
# (It did end there: the mod's line before the kill, the launcher's "failed" once, from its filter, and no "game exited".)
grep -q "PatchClash: ending the process in the game's Dispose" "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" && ! grep -q "game exited" "$WORK/modcrash-kill-launcher.log" \
    && [ "$(grep -c "^[0-9:]* failed: System.InvalidOperationException: PatchClash" "$WORK/modcrash-kill-launcher.log")" = 1 ] \
    && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: the kill case didn't end the process in the game's Dispose as meant"; }
echo "unpatchable test: $pass passed, $fail failed (log: $LL)"
[ $fail = 0 ]
