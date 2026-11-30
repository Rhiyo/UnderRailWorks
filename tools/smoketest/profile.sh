#!/usr/bin/env bash
# Works kept outside the game (a mod manager's profile): the game folder has only the original underrail.exe, the
# game's own files and the start files (mscoree.dll, underrail.exe.config, UnderRailWorks.Start.dll); Works and the
# mods are in a profile folder, given with --works-root and --mods-path, laid out as a Thunderstore mod manager installs
# them (r2modman, Gale): Works in <profile>/UnderRailWorks, each mod in <profile>/mods/<Team>-<Package>/.
# The paths are Linux paths by default; PATHS=wine passes them as r2modman's and Gale's UnderRail support does under
# Proton: Z: and the Linux path ("Z:/home/..."). The override r2modman writes into the prefix for its loaders is given
# too (winhttp; UnderRail needs none).
# PACKAGES=<folder>: the profile made from the Thunderstore packages in that folder (tools/thunderstore/package.sh)
# instead of dist/, as the managers install them.
# Usage: tools/smoketest/profile.sh   (after ./build.sh)   PATHS=wine tools/smoketest/profile.sh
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
START="$REPO/build/start"; OFF="$PROF/mods/Team-HudLayout"
if [ -n "${PACKAGES:-}" ]; then
    # From Thunderstore packages (tools/thunderstore/package.sh's output), placed as r2modman's and Gale's UnderRailWorks
    # support does: the UnderRailWorks package into UnderRailWorks/ and its start files to the profile's root (copied
    # into the game folder at each start); every other package into mods/<Team>-<Name>/.
    for z in "$PACKAGES"/*.zip; do
        n="$(basename "$z" .zip)"; n="${n%-*}"
        case "$n" in *-UnderRailWorks) unzip -q "$z" -d "$PROF/UnderRailWorks";; *) unzip -q "$z" -d "$PROF/mods/$n";; esac
    done
    START="$PROF"; for f in mscoree.dll underrail.exe.config UnderRailWorks.Start.dll; do cp "$PROF/UnderRailWorks/$f" "$PROF/"; done
    OFF="$(ls -d "$PROF"/mods/*-HudLayout)"
else
    cp -r "$DIST" "$PROF/UnderRailWorks"; cp -r "$REPO/dist/mods/HudLayout" "$OFF"
fi
cp -r "$TEST_GAME/Mods/WorksTest" "$PROF/mods/Rhiyo-WorksTest"
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$PROF/mods/Rhiyo-WorksTest/menurun.txt"
# A mod switched off in the manager: r2modman and Gale rename every file of it to *.old.
find "$OFF" -type f -exec mv {} {}.old \;
[ -f "$TEST_GAME/underrail.exe.backup" ] && cp "$TEST_GAME/underrail.exe.backup" "$TEST_GAME/underrail.exe"
for f in underrail.exe.backup UnderRailWorks.dll FNA.dll NVorbis.dll 0Harmony.dll UnderrailSteamHost.exe UnderRailLauncher.exe UnderRailLauncher.dll \
         UnderRailLauncher.runtimeconfig.json UnderRailLauncher.deps.json UnderRailWorks-Patcher.exe Mono.Cecil.dll \
         System.Runtime.Serialization.Formatters.dll UnderRailWorks-names.tsv underrailworks-patcher \
         UnderRailWorks.log UnderRailLauncher.log; do rm -f "$TEST_GAME/$f"; done
for d in dotnet x64 linux UnderRailWorks.cache Mods; do rm -rf "${TEST_GAME:?}/$d"; done
cp "$START/mscoree.dll" "$START/UnderRailWorks.Start.dll" "$START/underrail.exe.config" "$TEST_GAME/"
STOCK=$(md5sum "$TEST_GAME/underrail.exe" | cut -c1-32)

LOG="$TEST_GAME/UnderRailWorks.log"
P="$PROF"; [ "${PATHS:-}" = wine ] && P="Z:$PROF"
WINEDLLOVERRIDES="winhttp=n,b" timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 -- --works-root "$P/UnderRailWorks" --mods-path "$P/mods" >/dev/null 2>&1
n=0; until grep -q "zone loaded" "$LOG" 2>/dev/null || [ $n -ge 150 ]; do sleep 1; n=$((n+1)); done; sleep 3
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
check "the start files ran the profile's launcher"   "$TEST_GAME/UnderRailLauncher.log" "Works from .*profile.UnderRailWorks.*, the game in "
check "it patched into the profile's cache"         "$TEST_GAME/UnderRailLauncher.log" "patched the game into UnderRailWorks.cache"
check "mods from the profile"                        "$LOG" "mods: from .*profile.mods \\(--mods-path\\)"
check "the profile's mod loaded (its folder named Team-Package, its id from mod.json)" "$LOG" "mods: load order: (.*, )?WorksTest"
check "the save loaded"                              "$LOG" "zone loaded"
check "a mod switched off in the manager isn't loaded, and says why" "$LOG" "mods: HudLayout not loaded: switched off in your mod manager"
never() { if grep -qE "$3" "$2" 2>/dev/null; then fail=$((fail+1)); echo "FAIL: $1 (found: $3)"; else pass=$((pass+1)); fi; }
[ -n "${PACKAGES:-}" ] && check "the packaged mods loaded from their Team-Name folders" "$LOG" "mods: load order: .*WallVision"
never "... nor listed as loaded"                     "$LOG" "load order: .*HudLayout"
check "update checks left to the manager"            "$LOG" "updates: left to the mod manager"
[ -f "$PROF/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: no patched game in the profile"; }
[ "$(md5sum "$TEST_GAME/underrail.exe" | cut -c1-32)" = "$STOCK" ] && [ ! -e "$TEST_GAME/UnderRailWorks.cache" ] && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: the game folder changed (exe or a cache)"; }
echo "profile test: $pass passed, $fail failed (logs: $TEST_GAME/UnderRailLauncher.log, $LOG)"
[ $fail = 0 ]
