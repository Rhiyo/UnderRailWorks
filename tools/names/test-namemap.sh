#!/bin/bash
# Tests NameMap: makes the game's map, scrambles a copy of the game (every scrambled name replaced at random, as a new
# build would), carries the map to it and checks every carried name against the scrambler's record, alias rows too
# (a type and a field given a second name: kept, right below the first).
# Usage: tools/names/test-namemap.sh [seed...]
set -e
HERE="$(cd "$(dirname "$0")/../.." && pwd)"
. "$HERE/tools/env.sh"     # CECIL, GAME (tools/env.sh: the repo's .env, else the defaults)
# The stock exe: underrail.exe (Works never changes it); an older install (UnderRailFixes 1.x, Works before it left the exe alone)
# kept the original as underrail.exe.backup.
G=$GAME; EXE=$G/underrail.exe; [ -f "$EXE.backup" ] && EXE=$EXE.backup
EXE=${GAME_EXE:-$EXE}
T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
export MONO_PATH="$(dirname "$CECIL")"
mcs -nologo -out:"$T/Remap.exe" -r:"$CECIL" "$HERE/tools/names/Remap.cs" "$HERE/tools/names/GameMap.cs" "$HERE/tools/names/NameMap.cs" -main:Remap 2>&1 | grep -v warning || true
mono "$T/Remap.exe" --map "$EXE" test "$T/a.tsv" >/dev/null
# Alias rows (a better name added below a published one, tools/names/README.md): one for the first type that has a
# field, one for that field. Carrying must keep both, right below their first rows, pointing at the same things.
awk -F'\t' -v OFS='\t' '!done && $1=="type" { t=$0; tn=$2; ts=$4; print; next }
  !done && $1=="field" && $2==tn { print "type","ZzAliasType","",ts,"","alias","first"; print; print $1,$2,"ZzAliasField",$4,$5,"alias","first"; done=1; next }
  { print }' "$T/a.tsv" > "$T/a2.tsv" && mv "$T/a2.tsv" "$T/a.tsv"
grep -c "ZzAlias" "$T/a.tsv" | grep -qx 2 || { echo "couldn't add the alias rows"; exit 1; }
fail=0
for seed in ${@:-1 2}; do
  mono "$T/Remap.exe" --scramble "$EXE" "$T/s.exe" "$seed"
  mono "$T/Remap.exe" --map "$T/s.exe" test "$T/b.tsv" --from "$EXE" "$T/a.tsv" >/dev/null
  echo "seed $seed: $(mono "$T/Remap.exe" --check-map "$EXE" "$T/a.tsv" "$T/s.exe" "$T/b.tsv" "$T/s.exe.truth" | head -16)" || fail=1
  # The alias rows carried, each right below its thing's first row.
  if grep -B1 -P "^type\tZzAliasType\t" "$T/b.tsv" | head -1 | grep -qP "^type\t[^\t]+\t\t[^\t]+\t\t[^\t]*\tcarried$" \
     && grep -B1 -P "^field\t[^\t]+\tZzAliasField\t" "$T/b.tsv" | head -1 | grep -qP "^field\t"; then echo "seed $seed: alias rows carried, below their first rows"
  else echo "seed $seed: FAIL: alias rows not carried as second rows"; grep -n "ZzAlias" "$T/b.tsv"; fail=1; fi
done
exit $fail
