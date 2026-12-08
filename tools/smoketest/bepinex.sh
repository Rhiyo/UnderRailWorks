#!/usr/bin/env bash
# Mods made for the stock game (docs/BepInEx.md; src/Runtime/ForeignMods.cs, ModCompat.cs, src/BepInEx): test plugins
# built here from tools/smoketest/bepinex/*.cs against Works' BepInEx stand-in and a compile-time HarmonyX stub, as
# plugins for the stock game are (32-bit only, BepInEx 6 + HarmonyX names), in a plugin package's layout
# (Mods/BepTest/plugins/: subfolders are read).
#   BepTestA   two plugin classes in one DLL (each its own mod), ConfigFile.Bind + SettingChanged + the .cfg file,
#              BasePlugin.HarmonyInstance ("BepInEx.Plugin.<GUID>") + PatchAll(Type), HarmonyX's Harmony.CreateAndPatchAll
#              and UnpatchSelf (ModCompat maps them), Assembly.Location of itself (loaded from memory) and of the game
#              (the game folder's underrail.exe), a log listener's Source, a .NET Framework-only method left out and noted.
#   BepTestB   beside it, [BepInDependency] on both of A's GUIDs (read with no BepInEx files in the game folder) and A's
#              classes used directly: the one shared copy whose Load ran.
#   BepTestBad HarmonyX's static Harmony.UnpatchAll(): refused before loading, the member named (ModCheck).
#   WtLauncher a launcher exe (loads underrail, starts it through Assembly.EntryPoint): its Main runs once, its game
#              start answered by Works.
#   WtGameLauncher the same exe beside underrail.exe: starts switched off (any .NET tool there could look like one).
#   WtTwin     a launcher patching with BepTestA's GUID as its Harmony id: the same mod as that plugin, not run, why said.
# One start, to the main menu.
# Usage: tools/smoketest/bepinex.sh   (after ./build.sh)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
SKILL="$REPO/.claude/skills/run-underrail/scripts"
DIST="$REPO/dist/UnderRailWorks"; MODS="$REPO/build/Mods"
. "$HERE/../env.sh"     # GAME, NETFX_API... (tools/env.sh: the repo's .env, else the defaults)
WORK="${WORK:-$CACHE/bepinex}"
export TEST_GAME="$WORK/game" RUN=bepinex
BEP="$DIST/UnderRailWorks/bepinex"
[ -f "$BEP/BepInEx.Core.dll" ] && [ -f "$REPO/build/ref/underrail.exe" ] || { echo "run ./build.sh first" >&2; exit 1; }
# The test plugins, built against the .NET Framework 4.8 reference assemblies as the stock game's mods are.
B="$WORK/build"; rm -rf "$B"; mkdir -p "$B/hx"
API="$NETFX_API"; NETFX=(-nostdlib -r:"$API/mscorlib.dll" -r:"$API/System.dll" -r:"$API/System.Core.dll")
mcs -nologo -target:library "${NETFX[@]}" -out:"$B/hx/0Harmony.dll" "$HERE/bepinex/HarmonyX.cs" || exit 1
PREF=(-nologo -nowarn:1701,1702,1705 -platform:x86 "${NETFX[@]}" -r:"$BEP/BepInEx.Core.dll" -r:"$BEP/BepInEx.NET.Common.dll" -r:"$B/hx/0Harmony.dll")
mcs "${PREF[@]}" -target:library -out:"$B/BepTestA.dll" "$HERE/bepinex/BepTestA.cs" || exit 1
mcs "${PREF[@]}" -target:library -r:"$B/BepTestA.dll" -out:"$B/BepTestB.dll" "$HERE/bepinex/BepTestB.cs" || exit 1
mcs "${PREF[@]}" -target:library -out:"$B/BepTestBad.dll" "$HERE/bepinex/BepTestBad.cs" || exit 1
mcs -nologo -nowarn:1701,1702,1705 -platform:x86 "${NETFX[@]}" -r:"$REPO/build/ref/underrail.exe" -r:"$REPO/lib/fna/FNA.dll" -out:"$B/WtLauncher.exe" "$HERE/bepinex/Launcher.cs" || exit 1
mcs -nologo -nowarn:1701,1702,1705 -platform:x86 "${NETFX[@]}" -r:"$REPO/build/ref/underrail.exe" -r:"$REPO/lib/fna/FNA.dll" -r:"$B/hx/0Harmony.dll" -out:"$B/WtTwin.exe" "$HERE/bepinex/Twin.cs" || exit 1

. "$HERE/gamecopy.sh"
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1
gamecopy "$TEST_GAME" || exit 1
M="$TEST_GAME/Mods"
mkdir -p "$M/BepTest/plugins" "$M/BepTestBad" "$M/WtLauncher" "$M/WtTwin"
cp "$B/BepTestA.dll" "$B/BepTestB.dll" "$M/BepTest/plugins/"; cp "$B/BepTestBad.dll" "$M/BepTestBad/"; cp "$B/WtLauncher.exe" "$M/WtLauncher/"; cp "$B/WtTwin.exe" "$M/WtTwin/"
cp "$B/WtLauncher.exe" "$TEST_GAME/WtGameLauncher.exe"     # beside underrail.exe: starts switched off
LOG="$TEST_GAME/UnderRailWorks/UnderRailWorks.log"
waitfor() { local n=0; until grep -qE "$2" "$1" 2>/dev/null || [ $n -ge ${3:-60} ]; do sleep 1; n=$((n+1)); done; }
timeout 100 "$SKILL/launch.sh" 1280 720 >/dev/null 2>&1
waitfor "$LOG" "mods: [0-9]+ of [0-9]+ installed loaded" 150; sleep 3
timeout 60 "$SKILL/stop.sh" >/dev/null 2>&1

pass=0; fail=0
ok() { pass=$((pass+1)); }; bad() { fail=$((fail+1)); echo "FAIL: $1"; }
check() { if grep -qE "$2" "$LOG" 2>/dev/null; then ok; else bad "$1 (expected: $2)"; fi; }
never() { if grep -qE "$2" "$LOG" 2>/dev/null; then bad "$1 (found: $(grep -m1 -E "$2" "$LOG" | cut -c1-160))"; else ok; fi; }
check "both plugin classes of one DLL are mods"     "mods: loaded works_test_bepa .*BepInEx plugin"
check "... the second one"                          "bepinex: Bep Test A2: bepa2: loaded"
check "Config.Bind, SettingChanged, the .cfg file"  "bepinex: Bep Test A: bepa: config Count=5 changed=1 file=True"
[ -f "$TEST_GAME/BepInEx/config/works.test.bepa.cfg" ] && ok || bad "the .cfg file in BepInEx/config"
check "a log listener gets the source"              "bepa: listener source=Bep Test A"
check "HarmonyInstance's id as BepInEx gives it"    "bepa: harmony id=BepInEx.Plugin.works.test.bepa"
check "PatchAll(Type), CreateAndPatchAll, UnpatchSelf" "bepa: patched 2 20 works.test.bepa.cap unpatchself 200->100"
check "Assembly.Location: its file; the game's underrail.exe beside data" "bepa: location BepTestA.dll exists=True; game underrail.exe data=True"
check "a .NET Framework-only method left out, noted" "adapted for Works .*left out, .NET Framework only: BepTest.PluginA.Framework"
check "... and the rest runs"                       "bepa: framework-only method returned null"
check "a left-out constructor and iterator throw"  "bepa: constructor throws, iterator throws"
check "... noted as probably not working: the constructor" "can't run on .NET 10 \\(the mod probably won't work\\): .*Half\\.\\.ctor \\(a constructor\\)"
check "... and the iterator"                        "can't run on .NET 10 \\(the mod probably won't work\\): .*MoveNext \\(an async or iterator method\\)"
check "[BepInDependency] read, B after A, A's one copy" "bepinex: Bep Test B: bepb: sees A True, A2 True"
never "no second copy of A loaded for B"            "works_test_bepb: BepTestA.dll loaded when it was asked for"
check "the unsupported HarmonyX member: refused, named" "mods: works_test_bepbad not loaded.*Harmony \\(HarmonyX\\) that Works' Harmony doesn't have yet: 0Harmony: Harmony.UnpatchAll"
never "... its Load never ran"                      "bepbad: loaded"
check "the launcher ran inside the game"            "mods: loaded WtLauncher .*launcher"
check "... its game start answered"                 "mods: a launcher mod started the game: Works runs it already"
[ "$(cat "$TEST_GAME/wtlauncher.txt" 2>/dev/null)" = "ran True tb" ] && ok || bad "the launcher's Main ran (wtlauncher.txt: $(cat "$TEST_GAME/wtlauncher.txt" 2>/dev/null))"
[ "$(grep -c "a launcher mod started the game" "$LOG")" = 1 ] && ok || bad "the launcher ran once"
check "a launcher that is a plugin's twin isn't run" "mods: WtTwin not loaded: the same mod as the BepInEx plugin Bep Test A \\(both patch with Harmony id works.test.bepa\\): only the plugin runs; remove WtTwin.exe"
[ -f "$TEST_GAME/wttwin.txt" ] && bad "the twin launcher's Main ran" || ok
check "a launcher in the game folder starts switched off" "mods: WtGameLauncher starts switched off"
never "no plugin failed"                            "mods: works_test_bep[a-z0-9]* failed"
if grep -q "helper: InitSteam -> 1" "$LOG"; then bad "connected to Steam (test runs must not)"; else ok; fi
echo "bepinex test: $pass passed, $fail failed (log: $LOG)"
[ "$fail" -eq 0 ]
