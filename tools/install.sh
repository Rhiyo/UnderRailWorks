#!/usr/bin/env bash
# Developer tool (not shipped): copies this build into a game folder the way a player installs Works, by copying files
# (docs/internal/install-method.md), and the released mods into its Mods folder. The launcher builds the patched game
# at the next start (the build changed UnderRailWorks.Patching.dll or UnderRailWorks.dll, so the cache's stamp differs).
# Everything of the developer's stays: the build has no config\, logs or cache, and the files are copied over the
# installed ones (never a folder replaced). The works-install skill says when and where.
#   tools/install.sh [game folder]      default: GAME (tools/env.sh, .env)
# ./build.sh install builds and then runs this for GAME.
set -euo pipefail
HERE="$(cd "$(dirname "$0")/.." && pwd)"
. "$HERE/tools/env.sh"     # GAME
TO="${1:-$GAME}"
DIST="$HERE/dist/UnderRailWorks"
[ -f "$DIST/UnderRailWorks/UnderRailWorks.dll" ] || { echo "install.sh: no build in $DIST: run ./build.sh first" >&2; exit 1; }
[ -f "$TO/underrail.exe" ] || { echo "install.sh: no underrail.exe in $TO" >&2; exit 1; }
# Not while a game runs (any game: Works' files in use, and a test run may be using this copy). The process names are
# cut to 15 characters: underrail.exe, UnderRailLaunch.
if pgrep -i '^underrail' >/dev/null; then echo "install.sh: UnderRail is running: close it first (pgrep -ai '^underrail')" >&2; exit 1; fi
# What earlier dev builds shipped and this one doesn't (the patcher program, the Linux patcher): removed, so the folder
# looks like a fresh install.
rm -rf "$TO/UnderRailWorks/UnderRailWorks-Patcher.exe" "$TO/UnderRailWorks/underrailworks-patcher" "$TO/UnderRailWorks/linux"
cp -r "$DIST"/. "$TO/"
mkdir -p "$TO/Mods"; cp -r "$HERE/dist/mods"/. "$TO/Mods/"
cmp -s "$DIST/UnderRailWorks/UnderRailWorks.dll" "$TO/UnderRailWorks/UnderRailWorks.dll" || { echo "install.sh: UnderRailWorks.dll in $TO differs from the build's after copying" >&2; exit 1; }
echo "Installed UnderRailWorks $(cat "$DIST/UnderRailWorks/version.txt") into $TO (the patched game is built at the next start); mods: $(cd "$HERE/dist/mods" && echo *)"
