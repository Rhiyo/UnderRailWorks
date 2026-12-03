#!/usr/bin/env bash
# Makes a GitHub release of UnderRailWorks itself (the engine: loader, API, engine fixes; no mods: each mod is
# released on its own with release-mod.sh) from this machine, the same way every time (docs/Versioning.md):
#   ./release.sh 0.0.2 "What changed, in a sentence or a paragraph."     a release: exactly the last one + 1
#   ./release.sh 0.0.2 -F notes.md                                       (description from a file)
#   ./release.sh --dev -F notes.md                                       a dev build of the next release, numbered
#       by itself (0.0.2-dev.14: commits since the last release's tag), published as a GitHub pre-release only
#   ./release.sh --dry-run ...                                           says what it would release, then stops
# Versions: src/Runtime/Version.cs holds the last release's number (0.0.0: none). A release must be that + 1 in the
# last number (the middle number has no meaning yet; 1.0.0 is decided, not reached by counting) and must have its own
# section in CHANGELOG.md ("## 0.0.2 - <date>"). It is stamped into Version.cs, built (WORKS_RELEASE=1: the build is
# that version), and Version.cs is committed with the tag. A dev build changes no file: the build numbers it from git
# (build.sh), and its tag is v<that number>.
# It refuses to run unless the tree is clean, on main or a release/* branch, in sync with origin, and the tag is
# new. Then it builds from scratch and runs the gate: tools/check-release.sh, tools/savecheck/check-saves.sh --play
# (every save written by the build must load in the stock game), smoke.sh and examples.sh (every example and released
# mod) for both kinds; a release also the smoke scripts `tools/smoketest/affected.sh --release` names: what changed
# since the last release plus a fixed core (nomods.sh, passthrough.sh, msnet.sh, drawing.sh for Wall Vision; the
# works-test skill, "The release gate"). msnet.sh needs its prefix
# (tools/smoketest/msnet.sh --setup, once): a release stops without it, a dev build runs it when it is there and warns
# when not. The dev build's lighter gate is provisional
# (docs/Versioning.md). It packages the zip with the
# licence notices, writes the release notes (your description + game version read from the exe + install steps +
# checksum; kept in dist/release/<name>.md), tags, pushes branch and tag atomically and publishes with gh. Any failure
# stops it before anything is pushed and prints how to undo the local commit/tag; a failed publish prints the gh command
# to retry.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
cd "$HERE"
git -C "$HERE" ls-files --error-unmatch .env >/dev/null 2>&1 && { echo "release: .env is tracked by git: it holds this machine's paths and must never be committed (git rm --cached .env)" >&2; exit 1; }
. "$HERE/tools/env.sh"     # GAME, CECIL_DIR, MSNET_PFX (tools/env.sh: the repo's .env, else the defaults)
REPO=Rhiyo/UnderRailWorks
die() { echo "release: $*" >&2; exit 1; }
usage() { die "usage: ./release.sh [--dry-run] (X.Y.Z | --dev) (\"description\" | -F notes.md)"; }

DEV=0; DRY=0; VERSION=""; DESCRIPTION=""
while [ $# -gt 0 ]; do
    case "$1" in
        --dev) DEV=1;;
        --dry-run) DRY=1;;
        -F) DESCRIPTION="$(cat "${2:?-F needs a file}")"; shift;;
        [0-9]*) [ -z "$VERSION" ] || usage; VERSION="$1";;
        *) [ -z "$DESCRIPTION" ] || usage; DESCRIPTION="$1";;
    esac
    shift
done
[ -n "$DESCRIPTION" ] || usage

# 1. The version (docs/Versioning.md).
VFILE=src/Runtime/Version.cs
LAST="$(grep -oP 'const string Release = "\K[^"]+' "$VFILE")" || die "no Release number in $VFILE"
[[ "$LAST" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || die "$VFILE: Release \"$LAST\" isn't major.minor.patch"
IFS=. read -r VMAJ VMIN VPAT <<<"$LAST"; NEXT="$VMAJ.$VMIN.$((VPAT + 1))"
if [ "$DEV" = 1 ]; then
    [ -z "$VERSION" ] || die "--dev takes no version: it is $NEXT-dev.<commits since v$LAST>, counted by itself"
    if git rev-parse -q --verify "refs/tags/v$LAST" >/dev/null; then COUNT="$(git rev-list --count "v$LAST..HEAD")"; else COUNT="$(git rev-list --count HEAD)"; fi
    VERSION="$NEXT-dev.$COUNT"
else
    [ -n "$VERSION" ] || usage
    [[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || die "a release is major.minor.patch (0.0.2); a dev build is made with --dev"
    [ "$VERSION" = "$NEXT" ] || die "the release after $LAST is $NEXT, not $VERSION (one more in the last number; $VFILE has the last release)"
    # Modders read CHANGELOG.md, not a diff of the reference: the release needs its own section there.
    grep -qE "^## \[?${VERSION//./\\.}\]?( |$)" CHANGELOG.md 2>/dev/null || die "CHANGELOG.md has no section for $VERSION (rename \"## Unreleased ($VERSION)\" to \"## $VERSION - $(date +%Y-%m-%d)\")"
fi
TAG="v$VERSION"
# Mod authors must hear what Works now does differently, not just what was added (docs/Versioning.md, "Behaviour"):
# the notes say so in a line of their own, "Behaviour changes: none." when there are none.
grep -qiE '^[#* -]*behaviou?r changes' <<<"$DESCRIPTION" || die "the notes need a \"Behaviour changes:\" line for mod authors (\"Behaviour changes: none.\" if there are none; docs/Versioning.md)"
if [ "$DRY" = 1 ]; then
    echo "release (dry run): $( [ "$DEV" = 1 ] && echo "dev build $VERSION (GitHub pre-release)" || echo "release $VERSION (after $LAST)"), tag $TAG, from $(git branch --show-current) at $(git rev-parse --short HEAD)"
    exit 0
fi

# 2. Preconditions.
# main, or a release/* branch (fixes for an older release line without what's on main since)
BRANCH="$(git branch --show-current)"
case "$BRANCH" in main|release/*) ;; *) die "not on main or a release/* branch";; esac
[ -z "$(git status --porcelain)" ] || die "working tree not clean (commit or stash first)"
git fetch -q origin
git rev-parse -q --verify "origin/$BRANCH" >/dev/null || die "$BRANCH isn't on GitHub yet (git push -u origin $BRANCH)"
[ "$(git rev-parse HEAD)" = "$(git rev-parse "origin/$BRANCH")" ] || die "$BRANCH is not in sync with origin/$BRANCH (pull/push first)"
git rev-parse -q --verify "refs/tags/$TAG" >/dev/null && die "tag $TAG already exists"
git ls-remote --exit-code --tags origin "refs/tags/$TAG" >/dev/null && die "tag $TAG already exists on GitHub"
gh auth status >/dev/null 2>&1 || die "gh is not logged in"
if pgrep -ix 'underrail.exe' >/dev/null; then die "close UnderRail first"; fi

# 3. Version stamp, releases only (the patched game carries the version; DLL/exe mismatches are caught at
# launch). It is committed only once everything has passed; on any failure before that the file is put back.
WORK="$(mktemp -d)"
committed=0
cleanup() { [ "$committed" = 1 ] || git checkout -q -- "$VFILE"; rm -rf "$WORK"; }
trap cleanup EXIT
if [ "$DEV" = 0 ]; then
    sed -i -E "s/(const string Release = \")[^\"]*(\";)/\1$VERSION\2/" "$VFILE"
    grep -q "Release = \"$VERSION\"" "$VFILE" || die "couldn't set the version in $VFILE"
    export WORKS_RELEASE=1
fi

# 4. The cheap checks first (seconds, before a build and a gate of games): the game version this release is made for.
ORIG="$GAME/underrail.exe"
mcs -nologo -out:"$WORK/GameVersion.exe" -r:"$CECIL_DIR/Mono.Cecil.dll" -r:System.Core.dll src/Build/GameVersion.cs src/Installer/GameRefs.cs
GAME_VERSION="$(MONO_PATH="$CECIL_DIR" mono "$WORK/GameVersion.exe" "$ORIG")" || die "couldn't read the game version"
# Works says which game version it was made for (players are told when theirs differs): it must be this one. Changing
# it is a decision (Works checked on that game: GameNames, tools/names/Remap), not something to stamp automatically.
grep -q "ForGame = \"$GAME_VERSION\"" "$VFILE" || die "FixVersion.ForGame in $VFILE isn't the game's version $GAME_VERSION (check Works on it, then update it)"
# The launcher's list of known game builds (src/Installer/GameBuilds.cs) has this exe and this version.
GAME_MD5="$(md5sum "$ORIG" | cut -d' ' -f1)"
grep -qi "\"$GAME_MD5\"" src/Installer/GameBuilds.cs || die "the game exe (md5 $GAME_MD5) isn't in GameBuilds.Known (src/Installer/GameBuilds.cs)"
grep -q "\"$GAME_VERSION\"" src/Installer/GameBuilds.cs || die "UnderRail $GAME_VERSION isn't in GameBuilds.Versions (src/Installer/GameBuilds.cs)"
# Then build from scratch and check (the stable API too: build.sh fails when a stable member is gone or changed).
./build.sh
BUILT="$(grep -oP 'const string Value = "\K[^"+]+' build/gen/BuildVersion.cs)"
[ "$BUILT" = "$VERSION" ] || die "the build is $BUILT, not $VERSION"
# The generated docs (API reference, console commands, cookbook) as committed must be what this code generates:
# otherwise the website (deployed from main) describes another API than the one released.
git diff --quiet -- docs/API.md docs/Console.md docs/Cookbook.md || die "docs/API.md, Console.md or Cookbook.md differ from what the build generates: commit them (git diff docs/)"
# A stable member needs a test that runs (build/api-coverage.txt, tools/apicheck/ApiUse.cs; docs/Versioning.md).
UNTESTED="$(awk '/^## Stable members without a test that runs/{f=1; next} /^## /{f=0} f && /^UnderRailWorks\./' build/api-coverage.txt)"
[ -z "$UNTESTED" ] || die "stable API members without a test that runs (add a wt.* command and a smoke check that runs it; build/api-coverage.txt):
$UNTESTED"
"$HERE/tools/check-release.sh"
"$HERE/tools/savecheck/check-saves.sh" --play
"$HERE/tools/smoketest/smoke.sh"
# Every example and released mod against this build (tools/smoketest/examples.sh): mod authors try dev builds against
# the examples, so dev builds run it too.
"$HERE/tools/smoketest/examples.sh"
# What Windows runs on .NET Framework, on Microsoft's .NET Framework and XNA in a Wine prefix (tools/smoketest/msnet.sh;
# the prefix is made once with msnet.sh --setup). A release needs it: it is in the gate's core below, and without the
# prefix it stops the release, saying how to make it. A dev build runs it when the prefix is there and says so when not.
if [ "$DEV" = 1 ]; then
    if [ -d "$MSNET_PFX/pfx" ]; then "$HERE/tools/smoketest/msnet.sh"
    else echo "warning: tools/smoketest/msnet.sh skipped for this dev build: no Microsoft .NET prefix at $MSNET_PFX (make it with tools/smoketest/msnet.sh --setup; a release won't run without it)" >&2; fi
fi
API_CHANGES="$(MONO_PATH="$CECIL_DIR" mono build/ApiSurface.exe --check dist/UnderRailWorks/UnderRailWorks/UnderRailWorks.dll api/UnderRailWorks.api.txt 2>&1 || true)"
if [ "$DEV" = 0 ]; then
    # The scoped gate (the works-test skill, "The release gate"): the scripts what was committed since the last release
    # tag needs (tools/smoketest/affected.sh, from build/test-map.txt this build wrote and tools/smoketest/affected.map),
    # plus the fixed core: smoke.sh and examples.sh (run above), nomods.sh, passthrough.sh, drawing.sh (Wall Vision, a
    # released mod), msnet.sh (Microsoft's .NET in Wine: exit 3
    # and how to make its prefix when there is none, which stops the release); check-release.sh and check-saves.sh --play
    # ran above. Co-op scripts only when Co-op or API it uses changed. Every script by absolute path (AGENTS.md).
    "$HERE/tools/smoketest/affected.sh" --release
    GATE="$("$HERE/tools/smoketest/affected.sh" --release --names)" || die "tools/smoketest/affected.sh failed"
    for s in $GATE; do
        case "$s" in
            smoke.sh|examples.sh) ;;     # ran above
            # The Steam helper with Steam itself (the one test that connects to Steam: it ran dead beside the stand-in
            # mscoree.dll for days, Dec 2026, and no test without Steam could see it). Steam must be running.
            steam.sh) "$HERE/tools/smoketest/steam.sh" || die "the Steam helper check failed (Steam running? tools/smoketest/steam.sh)";;
            drawing.sh) "$HERE/tools/smoketest/drawing.sh"; SIZE="3840 2160" UISCALE=200 "$HERE/tools/smoketest/drawing.sh";;
            *) "$HERE/tools/smoketest/$s";;
        esac
    done
fi

# 5. Package.
STEAM_BUILD="$(grep -oP '"buildid"\s+"\K[0-9]+' "$GAME/../../appmanifest_250520.acf" 2>/dev/null || echo unknown)"

NAME="UnderRailWorks-$VERSION"
notice() {     # <title> <url> <licence file>
    echo "=== $1 ==="; echo "$2"; echo; cat "$3"; echo
}
notices() {
    notice "Mono.Cecil (Mono.Cecil.dll, and inside 0Harmony.dll)" https://github.com/jbevain/cecil src/Release/cecil.txt
    notice "NVorbis 0.8.6 (NVorbis.dll)" https://github.com/NVorbis/NVorbis src/Release/nvorbis.txt
    notice "Harmony 2.4.3 (0Harmony.dll)" https://github.com/pardeike/Harmony src/Release/harmony.txt
    notice "MonoMod (MonoMod.Core, MonoMod.Utils, MonoMod.ILHelpers, MonoMod.Backports: inside 0Harmony.dll)" https://github.com/MonoMod/MonoMod src/Release/monomod.txt
    notice "iced (MonoMod.Iced: inside 0Harmony.dll)" https://github.com/icedland/iced src/Release/iced.txt
    notice ".NET 10 runtime (dotnet/, the launcher's apphost and System.Runtime.Serialization.Formatters.dll): Microsoft's licence terms for the .NET binaries (MICROSOFT SOFTWARE LICENSE TERMS, below); its own third-party notices are in dotnet/ThirdPartyNotices.txt" https://github.com/dotnet/runtime dist/UnderRailWorks/UnderRailWorks/dotnet/LICENSE.txt
    notice "FNA (FNA.dll)" https://github.com/FNA-XNA/FNA lib/fna/licenses/FNA.txt
    notice "FNA: LzxDecoder (inside FNA.dll)" https://github.com/FNA-XNA/FNA lib/fna/licenses/FNA-lzxdecoder.txt
    notice "FNA: MonoXNA code (inside FNA.dll)" https://github.com/FNA-XNA/FNA lib/fna/licenses/FNA-monoxna.txt
    notice "SDL3-CS (inside FNA.dll)" https://github.com/flibitijibibo/SDL3-CS lib/fna/licenses/SDL3-CS.txt
    notice "SDL2-CS (inside FNA.dll)" https://github.com/flibitijibibo/SDL2-CS lib/fna/licenses/SDL2-CS.txt
    notice "Theorafile C# bindings (inside FNA.dll)" https://github.com/FNA-XNA/Theorafile lib/fna/licenses/Theorafile-CS.txt
    notice "dav1dfile C# bindings (inside FNA.dll)" https://github.com/FNA-XNA/dav1dfile lib/fna/licenses/dav1dfile.txt
    notice "FNA3D (x64/FNA3D.dll)" https://github.com/FNA-XNA/FNA3D lib/fna/licenses/FNA3D.txt
    notice "MojoShader (inside x64/FNA3D.dll)" https://github.com/icculus/mojoshader lib/fna/licenses/MojoShader.txt
    notice "FAudio (x64/FAudio.dll)" https://github.com/FNA-XNA/FAudio lib/fna/licenses/FAudio.txt
    notice "SDL3 (x64/SDL3.dll)" https://github.com/libsdl-org/SDL lib/fna/licenses/SDL3.txt
    notice "MinGW-w64 runtime (statically linked into mscoree.dll, the start file for Wine/Proton)" https://www.mingw-w64.org src/Release/mingw-w64-runtime.txt
    echo "=== Versions of the above ==="; cat lib/fna/SOURCES.txt
}
mkdir -p dist/release
package() {     # <dist folder> <name> <notices function>: the start files and the UnderRailWorks folder (the licences in it)
    local pkg="$WORK/$2"
    cp -r "$1" "$pkg"
    cp LICENSE "$pkg/UnderRailWorks/LICENSE.txt"
    { echo "UnderRailWorks includes the following third-party software."; echo; "$3"; } > "$pkg/UnderRailWorks/THIRD-PARTY-NOTICES.txt"
    # files.txt (written by build.sh) again, with the licences just added: every file of the zip, relative to the game folder.
    local list; list="$(cd "$pkg" && { find . -type f -o -type l; echo ./UnderRailWorks/files.txt; } | sed 's|^\./||' | LC_ALL=C sort -u)"
    printf '%s\n' "$list" > "$pkg/UnderRailWorks/files.txt"
    rm -f "dist/release/$2.zip"
    (cd "$WORK" && zip -qr -y "$HERE/dist/release/$2.zip" "$2")
}
package dist/UnderRailWorks "$NAME" notices
ZIP="dist/release/$NAME.zip"
! unzip -Z1 "$ZIP" | grep -E '(^|/)\.env$' >/dev/null || die "$ZIP contains a .env (machine paths): it must never ship"
SHA="$(sha256sum "$ZIP" | cut -d' ' -f1)"

# 6. Release notes, kept next to the zip (dist/release/<name>.md): a failed publish can be retried with them.
NOTES="dist/release/$NAME.md"
DEVNOTE=""; [ "$DEV" = 1 ] && DEVNOTE="**A dev build** on the way to UnderRailWorks $NEXT: not a release. Mod authors can try what's coming; players on it are offered newer dev builds and the next release, and players on a release are never offered a dev build. Its API is as experimental as any (CHANGELOG.md's Unreleased section says what changed). Saves stay loadable by the unmodded game, as with every release (except one made inside a new zone a mod adds, which needs that mod; the save stays intact).
"
cat > "$NOTES" <<EOF
$DEVNOTE$DESCRIPTION

<details><summary>Stable API since the last release (for mod authors; the rest of the API is experimental, and CHANGELOG.md lists its changes)</summary>

\`\`\`
$API_CHANGES
\`\`\`
</details>

---

**Built against UnderRail $GAME_VERSION** (Steam build $STEAM_BUILD). On another game version Works checks every place it changes first; if the game's code moved, it says so once and starts the game without Works and mods until a Works update (saves are fine).

### Install
1. Close the game, extract \`$NAME.zip\` and copy the contents of \`$NAME\` into the UnderRail folder: the \`UnderRailWorks\` folder and three start files (\`underrail.exe.config\`, \`UnderRailWorks.Start.dll\`, \`mscoree.dll\`), which must sit beside \`underrail.exe\`.
2. Start the game from Steam as usual (Windows, Linux and Steam Deck alike; no launch options). Settings: **Options -> Works** and \`UnderRailWorks\\config\\UnderRailWorks.ini\`.
3. Mods: Works comes without any. Each mod is its own download on the Releases page once it's released (the README's Mods section lists them): extract its zip into the game's \`Mods\` folder. The main menu's **Mods** button lists them and switches them on or off.

The game then runs 64-bit on .NET 10 (included, in \`UnderRailWorks\\dotnet\`) and FNA. No game file is changed. Updating from an earlier Works: extract over it. Saves stay compatible with the unmodded game (except one made inside a new zone a mod adds, which needs that mod; the save stays intact). After a game update there's nothing to do. To play without Works, move \`underrail.exe.config\`, \`UnderRailWorks.Start.dll\` and \`mscoree.dll\` out of the game folder; to uninstall, delete those three and the \`UnderRailWorks\` folder. Details in the [README](https://github.com/$REPO#readme).

SHA-256 \`$NAME.zip\`: \`$SHA\`
EOF

# 7. A release: commit the version and this release's stable API (the baseline the next builds compare with). Then
# tag, push, publish.
# Nothing is pushed until the commit and the tag both exist; the push is atomic (branch and tag together or neither).
# Each step that can fail says how to get back to where things were, or how to finish.
START_HEAD="$(git rev-parse HEAD)"
undo_local() {     # <what failed>: nothing was pushed; put the branch and the tag back as they were
    echo "release: $1. Nothing was pushed. To undo what this run did locally:" >&2
    git rev-parse -q --verify "refs/tags/$TAG" >/dev/null && echo "  git tag -d $TAG" >&2
    if [ "$(git rev-parse HEAD)" != "$START_HEAD" ]; then echo "  git reset --hard $START_HEAD     # drops the \"Release $TAG\" commit" >&2
    elif [ "$DEV" = 0 ]; then echo "  git reset -q; git checkout -- $VFILE api/UnderRailWorks.api.txt" >&2; fi
    echo "then fix the cause and run release.sh again (the zip and notes are in dist/release/)." >&2
    exit 1
}
if [ "$DEV" = 0 ]; then
    MONO_PATH="$CECIL_DIR" mono build/ApiSurface.exe dist/UnderRailWorks/UnderRailWorks/UnderRailWorks.dll api/UnderRailWorks.api.txt >/dev/null || undo_local "writing the stable API baseline failed"
    git add api/UnderRailWorks.api.txt || undo_local "git add failed"
    git commit -q -m "Release $TAG" -- "$VFILE" api/UnderRailWorks.api.txt || undo_local "the release commit failed"
fi
committed=1
git tag -a "$TAG" -m "UnderRailWorks $VERSION (UnderRail $GAME_VERSION)$([ "$DEV" = 1 ] && echo ', dev build')" || undo_local "tagging $TAG failed"
git push --atomic -q origin "$BRANCH" "$TAG" || undo_local "the push failed"
PRE=""; LATEST=--latest; [ "$DEV" = 1 ] && { PRE=--prerelease; LATEST=""; }     # Works is the repo's "latest release", never a mod or a dev build
TITLE="UnderRailWorks $VERSION"; [ "$DEV" = 0 ] || TITLE="$TITLE (dev build)"
GH=(gh release create "$TAG" "$ZIP" --repo "$REPO" --title "$TITLE" --notes-file "$NOTES" $PRE $LATEST)
if ! "${GH[@]}"; then
    echo "release: $TAG and $BRANCH are pushed, but publishing the GitHub release failed. Fix the cause (gh auth status," >&2
    echo "the network), then publish it from the repository folder with:" >&2
    echo "  $(printf '%q ' "${GH[@]}")" >&2
    exit 1
fi
echo "Released $TAG: https://github.com/$REPO/releases/tag/$TAG"
# One dev build at a time: every other Works dev pre-release (tags v<numbers>-dev.<n>) is deleted with its tag, after
# a dev build (the new one is the active one) and after a release (it supersedes them). Mod releases, mod
# pre-releases and test-builds are never touched. Works' update check only needs the newest.
for old in $(gh release list --repo "$REPO" --limit 200 --json tagName --jq '.[].tagName' | grep -E '^v[0-9]+\.[0-9]+\.[0-9]+-dev\.[0-9]+$' || true); do
    [ "$old" = "$TAG" ] && continue
    gh release delete "$old" --repo "$REPO" --cleanup-tag --yes && echo "Deleted the older dev build $old" \
        || echo "release: couldn't delete the older dev build $old (do it on GitHub)" >&2
done
echo "Notes kept in $NOTES. The docs site deploys only from a push that touches docs/: gh workflow run docs.yml"
