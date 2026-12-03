#!/usr/bin/env bash
# Makes a GitHub release of one mod from mods/<name>/ (each mod is its own release; Works itself: release.sh):
#   ./release-mod.sh WallVision -F notes.md          (the version in mods/WallVision/mod.json)
#   ./release-mod.sh WallVision 0.0.2 -F notes.md    (sets mod.json's version first, committed with the release)
#   ./release-mod.sh Coop 0.1.0-preview.1 "notes"    (a version with a "-" is published as a pre-release)
# Same rules as release.sh: clean main or release/* in sync with origin, a new version (tag <name>-v<version>),
# UnderRail closed. It builds from scratch, runs the mod's own tests (MOD_TESTS below; every mod also gets smoke.sh
# and examples.sh), packages <name>-<version>.zip (the <name> folder players drop into the game's Mods folder, with
# LICENSE.txt), writes the notes (your description + the Works version the mod needs + install steps + checksum; kept in
# dist/release/<name>-<version>.md), tags, pushes branch and tag atomically and publishes with gh, never as the repo's
# "latest" release (that is Works). Any failure stops it before anything is pushed and prints how to undo the local
# commit/tag; a failed publish prints the gh command to retry (as release.sh).
#   DRY_RUN=1 ./release-mod.sh WallVision "notes"   builds and packages into dist/release and prints the notes; no
#   checks of git, no commit, tag, push or release (SKIP_TESTS=1 also skips the tests).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
cd "$HERE"
REPO=Rhiyo/UnderRailWorks
die() { echo "release-mod: $*" >&2; exit 1; }

MOD="${1:-}"; shift || true
[ -n "$MOD" ] || die "usage: ./release-mod.sh <mod folder in mods/> [version] (\"description\" | -F notes.md)"
SRC="mods/$MOD"; JSON="$SRC/mod.json"
[ -f "$JSON" ] || die "no $JSON (released mods live in mods/; examples/ aren't released)"
VERSION=""
case "${1:-}" in -F|"") ;; *) [[ "$1" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]] && { VERSION="$1"; shift; };; esac
case "${1:-}" in
    -F) DESCRIPTION="$(cat "${2:?-F needs a file}")";;
    "") die "a description is needed: \"text\" or -F notes.md";;
    *) DESCRIPTION="$1";;
esac
field() { grep -oP "\"$1\"\s*:\s*\"\K[^\"]*" "$JSON" | head -1; }
[ -n "$VERSION" ] || VERSION="$(field version)"
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]] || die "version must look like 1.0.0 or 1.0.0-preview.1 (got \"$VERSION\")"
TITLE="$(field name)"; [ -n "$TITLE" ] || TITLE="$MOD"
WORKS="$(field works)"
TAG="$MOD-v$VERSION"

# Each mod's own tests, beside smoke.sh and examples.sh (every example and released mod, HUD Layout's and Movable
# Windows' main features among them), which every mod release runs.
declare -A MOD_TESTS=(
    [WallVision]="tools/smoketest/drawing.sh"
    [Coop]="tools/smoketest/coop.sh tools/smoketest/coop-midfight.sh"
)

# 1. Preconditions.
DRY="${DRY_RUN:-0}"
BRANCH="$(git branch --show-current)"
if [ "$DRY" != 1 ]; then
case "$BRANCH" in main|release/*) ;; *) die "not on main or a release/* branch";; esac
[ -z "$(git status --porcelain)" ] || die "working tree not clean (commit or stash first)"
git fetch -q origin
git rev-parse -q --verify "origin/$BRANCH" >/dev/null || die "$BRANCH isn't on GitHub yet (git push -u origin $BRANCH)"
[ "$(git rev-parse HEAD)" = "$(git rev-parse "origin/$BRANCH")" ] || die "$BRANCH is not in sync with origin/$BRANCH (pull/push first)"
git rev-parse -q --verify "refs/tags/$TAG" >/dev/null && die "tag $TAG already exists"
git ls-remote --exit-code --tags origin "refs/tags/$TAG" >/dev/null && die "tag $TAG already exists on GitHub"
gh auth status >/dev/null 2>&1 || die "gh is not logged in"
fi
# (A dry run builds and packages only: test games of other sessions may run meanwhile.)
if [ "$DRY" != 1 ] && pgrep -ix 'underrail.exe' >/dev/null; then die "close UnderRail first"; fi

# 2. The version into mod.json (committed only once everything passed).
WORK="$(mktemp -d)"
committed=0
cp "$JSON" "$WORK/mod.json.before"     # put back as it was (not from git: a dry run may have local changes)
cleanup() { [ "$committed" = 1 ] || cp "$WORK/mod.json.before" "$JSON"; rm -rf "$WORK"; }
trap cleanup EXIT
sed -i -E "0,/\"version\"[[:space:]]*:[[:space:]]*\"[^\"]*\"/s//\"version\": \"$VERSION\"/" "$JSON"
[ "$(field version)" = "$VERSION" ] || die "couldn't set the version in $JSON"
# mod.json "works", the lowest Works the mod needs (docs/Versioning.md). While the mod is worked on beside Works it
# names a dev build ("0.0.2-dev": any build on the way to 0.0.2); a released mod needs a released Works: once v0.0.2
# is tagged, "0.0.2-dev..." becomes "0.0.2" here (committed with the release). A pre-release of the mod may keep it.
[[ "$WORKS" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]] || die "$JSON: \"works\" must be the lowest UnderRailWorks version the mod needs, e.g. \"0.0.1\" (got \"$WORKS\")"
case "$WORKS" in *-*)
    case "$VERSION" in *-*) ;; *)
        WREL="${WORKS%%-*}"
        if ! git rev-parse -q --verify "refs/tags/v$WREL" >/dev/null; then
            [ "$DRY" = 1 ] || die "$JSON: \"works\" is \"$WORKS\", a dev build, and UnderRailWorks $WREL isn't released yet: release Works first (a release of a mod needs a released Works)"
            # A dry run packages before Works' release too: the zip keeps the dev "works", and the notes say so.
            echo "release-mod (dry run): UnderRailWorks $WREL isn't released yet; a real release stops here until it is (\"works\" stays \"$WORKS\" in this zip)" >&2
            WREL="$WORKS"
        fi
        sed -i -E "0,/\"works\"[[:space:]]*:[[:space:]]*\"[^\"]*\"/s//\"works\": \"$WREL\"/" "$JSON"
        [ "$(field works)" = "$WREL" ] || die "couldn't set works in $JSON"
        WORKS="$WREL";;
    esac;;
esac

# 3. Build from scratch and test.
./build.sh
OUT="dist/mods/$MOD"
[ -f "$OUT/$MOD.dll" ] || [ -n "$(ls "$OUT"/*.json 2>/dev/null)" ] || die "the build made nothing in $OUT"
if [ "${SKIP_TESTS:-0}" != 1 ]; then
    # By absolute path (AGENTS.md hard rule 6: a relative path once left the muter out).
    "$HERE/tools/smoketest/smoke.sh"
    "$HERE/tools/smoketest/examples.sh"
    for t in ${MOD_TESTS[$MOD]:-}; do "$HERE/$t"; done
fi

# 4. Package: the mod's folder as players drop it into Mods.
NAME="$MOD-$VERSION"
mkdir -p dist/release "$WORK/pkg"
cp -r "$OUT" "$WORK/pkg/$MOD"
cp LICENSE "$WORK/pkg/$MOD/LICENSE.txt"
rm -f "dist/release/$NAME.zip"
(cd "$WORK/pkg" && zip -qr -y "$HERE/dist/release/$NAME.zip" "$MOD")
ZIP="dist/release/$NAME.zip"
SHA="$(sha256sum "$ZIP" | cut -d' ' -f1)"

# 5. Notes, kept next to the zip (dist/release/<name>.md): a failed publish can be retried with them.
NOTES="dist/release/$NAME.md"
cat > "$NOTES" <<EOF
$DESCRIPTION

- **Needs:** [UnderRailWorks](https://github.com/$REPO/releases) ${WORKS:-?} or newer.
- **Install:** extract into the game's \`Mods\` folder, then switch it on from the main menu's **Mods** button.

SHA-256 \`$NAME.zip\`: \`$SHA\`
EOF

if [ "$DRY" = 1 ]; then echo "dry run: $ZIP"; echo "----- notes -----"; cat "$NOTES"; exit 0; fi

# 6. Commit the version (if it changed), tag, push, publish. Nothing is pushed until the commit and the tag both exist;
# the push is atomic (branch and tag together or neither). Each step that can fail says how to get back to where things
# were, or how to finish.
START_HEAD="$(git rev-parse HEAD)"
undo_local() {     # <what failed>: nothing was pushed; put the branch and the tag back as they were
    echo "release-mod: $1. Nothing was pushed. To undo what this run did locally:" >&2
    git rev-parse -q --verify "refs/tags/$TAG" >/dev/null && echo "  git tag -d $TAG" >&2
    if [ "$(git rev-parse HEAD)" != "$START_HEAD" ]; then echo "  git reset --hard $START_HEAD     # drops the \"Release $TITLE $VERSION\" commit" >&2
    else echo "  git checkout -- $JSON" >&2; fi
    echo "then fix the cause and run release-mod.sh again (the zip and notes are in dist/release/)." >&2
    exit 1
}
if [ -n "$(git status --porcelain -- "$JSON")" ]; then git commit -q -m "Release $TITLE $VERSION" -- "$JSON" || undo_local "the release commit failed"; fi
committed=1
git tag -a "$TAG" -m "$TITLE $VERSION (UnderRailWorks mod)" || undo_local "tagging $TAG failed"
git push --atomic -q origin "$BRANCH" "$TAG" || undo_local "the push failed"
PRE=""; case "$VERSION" in *-*) PRE=--prerelease;; esac
GH=(gh release create "$TAG" "$ZIP" --repo "$REPO" --title "$TITLE $VERSION" --notes-file "$NOTES" $PRE --latest=false)
if ! "${GH[@]}"; then
    echo "release-mod: $TAG and $BRANCH are pushed, but publishing the GitHub release failed. Fix the cause (gh auth status," >&2
    echo "the network), then publish it from the repository folder with:" >&2
    echo "  $(printf '%q ' "${GH[@]}")" >&2
    exit 1
fi
echo "Released $TAG: https://github.com/$REPO/releases/tag/$TAG"
# One release per mod on the Releases page: this mod's older releases (tags $MOD-v...) are deleted with their tags.
for old in $(gh release list --repo "$REPO" --limit 200 --json tagName --jq '.[].tagName' | grep -E "^${MOD}-v[0-9]" || true); do
    [ "$old" = "$TAG" ] && continue
    gh release delete "$old" --repo "$REPO" --cleanup-tag --yes && echo "Deleted $MOD's older release $old" \
        || echo "release-mod: couldn't delete $MOD's older release $old (do it on GitHub)" >&2
done
echo "Notes kept in $NOTES."
