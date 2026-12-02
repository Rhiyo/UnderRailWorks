# gamecopy.sh <folder>: a game copy for test runs (sourced by smoke.sh and coop.sh): the player's original exe and
# DLLs (not ReShade or other injected DLLs: the run tests Works, not the player's overlays), data linked, then this build
# (dist/) installed with the released mods (dist/mods) and WorksTest (the test commands). Log=debug.
# The mods are the player's set (what the released mods are tested with), not every mod we have: an example mod in a
# co-op run changes what both games do and hides or makes issues players never see.
#   EXTRA_MODS="Grudges FairTrade"   a few more from build/Mods (a test about those mods)
#   MODSET=all                       every example mod and the loader's test mods too (smoke.sh, drawing.sh)
#   MODSET=examples                  every folder in examples/ (all of them, as built into build/Mods; examples.sh)
# stockcopy <folder>: the stock game's own files from $GAME into <folder> (made if missing): the original underrail.exe
# (the .backup when the Steam copy's exe isn't it) and the game's DLLs as it ships them (sfmlnet-*.dll from their
# .backup), not data\. Left out: everything of Works' that may sit in the Steam folder (the start files: with the
# stand-in mscoree.dll every .NET program in the copy fails under Wine, "mscorlib.dll was not found"; files of an older
# loose install or of UnderRailFixes 1.x) and the player's graphics injectors (ReShade's dxgi.dll, ...): the copy is the
# game as it ships. Used by gamecopy, tools/check-release.sh and tools/savecheck/check-saves.sh.
. "$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/env.sh"     # GAME, REAL_PFX (tools/env.sh: the repo's .env, else the defaults)
stockcopy() {
    local dir="$1" f
    local orig="$GAME/underrail.exe"; [ -f "$GAME/underrail.exe.backup" ] && orig="$GAME/underrail.exe.backup"
    mkdir -p "$dir"; cp "$orig" "$dir/underrail.exe"
    for f in "$GAME"/*.dll; do
        case "$(basename "$f")" in
            mscoree.dll|UnderRailWorks*.dll|UnderRailLauncher.dll|UnderrailFix*.dll|0Harmony.dll|Mono.Cecil.dll|FNA.dll|NVorbis.dll|System.Runtime.Serialization.Formatters.dll) ;;
            dxgi.dll|d3d9.dll|d3d11.dll|opengl32.dll|dinput8.dll|d3dcompiler_47.dll) ;;
            *) cp "$f" "$dir/";;
        esac
    done
    for f in "$GAME"/sfmlnet-*.dll.backup; do [ -f "$f" ] && cp "$f" "$dir/$(basename "$f" .backup)"; done
    return 0
}
gamecopy() {
    local dir="$1"
    rm -rf "$dir"; stockcopy "$dir"
    ln -s "$GAME/data" "$dir/data"
    cp -r "$DIST"/. "$dir/"
    # NOPATCHER=1: installed as a player does, by copying the files only (the launcher makes the patched game at the
    # first start); otherwise the patcher makes it now (the same result, faster test starts).
    [ "${NOPATCHER:-0}" = 1 ] || "$dir/UnderRailWorks/underrailworks-patcher" "$dir" >/dev/null || { echo "patcher failed in $dir" >&2; return 1; }
    mkdir -p "$dir/Mods"; cp -r "$DIST/../mods"/. "$dir/Mods/"
    local extra="WorksTest ${EXTRA_MODS:-}"
    [ "${MODSET:-}" = all ] && extra="$extra $(cat "$MODS/../example-mods.txt") HalfBroken NeedsNewer OldButFine GoneOverride NeedsGoneCode HarmonyOnly HelloWorks GameText GameTextUser"
    [ "${MODSET:-}" = examples ] && extra="$extra $(cd "$MODS/../../examples" && for d in */; do [ -f "$d/mod.json" ] && echo "${d%/}"; done)"
    for f in $extra; do rm -rf "$dir/Mods/$f"; cp -r "$MODS/$f" "$dir/Mods/"; done
    mkdir -p "$dir/UnderRailWorks/config"; printf '[UnderRailWorks]\nSettingsVersion=4\nLog=debug\n' > "$dir/UnderRailWorks/config/UnderRailWorks.ini"
}
# closenotice LOG [seconds]: the Mods notice (ModProblems) closed, for a script that clicks on the main menu. Test runs
# bring it up at every start (WorksTest's content packs make mistakes on purpose; other test mods add problems), and as
# a modal box it takes the first click or key. Waits up to SECONDS (default 30) for it, presses Escape (its OK) and
# waits for "mods: the notice closed". Nothing when no notice came; false when it didn't close. Needs SKILL.
closenotice() {
    local log=$1 n=0
    until grep -q "mods: told the player: " "$log" 2>/dev/null || [ $n -ge "${2:-30}" ]; do sleep 1; n=$((n+1)); done
    grep -q "mods: told the player: " "$log" 2>/dev/null || return 0
    sleep 1; timeout 30 "$SKILL/inp.sh" focus key 0x1B >/dev/null 2>&1
    n=0; until grep -q "mods: the notice closed" "$log" 2>/dev/null || [ $n -ge 10 ]; do sleep 1; n=$((n+1)); done
    grep -q "mods: the notice closed" "$log" 2>/dev/null || { echo "closenotice: the Mods notice didn't close" >&2; return 1; }
    sleep 1
}
win() { echo "Z:$(echo "$1" | tr / '\\')"; }

# coophost RUN: the host copy ($HOST, started with h(), whose run name is RUN) at its main menu with the player's save
# $SAVE made a co-op save holding the exported character "Mira" (coopsave.py, as Co-op records one), and hosting it on
# $PORT (coop.hostsave). Mira's export (wt.clone, a first run of the host copy) is kept in $CACHE_PREP and reused while
# the player's save and WorksTest are the same: that first run and its stop were ~45 s of every co-op test.
CACHE_PREP="${CACHE_PREP:-$CACHE/prepared}"
coophost() {
    local run=$1 hl="$HOST/UnderRailWorks/UnderRailWorks.log" ha="$HOST/Mods/WorksTest/autorun.txt"
    local player="$REAL_PFX/pfx/drive_c/users/steamuser/Documents/My Games/Underrail/Saves/$SAVE"
    local key; key=$( { find "$player" -type f -printf '%P %s %T@\n' 2>/dev/null | sort; md5sum "$MODS/WorksTest/WorksTest.dll" 2>/dev/null; } | md5sum | cut -c1-16)
    local kept="$CACHE_PREP/$SAVE-$key.char"
    if [ -s "$kept" ]; then
        cp "$kept" "$HOST/Mods/WorksTest/clone.char"
    else
        printf 'wait 8\nwt.load %s\n' "$SAVE" > "$HOST/Mods/WorksTest/menurun.txt"
        printf 'wait 3\nwt.clone\nwait 2\nwt.unclone\n' > "$ha"
        h timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1; waitfor "$hl" "unclone" 90; sleep 2
        h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
        [ -s "$HOST/Mods/WorksTest/clone.char" ] && { mkdir -p "$CACHE_PREP"; rm -f "$CACHE_PREP/$SAVE-"*.char; cp "$HOST/Mods/WorksTest/clone.char" "$kept"; }
        : > "$ha"
    fi
    # The save is in the run's prefix once launch.sh returns (it copies it before starting the game): made a co-op
    # save there and then, the lobby asked for straight after (the menu reads menurun.txt when it gets there).
    printf 'wait 8\n' > "$HOST/Mods/WorksTest/menurun.txt"
    h timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
    python3 "$HERE/coopsave.py" "$CACHE/runs/$run/prefix/pfx/drive_c/users/steamuser/Documents/My Games/Underrail/Saves/$SAVE" Mira "$HOST/Mods/WorksTest/clone.char" >/dev/null
    printf 'wait 8\ncoop.hostsave %s %s\n' "$SAVE" "$PORT" > "$HOST/Mods/WorksTest/menurun.txt"
}
