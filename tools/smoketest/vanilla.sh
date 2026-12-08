#!/usr/bin/env bash
# The stock game from a game folder with Works' start files (Proton: the stand-in mscoree.dll), as a mod manager leaves
# it: r2modman and Gale copy a profile's start files into the game folder on a modded start and leave them there.
#   1. "Start vanilla" in the manager: --vanilla on the command line, with Works installed in the game folder too.
#   2. Started from Steam after the manager: start files, no UnderRailWorks folder in the game folder, no --works-root.
# Both must start the stock game (the stand-in moves itself aside and starts underrail.exe again, which then gets
# Wine's own mscoree), never Works and never a message box instead of the game; mscoree.dll is put back. Without an
# UnderRailWorks folder no UnderRailWorks.start.log is written beside the game.
# Usage: tools/smoketest/vanilla.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/vanilla}"
export TEST_GAME="$WORK/game" RUN=vanilla
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
SL="$TEST_GAME/UnderRailWorks/UnderRailWorks.start.log"
pass=0; fail=0
ok()   { pass=$((pass+1)); }
bad()  { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$3" "$2" 2>/dev/null; then ok; else bad "$1 (expected: $3)"; fi; }

# The game's processes in this run's prefix: underrail.exe twice (the stand-in waiting, the stock game), the stock
# one with Wine's builtin mscoree mapped, not the game folder's.
stock_running() {
    local p n=0 builtin=0
    for p in $(pgrep -f 'underrail.exe'); do
        tr '\0' '\n' 2>/dev/null < /proc/$p/environ | grep -Eqx "WINEPREFIX=$TEST_PFX/pfx/?" || continue
        n=$((n+1))
        grep -q "i386-windows/mscoree.dll" /proc/$p/maps 2>/dev/null && ! grep -q "$TEST_GAME/mscoree.dll" /proc/$p/maps 2>/dev/null && builtin=1
    done
    [ $n -ge 2 ] && [ $builtin = 1 ]
}
# Runs the game with the given arguments for 40 s: did the stock game run (and stay up), and did Works start?
run() {
    local name=$1; shift
    rm -f "$SL" "$TEST_GAME/UnderRailWorks/UnderRailLauncher.log" "$TEST_GAME/UnderRailWorks/UnderRailWorks.log"
    timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
    timeout 100 "$SKILL/launch.sh" 1280 720 -- "$@" >/dev/null 2>&1
    local n=0 seen=0; until [ $n -ge 40 ]; do stock_running && seen=$((seen+1)); sleep 1; n=$((n+1)); done
    "$SKILL/shot.sh" "$WORK/$name.png" 50 >/dev/null 2>&1
    timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
    [ $seen -ge 30 ] && ok || bad "$name: the stock game ran with Wine's mscoree for 30 of 40 s (seen $seen s)"
    [ ! -s "$TEST_GAME/UnderRailWorks/UnderRailLauncher.log" ] && [ ! -s "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" ] && ok || bad "$name: Works started"
    [ -f "$TEST_GAME/mscoree.dll" ] && [ ! -e "$TEST_GAME/mscoree.dll.stock" ] && ok || bad "$name: mscoree.dll put back"
}

# 1. Works installed in the game folder, started with --vanilla.
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
run vanilla --vanilla
check "1: said why"                    "$SL" "starting the stock game \(--vanilla\)"

# 2. Only the start files (a manager's profile elsewhere), started without arguments, as Steam does.
for f in "$DIST"/* "$TEST_GAME"/Mods; do case "$(basename "$f")" in mscoree.dll|underrail.exe.config|UnderRailWorks.Start.dll) ;; *) rm -rf "${TEST_GAME:?}/$(basename "$f")";; esac; done
SL="$TEST_GAME/UnderRailWorks.start.log"     # no UnderRailWorks folder: the stand-in writes no log (nothing of Works' left beside the game)
run steam
[ ! -e "$SL" ] && ok || bad "2: a start log written into the game folder (there is no UnderRailWorks folder)"
echo "vanilla test: $pass passed, $fail failed (log: $SL, screenshots: $WORK/vanilla.png, $WORK/steam.png)"
[ $fail = 0 ]
