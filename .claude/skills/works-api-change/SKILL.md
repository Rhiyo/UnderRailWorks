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

- Its area's class (`tools/site/areas.txt` lists the areas and their types). Events go in `GameEvents` only if
  they're game-wide (the `GAME_WIDE` list in `tools/apidoc/apidoc.py`).
- Search the whole API for the name you picked (`grep -w Name build/api-docs.txt`). The same word must not mean
  something else elsewhere.
- An event: one argument object (a Works class; `Cancellable` if it can be vetoed), `Hook<T>`, named `-ing` (before,
  can cancel) or `-ed` (after), without its area's name in it.
- A new type: add it to one area in `tools/site/areas.txt`.
- `[Preview("...why...")]` while it has one user.

## 3. Write it

- Raise events through the hook (`Area.Event.Run(h => h(args))`, after an `.Any` check when building the arguments
  costs something). Never use a C# `event`.
- A rename or move: the new member, plus an `[Obsolete("Moved: Area.New")]` property returning it at the old name.
  Then update every use in the repo, comments and docs included:
  `git grep -nw OldName -- '*.cs' '*.md'`.

## 4. Its comment, from the code

- A `//` comment right above it: what it is, what it returns or does, when to use it, what it refuses (false/null
  when...). Write it while reading the member's code, not from the plan.
- Every member of a group gets its own comment. Don't let one comment cover the line below.
- Reread the comments above and below the place you edited: an insertion must not leave a comment over the wrong
  member.
- Mention related members by their full name (`Trade.IsOpen`), so a reader can find them.

## 5. Build and check

- `./build.sh`. The API rules check fails the build on: a member or type without a description, an event in
  `GameEvents` that isn't game-wide, an event without an argument object, a type in no area. Fix what it reports.
  Don't add to `tools/apidoc/exceptions.txt`: that list is only for parts from before the rules. When the build
  says an exception was fixed, delete its line.
- No CS0618 (obsolete) warnings from the repo's own mods.
- Read your members in the regenerated `docs/API.md`, as a modder would.
- A behaviour change: run the test that covers it (the `run-underrail` skill; `tools/smoketest/*.sh`), or add a
  `wt.*` command to WorksTest and a check to a smoke test.
- A new or changed Harmony patch on the game: it must do nothing while no mod uses its API (return at once while its
  hook has no handler; Works' own handler added only once a mod uses the intent-level member). List it in
  `tools/smoketest/passthrough-patches.txt` with the reason, from its code, and run `tools/smoketest/passthrough.sh`.
- Add an example to the cookbook (`tools/cookbook/Cookbook.cs`) when it's something modders will look for.

## 6. The docs go with it

- `./build.sh` regenerates the API reference (`docs/API.md`), the console page (`docs/Console.md`) and the cookbook
  (`docs/Cookbook.md`). Commit them in the same commit as the code they describe: `git status docs/` after the build
  shows what changed. Never edit those three by hand.
- A change a modder would notice also updates the hand-written pages that mention it (`git grep -nw Name -- docs
  UI.md README.md`): the guide, mod.json, Versioning, Drawing, Multiplayer.
- Pushing `main` deploys the site (rhiyo.github.io/UnderRailWorks, the Docs workflow). Pushing still needs the
  user's go-ahead. `release.sh` refuses to release while the generated pages don't match the code.

## Before a release: the design review

Run an independent review of the whole API, not only the diff:

- Spawn a reviewer agent with `docs/API.md`, `API-RULES.md` and `src/Runtime`. Ask it for duplicates (two ways to
  do one thing), members in the wrong class, names that clash with other names, events with loose arguments, and
  comments that don't describe their code (have it check each against the code, not judge it as prose).
- Give it the code, not your summary of what changed, so its read isn't anchored on yours.
- Verify each finding against the code before acting on it, and present the list to the user before changing the
  API. Then fix the ones they agree to, or record why one stays in TODO.md.
