#!/usr/bin/env bash
# A modder's first mod, as docs/FirstMod.md walks it (Linux, dotnet CLI): the template as the release ships it
# (UnderRailWorks\sdk\template in the installed game) copied out, built with `dotnet build` (UnderRailPath from the
# environment), loaded in game (its log lines on load and on a loaded save), then changed and built again while the
# game runs with HotReload=1 (reloaded, the new code's line in the log). The template targets net10.0 (it
# was net48, with no reason recorded; a .NET 10 mod must pass Works' load-time check and load like Works' own).
# HotReload=1 is added to an incomplete ini (as a modder adds it to an older one): Works rewrites such an ini with its
# current keys, and HotReload once wasn't one of them, so the rewrite dropped it and nothing reloaded.
# Usage: tools/smoketest/sdk.sh   (after ./build.sh; DOTNET as in build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/sdk}"; need_save
export TEST_GAME="$WORK/game" RUN=sdk DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
printf 'HotReload=1\n' >> "$TEST_GAME/UnderRailWorks/config/UnderRailWorks.ini"
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
pass=0; fail=0
ok() { pass=$((pass+1)); }
bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }

# The walkthrough: copy the template out of the installed Works, build (UnderRailPath set in the environment).
SRC="$WORK/src/MyMod"; rm -rf "$WORK/src"; mkdir -p "$WORK/src"
cp -r "$TEST_GAME/UnderRailWorks/sdk/template" "$SRC" || bad "no UnderRailWorks/sdk/template in the installed game"
( cd "$SRC" && UnderRailPath="$TEST_GAME" "$DOTNET" build >"$WORK/build1.log" 2>&1 ) && ok || { bad "dotnet build failed ($WORK/build1.log)"; tail -20 "$WORK/build1.log"; }
grep -q "0 Warning(s)" "$WORK/build1.log" && ok || bad "the template built with warnings ($WORK/build1.log)"
for f in MyMod.dll MyMod.pdb mod.json i18n/english.json; do [ -f "$TEST_GAME/Mods/MyMod/$f" ] && ok || bad "Mods/MyMod/$f not deployed"; done
[ -f "$TEST_GAME/UnderRailWorks/UnderRailWorks.xml" ] && ok || bad "no UnderRailWorks.xml beside the DLL mods reference"

printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; waitfor "$LOG" "mods: MyMod: a saved game loaded" 20; sleep 2
check "the template mod loaded (Load ran)"          "\[Info \] mods: MyMod: loaded\s*$"
check "its GameLoaded handler ran, with save data"  "mods: MyMod: a saved game loaded, 1 times so far"
grep -E "MyMod" "$LOG" | grep -qiE "refus|missing|not loaded|error" && bad "a refusal or error for MyMod: $(grep -E 'MyMod' "$LOG" | grep -iE 'refus|missing|not loaded|error' | head -2)" || ok
[ -f "$TEST_GAME/UnderRailWorks/config/MyMod.ini" ] && ok || bad "no UnderRailWorks/config/MyMod.ini"

# Hot reload: change a line, build again while the game runs.
sed -i 's/Log.Info("loaded");/Log.Info("loaded again");/' "$SRC/MyMod.cs"
( cd "$SRC" && UnderRailPath="$TEST_GAME" "$DOTNET" build >"$WORK/build2.log" 2>&1 ) && ok || bad "the second dotnet build (game running) failed ($WORK/build2.log)"
waitfor "$LOG" "mods: MyMod: loaded again" 30
check "hot reload: reloaded"                        "reload: reloaded MyMod"
check "hot reload: the new code ran"                "mods: MyMod: loaded again"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
grep -q "^HotReload=1" "$TEST_GAME/UnderRailWorks/config/UnderRailWorks.ini" && ok || bad "HotReload=1 dropped when Works rewrote the ini"
echo "sdk test: $pass passed, $fail failed (log: $LOG)"
[ $fail = 0 ]
