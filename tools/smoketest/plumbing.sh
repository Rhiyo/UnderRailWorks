#!/usr/bin/env bash
# Low-level members for mods, data files, textures, icons, saves, commands and translations (group D2;
# WorksTest's PlumbingTest.cs):
# - On the main menu: ModLoader.SwitchOff / SwitchOn with a dependent and a requirement (two no-code mods made here,
#   WtNeedsBase requires WtBase), profiles saved, read, applied (also a low-level one), Mods.RestoreProfile, deleted;
#   a translation-only mod (WtTranslate: i18n/WorksTest/english.json) switched off and on, WorksTest's T following.
# - Commands.Running cancelling a line and changing one into another command; Commands.All.
# - In a game: switching refused, SaveGames.LoadedFrom, SaveData.Of(id).
# - DataOverlay.Add of one file (a copy of the game's brass knuckles item, never committed) as a new item file, given
#   with works.give (the game reads it); WtBase's data folder holding a world map (a copy of the game's, never
#   committed) merged when the save loads; Assets.Game before and after Assets.Replace; icons from a texture part, a game
#   icon name and a replaced game icon (inventory.png); Translations.AddFor / Text / T.
# Usage: tools/smoketest/plumbing.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/plumbing}"; need_save; SIZE="${SIZE:-1920 1080}"
export TEST_GAME="$WORK/game" RUN=plumbing
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; WT="$TEST_GAME/Mods/WorksTest"; AUTO="$WT/autorun.txt"
SHOTS="$WORK/shots"; rm -rf "$SHOTS"; mkdir -p "$SHOTS"
M="$TEST_GAME/Mods"
mkdir -p "$M/WtBase" "$M/WtNeedsBase" "$M/WtTranslate/i18n/WorksTest" "$WT/d2"
printf '{ "id": "WtBase", "name": "Wt base (test)", "version": "1.0.0", "works": "0.0.1-dev" }\n' > "$M/WtBase/mod.json"
printf '{ "id": "WtNeedsBase", "name": "Wt needs base (test)", "version": "1.0.0", "works": "0.0.1-dev", "requires": ["WtBase"] }\n' > "$M/WtNeedsBase/mod.json"
printf '{ "id": "WtTranslate", "name": "Wt translation (test)", "version": "1.0.0", "works": "0.0.1-dev" }\n' > "$M/WtTranslate/mod.json"
printf '{ "d2.translated": "translated by WtTranslate", "hello": "Hi from WtTranslate, {0}!" }\n' > "$M/WtTranslate/i18n/WorksTest/english.json"
printf '{ "hello": "Testlang hello, {0}!" }\n' > "$WT/d2/testlang.json"
cp "$GAME/data/rules/items/weapons/brassknuckles.item" "$WT/d2/knife.item" || echo "FAIL: the game's item file couldn't be copied"
# WtBase's data folder: a copy of the game's world map under another name (its zones merge in again: "replaced").
mkdir -p "$M/WtBase/data/Maps/World"; cp "$GAME/data/maps/world/southunderrail.world" "$M/WtBase/data/Maps/World/d2.world" || echo "FAIL: the world map couldn't be copied"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
step() { printf '%s\n' "$@" > "$AUTO"; }
run() { step "$@"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }
printf 'wait 8\nwt.d2mods\nwt.d2cmd\nwt.d2blocked\nwt.d2alias hi there\nwt.load %s\n' "$SAVE" > "$WT/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" $SIZE >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 150; sleep 6

run 'wt.d2game' 'wt.d2data' 'works.give works\d2knife' 'works.give weapons\boningknife' 'works.give weapons\beretta99' 'wt.d2tex' 'wt.d2i18n' 'wt.d2icon'
sleep 4; "$SKILL/shot.sh" "$SHOTS/inventory.png" >/dev/null 2>&1
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "off: a dependent goes first"            "d2: off WtBase: ok, with WtNeedsBase; loaded False/False"
check "on: a requirement comes first"          "d2: on WtNeedsBase: ok, with WtBase; loaded True/True"
check "an unknown mod"                         "d2: on NoSuchMod: no mod NoSuchMod"
check "profile saved, listed, current"         "d2: saved True, listed True, has True, current wt-d2"
check "profile read"                           "d2: read wt-d2: HudLayout True, WorksTest True, order has [1-9][0-9]*, unknown profile null"
check "profile applied"                        "d2: applied: ok; HudLayout loaded True; unknown: no profile wt-none"
check "low-level profile applied"              "d2: low-level save True, applied ok; HudLayout loaded False"
check "restored (and deleted)"                 "d2: restored True; HudLayout loaded True; wt-d2 kept False; deleted wt-d2b True, again False; current null"
check "a translator switched off and on"       "d2: translator switched: translated by WtTranslate / off: d2.translated / on: translated by WtTranslate"
check "Commands.All"                           "d2: commands [0-9]+; works by UnderRailWorks; wt.d2cmd by WorksTest: wt.d2cmd: Commands.All; sorted True"
check "Running cancelled a line"               "console: wt.d2blocked: cancelled by WorksTest's Commands.Running handler"
never "... the cancelled command never ran"    "d2: the blocked command ran"
check "Running changed a line"                 "d2: echo hi there"
check "LoadedFrom at GameLoaded"               "d2: GameLoaded, loaded from $SAVE"
check "in game: switching refused, LoadedFrom, SaveData by id" "d2: in game: off HudLayout: mods are switched on and off from the main menu; apply: mods are switched on and off from the main menu; loaded from $SAVE; by id read-only True, reads mine, write refused, typed a\\+b no int\\[\\] x=3"
check "DataOverlay.Add read back"              "d2: data resolve mine True, served by WorksTest; entry rules.items.works.d2knife.item from folder False; files [1-9][0-9]*, folders [0-9]+; refused"
check "a data folder's world map merged (after WtBase was switched off and on)" "world map: WtBase: d2.world"
check "... its zones replaced the game's"      "world map: 0 zone\\(s\\) added, [1-9][0-9]* replaced by mods"
check "the game read the added file"           "data: data.rules.items.works.d2knife.item from WorksTest"
check "... and made the item"                  "console: works.give works.d2knife -> gave 1 "
check "Assets.Game: the replacement"           "d2: texture [Pp]ortraits.*: before [0-9]+x[0-9]+, after [0-9]+x[0-9]+, the mod's True; exported True [1-9][0-9]* bytes; unknown null"
check "translations"                           "d2: i18n testlang Testlang hello, \\{0\\}!; missing null; english hello Hi from WtTranslate, \\{0\\}!; T Hi from WtTranslate, player! / translated by WtTranslate / d2.none"
check "icons"                                  "d2: icons: .* -> works:WorksTest:d2tex \\(True\\), .* -> .* \\(True\\), .*'s .* replaced"
never "no hook or patch failed"                 "Commands.Running handler failed|patch (Assets|Commands|Saves)[.A-Za-z]* failed"
echo "plumbing test: $pass passed, $fail failed (log: $LOG, shots: $SHOTS)"
[ $fail = 0 ]
