---
name: works-api-change
description: Steps for adding, renaming, moving or removing anything public in UnderRailWorks' API (namespace UnderRailWorks in src/Runtime) - a new member, event, type or hook, or a change to one - and for the API design review before a release. Use whenever a change makes something public, changes a public signature or comment, or a feature needs "a way for mods to" do something. Also use before writing a mod or a game feature, to find what Works' API already offers for it (step 1), so nothing is added that exists.
---

# Changing the UnderRailWorks API

The rules and the reasons for them are in `API-RULES.md` (repo root). These are the steps. Don't skip the search
(step 1) or the comment check (step 4): skipping those is how the duplicates and the wrong comments got in.

## 1. Look for it first (also when writing a mod: what does Works already offer?)

- Read `tools/site/areas.txt` (5 KB): every public type, by area, with what each area is for. It's the map of the
  API; the full reference (`docs/API.md`, 220 KB) is for searching, not reading whole.
- Build once if `build/api-docs.txt` is missing (`./build.sh`), then search it and `docs/API.md` for the *concept*,
  using a few words for it, not just the name you have in mind:
  `grep -iE "trade|barter|merchant" build/api-docs.txt`.
- Search `src/Runtime` for the game call you're about to wrap (e.g. `amw(`): a member may already call it.
- Writing a mod: list the members you found and use them; only what's truly missing becomes a new API (step 2 on).
- If something close exists, extend it, or write in both comments how they differ and which to use. Tell the user
  when you find a near-duplicate rather than adding a second one.

## 2. Pick its home and name

- **First: does it belong in Works at all?** (API-RULES.md, "General, not shaped by one mod".) Name a second use that
  isn't the mod asking for it, different in kind; "another multiplayer mod" alone doesn't count. Works gets the
  mechanism, the mod keeps the policy (who decides, distances, wording, what goes over the network). Anything that
  changes the game for a party or a copy is opt-in. No "Co-op", and no roles from its design ("the host's character", "a joiner"), in names, comments or text. If the
  need comes from Co-op: the plumbing goes into `mods/Coop` (it may use the game directly), and only the small
  general piece it needs from Works (never reflection into Works' internals) is added here. No second use: stop,
  it lives in the mod.
- Its area's class (`tools/site/areas.txt` lists the areas and their types). Events go in `GameEvents` only if
  they're game-wide (the `GAME_WIDE` list in `tools/apidoc/apidoc.py`).
- Part of the game's interface: name it by what the player sees (API-RULES.md, "Names"): `...Menu` for a list of
  buttons, `...Screen` for something that fills the screen on its own, `Windows`/`Window` for in-game windows; its
  "was built" event is the class's `Created`.
- Search the whole API for the name you picked (`grep -w Name build/api-docs.txt`). The same word must not mean
  something else elsewhere.
- An event: `Hook<Action<T>>` with one argument object T (`Cancellable` if it can be vetoed), named `-ing` (before,
  can cancel) or `-ed` (after), without its area's name in it. Why one object: a class can gain fields later without
  touching any mod, while a delegate's parameters (`Action<string, bool>`) can never change without breaking every
  mod that handles it.
  - T is a new class made for the event (`XxxChange`, `XxxStart`...), never an entity the API uses elsewhere
    (`Character`, `Item`, `UiElement`, a widget, a config): wrap it (`CombatTurn { Character }`). The build checks
    that T appears nowhere in the API but in handlers and other argument classes.
  - No delegate type of its own, no `ref`/`out`, no returned value to change something: a settable property on T
    (`LayerTint.Color`). `Func<T, R>` only for a `ReplaceHook` (`Func<T, bool>`) or a "first answer" hook, and its
    comment says what the handler returns (the build checks for "return").
  - Called per frame or per layer: reuse one T (as `LayerStart`, `LayerTint`), loop over `hook.Snapshot` without a
    closure, and say "don't keep it" in T's comment.
- Every event was converted to this before 0.0.1: the [loose-events], [func-hooks] and [entity-args] sections of
  tools/apidoc/exceptions.txt stay empty and nothing is added to them.
- A new type: add it to one area in `tools/site/areas.txt`.
- It is **experimental**: no attribute. Never mark a new member `[Stable]` (that's step 7, much later).
- A public enum: every member's number written out (`Melee = 0, Ranged = 1`). Enums are **append-only, even when
  experimental**: a new member goes at the end with the next unused number; never renumber or reuse a number (built
  mods have them compiled in). The build fails on a member without a number. Default parameter values are compiled
  into mods too: a changed default reaches a mod only when it is rebuilt.

## 3. Write it

- Raise events through the hook (`Area.Event.Run(h => h(args))`, after an `.Any` check when building the arguments
  costs something). Never use a C# `event`.
- A rename or move of an **experimental** member (anything without `[Stable]`): outright, no forwarder. Update every
  use in the repo, comments and docs included (`git grep -nw OldName -- '*.cs' '*.md'`), and add a line to
  CHANGELOG.md under "Unreleased" (Changed or Removed: old name -> new name). Works refuses a mod that still uses the
  old name, by name.
- **Every use in the mods and examples, in the same commit** (a rename, and just as much a change in what a member
  does: the build passes then, and the mods quietly do the wrong thing, as has happened). Find them:
  `git grep -nw Member -- mods examples tools/testmods tools/cookbook docs`, content packs' JSON included (ids, names,
  dialog anchors); `build/test-map.txt` lines `examples.sh <member>` (what the examples and released mods reach);
  `build/api-coverage.txt` "Used by a shipped mod, no test that runs". Fix each, and its README if it describes it.
- A rename or move of a **stable** member: the new member (experimental), and the old one kept, still `[Stable]`,
  as an `[Obsolete("Use Area.New")]` forwarder (a property returning the new member, or a method calling it). The
  build fails if a stable member disappears or changes (api/UnderRailWorks.api.txt). Changelog: Changed, with the
  old name marked obsolete.

- Code that touches files, paths, cultures or anything that differs between Windows and Linux (Works runs on both, and
  is tested only under Proton): docs/internal/portability.md, "Code that differs between systems" (`FileRetry` for
  replacing files, `Path.Combine`, exact case, `InvariantCulture`).

## 4. Its comment, from the code

- A `//` comment right above it: what it is, what it returns or does, when to use it, what it refuses (false/null
  when...). Write it while reading the member's code, not from the plan.
- Every member of a group gets its own comment. Don't let one comment cover the line below.
- Reread the comments above and below the place you edited: an insertion must not leave a comment over the wrong
  member.
- Mention related members by their full name (`Trade.IsOpen`), so a reader can find them.

## 5. Build and check

- `./build.sh`. The API rules check fails the build on: a member or type without a description, an event in
  `GameEvents` that isn't game-wide, a hook whose handler isn't `Action<T>` / documented `Func<T, R>` with T an
  argument class made for events, a type in no area. Fix what it reports.
  Don't add to `tools/apidoc/exceptions.txt`: that list is only for parts from before the rules. When the build
  says an exception was fixed, delete its line.
- No CS0618 (obsolete) warnings from the repo's own mods.
- Read your members in the regenerated `docs/API.md`, as a modder would.
- A behaviour change: run the test that covers it (the `run-underrail` skill; `tools/smoketest/*.sh`), or add a
  `wt.*` command to WorksTest and a check to a smoke test. `tools/smoketest/affected.sh` names
  `tools/smoketest/examples.sh` whenever a changed member is one an example or released mod uses: run it with
  `--since <the commit before your change>` and `SAVE=<a save folder of your own>` (or SAVE in `.env`;
  tools/smoketest/README.md says what save it expects). It loads every one and plays the
  main feature of those using a changed member (`build/example-use.txt`: each mod's members), and says which and why.
  The in-game scripts are Linux only (Proton, gamescope); on Windows test by hand and say what you couldn't run.
- A new or changed Harmony patch on the game: it must do nothing while no mod uses its API (return at once while its
  hook has no handler; Works' own handler added only once a mod uses the intent-level member). List it in
  `tools/smoketest/passthrough-patches.txt` with the reason, from its code, and run `tools/smoketest/passthrough.sh`.
- Add an example to the cookbook (`tools/cookbook/Cookbook.cs`) when it's something modders will look for.

## 6. The docs go with it

- `./build.sh` regenerates the API reference (`docs/API.md`), the console page (`docs/Console.md`) and the cookbook
  (`docs/Cookbook.md`). Commit them in the same commit as the code they describe: `git status docs/` after the build
  shows what changed. Never edit those three by hand.
- A change a modder would notice also updates the hand-written pages that mention it (`git grep -nw Name -- docs
  README.md examples`): the guides, mod.json, Content packs, Versioning, Drawing, Multiplayer, Interface rules.
- Pushing `main` deploys the site (rhiyo.github.io/UnderRailWorks, the Docs workflow). Pushing still needs the
  user's go-ahead. `release.sh` refuses to release while the generated pages don't match the code.

## 7. Promoting a member to stable (rare; a decision for the owner)

A member becomes stable one at a time, when it has been used reliably by mods over time (docs/Versioning.md). The
test, provisional:

- **It has a test that really runs**: a `wt.*` command in tools/testmods/WorksTest that uses it and that a smoke
  script in tools/smoketest runs and checks. `build/api-coverage.txt` lists it under "Exercised by the tests" only
  then (tools/apicheck/ApiUse.cs counts test-mod code that a test run reaches, not mentions).
- At least one released mod has used it across two or more Works releases with no change to its signature or meaning.
- Nobody has an open complaint about its shape.

Then:

- Mark it `[Stable("<the next release>")]` (on the property or event itself for those). Its type must be stable too,
  and every Works type in its signature (the build fails otherwise: promote those first, or wait).
- CHANGELOG.md, under "Unreleased": "Promoted to stable: Area.Member".
- `./build.sh`: the reference shows "Stable since"; `build/api-coverage.txt` must not list it under "Stable members
  without a test that runs" (release.sh refuses the release otherwise).
- From the next release on it is in `api/UnderRailWorks.api.txt`: renaming or changing it means an `[Obsolete]`
  forwarder (step 3), kept for the time docs/Versioning.md says.

## Before a release: the design review

Run an independent review of the whole API, not only the diff (the whole-project review before a release is the
`works-review` skill; this is its API part):

- Spawn a reviewer agent with `docs/API.md`, `API-RULES.md` and `src/Runtime`. Ask it for duplicates (two ways to
  do one thing), members in the wrong class, names that clash with other names, events with loose arguments, and
  comments that don't describe their code (have it check each against the code, not judge it as prose).
- Give it the code, not your summary of what changed, so its read isn't anchored on yours.
- Verify each finding against the code before acting on it, and present the list to the user before changing the
  API. Then fix the ones they agree to, or record why one stays in DECISIONS.md (one line, dated, with the
  reason).
