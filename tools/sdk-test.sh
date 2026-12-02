#!/usr/bin/env bash
# The mod SDK as the release ships it (UnderRailWorks/sdk/template, whose project imports the build rules from the
# installed Works, UnderRailWorks/sdk/UnderRailWorks.Mod.targets): `dotnet build` and `dotnet build -t:PackMod` on a
# copy, against this build's dist/ as the game folder (a stand-in: only Works' DLLs and the SDK's rules, nothing of the
# game's). The mod folder and the zip must hold everything a mod folder may contain (data/, patchers/, loose pictures
# and sounds, i18n/, the .pdb...) and nothing of the project (source, project files, bin/, obj/, hidden folders,
# NOTES.md). build.sh runs it: the SDK once silently left out data/ and patchers/.
# Usage: tools/sdk-test.sh   (after ./build.sh; DOTNET as in build.sh)
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/.." && pwd)"
. "$HERE/env.sh"     # DOTNET (tools/env.sh: the repo's .env, else the defaults)
T="$REPO/build/sdktest"; rm -rf "$T"; mkdir -p "$T/game/UnderRailWorks" "$T/src"
for f in UnderRailWorks.dll UnderRailWorks.xml FNA.dll 0Harmony.dll; do cp "$REPO/dist/UnderRailWorks/UnderRailWorks/$f" "$T/game/UnderRailWorks/"; done
mkdir -p "$T/game/UnderRailWorks/sdk"; cp "$REPO/dist/UnderRailWorks/UnderRailWorks/sdk/UnderRailWorks.Mod.targets" "$T/game/UnderRailWorks/sdk/"
[ ! -e "$REPO/dist/UnderRailWorks/UnderRailWorks/sdk/template/UnderRailWorks.Mod.targets" ] || { echo "sdk test: the template has its own copy of the build rules" >&2; exit 1; }
cp -r "$REPO/dist/UnderRailWorks/UnderRailWorks/sdk/template" "$T/src/MyMod"
P="$T/src/MyMod"
# What a mod may ship, as the docs say (docs/ModJson.md "The folder") and the examples do.
mkdir -p "$P/data/rules/items" "$P/patchers" "$P/sounds" "$P/content" "$P/.vs"
echo item > "$P/data/rules/items/thing.item"; echo patcher > "$P/patchers/MyMod.Patcher.dll"; echo png > "$P/noisemaker.png"; echo png > "$P/icon.png"
echo wav > "$P/sounds/treat.wav"; echo '{}' > "$P/content/pack.json"
# What it mustn't.
echo notes > "$P/NOTES.md"; echo x > "$P/.vs/state"; echo x > "$P/.hidden"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
( cd "$P" && "$DOTNET" build -nologo -v q -p:UnderRailPath="$T/game" >"$T/build.log" 2>&1 ) || { cat "$T/build.log"; echo "sdk test: dotnet build failed" >&2; exit 1; }
( cd "$P" && "$DOTNET" build -nologo -v q -t:PackMod -p:UnderRailPath="$T/game" >"$T/pack.log" 2>&1 ) || { cat "$T/pack.log"; echo "sdk test: PackMod failed" >&2; exit 1; }
want="MyMod.dll MyMod.pdb README.md content/pack.json data/rules/items/thing.item i18n/english.json icon.png mod.json noisemaker.png patchers/MyMod.Patcher.dll sounds/treat.wav"
deployed=$(cd "$T/game/Mods/MyMod" && find . -type f | sed 's|^\./||' | LC_ALL=C sort | tr '\n' ' ' | sed 's/ $//')
zipped=$(python3 -c 'import sys, zipfile; print(" ".join(sorted(n[len("MyMod/"):] for n in zipfile.ZipFile(sys.argv[1]).namelist() if not n.endswith("/"))))' "$P/bin/MyMod-$(grep -oP '"version": *"\K[^"]+' "$P/mod.json").zip")
fail=0
# IntelliSense: the IDE reads UnderRailWorks.xml beside the DLL the project references.
ref=$(cd "$P" && "$DOTNET" msbuild -nologo -t:ResolveAssemblyReferences -p:UnderRailPath="$T/game" -getItem:ReferencePath 2>/dev/null | python3 -c 'import sys, json; print(" ".join(i["Identity"] for i in json.load(sys.stdin)["Items"]["ReferencePath"] if i["Filename"] == "UnderRailWorks"))')
[ -f "${ref%.dll}.xml" ] || { echo "sdk test: no UnderRailWorks.xml beside the referenced DLL ($ref)" >&2; fail=1; }
[ "$deployed" = "$want" ] || { echo "sdk test: the mod folder has: $deployed" >&2; echo "            expected:      $want" >&2; fail=1; }
[ "$zipped" = "$want" ] || { echo "sdk test: the zip has: $zipped" >&2; echo "            expected: $want" >&2; fail=1; }
# mod.json without "id" or "works": the build stops, saying which.
for key in id works; do
    B="$T/src/No$key"; cp -r "$REPO/dist/UnderRailWorks/UnderRailWorks/sdk/template" "$B"
    sed -i "s/\"$key\": *\"[^\"]*\", *//" "$B/mod.json"
    if ( cd "$B" && "$DOTNET" build -nologo -v q -p:UnderRailPath="$T/game" >"$T/no$key.log" 2>&1 ); then echo "sdk test: a mod.json without \"$key\" built" >&2; fail=1
    elif ! grep -q "mod.json has no \"$key\"" "$T/no$key.log"; then echo "sdk test: a mod.json without \"$key\" failed without saying so:" >&2; tail -5 "$T/no$key.log" >&2; fail=1; fi
done
# Works not installed where UnderRailPath says: the build stops, saying so.
if ( cd "$P" && "$DOTNET" build -nologo -v q -p:UnderRailPath="$T/nowhere" >"$T/notinstalled.log" 2>&1 ); then echo "sdk test: built without Works installed" >&2; fail=1
elif ! grep -q "UnderRailWorks isn't installed at UnderRailPath" "$T/notinstalled.log"; then echo "sdk test: without Works installed the build failed without saying why:" >&2; tail -5 "$T/notinstalled.log" >&2; fail=1; fi
[ $fail = 0 ] && echo "sdk test: the template builds (the rules from the installed Works), deploys and packs the mod's files ($(echo $want | wc -w) files); no \"id\" or \"works\", or no Works installed, stops the build"
exit $fail
