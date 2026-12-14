# Rules for the public API

Read this before adding, renaming or moving anything public in `namespace UnderRailWorks`. The steps are in the
`works-api-change` skill (`.claude/skills/works-api-change/SKILL.md`). These rules exist because the API once grew one
feature at a time, each addition judged on its own. That left duplicates (`World.OpenTrade` beside `Trade.Open`), 53
events piled into `GameEvents`, two `CanLevelUp`s meaning different things, and comments that no longer matched their
members. All of these were fixed before the first release.

`apidoc.py` checks the rules marked **(build)** on every `./build.sh`; a new break fails the build. Parts that broke a
rule before it existed are listed in `tools/apidoc/exceptions.txt`. Nothing new goes on that list; take a line off when
it's fixed (the build says which ones are).

## Built for every modder, not only ours

- **Offer the low-level way as well as the high-level one.** A member doesn't need a user among our own mods: Works
  is a framework, and what modders build with it is up to them. Pair an intent-level member, which leaves the details
  to Works and so lets Works change them later, with a low-level one for modders who want control. The intent-level
  one is built on the low-level one, and the comments say which is which (`EscapeMenu.AddModAction` /
  `EscapeMenu.AddButton`).

## General, not shaped by one mod

Works is a framework; Co-op (or any other mod of ours) is one user of it. Twice (Dec 11 and Dec 14 2026) pieces that
were really Co-op's rules had to be moved out of Works. Before anything goes into Works, and at every review:

- **The test: name a second use that isn't the mod asking for it**, concrete and different in kind (a companion or
  squad mod, a spectator or replay tool, a controller mapper, an on-screen button, a photo mode). "Another multiplayer
  mod might want it" alone doesn't count. No second use: it lives in the mod.
- **Works offers the mechanism, the mod holds the policy.** Works: "act as this character", "this character counts as
  a player for triggers", "a copy of the world refuses changes", "press this key binding", "who is missing from the
  player". The mod: who decides, who must be near, how far, what the message says, what is refused in its games,
  what goes over the network and in which format. A default that is one mod's rule choice is policy.
- **No rule is on by itself.** What changes the game's behaviour for members of a party or in a copy is opt-in
  (`PartyRule`, a setter), off until a mod asks, and released by `Mods`' unload like everything else.
- **Works never names the mod.** No "Co-op" in names, comments, log lines or player-facing text in `src/Runtime`
  (docs/ may mention it as one example; docs/internal and the changelog freely). No roles from its design either
  ("the host's character", "a joiner") outside `Online`, where a lobby really has a host. Describe the thing itself
  ("a character another mod controls", "this machine's player"); a mod is at most an example ("e.g. a multiplayer
  mod").
- **No Works text speaks for a mod.** Player-facing wording about a mod's rule ("... isn't available in co-op") is
  the mod's.
- **A mod never reaches into Works' non-public members** (reflection, a Harmony patch on an internal). What it needs
  becomes a small general public member, by the rules here (`Mods.Current`, `Keybind.Press`, `Ui.Click`,
  `Character.StopWalk`, `World.LocalPlayer` came that way). Co-op alone may put Harmony prefixes on Works' *public*
  methods to make other mods work in its games (`mods/Coop/CoopWorks.cs`): each lookup warns when it isn't found, and
  the co-op smoke scripts fail on that line.
- **Promotion is deliberate.** Plumbing proves itself in the mod first; it moves into Works only on the owner's
  decision, through the works-api-change skill, generalised (the points above) on the way.
- **Test commands and diagnostics go with their rule**: a `works.*` command that exists to test one mod's rule
  belongs to that mod (`coop.*`).

`tools/check-decoupling.sh` (run by build.sh) checks the mechanical part: the mod's name in `src/Runtime`, and mods
or examples reflecting on Works' types with `NonPublic` or by name. The rest is judgement: the works-api-change skill
asks the questions at step 2, and the review skill has them in its brief.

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
  `GameStarted`, `ZoneLoaded`, `ZoneSettled`, `Saving`, `Saved`, `ExpansionsChanged`, `GameEnding`. The
  list is `GAME_WIDE` in `tools/apidoc/apidoc.py`. Everything else goes in its area: `Items.Using`, `Trade.Opened`,
  `Combat.Started`, `Containers.Opening`.
- **A hook's handler takes one argument object (build):** `Hook<Action<T>>` (or `ReplaceHook<Func<T, bool>>`), with T
  an argument class of Works' (`ItemUse`, `TradeStart`), never loose values. A class can gain fields later;
  `Action<string, bool>` can never change without breaking every mod. Cancellable events derive from `Cancellable`.
  The same holds for the hooks mods make for each other (an API mod's events): Works offers `HookValue<T>` and
  `CancellableHookValue<T>` for them, so a dependent needs no reference to the API mod's DLL (docs/ModdingGuide.md,
  "Making an API mod").
  - **T is made for the event (build):** an argument class appears in the API only as a handler's argument
    (`Action<T>` / `Func<T, ...>`, in a hook or a callback parameter) and as a member's type in other argument classes.
    A class the API hands out or takes anywhere else is an entity (`Character`, `Item`, `UiElement`, `OpenWindow`, a
    widget, a config) and can't gain fields about the event: wrap it (`CombatTurn { Character }`,
    `SliderChange { Slider, Value }`), even when it's the only thing to pass.
  - **No delegate type of its own (build),** no `ref` / `out` parameters, no return value to change something: what
    a handler changes is a settable property of the argument (`LayerTint.Color`, `AnswerLabel.Text`,
    `InterfacePlace.From`). Every handler runs in load order on what the one before left, so the last one has the
    final say.
  - **`Func<T, R>` only where the handler's answer is the point (build: its description says what it returns):** a
    `ReplaceHook` (true: this handler took the step) and "first answer" hooks (`Ai.ChooseTarget`, `Ai.ShouldFlee`).
  - Per-frame or per-layer hooks reuse one argument object (`LayerStart`, `LayerDraw`, `LayerTint`) and say "don't
    keep it" in its comment.
- **A veto sticks.** A handler calls `Cancel()`; `Cancelled` is read-only, so no later handler (whatever the load order)
  can undo another mod's veto. Every handler still runs after a veto and can read `Cancelled`; Works' call site reads it
  once all have run. Never add a settable cancel flag of an event's own (`TradeDeal` had one; it derives from
  `Cancellable` now).
- **Events are `Hook<T>`, never C# `event`.** Hooks know each handler's mod: they log its errors, drop a handler
  that keeps failing (10 failures in a row: switched off, the player told), and remove it when the mod is reloaded or fails to load. A C# event does none of
  that.
- **A registration that takes a callback** (`Items.EditTooltip`, `Lights.GameLighting`, `Loot.Add`...) belongs to the
  mod that made it: it goes when that mod is reloaded or switched off. One that is asked again and again has a
  `Remove...` for the same delegate (`Items.RemoveTooltipEdit`, `Loot.Remove`), and its comment says what happens when
  the callback throws.
- **Names:**
  - `-ing` runs before the step and can cancel or change it (`Opening`, `Using`).
  - `-ed` runs after the fact (`Opened`, `Used`).
  - `Modify...` changes a number the game is about to use (`ModifyXpNeeded`).
  - Inside an area class, drop the area from the name: `Trade.Opened`, not `Trade.TradeOpened`.

## Names

- **Check the name across the whole API, not only its class.** `Progression.CanLevelUp` (below the level cap) and
  `Character.CanLevelUp` (has the XP) read as the same thing side by side. The same word means the same thing
  everywhere.
- **Registering is `Add`; asking is `Exists` / `Is...` / `Has...`.** Use US spelling, as .NET does (`Color`, `Center`,
  `LeveledUp`, `GrayWhen`).
- **Conventions in use** (the history is in UnderRailWorks.md, "Done, moved from TODO.md"):
  the acting character in an event's arguments is `Character` (not Opener / Taker / User); the AI's arguments keep
  `Npc`; a dialog's other party is `With`; "Option" is a dialog option and "Choice" a pick-one control; "Ability" is a
  base stat and `Abilities` the usable ones (the game's own words for both).
- **The game's interface is named by what the player sees**: a **Menu** is a list of buttons
  (`MainMenu`, `EscapeMenu`); a **Screen** fills the screen on its own (`OptionsScreen`, `LoadGameScreen`,
  `SaveGameScreen`, `CreditsScreen`); a **Window** is an in-game window over the game (`Windows`, `Window`).
  `CharacterCreation` keeps its name. Each has its own class, and its "was built" event is that class's `Created`
  (`Hud.Created`, `MainMenu.Created`, `OptionsScreen.Created`), with an argument class `<Class>Built`.
- **Don't reuse a class's own name** for a member, or the name of a method of an internal class that touches it
  (`CancelHooks.Trade` had to call `global::UnderRailWorks.Trade` after the move).

## Descriptions

- **Every public type and member has a `//` comment right above it (build),** saying what it is and when to use it.
  Members that share one comment (a group of one-liners) each get their own. Inferring the comment from the line
  above was tried and gave wrong descriptions for most members: `Condition.Not` came out as "a global
  variable", `Item.Weight` as "base value".
- **A comment describes the code it sits on.** Write it from the code (what it reads, what it returns, what it
  refuses), not from memory of the feature. When code moves or is inserted, its comment moves with it. When a
  member's behaviour changes, its comment changes in the same edit.
- **Say what's measured and what isn't.** "Measured: none left at Combat.Died" is worth keeping. A guess is written
  as one ("not seen in game yet").

## Changing what's there

Every member is **experimental** unless marked `[Stable("<release>")]` (docs/Versioning.md). At 0.0.1 nothing is stable.

- **New members are always experimental.** Nothing is marked stable when it's added.
- **An experimental member is renamed, changed or removed outright**: no `[Obsolete]` forwarder. Update every use in
  the repo (mods, examples, cookbook, docs) in the same commit, and list the change in CHANGELOG.md under
  "Unreleased" (Changed / Removed), so modders read it there instead of diffing the reference. Works refuses a mod
  that still uses the old name, by name.
- **A change in what a member does is a change for every mod using it**, also when its signature stays and the build
  passes (once: names in saves lower-cased and prefixed, ids-first dialog patches, mod recipes moved out of
  `Crafting.Known`; everything compiled, and examples and test commands quietly did the wrong thing). Find every use
  in `mods/` and `examples/` (`git grep -nw Member -- mods examples tools/testmods tools/cookbook`; the build's
  `build/api-coverage.txt` lists members used only by shipped mods, `build/example-use.txt` the members each example and
  released mod uses) and fix them in the same commit. `tools/smoketest/examples.sh --since <ref>` (every example
  and released mod loaded and registered; the main feature played for those using a member changed since `<ref>`) is
  what `affected.sh` names for such a change: run it.
- **Promoting a member to stable** is a decision, one member at a time, with the test in docs/Versioning.md
  (provisional: a test that really runs it, used by a released mod across two or more Works releases with no change
  to its signature or meaning, no open complaint about its shape). The steps are in the `works-api-change` skill.
  A stable member's type must be stable too, and its signature may use only stable Works types (the build checks).
- **A stable member is never changed in place.** To rename or replace it, add the new member and keep the old one
  working, still `[Stable]`, as an `[Obsolete("Use Area.New")]` forwarder:
  - a property returning the new member (a property, not a field: a static field initialised from another class's
    field depends on the order static fields are initialised in);
  - a forwarding method for a method that was replaced.

  The reference lists the old names on one line under their class; the build shows uses left in the repo as CS0618
  warnings. `api/UnderRailWorks.api.txt` (the last release's stable API) makes the build fail when a stable member is
  gone or changed. How long a forwarder stays is in docs/Versioning.md (provisional: at least 3 releases or 3 months).
- **Never change** a stable member's `const` value or default parameter value (mods compile them in), turn a field
  into a property (or back), or make a stable type sealed or abstract.
- **Enums are append-only, even when experimental (build):** every member of a public enum has its number written out
  (`Ranged = 1`), a new member gets the next unused number at the end, and no member is ever renumbered or its number
  reused. A built mod has the numbers compiled in, so an insertion would silently change what every mod's values mean
  (ModCheck can't see it: the names still exist). A member may be renamed or removed like any experimental member; its
  number stays retired. The build fails on a public enum member without a number (apidoc.py, `implicit-enums`).
- **Default parameter values are compiled into mods the same way:** changing one changes nothing for a built mod until
  it is rebuilt, also for an experimental member. Change a default only as part of a change mods must notice anyway
  (listed in CHANGELOG.md), and write the new default in the member's comment.

## The docs go with the code

- **The reference is generated, and committed with the code it describes.** `./build.sh` writes `docs/API.md`,
  `docs/Console.md` and `docs/Cookbook.md`. Commit them in the same commit; never edit them by hand. `release.sh`
  refuses to release while they don't match the code.
- **Hand-written pages that mention a changed member change with it.** These are the pages in docs/ (the guides,
  mod.json, Content packs, Game fundamentals, Versioning, Drawing, Multiplayer, Interface rules), docs/internal and the README.
- **Pushing `main` deploys the site** (the Docs workflow).

## Before a release

- **`tools/smoketest/passthrough.sh` passes**: with no mods, every Harmony patch is in the reviewed list
  (`passthrough-patches.txt`, with why it changes nothing) and the game computes the same with and without them.

- **Read the whole API reference**, not only what's new: duplicates, misplaced events, names that clash with others,
  comments that don't match their code. Use a reviewer that didn't write the code (an agent given `docs/API.md` and
  `src/Runtime`, not a list of what changed). Fix what it finds, or record why it stays in DECISIONS.md.
