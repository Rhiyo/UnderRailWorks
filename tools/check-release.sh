#!/usr/bin/env bash
# Automated checks on a built dist/UnderRailWorks, run by release.sh (and fine to run by hand after ./build.sh).
# Works on temporary copies of the game folder; the real install is only read.
#   - the Linux patcher, with Mono hidden (it must be self-contained): install (found the game folder by itself from
#     its UnderRailWorks folder), re-run, simulated game update, older installs (Works' launcher in underrail.exe's
#     place; an exe patched in place as UnderRailFixes 1.x did) switched to the start files and the folder with the
#     original exe back, uninstall; the
#     original exe and sfmlnet DLLs byte for byte, nothing of ours left (the Mods folder kept, or removed when asked)
#   - the layout: underrail.exe is the original game, the start files (underrail.exe.config, UnderRailWorks.Start.dll,
#     mscoree.dll) next to it and nothing else of Works'; UnderRailWorks\ has everything else: UnderRailWorks.cache\
#     the patched game (and the patched sfmlnet DLLs: the game's own stay as they are), dotnet\ the runtime, the name
#     map, the Steam helper (never beside the stand-in mscoree.dll)
#   - the patched game calls exactly the expected set of hooks and references no XNA assembly
#   - the patched game keeps every stock TypeDef, Field and MethodDef token (src/Installer/Tokens.cs: mods for the
#     stock game recognise its version by method tokens)
#   - the Windows patcher (run with mono) produces the identical game and uninstalls too
#   - the Linux patcher's bundled Mono has no AVX
#   - the .NET Framework binaries (Windows patcher, UnderRailWorks.Start.dll, the Steam helper) use only what .NET
#     Framework 4.8's reference assemblies have (tools/refcheck: Mono's class libraries have more)
#   - no file in dist/ carries a build machine's home folder (a pdb path, a source path)
set -euo pipefail
HERE="$(cd "$(dirname "$0")/.." && pwd)"
. "$HERE/tools/env.sh"     # GAME, CECIL_DIR, NETFX_API (tools/env.sh: the repo's .env, else the defaults)
DIST="$HERE/dist/UnderRailWorks"
[ -d "$DIST" ] || { echo "no $DIST: run ./build.sh first" >&2; exit 1; }

# The stock exe: the backup if the local copy is patched.
ORIG="$GAME/underrail.exe"; [ -f "$GAME/underrail.exe.backup" ] && ORIG="$GAME/underrail.exe.backup"

WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
mcs -nologo -out:"$WORK/ListHooks.exe" -r:"$CECIL_DIR/Mono.Cecil.dll" -r:System.Core.dll "$HERE/src/Build/ListHooks.cs"
mcs -nologo -out:"$WORK/CheckTokens.exe" -r:"$CECIL_DIR/Mono.Cecil.dll" -r:System.Core.dll "$HERE/src/Build/CheckTokens.cs"
hooks() { MONO_PATH="$CECIL_DIR" mono "$WORK/ListHooks.exe" "$1"; }
fail() { echo "CHECK FAILED: $*" >&2; exit 1; }
md5() { md5sum "$1" | cut -d' ' -f1; }

# The game's managed and native DLLs (the patcher resolves references next to the exe), plus the stock exe.
# The sfmlnet DLLs as the game ships them (the .backup if a local 64-bit install changed them).
game_copy() {     # <folder> [dist folder]
    stockcopy "$1"     # tools/smoketest/gamecopy.sh: not Works' start files or other files already in the Steam folder
    cp -r "${2:-$DIST}"/. "$1/"
}
. "$HERE/tools/smoketest/gamecopy.sh"
STOCK=$(md5 "$ORIG")

EXPECTED="FixStartup.Run
FrameRate.Apply
WindowIcon.Apply"

EXPECTED64="$(printf '%s\n' "$EXPECTED" "FixMusic.Create" "FixMusic.Dispose" "FixMusic.Play" "FixMusic.SetLoop" "FixMusic.SetPitch" "FixMusic.SetVolume" "FixMusic.Status" "FixMusic.Stop" "FnaMode.SaveTypeName" "FnaMode.SavedName" "FnaMode.WrittenAssembly" "FnaMode.WrittenTypeName" "FnaWindow.Form" "GalaxyBridge..ctor" "FnaWindow.GetBorderStyle" "FnaWindow.GetHeight" "FnaWindow.GetLocation" "FnaWindow.GetWidth" "FnaWindow.Hwnd" "FnaWindow.SetBorderStyle" "FnaWindow.SetLocation" "FnaWindow.SetStartPosition" "SteamBridge.ClearAchievement" "SteamBridge.IncrementStat" "SteamBridge.InitSteam" "SteamBridge.IsOnSteamDeck" "SteamBridge.IsRunningOnWine" "SteamBridge.ResetAllStats" "SteamBridge.SetAchievement" "SteamBridge.ShowKeyboard" "SteamBridge.ShutdownSteam" | LC_ALL=C sort)"
SFML="sfmlnet-audio-2.dll sfmlnet-window-2.dll"
sfml_sums() { (cd "$1" && md5sum $SFML); }
xna_refs() { MONO_PATH="$CECIL_DIR" mono "$WORK/ListRefs.exe" "$1" | grep -c "^Microsoft.Xna" || true; }
cat > "$WORK/ListRefs.cs" <<'CS'
class P { static void Main(string[] a) { foreach (var r in Mono.Cecil.ModuleDefinition.ReadModule(a[0]).AssemblyReferences) System.Console.WriteLine(r.Name); } }
CS
mcs -nologo -out:"$WORK/ListRefs.exe" -r:"$CECIL_DIR/Mono.Cecil.dll" "$WORK/ListRefs.cs"
nomono() { bwrap --ro-bind / / --bind "$WORK" "$WORK" --tmpfs /usr/lib/mono --tmpfs /etc/mono --dev /dev --proc /proc "$@" </dev/null; }
START_FILES="underrail.exe.config UnderRailWorks.Start.dll mscoree.dll"
layout() {     # <folder> <what>: an installed folder looks right
    [ "$(md5 "$1/underrail.exe")" = "$STOCK" ] || fail "$2: underrail.exe is not the original game"
    [ ! -e "$1/underrail.exe.backup" ] || fail "$2: a backup of the exe was left (the original stays in place)"
    for f in $START_FILES; do [ "$(md5 "$1/$f")" = "$(md5 "$DIST/$f")" ] || fail "$2: start file $f missing or not the build's"; done
    local w="$1/UnderRailWorks"
    [ -f "$w/UnderRailWorks.cache/UnderRail.Game.exe" ] && [ ! -e "$1/UnderRail.Game.exe" ] && [ -f "$w/dotnet/dotnet.exe" ] && [ -d "$w/dotnet/shared/Microsoft.WindowsDesktop.App" ] || fail "$2: game or runtime missing"
    for f in UnderRailWorks.dll UnderRailWorks.xml UnderRailWorks-names.tsv UnderrailSteamHost.exe UnderRailLauncher.exe FNA.dll x64/FNA3D.dll README.md logo.png; do [ -f "$w/$f" ] || fail "$2: UnderRailWorks/$f missing"; done
    [ ! -e "$w/mscoree.dll" ] || fail "$2: a stand-in mscoree.dll beside the Steam helper"
    for f in UnderRailWorks.dll UnderRailLauncher.exe UnderrailSteamHost.exe FNA.dll NVorbis.dll 0Harmony.dll Mono.Cecil.dll UnderRailWorks-names.tsv README.md logo.png UnderRailWorks.cache dotnet x64 linux; do
        [ ! -e "$1/$f" ] || fail "$2: $f in the game folder (belongs in UnderRailWorks/)"
    done
    [ ! -e "$1/Mods/WallVision" ] || fail "$2: Works installed a mod (mods are released on their own)"
}
uninstalled() {     # <folder> <what>
    [ "$(md5 "$1/underrail.exe")" = "$STOCK" ] || fail "$2: uninstall didn't restore the original exe"
    [ "$(sfml_sums "$1")" = "$SFML_STOCK" ] || fail "$2: uninstall didn't restore the sfmlnet DLLs"
    ls "$1"/*.backup >/dev/null 2>&1 && fail "$2: uninstall left backups"
    for f in $START_FILES; do [ ! -e "$1/$f" ] || fail "$2: uninstall left the start file $f"; done
    [ ! -e "$1/UnderRail.Game.exe" ] && [ ! -e "$1/UnderRailWorks.cache" ] && [ ! -e "$1/dotnet" ] && [ ! -e "$1/UnderRailLauncher.exe" ] || fail "$2: uninstall left the game copy, launcher or runtime"
    [ ! -e "$1/UnderRailWorks" ] || fail "$2: uninstall left the UnderRailWorks folder ($(cd "$1/UnderRailWorks" && find . | head -3 | tr '\n' ' '))"
}

echo "== Linux patcher (Mono hidden)"
X="$WORK/linux"; game_copy "$X"
SFML_STOCK="$(sfml_sums "$X")"
nomono "$X/UnderRailWorks/underrailworks-patcher" >/dev/null || fail "install (no folder given: the one above its UnderRailWorks folder)"
layout "$X" install
diff <(echo "$EXPECTED64") <(hooks "$X/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe") >/dev/null || { diff <(echo "$EXPECTED64") <(hooks "$X/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe") >&2; fail "the patched game's hooks differ from the expected set"; }
[ "$(xna_refs "$X/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe")" = 0 ] || fail "the patched game still references XNA"
[ "$(xna_refs "$X/UnderRailWorks/UnderRailWorks.dll")" = 0 ] || fail "UnderRailWorks.dll references XNA"
MONO_PATH="$CECIL_DIR" mono "$WORK/CheckTokens.exe" "$ORIG" "$X/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe" >"$WORK/tokens.txt" || { cat "$WORK/tokens.txt" >&2; fail "the patched game's stock metadata tokens moved"; }
[ "$(sfml_sums "$X")" = "$SFML_STOCK" ] || fail "the game's sfmlnet DLLs were changed (the patched ones belong in the cache)"
for f in $SFML; do [ -f "$X/UnderRailWorks/UnderRailWorks.cache/$f" ] && [ "$(md5 "$X/UnderRailWorks/UnderRailWorks.cache/$f")" != "$(echo "$SFML_STOCK" | grep " $f" | cut -d' ' -f1)" ] || fail "no patched $f in the cache"; done
FIRST=$(md5 "$X/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe")
nomono "$X/UnderRailWorks/underrailworks-patcher" "$X" >/dev/null || fail "re-run"
[ "$(md5 "$X/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe")" = "$FIRST" ] || fail "re-running the patcher changed the result (patches stacking?)"
layout "$X" re-run
cp "$ORIG" "$X/underrail.exe"          # a game update / Verify files writes the exe again
nomono "$X/UnderRailWorks/underrailworks-patcher" "$X" >/dev/null || fail "patch after game update"
layout "$X" "after a game update"
[ "$(md5 "$X/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe")" = "$FIRST" ] || fail "after a game update: a different patched game"
cp "$ORIG" "$X/underrail.exe.backup"; cp "$DIST/UnderRailWorks/UnderRailLauncher.exe" "$X/underrail.exe"     # an install made before the start files
nomono "$X/UnderRailWorks/underrailworks-patcher" "$X" >/dev/null || fail "switch an older install to the start files"
layout "$X" "an older install switched to the start files"
cp "$ORIG" "$X/underrail.exe.backup"; cp "$X/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe" "$X/underrail.exe"     # an exe patched in place (as UnderRailFixes 1.x did)
nomono "$X/UnderRailWorks/underrailworks-patcher" "$X" >/dev/null || fail "install over a patched exe"
layout "$X" "over a patched exe"
mkdir -p "$X/Mods/Some"; echo '{ "id": "Some", "works": "0.0.1" }' > "$X/Mods/Some/mod.json"
nomono "$X/UnderRailWorks/underrailworks-patcher" "$X" --uninstall >/dev/null || fail "uninstall"
uninstalled "$X" Linux
[ -f "$X/Mods/Some/mod.json" ] || fail "uninstall removed the Mods folder (only --remove-mods does)"
echo "   ok: install, re-run, game update, an older install, over a patched exe, uninstall; $(echo "$EXPECTED64" | wc -l) hooks, no XNA references, $(cut -d' ' -f1 "$WORK/tokens.txt") stock tokens kept"

echo "== another mod's underrail.exe.config (a mod for the stock game ships its own)"
# Works' download extracted into the game folder, then the other mod's config copied over Works' one; the patcher keeps
# it as underrail.exe.config.<its manager>.backup and writes Works' (built into the patcher); --uninstall deletes only
# Works' config and puts the other back while its DLL is there (src/Installer/OtherConfig.cs).
Z="$WORK/otherconfig"; game_copy "$Z"
OTHER='<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <runtime>
    <appDomainManagerAssembly value="SomeMod, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null" />
    <appDomainManagerType value="SomeMod.Manager" />
  </runtime>
</configuration>'
KEPT="$Z/underrail.exe.config.SomeMod.backup"
otherconfig() { printf '%s\n' "$OTHER" > "$Z/underrail.exe.config"; }
otherconfig; echo dll > "$Z/SomeMod.dll"
nomono "$Z/UnderRailWorks/underrailworks-patcher" "$Z" >"$WORK/other.txt" || { cat "$WORK/other.txt" >&2; fail "install over another mod's config"; }
layout "$Z" "over another mod's config"
[ "$(cat "$KEPT" 2>/dev/null)" = "$OTHER" ] || fail "another mod's config wasn't kept as $(basename "$KEPT")"
grep -q "SomeMod.dll" "$WORK/other.txt" && grep -q "only one can own it" "$WORK/other.txt" && grep -q "$(basename "$KEPT")" "$WORK/other.txt" || { cat "$WORK/other.txt" >&2; fail "the patcher didn't say it kept another mod's config"; }
nomono "$Z/UnderRailWorks/underrailworks-patcher" "$Z" >"$WORK/other2.txt" || fail "re-run over a kept config"
[ "$(cat "$KEPT")" = "$OTHER" ] && [ "$(ls "$Z"/underrail.exe.config.*.backup | wc -l)" = 1 ] && ! grep -q "kept as" "$WORK/other2.txt" || fail "re-run: the kept config changed or Works' own was kept too"
nomono "$Z/UnderRailWorks/underrailworks-patcher" "$Z" --uninstall >"$WORK/other3.txt" || fail "uninstall with a kept config"
[ "$(cat "$Z/underrail.exe.config")" = "$OTHER" ] && [ ! -e "$KEPT" ] || fail "uninstall didn't put the other mod's config back"
grep -q "Put back underrail.exe.config" "$WORK/other3.txt" || fail "uninstall didn't say it put the config back"
# Its DLL gone by then: the config stays kept aside (it would stop the game from starting), and the player is told.
rm "$Z/underrail.exe.config"; game_copy "$Z"; otherconfig
nomono "$Z/UnderRailWorks/underrailworks-patcher" "$Z" >/dev/null || fail "install over another mod's config (2)"
rm "$Z/SomeMod.dll"
nomono "$Z/UnderRailWorks/underrailworks-patcher" "$Z" --uninstall >"$WORK/other4.txt" || fail "uninstall with a kept config, its DLL gone"
[ ! -e "$Z/underrail.exe.config" ] && [ "$(cat "$KEPT")" = "$OTHER" ] && grep -q "didn't put it back" "$WORK/other4.txt" || fail "uninstall put back a config whose DLL is gone, or didn't say"
rm "$KEPT"; uninstalled "$Z" "a kept config, its DLL gone"
# The other mod's config copied over Works' after the install: uninstall leaves it.
game_copy "$Z"
nomono "$Z/UnderRailWorks/underrailworks-patcher" "$Z" >/dev/null || fail "install (3)"
otherconfig
nomono "$Z/UnderRailWorks/underrailworks-patcher" "$Z" --uninstall >"$WORK/other5.txt" || fail "uninstall with another mod's config in place"
[ "$(cat "$Z/underrail.exe.config")" = "$OTHER" ] && grep -q "Kept underrail.exe.config" "$WORK/other5.txt" || fail "uninstall deleted another mod's config"
rm "$Z/underrail.exe.config"; uninstalled "$Z" "another mod's config in place"
echo "   ok: kept beside Works' and said so, put back by uninstall (only while its DLL is there), never deleted"

echo "== Windows patcher (run with mono)"
Y="$WORK/windows"; game_copy "$Y"
(cd "$Y/UnderRailWorks" && mono UnderRailWorks-Patcher.exe </dev/null >/dev/null) || fail "Windows patcher install (from its UnderRailWorks folder, no folder given)"
layout "$Y" "Windows patcher"
[ "$(md5 "$Y/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe")" = "$FIRST" ] || fail "the Windows and Linux patchers produce different games"
mkdir -p "$Y/Mods/Some"
(cd "$Y/UnderRailWorks" && mono UnderRailWorks-Patcher.exe --uninstall --remove-mods </dev/null >/dev/null) || fail "Windows patcher uninstall"
uninstalled "$Y" Windows
[ ! -e "$Y/Mods" ] || fail "--remove-mods left the Mods folder"
echo "   ok: same patched game as Linux, uninstall (and --remove-mods) restores the originals"

echo "== Linux patcher: baseline x86-64 (no AVX/AVX2/AVX-512, which not every CPU has)"
for f in "$DIST"/UnderRailWorks/linux/*.bin "$DIST"/UnderRailWorks/linux/*.so; do
    n=$(objdump -d --no-show-raw-insn "$f" | grep -c -E '%[yz]mm[0-9]' || true)
    [ "$n" = 0 ] || fail "$(basename "$f") uses AVX/AVX-512 instructions ($n): it was built from a CPU-specific Mono"
done
echo "   ok"
echo "== Windows native DLLs: only imports Windows has in the box (no compiler or Visual C++ runtime DLL to ship)"
for f in "$DIST/mscoree.dll" "$DIST"/UnderRailWorks/x64/*.dll; do
    imports="$(objdump -p "$f" | sed -n 's/.*DLL Name: //p' | sort -u)"
    [ -n "$imports" ] || fail "$(basename "$f"): no import table read"
    extra="$(grep -i -E '^(libgcc|libwinpthread|libstdc\+\+|libssp|vcruntime|msvcp|msvcr[0-9]|ucrtbased|vcomp)' <<<"$imports" || true)"
    [ -z "$extra" ] || fail "$(basename "$f") imports $(echo $extra): a runtime DLL players don't have (link it statically, or use the upstream build)"
done
echo "   ok"
echo "== .NET Framework binaries: every framework type and member they use is in .NET Framework 4.8"
mcs -nologo -out:"$WORK/RefCheck.exe" -r:"$CECIL_DIR/Mono.Cecil.dll" "$HERE/tools/refcheck/RefCheck.cs"
# Every managed file of the release that .NET Framework loads on Windows: the start file, the patcher with the
# Mono.Cecil.dll it loads, the Steam helper. (The rest runs on the bundled .NET 10 only.) A distribution's Mono.Cecil
# fails here (Array.Reverse<T>), which is why the build ships NuGet's.
MONO_PATH="$CECIL_DIR" mono "$WORK/RefCheck.exe" "$NETFX_API" "$DIST/UnderRailWorks/UnderRailWorks-Patcher.exe" \
    "$DIST/UnderRailWorks/Mono.Cecil.dll" "$DIST/UnderRailWorks.Start.dll" "$DIST/UnderRailWorks/UnderrailSteamHost.exe" | sed 's/^/   /' \
    || fail "a .NET Framework binary uses something .NET Framework 4.8 doesn't have (above): build it against $NETFX_API"
echo "   ok"
echo "== Mono.Cecil.dll: the official NuGet build, and what the patcher was compiled against"
echo "5b39caf5c7e489336a1c9585cfa89adfa12682887b799cc3e21e10ce9484e57d  $DIST/UnderRailWorks/Mono.Cecil.dll" | sha256sum -c --quiet - \
    || fail "the shipped Mono.Cecil.dll isn't Mono.Cecil 0.11.1's lib/net40 from NuGet (build.sh fetches it into lib/cecil)"
for f in UnderRailWorks-Patcher.exe UnderRailWorks.dll; do
    refs="$(monodis --assemblyref "$DIST/UnderRailWorks/$f" | grep -A4 'Name=Mono.Cecil' || true)"
    grep -qi '50 CE BF 1C CE B9 D0 5E' <<<"$refs" \
        || fail "$f wasn't compiled against the shipped Mono.Cecil.dll (public key token 50cebf1cceb9d05e)"
done
echo "   ok"
echo "== Win32 manifests: asInvoker in the patcher and the Steam helper (no installer detection), DPI awareness in the launcher"
for f in UnderRailWorks-Patcher.exe UnderrailSteamHost.exe UnderRailLauncher.exe; do
    grep -qa 'requestedExecutionLevel level="asInvoker"' "$DIST/UnderRailWorks/$f" || fail "$f has no asInvoker manifest (src/Release/program.manifest, src/Launcher/app.manifest)"
    grep -qa '8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a' "$DIST/UnderRailWorks/$f" || fail "$f's manifest doesn't name Windows 10/11 (supportedOS)"
done
grep -qa 'PerMonitorV2' "$DIST/UnderRailWorks/UnderRailLauncher.exe" || fail "UnderRailLauncher.exe's manifest has no PerMonitorV2 DPI awareness (src/Launcher/app.manifest)"
grep -qa 'longPathAware' "$DIST/UnderRailWorks/UnderRailLauncher.exe" || fail "UnderRailLauncher.exe's manifest has no longPathAware"
echo "   ok"
echo "== dist/: no build machine's home folder in any file"
# Upstream CI paths (/home/runner/... in 0Harmony.dll, as Harmony's own release ships it) and the doc text "/home/..."
# are allowed; anything else under /home/, the build user's $HOME, or a UTF-16 /home/ (a .NET resource or pdb path) is
# a leaked build path: fix it where that file is built (dotnet: DebugType none / PathMap; mcs: -pathmap; gcc:
# -ffile-prefix-map).
leaks=$( { grep -rlaP '/home/(?!runner/|\.\.\.)' "$HERE/dist" || true
           grep -rlaP '/\x00h\x00o\x00m\x00e\x00/\x00' "$HERE/dist" || true
           if [ ${#HOME} -gt 1 ]; then grep -rlaF "$HOME" "$HERE/dist" || true; fi; } | sort -u)
[ -z "$leaks" ] || fail "build paths in: $(echo $leaks)"
echo "   ok"
echo "== no .env (machine paths) in dist/ or a release zip"
envs="$(find "$HERE/dist" -name .env 2>/dev/null)"
for z in "$HERE"/dist/release/*.zip; do
    if [ -f "$z" ] && unzip -Z1 "$z" | grep -E '(^|/)\.env$' >/dev/null; then envs="$envs $z"; fi
done
[ -z "${envs// /}" ] || fail ".env in: $envs"
echo "   ok"
echo "All checks passed."
