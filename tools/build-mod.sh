#!/usr/bin/env bash
# Builds one mod the way build.sh builds every mod (tools/modbuild.sh), against the built Works in dist/.
#   tools/build-mod.sh <mod folder> [--zip] [--out <dir>]
# <mod folder>: an examples/ or mods/ folder, or any folder with a mod.json (and *.cs files; none = a content pack,
# copied). Output <dir>/<id>/ (the folder that goes into the game's Mods folder; default dir: build/mod-out) and with
# --zip also <dir>/<id>-<mod version>-works-<Works version>.zip, whose top folder is <id>/ (extract into Mods/).
# Needs a ./build.sh run first (it compiles against dist/UnderRailWorks/UnderRailWorks/UnderRailWorks.dll).
# Linux only (Mono's mcs). On Windows build a mod with the SDK template (sdk/template: `dotnet build`, docs/ModdingGuide.md).
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
. "$HERE/tools/env.sh"
die() { echo "build-mod: $*" >&2; exit 1; }
SRC=""; ZIP=0; OUT="$HERE/build/mod-out"
while [ $# -gt 0 ]; do
    case "$1" in
        --zip) ZIP=1;;
        --out) OUT="$(mkdir -p "${2:?--out needs a folder}" && cd "$2" && pwd)"; shift;;
        -*) die "unknown option $1";;
        *) [ -z "$SRC" ] || die "one mod folder at a time"; SRC="$1";;
    esac
    shift
done
[ -n "$SRC" ] || die "usage: tools/build-mod.sh <mod folder> [--zip] [--out <dir>]"
[ -f "$SRC/mod.json" ] || die "$SRC has no mod.json"
SRC="$(cd "$SRC" && pwd)"
FNA="$HERE/lib/fna/FNA.dll"; HARMONY="$HERE/build/harmony/lib/net452/0Harmony.dll"; WORKS="$HERE/dist/UnderRailWorks/UnderRailWorks/UnderRailWorks.dll"
GAMEREF="$HERE/build/ref/underrail.exe"     # the game, for the mods allowed it (GAME_MODS in tools/modbuild.sh: Co-op)
[ -f "$WORKS" ] && [ -f "$FNA" ] || die "no built Works: run ./build.sh first ($WORKS)"
command -v mcs >/dev/null || die "mcs (Mono) is needed; on Windows build with the SDK template instead (docs/ModdingGuide.md)"
json() { grep -oP "\"$1\"\\s*:\\s*\"\\K[^\"]+" "$SRC/mod.json" | head -1; }
ID="$(json id)"; [ -n "$ID" ] || die "$SRC/mod.json has no \"id\""
MODVER="$(json version)"; : "${MODVER:=0}"
. "$HERE/tools/modbuild.sh"
rm -rf "$OUT/$ID"
mod "$ID" "$OUT" "$SRC"
echo "built $OUT/$ID"
if [ "$ZIP" = 1 ]; then
    WV="$(grep -oP 'const string Value = "\K[^"+]+' "$HERE/build/gen/BuildVersion.cs")"
    Z="$OUT/$ID-$MODVER-works-$WV.zip"; rm -f "$Z"
    (cd "$OUT" && zip -qr -y "$Z" "$ID")
    echo "zip $Z"
fi
