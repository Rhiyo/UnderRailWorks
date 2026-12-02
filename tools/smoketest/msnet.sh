#!/usr/bin/env bash
# What runs on Microsoft's .NET Framework on Windows, run on Microsoft's .NET Framework: a Wine prefix with Microsoft's
# own .NET Framework 4.8 and XNA 4.0 in place of Wine Mono (which is more lenient: it has members .NET Framework lacks,
# and Wine doesn't read underrail.exe.config at all). Linux only (Proton, gamescope, winetricks); it is the nearest
# thing to Windows this machine has, not Windows itself (what only a real Windows PC shows: docs/internal/portability.md).
#
#   msnet.sh --setup     builds the prefix once, into MSNET_PFX (about 2 GB, 6-15 minutes; needs winetricks and
#                        xvfb-run): a Proton prefix, its system-file symlinks replaced with copies (the .NET installer
#                        fails on them), winetricks dotnet48 and xna40, then the probe below. Nothing of the player's
#                        is used or touched.
#   msnet.sh [phase...]  the checks (default: all phases, in this order), each game start in a fresh copy of the prefix:
#     tools      the probe (Microsoft's CLR is the one running, XNA 4.0 is installed: every other check depends on it);
#                RefCheck on Microsoft's CLR against its real framework files (the Windows patcher, Mono.Cecil.dll,
#                UnderRailWorks.Start.dll, the Steam helper); the Windows patcher: install, re-run, --uninstall, the
#                patched game byte for byte the Linux patcher's; the Steam helper answering piped commands (never
#                InitSteam: no test connects to Steam)
#     stock      the stock game reaches its main menu on Microsoft's CLR and XNA (the prefix itself works)
#     works      Works through underrail.exe.config + UnderRailWorks.Start.dll, the stand-in mscoree.dll removed (as on
#                Windows): "started by UnderRailWorks.Start.dll", the Mods button, a new game made and saved
#                (works.newgame, works.accept, wt.save), that save loaded and saved again (wt.load), a key binding
#                changed with the game's own settings writer (works.saveconfig)
#     stockload  the saves and config.dat the works phase wrote: the stock game's loader on Microsoft's CLR
#                (tools/savecheck/StockCheck.cs: 0 failed), then the stock game in game: Resume Last Saved, F5 writes a
#                quicksave, the changed key (F11) opens the inventory
#     fallback   a game version Works can't patch (UNDERRAILWORKS_TEST_UNPATCHABLE=1): Start.dll lets the stock game
#                run on in the same process, on Microsoft's CLR, with nothing of Works' folder loaded
# No save of the player's is needed: the works phase makes its own. stockload needs the works phase's output
# ($WORK/written), from this run or an earlier one.
# Machine paths (tools/env.sh, .env): MSNET_PFX (the prefix; default ~/.cache/underrail-test/msnet-base), MSNET_PROTON
# (the `proton` script the prefix is made and run with; default PROTON, as the run-underrail scripts find it).
# Exit code: 0 passed, 1 a check failed, 3 no prefix (says how to make it).
# Usage: tools/smoketest/msnet.sh [--setup | phase...]   (after ./build.sh; 4 game starts, about 8 minutes)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, CECIL, NETFX_API, MSNET_PFX, MSNET_PROTON... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/msnet}"
# The run-underrail scripts with this prefix and Proton in place of the usual base prefix (common.sh reads these).
export BASE_PFX="$MSNET_PFX" RUN=msnet
[ -n "${MSNET_PROTON:-}" ] && export PROTON="$MSNET_PROTON"
export TEST_GAME="$WORK/stock"
unset WITH_STEAM WITH_SOUND VISIBLE
. "$SKILL/common.sh" >/dev/null 2>&1
export PROTON
[ -x "$PROTON" ] || { echo "msnet.sh: Proton not found; set MSNET_PROTON (or PROTON) to its proton script" >&2; exit 1; }
PROTON_DIR="$(dirname "$PROTON")"
WINE="$PROTON_DIR/files/bin/wine"; WINESERVER="$PROTON_DIR/files/bin/wineserver"
[ -x "$WINE" ] || { echo "msnet.sh: no $WINE (MSNET_PROTON must be a Proton with files/bin/wine)" >&2; exit 1; }
# Console programs in a prefix, outside gamescope: no window can reach the desktop (xvfb-run, no Wayland), no Steam.
XVFB=(); command -v xvfb-run >/dev/null && XVFB=(xvfb-run -a)
wine_in() {     # wine_in <prefix folder (holding pfx)> <command...>: stdout and stderr, Wine's own noise dropped
    local pfx="$1"; shift
    env -u WAYLAND_DISPLAY -u SteamAppId -u SteamGameId WINEPREFIX="$pfx/pfx" WINEDEBUG=-all WINEDLLOVERRIDES="winemenubuilder.exe=d" \
        PATH="$PROTON_DIR/files/bin:$PATH" timeout "${WINE_TIMEOUT:-300}" nice -n 19 "${XVFB[@]}" "$WINE" "$@" 2>&1 | grep -v "lsfg\|radv\|ntsync\|fsync\|esync" | tr -d '\r'
    return "${PIPESTATUS[0]}"
}
# Ends the Wine server of a prefix and waits for it (no server running is fine: "|| true" also under --setup's set -e).
wine_stop() { WINEPREFIX="$1/pfx" timeout 60 "$WINESERVER" -k >/dev/null 2>&1 || true; WINEPREFIX="$1/pfx" timeout 60 "$WINESERVER" -w >/dev/null 2>&1 || true; }
win() { echo "Z:$(echo "$1" | tr / '\\')"; }
NETFX=(-nostdlib -r:"$NETFX_API/mscorlib.dll" -r:"$NETFX_API/System.dll" -r:"$NETFX_API/System.Core.dll")
# The probe: which runtime runs a .NET Framework program in the prefix, and whether XNA 4.0 is installed.
probe() {     # probe <prefix folder>: prints its lines; true when Microsoft's CLR runs it and XNA loads
    mkdir -p "$WORK"; mcs -nologo -platform:x86 "${NETFX[@]}" -out:"$WORK/Probe.exe" "$HERE/msnet/Probe.cs" || return 1
    wine_in "$1" "$(win "$WORK/Probe.exe")" > "$WORK/probe.txt"; local code=$?
    sed 's/^/   /' "$WORK/probe.txt"
    [ $code = 0 ] && grep -q "^clr: Microsoft" "$WORK/probe.txt" && [ "$(grep -c "^xna: ok" "$WORK/probe.txt")" = 3 ]
}

if [ "${1:-}" = --setup ]; then
    set -e
    command -v winetricks >/dev/null || { echo "msnet.sh --setup needs winetricks" >&2; exit 1; }
    [ ${#XVFB[@]} -gt 0 ] || { echo "msnet.sh --setup needs xvfb-run (the installers open windows)" >&2; exit 1; }
    [ ! -e "$MSNET_PFX" ] || { echo "msnet.sh --setup: $MSNET_PFX exists (delete it to build it again)" >&2; exit 1; }
    echo "== a new Proton prefix in $MSNET_PFX ($(basename "$PROTON_DIR"))"
    mkdir -p "$MSNET_PFX"
    env -u WAYLAND_DISPLAY STEAM_COMPAT_DATA_PATH="$MSNET_PFX" WINEDEBUG=-all timeout 600 "${XVFB[@]}" python3 "$PROTON" run cmd /c exit >"$MSNET_PFX.setup.log" 2>&1 || true
    [ -f "$MSNET_PFX/pfx/system.reg" ] || { echo "Proton made no prefix (log: $MSNET_PFX.setup.log)" >&2; exit 1; }
    wine_stop "$MSNET_PFX"
    echo "== its system-file symlinks replaced with copies"
    # Proton links the prefix's Windows files to its own; the .NET installer replaces some and fails on the links
    # ("FDICopy failed").
    n=0
    while IFS= read -r -d '' l; do
        t="$(readlink -f "$l")"; [ -f "$t" ] || continue
        cp --remove-destination "$t" "$l"; n=$((n+1))
    done < <(find "$MSNET_PFX/pfx/drive_c/windows" -type l -print0)
    echo "   $n files"
    tricks() {
        env -u WAYLAND_DISPLAY -u SteamAppId -u SteamGameId WINEPREFIX="$MSNET_PFX/pfx" WINE="$WINE" WINESERVER="$WINESERVER" WINEDEBUG=-all \
            PATH="$PROTON_DIR/files/bin:$PATH" nice -n 19 "${XVFB[@]}" winetricks -q "$@" >>"$MSNET_PFX.setup.log" 2>&1
    }
    echo "== winetricks dotnet48 (Microsoft's .NET Framework 4.8 in place of Wine Mono; several minutes)"
    tricks dotnet48 || { echo "winetricks dotnet48 failed (log: $MSNET_PFX.setup.log)" >&2; exit 1; }
    echo "== winetricks xna40 (Microsoft XNA 4.0)"
    tricks xna40 || { echo "winetricks xna40 failed (log: $MSNET_PFX.setup.log)" >&2; exit 1; }
    wine_stop "$MSNET_PFX"
    echo "== the probe"
    if probe "$MSNET_PFX"; then wine_stop "$MSNET_PFX"; echo "ready: $MSNET_PFX (Microsoft's CLR and XNA 4.0). Now: $HERE/msnet.sh"; exit 0; fi
    wine_stop "$MSNET_PFX"
    echo "the prefix doesn't run Microsoft's CLR with XNA 4.0 (above; log: $MSNET_PFX.setup.log): delete $MSNET_PFX and try again" >&2; exit 1
fi

if [ ! -d "$MSNET_PFX/pfx" ]; then
    echo "msnet.sh: no Microsoft .NET prefix at $MSNET_PFX." >&2
    echo "Make it once (about 2 GB, 6-15 minutes; needs winetricks and xvfb-run):  $HERE/msnet.sh --setup" >&2
    echo "(MSNET_PFX in .env puts it elsewhere; .env.example.)" >&2
    exit 3
fi
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
PHASES=("$@"); [ ${#PHASES[@]} -gt 0 ] || PHASES=(tools stock works stockload fallback)
for p in "${PHASES[@]}"; do case "$p" in tools|stock|works|stockload|fallback) ;; *) echo "msnet.sh: no phase '$p' (tools stock works stockload fallback, or --setup)" >&2; exit 1;; esac; done
. "$HERE/gamecopy.sh"
mkdir -p "$WORK"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }
bad() { fail=$((fail+1)); echo "FAIL: $1"; }
is() { if eval "$2"; then ok; else bad "$1"; fi; }     # is <what> <shell test>
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; grep -qE "$2" "$1" 2>/dev/null; }
md5() { md5sum "$1" 2>/dev/null | cut -d' ' -f1; }
shot() { "$SKILL/shot.sh" "$WORK/$1.png" >/dev/null 2>&1; }
# A picture of the game, not a black or one-colour screen: how many different colours it has.
colours() { python3 -I -c 'import sys; from PIL import Image; print(len(Image.open(sys.argv[1]).convert("RGB").getcolors(1 << 24)))' "$1" 2>/dev/null || echo 0; }
# The part of two pictures' pixels that differ inside a box (x0 y0 x1 y1), in percent.
differ() { python3 -I -c '
import sys
from PIL import Image, ImageChops
box = tuple(int(v) for v in sys.argv[3:7])
a = Image.open(sys.argv[1]).convert("RGB").crop(box); b = Image.open(sys.argv[2]).convert("RGB").crop(box)
d = ImageChops.difference(a, b).convert("L").point(lambda v: 255 if v > 24 else 0)
print(int(100 * d.histogram()[255] / (d.size[0] * d.size[1])))' "$@" 2>/dev/null || echo 0; }
# A process of this run on Microsoft's CLR (clr.dll from the prefix's .NET Framework folder mapped, no Mono).
on_ms_clr() { grep -q "Microsoft.NET/Framework/v4.0.30319/clr.dll" "/proc/$1/maps" 2>/dev/null && ! grep -qi "wine-mono\|libmono\|mono-2.0" "/proc/$1/maps" 2>/dev/null; }
has_xna() { grep -q "Microsoft.Xna.Framework.Graphics" "/proc/$1/maps" 2>/dev/null; }
no_steam() { grep -q "helper: InitSteam -> 1" "$1" 2>/dev/null && bad "the run connected to Steam ($1)" || ok; }
launch() { nice -n 19 timeout 150 "$SKILL/launch.sh" "$@" >"$WORK/launch.txt" 2>&1 || { bad "the game didn't start ($(tail -1 "$WORK/launch.txt"))"; return 1; }; }
stop() { timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; }
# The game copies: the stock game; the stock game with this build copied in as a player does (the launcher builds the
# patched game at the first start), the released mods and WorksTest, and no stand-in mscoree.dll: on Windows the game
# folder's mscoree.dll is never loaded, and here Wine would take it and skip underrail.exe.config.
stock_copy() { rm -rf "$1"; stockcopy "$1"; ln -s "$GAME/data" "$1/data"; }
works_copy() { NOPATCHER=1 gamecopy "$1" || return 1; rm -f "$1/mscoree.dll"; }
# The Linux patcher's patched game (what the Windows patcher's must equal; StockCheck compiles against it).
linux_copy() {
    [ -f "$WORK/linux/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe" ] && [ "$WORK/linux/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe" -nt "$DIST/UnderRailWorks/UnderRailWorks.dll" ] && return 0
    stock_copy "$WORK/linux"; cp -r "$DIST"/. "$WORK/linux/"
    "$WORK/linux/UnderRailWorks/underrailworks-patcher" "$WORK/linux" >/dev/null
}

phase_tools() {
    echo "== tools: a copy of the prefix for console programs"
    local P="$WORK/prefix"; wine_stop "$P"; rm -rf "$P"; cp -a "$MSNET_PFX" "$P"
    echo "== tools: the probe (Microsoft's CLR, XNA 4.0)"
    if probe "$P"; then ok; else bad "the prefix doesn't run Microsoft's CLR with XNA 4.0 (probe above): every other check would test Wine Mono. Delete $MSNET_PFX and run msnet.sh --setup"; wine_stop "$P"; return 1; fi

    echo "== tools: RefCheck on Microsoft's CLR, against its own framework files"
    rm -rf "$WORK/refcheck"; mkdir -p "$WORK/refcheck"; cp "$CECIL" "$WORK/refcheck/"
    mcs -nologo "${NETFX[@]}" -out:"$WORK/refcheck/RefCheck.exe" -r:"$CECIL" "$REPO/tools/refcheck/RefCheck.cs"
    wine_in "$P" "$(win "$WORK/refcheck/RefCheck.exe")" 'C:\windows\Microsoft.NET\Framework\v4.0.30319' "$(win "$DIST/UnderRailWorks/UnderRailWorks-Patcher.exe")" \
        "$(win "$DIST/UnderRailWorks/Mono.Cecil.dll")" "$(win "$DIST/UnderRailWorks.Start.dll")" "$(win "$DIST/UnderRailWorks/UnderrailSteamHost.exe")" > "$WORK/refcheck.txt"
    local code=$?; sed 's/^/   /' "$WORK/refcheck.txt"
    is "RefCheck: exit code $code, or not all four files checked with 0 missing ($WORK/refcheck.txt)" '[ $code = 0 ] && [ "$(grep -c "framework references, 0 missing" "$WORK/refcheck.txt")" = 4 ]'

    echo "== tools: the Windows patcher on Microsoft's CLR: install, re-run, --uninstall"
    linux_copy; local want; want="$(md5 "$WORK/linux/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe")"
    local Y="$WORK/patcher"; stock_copy "$Y"; cp -r "$DIST"/. "$Y/"; local stockmd5; stockmd5="$(md5 "$Y/underrail.exe")"
    local out="$WORK/patcher.txt"; : > "$out"
    patch() { (cd "$Y/UnderRailWorks" && wine_in "$P" UnderRailWorks-Patcher.exe "$@" </dev/null) >> "$out"; local c=$?; echo "exit $c" >> "$out"; return $c; }
    echo "-- install" >> "$out"; patch; is "the Windows patcher's install failed ($out)" '[ $? = 0 ]'
    is "the Windows patcher didn't say it installed ($out)" 'grep -q "^Installed UnderRailWorks " "$out"'
    is "the Windows and Linux patchers produce different games (md5 $(md5 "$Y/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe") / $want)" '[ -n "$want" ] && [ "$(md5 "$Y/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe")" = "$want" ]'
    echo "-- re-run" >> "$out"; patch; is "the Windows patcher's re-run failed ($out)" '[ $? = 0 ]'
    is "the re-run changed the patched game" '[ "$(md5 "$Y/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe")" = "$want" ]'
    is "the install changed underrail.exe" '[ "$(md5 "$Y/underrail.exe")" = "$stockmd5" ]'
    echo "-- uninstall" >> "$out"; patch --uninstall; is "the Windows patcher's --uninstall failed ($out)" '[ $? = 0 ]'
    # On Windows the running patcher can't delete itself or the Mono.Cecil.dll it has loaded: it says so, and they are
    # all that may be left.
    local left; left="$(cd "$Y" && find underrail.exe.config UnderRailWorks.Start.dll mscoree.dll UnderRailWorks -type f 2>/dev/null | grep -v -x "UnderRailWorks/UnderRailWorks-Patcher.exe\|UnderRailWorks/Mono.Cecil.dll" | head -5 | tr '\n' ' ')"
    is "--uninstall left files: $left" '[ -z "$left" ]'
    is "--uninstall: underrail.exe isn't the original" '[ "$(md5 "$Y/underrail.exe")" = "$stockmd5" ]'
    grep -v "^$" "$out" | cut -c1-160 | sed 's/^/   /'

    echo "== tools: the Steam helper on Microsoft's CLR (piped commands; never InitSteam)"
    local S="$WORK/helper"; stock_copy "$S"; rm -f "$S/steam_appid.txt"
    (cd "$S" && printf 'IsRunningOnWine\nIsOnSteamDeck\nNoSuchCommand\n' | wine_in "$P" "$(win "$DIST/UnderRailWorks/UnderrailSteamHost.exe")") > "$WORK/helper.txt"; code=$?
    sed 's/^/   /' "$WORK/helper.txt"
    is "the Steam helper: exit code $code, or not three answers ending with \"?\" ($WORK/helper.txt)" '[ $code = 0 ] && [ "$(wc -l < "$WORK/helper.txt")" = 3 ] && [ "$(sed -n 3p "$WORK/helper.txt")" = "?" ]'
    is "the Steam helper's first answer isn't one ($WORK/helper.txt)" 'sed -n 1p "$WORK/helper.txt" | grep -qE "^(0|1|error EntryPointNotFoundException)$"'
    wine_stop "$P"
}

phase_stock() {
    echo "== stock: the stock game's main menu on Microsoft's CLR and XNA"
    export TEST_GAME="$WORK/stock"; stock_copy "$TEST_GAME"
    launch 1280 720 || return 1
    sleep 40; local pid; pid=$(game_pid)
    is "the stock game isn't running after 40 s" '[ -n "$pid" ]'
    is "the stock game isn't on Microsoft's CLR (clr.dll not mapped, or Mono is)" 'on_ms_clr "${pid:-0}"'
    is "the stock game hasn't loaded Microsoft XNA" 'has_xna "${pid:-0}"'
    shot stock-menu; local c; c=$(colours "$WORK/stock-menu.png")
    is "the stock game's main menu isn't on screen ($c colours in $WORK/stock-menu.png)" '[ "$c" -gt 5000 ]'
    stop
}

phase_works() {
    echo "== works: Works through underrail.exe.config + UnderRailWorks.Start.dll (no stand-in mscoree.dll)"
    export TEST_GAME="$WORK/works"; works_copy "$TEST_GAME" || { bad "no game copy"; return 1; }
    local LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log" LL="$TEST_GAME/UnderRailWorks/UnderRailLauncher.log" WT="$TEST_GAME/Mods/WorksTest"
    local SAVES="$TEST_PFX/$GAME_DOCS/Saves" OUT="$WORK/written"; rm -rf "$OUT"; mkdir -p "$OUT"
    run() { printf '%s\n' "$@" > "$WT/autorun.txt"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 60; }
    zones() { grep -c "saves: zone loaded" "$LOG" 2>/dev/null || true; }
    printf 'wait 8\nworks.newgame\nwait 8\nworks.accept Msnet\n' > "$WT/menurun.txt"
    launch 1280 720 || return 1
    waitfor "$LL" "started by" 60
    is "the launcher wasn't started by UnderRailWorks.Start.dll ($(head -1 "$LL" 2>/dev/null))" 'grep -qE "UnderRailWorks [0-9][^ ]*, started by UnderRailWorks.Start.dll" "$LL"'
    local pid; pid=$(game_pid)
    is "underrail.exe (the start) isn't on Microsoft's CLR" 'on_ms_clr "${pid:-0}"'
    waitfor "$LOG" "mods: the main menu's button says" 120
    is "no Mods button on the main menu" 'grep -q "ui: hooks in place" "$LOG" && grep -q "mods: the main menu.s button says \"Mods" "$LOG"'
    waitfor "$LOG" "saves: zone loaded" 180; is "the new game didn't start (works.newgame, works.accept)" '[ "$(zones)" -ge 1 ]'
    sleep 6
    run 'wt.save msnet1'; sleep 4
    is "the new game wasn't saved ($(grep "wt.save msnet1 ->" "$LOG" | tail -1 | sed "s/.*-> //"))" 'grep -q "console: wt.save msnet1 -> saved: True" "$LOG" && [ -f "$SAVES/msnet1/global.dat" ]'
    # Back to the menu, that save loaded and saved again.
    run 'wt.tomenu'; sleep 12
    printf 'wt.load msnet1\n' > "$WT/menurun.txt"
    local n=0; until [ "$(zones)" -ge 2 ] || [ $n -ge 150 ]; do sleep 1; n=$((n+1)); done
    is "the save Works wrote didn't load in Works" '[ "$(zones)" -ge 2 ]'
    sleep 6
    run 'wt.save msnet2'; sleep 4
    is "the loaded game wasn't saved again" 'grep -q "console: wt.save msnet2 -> saved: True" "$LOG" && [ -f "$SAVES/msnet2/global.dat" ]'
    # config.dat with a key binding changed, written by the game's own writer (as Accept in its options).
    run 'works.saveconfig Inventory F11'; sleep 3
    is "config.dat wasn't written (works.saveconfig)" '[ -f "$TEST_PFX/$GAME_DOCS/config.dat" ]'
    shot works-ingame
    cp -r "$SAVES/msnet1" "$SAVES/msnet2" "$OUT/" 2>/dev/null; cp "$TEST_PFX/$GAME_DOCS/config.dat" "$OUT/" 2>/dev/null
    stop
    no_steam "$LOG"
    is "errors in UnderRailLauncher.log: $(grep -m1 -E "failed|couldn.t" "$LL" 2>/dev/null)" '! grep -qE "failed|couldn.t" "$LL"'
    is "the start file logged a problem: $(tail -1 "$TEST_GAME/UnderRailWorks/UnderRailWorks.start.log" 2>/dev/null)" '[ ! -s "$TEST_GAME/UnderRailWorks/UnderRailWorks.start.log" ]'
    cp "$LOG" "$WORK/works-UnderRailWorks.log" 2>/dev/null; cp "$LL" "$WORK/works-UnderRailLauncher.log" 2>/dev/null
}

phase_stockload() {
    echo "== stockload: the stock game's loader on Microsoft's CLR, on what Works wrote"
    local OUT="$WORK/written"
    [ -f "$OUT/msnet2/global.dat" ] && [ -f "$OUT/config.dat" ] || { bad "nothing in $OUT: the works phase must run first"; return 1; }
    local P="$WORK/prefix"; wine_stop "$P"; rm -rf "$P"; cp -a "$MSNET_PFX" "$P"
    local S="$WORK/stock"; stock_copy "$S"
    # StockCheck, compiled against the patched game (assembly "underrail": beside the stock exe it binds to that).
    linux_copy; rm -rf "$WORK/sc"; mkdir -p "$WORK/sc"
    cp "$WORK/linux/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe" "$WORK/linux/UnderRailWorks/FNA.dll" "$WORK/sc/"
    (cd "$WORK/sc" && mcs -nologo -platform:x86 -out:"$S/StockCheck.exe" -r:UnderRail.Game.exe "$REPO/tools/savecheck/StockCheck.cs") || { bad "StockCheck didn't compile"; return 1; }
    rm -f "$WORK/stockcheck.txt"
    (cd "$S" && wine_in "$P" StockCheck.exe "$(win "$WORK/stockcheck.txt")" "$(win "$OUT/msnet1")" "$(win "$OUT/msnet2")" "$(win "$OUT/config.dat")") > "$WORK/stockcheck-out.txt"
    wine_stop "$P"; rm -f "$S/StockCheck.exe"
    sed 's/^/   /' "$WORK/stockcheck.txt" 2>/dev/null
    is "StockCheck didn't run on Microsoft's CLR ($(head -1 "$WORK/stockcheck.txt" 2>/dev/null))" 'grep -q "^runtime: 4\.0\.30319" "$WORK/stockcheck.txt" && ! grep -q "^runtime: .*(Mono)" "$WORK/stockcheck.txt"'
    is "the stock loader failed on a file Works wrote ($WORK/stockcheck.txt)" 'grep -qE "^result: [1-9][0-9]* ok, 0 failed" "$WORK/stockcheck.txt"'
    python3 -I "$REPO/tools/savecheck/scan_names.py" "$OUT"/msnet1 "$OUT"/msnet2 "$OUT"/config.dat > "$WORK/names.txt" 2>&1 || bad "modern .NET names in a file Works wrote ($WORK/names.txt)"

    echo "== stockload: the stock game in game, with the save and config.dat Works wrote"
    # launch.sh copies config.dat and saves from REAL_PFX: a stand-in holding only what the works phase wrote.
    local F="$WORK/written-pfx"; rm -rf "$F"; mkdir -p "$F/$GAME_DOCS/Saves"
    cp "$OUT/config.dat" "$F/$GAME_DOCS/"; cp -r "$OUT/msnet2" "$F/$GAME_DOCS/Saves/"
    export TEST_GAME="$S"
    REAL_PFX="$F" launch --config --save msnet2 1280 720 || return 1
    sleep 40; local pid; pid=$(game_pid)
    is "the stock game isn't on Microsoft's CLR and XNA" 'on_ms_clr "${pid:-0}" && has_xna "${pid:-0}"'
    shot stockload-menu
    # Resume Last Saved: with the config.dat Works wrote the stock game runs at 1280x720; the button is at (960, 394).
    "$SKILL/inp.sh" focus move 955 390 sleep 300 click 960 394 >/dev/null 2>&1
    sleep 45; shot stockload-loaded
    local QS="$TEST_PFX/$GAME_DOCS/Saves/quicksave"
    "$SKILL/inp.sh" focus key 0x74 >/dev/null 2>&1          # F5: quicksave
    local n=0; until [ -f "$QS/global.dat" ] || [ $n -ge 30 ]; do sleep 1; n=$((n+1)); done
    is "the stock game didn't load the save Works wrote and quicksave (pictures: $WORK/stockload-*.png)" '[ -f "$QS/global.dat" ]'
    sleep 3; shot stockload-before
    "$SKILL/inp.sh" focus key 0x7A >/dev/null 2>&1; sleep 3  # F11: the inventory, by the binding Works wrote into config.dat
    shot stockload-f11
    local d; d=$(differ "$WORK/stockload-before.png" "$WORK/stockload-f11.png" 660 180 1240 600)
    # Measured: 53% of that box changes when the inventory opens (the rest is dark in both); a standing scene: 0-2%.
    is "F11 didn't open the inventory in the stock game: the key binding in config.dat ($d% of the window's area changed; $WORK/stockload-f11.png)" '[ "$d" -ge 25 ]'
    is "the stock game didn't keep running" 'game_pid >/dev/null'
    stop
}

phase_fallback() {
    echo "== fallback: a game version Works can't patch: the stock game in the same process, on Microsoft's CLR"
    export TEST_GAME="$WORK/fallback"; works_copy "$TEST_GAME" || { bad "no game copy"; return 1; }
    local LL="$TEST_GAME/UnderRailWorks/UnderRailLauncher.log"
    UNDERRAILWORKS_TEST_UNPATCHABLE=1 launch 1280 720 || return 1
    waitfor "$LL" "starting the stock game" 120
    is "the launcher didn't hand over to the stock game ($(tail -1 "$LL" 2>/dev/null))" 'grep -q "this game version can.t be patched: starting the stock game" "$LL"'
    is "the player wasn't told" 'grep -q "told the player: UnderRailWorks doesn.t support this version of UnderRail yet" "$LL"'
    sleep 40; local pid; pid=$(game_pid)
    is "underrail.exe isn't running (the stock game, in the process the start file ran in)" '[ -n "$pid" ]'
    is "the stock game isn't on Microsoft's CLR and XNA" 'on_ms_clr "${pid:-0}" && has_xna "${pid:-0}"'
    is "files of Works' folder are mapped in the stock game" '! grep -q "$TEST_GAME/UnderRailWorks/" "/proc/${pid:-0}/maps"'
    local launchers; launchers=$(for p in $(prefix_pids); do tr '\0' ' ' < /proc/$p/cmdline 2>/dev/null | grep -c "UnderRailLauncher.exe"; done | grep -c 1 || true)
    is "the launcher is still running beside the stock game" '[ "$launchers" = 0 ]'
    shot fallback-menu; local c; c=$(colours "$WORK/fallback-menu.png")
    is "the stock game's main menu isn't on screen ($c colours in $WORK/fallback-menu.png)" '[ "$c" -gt 5000 ]'
    is "Works ran (UnderRailWorks.log written)" '[ ! -s "$TEST_GAME/UnderRailWorks/UnderRailWorks.log" ]'
    stop
}

for p in "${PHASES[@]}"; do "phase_$p"; done
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
echo "msnet test (${PHASES[*]}): $pass passed, $fail failed (files: $WORK)"
[ "$fail" -eq 0 ]
