# Versions and API stability

What a version number of UnderRailWorks means, what the API promises, and what a mod says about the Works it needs.
(How releases are made is in the comment at the top of `release.sh` and the repo's `works-release` skill.)

## One version number

UnderRailWorks has **one** version, `major.minor.patch`, for everything: the download, the loader, the engine fixes
and the API alike. There is no separate API version.

- The first release is **0.0.1**. Each release after it adds one to the last number: 0.0.2, 0.0.3, ...
- The middle number has no meaning yet. When it is first used, and what for, is decided later.
- **1.0.0** is far off: it comes when the framework is considered stable. Until then any release may change anything
  that isn't marked stable (below).

Works shows its version on the main menu (after the game's own), at the top of **Options -> Works**, on the first
line of `UnderRailWorks\UnderRailWorks.log` and in `works.health`.

## Releases and dev builds

| | Release | Dev build |
|---|---|---|
| Version | `0.0.2` | `0.0.2-dev.14+g638ab07` |
| What it is | the tested release | a build of the code on its way to the next release |
| Where | GitHub releases, Thunderstore | GitHub, as a **pre-release** only |
| Tests | the full release gate | the same save-safety gate and the main smoke test; the other smoke tests only for releases (provisional) |

- A dev build's number is the **upcoming** release's, then `-dev.` and the number of commits since the last release,
  so it goes up by itself and two dev builds never share one. After the `+` comes the commit it was built from, for
  reference only.
- **Order:** `0.0.1 < 0.0.2-dev.1 < 0.0.2-dev.14 < 0.0.2`. A dev build is older than the release it leads to (the
  usual meaning of a `-` suffix, as in [SemVer](https://semver.org/)). The part after `+` is never compared.
- A dev build says so wherever its version is shown: `UnderRailWorks 0.0.2-dev.14+g638ab07 (dev build)`.
- **Updates:** a player on a release is only ever told about newer releases, never about a dev build. A player on a
  dev build is told about the next release and about newer dev builds.
- **Saves** made with a dev build stay loadable by the unmodded game, exactly as with a release, with the same one
  exception: a save made inside a new zone a mod adds needs that mod (the save stays intact).
- "Dev build" is the word for a pre-release of Works; "experimental" is the word for API members (below). They are
  different things.

Thunderstore takes only `major.minor.patch`, so dev builds stay on GitHub (for now: whether dev builds ever reach mod
managers, as a second package, is open).

**Provisional** (settled for now, open to change before they matter): how long an `[Obsolete]` form of a stable member
lives, the promotion test's exact thresholds, and how light a dev build's tests may be, each as written on this page;
what the middle number will mean, and whether dev builds are ever published for mod managers, are open.

## What is the API

Everything public in the `UnderRailWorks` namespace, and nothing else:

- `UnderRailWorks.Internal` is public only because the patched game calls into it. It changes whenever it needs to.
  A mod that uses it gets a note in the Mods screen ("uses UnderRailWorks internals").
- The game's own types (scrambled names: `c5x`, `bm6`...) are not API, and they change with every game update. Works
  wraps what mods need; a gap is filled in Works, not worked around in mods ([Modding guide](ModdingGuide.md),
  "When Works doesn't have what you need"). Mods that reference the game or use Harmony anyway get a note ("may break
  with a game update").
- The API uses only .NET's, FNA's (XNA's) and Works' own types: the build fails on any other (a third party's type,
  e.g. Harmony's, would freeze its version into the API).
- `object`-typed keys (`Layer.Key`, `WorldView.Key`...) are opaque: compare them, don't look inside.

## Experimental and stable

Every public type and member is **experimental** or **stable**.

- **At 0.0.1 everything is experimental.** Nothing is stable yet.
- **Experimental** (the default): it may be renamed, changed or removed in any release. Each such change is listed
  in [CHANGELOG.md](https://github.com/Rhiyo/UnderRailWorks/blob/main/CHANGELOG.md) under that release.
- **Stable** (marked `[Stable("0.0.5")]`, the release it became stable in; the reference shows "Stable since 0.0.5"):
  from that release on it is not removed, renamed or changed in meaning without notice. When it is replaced, the old
  form keeps working, marked `[Obsolete]` with the replacement named (the compiler tells you), for a number of
  releases (provisional: at least 3 releases or 3 months, whichever is longer). A stable member never goes back to
  experimental.
- Members become stable **one at a time**, once they have been used reliably by mods over time. The test
  (provisional): the member has a test that really runs (a test command that a test script runs, not just a mention
  in a test mod's code); at least one released mod has used it across two or more Works releases without a change to
  its signature or meaning; and nobody has an open complaint about its shape. Promotions are listed in the changelog
  under "Promoted to stable".

"Experimental" doesn't mean "doesn't work". It means the name or shape may still change between releases. When that
happens, Works tells the player which mod needs an update (below), and saves are never at risk: they stay intact and
loadable by the unmodded game (except a save made inside a new zone a mod adds, which needs that mod to load).

## What a mod says about Works

A mod's `mod.json` names the **lowest Works version it needs**:

```json
{ "id": "MyMod", "version": "1.0.0", "works": "0.0.3" }
```

- It is **enforced**: on an older Works the mod isn't loaded, and the Mods screen says which Works it needs ("needs
  UnderRailWorks 0.0.3 or newer (this is 0.0.2): update Works").
- A dev build satisfies a requirement only for releases before it: `0.0.2-dev.14` satisfies `"0.0.1"`, not `"0.0.2"`.
  A mod written against a dev build can say so: `"0.0.2-dev"` means any build on the way to 0.0.2, and 0.0.2 itself.
  So to try a mod on a dev build before its release, write `"works": "0.0.2-dev"`; after the release, `"0.0.2"`. A mod
  that says `"0.0.2"` on a 0.0.2 dev build is told so: "needs UnderRailWorks 0.0.2 or newer; this is a dev build of
  0.0.2 (0.0.2-dev.14): the mod needs the release (or write "works": "0.0.2-dev" in its mod.json to allow dev builds)".
  (The mods in Works' own repository do that between releases; `release-mod.sh` turns it into the release's number
  when it releases the mod.)
- It is **required**, and must be a version: a mod without `"works"`, or with one that isn't a version, isn't loaded
  (the Mods screen says why). It is the only format version mods have: Works reads everything else in the mod
  (mod.json's other keys, content packs, data files) by it.
- **The content-pack format is experimental and versioned by `"works"`**: sections, keys, conditions and effects may
  change between Works releases like the rest of the experimental API, and a pack written for a later Works is refused
  by an older one by its `"works"` (it has no DLL for the API check below to read), never half-loaded.
- A `"requires"`, `"optional"` or `"incompatible"` entry whose mod id or version doesn't parse (`"Other < 2.0"`) is an
  error too: the mod isn't loaded, rather than the entry being read as some other id.

**Then Works checks what the mod actually uses**, before any of its code runs (`ModCheck`, metadata only), in every
.NET DLL in the mod's folder and in its `lib/` folder (the libraries Works loads for it); a DLL that can't be checked
keeps the mod from loading ("couldn't check"):

- every Works type and member it uses exists, with the same signature, and is still public;
- every override in its classes still overrides a Works method (else it would silently never be called);
- every abstract member of a Works class it derives from, and every member of a Works interface it implements, is
  implemented (else it would fail to load).

When something is missing, the mod isn't loaded and the Mods screen names what (up to five), for example "uses parts
of UnderRailWorks this version doesn't have: UnderRailWorks.Stores.Restocking". So a mod broken by a change to an
experimental member is refused by name instead of crashing the game later. Notes on a mod (grey, in its details, the
mod still loads): it uses retired API (`[Obsolete]`, still working), Works' internals, the game's own code or Harmony.

What the check can't see: a member that kept its signature but changed what it does. For a stable member that doesn't
happen without notice (a new member, the old one kept). For an experimental one the changelog says so.

## Changing the API

For Works' own developers (the steps are in `API-RULES.md` and the `works-api-change` skill):

- **New members are always experimental.**
- **An experimental member** is renamed, changed or removed outright, and the change goes in the changelog.
- **A stable member** is never changed in place: add the new form and keep the old one as an `[Obsolete("Use ...")]`
  forwarder, still marked `[Stable]`. `api/UnderRailWorks.api.txt` records the stable API of the last release, and
  the build fails when a stable type or member in it is gone or changed, when a stable member sits in or uses an
  experimental type, or when a game or third-party type shows in the API.
- Never change a public `const` or a default parameter value of a stable member in place: mods compile them into
  themselves.
- New events and hooks run their handlers inside Works' error handling (a handler that throws is reported, and
  switched off after 10 failures in a row), so adding one is always safe.

## A mod's own versions and its save data

A mod's `"version"` in `mod.json` is the player-facing one; other mods depend on it with
`"requires": ["Other >= 1.2"]`. It compares as Works' own versions do: the numbers first, then a version with a `-`
suffix is lower than the same numbers without one (`1.2.0-beta` < `1.2.0`), so `"Other >= 1.2.0"` doesn't accept a
beta and the update check offers the release to someone on its beta. A mod's save data outlives it: a save made with
version 1 of a mod is loaded by version 2. The save records which version of each mod wrote its data
(`SaveData.WrittenBy`; null for data from before Works recorded it), so a mod can migrate an older layout when a save
loads. Data of a mod that isn't installed is kept in the save untouched, with the version that wrote it. Works'
own file in the save's folder (`UnderRailWorks.json`, and `<name>.char.works.json` beside an exported character) is
written back with everything a later Works added kept as it was and its `format` number never lowered, so going back
to an older Works, or sharing a save folder with one, loses nothing a newer one wrote.

## When something breaks anyway

- **Said early:** every release's notes have a "Behaviour changes:" line for mod authors ("none." when none), and
  dev builds come out as GitHub pre-releases, so mod authors can try what's coming before players get it.
- **Contained:** a mod that breaks doesn't take the game down: its failing handler is reported with its name, switched
  off after repeated failures, and the Mods screen shows which mod had errors.
- **Tested on results:** `tools/smoketest/smoke.sh`, `drawing.sh` and the other smoke tests check what the API does
  (damage dealt, what an event passes, what a save holds). `build/api-coverage.txt` (every build) lists which API
  members code that a test run reaches refers to, which only shipped mods use, and which nothing.

## Game updates

Works reaches the game through readable wrappers tied to one game build (`WorksApi.MadeForGameVersion`). After a game
update:

1. At start, Works checks every game member it looks up and installs its hook groups one by one; a group that fails
   leaves the rest working.
2. If anything didn't fit, the player is told once on the main menu which parts, and that mods using them may not
   work. Mods can read `WorksApi.Unavailable` and say so themselves.
3. Works is then updated for the new game build.

When the update moved code Works patches before the game starts (an unsupported game version), the player is told,
with the link to Works' latest release, and the game starts without Works and mods; the message comes again once a
week while that lasts, and mods come back at the first start after a Works update. Saves made meanwhile keep their
mods' data: Works keeps a copy inside each save, which the stock game carries along, and restores it from there; it is
as it was at that save's last save with Works (mods don't run without Works, so it hasn't changed).

Mods built only on the API need nothing: the same mod DLL keeps working on the updated Works.

## Testing aids

- `tools/smoketest/smoke.sh`: one scripted session with the build and the test mods, over the loader's rules and the
  API areas mods use most. `tools/smoketest/loader.sh`: the loader's own rules, `"works"` among them (a mod needing a
  newer Works, a dev build and its own release). `tests/Works.Tests` (`dotnet test`, run by `build.sh`): the version
  comparison.
- `tools/savecheck/check-saves.sh --play`: saves stay loadable by the stock game.
- `WORKS_FAIL_GROUP=<group name>` (environment): that hook group fails at start, as after a game update.
- `tools/testmods/HalfBroken`: fails in Load after registering things; nothing it registered may stay.
- `tools/testmods/NeedsNewer`: built against a stand-in for a newer Works; must be refused by name.
