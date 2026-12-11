#!/usr/bin/env bash
# Automated checks on a built dist/UnderRailWorks, run by release.sh (and fine to run by hand after ./build.sh).
# Works on temporary copies of the game folder; the real install is only read.
#   - installing is copying (docs/internal/install-method.md): dist copied into a stock copy, then the patched game
#     built as the launcher builds it at the first start (UnderRailWorks.Patching.dll's EnsureCache, run on Mono by
#     build/EnsureCache.exe); built again it is up to date; a game update (the exe written
#     again) rebuilds the same game; uninstalling (deleting the start files and the UnderRailWorks folder) leaves the
#     game folder as it was, byte for byte (nothing of Works' was written beside the game)
#   - an underrail.exe still patched by UnderRailFixes (it references UnderrailFix) isn't patched: the build refuses
#     with the message the launcher shows (Patcher.FixesMessage)
#   - the layout: underrail.exe is the original game, the start files (underrail.exe.config, UnderRailWorks.Start.dll,
#     mscoree.dll) next to it and nothing else of Works'; UnderRailWorks\ has everything else: UnderRailWorks.cache\
#     the patched game (and the patched sfmlnet DLLs: the game's own stay as they are), dotnet\ the runtime, the name
#     map, the Steam helper (never beside the stand-in mscoree.dll); no patcher program or Linux bundle
#   - the patched game calls exactly the expected set of hooks and references no XNA assembly
#   - the patched game keeps every stock TypeDef, Field and MethodDef token (src/Installer/Tokens.cs: mods for the
#     stock game recognise its version by method tokens)
#   - the .NET Framework binaries (UnderRailWorks.Start.dll, the Steam helper) and the patching library with its
#     Mono.Cecil.dll use only what .NET Framework 4.8's reference assemblies have (tools/refcheck: Mono's class
#     libraries have more)
#   - no file in dist/ carries a build machine's home folder (a pdb path, a source path)
set -euo pipefail
HERE="$(cd "$(dirname "$0")/.." && pwd)"
. "$HERE/tools/env.sh"     # GAME, CECIL_DIR, NETFX_API (tools/env.sh: the repo's .env, else the defaults)
DIST="$HERE/dist/UnderRailWorks"
[ -d "$DIST" ] || { echo "no $DIST: run ./build.sh first" >&2; exit 1; }

ORIG="$GAME/underrail.exe"     # the stock exe
[ -f "$HERE/build/EnsureCache.exe" ] || { echo "no build/EnsureCache.exe: run ./build.sh first" >&2; exit 1; }

WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
mcs -nologo -out:"$WORK/ListHooks.exe" -r:"$CECIL_DIR/Mono.Cecil.dll" -r:System.Core.dll "$HERE/src/Build/ListHooks.cs"
mcs -nologo -out:"$WORK/CheckTokens.exe" -r:"$CECIL_DIR/Mono.Cecil.dll" -r:System.Core.dll "$HERE/src/Build/CheckTokens.cs"
hooks() { MONO_PATH="$CECIL_DIR" mono "$WORK/ListHooks.exe" "$1"; }
fail() { echo "CHECK FAILED: $*" >&2; exit 1; }
md5() { md5sum "$1" | cut -d' ' -f1; }

# stockcopy: the game's managed and native DLLs (the patching resolves references next to the exe), plus the stock exe.
. "$HERE/tools/smoketest/gamecopy.sh"
STOCK=$(md5 "$ORIG")

EXPECTED="FixStartup.Run
FrameRate.Apply
WindowIcon.Apply"

EXPECTED64="$(printf '%s\n' "$EXPECTED" "FixMusic.Create" "FixMusic.Dispose" "FixMusic.Play" "FixMusic.SetLoop" "FixMusic.SetPitch" "FixMusic.SetVolume" "FixMusic.Status" "FixMusic.Stop" "FnaMode.SaveTypeName" "FnaMode.SavedName" "FnaMode.WrittenAssembly" "FnaMode.WrittenTypeName" "FnaWindow.Form" "GalaxyBridge..ctor" "FnaWindow.GetBorderStyle" "FnaWindow.GetHeight" "FnaWindow.GetLocation" "FnaWindow.GetWidth" "FnaWindow.Hwnd" "FnaWindow.SetBorderStyle" "FnaWindow.SetLocation" "FnaWindow.SetStartPosition" "FrameworkGZip.Open" "SteamBridge.ClearAchievement" "SteamBridge.IncrementStat" "SteamBridge.InitSteam" "SteamBridge.IsOnSteamDeck" "SteamBridge.IsRunningOnWine" "SteamBridge.ResetAllStats" "SteamBridge.SetAchievement" "SteamBridge.ShowKeyboard" "SteamBridge.ShutdownSteam" | LC_ALL=C sort)"
SFML="sfmlnet-audio-2.dll sfmlnet-window-2.dll"
sfml_sums() { (cd "$1" && md5sum $SFML); }
xna_refs() { MONO_PATH="$CECIL_DIR" mono "$WORK/ListRefs.exe" "$1" | grep -c "^Microsoft.Xna" || true; }
cat > "$WORK/ListRefs.cs" <<'CS'
class P { static void Main(string[] a) { foreach (var r in Mono.Cecil.ModuleDefinition.ReadModule(a[0]).AssemblyReferences) System.Console.WriteLine(r.Name); } }
CS
mcs -nologo -out:"$WORK/ListRefs.exe" -r:"$CECIL_DIR/Mono.Cecil.dll" "$WORK/ListRefs.cs"
START_FILES="underrail.exe.config UnderRailWorks.Start.dll mscoree.dll"
ensure() { MONO_PATH="$CECIL_DIR" mono "$HERE/build/EnsureCache.exe" "$1"; }     # <game folder>: the launcher's cache build
tree_sums() { (cd "$1" && find . -path ./data -prune -o -type f -print0 | LC_ALL=C sort -z | xargs -0 md5sum); }
layout() {     # <folder> <what>: an installed folder looks right
    [ "$(md5 "$1/underrail.exe")" = "$STOCK" ] || fail "$2: underrail.exe is not the original game"
    for f in $START_FILES; do [ "$(md5 "$1/$f")" = "$(md5 "$DIST/$f")" ] || fail "$2: start file $f missing or not the build's"; done
    local w="$1/UnderRailWorks"
    [ -f "$w/UnderRailWorks.cache/UnderRail.Game.exe" ] && [ ! -e "$1/UnderRail.Game.exe" ] && [ -f "$w/dotnet/dotnet.exe" ] && [ -d "$w/dotnet/shared/Microsoft.WindowsDesktop.App" ] || fail "$2: game or runtime missing"
    for f in UnderRailWorks.dll UnderRailWorks.Patching.dll Mono.Cecil.dll UnderRailWorks.xml UnderRailWorks-names.tsv UnderrailSteamHost.exe UnderRailLauncher.exe FNA.dll x64/FNA3D.dll xna/Microsoft.Xna.Framework.dll xna/Microsoft.Xna.Framework.Game.dll README.md logo.png; do [ -f "$w/$f" ] || fail "$2: UnderRailWorks/$f missing"; done
    for f in UnderRailWorks-Patcher.exe underrailworks-patcher linux; do [ ! -e "$w/$f" ] || fail "$2: UnderRailWorks/$f (no patcher program or Linux bundle ships)"; done
    [ ! -e "$w/mscoree.dll" ] || fail "$2: a stand-in mscoree.dll beside the Steam helper"
    for f in UnderRailWorks.dll UnderRailWorks.Patching.dll UnderRailLauncher.exe UnderrailSteamHost.exe FNA.dll NVorbis.dll 0Harmony.dll Mono.Cecil.dll UnderRailWorks-names.tsv README.md logo.png UnderRailWorks.cache dotnet x64 xna Microsoft.Xna.Framework.dll; do
        [ ! -e "$1/$f" ] || fail "$2: $f in the game folder (belongs in UnderRailWorks/)"
    done
    [ ! -e "$1/Mods/WallVision" ] || fail "$2: Works installed a mod (mods are released on their own)"
}

echo "== install by copying, the patched game built as the launcher builds it"
X="$WORK/game"; stockcopy "$X"
BEFORE="$(tree_sums "$X")"
SFML_STOCK="$(sfml_sums "$X")"
cp -r "$DIST"/. "$X/"
ensure "$X" > "$WORK/ensure.txt" || { cat "$WORK/ensure.txt" >&2; fail "the patched game wasn't built"; }
grep -qx built "$WORK/ensure.txt" || { cat "$WORK/ensure.txt" >&2; fail "the first build didn't say built"; }
layout "$X" install
CACHE="$X/UnderRailWorks/UnderRailWorks.cache"
diff <(echo "$EXPECTED64") <(hooks "$CACHE/UnderRail.Game.exe") >/dev/null || { diff <(echo "$EXPECTED64") <(hooks "$CACHE/UnderRail.Game.exe") >&2; fail "the patched game's hooks differ from the expected set"; }
[ "$(xna_refs "$CACHE/UnderRail.Game.exe")" = 0 ] || fail "the patched game still references XNA"
[ "$(xna_refs "$X/UnderRailWorks/UnderRailWorks.dll")" = 0 ] || fail "UnderRailWorks.dll references XNA"
MONO_PATH="$CECIL_DIR" mono "$WORK/CheckTokens.exe" "$ORIG" "$CACHE/UnderRail.Game.exe" >"$WORK/tokens.txt" || { cat "$WORK/tokens.txt" >&2; fail "the patched game's stock metadata tokens moved"; }
[ "$(sfml_sums "$X")" = "$SFML_STOCK" ] || fail "the game's sfmlnet DLLs were changed (the patched ones belong in the cache)"
for f in $SFML; do [ -f "$CACHE/$f" ] && [ "$(md5 "$CACHE/$f")" != "$(echo "$SFML_STOCK" | grep " $f" | cut -d' ' -f1)" ] || fail "no patched $f in the cache"; done
FIRST=$(md5 "$CACHE/UnderRail.Game.exe")
ensure "$X" > "$WORK/ensure.txt" || fail "second build"
grep -qx "up to date" "$WORK/ensure.txt" && [ "$(md5 "$CACHE/UnderRail.Game.exe")" = "$FIRST" ] || fail "built again with nothing changed: not up to date, or a different game"
cp "$ORIG" "$X/underrail.exe"; echo "an older game" > "$CACHE/stamp.txt"     # a game update / Verify files: the exe written again, the stamp no longer matching
ensure "$X" > "$WORK/ensure.txt" && grep -qx built "$WORK/ensure.txt" || fail "after a game update: not rebuilt"
layout "$X" "after a game update"
[ "$(md5 "$CACHE/UnderRail.Game.exe")" = "$FIRST" ] || fail "after a game update: a different patched game (patches stacking?)"
# Uninstalling: the three start files and the UnderRailWorks folder deleted; the game folder is as it was before.
rm -f "$X/underrail.exe.config" "$X/UnderRailWorks.Start.dll" "$X/mscoree.dll"; rm -rf "$X/UnderRailWorks"
[ "$(tree_sums "$X")" = "$BEFORE" ] || { diff <(echo "$BEFORE") <(tree_sums "$X") >&2; fail "after deleting the start files and the UnderRailWorks folder the game folder isn't as it was (above)"; }
echo "   ok: copy install, first build, up to date, game update, uninstall by deleting; $(echo "$EXPECTED64" | wc -l) hooks, no XNA references, $(cut -d' ' -f1 "$WORK/tokens.txt") stock tokens kept"

echo "== an underrail.exe still patched by UnderRailFixes: refused with the message, nothing built"
F="$WORK/fixes"; stockcopy "$F"; cp -r "$DIST"/. "$F/"
cat > "$WORK/FakeFixes.cs" <<'CS'
// A stock exe with an assembly reference to UnderrailFix added, as UnderRailFixes' patched exe has.
class P { static void Main(string[] a) { var m = Mono.Cecil.ModuleDefinition.ReadModule(a[0]); m.AssemblyReferences.Add(new Mono.Cecil.AssemblyNameReference("UnderrailFix", new System.Version(1, 0, 0, 0))); m.Write(a[1]); } }
CS
mcs -nologo -out:"$WORK/FakeFixes.exe" -r:"$CECIL_DIR/Mono.Cecil.dll" "$WORK/FakeFixes.cs"
MONO_PATH="$CECIL_DIR" mono "$WORK/FakeFixes.exe" "$ORIG" "$WORK/fixes.exe" && cp "$WORK/fixes.exe" "$F/underrail.exe"
if ensure "$F" > "$WORK/fixes.txt"; then cat "$WORK/fixes.txt" >&2; fail "an exe patched by UnderRailFixes was patched"; fi
grep -q "^failed: UnderRailFixes is still installed" "$WORK/fixes.txt" || { cat "$WORK/fixes.txt" >&2; fail "no UnderRailFixes message"; }
[ ! -e "$F/UnderRailWorks/UnderRailWorks.cache/UnderRail.Game.exe" ] || fail "a patched game was built from UnderRailFixes' exe"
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
# Every managed file of the release that .NET Framework loads on Windows (the start file, the Steam helper), and the
# patching library with the Mono.Cecil.dll it loads (on .NET 10 in the launcher, on Mono in the build's checks). A
# distribution's Mono.Cecil fails here (Array.Reverse<T>), which is why the build ships NuGet's.
MONO_PATH="$CECIL_DIR" mono "$WORK/RefCheck.exe" "$NETFX_API" "$DIST/UnderRailWorks/UnderRailWorks.Patching.dll" \
    "$DIST/UnderRailWorks/Mono.Cecil.dll" "$DIST/UnderRailWorks.Start.dll" "$DIST/UnderRailWorks/UnderrailSteamHost.exe" | sed 's/^/   /' \
    || fail "a .NET Framework binary uses something .NET Framework 4.8 doesn't have (above): build it against $NETFX_API"
echo "   ok"
echo "== Mono.Cecil.dll: the official NuGet build, and what the patching library and Works were compiled against"
echo "5b39caf5c7e489336a1c9585cfa89adfa12682887b799cc3e21e10ce9484e57d  $DIST/UnderRailWorks/Mono.Cecil.dll" | sha256sum -c --quiet - \
    || fail "the shipped Mono.Cecil.dll isn't Mono.Cecil 0.11.1's lib/net40 from NuGet (build.sh fetches it into lib/cecil)"
for f in UnderRailWorks.Patching.dll UnderRailWorks.dll; do
    refs="$(monodis --assemblyref "$DIST/UnderRailWorks/$f" | grep -A4 'Name=Mono.Cecil' || true)"
    grep -qi '50 CE BF 1C CE B9 D0 5E' <<<"$refs" \
        || fail "$f wasn't compiled against the shipped Mono.Cecil.dll (public key token 50cebf1cceb9d05e)"
done
echo "   ok"
echo "== Win32 manifests: asInvoker in the Steam helper and the launcher (no installer detection), DPI awareness in the launcher; version information in the patching library"
for f in UnderrailSteamHost.exe UnderRailLauncher.exe; do
    grep -qa 'requestedExecutionLevel level="asInvoker"' "$DIST/UnderRailWorks/$f" || fail "$f has no asInvoker manifest (src/Release/program.manifest, src/Launcher/app.manifest)"
    grep -qa '8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a' "$DIST/UnderRailWorks/$f" || fail "$f's manifest doesn't name Windows 10/11 (supportedOS)"
done
grep -qa 'PerMonitorV2' "$DIST/UnderRailWorks/UnderRailLauncher.exe" || fail "UnderRailLauncher.exe's manifest has no PerMonitorV2 DPI awareness (src/Launcher/app.manifest)"
grep -qa 'longPathAware' "$DIST/UnderRailWorks/UnderRailLauncher.exe" || fail "UnderRailLauncher.exe's manifest has no longPathAware"
grep -qaP 'P\x00r\x00o\x00d\x00u\x00c\x00t\x00V\x00e\x00r\x00s\x00i\x00o\x00n' "$DIST/UnderRailWorks/UnderRailWorks.Patching.dll" || fail "UnderRailWorks.Patching.dll has no version information (src/Release/program.rc)"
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
