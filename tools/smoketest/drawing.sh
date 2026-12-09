#!/usr/bin/env bash
# Drawing API test (the parts Occluded Characters in Wall Vision uses): one scripted session with the current build
# (dist/) and the test mods, Occluded Characters switched on through works.config, characters placed around the
# player (some behind scenery), and WorksTest's drawing probe (wt.drawprobe: every drawing event handled, every
# member of every handle read, some layers and tile extras drawn by the probe the game's way) with each effect in
# turn: keyhole, lines, dither, fill, outline. Then a drawing handler fails on purpose (wt.drawthrow): Works must
# stop that mod's drawing and the game go on. Screenshots go to $WORK/shots (world drawn = not black). Exit 0 when
# every check passed.   tools/smoketest/drawing.sh   (after ./build.sh)
# Also the composing parts (wt.drawcompose: LayerColor, TileMarks, a DrawLayer look, World.ToScreen) with the keyhole
# on, checked with works.drawstats: Wall Vision's split picture must get WorksTest's look and its tile marks; WorksTest's
# own route requests (characters copied into its picture, shadows hidden) must combine with Wall Vision's split; and a
# look that switches the render target (wt.drawbadlook) must be stopped. WorldPicture.ToPixels in a save screenshot's
# picture (wt.ppmap during a quicksave, F5; at 3840x2160 the screenshot is the screen's centre at 1080p).
#   SIZE="1920 1080" (default; also "3840 2160" with UISCALE=200, a percentage). Headless at 2560x720 the world stayed black in
#   the game's area fade-in, also with older builds): use sizes that show it.
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/drawing}"; need_save; SIZE="${SIZE:-1920 1080}"
export TEST_GAME="$WORK/game" RUN=drawing
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
MODSET=all; . "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
for f in Lantern Hologram; do rm -rf "$TEST_GAME/Mods/$f"; cp -r "$MODS/$f" "$TEST_GAME/Mods/"; done
[ -n "${UISCALE:-}" ] && printf 'UiScaleFix=1\nUiScale=%s\n' "$UISCALE" >> "$TEST_GAME/UnderRailWorks/config/UnderRailWorks.ini"
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
SHOTS="$WORK/shots"; rm -rf "$SHOTS"; mkdir -p "$SHOTS"
step() { printf '%s\n' "$@" > "$AUTO"; }
# The world only fades in while the game's window is active: focus it, then load (not from the menu's first frames).
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" $SIZE >/dev/null 2>&1
sleep 40
# Loaded from the menu, then (after a click into the window) again from in game with the window active, so the
# world fades in.
read W H <<< "$SIZE"; timeout 30 "$SKILL/inp.sh" focus click $((W/2)) $((H*3/10)) >/dev/null 2>&1; sleep 3
step "wt.load $SAVE"; sleep 2; timeout 30 "$SKILL/inp.sh" focus >/dev/null 2>&1; sleep 15
step "works.config Lantern On false" "works.config Hologram On false" "works.config WallVision ShowCovered true" "works.config WallVision KeyholeDebug 1" \
     "works.config WallVision ShowCoveredPlayer Keyhole" "works.config WallVision ShowCoveredOther Keyhole" \
     "wt.crowd 12 creatures\\rathoundalpha 9" "wait 3" "wt.drawprobe 120"; sleep 15
"$SKILL/shot.sh" "$SHOTS/keyhole.png" >/dev/null 2>&1
# The composing parts with the keyhole on: WorksTest tints characters, marks tiles and draws some layers itself while Wall
# Vision routes layers into its keyhole picture (the drawing probe's own tile router is off by then).
step "works.drawstats" "wt.drawcompose 600"; sleep 4
"$SKILL/shot.sh" "$SHOTS/compose.png" >/dev/null 2>&1
sleep 10; step "works.drawstats"; sleep 3
# The lighting example (game lighting off, its own light and shadows through LayerColor, a glow through PostProcess)
# and the low-level example (Hologram's DrawLayer look on the player) with the keyhole on, traced for one frame.
step "works.config Lantern On true" "works.config Hologram On true" "wait 2" "works.drawstats"; sleep 6
"$SKILL/shot.sh" "$SHOTS/lantern.png" >/dev/null 2>&1
# WorldPicture.ToPixels in a save screenshot's picture (above 2048 pixels: the screen's centre at 1080p).
step "wt.ppmap 900"; sleep 3
"$SKILL/inp.sh" focus key 0x74 >/dev/null 2>&1; sleep 6     # F5: the game's quicksave takes its screenshot (wt.save doesn't)
# Traced again (up to 5 times) until a creature stood behind scenery in the traced frames: they wander, and on a busy
# machine (a release gate, Dec 2026) the 5 frames once had no keyhole in them.
for i in 1 2 3 4 5; do
    step "works.drawtrace 5" "wt.drawdebug" "wait 3"; sleep 6
    grep -q "split by WallVision" "$TEST_GAME/UnderRailWorks/drawtrace.txt" 2>/dev/null && break
done
step "works.drawstats" "works.config Lantern On false" "works.config Hologram On false"; sleep 3
for fx in Lines Dither Fill Outline; do
    step "works.config WallVision ShowCoveredOther $fx" "wt.drawprobe 60"; sleep 6
    "$SKILL/shot.sh" "$SHOTS/$(echo $fx | tr A-Z a-z).png" >/dev/null 2>&1
done
step "works.config WallVision ShowCovered false" "wt.drawprobe 60"; sleep 6
"$SKILL/shot.sh" "$SHOTS/off.png" >/dev/null 2>&1
step "works.config WallVision ShowCovered true" "works.config WallVision ShowCoveredOther Keyhole" "wait 2" "wt.drawthrow"; sleep 6
step "wt.drawprobe 30" "works.health"; sleep 6
step "wt.drawbadlook" "wait 2" "works.drawstats"; sleep 6
"$SKILL/shot.sh" "$SHOTS/after-throw.png" >/dev/null 2>&1
alive=0; . "$SKILL/common.sh" 2>/dev/null; game_pid >/dev/null 2>&1 && alive=1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
check() { if grep -qE "$2" "$LOG"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-200))"; else pass=$((pass+1)); fi; }
ok() { if [ "$2" = 1 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1"; fi; }
# Bright pixels' share of a screenshot's world area (the HUD's corners left out): a drawn world isn't black.
lit() { magick "$1" -gravity center -crop 60%x60%+0+0 -colorspace gray -threshold 8% -format '%[fx:mean>0.05?1:0]' info: 2>/dev/null || echo 0; }
check "works.config sets a mod's setting"     "console: works.config WallVision ShowCovered true -> WallVision.ShowCovered = 1"
check "characters placed around the player"   "crowd: [1-9][0-9]* of 12"
probes=$(grep -c "drawprobe: frames" "$LOG")
ok "every probe before the throw finished (6, got $probes)" "$([ "$probes" = 6 ] && echo 1)"
check "probe: layers, characters, entities"   "drawprobe: frames 120/120, layers [1-9][0-9]* .*characters [1-9]"
check "probe: layers drawn by a handler"      "drawprobe: frames 120/120.*replaced [1-9][0-9]*, tiles [1-9][0-9]* \(own [1-9]"
check "probe: hidden outlines (requested)"    "drawprobe: frames 120/120.*outlines [1-9][0-9]* \(hidden [1-9]"
check "probe: shader passes"                  "drawprobe: frames 120/120.*shader passes [1-9]"
check "probe: the batch handles after the pass, overlaps, view keys" "drawprobe: frames 120/120.*shader passes [1-9][0-9]* \(layers in it [0-9]+, batch cycles [1-9][0-9]*\), owners outlined [0-9]+, overlaps [1-9][0-9]*, below [0-9]+, view keys [1-9]"
never "probe: no errors reading the API"      "drawprobe: .*errors [1-9]"
check "keyhole made"                          "WallVision: keyhole (circle|layer|: front picture)"
check "fills/outlines mask = the world pass's pixels" "WallVision: fillmask: .*covered pixels: mask ([0-9]+), world batch \\1; differ 0;"
never "occluded characters never failed"      "occluded characters: .* failed"
check "compose: tints, looks, copies during the keyhole's split, hidden shadows, a lit picture (no errors)" \
    "drawcompose: tinted [1-9][0-9]*, looks [1-9][0-9]*, copies [1-9][0-9]* \(during a split [1-9][0-9]*\), shadows hidden [1-9][0-9]*, glow pixels [1-9][0-9]*, errors 0"
check "compose: Wall Vision's split got WorksTest's look and tile marks; both mods' requests counted" \
    "drawstats: layers coloured [1-9][0-9]*, hidden [1-9][0-9]* \(.*WorksTest [1-9][0-9]*.*\), copied [1-9][0-9]* \(.*WorksTest [1-9][0-9]*.*\), splits [1-9][0-9]* \(WallVision [1-9][0-9]*\), drawn by a mod's look [1-9][0-9]* \(WorksTest [1-9][0-9]*\) \(into a mod's picture [1-9][0-9]*\), tile marks drawn [1-9][0-9]* \(into a mod's picture [1-9]"
check "lighting: Lantern coloured, Wall Vision split, Hologram's look, Lantern's effect drawn each frame" \
    "drawstats: layers coloured [1-9][0-9]*, .*splits [1-9][0-9]* \(WallVision [1-9][0-9]*\), drawn by a mod's look [1-9][0-9]* \(Hologram [1-9][0-9]*\).*post-processed frames [1-9][0-9]* \(effects drawn [1-9]"
check "WorldPicture.ToPixels: the player at the same place in the save screenshot's picture as on screen" "ppmap: screen [0-9]+x[0-9]+ at .*; save screenshot [0-9]+x[0-9]+ at .*, tile [0-9]+x[0-9]+; off by 0\.00[0-9]"
TRACE="$TEST_GAME/UnderRailWorks/drawtrace.txt"     # Works' folder (WorksHome; the one-folder layout, ee8b92e)
tr() { if grep -qE "$2" "$TRACE" 2>/dev/null; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected in drawtrace.txt: $2)"; fi; }
check "drawtrace written"                     "drawtrace: 5 frame\(s\) written to"
tr "trace: the pass starts into Works' picture" "world pass starts \(into Works' picture"
tr "trace: layers coloured by Lantern"        "coloured by Lantern"
tr "trace: the world split by Wall Vision"    "split by WallVision"
tr "trace: Hologram's look"                   "drawn by Hologram's look"
tr "trace: game lighting off"                 "game lighting at 0"
tr "trace: Lantern's effect after WorldDone"  "post-processing: Lantern"
tr "trace: the outline pass after it"         "outline pass starts"
tr "trace: a mod's own line (WorldDraw.Trace)" "^  WorksTest: drawdebug: a line from WorksTest at WorldDone"
tr "trace: Wall Vision's keyhole decisions"    "^  WallVision: keyhole \(target's last layer [0-9]+\): layer [0-9]+ (CUT|kept)"
check "debug helpers: SavePicture read back, BeginLikeWorld, Trace" "drawdebug: picture WorksTest-drawdebug.png \(16x8, pixel 10/20/30/255\), like-world batch begun and ended True, traced True"
never "Lantern and Hologram never failed"     "mods: (Lantern|Hologram): its .* handler failed|post-processing: .*off until restart|tile marks: .*off until restart"
check "a look that switches the render target: stopped" "WorksTest: its WorldDraw.DrawLayer handler failed: .*changed the render target"
ok "... and WorksTest's drawing off again (two stops)" "$([ "$(grep -c 'WorksTest: an error while drawing' "$LOG")" -ge 2 ] && echo 1)"
check "a failing drawing handler: reported"   "WorksTest: its WorldDraw.DrawLayer handler failed"
check "... and its drawing stopped"           "WorksTest: an error while drawing; its drawing is off until the game restarts"
last=$(grep -n "drawprobe: frames" "$LOG" | tail -1 | cut -d: -f1); thrown=$(grep -n "drawthrow: throwing now" "$LOG" | head -1 | cut -d: -f1)
ok "... its other drawing handlers removed too (no probe finishes after the throw)" "$([ -n "$thrown" ] && [ "${last:-0}" -lt "$thrown" ] && echo 1)"
check "the game goes on (commands after it)"  "console: works.health -> "
ok "the game still running at the end"       "$alive"
for f in keyhole compose lantern lines dither fill outline off after-throw; do ok "world drawn in $f.png" "$(lit "$SHOTS/$f.png")"; done
# Test runs never connect to Steam (run-underrail's common.sh; WITH_STEAM=1 only to test Steam itself).
[ "${WITH_STEAM:-0}" = 1 ] || { if grep -q "helper: InitSteam -> 1" "$LOG"; then fail=$((fail+1)); echo "FAIL: connected to Steam"; else pass=$((pass+1)); fi; }
echo "drawing: $pass passed, $fail failed (log: $LOG, shots: $SHOTS)"
[ "$fail" = 0 ]
