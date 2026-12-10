# Sourced (bash) by build.sh and tools/build-mod.sh: the one definition of how a mod is built.
# Needs FNA (lib/fna/FNA.dll) and WORKS (the built UnderRailWorks.dll) set by the caller, HARMONY for mods using it, and
# GAMEREF (build.sh's reference copy of the game, build/ref/underrail.exe) for the mods in GAME_MODS.
# A mod: against FNA and Works only, never the game (a mod that uses Works' API can't reach the game's scrambled names,
# which change between game versions; any it used would fail to compile here). The one exception, GAME_MODS: Co-op holds
# its multiplayer plumbing on the game's own code until a piece is promoted to Works (the owner's decision, Dec 11 2026;
# mods/Coop/NOTES.md), so it compiles against the game too. build.sh checks its game names exist in the game instead of
# checking it has none.
GAME_MODS=(Coop)
# mod <name> <into> <source dir or file>: <into>/<name>/ gets <name>.dll (compiled from the dir's *.cs; a folder with no
# code, a content pack, gets none) and everything else the mod ships.
mod() {
    local name="$1" into="$2" src="$3"
    mkdir -p "$into/$name"
    local cs=()
    if [ -d "$src" ]; then cs=("$src"/*.cs); [ -e "${cs[0]}" ] || cs=(); else cs=("$src"); fi
    if [ "${#cs[@]}" -gt 0 ]; then
        local ref=(-r:"$FNA" -r:"$WORKS" -r:System.Core.dll)
        if [[ " ${GAME_MODS[*]} " == *" $name "* ]]; then
            [ -f "${GAMEREF:-}" ] || { echo "modbuild: $name compiles against the game: no reference copy (${GAMEREF:-GAMEREF unset}; run ./build.sh first)" >&2; return 1; }
            ref+=(-r:"$GAMEREF")
        fi
        # A mod that patches with Harmony (HARMONY: its .NET Framework build, set by the caller) compiles against it too.
        if [ -n "${HARMONY:-}" ] && grep -ql 'HarmonyLib' "${cs[@]}"; then ref+=(-r:"$HARMONY"); fi
        mcs -nologo -optimize+ -target:library -out:"$into/$name/$name.dll" "${ref[@]}" "${cs[@]}"
    fi
    local dir="$src"; [ -d "$dir" ] || dir="$(dirname "$src")"
    # mod.json and everything else the mod ships (sounds, pictures, i18n/, content/...): all but the source.
    if [ -d "$src" ]; then (cd "$src" && find . -type f ! -name '*.cs' ! -name 'NOTES.md' ! -name 'TODO.md' -exec cp --parents {} "$into/$name/" \;); else cp "$dir/mod.json" "$into/$name/"; fi
}
