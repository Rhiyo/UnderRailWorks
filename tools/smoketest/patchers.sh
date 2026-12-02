#!/usr/bin/env bash
# mod.json "entry" and "patcher" (preloader patchers, src/Installer/ModPatchers.cs) and the stock metadata tokens
# (src/Installer/Tokens.cs), with the test mods in tools/testmods:
#   EntryTest     a plain Harmony mod started from its entry (Run(Harmony)): loads, its patch works, can't be reloaded,
#                 switching it off waits for a restart
#   EntryBad      its entry (Run(string)) throws: marked failed with the reason
#   EntryWorks    its entry takes WorksMod (the mod's handle): adds an Escape menu mod action (EscapeMenu.AddModAction)
#                 and logs through mod.Log
#   PatcherTest   a patcher: the main menu's version line gets " (PatcherTest)" (menu.png), a new type is in the game
#   BadPatcher    a patcher that adds a type and throws: left out (its type too), the mod not loaded, the game starts
#   ShiftPatcher  startsOff; a patcher that adds a method to a game type: when switched on, a token warning
#   (made here)   PatcherNewer: PatcherTest's patcher in a mod whose "works" is 9.9.9: the launcher doesn't run it
# Three starts on the main menu:
#   1. the patchers run (the installer's cache has none: rebuilt), ShiftPatcher off (startsOff): stock tokens kept
#   2. ShiftPatcher switched on in mods.ini: rebuilt, with its warning
#   3. nothing changed: the cache is up to date
# Usage: tools/smoketest/patchers.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/patchers}"
export TEST_GAME="$WORK/game" RUN=patchers
[ -d "$DIST" ] && [ -d "$MODS/PatcherTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
EXTRA_MODS="EntryTest EntryBad EntryWorks PatcherTest BadPatcher ShiftPatcher"
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
rm -rf "$TEST_GAME/Mods/PatcherNewer"; cp -r "$TEST_GAME/Mods/PatcherTest" "$TEST_GAME/Mods/PatcherNewer"
printf '{ "id": "PatcherNewer", "name": "Patcher for a newer Works (test)", "version": "1.0.0", "works": "9.9.9", "patcher": "PatcherTest.Patcher" }\n' > "$TEST_GAME/Mods/PatcherNewer/mod.json"
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; LLOG="$TEST_GAME/UnderRailWorks/UnderRailLauncher.log"; MENU="$TEST_GAME/Mods/WorksTest/menurun.txt"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
start() {     # <name> <menurun.txt lines>: one start to the main menu; logs kept as <name>.log / <name>-launcher.log
    printf "$2" > "$MENU"; rm -f "$LOG" "$LLOG"     # the last start's lines mustn't count
    timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
    waitfor "$LOG" "wt.patched: " 120; sleep 2
    [ "$1" = first ] && "$SKILL/shot.sh" "$WORK/menu.png" 100 >/dev/null 2>&1
    timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
    cp "$LOG" "$WORK/$1.log"; cp "$LLOG" "$WORK/$1-launcher.log"
}
start first 'wait 8\nwt.patched\nworks.reload EntryTest\nworks.mod off EntryTest\nworks.mod on EntryTest\nworks.mod off EntryTest\nwt.patched\n'
sed -i 's/^ShiftPatcher=0$/ShiftPatcher=1/' "$TEST_GAME/Mods/mods.ini"
start second 'wait 8\nwt.patched\n'
start third 'wait 8\nwt.patched\n'

pass=0; fail=0
check() { if grep -qE "$3" "$WORK/$2" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected in $2: $3)"; fi; }
never() { if grep -qE "$3" "$WORK/$2" 2>/dev/null; then fail=$((fail+1)); echo "FAIL: $1 (found in $2: $3)"; else pass=$((pass+1)); fi; }
# 1: the patchers ran when the launcher rebuilt the game.
check "1: rebuilt for the patchers"                 first-launcher.log "patched the game into UnderRailWorks.cache"
check "1: PatcherTest ran"                          first-launcher.log "patcher PatcherTest \(PatcherTest.Patcher\): ran\s*$"
check "1: BadPatcher left out, with why"            first-launcher.log "patcher BadPatcher .*failed, left out.*BadPatcher fails on purpose"
never "1: ShiftPatcher off (startsOff)"             first-launcher.log "patcher ShiftPatcher"
check "1: a patcher for a newer Works not run"      first-launcher.log "patcher PatcherNewer \(PatcherTest.Patcher\): not run: the mod needs UnderRailWorks 9\.9\.9 or newer"
check "1: ... and its mod refused"                  first.log "PatcherNewer not loaded.*needs UnderRailWorks 9\.9\.9 or newer"
never "1: stock tokens kept"                        first-launcher.log "tokens not all kept"
check "1: the game started"                         first.log "wt.patched: "
check "1: PatcherTest's type in the game"           first.log "wt.patched: PatcherTest.Marker present: patched by PatcherTest"
check "1: BadPatcher's type isn't"                  first.log "wt.patched: .*BadPatcher.Marker absent"
check "1: the running game's Main has its stock token" first.log "wt.patched: .*Main token 0x06[0-9A-F]+ = stock"
check "1: BadPatcher not loaded, with why"          first.log "BadPatcher not loaded \(needs restart\) \[its patcher failed: InvalidOperationException: BadPatcher fails on purpose\]"
check "1: PatcherTest loaded (no other code)"       first.log "PatcherTest loaded \(needs restart\)"
check "1: EntryTest started from its entry"         first.log "mods: loaded EntryTest 1.0.0 \(entry EntryTest.Start.Run\), patched: Start.Answer"
check "1: ... with its Harmony, its patch working"  first.log "EntryTest: entry ran as mod.EntryTest, Answer\(\) = 42"
check "1: an entry taking WorksMod gets the mod's handle" first.log "mods: EntryWorks: EntryWorks: handle EntryWorks \(1\.0\.0\), action added True, settings file True"
check "1: EntryBad's entry got the string"          first.log "EntryBad: entry called by UnderRailWorks"
check "1: EntryBad failed, with why"                first.log "EntryBad not loaded \(needs restart\) \[failed: EntryBad fails on purpose\]"
check "1: an entry mod isn't reloaded"              first.log "EntryTest starts from its mod.json entry and has no Unload: restart the game"
check "1: switching it off waits for a restart"     first.log "switched off EntryTest for the next start"
check "1: ... back on: still running"               first.log "switched on EntryTest \(still running\)"
check "1: ... and it keeps running"                 first.log "wt.patched: .*EntryTest loaded \(needs restart\)"
# 2: ShiftPatcher on: rebuilt, its warning; EntryTest off now.
check "2: rebuilt for ShiftPatcher"                 second-launcher.log "patched the game into UnderRailWorks.cache"
check "2: ShiftPatcher's token warning"             second-launcher.log "patcher ShiftPatcher .*warning: it added, removed or reordered fields or methods"
check "2: ... and the moved tokens"                 second-launcher.log "stock metadata tokens not all kept: [0-9]+ stock tokens differ"
check "2: ... Main's token moved"                   second.log "wt.patched: .*Main token 0x06[0-9A-F]+ != stock"
check "2: the warning on the Mods screen"           second.log "ShiftPatcher loaded \(needs restart\) \{its patcher: it added"
check "2: EntryTest off after the restart"          second.log "wt.patched: .*EntryTest off \(needs restart\)"
check "2: PatcherTest still in"                     second.log "wt.patched: PatcherTest.Marker present"
# 3: nothing changed.
check "3: the cache was up to date"                 third-launcher.log "patched game up to date"
check "3: the game started"                         third.log "wt.patched: PatcherTest.Marker present"
echo "patchers test: $pass passed, $fail failed (logs: $WORK/{first,second,third}{,-launcher}.log, screenshot: $WORK/menu.png)"
[ $fail = 0 ]
