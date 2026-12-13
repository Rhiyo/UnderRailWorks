#!/usr/bin/env bash
# API smoke test: one scripted game session with the current build (dist/) and the test mods (build/Mods), checking
# UnderRailWorks.log for what each step must produce. It covers the loader's rules (a mod built for a newer Works is
# refused by name, a mod failing in Load leaves nothing behind, Harmony use noted), and the API areas mods use most:
# items, gear, containers, doors, XP, feats, mod statuses, equipment, camera, areas, markers, stats, character export
# and clones, merchants, spawning, combat and deaths, translations, cross-mod calls, hook order, save data through a
# save and a load; named scripts (Scripts.Add, Scripts.Run: WorksTest.Script through the game's table and its
# pexecjoblet); the content index (works.content, ContentIndex.Write: zones among its sections). Exit 0 when
# every check passed. Runs headless and without Steam (the run-underrail skill), from a copy of a save (SAVE, from .env: an early South Gate
# Station save in the player's saves; only copied, never written).
#   tools/smoketest/smoke.sh            (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/smoke}"; need_save
export TEST_GAME="$WORK/game" RUN=smoke
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }

# The game copy (gamecopy.sh).
MODSET=all; . "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"
# The player's load order (the Mods tab's Up / Down, mods.ini @order): WorksTest and HarmonyOnly first.
printf '@order=WorksTest,HarmonyOnly\n' >> "$TEST_GAME/Mods/mods.ini"
inp() { timeout 30 "$SKILL/inp.sh" "$@" >/dev/null 2>&1; }
# Data overlay: two mods with data folders made from the player's own game files (never committed). DataOverlayA
# replaces the US dollar's item file (currency\usd: nothing else here uses it) with the boning knife's and adds a new
# item; DataOverlayB (later) replaces it too, with the brass knuckles': B's is used, and the clash is told.
GD="$GAME/data"
mkdir -p "$TEST_GAME/Mods/DataOverlayA/data/rules/items/currency" "$TEST_GAME/Mods/DataOverlayA/data/rules/items/works" "$TEST_GAME/Mods/DataOverlayB/data/rules/items/currency"
cp "$GD/rules/items/weapons/boningknife.item" "$TEST_GAME/Mods/DataOverlayA/data/rules/items/currency/usd.item"
cp "$GD/rules/items/weapons/boningknife.item" "$TEST_GAME/Mods/DataOverlayA/data/rules/items/works/overlaytestknife.item"
cp "$GD/rules/items/weapons/brassknuckles.item" "$TEST_GAME/Mods/DataOverlayB/data/rules/items/currency/usd.item" || echo "FAIL: the overlay test's files couldn't be made"
for m in DataOverlayA DataOverlayB; do printf '{ "id": "%s", "name": "%s (test)", "version": "1.0.0", "works": "0.0.1-dev" }\n' $m $m > "$TEST_GAME/Mods/$m/mod.json"; done

# The session. No clicks: the test mod loads the save from the main menu (menurun.txt), then runs autorun.txt.
# On the main menu, an API mod switched off (its dependent with it) and back on through its dependent, live.
printf 'wait 8\nworks.mod off GameText\nworks.mod on GameTextUser\nwt.load %s\n' "$SAVE" > "$TEST_GAME/Mods/WorksTest/menurun.txt"     # the save list isn't ready in the menu's first frames
cat > "$AUTO" <<'STEPS'
wait 3
works.health
works.gamecode check
works.gamecode of tb
works.content
wt.giveto asd currency\usd 1
wt.giveto asd works\overlaytestknife 1
wt.bagof asd
wt.money 50
wt.bag
wt.gear
wt.containers
wt.doors
wt.xp
wt.feat
wt.glow
wt.fx asd
wt.sd set
wt.gun
wt.cam
wt.areas
wt.mark
wt.stats
wt.clone
wait 2
wt.unclone
wt.inv add
wait 1
wt.inv part
wait 1
wt.inv whole
wait 1
wt.merchant
wt.spawnat 33 22 creatures\rathoundalpha
wait 3
wt.slay
wait 3
wt.recurse
wt.script
pexecjoblet WorksTest.Script
works.mod off Minimap
wt.text
wt.rebind NumPad7
wt.rebind I
wt.rebind U
wt.general
works.reload GameText
wait 2
wt.text
works.health
STEPS
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 2560 720 >/dev/null 2>&1
sleep 90
printf 'wt.save smoketest\n' > "$AUTO"; sleep 10
printf 'wt.load smoketest\n' > "$AUTO"; sleep 25
printf 'wt.sd\n' > "$AUTO"; sleep 5
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

# The checks: each a description and a regular expression the log must (or, with !, must not) match.
pass=0; fail=0
check() { if grep -qE "$2" "$LOG"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else pass=$((pass+1)); fi; }
check "game members all found"            "mods: [0-9]+ game members checked"
check "the player's load order first"     "mods: load order: WorksTest, HarmonyOnly, AfterActionReport, "
check "a mod for a newer Works refused"   "NeedsNewer not loaded .*doesn't have.*UnderRailWorks.World.FutureFeature"
check "a mod built against another Works that fits loads" "mods: loaded OldButFine"
check "an override of a gone method refused" "GoneOverride not loaded .*GoneOverride.OnFuture overrides UnderRailWorks.WorksMod.OnFuture, which is gone"
check "a failed mod's registrations go"   "HalfBroken: what it registered before failing was removed"
never "nothing of a failed mod runs"      "must never appear"
check "Harmony use noted"                 "HarmonyOnly: patches code with Harmony"
check "works.health: Works' version"      "console: works.health -> UnderRailWorks [0-9]+\\.[0-9]+\\.[0-9]+(-dev\\.[0-9]+\\+g[0-9a-f]+ \\(dev build\\))?, game "
check "every stable name in the map resolves"  "console: works.gamecode check -> types ([0-9]+)/\\1, members ([0-9]+)/\\2, not found 0"
check "the content index written"         "console: works.content -> written: .*UnderRailWorks-content.txt"
CONTENT="$TEST_GAME/UnderRailWorks/UnderRailWorks-content.txt"
if grep -q '^\[zones\]' "$CONTENT" 2>/dev/null && grep -qx 'lu-southgatestation-n' "$CONTENT" && grep -q '^\[status effects\]' "$CONTENT"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: the content index lists zones (lu-southgatestation-n under [zones]) in $CONTENT"; fi
check "a scrambled type's stable name"     "console: works.gamecode of tb -> tb = T08069"
check "a mod asking for game code the map doesn't have is refused by name" "NeedsGoneCode not loaded .*needs game code this game version doesn't have \\(stable names: T08069.NoSuchMethod\\)"
check "every game method that reads files rewritten" "data: ([0-9]+) of \\1 game methods that read files rewritten"
check "two mods with one file: told, the later used" "data: DataOverlayA and DataOverlayB both have data.rules.items.currency.usd.item: DataOverlayB's is used"
check "a replaced item file is read from the mod"  "data: data.Rules.Items.currency.usd.item from DataOverlayB"
check "an added item file is read from the mod"    "data: data.Rules.Items.works.overlaytestknife.item from DataOverlayA"
check "... and the game makes them: the dollar is now brass knuckles, the new one a boning knife" "bagof asd: .*bag .*brassKnuckles x1.*boningKnife x1|bagof asd: .*bag .*boningKnife x1.*brassKnuckles x1"
check "translations"                      "translation: Hello, player!"
check "cross-mod calls"                   "cross-mod call: echo hi"
check "a mod's own hook runs"             "mod hook: ran 3, until True"
check "only its maker runs a hook"          "WorksTest can't run the hook GameEvents.Update: only UnderRailWorks"
check "switched off live, with dependents"  "console: works.mod off GameText -> GameText switched off, with GameTextUser"
check "switched on live, with requirements" "console: works.mod on GameTextUser -> GameTextUser switched on, with GameText"
check "no switching in a game"              "console: works.mod off Minimap -> .error.Minimap: mods are switched on and off from the main menu"
check "a mod built on an API mod"           "GameTextUser: hooked GameText.Shown"
check "an API mod's hook changes the game"  "game text: .*Game Text example \\| "
check "API mod reloaded, dependent re-added" "GameTextUser: hooked GameText.Shown again"
never "an API mod's old hook kept running"  "game text: .*(Game Text example \\| .*){2}"
check "cross-mod API through an interface" "cross-mod view: ECHO view, 42, Sad, loud True, heard view; wrong view: null"
check "an interface that doesn't fit"     "doesn't fit IWrongView"
check "damage from a damage handler stops" "recursion: handler ran [1-3] times, game alive"
check "content: unknown item named"       'WorksTest/content/checks.json: no item "nothing.noSuchItem"'
check "content: two keys refused"         "checks.json: trigger 2: one condition per object"
check "Mods.Call widens numbers"          "cross-mod call widened: 2.5, hook emptied twice: ok"
check "named script: a mod's, run through the game's table" "script WorksTest\\.Script: initiator none, target player, subject player, n=3, has n True, added by WorksTest"
check "named script: the table's names, a game script's the game's" "scripts: ran True, exists True, [0-9]{3,} names, a game script [^ ]+ added by the game, unknown name runs False"
check "named script: the game's pexecjoblet runs it by name" "script WorksTest\\.Script: initiator none, target player, subject player, n=0, has n False, added by WorksTest"
check "hook order (first)"                "order: first"
check "hook order (last)"                 "order: last"
check "items into the bag"                "item added Stygian Coin x50"
check "unaware mods see the player"       "unaware: .* got Stygian Coin x50"
check "gear"                              "gear: Armor="
check "containers"                        "containers: [0-9a-f]{8} "
check "doors"                             "doors: [0-9a-f]{8} at"
check "experience"                        "XP \+5000"
check "experience event"                  "unaware: .* gained 5000 XP"
check "feats"                             "feat gained by"
check "mod statuses"                      "status applied mod:workstest:glow"
check "stat bonuses"                      "agility after glow: [0-9]+"
check "equipment"                         "equipped Bieretta 99 on"
check "camera"                            "camera \{X:"
check "areas"                             "discovered [0-9]+ of [0-9]+"
check "markers"                           "markers here: Near@"
check "Keybind.Rebind binds and saves"     "lowlevel: rebind NumPad7: alone True, now NumPad7, saved NumPad7"
check "Keybinds.Changed after a Rebind"    "lowlevel: key changed WorksTest/gift U -> NumPad7 \\(in options False\\), now NumPad7"
check "a key the game uses: bound, told"   "lowlevel: rebind I: alone False, now I"
check "Mods.Current, World.LocalPlayer, Simulation.IsApplying, Keybinds.All" "lowlevel: current mod WorksTest, local player True, applying True/False, all keys have the gift key True"
check "Keybind.Press runs the key's handler" "unaware key: .* pressed the gift key: coins True, window True"
check "... and says a handler read it; not pressed after" "lowlevel: press True, pressed after False"
check "Ui.Click clicks a Ui.Button"        "unaware button: .* clicked Test gift: coins True"
check "... and only one"                   "lowlevel: click True, a label False, null False"
check "Character.StopWalk calls a WalkTo off" "lowlevel: stop walk True, again False"
check "stats rebuild"                     "stats after: "
check "character export"                  "exported [0-9]+ bytes"
check "clone from a .char"                "clone at .* sheet True"
check "clone removed"                     "unclone True"
check "merchants"                         "merchant: True, [0-9]+ items"
check "Characters.Spawned with the zone"     "characters: [1-9][0-9]* came with the zone"
check "Inventory.StackChanged (part of a stack taken)" "inventory: stack [a-zA-Z.]*fabricScraps 10 -> 6 in "
check "Inventory.ItemRemoved (the rest taken)"  "inventory: removed [a-zA-Z.]*fabricScraps x6 from "
check "Characters.Spawned for World.Spawn"   "characters: spawned Rathound Alpha \\(with the zone False"
check "spawning"                          "spawned at 33,22: Rathound Alpha"
check "combat started"                    "combat started"
check "deaths"                            "dying: Rathound Alpha killed by"
check "... then died (Combat.Died)"        "died: Rathound Alpha statuses"
check "combat ended, after the game ended it" "combat ended in round [0-9]+, in combat False"
check "saving"                            "console: wt.save smoketest -> saved: True"
check "loading"                           "saves: loading smoketest"
check "save data survives a load"         "savedata probe=v1.0.0 writtenBy=1.0.0"
check "SaveData keeps Works' own keys"     "savedata reserved: Set refused True, Keys without Works' True, IsWorksKey\(newgame.x\) True, IsWorksKey\(probe\) False"
check "nothing failed to start"           "parts that didn't start: none"
never "no patch failed"                   "UnderRailWorks: patch .* failed"
never "no hook group failed"              "hooks failed \(mods using them"
# Test runs never connect to Steam (run-underrail's common.sh; WITH_STEAM=1 only to test Steam itself).
[ "${WITH_STEAM:-0}" = 1 ] || { if grep -q "helper: InitSteam -> 1" "$LOG"; then fail=$((fail+1)); echo "FAIL: connected to Steam"; else pass=$((pass+1)); fi; }
echo "smoke test: $pass passed, $fail failed (log: $LOG)"
[ "$fail" -eq 0 ]
