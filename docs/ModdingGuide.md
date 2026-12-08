# Writing an UnderRailWorks mod

The rules every mod keeps, and how to go further. New here? Start with [Your first mod](FirstMod.md). The examples
are in the [Cookbook](Cookbook.md) (one per API area, compiled on every build), and every type and member is in the
[API reference](api/index.md).

## 1. Set up

[Your first mod](FirstMod.md) has the steps: the .NET 10 SDK, the template in Works' folder
(`UnderRailWorks\sdk\template`), `UnderRailPath`, `dotnet build` (the mod is copied into the game's `Mods` folder),
the log, hot reload, a debugger, `dotnet build -t:PackMod` and publishing.

No code at all? A **content pack** is a mod with only `mod.json` and `content/*.json` (items, recipes, dialogs,
quests, placements, triggers, stores, loot...): [Content packs](ContentPacks.md) has the format, and
[`examples/CampfireCooking`](https://github.com/Rhiyo/UnderRailWorks/tree/main/examples/CampfireCooking) a small one.
(A **placement** is a character or object a mod puts in the world: it's placed again every time the area loads, and
never saved.)

## 2. The rules

**Use Works' API, not the game's code.** Mods reference `UnderRailWorks.dll` and `FNA.dll`, not `underrail.exe`.
The game's code is obfuscated: its classes and members have scrambled names (`c5x`, `tb.a`) that change with game
updates. Works keeps one readable layer over them, checked at startup, so a game update means fixing Works once
instead of every mod breaking. Works also carries the traps you'd otherwise hit alone (obfuscated property accessors,
members that share names, state the game caches). When Works lacks something that needs the game's code, see 3: an
API mod keeps that code in one mod that others build on.

**Saves stay loadable by the stock game.** Never put a mod's own types into the game's save. Keep your data in
`SaveData` (`SaveData.Set("kills", 12)`, JSON next to the save); things you put in the world (characters,
objects, triggers, exits) are placements, re-created on every load and never saved. A player who removes your mod
must still be able to load their game. (A save made *inside* a mod's new zone is the one exception: it needs the mod.
Works records the zone's mod in the save's `UnderRailWorks.json`, and the Load Game screen tells the player when that
mod isn't running.)

**Never ship game files or decompiled code.** Clone stock items with `Items.Add`, point at stock art and maps by
path; ship only your own work.

**Interface: any resolution, any interface size.** Read [Interface rules](UI.md). In short: ask the player things with the
game's own popups (`Ui.Ask`, `Ui.AskNumber`, `Ui.Confirm`, `Ui.Choose`); lay text out with `Ui.LineHeight` and
`Ui.TextWidth`; give other sizes in Small's units through `Ui.S(n)`; move things only with `Ui.Move` (or what uses it);
test at Small and at Huge.

**Drawing in the world: compose, don't take over.** Read [Drawing.md](Drawing.md): how a frame is drawn, and which
parts combine with every other mod's drawing and with Wall Vision (the released mod that shows characters behind
walls through a "keyhole" cut into the scenery): `TileMarks`, `WorldDraw.LayerColor`, `WorldDraw.PostProcess`
(effects over the finished world), `Lights`, and `World.ToScreen` / `World.TileBounds` with `Ui.Overlay`. The world
pass itself (`WorldDraw.RouteLayer`'s hide/copy/split requests, which combine across mods, `WorldDraw.DrawLayer`,
`Outlines`...) is built for Wall Vision so far, with rules on each member. The console command `works.drawtrace` writes one frame step by step into `drawtrace.txt`;
[`examples/Lantern`](https://github.com/Rhiyo/UnderRailWorks/tree/main/examples/Lantern) is a lighting mod.

**Handlers never throw into the game.** Works catches and reports a failing handler (log, the mod's card in the Mods
screen, one message to the player), but keep per-frame handlers cheap and null-check the player (there is none in the
menus).

**Two mods using the same name: what happens.** Works keeps your names apart from other mods' wherever it can
(items, recipes, abilities, skills, statuses, feats, quests, zones, icons from `Icons.Add`, keybinds, settings and
save data are all stored under your mod's id: the names Works writes into saves are in
[Content packs](ContentPacks.md#ids-and-names)). Where a name is the game's own or global, one rule applies:

- **Replacing the same game thing** (a texture, an icon with `Icons.Replace`, an item's icon name, a game text with
  `Text.Set`, a song, a sound or a sound remap, a stock feat's requirements or description): every mod's
  version is kept, the one **later in the load order** is used (the same "the later mod has the final say" as hooks),
  the clash is logged in UnderRailWorks.log naming both mods and the winner, and when the winner is switched off or
  reloaded the other mod's version comes back. Console commands, dialogs, named scripts (`Scripts.Add`, which may
  also take a game script's name) and data files (`data/`) follow the same rule and log it too. Stock feat bonuses from `Feats.AddBonuses` add up.
- **Adding something with a name that is taken** (a pack naming a quest id another mod or the game has; a feat id your
  mod already has in another case): that one thing isn't added (`Quests.Add` returns null, `Feats.Add` null), the
  error names both mods in the log and on your card on the Mods screen, and counts in the main menu's problems. The
  rest of your mod loads.
- **Game variables** are shared by name: two mods' packs writing the same name is logged as a clash. Name your own
  `<mod id>.<name>` with the id lower-cased (`mymod.met_bob`), as packs do for you (`Condition.Flag(this, name)` and
  `Outcome.SetFlag(this, name)` in code). Dialogs, songs and sounds a mod adds are named `<mod id>/<name>` by Works
  (`Dialogs.Add` and the others return the full name), so they never meet the game's or another mod's.

## 3. When Works doesn't have what you need

In this order:

1. **Build it from Works' API.** Mods are full C#: most features are compositions of what's there (Workbench Planner,
   Stealth Lens and Survey Pins in [`examples/`](https://github.com/Rhiyo/UnderRailWorks/tree/main/examples) are).
2. **Ask for it in Works** (an issue, or a pull request to `src/Runtime`). A gap in the API is fixed in Works, so
   every mod gets it and it survives game updates. This is how `Ui.WorldView`, `Camera`, `Stealth.Notice` and many
   others came about.
3. **Publish it from your mod for other mods** when it's a feature others build on (a camera network, a reputation
   system): `Mods.Provide(this, api)`. Others use it without referencing your DLL: they declare a public interface of
   their own with the members they use (same names and types) and call `Mods.Api<IYourApi>("YourMod")` (as SMAPI's
   GetApi): Works makes an object implementing it that forwards to yours, or returns null and logs which member didn't
   fit. Or `Mods.Call("YourMod", "Method", args)` for one call, or events with `Mods.Event(name)` / `Raise`. Declare
   your API in your documentation, and only add to it (new members, new overloads): renaming or removing a member
   breaks the mods that use it. Ask for it in PostLoad or later; after the providing mod is hot-reloaded, ask again
   (`Mods.Reloaded` says which mod).
4. **Raw game access, done once: an API mod.** When the piece needs Harmony on the game's code, put it in a mod of
   its own that offers it to other mods the way Works offers its API ("Making an API mod" below), rather than patching inside your
   feature mod. Then only that one mod breaks when the game updates, and every mod that needs the piece shares one
   patch instead of each making its own, clashing ones. Ask for it in Works too (2): an API mod that several mods use
   has proved its shape, and is the best candidate to move into Works.

   **Find the game's code by stable name (`GameCode`), never by scrambled name.** The game's types and members are
   scrambled (`cnk`, `tb.a`) and renamed in every game build, so a patch on scrambled names breaks with each update.
   Works ships a name map that gives every type, field and method a name that stays the same: the real name where the
   game shows it (`ZoneTransitionTrigger`), else an id (`T08069`, members `F1`, `M12`). When the game updates, Works
   ships the map carried to the new build, and the same names find the moved code.

   ```csharp
   var draw = GameCode.Method("T08069", "Draw");     // the game's main class's Draw (tb.Draw in 1.3.1.2)
   if (draw != null) harmony.Patch(draw, postfix: new HarmonyMethod(typeof(MyMod), nameof(AfterDraw)));
   ```

   Look names up in the game's console: `works.gamecode of tb` gives a scrambled type's stable name,
   `works.gamecode T08069 Draw` what a stable name finds in this build. The map is `UnderRailWorks-names.tsv` in
   Works' `UnderRailWorks` folder (text, one line per type or member, with its scrambled name and signature). Example:
   [`examples/StableNames`](https://github.com/Rhiyo/UnderRailWorks/tree/main/examples/StableNames). `GameCode`
   itself is new: experimental, as the rest of the API.
   Works reads the stable names written in your code (`GameCode.Method("T08069", "Draw")`) before your mod loads: if
   this game's map doesn't have one, your mod isn't loaded, and the Mods screen names what's missing. Names you build
   at run time can't be checked that way.
   A stable name can still go missing when the game removes or rewrites that code: check every lookup for null and
   switch the feature off with a log line when one is missing (GameCode logs the name too), keep the patches in one
   class, and never touch saves this way. Make your own Harmony instance
   (`new HarmonyLib.Harmony("YourMod")`, with `<UseHarmony>true</UseHarmony>` in the project); the Mods screen notes that
   the mod may break with a game update. Works' own patches are in place before yours; at the main menu the log lists
   every game method patched by more than one owner (Works or other mods: a prefix returning false skips theirs, a
   transpiler sees what earlier ones left), and your card on the Mods screen says "also patched by". An exception your
   patch throws is put down to your mod (the log, your card, and the crash message if it stops the game). Prefer
   postfixes.
5. **Rewriting the game's code before it loads: a preloader patcher** (mod.json `"patcher"`), as BepInEx's preloader
   patchers. Only for what Harmony can't do at run time; it has rules that keep saves loadable and other mods working
   ([Preloader patchers](ModJson.md#preloader-patchers)), and switching such a mod needs a restart.

A plain Harmony mod without a `WorksMod` class (a port of a stock-game mod) starts from mod.json's `"entry":
"Namespace.Type.Method"` (a public static method taking nothing, a `Harmony`, a `string` or a `WorksMod`): see
[mod.json](ModJson.md). Taking a `WorksMod`, it gets the mod's handle and can use everything in Works' API that takes a
mod, with no class of its own:

```csharp
public static class WorksStart
{
    // mod.json: "entry": "MyMod.WorksStart.Run"
    public static void Run(UnderRailWorks.WorksMod mod)
    {
        new HarmonyLib.Harmony("mod." + mod.Id).PatchAll(typeof(WorksStart).Assembly);
        UnderRailWorks.EscapeMenu.AddModAction(mod, "My mod", OpenMyWindow);
        mod.Log.Info("started");
    }
}
```

A DLL that also runs in the stock game (through its own bootstrap) can stay one DLL: keep Works' API inside methods
like this one, which only Works calls; the stock game's path never reaches them, so it never needs `UnderRailWorks.dll`.
Such a mod has no Unload, so it is switched on and off with a restart and isn't hot-reloaded.

**Your DLLs and the libraries you ship** load in a load context of your mod's own (.NET's `AssemblyLoadContext`), so
two mods can ship different versions of one library (two Newtonsoft.Json builds, or DLLs that merely share a name)
and each runs its own. A reference is found, in this order: .NET itself and what Works shares with every mod (Works,
FNA, Harmony, the game: a copy of `0Harmony.dll`, `UnderRailWorks.dll` or `FNA.dll` in your folder is never loaded);
your folder; the mods you list in `requires` / `optional` (their DLLs, one copy each); then any other running mod's,
with a warning that it should be listed. Native libraries your code calls go in your folder (or `x64\` / `native\`).

**A DLL made for the stock game, against XNA 4.0,** needs no rebuild: FNA has XNA's types under the same names, and
Works answers XNA's assemblies with them, by reference (your DLL's references to `Microsoft.Xna.Framework*`) and by
name at run time (XNA 4.0's assemblies are loaded as facades that forward every type to FNA, so a search of
`AppDomain.GetAssemblies()` for `Microsoft.Xna.Framework.Game`, or `Type.GetType` with XNA's full assembly name, finds
the type the game runs on). [From BepInEx](FromBepInEx.md) has the details.

### Load order, dependencies and versions

Load order and multiplayer, in `mod.json` (every key: [mod.json](ModJson.md)): `requires` / `optional` load those mods first (`"OtherMod >= 1.2"` for a
minimum version); `sortAfter` / `sortBefore` only order; `incompatible` (`"Rival >= 2.0"`) keeps your mod from loading
while that one is on. Otherwise the order is the player's: the main menu's Mods screen lists loaded mods in load order
with Up / Down buttons (the new order applies from the next start; it's saved as `@order=` in `Mods/mods.ini`, and
"Automatic order" clears it). A mod that is installed but switched off keeps its place in that order and its on/off line;
a mod whose folder is gone is forgotten at the next start (both removed from `mods.ini`, one log line; profiles, the
mod's settings file and its saved data stay), so when it comes back it is a new mod: placed by its
`requires` / `sortAfter` / `sortBefore`, then after the player's ordered mods, with the default on/off.
The player's order never overrides requirements. A handler that must run before other
mods' uses `HookOrder.First` (Co-op's do), not load order. Players can save the switched-on mods and their order as
profiles (the Mods screen's Profiles button; files in `Mods/profiles/`, the same lines as `mods.ini`), as RimWorld's
saved mod lists. From code, on the main menu: `ModLoader.SwitchOn` / `SwitchOff` (what a mod requires, or what
requires it, switches too) and `ModLoader.Profiles()` / `SaveProfile` / `ReadProfile` / `ApplyProfile` / `DeleteProfile`. `"startsOff": true` leaves a new mod switched off until the player switches it on (for gameplay
rules and difficulty changes).
`"expansions": ["Expedition", "Heavy Duty"]` (or the game's ids, `xpbl` / `xphw`) for a mod that needs the game's
expansions (their zones, items, feats): a player without one doesn't get the mod loaded, and the Mods screen says
which expansion is missing. A mod that only adds something when an expansion is there needs no entry: switch that
part on or off in code (`if (Expansions.Expedition) ...`, `Expansions.Has("Heavy Duty")`, from `Load` on), and
follow `GameEvents.ExpansionsChanged` (co-op can switch one off for a session). Content packs: the condition
`{ "expansion": "Expedition" }`.
`"multiplayer": "client"` for a mod that only changes this player's screen (a minimap, a HUD layout): co-op players
needn't have it. The default, `"both"`, means every player needs it, same version (Co-op refuses a joiner otherwise,
naming the differences).
**The final say:** when two mods change the same thing, the one lower in the load order wins: for ordinary hooks it
runs last, for replace / "first answer" hooks (`ReplaceHook`, the AI's ChooseTarget and ShouldFlee) it's asked first.
**Vetoes are the exception:** in a cancellable event (its argument is a `Cancellable`) any handler's `Cancel()` is
final, whatever its place in the order: no later handler can take it back. Handlers after a veto still run, so check
`Cancelled` before acting as if the step will happen (`HookOrder.Last` to see every other mod's veto first).

Versions: your `mod.json` names the lowest Works version your mod needs (`"works": "0.0.1"`); on an older Works it
isn't loaded and the Mods screen says which it needs. A dev build counts as older than the release it leads to, so
`"0.0.1"` is refused by 0.0.1-dev.N: to run on dev builds before a release, write `"works": "0.0.1-dev"` (any build on
the way to 0.0.1, and 0.0.1 itself), and `"0.0.1"` once 0.0.1 is released. On newer Works, what decides is what it uses: if everything is
there (same signatures, your overrides still override something), it loads; if not, it's refused by name instead of
crashing later. The whole API is **experimental** until parts are marked `[Stable]`: names may change between
releases, each change listed in [CHANGELOG.md](https://github.com/Rhiyo/UnderRailWorks/blob/main/CHANGELOG.md).
Details: [Versioning](Versioning.md).

### Making an API mod

As SMAPI's framework mods (SpaceCore, Content Patcher) and tModLoader's library mods. A working pair, built and tested
on every build: [`examples/GameText`](https://github.com/Rhiyo/UnderRailWorks/tree/main/examples/GameText) (the API mod: one Harmony patch on the game's
text lookup, offered as a hook) and [`examples/GameTextUser`](https://github.com/Rhiyo/UnderRailWorks/tree/main/examples/GameTextUser) (a mod built on it
without referencing its DLL).

- **Your own id and namespace**, never `UnderRailWorks`: players, the Mods screen and the version checks must be able to
  tell your API from Works'.
- **One public API class**, published in `Load` with `Mods.Provide(this, api)`. Use .NET and Works types in its
  members (`string`, `Character`, `Func<...>`, Works' `Hook<T>`), so other mods can describe it in an interface of their
  own and need no reference to your DLL. (Types of your own make them reference it: that works, and Works loads
  them again whenever your mod is reloaded or switched on or off, so they always run against your current code.)
- **Events as hooks:** `new Hook<T>(this, "YourMod.Something")` (or `ReplaceHook<T>` for "one handler takes the
  step"), exposed as a property. They follow the rules of Works' own hooks ([API rules](https://github.com/Rhiyo/UnderRailWorks/blob/main/API-RULES.md), "Events"):
  the handler takes one argument object, `Action<A>`, never loose values or a returned value to change something,
  so you can add to the arguments later without breaking anyone. Works' `HookValue<T>` (a `Key` and a settable
  `Value`) and `CancellableHookValue<T>` (the same with `Cancel()`, `Cancelled` and `CancelledBy`) are made for this
  and keep your dependents free of your DLL; a class of your own works too (derive it from `Cancellable` for a veto),
  but then dependents reference your DLL. Other mods add handlers with `api.Something.Add(this, handler)`, as with Works' own
  hooks: they're kept in load order (`HookOrder` moves one), a handler that fails 10 times in a row is switched
  off (with its mod named in the log, on the Mods screen and to the player), and a mod's handlers go when it's unloaded or reloaded. You fire it with `Something.Run(this, h => h(e))` and then read what the handlers left in `e`
  (or `RunUntil` / `ReplaceHook.Run`); only the mod that made a hook can run it, and nobody can run Works' hooks.
- **Versioning:** your `mod.json` `"version"` is your API's version. Within a major version only add (members,
  overloads, hooks); renaming or removing something is a new major version. Dependents write
  `"requires": ["YourMod >= 1.2"]`: they load after you, and aren't loaded (with the reason shown) without you.
- **Game updates:** check every game lookup when you load. If one is missing, leave the feature off, say so with one
  log line, and keep the API there (with a `Working`-style property), so dependents load and can tell.
- **Hot reload:** when your mod is reloaded, your hooks go with your old code, including the handlers other mods
  added. They ask for your API again on `Mods.Reloaded` (GameTextUser shows how).

A mod built on yours:

```csharp
public interface IGameText { Hook<Action<HookValue<string>>> Shown { get; } bool Working { get; } }

public override void PostLoad()     // every mod's Load has run: the API is there
{
    var text = Mods.Api<IGameText>("GameText");     // null (and a log line naming the member) if it doesn't fit
    text.Shown.Add(this, e => { if (e.Key == "ui/MainMenu_Version") e.Value = "Modded | " + e.Value; });
}
```

### Settings

A class deriving from `ModConfig` is the mod's settings: Works writes them to `UnderRailWorks/config/<mod id>.ini` (in
Works' folder, not the mod's: an update that replaces the mod's folder keeps them) with defaults and comments, and
shows its rows in **Options -> Works**, in a section of the mod's own that the player opens by clicking it (Cookbook:
"Settings"). Attributes on a field shape its row: `[Label("...")]`, `[Header("...")]`, `[Range(min, max)]`,
`[Increment(step)]`, `[Tooltip("...")]` (the row's hover text, also the setting's comment in the file),
`[RestartRequired]` (it applies after a restart: the row says so), `[Hidden]` (in the file only, no row). Rows can
depend on others, live while the player edits, before Accept:

- `[EnabledIf("Field")]` greys a row out while another setting is off (or, with a value, `[EnabledIf("Mode", "Custom")]`,
  isn't that value; `"!x"` = anything but x); `[ShowIf(...)]` hides it instead.
- Another mod's setting: `[ShowIf("OtherMod:Field")]`; another mod being loaded: `[EnabledIfMod("OtherMod")]`,
  `[ShowIfMod("OtherMod")]`.
- `OnEdit(field, edit)` runs when the player changes a setting; `edit.Set(...)` changes others to match (this mod's, or
  another loaded mod's: `edit.Set("OtherMod", "Field", value)`), shown at once and saved with Accept.

Cookbook: "Settings that depend on others".

## 4. Testing

- Switching your mod off and on from the main menu's Mods screen runs one half of a reload each: off runs your `Unload()` and removes what you registered through Works,
  your Harmony patches and your placements; on runs `Load` and `PostLoad`. What the game itself already holds
  (item definitions, feats, quests, status effects, zones, pictures, sounds) stays until a restart, and the Mods screen
  says so. Mods that use your API hear of you being switched on through `Mods.Reloaded`.
- `works.reload` (in the console: the `` ` `` key, in a loaded game) re-reads pictures, translations and settings.
- Code without restarting: `HotReload=1` in `config\UnderRailWorks.ini`, then build your mod into its folder while the game
  runs: within a couple of seconds the new DLL is loaded (the log says "reload: reloaded <id>"). Or by hand:
  `works.reload <mod id>`, `works.reload code` (every changed mod). Works removes what the old code registered through
  it (handlers, patches, commands, triggers, the interface it added, HUD parts, windows...) and runs the new Load and
  PostLoad; in a running game your GameStarted, ZoneLoaded and Hud.Created handlers run once to catch up. Your save data
  and settings stay. Override `Unload()` for anything Works doesn't know about (threads, files, game objects you
  changed yourself). Not undone: item definition edits already applied (they apply to definitions loaded later) and a
  feat's type (texts and bonuses do change). Restart when in doubt.
- `works.patches [owner]`: the Harmony patches on the game by owner, or one owner's patched methods.
- `works.dialog <name>` writes an outline of any game conversation (to patch it with `Dialogs.Patch`);
  `works.content` lists item paths, blueprints, stores and dialogs; `works.spawn`, `works.give`, `works.var` help set
  up a scene.
- Launch options: read them with plain .NET (`Environment.GetCommandLineArgs()`); on Steam they go after `%command%`
  in the game's launch options. Name yours after your mod (`-yourmod-thing`) so two mods never answer the same one,
  and list them in your mod's description. The Dev Tools mod
  ([`mods/DevTools`](https://github.com/Rhiyo/UnderRailWorks/tree/main/mods/DevTools)) has
  `-devtools-quickchar [accept]`: it fills in (and accepts) every new character's creation with a random valid build,
  so a test gets past creation in one step.
- The log is `UnderRailWorks.log` in the game folder's `UnderRailWorks` folder (a mod manager's profile's, with one),
  written on every run (the run before is `UnderRailWorks.old.log`).
  Your mod writes to it with `Log.Info`, `Log.Warn`, `Log.Error` and `Log.Debug` (its `ModLog`); each line has the
  time, the level and `mods: <your id>`. `Log=` in `config\UnderRailWorks.ini` sets the most detailed level written: `info` by
  default, `debug` for everything (check `Log.IsDebug` before building a costly debug line); errors are always
  written. `LogConsole=1` shows it live (a console window on Windows, standard error under Wine). The game's own
  trace output is in it too, as `game`. `WorksLog` is the low-level way: `WorksLog.Write(level, source, text)`, and
  `WorksLog.Written` hands a mod every line as it's written (an in-game log viewer).
- Before sharing: load a save with your mod, play, save; then remove the mod and load that save in the plain game.

## 5. Replacing or adding the game's own files

A mod's `data` folder is laid over the game's: a file the game reads from `<game>\data\<path>` is read from
`Mods\<mod>\data\<path>` when the mod has it. So a mod replaces or adds the game's own files without touching the
game folder:
- items (`rules\items\...\x.item`);
- characters (`.char`), stores (`.store`), dialogs (`.udlg`), maps;
- textures and sounds (`.xnb`), fragments, localization.

Switching the mod off brings the game's files back after a restart. Folders the game scans (all the dialogs, all the
world files) list a mod's added files too.

- **Two mods with the same file:** the later one in the load order wins. The log and the Mods screen say so.
- **Making the files:** with the game's own tools or a community editor (they're the game's formats). Never ship the
  game's own files unchanged. Where Works' API or a content pack can express the change (`itemEdits`, new items,
  recipes, music), prefer that: it combines with other mods' changes instead of replacing a whole file.
- **Saves:** a replaced file defines the game's own data (an item's stats), so saves stay the stock game's format. A
  save may still need the mod for what it adds: a new item shows as "?" in the unmodded game.
- **In code:** `DataOverlay.Resolve(path)` gives the file a game data path is read from now, and `ServedBy(path)` gives
  which mod serves it. `DataOverlay.Add(mod, gamePath, file)` lays one file from anywhere in the mod's folder over one
  game path (as if it were in `data/`); `DataOverlay.Files` lists what mods serve. Files the game has already read
  and keeps don't change until a restart, so add them in `Load`.

## 6. Update checks and mod managers

### Update checks

Say where your mod is published, and players are told when a newer version is out (on the Mods screen and in the
log), as SMAPI does:

```json
"updateKeys": ["GitHub:you/YourRepo"]            // releases tagged v1.2.0
"updateKeys": ["GitHub:you/YourRepo@YourMod"]    // several mods in one repo: tags YourMod-v1.2.0
"updateKeys": ["Nexus:123"]                       // your mod's page in UnderRail's Nexus section
```

Works checks at most every 12 hours (an hour after a check that failed), in the background (the answers are kept in `Mods\updates.json`), and only asks
the named place for its newest version. Nothing about the player is sent. Players can switch it off with
`UpdateChecks=0` in `UnderRailWorks\config\UnderRailWorks.ini`.

### Mod managers

A mod manager can keep mods outside the game folder (r2modman's profiles do) and start the game with
`--mods-path <folder>`: Works then loads the mods from there, with their `mods.ini`, order and profiles. Under Proton a
Linux path (`/home/...`) is taken as Wine's `Z:` drive. The log's first mods line says where they came from.
`--works-root <folder>` runs Works itself from another folder too (the game folder then only needs the three start
files), and `--vanilla` starts the unmodded game even with Works installed.

Thunderstore managers (r2modman, Gale) put each mod in a folder named after its package, `mods/<Team>-<Name>/`:
Works knows a mod by its mod.json `id` (required), never by its folder's name. A mod switched off in the manager
(its files renamed `*.old`) is listed as off on the Mods screen and never loaded.

A mod's package needs an `icon.png` (256x256) at its root: keep a 256x256 `icon.png` in your mod's folder and it is
both the package's icon and your mod's logo on the Mods screen (mod.json `icon` names another file; without either,
the Mods screen shows the UnderRailWorks logo). [Your first mod](FirstMod.md#thunderstore) lists what else a package
holds.
