#!/bin/bash
# Tests NameMap: makes the game's map, scrambles a copy of the game (every scrambled name replaced at random, as a new
# build would), carries the map to it and checks every carried name against the scrambler's record.
# Usage: tools/names/test-namemap.sh [seed...]
set -e
HERE="$(cd "$(dirname "$0")/../.." && pwd)"
CECIL=${CECIL:-/usr/lib/mono/gac/Mono.Cecil/0.11.1.0__0738eb9f132ed756/Mono.Cecil.dll}
EXE=${GAME_EXE:-$HOME/.local/share/Steam/steamapps/common/Underrail/underrail.exe.backup}
T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
export MONO_PATH="$(dirname "$CECIL")"
mcs -nologo -out:"$T/Remap.exe" -r:"$CECIL" "$HERE/tools/names/Remap.cs" "$HERE/tools/names/GameMap.cs" "$HERE/tools/names/NameMap.cs" -main:Remap 2>&1 | grep -v warning || true
mono "$T/Remap.exe" --map "$EXE" test "$T/a.tsv" >/dev/null
fail=0
for seed in ${@:-1 2}; do
  mono "$T/Remap.exe" --scramble "$EXE" "$T/s.exe" "$seed"
  mono "$T/Remap.exe" --map "$T/s.exe" test "$T/b.tsv" --from "$EXE" "$T/a.tsv" >/dev/null
  echo "seed $seed: $(mono "$T/Remap.exe" --check-map "$EXE" "$T/a.tsv" "$T/s.exe" "$T/b.tsv" "$T/s.exe.truth" | head -16)" || fail=1
done
exit $fail
