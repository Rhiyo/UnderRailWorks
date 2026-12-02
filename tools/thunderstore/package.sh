#!/usr/bin/env bash
# Thunderstore packages from the release zips (release.sh / release-mod.sh put them in dist/release):
#   tools/thunderstore/package.sh                 every zip in dist/release, newest version of each
#   TEAM=YourTeam tools/thunderstore/package.sh   the Thunderstore team (namespace) the packages are uploaded under
#   tools/thunderstore/package.sh --from-github   the published releases' zips instead (each release script builds
#                                                 from scratch, so dist/release only keeps the last one made)
# Writes dist/thunderstore/<Team>-<Name>-<version>.zip, each with what Thunderstore requires at its root: manifest.json
# (name, version, description <= 250 characters, website, dependencies), icon.png (256x256: Works' logo for Works; for a
# mod its own logo, mod.json "icon" or icon.png in its folder, else tools/thunderstore/icons/<Name>.png if there is one,
# else a lettered placeholder) and README.md.
#   UnderRailWorks: the release folder's contents at the root (as players copy them into the game folder): the three
#   start files and the UnderRailWorks folder (README.md there is Works' own; the package's README.md, manifest.json and
#   icon.png at the root are Thunderstore's).
#   A mod: its folder's contents at the root (mod.json among them; players extract it into Mods/<Name>/, and a mod
#   manager's mods folder takes one package per folder). Dependencies: UnderRailWorks, and each mod.json "requires".
# Mod managers (r2modman, Gale; the "underrailworks" loader, tools/thunderstore/README.md) put the package's
# UnderRailWorks folder into <profile>/UnderRailWorks and its start files at the profile's root (copied into the game
# folder at each start; never into <profile>/UnderRailWorks, where the Steam helper would get the stand-in mscoree.dll) and
# each mod into <profile>/mods/<Team>-<Name>/: so every mod.json must name its "id" (the folder's name isn't it there).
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

# Newest zip per name: UnderRailWorks-0.0.1.zip, WallVision-0.0.1.zip... Releases only: a dev build or pre-release
# (0.0.2-dev.14) never goes to Thunderstore, which takes only X.Y.Z (docs/Versioning.md).
newest() { ls "$REL"/*.zip 2>/dev/null | sed -E 's#.*/##; s#-([0-9]+\.[0-9]+\.[0-9]+[^/]*)\.zip$# \1#' | awk '$2 !~ /-/' | sort -k1,1 -k2,2V | awk '{last[$1]=$2} END {for (n in last) print n, last[n]}' | sort; }
WORKS_VERSION="$(newest | awk '$1=="UnderRailWorks"{print $2}')"
[ -n "$WORKS_VERSION" ] || { echo "no UnderRailWorks-*.zip in $REL" >&2; exit 1; }

# Short descriptions where mod.json's is longer than Thunderstore's 250 characters.
declare -A SHORT=(
    [UnderRailWorks]="Engine upgrade and mod framework for UnderRail: 64-bit .NET 10 + FNA, any resolution, zoom, interface scale, and a mod loader with an API, a Mods screen and settings. Required by every UnderRail mod here."
    [Coop]="Play UnderRail together (2-4 players): the host opens a lobby for a new or saved game, others join with their own characters. Walking, fighting, looting, trading, conversations and travelling as a group."
)
declare -A ICON=( [UnderRailWorks]="URW:WORKS" [WallVision]="WV:WALL VISION" [Coop]="CO:CO-OP" [HudLayout]="HUD:LAYOUT" [MovableWindows]="MW:WINDOWS" )

newest | while read -r NAME VERSION; do
    [ "${VERSION#*-}" != "$VERSION" ] && { echo "skip $NAME $VERSION (a pre-release: Thunderstore versions are X.Y.Z)"; continue; }
    PKG="$WORK/$NAME"; rm -rf "$PKG" "$WORK/x"; mkdir -p "$PKG" "$WORK/x"
    unzip -q "$REL/$NAME-$VERSION.zip" -d "$WORK/x"
    top="$(ls "$WORK/x")"     # the zip's one folder: UnderRailWorks-0.0.1 or the mod's folder
    cp -r "$WORK/x/$top/." "$PKG/"
    # Works' own package: the logo (assets/logo/logo-256.png). A mod: its own logo, as the Mods screen shows it (the
    # picture mod.json "icon" names, else icon.png in its folder, already at the package's root), else
    # icons/<Name>.png, else a lettered placeholder.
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
    python3 -I - "$PKG" "$NAME" "$VERSION" "$TEAM" "$WORKS_VERSION" "$SITE" "${SHORT[$NAME]:-}" <<'EOF'
import json, os, re, sys
pkg, name, version, team, works, site, short = sys.argv[1:8]
mod = json.load(open(os.path.join(pkg, "mod.json"))) if os.path.exists(os.path.join(pkg, "mod.json")) else None
desc = short or (mod or {}).get("description", "")
if len(desc) > 250: sys.exit(f"{name}: description over 250 characters; add a short one in package.sh")
# Works refuses a mod without "id" in mod.json (a folder name is never an id: a manager names it <Team>-<Name>).
if mod is not None and not mod.get("id"): sys.exit(f"{name}: mod.json has no \"id\" (Works refuses such a mod)")
deps = []
if mod is not None:
    deps.append(f"{team}-UnderRailWorks-{works}")
    for r in mod.get("requires", []) or []:
        rid = re.split(r"[ @<>=]", r.strip())[0]
        # The required mod's version as packaged now (its zip in dist/release): Thunderstore names an exact version.
        found = sorted(f for f in os.listdir(os.environ["REL"]) if f.startswith(rid + "-") and f.endswith(".zip"))
        if not found: sys.exit(f"{name}: requires {rid}, which has no release zip to depend on")
        deps.append(f"{team}-{rid}-{found[-1][len(rid)+1:-4]}")
manifest = {"name": name, "version_number": version, "website_url": site, "description": desc, "dependencies": deps}
json.dump(manifest, open(os.path.join(pkg, "manifest.json"), "w"), indent=2)
title = (mod or {}).get("name", "UnderRailWorks")
if mod is None:
    works_readme = os.path.join(pkg, "UnderRailWorks", "README.md")
    readme = open(works_readme).read() if os.path.exists(works_readme) else ""
    head = f"""# UnderRailWorks

{desc}

## Install with a mod manager
In a mod manager that supports UnderRail (r2modman, Gale, the Thunderstore Mod Manager): pick UnderRail, install the mods you want (this comes with them), and start the game from the manager ("Start modded"). "Start vanilla" there, or starting from Steam, plays the unmodded game.

## Install (manual download)
1. Close the game. Extract this zip and copy its `UnderRailWorks` folder and the three start files (`underrail.exe.config`, `UnderRailWorks.Start.dll`, `mscoree.dll`) into the UnderRail folder (Steam: right-click UnderRail -> Manage -> Browse local files). The zip's `manifest.json`, `icon.png` and this README are for the mod manager; leave them out.
2. Start the game from Steam as usual (Windows, Linux and Steam Deck alike; no launch options): the main menu has a **Mods** button.

Mods: extract each mod's zip into its own folder in the game's `Mods` folder (`Mods/<Mod name>/`).
Play without Works: move `underrail.exe.config`, `UnderRailWorks.Start.dll` and `mscoree.dll` out of the game folder; uninstall: delete those three and the `UnderRailWorks` folder. No game file is changed, and saves always stay loadable by the unmodded game.

---

"""
    open(os.path.join(pkg, "README.md"), "w").write(head + readme)
else:
    open(os.path.join(pkg, "README.md"), "w").write(f"""# {title}

{mod.get('description', '')}

Needs [UnderRailWorks]({site}) {works} or newer (installed once into the game; see its page).

## Install with a mod manager
In a mod manager that supports UnderRail (r2modman, Gale, the Thunderstore Mod Manager): install it there (UnderRailWorks comes with it) and start the game from the manager. Switching it off in the manager keeps it from loading.

## Install (manual download)
Extract this zip into a new folder in the game's `Mods` folder: `Mods/{name}/` (so `Mods/{name}/mod.json` exists).
It's switched on from the main menu's **Mods** button; its settings are in **Options -> Works**.

Source, issues and other mods: {site}
""")
print(f"{team}-{name}-{version}: {len(deps)} dependencies, description {len(desc)} characters")
EOF
    (cd "$PKG" && zip -qr -y "$OUT/$TEAM-$NAME-$VERSION.zip" .)
done
ls -la "$OUT" | tail -n +2
