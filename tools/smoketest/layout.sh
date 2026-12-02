#!/usr/bin/env bash
# The install layout and the Steam helper:
#   1. An install by copying (no patcher run), with files of other programs beside the game (a 0Harmony.dll, a
#      LICENSE.txt) and a file a mod keeps in its own folder (Mods/<mod>/settings.ini): at the first start the launcher
#      builds the patched game into UnderRailWorks.cache and moves, renames or deletes nothing (there is no migration of
#      layouts from before 0.0.1); the mod's settings are its config/<id>.ini (the player's values there are what it
#      sees), its settings.ini is left alone.
#   2. The Steam/GOG helper answers (without Steam: IsRunningOnWine -> error EntryPointNotFoundException), once.
#   3. A helper that never answers: the game waits 3 s once, then goes on without it (no frozen game, no new helper
#      for every call). 4. A helper that ends at once: started once, not again for every call.
#   5. A helper that hangs mid-session (it answered as if signed in to Steam, then stopped reading and answering at the
#      first NetSend, ~350 KB, more than the pipe holds): the game waited 3 s once (the write is bounded too, not only
#      the read), logged it, went on without the helper, and kept running (later console lines ran).
# Usage: tools/smoketest/layout.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/layout}"
export TEST_GAME="$WORK/game" RUN=layout
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
EXTRA_MODS="Noisemaker"; . "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
NOPATCHER=1 gamecopy "$TEST_GAME" || exit 1
W="$TEST_GAME/UnderRailWorks"; LOG="$W/UnderRailWorks.log"; LLOG="$W/UnderRailLauncher.log"
pass=0; fail=0
ok()    { pass=$((pass+1)); }
bad()   { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$3" "$2" 2>/dev/null; then ok; else bad "$1 (expected: $3)"; fi; }
never() { if grep -qE "$3" "$2" 2>/dev/null; then bad "$1 (found: $3)"; else ok; fi; }
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }

# 1. A copied install with other programs' files beside the game and a settings.ini in a mod's folder. Copies, not links.
cp "$REPO/build/harmony/lib/net452/0Harmony.dll" "$TEST_GAME/0Harmony.dll"
echo "MIT License (another mod's)" > "$TEST_GAME/LICENSE.txt"
printf 'Radius=13\nSeconds=7\n' > "$TEST_GAME/Mods/Noisemaker/settings.ini"
mkdir -p "$W/config"; printf 'Radius=11\n' > "$W/config/Noisemaker.ini"
printf 'wait 8\nworks.config Noisemaker Radius\nworks.config Noisemaker Seconds\n' > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "Noisemaker.Seconds" 120; sleep 2
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
cmp -s "$TEST_GAME/0Harmony.dll" "$REPO/build/harmony/lib/net452/0Harmony.dll" && ok || bad "1: another program's 0Harmony.dll beside the game was touched"
grep -q "another mod" "$TEST_GAME/LICENSE.txt" 2>/dev/null && ok || bad "1: another program's LICENSE.txt beside the game was touched"
check "1: the patched game in UnderRailWorks"     "$LLOG" "patched the game into UnderRailWorks.cache"
never "1: the launcher moved or removed nothing"  "$LLOG" "moved .* into UnderRailWorks|removed the older install|kept .* in the game folder"
check "1: the mod's settings are its config file" "$LOG" "Noisemaker.Radius = 11"
never "1: ... not the settings.ini in its folder" "$LOG" "Noisemaker.Seconds = 7|settings moved from"
grep -q "^Radius=13" "$TEST_GAME/Mods/Noisemaker/settings.ini" 2>/dev/null && [ ! -e "$TEST_GAME/Mods/Noisemaker/settings.ini.moved" ] && ok || bad "1: the settings.ini in the mod's folder was moved or changed"
# 2. The helper, beside no stand-in, answered once.
check "2: the Steam helper answered"              "$LOG" "helper: IsRunningOnWine -> error EntryPointNotFoundException"
never "2: ... and wasn't started again"           "$LOG" "helper: started process .* \\(start 2\\)|no Steam/GOG helper"
cp "$LOG" "$WORK/first.log"; cp "$LLOG" "$WORK/first-launcher.log"

# 3 and 4: stand-in helpers (UnderrailSteamHost.exe replaced in this copy only).
mkdir -p "$WORK/helpers"
cat > "$WORK/helpers/Silent.cs" <<'CS'
// Reads commands and never answers (a helper that hangs).
static class Silent { static void Main() { while (System.Console.In.ReadLine() != null) { } } }
CS
cat > "$WORK/helpers/Quits.cs" <<'CS'
// Ends at once (a helper that can't start).
static class Quits { static int Main() { return 3; } }
CS
cat > "$WORK/helpers/Stalls.cs" <<'CS'
// Answers like a helper signed in to Steam (a lobby made at once) until the first NetSend; then it stops reading and
// answering (a helper that hangs mid-session, e.g. in a Steam call that never returns).
static class Stalls
{
    static void Main()
    {
        string line; bool host = false;
        while ((line = System.Console.In.ReadLine()) != null)
        {
            string c = line.Split(' ')[0], r = "0";
            if (c == "NetSend") System.Threading.Thread.Sleep(-1);
            if (c == "NetInfo") r = "steam 7 " + System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Tester"));
            if (c == "NetHost") { r = "1"; host = true; }
            if (c == "NetPoll") { r = host ? "hosted,42" : ""; host = false; }
            System.Console.Out.WriteLine(r); System.Console.Out.Flush();
        }
    }
}
CS
for h in Silent Quits Stalls; do mcs -nologo -platform:x86 -out:"$WORK/helpers/$h.exe" "$WORK/helpers/$h.cs" || { bad "$h helper didn't build"; }; done
cp "$W/UnderrailSteamHost.exe" "$WORK/helpers/real.exe"
helper_run() {
    local name=$1 until=${2:-music: opened}
    cp "$WORK/helpers/$name.exe" "$W/UnderrailSteamHost.exe"; rm -f "$LOG"
    timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
    waitfor "$LOG" "$until" 120; sleep 10
    timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
    cp "$LOG" "$WORK/$name.log"
}
helper_run Silent
check "3: a helper that hangs: the game waited once (15 s: a new helper's first answer), then went on" "$LOG" "helper: IsRunningOnWine got no reply in 15 s .*no Steam/GOG helper for the rest of this session"
check "3: ... and reached the main menu"          "$LOG" "music: opened"
[ "$(grep -c "helper: started process" "$LOG")" = 1 ] && ok || bad "3: the hanging helper was started more than once"
helper_run Quits
check "4: a helper that ends at once: said so"    "$LOG" "the helper ended .*without answering: no Steam/GOG helper for the rest of this session"
[ "$(grep -c "helper: started process" "$LOG")" = 1 ] && ok || bad "4: the helper that ends was started again ($(grep -c "helper: started process" "$LOG") times)"
check "4: ... and the game reached the main menu" "$LOG" "music: opened"
printf 'wait 8\nworks.online host 2\nwait 3\nworks.online big 600000\nwait 2\nworks.online info\nworks.mods\n' > "$TEST_GAME/Mods/WorksTest/menurun.txt"
helper_run Stalls "autorun: works.mods"
check "5: a helper that hangs mid-session: the lobby was made first" "$LOG" "online: hosting lobby 42"
check "5: ... the stuck NetSend was given up after 3 s"              "$LOG" "helper: NetSend got no reply in 3 s .*no Steam/GOG helper for the rest of this session"
check "5: ... the send failed instead of freezing the game"          "$LOG" "online test: not sent"
check "5: ... and the game went on (later console lines ran)"       "$LOG" "autorun: works.mods"
# The freeze was the 3 s wait, not more: the big send's console line to its answer.
t0=$(grep -m1 "autorun: works.online big" "$LOG" | cut -c1-12); t1=$(grep -m1 "online test: not sent" "$LOG" | cut -c1-12)
ms() { IFS=:. read -r h m s f <<< "$1"; echo $(( ((10#$h*60+10#$m)*60+10#$s)*1000 + 10#$f )); }
[ -n "$t0" ] && [ -n "$t1" ] && [ $(( $(ms "$t1") - $(ms "$t0") )) -lt 4500 ] && ok || bad "5: the game waited more than 4.5 s for the stuck helper ($t0 -> $t1)"
[ "$(grep -c "helper: started process" "$LOG")" = 1 ] && ok || bad "5: the stuck helper was started again"
cp "$WORK/helpers/real.exe" "$W/UnderrailSteamHost.exe"
echo "layout test: $pass passed, $fail failed (logs: $WORK/first.log, $WORK/first-launcher.log, $WORK/Silent.log, $WORK/Quits.log, $WORK/Stalls.log)"
[ $fail = 0 ]
