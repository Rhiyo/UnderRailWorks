#!/usr/bin/env bash
# Works kept outside the game (a mod manager's profile): the game folder has only the original underrail.exe, the
# game's own files and the start files (build/start: mscoree.dll, underrail.exe.config, UnderRailWorks.Start.dll; not
# shipped yet, for mod managers later); Works and the
# mods are in a profile folder, given with --works-root and --mods-path (as r2modman would pass them: Linux paths).
# The Wine setting the patcher writes is given here as WINEDLLOVERRIDES (a test prefix is made fresh each launch).
# Usage: tools/smoketest/profile.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/Underrail}"
WORK="${WORK:-$HOME/.cache/underrail-test/profile}"; SAVE="${SAVE:-dgg}"
export TEST_GAME="$WORK/game" RUN=profile
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
# The profile: Works and the mods. The game folder: the original exe and the start files only.
PROF="$WORK/profile"; rm -rf "$PROF"; mkdir -p "$PROF/mods"
cp -r "$DIST" "$PROF/UnderRailWorks"; cp -r "$TEST_GAME/Mods/WorksTest" "$PROF/mods/"
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$PROF/mods/WorksTest/menurun.txt"
# A mod switched off in the manager: r2modman renames every file of it to *.old.
cp -r "$REPO/dist/mods/HudLayout" "$PROF/mods/Team-HudLayout"; find "$PROF/mods/Team-HudLayout" -type f -exec mv {} {}.old \;
cp "$TEST_GAME/underrail.exe.backup" "$TEST_GAME/underrail.exe"
for f in underrail.exe.backup UnderRailWorks.dll FNA.dll NVorbis.dll 0Harmony.dll UnderrailSteamHost.exe UnderRailLauncher.exe UnderRailLauncher.dll \
         UnderRailLauncher.runtimeconfig.json UnderRailLauncher.deps.json UnderRailWorks-Patcher.exe Mono.Cecil.dll \
         System.Runtime.Serialization.Formatters.dll UnderRailWorks-names.tsv underrailworks-patcher \
         UnderRailWorks.log UnderRailLauncher.log; do rm -f "$TEST_GAME/$f"; done
for d in dotnet x64 linux UnderRailWorks.cache Mods; do rm -rf "${TEST_GAME:?}/$d"; done
cp "$REPO/build/start/mscoree.dll" "$REPO/build/start/UnderRailWorks.Start.dll" "$REPO/build/start/underrail.exe.config" "$TEST_GAME/"
STOCK=$(md5sum "$TEST_GAME/underrail.exe" | cut -c1-32)

LOG="$TEST_GAME/UnderRailWorks.log"
WINEDLLOVERRIDES="mscoree=n,b" timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 -- --works-root "$PROF/UnderRailWorks" --mods-path "$PROF/mods" >/dev/null 2>&1
n=0; until grep -q "zone loaded" "$LOG" 2>/dev/null || [ $n -ge 150 ]; do sleep 1; n=$((n+1)); done; sleep 3
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
check "the start files ran the profile's launcher"   "$TEST_GAME/UnderRailLauncher.log" "Works from .*profile.UnderRailWorks.*, the game in "
check "it patched into the profile's cache"         "$TEST_GAME/UnderRailLauncher.log" "patched the game into UnderRailWorks.cache"
check "mods from the profile"                        "$LOG" "mods: from .*profile.mods \\(--mods-path\\)"
check "the profile's mod loaded"                     "$LOG" "mods: load order: WorksTest"
check "the save loaded"                              "$LOG" "zone loaded"
check "a mod switched off in the manager isn't loaded, and says why" "$LOG" "mods: HudLayout not loaded: switched off in your mod manager"
never() { if grep -qE "$3" "$2" 2>/dev/null; then fail=$((fail+1)); echo "FAIL: $1 (found: $3)"; else pass=$((pass+1)); fi; }
never "... nor listed as loaded"                     "$LOG" "load order: .*HudLayout"
check "update checks left to the manager"            "$LOG" "updates: left to the mod manager"
[ -f "$PROF/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: no patched game in the profile"; }
[ "$(md5sum "$TEST_GAME/underrail.exe" | cut -c1-32)" = "$STOCK" ] && [ ! -e "$TEST_GAME/UnderRailWorks.cache" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: the game folder changed (exe or a cache)"; }
echo "profile test: $pass passed, $fail failed (logs: $TEST_GAME/UnderRailLauncher.log, $LOG)"
[ $fail = 0 ]
