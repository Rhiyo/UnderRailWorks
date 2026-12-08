#!/usr/bin/env bash
# Thunderstore packages from the release zips (release.sh / release-mod.sh put them in dist/release):
#   tools/thunderstore/package.sh                 the zips in dist/release named in PACKAGE below, newest version of each
#   TEAM=YourTeam tools/thunderstore/package.sh   the Thunderstore team (namespace) the packages are uploaded under
#   tools/thunderstore/package.sh --from-github   the published releases' zips instead (each release script builds
#                                                 from scratch, so dist/release only keeps the last one made)
# Writes dist/thunderstore/<Team>-<Package>-<version>.zip (<Package>: PACKAGE below), each with what Thunderstore requires at its root: manifest.json
# (name, version, description <= 250 characters, website, dependencies), icon.png (256x256: Works' logo for Works; for a
# mod its own logo, mod.json "icon" or icon.png in its folder, else tools/thunderstore/icons/<mod id>.png if there is one,
# else a lettered placeholder) and README.md; Works' package also CHANGELOG.md (the page's Changelog tab).
#   UnderRailWorks: the release folder's contents at the root (as players copy them into the game folder): the three
#   start files and the UnderRailWorks folder (README.md there is Works' own; the package's README.md, manifest.json and
#   icon.png at the root are Thunderstore's).
#   A mod: its folder's contents at the root (mod.json among them; players extract it into Mods/<mod id>/, and a mod
#   manager's mods folder takes one package per folder). Dependencies: UnderRailWorks at mod.json's "works" version,
#   and each mod.json "requires" (that mod's newest release zip here).
# Mod managers (r2modman, Gale; the "underrailworks" loader, tools/thunderstore/README.md) put the package's
# UnderRailWorks folder into <profile>/UnderRailWorks and its start files at the profile's root (copied into the game
# folder at each start; never into <profile>/UnderRailWorks, where the Steam helper would get the stand-in mscoree.dll) and
# each mod into <profile>/mods/<Team>-<Package>/: so every mod.json must name its "id" (the folder's name isn't it there).
# Nothing is uploaded: that is done on thunderstore.io (or with its CLI) under the team's account.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; REPO="$(cd "$HERE/../.." && pwd)"
TEAM="${TEAM:-Rhiyo}"
SITE="https://github.com/Rhiyo/UnderRailWorks"
REL="${REL:-$REPO/dist/release}"; OUT="${OUT:-$REPO/dist/thunderstore}"
if [ "${1:-}" = --from-github ]; then
    REL="$(mktemp -d)"
    # The newest non-draft, non-pre-release of Works (vX.Y.Z) and of each mod (<Mod>-vX.Y.Z).
    gh release list --repo Rhiyo/UnderRailWorks --limit 200 --exclude-drafts --exclude-pre-releases --json tagName --jq '.[].tagName' |
        awk '{ n = ($0 ~ /^v[0-9]/) ? "UnderRailWorks" : $0; sub(/-v[0-9].*$/, "", n); if (!(n in seen)) { seen[n] = 1; print } }' |
        while read -r tag; do gh release download "$tag" --repo Rhiyo/UnderRailWorks --pattern '*.zip' --dir "$REL"; done
fi
export REL
[ -d "$REL" ] || { echo "no $REL: run release.sh / release-mod.sh (or DRY_RUN=1 release-mod.sh) first" >&2; exit 1; }
rm -rf "$OUT"; mkdir -p "$OUT"
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT

# What goes to Thunderstore, and under which package name: mod id (its release zip's name) -> package name. Only these
# are packaged; any other zip in dist/release (Coop, a dry run's leftovers) is refused. A package name is permanent once
# uploaded, takes only letters, digits and "_", and Thunderstore shows "_" as a space. A mod's id (mod.json, its folder
# Mods/<mod id>/) stays as it is.
declare -A PACKAGE=(
    [UnderRailWorks]=UnderRailWorks
    [WallVision]=Wall_Vision
    [HudLayout]=HUD_Layout
    [MovableWindows]=Movable_Windows
)
export PACKAGES="$(for k in "${!PACKAGE[@]}"; do echo "$k=${PACKAGE[$k]}"; done)"

# Newest zip per name: UnderRailWorks-0.0.1.zip, WallVision-0.0.1.zip... Releases only: a dev build or pre-release
# (0.0.2-dev.14) never goes to Thunderstore, which takes only X.Y.Z (docs/Versioning.md).
newest() { ls "$REL"/*.zip 2>/dev/null | sed -E 's#.*/##; s#-([0-9]+\.[0-9]+\.[0-9]+[^/]*)\.zip$# \1#' | awk '$2 !~ /-/' | sort -k1,1 -k2,2V | awk '{last[$1]=$2} END {for (n in last) print n, last[n]}' | sort; }
WORKS_VERSION="$(newest | awk '$1=="UnderRailWorks"{print $2}')"
[ -n "$WORKS_VERSION" ] || { echo "no UnderRailWorks-*.zip in $REL" >&2; exit 1; }

# Short descriptions where mod.json's is longer than Thunderstore's 250 characters.
declare -A SHORT=(
    [UnderRailWorks]="Engine upgrade and mod framework for UnderRail: 64-bit .NET 10 + FNA, any resolution, zoom, interface scale, and a mod loader with an API, a Mods screen and settings. Required by mods made for UnderRailWorks."
)
declare -A ICON=( [UnderRailWorks]="URW:WORKS" [WallVision]="WV:WALL VISION" [HudLayout]="HUD:LAYOUT" [MovableWindows]="MW:WINDOWS" )

newest | while read -r NAME VERSION; do
    [ "${VERSION#*-}" != "$VERSION" ] && { echo "skip $NAME $VERSION (a pre-release: Thunderstore versions are X.Y.Z)"; continue; }
    PKGNAME="${PACKAGE[$NAME]:-}"
    [ -n "$PKGNAME" ] || { echo "refused: $NAME-$VERSION.zip ($NAME isn't in package.sh's PACKAGE list: only those go to Thunderstore)" >&2; continue; }
    PKG="$WORK/$NAME"; rm -rf "$PKG" "$WORK/x"; mkdir -p "$PKG" "$WORK/x"
    unzip -q "$REL/$NAME-$VERSION.zip" -d "$WORK/x"
    top="$(ls "$WORK/x")"     # the zip's one folder: UnderRailWorks-0.0.1 or the mod's folder
    cp -r "$WORK/x/$top/." "$PKG/"
    # Works' own package: the logo (assets/logo/logo-256.png). A mod: its own logo, as the Mods screen shows it (the
    # picture mod.json "icon" names, else icon.png in its folder, already at the package's root), else
    # icons/<mod id>.png, else a lettered placeholder.
    modicon="$(python3 -I -c 'import json, os, sys; p = os.path.join(sys.argv[1], "mod.json"); print((json.load(open(p)).get("icon") or "").strip() if os.path.exists(p) else "")' "$PKG")"
    modicon="${modicon//\\//}"
    if [ "$NAME" = UnderRailWorks ] && [ -f "$REPO/assets/logo/logo-256.png" ]; then cp "$REPO/assets/logo/logo-256.png" "$PKG/icon.png"
    elif [ -n "$modicon" ] && [ "$modicon" != icon.png ] && [ -f "$PKG/$modicon" ]; then cp "$PKG/$modicon" "$PKG/icon.png"
    elif [ -f "$PKG/icon.png" ]; then :
    elif [ -f "$HERE/icons/$NAME.png" ]; then cp "$HERE/icons/$NAME.png" "$PKG/icon.png"
    else python3 "$HERE/make-icons.py" "$WORK" "$NAME=${ICON[$NAME]:-${NAME:0:2}}"; mv "$WORK/$NAME.png" "$PKG/icon.png"; fi
    # Thunderstore takes only a 256 x 256 PNG.
    python3 -I -c 'import struct, sys; d = open(sys.argv[1], "rb").read(24); sys.exit(0 if d[:8] == b"\x89PNG\r\n\x1a\n" and struct.unpack(">II", d[16:24]) == (256, 256) else 1)' "$PKG/icon.png" \
        || { echo "$NAME: its icon isn't a 256x256 PNG (Thunderstore needs one): $(file -b "$PKG/icon.png")" >&2; exit 1; }
    # Works' changelog (the Changelog tab on the package page): as it was at the release's tag when there is one.
    if [ "$NAME" = UnderRailWorks ]; then
        git -C "$REPO" show "v$VERSION:CHANGELOG.md" > "$PKG/CHANGELOG.md" 2>/dev/null || cp "$REPO/CHANGELOG.md" "$PKG/CHANGELOG.md"
    fi
    python3 -I - "$PKG" "$NAME" "$VERSION" "$TEAM" "$WORKS_VERSION" "$SITE" "${SHORT[$NAME]:-}" <<'EOF'
import json, os, re, sys
pkg, name, version, team, works_newest, site, short = sys.argv[1:8]
package = dict(l.split("=", 1) for l in os.environ["PACKAGES"].split("\n") if l)
pkgname = package[name]
mod = json.load(open(os.path.join(pkg, "mod.json"))) if os.path.exists(os.path.join(pkg, "mod.json")) else None
desc = short or (mod or {}).get("description", "")
if len(desc) > 250: sys.exit(f"{name}: description over 250 characters; add a short one in package.sh")
# Works refuses a mod without "id" in mod.json (a folder name is never an id: a manager names it <Team>-<Package>).
if mod is not None and not mod.get("id"): sys.exit(f"{name}: mod.json has no \"id\" (Works refuses such a mod)")
X_Y_Z = re.compile(r"^[0-9]+\.[0-9]+\.[0-9]+$")
def key(v): return tuple(int(p) for p in v.split("."))
deps = []
works = None
if mod is not None:
    # The Works version the mod says it needs (mod.json "works"): Thunderstore names one exact version.
    works = str(mod.get("works", "")).strip()
    if not X_Y_Z.match(works): sys.exit(f"{name}: mod.json \"works\" is {works!r}; Thunderstore needs a released X.Y.Z")
    if key(works) > key(works_newest): sys.exit(f"{name}: needs Works {works}, newer than the newest Works zip here ({works_newest})")
    deps.append(f"{team}-{package['UnderRailWorks']}-{works}")
    zips = os.listdir(os.environ["REL"])
    for r in mod.get("requires", []) or []:
        rid = re.split(r"[ @<>=]", r.strip())[0]
        if rid not in package: sys.exit(f"{name}: requires {rid}, which isn't in package.sh's PACKAGE list (not on Thunderstore)")
        # The required mod's newest release zip here, by exact id and numeric version.
        found = [m.group(1) for f in zips for m in [re.match(re.escape(rid) + r"-([0-9]+\.[0-9]+\.[0-9]+)\.zip$", f)] if m]
        if not found: sys.exit(f"{name}: requires {rid}, which has no release zip to depend on")
        deps.append(f"{team}-{package[rid]}-{max(found, key=key)}")
manifest = {"name": pkgname, "version_number": version, "website_url": site, "description": desc, "dependencies": deps}
json.dump(manifest, open(os.path.join(pkg, "manifest.json"), "w"), indent=2)
DOCS = "https://rhiyo.github.io/UnderRailWorks"
works_page = f"https://thunderstore.io/c/underrail/p/{team}/{package['UnderRailWorks']}/"
NO_MANAGER = ("Mod managers (r2modman, Gale, the Thunderstore Mod Manager) don't support UnderRail yet, and this site's "
              "**Install with Mod Manager** button doesn't work for this game yet. Install by hand (**Manual Download**):")
PLATFORMS = ("Built for Windows and Linux (Proton). Tested under Proton on Linux and with Microsoft's .NET inside Wine; "
             "not yet run on real Windows, the GOG version or a Steam Deck.")
if mod is None:
    readme = f"""# UnderRailWorks

{desc}

{PLATFORMS}

## Features

- Any resolution your monitor supports, including ultrawide, 4K and 8K.
- Zoom and interface scale that look right on big screens; insets keep the HUD centred on ultrawide.
- 64-bit on .NET 10, bundled: nothing else to install.
- A **Mods** screen on the main menu: switch mods on and off, set their order, see what's wrong. Mod settings are in
  **Options -> Works**.
- Mods use Works' readable names, not the game's scrambled ones, so after a game patch only Works needs an update.
- BepInEx 6 plugins and launcher mods made for the stock game run unchanged.
- Game files are never changed.

## Install

{NO_MANAGER}

1. Close the game. Extract the zip.
2. Copy its `UnderRailWorks` folder and the three start files (`underrail.exe.config`, `UnderRailWorks.Start.dll`,
   `mscoree.dll`) into the game folder, beside `underrail.exe` (Steam: right-click UnderRail -> Manage -> Browse local
   files). Leave out `manifest.json`, `icon.png`, `README.md` and `CHANGELOG.md`.
3. Start the game as usual (no launch options). The main menu has a **Mods** button.

Mods: extract each mod's zip into its own folder in the game's `Mods` folder.

## Play without Works, uninstall

- Play without Works: move the three start files out of the game folder (`underrail.exe.config` first).
- Uninstall: delete the three start files and the `UnderRailWorks` folder.
- Saves stay loadable without Works, except a save made inside a new area a mod adds (it needs that mod). Mods' data
  survives saving without Works (Works keeps a copy inside the save).

## Links

- Help: {DOCS}/Troubleshooting/
- Making mods: {DOCS}/
- Source, issues, licences: {site}
"""
else:
    readme = f"""# {mod.get('name') or name}

{mod.get('description', '')}

Needs [UnderRailWorks]({works_page}) {works} or newer, installed once into the game.

## Install

{NO_MANAGER}

1. Install [UnderRailWorks]({works_page}) first.
2. Extract this zip into a new folder in the game's `Mods` folder: `Mods/{name}/` (so `Mods/{name}/mod.json` exists).
3. Start the game: the main menu's **Mods** button switches it on and off; its settings are in **Options -> Works**.

Source and issues: {site}
"""
open(os.path.join(pkg, "README.md"), "w").write(readme)
print(f"{team}-{pkgname}-{version}: {len(deps)} dependencies, description {len(desc)} characters")
EOF
    (cd "$PKG" && zip -qr -y "$OUT/$TEAM-$PKGNAME-$VERSION.zip" .)
done
ls -la "$OUT" | tail -n +2
