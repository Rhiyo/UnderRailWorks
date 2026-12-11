#!/bin/bash
# Main menu buttons and the new-game screen's Mods tab (WorksTest's LowLevelTest.cs, with lowlevel.txt):
# - MainMenu.AddButton(mod, text, onClick, after, tooltip, availableWhen), as EscapeMenu.AddButton: "WT after Load"
#   below Load Game with WorksTest's tooltip (hovered: menu-tooltip.png), "WT unavailable" (availableWhen false) not
#   shown (menu.png), the MenuButton returned (its Text and Tooltip logged);
# - NewGamePage.Choice(key, label, texts, values, fallback): the dropdown showing its fallback ("plum": Plum), Pear
#   picked (dropdown.png), its value string "pear" put into the new game on Accept and read back with
#   NewGameOptions.Get(mod, key, string fallback); the int rows beside it.
# - In a game (save SAVE): EscapeMenu.AddButton's row after Save, no tooltip on it (the Escape menu's rows have none;
#   escape.png), clicked.
# - Ui.Tooltip, Ui.IsShown, Ui.IsHot on a window the game closes itself (wt.staletip: an element with a tooltip in the
#   inventory): its tooltip shows while hovered, and after the game closed the inventory (I) hovering the same spot
#   shows none (the game's closing leaves the window's Parent set: it counted as shown, and the tooltip came up where
#   the closed Escape menu's row had been).
# - The game's screens (WorksTest.cs logs each one's Created): CreditsScreen and LoadGameScreen from the main menu
#   (Credits, then Load Game; Escape closes each), SaveGameScreen and LoadGameScreen (InGame true) from the Escape menu.
# - Members the released mods use that nothing else tests (WorksTest's CoverTest.cs, lines "cv: "): CharacterCreation.Opened
#   on the screen New Game opens (Current, Name, SkillNames, BaseSkill, Feats); Hud.Created, Hud.PartAdded and
#   Hud.Destroyed (wt.tomenu); wt.cvui: a HUD part (Hud.AddPart, Hud.ModParts) moved (Ui.Move), placed and restored
#   (Ui.Place, Ui.AnchorOfPlace, Ui.Restore), Ui.KeepInside, UiDrag with the button up, Hud.AnchorOf, Input.Wheel,
#   OpenWindow.StaysOpen; wt.cvpanel (UiPanel.Clear), wt.cvbox1-3 (a text box put on a screen a frame after it was
#   made: polled); wt.cvrules (Session.ChooseNewGameRules: the Mods tab's values, no NewGameOptions.Applied); wt.cvsettings: WorksMod.Settings (ModSettings.Set/Keys/Path), WorksSettings.Get,
#   ModConfig.Reload (Changes, OnChanged).
# Usage: tools/smoketest/menus.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/menus}"; need_save
export TEST_GAME="$WORK/game" RUN=menus
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
. "$SKILL/common.sh" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
touch "$TEST_GAME/Mods/WorksTest/lowlevel.txt"
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
# On the main menu WorksTest runs menurun.txt: a harmless command, to know the menu is up.
printf 'wait 5\nwt.patched\n' > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "wt.patched: " 150; sleep 3
closenotice "$LOG"     # the start's Mods notice (gamecopy.sh) would take the first click
"$SKILL/shot.sh" "$WORK/menu.png" >/dev/null 2>&1
# Credits (395) and Load Game (215), each closed with Escape (Load Game's screen goes back to a new main menu).
"$SKILL/inp.sh" focus move 955 390 sleep 300 move 960 395 sleep 300 click 960 395 >/dev/null 2>&1; waitfor "$LOG" "screen: credits built" 10; sleep 2
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
"$SKILL/inp.sh" click 960 215 >/dev/null 2>&1; waitfor "$LOG" "screen: load game built" 15; sleep 2
"$SKILL/shot.sh" "$WORK/loadgame.png" 50 >/dev/null 2>&1
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 4
# The Rules screen alone (Session.ChooseNewGameRules, wt.cvrules): Accept (902, 678); the main menu comes back.
printf 'wt.cvrules\n' > "$TEST_GAME/Mods/WorksTest/menurun.txt"; waitfor "$LOG" "console: wt.cvrules ->" 20; sleep 3
"$SKILL/inp.sh" click 902 678 >/dev/null 2>&1; waitfor "$LOG" "cv: rules chosen" 15; sleep 5
# 1280x720 with the released mods: the column grew upwards, New Game at 95, "WT after Load" right below Load Game at
# 275 (menu.png shows the places). Hover it for its tooltip (shown after half a second).
"$SKILL/inp.sh" focus move 960 270 sleep 300 move 962 276 >/dev/null 2>&1; sleep 3
"$SKILL/shot.sh" "$WORK/menu-tooltip.png" >/dev/null 2>&1
"$SKILL/inp.sh" click 960 275 sleep 800 click 960 95 >/dev/null 2>&1; sleep 6
# The rules screen: the Mods tab, its dropdown opened, Pear picked (Apple, Pear, Plum below it), Accept.
"$SKILL/inp.sh" click 652 18 >/dev/null 2>&1; sleep 2
"$SKILL/inp.sh" click 510 217 >/dev/null 2>&1; sleep 2
"$SKILL/shot.sh" "$WORK/dropdown.png" 50 >/dev/null 2>&1
"$SKILL/inp.sh" click 405 276 sleep 800 click 902 678 >/dev/null 2>&1
waitfor "$LOG" "lowlevel: new game toggle" 30; waitfor "$LOG" "cv: creation opened" 20; sleep 1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

# In a game (the same copy, a save loaded): the Escape menu with WorksTest's row after Save (wt.escbutton), no tooltip
# on it (works.tooltip), the row clicked.
LOG1="$WORK/menu.log"; cp "$LOG" "$LOG1"
AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
printf 'wait 8\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 6
printf 'wt.escbutton\n' > "$AUTO"; waitfor "$LOG" "console: wt.escbutton ->" 40
# Resume, Save, Test row (338), Load...: the rows from the top at the game's pitch.
"$SKILL/inp.sh" focus key 0x1B >/dev/null 2>&1; sleep 2
"$SKILL/inp.sh" move 640 335 sleep 300 move 642 338 >/dev/null 2>&1; sleep 2
"$SKILL/shot.sh" "$WORK/escape.png" 50 >/dev/null 2>&1
# tipnow [more lines]: works.tooltip run (then the lines given), its answer added to tips.txt.
TIPS="$WORK/tips.txt"; : > "$TIPS"
tipnow() { local n k=0; n=$(grep -c "console: works.tooltip ->" "$LOG"); printf "works.tooltip\n${1:-}" > "$AUTO"
    until [ "$(grep -c "console: works.tooltip ->" "$LOG")" -gt "$n" ] || [ $k -ge 20 ]; do sleep 1; k=$((k+1)); done
    grep -h "console: works.tooltip ->" "$LOG" | sed -n "$((n+1))p" >> "$TIPS"; }
tipnow
"$SKILL/inp.sh" click 642 338 >/dev/null 2>&1; waitfor "$LOG" "escape menu: test row clicked" 10
# The row closed the menu: open it again, Save (300): the Save Game screen over it; Escape closes that; Load (374).
sleep 2; "$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
"$SKILL/inp.sh" click 640 300 >/dev/null 2>&1; waitfor "$LOG" "screen: save game built" 10; sleep 2
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
"$SKILL/inp.sh" click 640 374 >/dev/null 2>&1; waitfor "$LOG" "screen: load game built, in game True" 10; sleep 1
"$SKILL/shot.sh" "$WORK/loadgame-ingame.png" 50 >/dev/null 2>&1
# The Load Game screen and the Escape menu closed. A tooltip in a window the game closes (wt.staletip: the inventory):
# hovered while open, then closed with I, the mouse moved off and back: no tooltip, not shown.
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2; "$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
printf 'wt.staletip\n' > "$AUTO"; waitfor "$LOG" "console: wt.staletip ->" 20; sleep 1
XY=$(grep -ohE "stale tip at [0-9]+,[0-9]+" "$LOG" | tail -1 | grep -oE "[0-9]+,[0-9]+"); TX=${XY%,*}; TY=${XY#*,}
if [ -n "$XY" ]; then
    "$SKILL/inp.sh" focus move $((TX-4)) $((TY-4)) sleep 300 move $TX $TY >/dev/null 2>&1; sleep 2
    tipnow
    "$SKILL/inp.sh" key 0x49 >/dev/null 2>&1; sleep 2
    "$SKILL/inp.sh" move 200 600 sleep 500 move $((TX-4)) $((TY-4)) sleep 300 move $TX $TY >/dev/null 2>&1; sleep 2
    tipnow 'wt.staletip check\nwt.windows\n'; waitfor "$LOG" "console: wt.windows ->" 20
    "$SKILL/shot.sh" "$WORK/staletip.png" 50 >/dev/null 2>&1
fi
# Released mods' members no other test reaches (CoverTest.cs).
printf 'wt.cvui\nwt.cvsettings\nwt.cvpanel\nwt.cvbox1\nwait 1\nwt.cvbox2\nwait 1\nwt.cvbox3\n' > "$AUTO"; waitfor "$LOG" "console: wt.cvbox3 ->" 30; sleep 1
printf 'wt.tomenu\n' > "$AUTO"; waitfor "$LOG" "cv: hud gone" 30; sleep 1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
LOG="$LOG1 $LOG"

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
# grep reads the files itself: "cat $LOG | grep -q" under pipefail failed a check whenever grep matched early and
# cat, still writing, died of SIGPIPE (exit 141; seen under load: every line from the first log "missing").
check() { if grep -qhE "$2" $LOG 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qhE "$2" $LOG 2>/dev/null; then bad "$1 (found: $(grep -hm1 -E "$2" $LOG | cut -c1-160))"; else ok; fi; }
check "AddButton returns the MenuButton"            "lowlevel: menu button WT after Load tooltip WorksTest's tooltip"
check "the button clicked"                          "lowlevel: menu WT after Load clicked"
check "the Mods tab built"                          "new game: a Mods tab with [0-9]+ option"
check "the dropdown's value string into the game"   "new game: WorksTest wtPick = pear"
check "read back as text, the int rows as numbers"  "lowlevel: new game toggle 1 slider 20 names 1 pick pear"
check "availableWhen false: not shown"              "main menu: not shown \\(availableWhen false\\): WorksTest/WT unavailable"
tipline() { sed -n "${1}p" "$TIPS" 2>/dev/null; }
[[ "$(tipline 1)" == *"-> none shown; for nothing"* ]] && ok || bad "the Escape menu's row has no tooltip (got: $(tipline 1 | cut -c1-160))"
[[ "$(tipline 2)" == *"-> shown; for \"WT stale tip\" (shown True, hot True)"* ]] && ok || bad "a tooltip in the inventory shown while hovered (got: $(tipline 2 | cut -c1-160))"
[[ "$(tipline 3)" == *"-> none shown; for nothing"* ]] && ok || bad "no tooltip where the closed inventory was (got: $(tipline 3 | cut -c1-200))"
check "the closed inventory's element not shown (Ui.IsShown, Ui.IsHot)" "stale tip: shown False, hot False"
never "the inventory closed by the game's key" "console: wt.windows -> .*Inventory"
check "the Escape menu row clicked"                 "escape menu: test row clicked"
check "CreditsScreen.Created (main menu)"           "screen: credits built, width [1-9]"
check "LoadGameScreen.Created (main menu)"          "screen: load game built, in game False, width [1-9]"
check "SaveGameScreen.Created (Escape menu)"        "screen: save game built, width [1-9]"
check "LoadGameScreen.Created (in a game)"          "screen: load game built, in game True, width [1-9]"
check "CharacterCreation.Opened: the screen, Current, Name, skills, feats" "cv: creation opened: current True, name \"[^\"]*\", [1-9][0-9]* skills, [A-Za-z ]+ [0-9]+, feats [0-9]+"
check "Session.ChooseNewGameRules: the Mods tab's values in the rules" "cv: rules chosen: [A-Za-z]+, [A-Za-z]+, mods .*WorksTest/wtPick=[a-z]+"
[ "$(cat $LOG | grep -c "lowlevel: new game toggle")" = 1 ] && ok || bad "NewGameOptions.Applied only for the real new game, not the Rules screen alone (lines: $(cat $LOG | grep -c "lowlevel: new game toggle"))"
check "Hud.Created with its root"                   "cv: hud built, root [1-9][0-9]*x[1-9][0-9]*"
check "Hud.PartAdded"                               "cv: part added: Cover test"
check "a HUD part: Hud.ModParts, moved, placed and restored, kept inside" "cv: ui: hud True; text width [1-9][0-9]*; part WorksTest/cover_test at TopLeft [0-9]+,[0-9]+, element True; moved to 150,140 \(height [1-9][0-9]*\); place [LCR]-?[0-9]+,[TMB]-?[0-9]+ \(TopLeft\), restored True to 150,140; kept inside 0,0"
check "... a drag with the button up, Hud.AnchorOf, input, the inventory's StaysOpen" "cv: ui: .*; drag of the label True, update False; feed anchored [A-Za-z]+; wheel 0, left pressed False; inventory stays open False -> True; open windows [0-9]+"
check "WorksMod.Settings, WorksSettings.Get, ModConfig.Reload with OnChanged" "cv: settings: cvKey True = 42, file [^ ]+; Works' Log = debug; config changes [0-9]+ -> [0-9]+, OnChanged 1"
check "UiPanel.Clear: its children no longer shown" "cv: panel: child shown True, after Clear False"
check "a text box put on a screen after a frame off it: polled" "cv: box: box on a screen True, polled True"
check "Hud.Destroyed (back to the main menu)"       "cv: hud gone, exists False"
never "the screen hooks didn't fail"                "Ui\\.(SaveLoadScreen|CreditsScreen)|screens hooks failed"
never "nothing failed"                              "main menu: mods' buttons:|its main menu button's condition|new game: the Mods tab failed|\\[Warn.*escape menu: |its Escape menu (button|action)"
echo "menus test: $pass passed, $fail failed (log: $LOG; shots: $WORK/menu.png, menu-tooltip.png, dropdown.png, escape.png, loadgame.png, loadgame-ingame.png)"
[ $fail = 0 ]
