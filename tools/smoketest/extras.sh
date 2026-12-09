#!/usr/bin/env bash
# Sound handles, the tile-extras hook, per-object light and content-pack extension (WorksTest's
# ExtrasTest.cs and content/extras.json):
# - Sound.Start: a looped sound's handle paused, resumed, its volume changed and stopped (the game's SoundState after
#   each); the heard volume per SoundKind; one left playing is stopped when WorksTest is reloaded (as when switched off). (Test runs are
#   muted at the stream: the game still plays, so its SoundState is real.)
# - WorldDraw.TileExtrasDrawn + TileMarks.Draw: a decal under each character placed around the player (some behind
#   scenery) with Wall Vision's keyhole on (decal.png; decal-nokeyhole.png the same with it off); works.drawstats shows marks drawn into a mod's (the keyhole's) picture.
# - Lights.Modify: one character lit fully green (screenshots with and without), works.perf while it runs.
# - ContentPack: a custom section (WorksTest.notes) with parsed conditions, a custom trigger event (WorksTest.ping), ParseCondition /
#   ParseEffects from code, the built-in zoneEntered trigger still working, unknown section / event reported; a pack's
#   own status effect (statuses section: bonuses, stacks; the effect, the status condition and the statusApplied filter
#   naming it by its id; a bad bonus refused).
# Screenshots in $WORK/shots. Usage: tools/smoketest/extras.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/extras}"; need_save; SIZE="${SIZE:-1920 1080}"
export TEST_GAME="$WORK/game" RUN=extras
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
SHOTS="$WORK/shots"; rm -rf "$SHOTS"; mkdir -p "$SHOTS"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
step() { printf '%s\n' "$@" > "$AUTO"; }
run() { step "$@"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
# As drawing.sh: the world only fades in while the game's window is active, so load again after a click into it.
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" $SIZE >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 6
read W H <<< "$SIZE"; timeout 30 "$SKILL/inp.sh" focus click $((W/2)) $((H*3/10)) >/dev/null 2>&1; sleep 3
step "wt.load $SAVE"; sleep 2; timeout 30 "$SKILL/inp.sh" focus >/dev/null 2>&1; sleep 15

run 'wt.d1sound'
run 'wt.d1pack' 'wt.d1ping alpha' 'wt.d1ping beta' 'wt.d1ping gamma' 'wt.d1ping gamma' 'wt.d1ping status' 'wt.d1ping status' 'wt.fx asd'
# Characters around the player, Wall Vision's keyhole on them, a decal under each.
step "works.config WallVision ShowCovered true" "works.config WallVision ShowCoveredPlayer Keyhole" "works.config WallVision ShowCoveredOther Keyhole" \
     "wt.crowd 12 creatures\\rathoundalpha 9" "wait 3" "works.drawstats" "wt.d1decal"; sleep 8
"$SKILL/shot.sh" "$SHOTS/decal.png" >/dev/null 2>&1
# Marks reach the keyhole's picture once a creature stands behind scenery (they wander): asked again for up to 30 s, as a
# fixed wait gave too few frames on a busy machine (a release gate, Dec 2026).
for i in 1 2 3 4 5 6; do
    run "works.drawstats"
    grep "console: works.drawstats -> " "$LOG" | tail -1 | grep -qE "tile marks drawn [1-9][0-9]* \(into a mod's picture [1-9]" && break
    sleep 5
done
step "works.config WallVision ShowCovered false"; sleep 3
"$SKILL/shot.sh" "$SHOTS/decal-nokeyhole.png" >/dev/null 2>&1
step "wt.d1decal off"; sleep 2
"$SKILL/shot.sh" "$SHOTS/glow-off.png" >/dev/null 2>&1
run "wt.d1glow"; sleep 3
"$SKILL/shot.sh" "$SHOTS/glow-on.png" >/dev/null 2>&1
run "works.perf 4"; sleep 6
# Reloading WorksTest's code (as switching it off) stops the sound it left playing.
step "wt.d1glow off" "works.reload WorksTest"; waitfor "$LOG" "sound: WorksTest: " 20; sleep 3
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "a looped sound started"                 "d1: sound .* started \(Ambient, looped\): Playing playing True paused False active True"
check "... paused"                             "d1: sound pause True: Paused playing False paused True"
check "... resumed"                            "d1: sound resume True: Playing playing True"
check "... its volume changed"                 "d1: sound volume 0.25: volume 0.25, heard [0-9.]+, Playing"
check "... stopped (the game forgets it)"      "d1: sound stop True:  playing False paused False active False; again False, resume False, pause False"
check "heard volume per kind"                  "d1: sound heard at volume 1 by kind: Effects [0-9.]+, Ambient [0-9.]+, Music [0-9.]+, Other [0-9.]+, Interface [0-9.]+"
check "one left playing; unknown id: null"     "d1: sound left playing: Playing; unknown id: null"
check "WorksTest reloaded: its sound stopped"      "sound: WorksTest: 1 sound\(s\) still playing stopped"
check "content: custom section loaded"         "d1: section wtNotes: plain note; conditional note \(if: True\); never note \(if: False\); triggers on wtPing: 5"
check "content: parsed condition and effects"  "d1: parsed condition True, effects 2 \(flag set True\); bad: WorksTest code, bad one: "
check "content: parsed effect ran"             "d1: parsed effect ran"
check "content: custom trigger, filter"        "d1: trigger alpha fired"
check "content: custom trigger with if"        "d1: trigger beta fired"
check "content: alpha matched 2 (alpha, once)" "d1: ping alpha: fired 2 of 5 triggers"
check "content: once fired"                    "d1: trigger once fired"
ONCE=$(grep -c "d1: trigger once fired" "$LOG"); [ "$ONCE" = 1 ] && ok || bad "the once trigger fired once ($ONCE)"
check "content: built-in trigger still fires"  "d1: built-in zoneEntered still fires"
check "content: unknown event reported"        "extras.json: trigger 5: unknown trigger event \"noSuchEvent\" \(.*WorksTest\.ping"
check "content: unknown section reported"      "extras.json: unknown section \"wtMissing\" \(.*WorksTest\.notes"
check "content: the file's entries"            "content: WorksTest/content/extras.json: 11 entries"
check "content: a pack's status"               "content: WorksTest status mod:workstest:focused \\(Focused, 3 bonuses, at most 2 stacks\\)"
check "content: a bad bonus refused"           "extras.json: status 2 \\(\"broken\"\\): unknown ability \"Luck\""
check "content: the effect applied the own status (by its id)" "d1: own status applied"
check "content: the status condition sees it"  "d1: own status on the player \\(pack condition\\)"
check "content: statusApplied matched it"      "d1: statusApplied matched the own status"
check "content: on the player, stacked"        "fx asd: .*mod:workstest:focused"
check "decals drawn"                           "d1: decals on [1-9][0-9]* tiles: drawn [1-9][0-9]* times"
check "keyhole split while decals drawn"       "drawstats: .*splits [1-9][0-9]* \(WallVision"
check "decals in the keyhole's picture"        "drawstats: .*tile marks drawn [1-9][0-9]* \(into a mod's picture [1-9]"
check "glow: the character's light changed"    "d1: glow on .*: its light was .*, seen [1-9][0-9]* times in 60 frames; objects lit per frame [1-9]"
never "no handler failed"                      "its (WorldDraw.TileExtrasDrawn|TileExtrasDrawn|Lights.Modify) handler failed|tile marks: .*off until restart"
echo "extras test: $pass passed, $fail failed (log: $LOG, shots: $SHOTS)"
[ $fail = 0 ]
