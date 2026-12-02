# Machine paths for every script in the repo (sourced, bash). Each script sources this file by its path relative to the
# script, so calling a script by absolute path works from anywhere.
#   1. <repo>/.env, if there is one (gitignored, never committed; .env.example lists every variable): plain KEY=value
#      lines, '#' comments, optional quotes around the value, a leading ~/ or $HOME/${HOME} expanded. Nothing in it is
#      run as code. A variable already set (in the environment, or by the script before it sourced this) wins over .env.
#   2. Defaults for anything still unset: the Linux paths every script used before .env existed.
# Variables only get values here, they aren't exported: a script that starts another script passes nothing it didn't
# before (the other script sources this file itself).
if [ -z "${_WORKS_ENV_DONE:-}" ]; then
    _WORKS_ENV_DONE=1
    WORKS_REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
    if [ -f "$WORKS_REPO/.env" ]; then
        while IFS= read -r _line || [ -n "$_line" ]; do
            _line="${_line%$'\r'}"
            [[ "$_line" =~ ^[[:space:]]*(#|$) ]] && continue
            if [[ ! "$_line" =~ ^[[:space:]]*(export[[:space:]]+)?([A-Za-z_][A-Za-z0-9_]*)=(.*)$ ]]; then
                echo "env.sh: $WORKS_REPO/.env: not KEY=value, ignored: $_line" >&2; continue
            fi
            _key="${BASH_REMATCH[2]}"; _val="${BASH_REMATCH[3]}"
            _val="${_val%"${_val##*[![:space:]]}"}"     # trailing spaces
            if [[ "$_val" =~ ^\"(.*)\"$ || "$_val" =~ ^\'(.*)\'$ ]]; then _val="${BASH_REMATCH[1]}"; fi
            case "$_val" in "~/"*) _val="$HOME/${_val#\~/}";; esac
            _val="${_val//\$\{HOME\}/$HOME}"; _val="${_val//\$HOME/$HOME}"
            [ -n "${!_key+set}" ] || printf -v "$_key" '%s' "$_val"
        done < "$WORKS_REPO/.env"
        unset _line _key _val
    fi
    # Defaults (.env.example has a line for each).
    : "${STEAM:=$HOME/.local/share/Steam}"                       # the Steam folder
    : "${GAME:=$STEAM/steamapps/common/Underrail}"                # the game the build compiles against and tests copy
    : "${STEAM_GAME:=$GAME}"                                      # the same, as the run-underrail scripts name it
    : "${REAL_PFX:=$STEAM/steamapps/compatdata/250520}"           # the game's Proton prefix (the player's saves, config)
    : "${DOTNET:=$HOME/.dotnet10/dotnet}"                         # the .NET 10 SDK's dotnet
    : "${CECIL:=$WORKS_REPO/lib/cecil/Mono.Cecil.dll}"            # Mono.Cecil 0.11.1, the official NuGet build (build.sh fetches it)
    : "${CECIL_DIR:=$(dirname "$CECIL")}"
    : "${NETFX_API:=/usr/lib/mono/4.8-api}"                       # .NET Framework 4.8 reference assemblies (Mono's)
    : "${CACHE:=$HOME/.cache/underrail-test}"                    # run folders, prefixes and test caches of the test scripts
    : "${MSNET_PFX:=$CACHE/msnet-base}"                          # tools/smoketest/msnet.sh: the prefix with Microsoft's .NET + XNA
fi

# need_save: the in-game test scripts load a copy of one of the player's own saves, named by SAVE (a folder in the game
# prefix's Saves; only copied, never written). SAVE has no default: set it in .env or the environment. Stops the calling
# script with a message when it is unset or there is no such save.
need_save() {
    local dir="$REAL_PFX/pfx/drive_c/users/steamuser/Documents/My Games/Underrail/Saves"
    if [ -z "${SAVE:-}" ]; then
        echo "SAVE is not set: name a save of your own (a folder in $dir), e.g. SAVE=mysave in $WORKS_REPO/.env" >&2
        echo "(see .env.example; an early South Gate Station save suits the scripts)." >&2; exit 1
    fi
    [ -d "$dir/$SAVE" ] || { echo "SAVE=$SAVE: no such save in $dir (set SAVE in $WORKS_REPO/.env to one of your saves)." >&2; exit 1; }
}
