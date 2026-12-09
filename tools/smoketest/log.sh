#!/usr/bin/env bash
# UnderRailWorks.log (group F; WorksLog.cs, WorksTest's LogTest.cs). Two starts of one game copy, each
# only to the main menu (wt.log / wt.logseen from menurun.txt):
# 1. An ini from before levels (SettingsVersion=3, Log=1), at the folder's root where it was before config\: moved into
#    config\ and migrated to Log=info. The log has the header (Works, game,
#    system, runtime, mods folder, level), the mods list, Info/Warn/Error lines from ModLog and WorksLog.Write and no
#    Debug ones, the game's Trace output only above Debug, and WorksLog.Written handed WorksTest its own lines.
# 2. Log=debug and LogConsole=1: the first run's log kept as UnderRailWorks.old.log; Debug lines (a mod's, a two-line
#    low-level one, the game's Trace output) written; the log mirrored to the game's standard error (the run's game.log).
# 3. The log's size cap, lowered for the test: past it only errors, then nothing, each said once.
# Usage: tools/smoketest/log.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/log}"
export TEST_GAME="$WORK/game" RUN=log
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; OLD="$TEST_GAME/UnderRailWorks/UnderRailWorks.old.log"; INI="$TEST_GAME/UnderRailWorks/config/UnderRailWorks.ini"
ROOTINI="$TEST_GAME/UnderRailWorks/UnderRailWorks.ini"     # where it was in older builds: moved into config\ once
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
printf 'wait 8\nwt.log\nwait 2\nwt.logseen\n' > "$TEST_GAME/Mods/WorksTest/menurun.txt"
# Waits for this start's own log first: the last start's (with its "wt.logseen" line) stays until the game moves it to
# the old log, and matching it stopped the game before its lines were written (a busy machine, Dec 2026).
start() {
    local before; before=$(stat -c %i "$LOG" 2>/dev/null)
    timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
    local n=0; while [ "$(stat -c %i "$LOG" 2>/dev/null)" = "$before" ] && [ $n -lt 120 ]; do sleep 1; n=$((n+1)); done
    waitfor "$LOG" "console: wt.logseen ->" 120; sleep 2
}

rm -f "$INI"; printf '[UnderRailWorks]\nSettingsVersion=3\nLog=1\n' > "$ROOTINI"
start
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$3" "$2" 2>/dev/null; then ok; else bad "$1 (expected: $3)"; fi; }
never() { if grep -qE "$3" "$2" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$3" "$2" | cut -c1-160))"; else ok; fi; }
[ ! -e "$ROOTINI" ] && ok || bad "the ini at Works' folder's root wasn't moved into config/"
check "... moved, said in the log"              "$LOG" "settings: moved UnderRailWorks.ini into config"
check "the old Log=1 migrated to info"          "$INI" "^Log=info$"
check "... and the ini's new version"           "$INI" "^SettingsVersion=4$"
check "header: Works first"                     "$LOG" "^[0-9:.]{12} \\[Info \\] UnderRailWorks [0-9]+\\.[0-9]+\\.[0-9]+(-dev\\.[0-9]+\\+g[0-9a-f]+ \\(dev build\\))?, made for UnderRail"
[ "$(head -1 "$LOG" | grep -c "UnderRailWorks [0-9]")" = 1 ] && ok || bad "the header is the first line"
check "header: the game"                        "$LOG" "\\[Info \\] game: UnderRail [0-9.]+"
check "header: the system (Wine, Proton)"       "$LOG" "\\[Info \\] system: .*; Wine [0-9.]+ on Linux.*; Proton "
check "header: the runtime"                     "$LOG" "\\[Info \\] runtime: \\.NET [0-9.]+, 64-bit process"
check "header: the desktop"                     "$LOG" "\\[Info \\] desktop: 1280x720"
check "header: the mods folder"                 "$LOG" "\\[Info \\] mods folder: .*Mods"
check "header: the level"                       "$LOG" "\\[Info \\] log: info and above \\(UnderRailWorks.ini Log=info\\)"
check "the mods list, with versions"            "$LOG" "\\[Info \\] mods:   WorksTest 1\\.0\\.0"
check "a mod's Info"                            "$LOG" "\\[Info \\] mods: WorksTest: wt.log mark info"
check "a mod's Warn"                            "$LOG" "\\[Warn \\] mods: WorksTest: wt.log mark warn"
check "a mod's Error"                           "$LOG" "\\[Error\\] mods: WorksTest: wt.log mark error"
check "WorksLog.Write at Info"                  "$LOG" "\\[Info \\] wtsource: wt.log mark low-level info"
never "no Debug lines at info"                  "$LOG" "\\[Debug\\]"
never "the game's Trace only above Debug"       "$LOG" "\\[Info \\] game: [0-9]+ : "
check "the level, IsDebug, the paths"           "$LOG" "log: level Info, debug written False / False, path UnderRailWorks.log, old UnderRailWorks.old.log"
check "WorksLog.Written: the mod's own lines, with level and source" "$LOG" "log: seen [1-9][0-9]* lines; marks: Info\\|mods: WorksTest\\|wt.log mark info; Warn\\|mods: WorksTest\\|wt.log mark warn; Error\\|mods: WorksTest\\|wt.log mark error \\(a test, not a problem\\); Info\\|wtsource\\|wt.log mark low-level info"
[ ! -e "$OLD" ] && ok || bad "no old log after the first run"
size1=$(stat -c %s "$LOG")

sed -i 's/^Log=.*/Log=debug/; s/^LogConsole=.*/LogConsole=1/' "$INI"
printf 'wait 8\nwt.log\nwait 2\nwt.logseen\n' > "$TEST_GAME/Mods/WorksTest/menurun.txt"     # read and emptied by the first start
start
OUT="$CACHE/runs/$RUN/game.log"; cp "$OUT" "$WORK/stderr.log" 2>/dev/null
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
check "the first run kept as the old log"       "$OLD" "wt.log mark info"
never "... the new log is the second run's"     "$LOG" "debug written False"
check "header: debug, console on stderr"        "$LOG" "\\[Info \\] log: debug and above \\(UnderRailWorks.ini Log=debug\\), started .*; console: standard error"
check "a mod's Debug"                           "$LOG" "\\[Debug\\] mods: WorksTest: wt.log mark debug"
check "WorksLog.Write at Debug, two lines"      "$LOG" "\\[Debug\\] wtsource: wt.log mark low-level debug"
check "... its second line indented"            "$LOG" "\\[Debug\\]     second line"
check "the game's Trace at Debug"               "$LOG" "\\[Debug\\] game: [0-9]+ : \\[Modularity Manager\\]"
check "IsDebug at debug"                        "$LOG" "log: level Debug, debug written True / True"
check "the log on standard error"              "$WORK/stderr.log" "\\[Info \\] mods: loaded WorksTest 1\\.0\\.0"
size2=$(stat -c %s "$LOG")
# 3. The size cap (UNDERRAILWORKS_TEST_LOGCAP=20: 20 KB of detail, nothing past 40 KB): one line says so, the file stops.
printf 'wait 8\nwt.log\nwait 2\nwt.logseen\n' > "$TEST_GAME/Mods/WorksTest/menurun.txt"
UNDERRAILWORKS_TEST_LOGCAP=20 timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; sleep 40
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
check "cap: only errors past the detail cap"    "$LOG" "\\[Error\\] UnderRailWorks: this session has logged over 20 KB: from now on only errors are written"
check "cap: nothing past the full cap"          "$LOG" "\\[Error\\] UnderRailWorks: this session has logged over 40 KB: nothing more is written"
[ "$(stat -c %s "$LOG")" -lt 50000 ] && ok || bad "the capped log stayed under 50 KB ($(stat -c %s "$LOG") bytes)"
echo "log test: $pass passed, $fail failed (logs: $LOG, $OLD, $WORK/stderr.log; first run's log $size1 bytes, the second's $size2)"
[ $fail = 0 ]
