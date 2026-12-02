#!/usr/bin/env bash
# Test builds of every example mod, to hand to testers (release.sh runs it after its gate, for dev builds and releases):
#   tools/test-mods.sh <Works version> [--out <dir>]      default dir: dist/test-mods
# One zip per example (<id>-<mod version>-works-<version>.zip, top folder <id>/) and all-examples-works-<version>.zip
# with every example, each with a README.txt saying it is a test build, not a release. Built by tools/build-mod.sh against
# the Works in dist/. Never uploaded or attached to a GitHub release: the folder is printed for you to hand out.
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
VERSION="${1:?usage: tools/test-mods.sh <Works version> [--out <dir>]}"; shift
OUT="$HERE/dist/test-mods"
[ "${1:-}" != --out ] || OUT="$2"
rm -rf "$OUT"; mkdir -p "$OUT"; OUT="$(cd "$OUT" && pwd)"
STAGE="$(mktemp -d)"; trap 'rm -rf "$STAGE"' EXIT
mkdir -p "$STAGE/all"
printf 'A test build for UnderRailWorks %s, not a release.\nExtract the zip into the game'"'"'s Mods folder (UnderRail\\Mods), keeping the folder it contains.\nIt needs UnderRailWorks %s or the matching dev build.\n' "$VERSION" "$VERSION" > "$STAGE/README.txt"
n=0
for d in "$HERE"/examples/*/; do
    [ -f "$d/mod.json" ] || continue
    "$HERE/tools/build-mod.sh" "$d" --out "$STAGE/built" >/dev/null
    id="$(basename "$d")"
    mv_ver="$(grep -oP '"version"\s*:\s*"\K[^"]+' "$d/mod.json" | head -1)"
    mkdir -p "$STAGE/one/$id"; cp -r "$STAGE/built/$id" "$STAGE/one/$id/"; cp "$STAGE/README.txt" "$STAGE/one/$id/"
    (cd "$STAGE/one/$id" && zip -qr -y "$OUT/$id-${mv_ver:-0}-works-$VERSION.zip" "$id" README.txt)
    cp -r "$STAGE/built/$id" "$STAGE/all/"; n=$((n + 1))
done
cp "$STAGE/README.txt" "$STAGE/all/"
(cd "$STAGE/all" && zip -qr -y "$OUT/all-examples-works-$VERSION.zip" .)
echo "test builds of $n examples (not a release, not uploaded): $OUT"
