---
name: works-new-mod
description: Add a new mod or example mod to the UnderRailWorks repo end to end - folder and mod.json (with "works" set to "<next>-dev"), building with build.sh's mod() or the SDK template, NOTES.md/README, finding the Works API to use (only the public API), testing it in game, installing it without replacing its folder, and its release with release-mod.sh (never run unasked). Use when asked to make, port or start a mod, an example, a content pack or a test mod; also read before changing what a shipped mod is.
---

# A new mod or example

Mods in this repo are written against Works' public API only (`namespace UnderRailWorks`): never the game's scrambled
names, never a reference to the game exe. A mod is also a probe of the framework: what it needs and Works lacks is
added to Works (the `works-api-change` skill), for every modder, not worked around in the mod.

## 1. Which kind

| Kind | Where | Built by build.sh into | Released |
|---|---|---|---|
| Shipped mod | `mods/<Name>/` | `dist/mods/<Name>` (every folder in `mods/` automatically) | its own GitHub release, `release-mod.sh` |
| Example | `examples/<Name>/` | `build/Mods/<Name>`, once its name is in `EXAMPLE_MODS` in build.sh (a content pack: the `for m in CampfireCooking` line) | no |
| Test mod | `tools/testmods/<Name>/` | `build/Mods/<Name>` (its own `mod` line in build.sh) | never |

Ask the owner before making a new shipped mod: it becomes a download players rely on. Co-op is never released.

## 2. The folder

- `<Name>.cs` (one or more `.cs` files: `mod()` in tools/modbuild.sh, which build.sh uses, compiles them all),
  `mod.json`, and whatever the mod ships (`content/*.json`, `data/`, `i18n/<language>.json`, `icon.png`: the 256x256
  PNG logo on the Mods screen, pictures, sounds). `mod()` copies every file except `*.cs`, `NOTES.md` and `TODO.md`
  into the built folder (so no `settings.ini` or other local files in the source folder).
- A mod runs on Windows and Linux alike: file and folder names spelled in the exact case they have on disk,
  `Path.Combine` for paths, `InvariantCulture` for numbers in files, no path of your own machine anywhere
  (docs/internal/portability.md; a mod that ships a native or third-party DLL: its sections 1 and 2).
- `mod.json` (docs/ModJson.md has every key):
  ```json
  { "id": "Name", "name": "Readable Name", "version": "0.0.1", "author": "UnderRailWorks", "works": "0.0.1-dev",
    "description": "What it does, for the Mods screen.",
    "updateKeys": ["GitHub:Rhiyo/UnderRailWorks@Name"] }
  ```
  - `"works"` is the lowest Works the mod needs. While it's written beside unreleased Works it names the next release's
    dev builds: `"<next>-dev"`, where next = `Release` in `src/Runtime/Version.cs` + 1 in the last number (Release
    0.0.0 -> `"0.0.1-dev"`). release-mod.sh turns it into `"<next>"` once that Works release is tagged.
  - `"version"`: leave it alone between releases (release-mod.sh sets it).
  - `"multiplayer": "client"` only for a mod that changes just the player's own screen; `"startsOff": true` for
    gameplay rules a player should choose.
  - `"id"` is required (no fallback to the folder's name): 1 to 64 ASCII letters, digits, `_` and `-`, starting with
    a letter or digit, no `.`, not a Windows device name; compared ignoring case (docs/ModJson.md). It is permanent
    once released (settings, save data and other mods use it). Reserved: `Works`, `profiles`, `tokens`, anything
    starting with `UnderRailWorks`.
- The code: one public class `public sealed class Name : WorksMod` with `public override void Load()`; register
  everything there with `this` as owner (hooks: `Area.Event.Add(this, e => ...)`), so Works can remove it when the mod
  is switched off or reloaded. Settings: a `ModConfig` class and `GetConfig<T>()` (Works writes
  `UnderRailWorks\config\<id>.ini` and builds the mod's section in Options -> Works). Keys: `Keybinds`. Text:
  `i18n/` and `T("key")`. Interface: read docs/UI.md first (any resolution and interface size; reuse the game's popups).
- Comments: a header comment saying what the mod does and how a player uses it; comments from the code, as Works'.
- A shipped mod gets a `NOTES.md` (rules the owner gave for it, decisions, measurements, traps: what the code doesn't
  say), started like this:
  ```markdown
  # <Name>: notes for whoever works on it next (person or AI)

  What the code doesn't say: the owner's rules for this mod, decisions and why, things measured, traps.

  - (one line per rule or fact, with the date or the measurement behind it)
  ```
  An example gets a `README.md`: what it shows, which API areas it uses (examples/Noisemaker/README.md).

## 3. Find the API first

- `tools/site/areas.txt` is the map: every public type by area. Then search the concept, not one name:
  `grep -iE "barter|merchant|trade" build/api-docs.txt` (after a build) and docs/API.md.
- `docs/Cookbook.md` has a compiled example per area; `examples/` has whole mods (a minimap, quests, dialogs, UI,
  drawing: Lantern and Hologram, content packs: TheProspector, CampfireCooking).
- Use what exists. When something is missing: the `works-api-change` skill (a low-level member and, where it helps,
  an intent-level one built on it), in its own commit, then the mod uses it. Never Harmony on scrambled names in our
  mods; `GameCode` stable names (examples/StableNames) exist for third-party mods that must patch the game.

## 4. Build and test

- In the repo: `nice -n 19 ./build.sh` compiles it against `FNA.dll` and `UnderRailWorks.dll` only (a scrambled name
  can't compile). No new warnings. `tools/build-mod.sh <mod folder> [--zip]` rebuilds just one mod against the built
  Works (Linux only, Mono's mcs; on Windows use the SDK template below).
- Outside the repo (or to check the SDK path): `sdk/template` (copy, rename `MyMod`, `dotnet build`; `-t:PackMod`
  makes the zip). tools/sdk-test.sh checks the template on every build.
- In game: a smoke script or a check in one (the `works-test` skill). Test copies load only the released mods and
  WorksTest; add yours with `EXTRA_MODS="<Name>"` for gamecopy. A shipped mod's own tests go into `MOD_TESTS` in
  release-mod.sh so its release runs them. Drive the game by hand only through the `run-underrail` skill.
- **Every example and released mod is in `tools/smoketest/examples.sh`** (it loads all of `examples/` and the released
  mods, and runs before every release and dev build): give the new one a line in its `REG` table (the hook or content
  its main feature hangs on, as `wt.modreg` prints it) and a check of the feature itself, by a log line the mod writes
  (`Log.Info` where the feature acts: a modder reading the log learns from it too) or a console result. Without a
  `REG` line the run fails. What only a person can judge goes into its README's "how to try it".
- Interface: check at 1280x720 and at a large wide size (e.g. the run-underrail skill's `launch.sh 5120 1440`, Linux
  only; on Windows set the resolution in the game's options by hand), full-size crops.

## 5. Install

After a change, install what the work was about into the Steam game with the game closed (the `works-install`
skill): copy the built folder **over** the installed one (`cp -r dist/mods/<Name>/. "$GAME/Mods/<Name>/"`), never
delete or replace the folder (players' files may be in it; settings are in `config\` but older mods kept
`settings.ini` there). Examples from `build/Mods/<Name>` only when the work was about them; never test mods.

## 6. Release (only when the owner asks)

`./release-mod.sh <Name> [X.Y.Z] -F notes.md` (notes drafts in tools/release-notes/): clean `main` (or `release/*`) in sync with origin,
UnderRail closed, a new tag `<Name>-v<version>`; it builds from scratch, runs smoke.sh, examples.sh and the mod's `MOD_TESTS`,
sets `"works"` to a released Works, packages, tags, pushes (branch and tag at once) and publishes; the notes are kept
in `dist/release/<Name>-<version>.md`. A mod needing a dev build of Works can only
be a pre-release (`0.1.0-preview.1`) until that Works is released. `DRY_RUN=1` builds the zip and prints the notes
without publishing. **Never run it, even dry, without being asked; never for Co-op.**
