#!/usr/bin/env bash
# Co-op items: a joiner (Mira) equips gear by dragging it onto her body, uses a health hypo from the inventory (the
# inventory stays open), drops a pistol on the ground (the host drops it where Mira stands; the bag reaches the joiner
# with the same id and its items), opens the bag and takes the pistol back; the host drops a knife: the joiner gets
# that bag with the knife in it. The bag the joiner emptied goes away on both once their loot window closes (#25: it
# stayed on the ground until the host opened and closed it). A change inside one of Mira's items on the host survives her next change of her own.
# Trigger tiles on the joiner's copy (Station Alpha's GuardedSGS region, crossed while Mira walks): the triggers' own
# bookkeeping runs there (Simulation.IsMirror's frozen world; before, the game logged "Trigger proxy ... was notified of
# an entity exiting ... not being tracked" each time she walked off one), the triggers themselves are refused.
#   tools/smoketest/coop-items.sh            (after ./build.sh; SHOTS=<folder>: screenshots of both games)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/coopitems}"; need_save; PORT=27678; OUT="${SHOTS:-}"; [ -n "$OUT" ] && mkdir -p "$OUT"
HOST="$WORK/host" JOIN="$WORK/join"
[ -d "$DIST/../mods/Coop" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
h() { TEST_GAME="$HOST" RUN=coopIh "$@"; }
j() { TEST_GAME="$JOIN" RUN=coopIj "$@"; }
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$HOST" || exit 1; gamecopy "$JOIN" || exit 1
HL="$HOST/UnderRailWorks/UnderRailWorks.log" JL="$JOIN/UnderRailWorks/UnderRailWorks.log"
HA="$HOST/Mods/WorksTest/autorun.txt" JA="$JOIN/Mods/WorksTest/autorun.txt"
coophost coopIh     # the host at its menu, hosting the save with Mira (gamecopy.sh)
printf 'wait 8\ncoop.join 127.0.0.1:%s tester\nwait 15\ncoop.pick 1\n' "$PORT" > "$JOIN/Mods/WorksTest/menurun.txt"
j timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1; waitfor "$HL" "tester will play Mira" 90; sleep 2
printf 'coop.start\n' > "$HOST/Mods/WorksTest/menurun.txt"; waitfor "$HL" "tester is in the world" 120; sleep 5
h "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1; j "$SKILL/inp.sh" focus move 640 300 >/dev/null 2>&1
shot() { h "$SKILL/shot.sh" "$OUT/$1-host.png" 50 >/dev/null; j "$SKILL/shot.sh" "$OUT/$1-join.png" 50 >/dev/null; }
shot() { [ -z "$OUT" ] && return; h "$SKILL/shot.sh" "$OUT/$1-host.png" 50 >/dev/null; j "$SKILL/shot.sh" "$OUT/$1-join.png" 50 >/dev/null; }
found() { printf 'works.findtext %s\n' "$1" > "$JA"; sleep 2; grep "works.findtext $1 ->" "$JL" | tail -1; }
drag() { local who=$1; shift; $who "$SKILL/inp.sh" focus ldown $1 $2 move $(( $1 - 3 )) $(( $2 + 3 )) move $(( ($1 + $3) / 2 )) $(( ($2 + $4) / 2 )) move $(( $3 + 5 )) $(( $4 + 5 )) move $3 $4 sleep 300 lup $3 $4 >/dev/null 2>&1; }
printf 'works.var wt_god true\nwt.goto 19 3\n' > "$HA"; sleep 4; printf 'wt.put Mira 17 3\n' > "$HA"; sleep 5
printf 'wt.giveto Mira armor\\jkktacticalvest 1\n' > "$HA"; sleep 2; printf 'wt.giveto Mira consumables\\medicine\\healthhypo 2\n' > "$HA"; sleep 2; printf 'wt.giveto Mira weapons\\beretta99 1\n' > "$HA"; sleep 4
j "$SKILL/inp.sh" focus key 0x49 >/dev/null 2>&1; sleep 3; shot 1-inv
# The bag's first row (1280x720): jacket 890, hypos 932, pistol 975 at y 255; the body slot 778,306, a weapon slot 720,410.
R0=$(grep -c 'placed (own sheet)' "$JL"); drag j 890 255 778 306; sleep 3; drag j 975 255 720 410; sleep 5; R1=$(grep -c 'placed (own sheet)' "$JL")
printf 'wt.bagof Mira\n' > "$HA"; sleep 2
j "$SKILL/inp.sh" focus move 932 255 sleep 300 rclick 932 255 >/dev/null 2>&1; sleep 6; INV=$(found Sort); shot 2-hypo
printf 'wt.bagof Mira\n' > "$HA"; printf 'wt.bag\n' > "$JA"; sleep 3
# The pistol back into the bag (unequip by dragging it from its slot), then onto the floor.
drag j 720 410 1000 400; sleep 5; printf 'wt.bag\n' > "$JA"; sleep 2
P=$(grep 'wt.bag ->' "$JL" | tail -1 | tr ',' '\n' | grep -n beretta | cut -d: -f1); PX=$(( 890 + 42 * (${P:-3} - 1) ))
drag j $PX 255 400 470; waitfor "$HL" "Mira dropped" 20; sleep 4; shot 3-drop
ID=$(grep -o 'Mira dropped .* ([0-9a-f]*)' "$HL" | tail -1 | grep -o '([0-9a-f]*)$' | tr -d '()')
printf 'wt.bagof Mira\nwt.boxcount %s\n' "$ID" > "$HA"; printf 'wt.bag\nwt.boxcount %s\n' "$ID" > "$JA"; sleep 3
j "$SKILL/inp.sh" focus key 0x49 >/dev/null 2>&1; sleep 1; printf 'coop.lootnear %s\n' "$ID" > "$JA"; sleep 8
xy=$(found "Take all" | grep -o ' at [0-9]* [0-9]*' | head -1 | sed 's/ at //')
[ -n "$xy" ] && j "$SKILL/inp.sh" focus move $xy sleep 300 click $xy >/dev/null 2>&1; waitfor "$HL" "Mira took .* from Stuff" 20; sleep 3; shot 4-back
printf 'wt.bagof Mira\n' > "$HA"; printf 'wt.bag\n' > "$JA"; sleep 3
# The bag is empty now: once the joiner's loot window has closed (Escape if Take all left it open) the host closes it
# too, and the game's own closing takes the empty bag away on the host and so on the joiner's copy (#25).
grep -q "Coop: Mira closed Stuff" "$HL" || { j "$SKILL/inp.sh" focus key 0x1B >/dev/null 2>&1; waitfor "$HL" "Coop: Mira closed Stuff" 10; }
waitfor "$JL" "mirror: .* gone \(as on the host\)" 10; sleep 1
printf 'wt.boxcount %s\n' "$ID" > "$HA"; printf 'wt.boxcount %s\n' "$ID" > "$JA"; sleep 3
# The host drops a knife: the joiner's copy gets that bag, with the knife.
printf 'wt.giveto asd weapons\\boningknife 1\n' > "$HA"; sleep 3
h "$SKILL/inp.sh" focus move 640 300 key 0x49 >/dev/null 2>&1; sleep 3; drag h 888 255 400 470; sleep 5; shot 5-hostdrop
printf 'wt.containers\n' > "$HA"; sleep 3
HB=$(grep 'WorksTest: containers:' "$HL" | tail -1 | tr ';' '\n' | grep 'Stuff (1) @19,3' | awk '{print $1}')
printf 'wt.boxcount %s\n' "${HB:-none}" > "$JA"; sleep 3
# A change inside one of Mira's items on the host (as a shot fired or wear): her next change of her own (the jacket off)
# must not bring the old item back. The host's copy goes to her first (her sheet made from it keeps the change).
printf 'wt.itemmark Mira 42\n' > "$HA"; sleep 9; printf 'wt.itemmarkof\n' > "$JA"; sleep 2
j "$SKILL/inp.sh" focus key 0x49 >/dev/null 2>&1; sleep 3; drag j 778 306 1100 450; sleep 9
printf 'wt.itemmarkof Mira\nwt.bagof Mira\n' > "$HA"; printf 'wt.itemmarkof\n' > "$JA"; sleep 3
# "Item acquired" lines: each player's own as the game's, the others' with who got them.
printf 'wt.giveto Mira consumables\\medicine\\bandage 1\n' > "$HA"; sleep 3; printf 'wt.giveto asd consumables\\medicine\\healthhypo 1\n' > "$HA"; sleep 4
# A stack split (Shift-click, the amount popup, Enter): made by the host, both bags the same after.
printf 'wt.giveto Mira consumables\\medicine\\healthhypo 4\n' > "$HA"; sleep 6; printf 'wt.bag\n' > "$JA"; sleep 2
P=$(grep 'wt.bag ->' "$JL" | tail -1 | sed 's/.*-> //' | tr ',' '\n' | grep -n healthHypo | head -1 | cut -d: -f1); SX=$(( 890 + 42 * (${P:-1} - 1) ))
printf 'works.findtext Sort\n' > "$JA"; sleep 2; grep 'works.findtext Sort ->' "$JL" | tail -1 | grep -q -- '-> [1-9]' || { j "$SKILL/inp.sh" focus move 640 300 key 0x49 >/dev/null 2>&1; sleep 3; }
j "$SKILL/inp.sh" focus move $SX 255 sleep 300 down 0xA0 sleep 200 click $SX 255 sleep 300 up 0xA0 sleep 800 key 0x0D >/dev/null 2>&1; sleep 6
printf 'wt.bagof Mira\n' > "$HA"; printf 'wt.bag\n' > "$JA"; sleep 3
# Crafting: the joiner's crafting window picks (WorksTest's Field Kit: 2 bandages and a flare -> a health hypo), the
# host crafts from Mira's bag; closing the window after brings nothing back (its slots held what the host used up).
j "$SKILL/inp.sh" focus key 0x49 >/dev/null 2>&1; sleep 1
printf 'wt.giveto Mira consumables\\medicine\\bandage 2\n' > "$HA"; sleep 2; printf 'wt.giveto Mira devices\\flare 1\n' > "$HA"; sleep 6
printf 'wt.bagof Mira\n' > "$HA"; sleep 2
# The recipe's row found by its name (WorksTest's other Medicine recipes come before it in the list).
j "$SKILL/inp.sh" focus move 640 300 key 0x47 >/dev/null 2>&1; sleep 2
KIT=$(found "Works Field Kit" | grep -o ' at [0-9]* [0-9]*' | head -1 | sed 's/ at //'); KIT=${KIT:-145 234}
j "$SKILL/inp.sh" focus move $KIT sleep 300 click $KIT sleep 800 move 118 455 sleep 300 click 118 455 sleep 800 move 168 455 sleep 300 click 168 455 sleep 800 move 369 629 sleep 300 click 369 629 >/dev/null 2>&1; sleep 6
j "$SKILL/inp.sh" focus key 0x47 >/dev/null 2>&1; sleep 8
printf 'wt.bagof Mira\n' > "$HA"; printf 'wt.bag\n' > "$JA"; sleep 3
# Players' status effects reach the joiner too (their own and the host's).
printf 'wt.fx Mira dazed\n' > "$HA"; sleep 2; printf 'wt.fx asd crippled\n' > "$HA"; sleep 5
printf 'wt.fx Mira\n' > "$JA"; sleep 2; printf 'wt.fx asd\n' > "$JA"; sleep 2
j timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1; h timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$3" "$2"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $3)"; fi; }
never() { if grep -qE "$3" "$2"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$3" "$2" | cut -c1-160))"; else pass=$((pass+1)); fi; }
is() { if echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-160))"; fi; }
isnt() { if [ -n "$2" ] && ! echo "$2" | grep -qE -- "$3"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (got: $(echo "$2" | cut -c1-160))"; fi; }
nth() { grep "$2" "$1" | sed -n "${3}p"; }
check "the joiner got the world"                    "$HL" "Coop: tester is in the world"
is    "equipping: the host's Mira wears the jacket and holds the pistol" "$(nth "$HL" 'bagof Mira:' 1)" "Armor=jkkTacticalVest.*PrimaryWeapon=wep.beretta99"
if [ "$R0" = "$R1" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: equipping didn't rebuild the joiner's character (its items set in place): $R0 -> $R1 rebuilds"; fi
check "... the host made both moves"               "$HL" "Coop: Mira: move bag:wep.beretta99[^ ]* -> slot:[0-9]+: done"
check "the hypo is used on the host"                "$HL" "used Health Hypo by Mira on Mira"
is    "... one hypo left there"                     "$(nth "$HL" 'bagof Mira:' 2)" "healthHypo x1([^0-9]|$)"
is    "... and on the joiner"                       "$(nth "$JL" 'wt.bag ->' 1)" "healthHypo x1([^0-9]|$)"
is    "the inventory is still open after using it"  "$INV" "-> [1-9]"
check "the joiner's drop is done on the host"       "$HL" "Coop: Mira dropped Bieretta 99"
is    "... the pistol is in the host's bag on the ground" "$(grep "wt.boxcount $ID ->" "$HL" | head -1)" "items 1"
is    "... and in the joiner's copy of it (same id)" "$(grep "wt.boxcount $ID ->" "$JL" | head -1)" "items 1"
isnt  "... it left Mira's bag on the joiner"        "$(grep 'wt.bag ->' "$JL" | sed -n 3p)" "beretta"
check "the joiner takes it back from the bag"       "$HL" "Coop: Mira took Bieretta 99 from Stuff"
is    "... Mira has it on the host"                 "$(grep 'bagof Mira:' "$HL" | tail -1)" "beretta99"
is    "... and on the joiner"                       "$(grep 'wt.bag ->' "$JL" | tail -1)" "beretta99"
check "the joiner's loot window closed on the host too" "$HL" "Coop: Mira closed Stuff.*\(a bag on the ground, 0 items\)"
is    "... the emptied bag is gone on the host"     "$(grep "wt.boxcount $ID ->" "$HL" | tail -1)" "-> none"
is    "... and on the joiner's copy"                "$(grep "wt.boxcount $ID ->" "$JL" | tail -1)" "-> none"
is    "the host's drop reaches the joiner with the knife" "$(grep 'wt.boxcount .* ->' "$JL" | tail -1)" "items 1"
is    "a change inside an item on the host reaches the joiner" "$(grep 'wt.itemmarkof ->' "$JL" | sed -n 1p)" "mark .* 42"
is    "... the joiner's next change (jacket off) is taken" "$(grep 'bagof Mira:' "$HL" | tail -1)" "jkkTacticalVest"
is    "... and keeps the host's change (nothing comes back)" "$(grep 'wt.itemmarkof Mira ->' "$HL" | tail -1)" "mark .* 42"
check "the host sees Mira's item, with her name"   "$HL" "Coop: feed line: Item acquired by Mira: Field Bandage"
check "the joiner sees their own item as theirs"   "$JL" "Coop: feed line: Item acquired: Field Bandage"
check "... and the host's with the host's name"   "$JL" "Coop: feed line: Item acquired by asd: Health Hypo"
never "gear changes aren't shown as items acquired" "$HL" "feed line: Item acquired by Mira: Shirt"
check "a joiner's split is made by the host"       "$HL" "Coop: Mira: split bag:med.healthHypo[^ ]* \\([0-9]+\\): done"
hs=$(grep 'bagof Mira:' "$HL" | tail -1 | grep -o 'med.healthHypo x[0-9]*' | sort | tr '\n' ' '); js=$(grep 'wt.bag ->' "$JL" | tail -1 | grep -o 'med.healthHypo x[0-9]*' | sort | tr '\n' ' ')
if [ -n "$hs" ] && [ "$hs" = "$js" ] && [ "$(echo $hs | wc -w)" -ge 2 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: ... both bags have the two stacks (host: $hs | joiner: $js)"; fi
check "a joiner's craft is made by the host"        "$HL" "Coop: Mira: craft works_workstest_fieldkit: done"
c=$(grep 'bagof Mira:' "$HL" | tail -1); isnt "... the flare was used up"                "$c" "flare"
hb=$(grep 'bagof Mira:' "$HL" | tail -1 | tr -d '\r' | sed 's/.*bag //' | tr ',' '\n' | sed 's/^ *//' | sort | tr '\n' ' '); jb=$(grep 'wt.bag ->' "$JL" | tail -1 | tr -d '\r' | sed 's/.*-> //' | tr ',' '\n' | sed 's/^ *//' | sort | tr '\n' ' ')
if [ -n "$hb" ] && [ "$hb" = "$jb" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: ... both bags the same after the window closed (host: $hb | joiner: $jb)"; fi
is    "the joiner sees their own status effect"       "$(grep 'fx Mira:' "$JL" | tail -1)" "dazed"
is    "... and the host's"                            "$(grep 'fx asd:' "$JL" | tail -1)" "crippled"
never "the joiner made every bag it was sent"       "$JL" "mirror: no bag at"
never "the joined character can always be exported (no window left holding it)" "$HL" "can.t export"
never "no trigger bookkeeping errors on the joiner's copy" "$JL" "Trigger proxy .* was notified of an entity exiting"
check "... the copy's triggers are refused, not run" "$JL" "mirror: a map trigger refused"
check "nothing failed"                              "$HL" "mods: [0-9]+ game members checked"
[ "${WITH_STEAM:-0}" = 1 ] || for l in "$HL" "$JL"; do if grep -q "helper: InitSteam -> 1" "$l"; then fail=$((fail+1)); echo "FAIL: connected to Steam ($l)"; else pass=$((pass+1)); fi; done
echo "co-op items test: $pass passed, $fail failed (logs: $HL, $JL)"
[ "$fail" -eq 0 ]
