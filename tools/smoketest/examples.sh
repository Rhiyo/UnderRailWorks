#!/usr/bin/env bash
# Every example mod (examples/*, all of them, startsOff ones switched on) and the released mods (mods/: Wall Vision,
# HUD Layout, Movable Windows, Dev Tools) against the current Works, in one game start: each loads (no ModCheck
# refusal, no content-pack warning, no error or warning line naming it), registers what its main feature hangs on
# (wt.modreg: the hooks holding its handlers, the content kinds it left; the REG table below, one line per mod: a mod
# without one fails the run), and its main feature does what its README says, proved by a log line or console result:
#   - main menu: works.dialog outlines of the stock dialogs examples patch, with their options by node GUID
#     (HousePets: cc_jyles; TheProspector: bigbret1);
#   - the save (SAVE): quests by their full ids (HelloQuest, TheStranger, TheProspector, ContractBoard;
#     QuestTracker tracking one started), items and recipes (TheProspector, Noisemaker, CampfireCooking), Hunger,
#     Scavenger, Hologram and Lantern (works.drawstats, works.drawtrace), MerchantLedger and FairTrade
#     (Merchant.Markup), DifficultyDial, Pacing, Minimap, HelloWorks, HelloUI, the GameText API pair, StableNames,
#     CharacterBuilder's rules;
#   - with the real mouse and keys (inp.sh): Beastmaster (J), HighlightToggle (Tab twice after a reload with the window active: wt.outlines), Movable Windows (the inventory dragged by its title bar,
#     StaysOpen when the map opens on its side), HUD Layout (arrange key, a part dragged, its place in
#     config\HudLayout.ini and after a zone change rebuilt the HUD), windows opened by a key (WorkbenchPlanner D,
#     CollectorsChecklist Home, VendorDirectory F6);
#   - a fight in the save's zone: BountyHunter's mark and bounty, Grudges holding the enemy (Mods.Call),
#     WordGetsAround's kill count;
#   - South Gate Station's north (wt.travelto, which ends the fight: AfterActionReport's summary, FieldMedic's
#     treatment): the examples' placements, Beastmaster's companion still on the player's side, Ambushes' command;
#   - South Gate Station: Grudges' enemy back.
# What only a person can judge (looks, dialog choices, the new-game Mods tab) is in each example's README ("Tested").
# Wall Vision's drawing is drawing.sh's; Noisemaker's throw noise.sh's. WorksTest commands: ExamplesTest.cs and the
# rest of tools/testmods/WorksTest. MODSET=examples (gamecopy.sh): every examples/ folder.
#   tools/smoketest/examples.sh [--since <ref> | --all]   (after ./build.sh; SAVE=<save folder>, from .env)
#     plays the features of the mods using an API member changed since <ref> (default: the last release tag; none
#     yet: all), and prints which and why; the others are loaded and their registrations checked only. --list: only
#     print that, start no game.
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/examples}"; need_save
export TEST_GAME="$WORK/game" RUN=examples
[ -d "$DIST" ] && [ -d "$MODS/WorksTest" ] || { echo "run ./build.sh first" >&2; exit 1; }

# Every example (by folder; its id from mod.json) and every released mod.
EXAMPLES=$(cd "$REPO/examples" && for d in */; do [ -f "$d/mod.json" ] && echo "${d%/}"; done)
RELEASED=$(cd "$DIST/../mods" && for d in */; do echo "${d%/}"; done)
idof() { grep -oP '"id"\s*:\s*"\K[^"]+' "$1/mod.json" | head -1; }
for d in $EXAMPLES; do [ -d "$MODS/$d" ] || { echo "examples.sh: $d isn't in build/Mods: build.sh must build every example" >&2; exit 1; }; done

# Which mods' features to play (every mod is still loaded and its registrations checked): those whose code uses an
# API member that changed since REF (tools/smoketest/affected.sh --members: the public members the changed
# src/Runtime lines serve; build/example-use.txt: each mod's members, from tools/apicheck/ApiUse.cs), whose own files
# changed, the content packs when content-pack code changed, and all of them when this test or its WorksTest
# commands changed, with --all, or when there's no release tag yet. REF: --since <ref>, default the last release tag.
SINCE=""; ALL=0; LIST=0
while [ $# -gt 0 ]; do case "$1" in
    --since) SINCE="${2:?--since needs a git ref}"; shift 2;;
    --all) ALL=1; shift;;
    --list) LIST=1; shift;;
    *) echo "usage: examples.sh [--since <ref> | --all] [--list]" >&2; exit 2;;
esac; done
if [ -z "$SINCE" ] && [ "$ALL" = 0 ]; then
    SINCE=$(git -C "$REPO" tag --list 'v[0-9]*' --merged HEAD --sort=-creatordate | grep -v -- -dev | head -1)
    [ -n "$SINCE" ] || { ALL=1; echo "examples: no release tag yet: every mod's features"; }
fi
[ -s "$REPO/build/example-use.txt" ] || { echo "examples.sh: build/example-use.txt missing: run ./build.sh" >&2; exit 1; }
SEL=$(python3 - "$REPO" "$ALL" "$SINCE" $EXAMPLES -- $RELEASED <<'PY'
import os, subprocess, sys
repo, every, since = sys.argv[1], sys.argv[2] == "1", sys.argv[3]
rest = sys.argv[4:]; cut = rest.index("--"); examples, released = rest[:cut], rest[cut + 1:]
mods = examples + released
if every:
    for m in mods: print("%s %s" % (m, "--all or no release tag"))
    sys.exit(0)
out = subprocess.run([os.path.join(repo, "tools/smoketest/affected.sh"), "--members", since], capture_output=True, text=True, check=True).stdout.split("\n")
files = [l[5:] for l in out if l.startswith("file ")]
members = sorted(set(l[7:] for l in out if l.startswith("member ")))
uses = {}
for line in open(os.path.join(repo, "build/example-use.txt")):
    if line.startswith("#") or " " not in line: continue
    m, k = line.split(); uses.setdefault(m, set()).add(k)
test_files = ("tools/smoketest/examples.sh", "tools/smoketest/gamecopy.sh", "tools/testmods/WorksTest/ExamplesTest.cs")
pack_code = ("src/Runtime/ContentPacks.cs", "src/Runtime/DialogPatches.cs", "src/Runtime/Content.cs", "src/Runtime/Recipes.cs",
             "src/Runtime/ItemDefinitions.cs", "src/Runtime/LootStores.cs", "src/Runtime/Characters.cs", "src/Runtime/ModIds.cs")
changed_test = [f for f in files if f in test_files]
for m in mods:
    why = []
    if changed_test: why.append("the test changed (" + changed_test[0] + ")")
    own = [f for f in files if (f.startswith("examples/%s/" % m) or f.startswith("mods/%s/" % m)) and not f.endswith(".md")]
    if own: why.append("its files changed (" + own[0] + (" +%d" % (len(own) - 1) if len(own) > 1 else "") + ")")
    used = uses.get(m, set())
    hit = sorted(k[len("UnderRailWorks."):] for k in members if (any(u.startswith(k[:-1]) for u in used) if k.endswith("*") else k in used))
    if hit: why.append("uses changed " + ", ".join(hit[:3]) + (" +%d" % (len(hit) - 3) if len(hit) > 3 else ""))
    if not used and not any(f.endswith(".cs") for f in os.listdir(os.path.join(repo, "examples", m)) if os.path.isdir(os.path.join(repo, "examples", m))):
        pc = [f for f in files if f in pack_code]
        if pc: why.append("a content pack, and content-pack code changed (" + pc[0] + ")")
    if why: print("%s %s" % (m, "; ".join(why)))
PY
) || { echo "examples.sh: choosing the mods failed (above)" >&2; exit 1; }
if [ -n "$SEL" ]; then echo "$SEL" | sed 's/^\([^ ]*\) /examples: playing \1: /'; fi
SKIPPED=$(for m in $EXAMPLES $RELEASED; do echo "$SEL" | grep -q "^$m " || echo "$m"; done)
[ -z "$SKIPPED" ] || echo "examples: load and registration check only (no API member they use changed${SINCE:+ since $SINCE}): $(echo $SKIPPED)"
SELECTED=" $(echo "$SEL" | cut -d' ' -f1 | tr '\n' ' ') "
on() { local m; for m in "$@"; do [[ "$SELECTED" == *" $m "* ]] && return 0; done; return 1; }
[ "$LIST" = 1 ] && exit 0

MODSET=examples; . "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; AUTO="$TEST_GAME/Mods/WorksTest/autorun.txt"; MENU="$TEST_GAME/Mods/WorksTest/menurun.txt"
CFG="$TEST_GAME/UnderRailWorks/config"
# startsOff examples switched on, as the player would on the Mods screen (mods.ini <id>=1).
for d in $EXAMPLES; do grep -qE '"startsOff"\s*:\s*true' "$REPO/examples/$d/mod.json" && echo "$(idof "$REPO/examples/$d")=1" >> "$TEST_GAME/Mods/mods.ini"; done
# HUD Layout's arrange key (unbound by default) on F12, as Options -> Controls would keep it.
printf 'key.arrange=F12\n' > "$CFG/HudLayout.ini"

waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
run() { printf '%s\n' "$@" > "$AUTO"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 60; sleep 1; }
inp() { timeout 60 "$SKILL/inp.sh" "$@" >/dev/null 2>&1; }
key() { inp focus key "$1" sleep 800; }
last() { grep -E "$1" "$LOG" | tail -1; }     # the latest line matching

# Main menu: the stock dialogs' outlines (node names for the dialog patches), settings for the run, then the save.
# AfterActionReport's window off (it would sit over the windows dragged below); no random ambushes on arrival;
# FieldMedic treats below 95 %; Grudges' return certain.
cat > "$MENU" <<EOF
wait 8
works.dialog characters\\cc_jyles
works.dialog characters\\bigbret1
works.config AfterActionReport Show false
works.config Ambushes Chance 0
works.config FieldMedic Below 95
works.config Grudges Chance 100
wt.load $SAVE
EOF
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "zone loaded" 180; sleep 12

# 1. Registrations (every mod), then the selected mods' features: content by its full ids, the simple ones.
LINES=(); for d in $EXAMPLES; do LINES+=("wt.modreg $(idof "$REPO/examples/$d")"); done
for d in $RELEASED; do LINES+=("wt.modreg $(idof "$DIST/../mods/$d")"); done
run "${LINES[@]}"
L=()
on HelloWorks && L+=('helloworks.where')
on HelloQuest && L+=('wt.questinfo helloquest.favour')
on TheStranger && L+=('wt.questinfo thestranger.debt')
on TheProspector && L+=('wt.questinfo theprospector.prospector_bandage' 'wt.giveto asd works\theprospector\lucky_pick 1')
on ContractBoard && L+=('wt.questinfo contractboard.contract_1')
on Noisemaker && L+=('wt.giveto asd works\noisemaker\noisemaker 1')
on TheProspector Noisemaker && L+=('wt.bag')
on Hunger && L+=('hunger.set 20' 'wt.fx asd')
on Scavenger && L+=('wt.setskill Scavenging 100' 'scavenger')
on Hologram Lantern && L+=('wait 2' 'works.drawstats' 'works.drawtrace 2' 'wait 2')
on CampfireCooking && L+=('wt.cook' 'wait 1')
[ ${#L[@]} -gt 0 ] && run "${L[@]}"
# Merchants: MerchantLedger records a trade's stock; FairTrade's Buy setting changes the merchant's price factor.
on MerchantLedger FairTrade VendorDirectory && run 'wt.merchant' 'wait 1' 'wt.markup Trader' 'works.config FairTrade Buy 200' 'wt.markup Trader' \
    'works.config FairTrade Buy 100' 'wt.opentrade Trader' 'wait 2' 'wt.closetrade'
# DifficultyDial: damage taken at 200 % (before any wt.gunner: WorksTest's wt_god then scales the player's to 0; the hit
# also leaves the player hurt for FieldMedic). Pacing: XP earned at 200 %.
on DifficultyDial FieldMedic && run 'works.config DifficultyDial DamageTaken 200' 'wt.hurt asd 10' 'works.config DifficultyDial DamageTaken 100'
on Pacing && run 'wt.xpto asd' 'works.config Pacing XpEarned 200' 'wt.xpto asd 100' 'works.config Pacing XpEarned 100'
# A fight: a hostile gunner near the player (wt.gunnerat: the player takes no damage from then on, so FieldMedic finds
# the player as DifficultyDial's hit left them): BountyHunter's mark on it and its bounty; Grudges holds it
# (Mods.Call), to come back in another zone; WordGetsAround counts the kill; a bandage for FieldMedic. The game doesn't
# end this fight here (wt.endturn six times did nothing): leaving the zone does (step 3).
FIGHT="BountyHunter Grudges WordGetsAround AfterActionReport FieldMedic"
on $FIGHT && { run 'wt.giveto asd consumables\medicine\bandage 2' 'wt.gunnerat 33 22' 'wait 3' \
    'wt.fxon mod:bountyhunter:marked Ironhead Gunner' 'wt.grudge Ironhead Gunner' 'wt.kill Ironhead Gunner' 'wait 2'
    run 'wt.bag' 'wt.var wga_kills'; }
# QuestTracker (HelloQuest's quest started).
on QuestTracker HelloQuest && run 'wt.queststart helloquest.favour' 'wait 2'

# 2. Keys and the mouse. Beastmaster's ability (J).
on Beastmaster && { run 'wt.hostiles'; key 0x4A; sleep 3; }
# Movable Windows: the inventory dragged by its title bar.
if on MovableWindows; then
    run 'wt.open Inventory' 'wait 1' 'wt.windows'
    read IX IY IW IH IT < <(last "windows: .*Inventory at" | sed -E 's/.*Inventory at (-?[0-9]+),(-?[0-9]+) ([0-9]+)x([0-9]+) title ([0-9]+).*/\1 \2 \3 \4 \5/')
    if [ -n "${IX:-}" ]; then
        X=$((IX + 40)); Y=$((IY + IT / 2)); WDX=-150; [ "$IX" -lt 400 ] && WDX=150; DX=$WDX
        "$SKILL/shot.sh" "$WORK/windows-before.png" 50 >/dev/null 2>&1
        inp focus move $X $Y sleep 300 ldown $X $Y sleep 300 move $((X + DX / 3)) $((Y + 20)) sleep 200 move $((X + DX * 2 / 3)) $((Y + 40)) sleep 200 \
            move $((X + DX)) $((Y + 60)) sleep 400 lup $((X + DX)) $((Y + 60)) sleep 500
        "$SKILL/shot.sh" "$WORK/windows-after.png" 50 >/dev/null 2>&1
        # Then the map, which opens on the inventory's side (the game closes the windows there; a moved one stays).
        run 'wt.windows' 'wt.open Map' 'wait 1' 'wt.windows'
        "$SKILL/shot.sh" "$WORK/windows-map.png" 50 >/dev/null 2>&1
    fi
    key 0x1B; key 0x1B; key 0x1B; sleep 1
fi
# HUD Layout: F12 arranges; a part dragged toward the screen's middle; F12 again ends; the zone change (step 3) builds
# the HUD again.
if on HudLayout; then
    run 'wt.hudparts'
    PART=$(last "hudparts: " | grep -oE "(SpeedIndicator|ZoomIndicator|ExperienceBar|SystemBar) at [0-9]+,[0-9]+ [0-9]+x[0-9]+;" | head -1)
    read PN PX PY PW PH < <(echo "$PART" | sed -E 's/^([A-Za-z]+) at ([0-9]+),([0-9]+) ([0-9]+)x([0-9]+);/\1 \2 \3 \4 \5/')
    if [ -n "${PN:-}" ]; then
        X=$((PX + PW / 2)); Y=$((PY + PH / 2)); DX=$(( X < 640 ? 100 : -100 )); DY=$(( Y < 360 ? 80 : -80 ))
        key 0x7B; sleep 1
        inp move $X $Y sleep 300 ldown $X $Y sleep 300 move $((X + DX / 2)) $((Y + DY / 2)) sleep 200 move $((X + DX)) $((Y + DY)) sleep 400 \
            lup $((X + DX)) $((Y + DY)) sleep 500
        key 0x7B; sleep 1
        run 'wt.hudparts'
    fi
fi
# Windows opened by a key (opened and closed again): WorkbenchPlanner (D), CollectorsChecklist (Home), VendorDirectory (F6).
on WorkbenchPlanner && { key 0x44; sleep 1; key 0x44; }
on CollectorsChecklist && { key 0x24; sleep 1; key 0x24; }
on VendorDirectory && { key 0x75; sleep 1; key 0x75; sleep 1; }

# 3. Another zone: South Gate Station's north (the examples' placements). Leaving ends the fight (the game ended none
# in that save's zone, its cameras and turrets taking turns): FieldMedic treats the player on
# arrival (the game refuses an item use for its first moments there: FieldMedic tries again), so Grudges waits for
# the next zone (a returning enemy would start a fight first).
PLACED="TheStranger TheProspector ContractBoard ThePit NeuralReallocation"
if on $PLACED $FIGHT Beastmaster Ambushes HudLayout; then
    run 'works.config Grudges Chance 0' "wt.travelto lu-southgatestation-n FromSouth"; waitfor "$LOG" "zone loaded: lu-southgatestation-n" 90; sleep 8
    # (wt.hudparts: the HUD Layout part where it was put, after the HUD was built again.)
    run 'wt.placed stranger_npc' 'wt.placed prospector_npc' 'wt.placed contracts_board' 'wt.placed pit_master' 'wt.placed neural_technician' 'wt.hudparts'
    # Ambushes (Chance 0 on arrival, so by its command), out of a fight; Beastmaster's companion came along and is
    # still on the player's side.
    sleep 10; on Ambushes && run 'ambush' 'wait 2'
fi
# 4. South Gate Station: Grudges' gunner back.
on Grudges && { run 'works.config Grudges Chance 100' 'wt.travelto lu-southgatestation elevatorEntrance'; waitfor "$LOG" "zone loaded: lu-southgatestation( |$)" 90; sleep 6; }

# 5. HighlightToggle: Tab (the game's Highlight key, a tap) toggles highlighting: creature outlines drawn with no key
# held after the first press, none after the second (wt.outlines counts 30 frames each time). The world is only drawn
# once it has faded in, which needs the window active: focused, the save loaded again from in game (as drawing.sh
# does), and neutral characters around the player to outline.
if on HighlightToggle; then
    Z=$(grep -c "zone loaded" "$LOG"); inp focus click 640 216; sleep 3; printf '%s\n' "wt.load $SAVE" > "$AUTO"
    n=0; until [ "$(grep -c "zone loaded" "$LOG")" -gt "$Z" ] || [ $n -ge 90 ]; do sleep 1; n=$((n+1)); done; inp focus; sleep 15
    run 'wt.crowd 6 creatures\rathoundalpha 6' 'wait 3' 'wt.outlines 30'; sleep 3
    key 0x09; sleep 1; run 'wt.outlines 30'; sleep 2; "$SKILL/shot.sh" "$WORK/highlight-on.png" 50 >/dev/null 2>&1
    key 0x09; sleep 1; run 'wt.outlines 30'; sleep 3
fi

timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

# The checks.
pass=0; fail=0
check() { if grep -qE "$2" "$LOG"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: $1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG"; then fail=$((fail+1)); echo "FAIL: $1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-200))"; else pass=$((pass+1)); fi; }
# Loading: every one loaded, nothing refused, no pack warning, no error or warning naming it (a handler switched off
# after failing is an [Error] line naming its mod).
for d in $EXAMPLES; do id=$(idof "$REPO/examples/$d"); check "$id loads" "mods: loaded $id( |$)"; done
for d in $RELEASED; do id=$(idof "$DIST/../mods/$d"); check "$id loads" "mods: loaded $id( |$)"; done
for id in $( (for d in $EXAMPLES; do idof "$REPO/examples/$d"; done; for d in $RELEASED; do idof "$DIST/../mods/$d"; done) ); do
    never "$id: no error or warning" "\[(Error|Warn ?)\] .*\b$id\b"
    never "$id: nothing refused" "mods: $id not loaded"
done
never "no content pack warning from an example" "\[Warn ?\] content: ($(echo $EXAMPLES | tr ' ' '|'))/"
# Registered: what each mod's main feature hangs on (wt.modreg: the hooks holding its handlers, the content kinds it
# left). A new example or released mod must get a line here: without one the run fails, so it is never left out.
declare -A REG=(
    [AfterActionReport]="Combat.Ended" [Ambushes]="GameEvents.ZoneLoaded" [Beastmaster]="ModAbility.Used \\(call\\)"
    [BountyHunter]="leaves feats,status effects; hooks .*ModAbility.Used \\(mark\\)" [CampfireCooking]="-" [CharacterBuilder]="ModConfig.Changed"
    [CollectorsChecklist]="GameEvents.Update" [ContractBoard]="leaves quests" [DifficultyDial]="Combat.ModifyIncomingDamage" [FairTrade]="Prices.ModifyBuying"
    [FieldMedic]="Combat.Ended" [GameText]="-" [GameTextUser]="GameText.Shown" [HighlightToggle]="Highlight.Request" [Gauntlet]="NewGameOptions.Applied" [Grudges]="Combat.Ended"
    [HelloQuest]="leaves quests" [HelloUI]="Hud.Created" [HelloWorks]="GameEvents.ZoneLoaded" [Hologram]="WorldDraw.DrawLayer" [HousePets]="GameEvents.ZoneLoaded"
    [Hunger]="leaves status effects; hooks .*GameEvents.GameTimeAdvanced" [Lantern]="Lights.GameLighting" [Loadouts]="GameEvents.Update"
    [MerchantLedger]="Trade.Opened" [Minimap]="Hud.Created" [NeuralReallocation]="-" [Noisemaker]="leaves items; hooks .*Items.Landing"
    [Pacing]="Progression.ModifyXpNeeded" [PackMule]="Items.EditTooltip" [QuestTracker]="Quests.Changed" [Scanner]="GameEvents.Update" [Scavenger]="Stats.Modify"
    [ShotBreakdown]="GameEvents.Update" [StableNames]="-" [StatusBoard]="StatusEffects.Removed" [StealthLens]="GameEvents.Update" [SurveyPins]="GameEvents.ZoneLoaded"
    [ThePit]="Combat.Died" [TheProspector]="leaves items,quests" [TheStranger]="leaves quests" [VendorDirectory]="Trade.Opened"
    [WatchfulEyes]="Containers.Opened" [WordGetsAround]="Combat.Died" [WorkbenchPlanner]="GameEvents.Update"
    [WallVision]="WorldDraw.WorldDone" [HudLayout]="Hud.PartAdded" [MovableWindows]="GameEvents.Update" [DevTools]="CharacterCreation.Opened" [Coop]="-"
)
# "-": nothing to see there (a content pack, a Harmony patch, a dialog and a placement): its checks are below.
for id in $( (for d in $EXAMPLES; do idof "$REPO/examples/$d"; done; for d in $RELEASED; do idof "$DIST/../mods/$d"; done) ); do
    want="${REG[$id]:-}"
    if [ -z "$want" ]; then fail=$((fail+1)); echo "FAIL: $id: no line in examples.sh's REG table (what its main feature registers) and no check of its feature"; continue; fi
    [ "$want" = "-" ] && want="loaded True"
    check "$id: registered" "console: wt.modreg $id -> modreg $id: .*$want"
done
# The main features, of the mods selected (above); "ck <mod>" / "nv <mod>": check / never, only when that mod is.
ck() { local m=$1; shift; on "$m" && check "$@"; return 0; }
nv() { local m=$1; shift; on "$m" && never "$@"; return 0; }
ck HelloWorks "HelloWorks: loaded, arrived, its command"   "HelloWorks: hello from HelloWorks"
ck HelloWorks "HelloWorks: zone event"                     "HelloWorks: arrived in "
ck HelloWorks "HelloWorks: its command"                    "console: helloworks.where -> Hello, "
ck HelloUI "HelloUI: its HUD panel"                     "HelloUI: panel added to the HUD"
ck HelloQuest "HelloQuest: its quest by the full id"       "questinfo helloquest.favour: known"
ck TheStranger "TheStranger: its quest by the full id"      "questinfo thestranger.debt: known"
ck TheProspector "TheProspector: the pack's quest"            "questinfo theprospector.prospector_bandage: known"
ck ContractBoard "ContractBoard: its quests"                  "questinfo contractboard.contract_1: known"
ck TheProspector "TheProspector: the pack's item"             "bag: .*works\.theprospector\.lucky_pick x1"
ck Noisemaker "Noisemaker: its item"                       "bag: .*works\.noisemaker\.noisemaker x1"
ck CampfireCooking "CampfireCooking: the pack's two recipes"    "content: CampfireCooking/content/recipes.json: 2 entries"
ck CampfireCooking "CampfireCooking: known in game"             "cook: known Cave Hopper Steak, Fried Siphoner Tongue"
ck Hunger "Hunger: its command"                        "console: hunger.set 20 -> fed 20%"
ck Hunger "Hunger: its status on the player"           "fx asd: .*mod:hunger:hungry"
ck Scavenger "Scavenger: its skill"                       "console: scavenger -> Scavenging 100"
ck Hologram "Hologram: draws the player's look"          "Hologram [1-9]"
on Lantern && for t in "post-processing: Lantern"; do grep -q "$t" "$TEST_GAME/UnderRailWorks/drawtrace.txt" 2>/dev/null && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: Lantern: \"$t\" in works.drawtrace's drawtrace.txt"; }; done
ck MerchantLedger "MerchantLedger: a trade's stock recorded"   "MerchantLedger: recorded Trader: [1-9][0-9]* items"
on FairTrade && { M1=$(grep -oE "console: wt.markup Trader -> markup Trader: [0-9.]+" "$LOG" | sed -n 1p | grep -oE "[0-9.]+$"); M2=$(grep -oE "console: wt.markup Trader -> markup Trader: [0-9.]+" "$LOG" | sed -n 2p | grep -oE "[0-9.]+$")
if [ -n "$M1" ] && [ -n "$M2" ] && python3 -c "import sys; a,b=float('$M1'),float('$M2'); sys.exit(0 if a>0 and abs(b/a-2)<0.05 else 1)"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: FairTrade: Buy 200 doubles the merchant's price factor (markup $M1 -> $M2)"; fi; }
ck DifficultyDial "DifficultyDial: 10 damage taken as 20"      "hurt asd: [0-9.]+ -> [0-9.]+ \(dealt 20\)"
on Pacing && { X1=$(grep -oE "xp asd: [0-9]+" "$LOG" | sed -n 1p | grep -oE "[0-9]+$"); X2=$(grep -oE "xp asd: [0-9]+" "$LOG" | sed -n 2p | grep -oE "[0-9]+$")
if [ -n "$X1" ] && [ -n "$X2" ] && [ $((X2 - X1)) -eq 200 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: Pacing: XpEarned 200 gives 200 for 100 (xp $X1 -> $X2)"; fi; }
ck BountyHunter "BountyHunter: its status on a hostile"      "fxon Ironhead Gunner: applied .*mod:bountyhunter:marked"
ck BountyHunter "BountyHunter: the bounty"                   "BountyHunter: bounty [0-9]+ for Ironhead Gunner"
ck Grudges "Grudges: holds the gunner (Mods.Call)"      "console: wt.grudge Ironhead Gunner -> grudge: True"
ck Grudges "Grudges: it returns in another zone"        "Grudges: Ironhead Gunner returned in lu-southgatestation[[:space:]]*$"
ck Beastmaster "Beastmaster: its companion came along"      "follow: Rathound arrived with the player"
nv Beastmaster "Beastmaster: its companion stays on the player's side" "ai: Rathound \\(not hostile\\) targets .* \\(player\\)"
ck AfterActionReport "AfterActionReport: the fight summed up"     "AfterActionReport: fight over: "
ck Lantern "Lantern: the world coloured by light"      "drawstats: layers coloured [1-9]"
ck FieldMedic "FieldMedic: treated after the fight"        "FieldMedic: treated with Field Bandage"
ck WordGetsAround "WordGetsAround: the kill counted"           "var wga_kills = [1-9]"
ck Ambushes "Ambushes: its command"                      "Ambushes: ambush: [1-9] x "
ck HelloQuest "HelloQuest: its quest starts by the full id" "queststart helloquest.favour: True, Active"
ck QuestTracker "QuestTracker: tracks the started quest"     "QuestTracker: tracking [0-9]+: .*helloquest.favour"
ck Beastmaster "Beastmaster: J calls the companion"         "Beastmaster: called "
on HousePets && { grep -q "A pet, maybe" "$TEST_GAME/UnderRailWorks/UnderRailWorks-dialog-characters_cc_jyles.txt" 2>/dev/null && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: HousePets: its option in Jyles' dialog (works.dialog's outline)"; }; }
nv HousePets "HousePets: its line picked by the node's GUID" "HousePets's patch .*(by its text|found no)"
on TheProspector && { grep -q "Who's the old man at the north gate" "$TEST_GAME/UnderRailWorks/UnderRailWorks-dialog-characters_bigbret1.txt" 2>/dev/null && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: TheProspector: its option in Big Bret's dialog (works.dialog's outline)"; }; }
nv TheProspector "TheProspector: its line picked by the node's GUID" "TheProspector's patch .*(by its text|found no)"
ck GameText "GameText: ready"                            "GameText: ready"
ck GameTextUser "GameTextUser: on GameText's hook"           "GameTextUser: hooked GameText.Shown"
ck GameTextUser "GameTextUser: the menu's text changed"      "GameTextUser: changed the main menu's version text"
ck StableNames "StableNames: patched by stable name"        "StableNames: patched T08069.Draw"
ck StableNames "StableNames: its patch runs"                "StableNames: [0-9]+ frames drawn"
ck Minimap "Minimap: built for the zone"                "Minimap: area [0-9]+x[0-9]+"
ck WorkbenchPlanner "WorkbenchPlanner: D opens it"               "WorkbenchPlanner: opened: "
ck CollectorsChecklist "CollectorsChecklist: Home opens it"         "CollectorsChecklist: opened: "
ck VendorDirectory "VendorDirectory: F6 lists the merchants"    "VendorDirectory: listed [1-9]"
for mp in TheStranger:stranger_npc TheProspector:prospector_npc ContractBoard:contracts_board ThePit:pit_master NeuralReallocation:neural_technician; do
    ck "${mp%%:*}" "${mp%%:*}: ${mp#*:} placed in South Gate north" "console: wt.placed ${mp#*:} -> placed ${mp#*:}: True"
done
ck Gauntlet "Gauntlet: its new-game choice and HUD note" "modreg Gauntlet: .*hooks .*NewGameOptions.Applied"
ck CharacterBuilder "CharacterBuilder: its rules"                "CharacterBuilder: rules: "
ck HighlightToggle "HighlightToggle: the Highlight key switches it on"  "HighlightToggle: highlighting on \\(Tab\\)"
ck HighlightToggle "HighlightToggle: and off again"                    "HighlightToggle: highlighting off \\(Tab\\)"
on HighlightToggle && { O=$(grep -oE "outlines: frames [0-9]+, shown [0-9]+, hidden [0-9]+, highlight on [0-9]+" "$LOG")
S1=$(echo "$O" | sed -n 1p | grep -oE "shown [0-9]+" | grep -oE "[0-9]+"); S2=$(echo "$O" | sed -n 2p | grep -oE "shown [0-9]+" | grep -oE "[0-9]+"); S3=$(echo "$O" | sed -n 3p | grep -oE "shown [0-9]+" | grep -oE "[0-9]+")
N2=$(echo "$O" | sed -n 2p | grep -oE "on [0-9]+$" | grep -oE "[0-9]+"); N3=$(echo "$O" | sed -n 3p | grep -oE "on [0-9]+$" | grep -oE "[0-9]+")
if [ -n "$S3" ] && [ "$S2" -gt "$S1" ] && [ "$S3" -lt "$S2" ] && [ "$N2" -eq 30 ] && [ "$N3" -eq 0 ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: HighlightToggle: outlines with no key held only while on (shown ${S1:-?} -> ${S2:-?} -> ${S3:-?}, highlight on ${N2:-?}, ${N3:-?})"; fi; }
# Movable Windows: moved by the title bar, StaysOpen, still open after the map opened on its side.
if on MovableWindows; then
W=$(grep -E "console: wt.windows -> .*Inventory at" "$LOG" | sed -n 2p)
if [ -n "${IX:-}" ] && echo "$W" | grep -qE "Inventory at $((IX + WDX)),$((IY + 60)) .* stays True"; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: MovableWindows: inventory dragged from $IX,$IY by ${WDX:-?},60 and stays open (got: ${W:-no line})"; fi
W=$(grep -E "console: wt.windows -> " "$LOG" | sed -n 3p)
if echo "$W" | grep -qE "Inventory at .* stays True" && echo "$W" | grep -qE "Map at "; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: MovableWindows: the moved inventory still open after the map opened on its side (got: ${W:-no line})"; fi
fi
# HUD Layout: the part moved, kept in its settings, and in place after the zone change built the HUD again.
if ! on HudLayout; then :
elif [ -n "${PN:-}" ]; then
    grep -qE "^at\.$PN" "$CFG/HudLayout.ini" && pass=$((pass+1)) || { fail=$((fail+1)); echo "FAIL: HudLayout: $PN's place in config\\HudLayout.ini"; }
    A=$(grep -oE "console: wt.hudparts -> .*" "$LOG" | sed -n 2p | grep -oE "$PN at [0-9]+,[0-9]+"); B=$(grep -oE "console: wt.hudparts -> .*" "$LOG" | sed -n 3p | grep -oE "$PN at [0-9]+,[0-9]+")
    if [ -n "$A" ] && [ "$A" != "$PN at $PX,$PY" ] && [ "$A" = "$B" ]; then pass=$((pass+1)); else fail=$((fail+1)); echo "FAIL: HudLayout: $PN dragged from $PX,$PY (after: ${A:-?}, after the HUD was rebuilt: ${B:-?})"; fi
else fail=$((fail+1)); echo "FAIL: HudLayout: no HUD part to drag in wt.hudparts"; fi
# Test runs never connect to Steam (run-underrail's common.sh; WITH_STEAM=1 only to test Steam itself).
[ "${WITH_STEAM:-0}" = 1 ] || { if grep -q "helper: InitSteam -> 1" "$LOG"; then fail=$((fail+1)); echo "FAIL: connected to Steam"; else pass=$((pass+1)); fi; }
echo "examples test: $pass passed, $fail failed (log: $LOG)"
[ "$fail" -eq 0 ]
