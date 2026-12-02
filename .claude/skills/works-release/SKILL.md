---
name: works-release
description: Releasing UnderRailWorks (release.sh) or one of its mods (release-mod.sh) - what to do before (API review, CHANGELOG section, notes with a "Behaviour changes" line, the manual checks - one Steam launch, a real Windows install, one mod-manager install), the automated gate, --dev pre-releases, and switching GitHub Actions on for the docs deploy and off again. Use only when the owner asks for a release or a dev build, or asks what a release needs. Never run release.sh or release-mod.sh unasked, and never release Co-op.
---

# Releasing

**Only when the owner asks.** Releasing pushes `main`, tags, and publishes on GitHub; it can't be taken back quietly.
Never release Co-op. Versions and what may change between releases: docs/Versioning.md. The scripts' header comments
are the reference; this is the order of work around them. **Linux only:** both scripts build with Mono and run
the gate under Proton and gamescope; there is no Windows equivalent yet.

## What exists

| Command | Makes |
|---|---|
| `./release.sh 0.0.2 -F notes.md` | a Works release: exactly `Release` in src/Runtime/Version.cs + 1 in the last number; the repo's "latest" release |
| `./release.sh --dev -F notes.md` | a dev build of the next release, `<next>-dev.<commits since the last tag>`, a GitHub **pre-release**; no file changed |
| `./release.sh --dry-run ...` | the version and notes checks and what it would release, nothing else (no git, `gh` or running-game checks) |
| `./release-mod.sh <Mod> [X.Y.Z] -F notes.md` | one mod from `mods/<Mod>`, tag `<Mod>-vX.Y.Z`, never "latest"; a version with `-` is a pre-release |
| `tools/test-mods.sh <version>` | run by hand when you want them (release.sh doesn't): every example built into dist/test-mods/ (a zip each + all-examples), for testers, never uploaded |
| `DRY_RUN=1 ./release-mod.sh ...` | the mod's zip and notes in dist/release, nothing published (`SKIP_TESTS=1` skips its tests) |

Both (except their dry runs) refuse unless on `main` or `release/*`, clean, in sync with origin, with a new tag, `gh` logged in and UnderRail
closed. Anything failing stops them before anything is pushed. Mod-Thunderstore packages: tools/thunderstore
(releases only, never a dev build).

## Before a Works release

1. **The API review** (API-RULES.md "Before a release"; the `works-review` skill for the whole-project review):
   findings settled with the owner, the decisions in DECISIONS.md.
2. **CHANGELOG.md**: rename `## Unreleased (X.Y.Z)` to `## X.Y.Z - <date>` (release.sh refuses without it) and
   start a new `## Unreleased (<next>)`.
3. **Notes** (tools/release-notes/works-X.Y.Z.md): what changed for players and modders, and a line
   `Behaviour changes: ...` (`none.` when there are none: release.sh refuses notes without one).
4. `FixVersion.ForGame` matches the game the release is built against (release.sh checks; changing it is a decision:
   the `works-game-update` skill).
5. `tools/smoketest/passthrough.sh` passes (no mods = the stock game's logic).
6. **Manual checks** (no script can do these; the owner or a tester, recorded in the notes or TODO.md):
   - **one launch from Steam itself** (inside Steam's Linux runtime container: test runs don't use it, and it has
     broken Works before: docs/internal/traps.md), to the main menu and into a game;
   - **a real Windows install** (the gate's msnet.sh runs the Windows start route, the Steam helper and the saves on
     Microsoft's .NET Framework inside Wine; what only a Windows PC shows: docs/internal/portability.md, "Testing");
   - **one mod-manager install** (r2modman or Gale with the `underrailworks` loader; tools/thunderstore/README.md).
7. Steam running when the gate will run steam.sh, the one test that connects to Steam (`affected.sh --release`
   names it when the Steam helper or the start files changed since the last release).
8. The Microsoft .NET prefix exists (`tools/smoketest/msnet.sh --setup`, once per machine: about 2 GB, 6-15
   minutes, needs winetricks and xvfb-run; `MSNET_PFX` in `.env`): the gate's msnet.sh stops a release without it.
9. Anything new in the zip (a file, a dependency, a build step) follows docs/internal/portability.md: built for
   every CPU and both systems, third-party binaries from upstream and hash-pinned, no build paths.

## The gate (inside release.sh; nothing to run by hand)

`./build.sh` from scratch (`WORKS_RELEASE=1`: the build is that version), the generated docs equal to the committed
ones, no `[Stable]` member without a test that runs (build/api-coverage.txt), then `tools/check-release.sh`,
`tools/savecheck/check-saves.sh --play`, `tools/smoketest/smoke.sh`, `tools/smoketest/examples.sh` (every example
and released mod loads, registers and does its main feature against this build); a release (not `--dev`) also what
`tools/smoketest/affected.sh --release` names: the core (nomods, passthrough, drawing for Wall Vision, msnet:
Microsoft's .NET Framework and XNA in a Wine prefix) and the scripts for what changed since the last release (drawing also at 3840x2160, UI 200%). Then it packages `UnderRailWorks-<version>.zip` (start files + the UnderRailWorks folder + LICENSE.txt +
THIRD-PARTY-NOTICES.txt), writes the notes (the description, the game version read from the exe, the Steam build,
install steps, SHA-256), commits Version.cs and `api/UnderRailWorks.api.txt` (the stable API from now on), tags,
pushes and runs `gh release create`. The gate takes well over an hour: run it with nothing else testing.

`--dev` runs the lighter gate (check-release, check-saves --play, smoke.sh, examples.sh: mod authors try dev builds
against the examples; and msnet.sh when its prefix exists; provisional, docs/Versioning.md).

## The docs site and GitHub Actions

GitHub Actions are **switched off** on the repo (Rhiyo/UnderRailWorks) except while needed. Pushing `main` (which
release.sh does) deploys the site only while they're on (.github/workflows/docs.yml). Around a release, with the
owner's go-ahead:

```bash
gh api -X PUT repos/Rhiyo/UnderRailWorks/actions/permissions -F enabled=true -f allowed_actions=all    # on
# release; then watch the Docs run: gh run list --workflow docs.yml --limit 3, gh run watch <id>
gh api -X PUT repos/Rhiyo/UnderRailWorks/actions/permissions -F enabled=false                         # off again
```

A docs-only change can be deployed the same way (Actions -> Docs -> Run workflow, or `gh workflow run docs.yml`)
once pushed. Check the site (rhiyo.github.io/UnderRailWorks) before switching Actions off.

**A release alone doesn't deploy the site**: the Docs workflow runs only on a push that touches `docs/`, and a
release's push (the version and the API baseline) usually doesn't. So after every release, with Actions on, run
`gh workflow run docs.yml` and watch it finish (release.sh reminds you at the end).

If a release stops partway, release.sh says what to do: before the push (nothing pushed; it's atomic) it prints the
commands that undo the local commit and tag; if the push went through but `gh release create` failed, it prints the
exact `gh release create ...` to run again. The notes stay in `dist/release/UnderRailWorks-<version>.md` beside the zip.

## A mod release

1. Its `mod.json` `"works"`: a released Works (release-mod.sh turns `"0.0.2-dev"` into `"0.0.2"` once v0.0.2 is
   tagged; before that only a pre-release of the mod can be made).
2. Notes in tools/release-notes/mod-<Mod>-X.Y.Z.md.
3. `./release-mod.sh <Mod> X.Y.Z -F tools/release-notes/mod-<Mod>-X.Y.Z.md`: builds, runs smoke.sh, examples.sh and
   the mod's `MOD_TESTS` (Wall Vision: drawing.sh), packages `<Mod>-X.Y.Z.zip` (the folder players drop into `Mods`, with LICENSE.txt), commits mod.json,
   tags, pushes, publishes.

## After

- Install the released build into the Steam game (the `works-install` skill) and check the main menu shows the version.
- Tell the owner the release URL, what the gate ran (pass counts), and which manual checks are still open.
- Thunderstore upload (tools/thunderstore/package.sh) and announcements are the owner's steps.

## VirusTotal

`.github/workflows/virustotal.yml` scans every published Works release (the zip and the start files, launcher,
patching library and Steam helper inside it), appends the report links to the release notes and updates the README's two
badges (latest release, latest dev build; JSON on the `badges` branch). It needs GitHub Actions switched on when the
release is published and the repository secret `VIRUS_TOTAL_API_KEY`. Actions stay off otherwise: run the release
through `tools/actions.sh with ./release.sh ...`, which switches them on, waits for the runs the release started
(VirusTotal, docs) and switches them off again; `tools/actions.sh run docs.yml` does the same for one workflow. It runs only at release time; to re-check later
(e.g. after an antivirus report), `tools/actions.sh run virustotal.yml -f tag=<tag>`.
