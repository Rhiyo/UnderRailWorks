#!/usr/bin/env bash
# The mod loader's own rules, with the test mods in tools/testmods:
#   GuardProbe   startsOff; switched on from the main menu, so its code comes from memory (no Assembly.Location). In a
#                game it puts an object of its own into the game's global variables: the save must be refused (SaveGuard),
#                and a save after it's taken out again works.
#   Unpatcher    calls Harmony's UnpatchAll() with no id in its Load and its Unload: at the start and when switched off,
#                Works' own patches are put back (counted), the mod named in the log and on the Mods screen
#                (mods-unpatcher.png).
#   NativeProbe  startsOff; ships a native 64-bit DLL (npnative.dll) and a library whose types can't all load
#                (ProbeLib.dll) beside its own: switched on in the session (code from memory), the native DLL isn't loaded
#                as code, its DllImport finds it, the library isn't searched for entry points.
#   XnaMod       built against an assembly named Microsoft.Xna.Framework (a stand-in with XNA 4.0's identity, not shipped),
#                as mods for the stock game are: answered by Works' XNA facade (UnderRailWorks\xna\, forwards to FNA), a
#                method with an XNA type in its signature runs on FNA's Vector2.
#   XnaLookup    looks XNA up by name at run time, as VaultVox does (XnaFacades): the assembly named
#                Microsoft.Xna.Framework.Game in GetAssemblies() and its type Game, Vector2 and a nested type by their full
#                XNA 4.0 names: each found, and each FNA's own type.
#   (made here)  a mod with the id "Ui" (Works' own patches are "UnderRailWorks.Ui": switching it off must not remove
#                them), ids Works keeps for itself ("Works", "UnderRailWorksExtra"), an id with a '.', a Windows device
#                name ("con") and a mod.json without "id" (ModIds): not loaded, with why.
#   (made here)  what isn't a mod in Mods: Works' profiles folder (silent), an empty folder (silent), a zip extracted with
#                its own folder (Deep-1.0/Deep/mod.json), a folder with no mod.json or DLL, a .zip, a loose DLL: none is a
#                mod, each listed on the Mods screen with what to do (mods-deep.png).
#   (made here)  mod.json "works", the lowest Works a mod needs (docs/Versioning.md): 9.9.9 (refused, by name, with the
#                version it needs); this build's own numbers (a dev build is older than its release: refused; a release
#                build loads it); a dev build of this build's numbers and 0.0.0 (both load); "works" that isn't a
#                version, no "works", a "requires" entry that doesn't parse ("WorksTest < 2.0"): refused.
#   (made here)  mod logos on the Mods screen's card (ModIcons, ModInfo.Icon): WtIcon names a 64x64 picture in mod.json
#                "icon" (made here; mods-icon.png), WtOlder has none (the Works logo, UnderRailWorks\logo.png;
#                mods-noicon.png), WtBadIcon's icon.png isn't a picture (the Works logo, one warning however often its
#                card is shown; mods-badicon.png), and in the list on the left: logo, name, version right-aligned on a second
#                line (each file decoded once per open, scaled to the card's and the rows' sizes; UISCALE=150 sets the
#                interface scale for a second look at another size).
#   (all)        the main menu's Mods button is red; the log counts the problems ("(19 problems)" on a dev build: the five refused
#                ids, the three wrong mod.json, the two mods needing a newer Works, Unpatcher, the four things that aren't mods and the four
#                mistakes WorksTest's content packs make on purpose; 18 on a release build) and a notice lists them once (notice.png, then menu.png with the button).
#   (WorksTest)  wt.pergame: an outline colour given in the game is gone once back on the main menu (per-game state, 9.2).
#   (WorksTest)  wt.questcase: Quests.Start / State / Fail by an id in another case (State matches the journal as the
#                game does: Active exactly when Fail can act); wt.endgame: Session.EndGame back on the main menu is false.
# One start: the main menu, then a game from a copy of a save (SAVE; only copied, never written).
# Usage: tools/smoketest/loader.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, DOTNET, STEAM... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/loader}"; need_save
export TEST_GAME="$WORK/game" RUN=loader
[ -d "$DIST" ] && [ -d "$MODS/GuardProbe" ] || { echo "run ./build.sh first" >&2; exit 1; }
EXTRA_MODS="GuardProbe Unpatcher NativeProbe XnaMod XnaLookup"
. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"; WT="$TEST_GAME/Mods/WorksTest"; AUTO="$WT/autorun.txt"
SHOTS="$WORK/shots"; rm -rf "$SHOTS"; mkdir -p "$SHOTS"
M="$TEST_GAME/Mods"
mkid() { mkdir -p "$M/$1"; printf '{ "id": "%s", "name": "%s (test)", "version": "1.0.0", "works": "0.0.1-dev" }\n' "$2" "$2" > "$M/$1/mod.json"; }
mkid WtUi Ui; mkid WtWorks Works; mkid WtExtra UnderRailWorksExtra
# Mod ids (ModIds): a '.', a Windows device name, none at all (no folder-name fallback).
mkid WtDot Wt.Dot; mkid WtDevice con; mkdir -p "$M/WtNoId"; printf '{ "name": "No id (test)", "works": "0.0.1-dev" }\n' > "$M/WtNoId/mod.json"
# mod.json "works" against this build's version (build/gen/BuildVersion.cs, written by build.sh).
VER="$(grep -oP 'const string Value = "\K[^"]+' "$REPO/build/gen/BuildVersion.cs")"; NUM="${VER%%[-+]*}"
case "$VER" in *-dev.*) DEV=1;; *) DEV=0;; esac
mkworks() { mkdir -p "$M/$1"; printf '{ "id": "%s", "name": "%s (test)", "version": "1.0.0", "works": "%s" }\n' "$1" "$1" "$2" > "$M/$1/mod.json"; }
mkworks WtNewer 9.9.9; mkworks WtSame "$NUM"; mkworks WtDevOk "$NUM-dev.1"; mkworks WtOlder 0.0.0
# A mod whose folder is gone is forgotten at the start (mods.ini line and place in @order); one that is there but off
# keeps both. (A start can't remove a folder after the fact: the ghosts are ids mods.ini names that have no folder.)
mkworks WtOffKept 0.0.0
printf 'WtGhostA=1\nWtOffKept=0\nWtGhostB=0\n@order=WtGhostA,WtOlder,WtOffKept,WtGhostB,WtSame\n' >> "$M/mods.ini"
# "works" required and a version; a dependency entry that doesn't parse is an error (never another id).
# Mod logos: one named by mod.json "icon" (a 64x64 picture in four colours, written here), a broken icon.png.
mkdir -p "$M/WtIcon/art" "$M/WtBadIcon"
printf '{ "id": "WtIcon", "name": "WtIcon (test)", "version": "2.1.0", "author": "Works tests", "works": "0.0.0", "icon": "art/logo.png" }\n' > "$M/WtIcon/mod.json"
python3 -I -c 'import struct, sys, zlib
w = h = 64
rows = b"".join(b"\0" + b"".join(bytes(((40, 200, 190, 255), (220, 60, 180, 255), (240, 200, 40, 255), (60, 90, 220, 255))[(y >= 32) * 2 + (x >= 32)]) for x in range(w)) for y in range(h))
chunk = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
open(sys.argv[1], "wb").write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b""))' "$M/WtIcon/art/logo.png"
printf '{ "id": "WtBadIcon", "name": "WtBadIcon (test)", "works": "0.0.0" }\n' > "$M/WtBadIcon/mod.json"; printf 'not a picture\n' > "$M/WtBadIcon/icon.png"
mkworks WtBadWorks soon; mkdir -p "$M/WtNoWorks" "$M/WtBadDep"; printf '{ "id": "WtNoWorks", "name": "WtNoWorks (test)" }\n' > "$M/WtNoWorks/mod.json"
printf '{ "id": "WtBadDep", "name": "WtBadDep (test)", "works": "0.0.1-dev", "requires": ["WorksTest < 2.0"] }\n' > "$M/WtBadDep/mod.json"
mkdir -p "$M/profiles" "$M/Empty" "$M/Deep-1.0" "$M/Junk"; printf 'WorksTest=1\n' > "$M/profiles/Mine.ini"; mkid Deep-1.0/Deep Deep
printf 'notes\n' > "$M/Junk/readme.txt"; printf 'PK\003\004' > "$M/Packed.zip"; cp "$MODS/GuardProbe/GuardProbe.dll" "$M/Loose.dll"
[ -n "${UISCALE:-}" ] && { mkdir -p "$TEST_GAME/UnderRailWorks/config"; printf 'UiScaleFix=1\nUiScale=%s\n' "$UISCALE" >> "$TEST_GAME/UnderRailWorks/config/UnderRailWorks.ini"; }
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
step() { printf '%s\n' "$@" > "$AUTO"; }
run() { step "$@"; local last="${!#}"; waitfor "$LOG" "console: ${last//\\/\\\\} ->" 40; }

printf 'wait 1\nwt.wpatches\n' > "$WT/menurun.txt"
timeout 100 "$SKILL/launch.sh" --save "$SAVE" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "mods: told the player" 150; sleep 2
"$SKILL/shot.sh" "$SHOTS/notice.png" >/dev/null 2>&1
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
"$SKILL/shot.sh" "$SHOTS/menu.png" >/dev/null 2>&1
printf 'works.mod on NativeProbe\nworks.mod off Ui\nwt.wpatches\nworks.mod off Unpatcher\nwt.wpatches\nwt.modsscreen Unpatcher\n' > "$WT/menurun.txt"
waitfor "$LOG" "console: wt.modsscreen" 60; sleep 3
"$SKILL/shot.sh" "$SHOTS/mods-unpatcher.png" >/dev/null 2>&1
printf 'wt.modsscreen Deep-1.0\n' > "$WT/menurun.txt"; waitfor "$LOG" "console: wt.modsscreen Deep" 20; sleep 2
"$SKILL/shot.sh" "$SHOTS/mods-deep.png" >/dev/null 2>&1
printf 'wt.modsscreen WtIcon\n' > "$WT/menurun.txt"; waitfor "$LOG" "console: wt.modsscreen WtIcon" 20; sleep 2
"$SKILL/shot.sh" "$SHOTS/mods-icon.png" >/dev/null 2>&1
printf 'wt.modsscreen WtBadIcon\n' > "$WT/menurun.txt"; waitfor "$LOG" "console: wt.modsscreen WtBadIcon" 20; sleep 2
"$SKILL/shot.sh" "$SHOTS/mods-badicon.png" >/dev/null 2>&1
printf 'wt.modsscreen WtOlder\n' > "$WT/menurun.txt"; waitfor "$LOG" "console: wt.modsscreen WtOlder" 20; sleep 2
"$SKILL/shot.sh" "$SHOTS/mods-noicon.png" >/dev/null 2>&1
printf 'wt.modsscreen WtBadIcon\n' > "$WT/menurun.txt"     # its card again: no second warning
n=0; until [ "$(grep -c "console: wt.modsscreen WtBadIcon" "$LOG")" -ge 2 ] || [ $n -ge 20 ]; do sleep 1; n=$((n+1)); done
"$SKILL/inp.sh" key 0x1B >/dev/null 2>&1; sleep 2
printf 'works.mod on GuardProbe\nwt.load %s\n' "$SAVE" > "$WT/menurun.txt"
waitfor "$LOG" "zone loaded" 150; sleep 6
run 'gp.stash' 'wt.save guardbad' 'gp.unstash' 'wt.save guardok' 'wt.questcase'
# Per-game state: a party colour on the player, then back to the main menu: Works holds none any more.
printf 'wait 2\nwt.pergame check\nwt.endgame\n' > "$WT/menurun.txt"
run 'wt.pergame set' 'wt.tomenu'
waitfor "$LOG" "console: wt.endgame" 90
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
# 2.3: the save guard knows a mod's code loaded from memory.
check "GuardProbe switched on in the session"       "console: works.mod on GuardProbe -> GuardProbe switched on"
check "... its code from memory"                    "GuardProbe: loaded from memory"
check "its object put into the game's variables"    "console: gp.stash -> stashed: True"
check "the save refused, the type named"            "saves: refused to write GuardProbe.Probe \(GuardProbe\)"
check "... and not saved"                           "console: wt.save guardbad -> saved: False"
check "taken out again"                             "console: gp.unstash -> unstashed: True"
check "then the save works"                         "console: wt.save guardok -> saved: True"
# 9.2: per-game state cleared on the main menu (and new games, loads).
check "an outline colour set in the game"             "console: wt.pergame set -> pergame: colour True"
check "... gone on the main menu"                   "console: wt.pergame check -> pergame: colour False"
check "Session.EndGame on the main menu: false"     "console: wt.endgame -> endgame: False"
check "a quest started by its id in another case: one entry, State by any case Active, failed by it" \
    "questcase [^:]+: started True, state Active/Active/Active, journal entries 1 named [^;]+; fail True, state Failed/Failed"
# 2.4: mods' Harmony ids and reserved ids; Works' own patches put back after a mod's UnpatchAll().
counts=$(grep -oE "wpatches: [0-9]+" "$LOG" | awk '{print $2}' | tr '\n' ' ')
set -- $counts
[ $# -ge 3 ] && [ "$1" -gt 250 ] && [ "$1" = "$2" ] && [ "$1" = "$3" ] && ok || bad "Works' patch count kept (before, after Ui off, after Unpatcher off: $counts)"
check "a mod with the id Ui switched off"            "console: works.mod off Ui -> Ui switched off"
never "... without touching Works' patches"         "own patches on the game were removed by Ui"
check "at the start: noticed after its Load, put back"  "\\[Error\\] UnderRailWorks: [0-9]+ of UnderRailWorks' own patches on the game were removed by Unpatcher \\(its Load\\); [0-9]+ put back"
check "Unpatcher's UnpatchAll() ran"                "Unpatcher: unpatched everything"
check "... noticed, put back, the mod named"        "\\[Error\\] UnderRailWorks: [0-9]+ of UnderRailWorks' own patches on the game were removed by Unpatcher \\(its Unload, switched off\\); [0-9]+ put back"
check "the id Works refused"                        "Works not loaded: its id \"Works\" is reserved for UnderRailWorks itself"
check "an UnderRailWorks... id refused"             "UnderRailWorksExtra not loaded: its id \"UnderRailWorksExtra\" is reserved"
check "an id with a '.' refused"                    "Wt\\.Dot not loaded: its id \"Wt\\.Dot\" may only use ASCII letters, digits, '_' and '-'"
check "a device name as id refused"                 "con not loaded: its id \"con\" is a name Windows keeps for a device"
check "a mod.json without an id refused"            "WtNoId not loaded: mod.json: no \"id\": every mod needs one"
check "the Mods screen opened on Unpatcher"         "console: wt.modsscreen Unpatcher -> mods screen open"
# 2.5: native DLLs in a mod's folder.
check "NativeProbe switched on"                     "console: works.mod on NativeProbe -> NativeProbe switched on"
check "its native DLL not loaded as code"           "NativeProbe: npnative.dll is a native library, not .NET code"
check "... found for its DllImport (from memory)"   "NativeProbe: native answer 42 \\(code from memory\\)"
check "... in its folder"                           "NativeProbe: native library npnative found at .*NativeProbe.npnative.dll"
never "its library not searched, nothing failed"    "NativeProbe (failed|not loaded)|ProbeLib.dll: its types"
# 2.6: what isn't a mod.
never "Works' profiles folder isn't a mod"          "mods:   profiles|profiles in .* isn't a mod"
check "an empty folder: skipped"                    "mods: Empty is an empty folder \\(not a mod\\)"
never "... not listed as a mod"                     "mods:   Empty"
check "a zip extracted with its own folder"         "mods: Deep-1.0 in .* isn't a mod: the mod in it is one folder further down, in Deep-1.0/Deep"
never "... not a mod itself"                        "mods:   Deep-1.0"
check "a folder with neither mod.json nor DLL"      "mods: Junk in .* isn't a mod: a folder with no mod.json and no DLL"
check "a zip"                                       "mods: Packed.zip in .* isn't a mod: an archive, not extracted"
check "a loose DLL"                                 "mods: Loose.dll in .* isn't a mod: a DLL straight in Mods"
check "the Mods screen on Deep-1.0"                 "console: wt.modsscreen Deep-1.0 -> mods screen open"
# Mod logos on the Mods screen's card.
check "a mod's logo from mod.json \"icon\", its size named"  "mods screen: icon WtIcon: logo\.png 64x64, shown at [0-9]+x[0-9]+ px"
check "a mod without one: the Works logo"          "mods screen: icon WtOlder: the Works logo \(it has no icon\.png\)"
check "a broken icon.png: the Works logo"           "mods screen: icon WtBadIcon: the Works logo \(its icon couldn't be used\)"
n=$(grep -cE "\[Warn.*mods screen: WtBadIcon: icon .*icon\.png: not a PNG picture; the Works logo is shown" "$LOG"); [ "$n" = 1 ] && ok || bad "a broken icon.png: one warning, though its card was shown twice (found $n)"
n=$(grep -cE "mods screen: icon WtIcon: logo\.png 64x64, shown at" "$LOG"); [ "$n" = 2 ] && ok || bad "a logo is decoded once per open and scaled to the card's and the list's sizes (the screen stays open across the six cards: 1 open x 2 sizes = 2 lines; found $n)"
never "the Works logo itself loaded"               "mods screen: the Works logo: icon"
# 5: a mod built against XNA, and one looking XNA up by name: XNA 4.0's facades.
XNAS="Microsoft\\.Xna\\.Framework, Microsoft\\.Xna\\.Framework\\.Game, Microsoft\\.Xna\\.Framework\\.Graphics, Microsoft\\.Xna\\.Framework\\.Input\\.Touch, Microsoft\\.Xna\\.Framework\\.Storage, Microsoft\\.Xna\\.Framework\\.Video, Microsoft\\.Xna\\.Framework\\.Xact"
check "XNA 4.0's facades loaded"                    "mods: XNA 4.0's assemblies answered by facades forwarding to FNA: $XNAS \\([0-9]+ types\\)"
never "XNA's names go through the facades"          "is answered with FNA|XNA 4.0 facade .* not loaded|no XNA 4.0 facades"
check "the XNA-built mod ran"                       "mods: XnaMod: XNA probe: vector 3,6 from FNA"
check "XNA's Game found by assembly name (VaultVox)" "mods: XnaLookup: XNA lookup: assembly Microsoft\\.Xna\\.Framework\\.Game, Version=4\\.0\\.0\\.0, Culture=neutral, PublicKeyToken=842cf8be1de50553; Game from FNA, FNA's own: True"
check "Vector2 by its full XNA name"                "mods: XnaLookup: XNA lookup: Vector2 by its XNA name from FNA, FNA's own: True"
check "a nested type by its XNA name"               "mods: XnaLookup: XNA lookup: nested ModelBoneCollection\\+Enumerator from FNA"
check "every facade listed in GetAssemblies"        "mods: XnaLookup: XNA lookup: XNA assemblies listed: $XNAS[[:space:]]*$"     # (the log has CRLF line ends)
# mod.json "works": the lowest Works version a mod needs.
ESC_VER="$(printf '%s' "$VER" | sed 's/[.+]/\\&/g')"
check "a mod needing a newer Works refused, by name" "mods: WtNewer not loaded: needs UnderRailWorks 9\\.9\\.9 or newer \\(this is ${ESC_VER%%\\+*}"
check "an older requirement loads"                  "mods: loaded WtOlder"
check "\"works\" that isn't a version refused"     "mods: WtBadWorks not loaded: mod.json: works \"soon\" isn't a version"
check "no \"works\" refused"                          "mods: WtNoWorks not loaded: mod.json: no \"works\""
check "a dependency that doesn't parse refused"     "mods: WtBadDep not loaded: mod.json: requires: \"WorksTest < 2.0\" isn't"

check "a requirement of an earlier dev build loads" "mods: loaded WtDevOk"
if [ "$DEV" = 1 ]; then
    check "a dev build doesn't satisfy its own release" "mods: WtSame not loaded: needs UnderRailWorks ${NUM//./\\.} or newer; this is a dev build of ${NUM//./\\.} \\(${ESC_VER%%\\+*}\\): the mod needs the release \\(or write \"works\": \"${NUM//./\\.}-dev\" in its mod.json"
    PROBLEMS=19
else
    check "a release satisfies its own number"       "mods: loaded WtSame"
    PROBLEMS=18
fi
# A mod whose folder is gone is forgotten; a mod that is present but off keeps its setting and its place.
check "a gone mod forgotten, logged"                "mods: forgot WtGhostA \\(its folder is gone\\): its place in the load order and its on/off setting"
check "... the second one too"                      "mods: forgot WtGhostB \\(its folder is gone\\)"
never "... a present mod not forgotten"             "mods: forgot (WtOffKept|WtOlder|WtSame)"
INI="$M/mods.ini"
if grep -qE '^WtGhost' "$INI"; then bad "gone mods' lines left in mods.ini"; else ok; fi
grep -qx 'WtOffKept=0' "$INI" && ok || bad "a present mod that is off keeps its line in mods.ini"
grep -qx '@order=WtOlder,WtOffKept,WtSame' "$INI" && ok || bad "@order without the gone mods, the rest as they were (got: $(grep '^@order' "$INI"))"
# 2.7: told without opening the Mods screen.
check "the Mods button counts the problems"         "mods: the main menu's Mods button is red: $PROBLEMS problems"
check "a notice lists them once"                    "mods: told the player: Not loaded: [^|]*(UnderRailWorksExtra|Works|WtNewer) \\(test\\)[^|]*\\. \\| Removed UnderRailWorks' own patches .*: Unpatcher \\(test\\)\\. \\| Some of their content couldn't be added \\(the rest runs\\): Works test keys\\. \\| In the Mods folder, but not mods: Deep-1.0, Junk, Loose.dll, Packed.zip\\. \\| The Mods screen says why"
[ "$(grep -c 'mods: told the player' "$LOG")" = 1 ] && ok || bad "the notice was shown once"
echo "loader test: $pass passed, $fail failed (log: $LOG, shots: $SHOTS)"
[ $fail = 0 ]
