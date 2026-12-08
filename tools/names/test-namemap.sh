#!/bin/bash
# Tests NameMap: makes the game's map, scrambles a copy of the game (every scrambled name replaced at random, as a new
# build would), carries the map to it and checks every carried name against the scrambler's record, alias rows too
# (a type and a field given a second name: kept, right below the first).
# Usage: tools/names/test-namemap.sh [seed...]
set -e
HERE="$(cd "$(dirname "$0")/../.." && pwd)"
. "$HERE/tools/env.sh"     # CECIL, GAME (tools/env.sh: the repo's .env, else the defaults)
# The stock exe: underrail.exe (Works never changes it).
G=$GAME; EXE=$G/underrail.exe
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
# A member that comes out unmatched (changed past matching, or removed) must never have its name given to another:
# the method with the highest M number of the first type with several gets a signature no method has, so it isn't
# carried. Its name must stay as a "gone" row (and stay so through a second carry), and the method itself, now new,
# must get a number past it.
read -r GT GM GS < <(awk -F'\t' '$1=="method" && $3 ~ /^M[0-9]+$/ { n=substr($3,2)+0; c[$2]++; if (n > max[$2]) { max[$2]=n; s[$2]=$4 } }
  END { for (t in c) if (c[t] >= 3) { print t, "M" max[t], s[t]; exit } }' "$T/a.tsv")
awk -F'\t' -v OFS='\t' -v t="$GT" -v m="$GM" '$1=="method" && $2==t && $3==m { $5="ZzNoSuch()" } { print }' "$T/a.tsv" > "$T/a2.tsv" && mv "$T/a2.tsv" "$T/a.tsv"
fail=0
for seed in ${@:-1 2}; do
  mono "$T/Remap.exe" --scramble "$EXE" "$T/s.exe" "$seed"
  mono "$T/Remap.exe" --map "$T/s.exe" test "$T/b.tsv" --from "$EXE" "$T/a.tsv" >/dev/null
  echo "seed $seed: $(mono "$T/Remap.exe" --check-map "$EXE" "$T/a.tsv" "$T/s.exe" "$T/b.tsv" "$T/s.exe.truth" | head -16)" || fail=1
  # The alias rows carried, each right below its thing's first row.
  if grep -B1 -P "^type\tZzAliasType\t" "$T/b.tsv" | head -1 | grep -qP "^type\t[^\t]+\t\t[^\t]+\t\t[^\t]*\tcarried$" \
     && grep -B1 -P "^field\t[^\t]+\tZzAliasField\t" "$T/b.tsv" | head -1 | grep -qP "^field\t"; then echo "seed $seed: alias rows carried, below their first rows"
  else echo "seed $seed: FAIL: alias rows not carried as second rows"; grep -n "ZzAlias" "$T/b.tsv"; fail=1; fi
  # The unmatched method: its old name retired (gone, no scrambled name), the method under a new number past it.
  next=$(awk -F'\t' -v t="$GT" '$1=="method" && $2==t && $7=="new" { print $3 }' "$T/b.tsv")
  if grep -qP "^method\t$GT\t$GM\t\tZzNoSuch\(\)\t\tgone$" "$T/b.tsv" && [ -n "$next" ] && [ "${next#M}" -gt "${GM#M}" ] \
     && ! awk -F'\t' -v t="$GT" -v m="$GM" '$1=="method" && $2==t && $3==m && $7!="gone"' "$T/b.tsv" | grep -q .; then
    # A second carry (the scrambled build to itself) keeps the retired row and the new name.
    mono "$T/Remap.exe" --map "$T/s.exe" test "$T/c.tsv" --from "$T/s.exe" "$T/b.tsv" >/dev/null
    if grep -qP "^method\t$GT\t$GM\t\tZzNoSuch\(\)\t\tgone$" "$T/c.tsv" && grep -qP "^method\t$GT\t$next\t[^\t]+\t.*\tcarried$" "$T/c.tsv"; then
      echo "seed $seed: $GT.$GM unmatched: retired (gone), the method is now $next; kept through a second carry"
    else echo "seed $seed: FAIL: the second carry lost $GT.$GM's retired row or $next"; fail=1; fi
  else echo "seed $seed: FAIL: $GT.$GM unmatched: not retired, or its name given again (new: $next)"; grep -P "^method\t$GT\t" "$T/b.tsv" | head; fail=1; fi
done
exit $fail
