# gamecopy.sh <folder>: a game copy for test runs (sourced by smoke.sh and coop.sh): the player's original exe and
# DLLs (not ReShade or other injected DLLs: the run tests Works, not the player's overlays), data linked, then this build
# (dist/) installed with the released mods (dist/mods) and WorksTest (the test commands). Log=1.
# The mods are the player's set (what the released mods are tested with), not every mod we have: an example mod in a
# co-op run changes what both games do and hides or makes issues players never see.
#   EXTRA_MODS="Grudges FairTrade"   a few more from build/Mods (a test about those mods)
#   MODSET=all                       every example mod and the loader's test mods too (smoke.sh, drawing.sh)
gamecopy() {
    local dir="$1" f
    local orig="$GAME/underrail.exe"; [ -f "$GAME/underrail.exe.backup" ] && orig="$GAME/underrail.exe.backup"
    rm -rf "$dir"; mkdir -p "$dir"; cp "$orig" "$dir/underrail.exe"
    for f in "$GAME"/*.dll; do case "$(basename "$f")" in UnderrailFix*.dll|UnderRailWorks.dll|dxgi.dll|d3d9.dll|d3d11.dll|opengl32.dll|dinput8.dll|d3dcompiler_47.dll|UnderRailLauncher.dll|0Harmony.dll|System.Runtime.Serialization.Formatters.dll|Mono.Cecil.dll|FNA.dll|NVorbis.dll) ;; *) cp "$f" "$dir/";; esac; done
    for f in "$GAME"/sfmlnet-*.dll.backup; do [ -f "$f" ] && cp "$f" "$dir/$(basename "$f" .backup)"; done
    ln -s "$GAME/data" "$dir/data"
    cp -r "$DIST"/. "$dir/"
    "$dir/underrailworks-patcher" "$dir" >/dev/null || { echo "patcher failed in $dir" >&2; return 1; }
    mkdir -p "$dir/Mods"; cp -r "$DIST/../mods"/. "$dir/Mods/"
    local extra="WorksTest ${EXTRA_MODS:-}"
    [ "${MODSET:-}" = all ] && extra="$extra $(cat "$MODS/../example-mods.txt") HalfBroken NeedsNewer OldButFine GoneOverride HelloWorks GameText GameTextUser"
    for f in $extra; do rm -rf "$dir/Mods/$f"; cp -r "$MODS/$f" "$dir/Mods/"; done
    printf '[UnderRailWorks]\nSettingsVersion=3\nLog=1\n' > "$dir/UnderRailWorks.ini"
}
win() { echo "Z:$(echo "$1" | tr / '\\')"; }
