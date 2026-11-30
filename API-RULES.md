# Rules for the public API

Read this before adding, renaming or moving anything public in `namespace UnderRailWorks`. The steps are in the
`works-api-change` skill (`.claude/skills/works-api-change/SKILL.md`). These rules exist because the API once grew one
feature at a time, each addition judged on its own. That left duplicates (`World.OpenTrade` beside `Trade.Open`), 53
events piled into `GameEvents`, two `CanLevelUp`s meaning different things, and comments that no longer matched their
members. All of these were fixed on Nov 30 2026.

`apidoc.py` checks the rules marked **(build)** on every `./build.sh`; a new break fails the build. Parts that broke a
rule before it existed are listed in `tools/apidoc/exceptions.txt`. Nothing new goes on that list; take a line off when
it's fixed (the build says which ones are).

## Built for every modder, not only ours

- **Offer the low-level way as well as the high-level one.** A member doesn't need a user among our own mods: Works
  is a framework, and what modders build with it is up to them. Pair an intent-level member, which leaves the details
  to Works and so lets Works change them later, with a low-level one for modders who want control. The intent-level
  one is built on the low-level one, and the comments say which is which (`EscapeMenu.AddModAction` /
  `EscapeMenu.AddButton`; Sean, Nov 30 2026).

## One home per concept

- **Search before adding.** Look in `docs/API.md` (or `build/api-docs.txt`) for the concept, not just the name:
  "open the barter screen" already was `Trade.Open` when `World.OpenTrade` was added. If something close exists,
  extend it, or explain in its comment why both exist and which to use.
- **A member lives in its area's class** (the areas are in `tools/site/areas.txt`): trade on `Trade`, items on
  `Items`, a character's own state on `Character`. `World` holds the world itself: zones, spawning, the player. It is
  not a catch-all.
- **Every type is filed in one area** of `tools/site/areas.txt` **(build)**.
- **Two members that answer the same question are a bug.** If they differ, each comment says how, and names the other
  (`Combat.InCombat`, `Combat.IsFighting`, `Character.IsInCombat`).

## Events

- **`GameEvents` holds only the game-wide ones (build):** `Update`, `GameTimeAdvanced`, `NewGame`, `GameLoaded`,
  `GameStarted`, `ZoneLoaded`, `ZoneSettled`, `ZoneLeaving`, `Saving`, `Saved`, `ExpansionsChanged`, `GameOver`. The
  list is `GAME_WIDE` in `tools/apidoc/apidoc.py`. Everything else goes in its area: `Items.Using`, `Trade.Opened`,
  `Combat.Started`, `Containers.Opening`.
- **A new event's handler takes one argument object (build):** a Works class (`ItemUse`, `TradeStart`), never loose
  values. A class can gain fields later; `Action<string, bool>` can never change without breaking every mod.
  Cancellable events derive from `Cancellable`.
- **Events are `Hook<T>`, never C# `event`.** Hooks know each handler's mod: they log its errors, drop a handler
  that keeps failing (10 failures), and remove it when the mod is reloaded or fails to load. A C# event does none of
  that.
- **Names:**
  - `-ing` runs before the step and can cancel or change it (`Opening`, `Using`).
  - `-ed` runs after the fact (`Opened`, `Used`).
  - `Modify...` changes a number the game is about to use (`ModifyXpNeeded`).
  - Inside an area class, drop the area from the name: `Trade.Opened`, not `Trade.TradeOpened`.

## Names

- **Check the name across the whole API, not only its class.** `Progression.CanLevelUp` (below the level cap) and
  `Character.CanLevelUp` (has the XP) read as the same thing side by side. The same word means the same thing
  everywhere. The conventions already in use are listed under "Naming consistency" in TODO.md.
- **Registering is `Add`; asking is `Exists` / `Is...` / `Has...`.** Use US spelling, as .NET does (`Color`, `Center`).
- **Don't reuse a class's own name** for a member, or the name of a method of an internal class that touches it
  (`CancelHooks.Trade` had to call `global::UnderRailWorks.Trade` after the move).

## Descriptions

- **Every public type and member has a `//` comment right above it (build),** saying what it is and when to use it.
  Members that share one comment (a group of one-liners) each get their own. Inferring the comment from the line
  above was tried on Nov 30 and gave wrong descriptions for most members: `Condition.Not` came out as "a global
  variable", `Item.Weight` as "base value".
- **A comment describes the code it sits on.** Write it from the code (what it reads, what it returns, what it
  refuses), not from memory of the feature. When code moves or is inserted, its comment moves with it. When a
  member's behaviour changes, its comment changes in the same edit.
- **Say what's measured and what isn't.** "Measured: none left at CharacterDied" is worth keeping. A guess is written
  as one ("not seen in game yet").

## Changing what's there

- **Before a release, nothing is locked** (docs/Versioning.md). Even so, a rename or move keeps the old name working:
  - an `[Obsolete("Moved: Items.Using")]` property returning the new member (a property, not a field: a static field
    initialised from another class's field depends on the order static fields are initialised in);
  - a forwarding method or property for a member that was replaced.

  The reference lists the old names on one line under their class. Update every use in the repo (mods, examples,
  cookbook, docs) to the new name in the same commit: the build shows any that are left as CS0618 warnings.
- **`[Preview]` parts may change in any release.** Use Preview for a new member with one user so far. Promote it once
  it has a second user, or once its shape is certain.
- **Removing a stable member** needs the next API version (docs/Versioning.md). Make it `[Obsolete]` first.

## The docs go with the code

- **The reference is generated, and committed with the code it describes.** `./build.sh` writes `docs/API.md`,
  `docs/Console.md` and `docs/Cookbook.md`. Commit them in the same commit; never edit them by hand. `release.sh`
  refuses to release while they don't match the code.
- **Hand-written pages that mention a changed member change with it.** These are the guide, mod.json, Versioning,
  Drawing, Multiplayer, UI.md and the README.
- **Pushing `main` deploys the site** (the Docs workflow).

## Before a release

- **`tools/smoketest/passthrough.sh` passes**: with no mods, every Harmony patch is in the reviewed list
  (`passthrough-patches.txt`, with why it changes nothing) and the game computes the same with and without them.

- **Read the whole API reference**, not only what's new: duplicates, misplaced events, names that clash with others,
  comments that don't match their code. Use a reviewer that didn't write the code (an agent given `docs/API.md` and
  `src/Runtime`, not a list of what changed). Fix what it finds, or record why it stays, in TODO.md.
