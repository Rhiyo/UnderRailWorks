# Content packs

A **content pack** is a mod with no code: a `mod.json` and JSON files in a `content` folder. Works reads them and
turns each entry into the same API calls a code mod would make, so a pack follows the same rules: placed characters
are never saved, and quests and variables stay readable by the stock game.

With a pack you can add quests, conversations, characters placed in the world, new items, changes to the game's
items, store stock, loot, crafting recipes, music, sounds, text, and triggers that react to events.

Two working examples ship with Works:

- [`examples/CampfireCooking`](https://github.com/Rhiyo/UnderRailWorks/tree/main/examples/CampfireCooking): two
  cooking recipes.
- [`examples/TheProspector`](https://github.com/Rhiyo/UnderRailWorks/tree/main/examples/TheProspector): an NPC at
  South Gate Station, a conversation, a quest, a line added to Big Bret's conversation, a new item sold once, an item
  description changed, a loot rule and a recipe.

The format is implemented in
[src/Runtime/ContentPacks.cs](https://github.com/Rhiyo/UnderRailWorks/blob/main/src/Runtime/ContentPacks.cs).

## The folder

```
Mods/
  MyPack/
    mod.json
    content/
      quests.json
      dialogs.json
    art/            (pictures, sounds, music: anywhere in the mod folder)
```

`mod.json` is the same as for any mod ([mod.json and the mod folder](ModJson.md)). It needs an `id` and `works`, the
lowest Works version the pack needs (both required: a mod without either isn't loaded):

```json
{ "id": "TheProspector", "name": "The Prospector", "version": "1.0.0", "author": "UnderRailWorks", "works": "0.0.1-dev",
  "description": "Example content pack (no code, JSON only): an old prospector at South Gate Station's north gate, a conversation and a quest." }
```

(`"0.0.1-dev"` accepts any Works build on the way to 0.0.1 and every release after it.)

**The content-pack format is experimental and versioned by `"works"`** ([Versions & API stability](Versioning.md)):
its sections, keys, conditions and effects may change between Works releases, as the rest of the experimental API.
Write the Works you wrote the pack for in `"works"`: an older Works then refuses the pack by name instead of loading
part of it (a quest without its dialog, say) into a player's save.

Works reads every `*.json` file directly in `content/` (not in subfolders), in alphabetical order, ignoring case.
You can put everything in one file or split it over many: each file is a JSON object whose keys are **sections**
(`"quests"`, `"dialogs"`, ...), and any file may have any section. Two files may both have, say, `"items"`; both are
loaded.

Files named by entries (icons, music, sounds) are paths relative to the mod's folder, like `"art/pick.png"`. A path
outside the mod's folder (`../`, or an absolute path) is refused. A missing file is logged.

### JSON rules

- Plain JSON (RFC 8259), read strictly: no comments, no trailing commas, no line breaks inside a string (write
  `\n`), no `+1`, `.5` or `01`. A UTF-8 byte order mark at the start is fine. An error names the line and column.
  mod.json follows the same rules.
- Keys are read ignoring case (`"oddityXp"` and `"oddityxp"` are the same key). If a key appears twice in one
  object, the last one wins.
- Backslashes in game paths are doubled: `"weapons\\boningknife"`.
- A number may also be written as text (`"10"`). Where a whole number is needed, `2.5` is an error.
- A true/false value may be `true`, `false`, or the text `"1"`, `"0"`, `"yes"`, `"no"`, `"on"`, `"off"`.

## When packs load, and when changes apply

Packs load once when the game starts, after every mod's code (so a pack can use conditions, effects, trigger
events and sections that code mods add), in the mods' load order.

To load a pack again after editing it, switch it off and on again on the main menu's **Mods** screen. For a pack that also has a DLL,
`works.reload <id>` loads its code and its pack again (so does `HotReload=1`, when the DLL changes). A pack without a DLL can't be reloaded with
`works.reload <id>` ("has no code"), and plain `works.reload` doesn't read packs.

Switching a pack off removes its conversations, dialog patches, text, triggers, store and loot entries, recipes,
placements and item edits still to come. Some things the game keeps until a restart: quests, new items, status
effects, music and sounds, and item edits already applied. The Mods screen says what stays.

Packs work in existing saves as well as new games. When each kind of content shows up:

| Section | Takes effect |
|---|---|
| `text` | at once |
| `quests` | at once; a quest shows in the journal once something starts it |
| `dialogs` | each time the conversation opens |
| `dialogPatches` | each time the patched conversation opens |
| `placements` | when the zone loads (or at once, if the player is in that zone) |
| `items`, `itemEdits` | whenever the game loads the item's definition |
| `stores` | at the store's next restock |
| `loot` | when a character or container rolls its loot, the first time it appears; places already visited have rolled |
| `recipes` | in the crafting window |
| `statuses` | once something applies them (an `effect`, or a mod's code) |
| `music`, `sounds` | at once |
| `triggers` | when their event happens |

## Ids and names

**Quest ids and variable names are your mod's own.** Works puts your mod's id, lower-cased, and a `.` in front of
them: a pack of the mod `MyMod` that writes `"setFlag": "met_bob"` sets the game variable `mymod.met_bob`, and its
quest `"id": "find_crate"` is the quest `mymod.find_crate` (its state kept in saves as
`works_quest_mymod.find_crate`). Everything in your pack that names them (conditions, effects, `questChanged`
triggers, `quests/...` text keys) gets the same prefix, so you write the short names everywhere and two mods' packs
never meet. Mod ids have no `.` and are compared ignoring case, so the name splits back one way only, and changing
only the case of your mod's id loses nothing. To name something that isn't yours:

- **another mod's**: write its full name, `<mod id>.<name>`: `"flag": "OtherMod.met_bob"`, `"quest":
  "OtherMod.find_crate"` (that is `othermod.met_bob`; whether that mod is installed doesn't matter). A name with a
  `.` is always another mod's, so don't use `.` in your own names; one whose part before the first `.` can't be a mod
  id (`".x"`, `"x."`, `"my mod.x"`) is an error;
- **the game's own**: start it with `game:`: `"flag": "game:global_xpbl_playersItemsFromCampLocker"`,
  `"quest": "game:DutyCalls"`.

Code that builds conditions or effects from pack JSON (`ContentPack.ParseCondition` / `ParseEffects`) gets the same
rule, for the mod whose code is running. To read a pack's variable from code, use the full name:
`Variables.Global.Get("mymod.met_bob", false)`. The once-only record of a trigger (`once`) is your mod's already
(`works_once:<mod id>:<id>`).

**Ids you give things** (items, statuses, recipes, triggers, quests, and in code feats, zones, equipment slots and
abilities) can't be empty or have `.`, `:`, `\`, `/` or spaces: those separate the parts of the names Works makes
from them. Such an entry is an error (in code: `ArgumentException`).

**Names in saves.** These names go into the game's saves, so they never change once a mod is released (the mod id
part is always lower-cased):

| What | Name in the save |
|---|---|
| a pack's variables, quests (and `Quests.Add`'s) | `<mod id>.<name>`; a quest's state also as `works_quest_<mod id>.<id>`. Game data of your own names a quest so too ("Game data of your own", below) |
| a trigger's `once` record | `works_once:<mod id>:<trigger id>` |
| an item (`Items.Add`, pack `items`) | path `works\<mod id>\<id>`, code `works.<mod id>.<id>` |
| a feat (`Feats.Add`) | `mod_<mod id>__<id>`, lower case, each part with every character but a-z and 0-9 written as `_` and its hex code (`pack_rat` -> `pack_5frat`) |
| a zone (`Zones.Add`) | `<mod id>.<id>` |
| a status effect (`StatusEffects.Add`, pack `statuses`) | `mod:<mod id>:<id>` (in Works' file beside the save) |
| an equipment slot (`EquipmentSlots.Add`) | `<mod id>:<id>` |
| a code mod's variables (`Condition.Flag(mod, name)`, `Outcome.SetFlag(mod, name)`...) | `<mod id>.<name>`, as a pack's |
| a value kept on an item (`Item.SetValue(mod, key, value)`) | `<mod id>.<key>` in the item's property bag |
| a store shipment (`Stores.AddRestock` / `AddOnce`, pack `stores`) | `works:<mod id>:<item path>` (path lower case, `\`), `:once` added for once-only ones |

The spellings differ (`.`, `:`, the `works`, `mod` and `works_once` prefixes) because each grew where the game
already had its own form for that kind of name; they are the contract now and stay as listed, so a save made with
one Works version loads in every later one.

Other ids are **global**: they share one space with the game and every other mod. Start them with your mod's id (or
something as unique) so two mods never collide:

| What | Scope | What happens on a clash |
|---|---|---|
| quest ids | your mod's (`<mod id>.<id>`); another's only when named as `<mod id>.<id>` | a pack defining another's quest id is refused (an error on that mod's card); the rest of the pack loads |
| variables (`flag`, `setInt`...) | your mod's (`<mod id>.<name>`), the game's own global variables; kept in saves | two mods' packs writing one name (one of them naming it explicitly) is logged as a clash |
| dialog names (`dialogs`, `Dialogs.Add`) | your mod's (`<mod id>/<name>`) | none; game data naming a plain name that two mods have gets the later one (logged), below |
| placement ids | global | the later one replaces the earlier (logged) |
| text keys | global | the later one wins |
| new item ids | your mod's: path `works\<mod id>\<id>`, code `works.<mod id>.<id>` | none |
| recipe ids | your mod's (`<mod id>.<id>`) | none |
| status effect ids | your mod's: code `mod:<mod id>:<id>` | none |
| trigger ids | your mod's (the `once` record is `works_once:<mod id>:<id>`) | none |
| named scripts (`Scripts.Add`) | global, used exactly as written (case counts) | the later one in the load order runs (logged); the other's is back when that mod goes. A game script's name is taken over the same way |

Things that belong to the game are named the way the game names them:

- **item paths** (`"weapons\\boningknife"`), for `base`, `itemEdits`, `stores`, `loot` and recipe results;
- **item codes** (`"med.bandage"`), for recipe slots, the `equipped` condition and the `equipped` / `itemAdded`
  trigger filters. `give`, `has` and `take` accept a code or a path;
- **blueprints** (`"creatures\\generichumans\\foundryworker"`) for placements;
- **stores** (`"bigbret"`, a file name under `data/rules/stores`);
- **dialogs** (`"characters\\bigbret1"`, a file name under `data/dialogs`) for dialog patches and placements;
- **status effect codes** (`"agilityBoost"`). Your pack's own statuses are named by their id (`"focused"`), another
  mod's by `"OtherMod.focused"`; `"game:agilityBoost"` names the game's even if your mod has a status of that id.

The console command `works.content` writes `UnderRailWorks-content.txt` into Works' folder with every item path and
its code and name, every blueprint, character template, store, dialog (with the node names of its lines and options)
and status effect code. `works.dialog <name>` writes an outline of
one of the game's conversations, for patching it ([Console commands](Console.md)).

A new item from another pack is named by its path: `"works\\othermod\\lucky_pick"` (the mod id lower-cased). Another pack's quests and
variables are named by their full names (`"OtherMod.met_bob"`, [above](#ids-and-names)), its dialogs by their names.

**Game data of your own** (dialogs, triggers, usable objects and items in the game's own formats, made with a campaign
editor and laid over the game's data with a `data` folder or `DataOverlay`): the game reads every name in it exactly as
written. Works adds no prefix there, so write the full names (a quest also works by its plain id, below):

- **Named scripts**: a script job, a usable object or an item's use names the script exactly as your code added it with
  `Scripts.Add` (case counts). Script names are global, the game's and every mod's, so start yours with your mod's id:
  `Scripts.Add(this, "mymod.reward", ...)`, named `mymod.reward` in your data.
- **Quests**: your pack's quests are `<mod id>.<id>` in the game, the mod id **lower-cased** (`quests.json`'s
  `"find_crate"` in the mod `MyCampaign` is `mycampaign.find_crate`). Your dialogs, triggers and usable objects
  should start, complete and fail them by that full name, `mycampaign.find_crate` (recommended). The `.` is fine there:
  the game passes a quest's name through as written (start, complete and fail in dialog actions and in jobs, the
  journal's text key `quests/<name>`; measured in game, Dec 2026). Only text tokens split at dots (`$(context.x)` in a
  line), and no quest name is one. Write the mod id lower-cased: starting a quest finds it in any case, but completing
  or failing it matches the name exactly, so data naming `MyCampaign.find_crate` starts the quest and then never
  completes it.

  **Plain names work too**, for campaigns written before (`find_crate`): when game data starts, completes or fails a
  quest by a name with no `.` that isn't one of the game's quests, Works passes on the mod quest whose id is that name
  (in any case: `Find_Crate` completes it too). Two caveats, which the full name avoids:
  - a plain name that **is a game quest's** (any case) is the game's quest: a pack quest `DutyCalls` is
    `mycampaign.DutyCalls`, and data naming `DutyCalls` acts on the game's. Works warns on your mod's card at load
    ("quest DutyCalls has the same name as a game quest");
  - two mods defining the same id (`find_crate` in two campaigns): a plain name is the one later in the load order,
    the clash logged (`clash: quest short id find_crate ...`).

  The game's own quests are named as the game names them (`DutyCalls`); in your pack's JSON they are `game:DutyCalls`.
  The game's data has no condition on a quest's state (its dialogs check variables the game sets beside its quests); a
  pack's `quest` condition does, by the short or full name as above.

- **Dialogs, songs and sounds** of your mod are `<mod id>/<name>` in the game (`Dialogs.Add`, `Music.Add`, `Sound.Add`
  and a pack's `dialogs` and `music` "add"; the mod id lower-cased, a song's whole id too): write
  `mycampaign/talk` in your data (recommended). A **plain name** works too: when game data (a character's dialog, a
  script, an area's `Music` property) names a dialog, song or sound with no `/` that isn't one of the game's, Works
  opens or plays the mod's of that name (any case). As with quests, a plain name that is one of the game's (a dialog
  file your `data` folder adds, under `data/dialogs`, counts as the game's) is the game's, and two mods with one name:
  the later in the load order, the clash logged (`clash: dialog short name talk ...`). Dialog files of your own in a
  `data` folder are named by their path, as the game's are (`data/dialogs/mycampaign/talk.udlg` is
  `mycampaign\talk`), and are never renamed.

## Sections

Every section is optional. Lists are loaded entry by entry: an entry with a mistake is logged and skipped, and the
rest still load (see [Errors](#errors)).

### text

Text the game shows, by `"category/key"`, in every language. It is looked up before the game's own text, so it can
add keys or replace the game's.

```json
"text": { "quests/prospector_bandage": "The prospector's hand needs a bandage." }
```

Keys must contain a `/`. A quest's journal text is set by its `quests` entry already; `text` can replace it (a
`quests/` key names the quest as the pack does: `quests/prospector_bandage` is `MyMod.prospector_bandage`'s).

### quests

A list of new quests.

| Key | Type | Required | Default | |
|---|---|---|---|---|
| `id` | text | yes | | The quest's id (your mod's: stored as `<mod id>.<id>`, see [Ids and names](#ids-and-names)) |
| `text` | text | yes | | Its journal text |
| `group` | text | no | `""` | The journal heading it's listed under; the game uses area names, like `"South Gate Station"` |
| `xp` | whole number | no | 0 | XP for completing it (classic system) |
| `oddityXp` | whole number | no | 0 | XP for completing it with the oddity system |

The game gives no XP at all, oddity included, when `xp` is 0. An id the game or another mod already uses is refused
(only possible when the pack names one explicitly).
Start, complete and fail quests with the `startQuest`, `completeQuest` and `failQuest` effects.

```json
"quests": [
  { "id": "prospector_bandage", "group": "South Gate Station",
    "text": "An old prospector at the north gate cut his hand on a rusty pipe. He asked me for a bandage.", "xp": 40, "oddityXp": 1 }
]
```

### dialogs

An object of new conversations, by name. The name is your mod's own (letters, digits, `_`, `-`; no `/`): in the game
the conversation is `<mod id>/<name>`, the mod id lower-cased (`"talk"` in the mod `TheProspector` is
`theprospector/talk`), so it never meets a game dialog or another mod's. Open one by giving its name to a placement's
`dialog` (your pack writes the plain name). To put one of yours in place of a game conversation, use a placement or
code (`Dialogs.Override`, `Dialogs.Starting`); to change a game conversation, `dialogPatches`.

| Key | Type | Required | Default | |
|---|---|---|---|---|
| `nodes` | object | yes | | The lines and branches, by node name |
| `start` | text | no | the first node | Where the conversation starts |
| `cancellable` | true/false | no | true | Escape closes the conversation |

A node is either a **line** (the NPC says something) or a **branch** (a silent choice of where to go).

A line:

| Key | Type | Default | |
|---|---|---|---|
| `text` | text | `""` | What the NPC says |
| `do` | list of effects | none | Run when the line is shown |
| `options` | list | none | The player's answers |
| `next` | node name or `null` | | No options: the game shows Continue and goes on to this node; `null` ends the conversation |

An option:

| Key | Type | Required | Default | |
|---|---|---|---|---|
| `text` | text | yes | | The answer's text |
| `goto` | node name or `null` | no | `null` | The node it leads to; `null` (or no `goto`) ends the conversation |
| `if` | condition | no | | Shown only while it holds |
| `enabledIf` | condition | no | | Shown greyed out while it fails, as the game shows failed skill checks. With `enabledIf`, `if` is ignored |
| `do` | list of effects | no | | Run when it is chosen |

A branch has one key, `branch`: a list of `{ "if": condition, "goto": node }`. The first case whose condition
holds is taken; a case without `if` always holds, so put it last.

Node names are matched ignoring case. Conversations are built each time they open, so mistakes inside nodes (a
`goto` to a node that doesn't exist, a bad condition or effect) are found then: the conversation doesn't open and the
log says why.

From TheProspector:

```json
"dialogs": {
  "talk": {
    "start": "entry",
    "nodes": {
      "entry": { "branch": [
        { "if": { "quest": "prospector_bandage", "state": "completed" }, "goto": "after" },
        { "if": { "quest": "prospector_bandage", "state": "active" }, "goto": "waiting" },
        { "goto": "hello" } ] },
      "hello": { "text": "Careful where you step, friend. These pipes bite. Got me good, see? You wouldn't have a bandage on you?",
        "options": [
          { "text": "Here, take one.", "goto": "thanks", "if": { "has": "med.bandage" },
            "do": [ { "startQuest": "prospector_bandage" }, { "take": "med.bandage" }, { "completeQuest": "prospector_bandage" }, { "giveMoney": 25 } ] },
          { "text": "[Biology 10] Let me look at it first.", "goto": "look", "enabledIf": { "skill": "Biology", "min": 10 } },
          { "text": "I'll keep an eye out.", "goto": "later", "do": [ { "startQuest": "prospector_bandage" } ] },
          { "text": "Not my problem.", "goto": null } ] },
      "look": { "text": "Clean cut, you say? Well, that's a relief. A bandage would still do me good.", "next": "hello",
        "do": [ { "setFlag": "prospector_looked" } ] },
      "later": { "text": "Much obliged. I'll be here. Not like I can dig with one hand.", "next": null },
      "waiting": { "text": "Found a bandage yet?",
        "options": [
          { "text": "Here you go.", "goto": "thanks", "if": { "has": "med.bandage" },
            "do": [ { "take": "med.bandage" }, { "completeQuest": "prospector_bandage" }, { "giveMoney": 25 } ] },
          { "text": "Not yet.", "goto": null } ] },
      "thanks": { "text": "Bless you. Here, 25 charons. Found 'em in a vent, they spend all the same.", "next": null },
      "after": { "text": "Hand's healing nicely. Back to digging soon.", "next": null }
    }
  }
}
```

### dialogPatches

Changes to the game's own conversations, each time they open. Nothing is written to the game's files or the save.
An object keyed by the game's dialog name (`"characters\\bigbret1"`; `works.content` lists them). Each patch needs
`add` or `change` (or both).

| Key | Type | |
|---|---|---|
| `add` | list | New options on the game's NPC lines |
| `nodes` | object | Lines and branches of your own that added options lead to, written as in `dialogs` |
| `change` | list | Changes to the game's own options |

An `add` entry:

| Key | Type | Required | |
|---|---|---|---|
| `at` | node name (or text) | yes | Which NPC lines get the option: the line whose node name is this (ignoring case); only when no line has that name, every line whose text contains it ([fragile](#picking-lines-and-characters)) |
| `text` | text | yes | The option's text |
| `goto` | node name, `"@"`, `"@name"` or `null` | no | One of the patch's `nodes`; `"@"` back to the line the option was added to; `"@name"` the game's line with that node name (or, failing that, whose text contains it); `null` (or no `goto`) ends the conversation |
| `if` / `enabledIf` | condition | no | As for dialog options |
| `do` | list of effects | no | Run when it is chosen |

Added options go after the game's own. The patch's own lines can use `"@"` and `"@name"` in their options too.

A `change` entry works on the game's options of every line that matches `at`:

| Key | Type | Required | |
|---|---|---|---|
| `at` | text | yes | Lines, matched as for `add` |
| `option` | node name (or text) | yes | Which of the line's options: the one whose node name is this (ignoring case); only when none has that name, those whose text contains it |
| `hideIf` | condition | one of these four | Hidden while it holds |
| `grayIf` | condition | | Greyed out while it holds |
| `move` | whole number | | Moved to this place (0 is first) |
| `remove` | true/false | | Taken off |

These are applied in that order, and all changes run before the `add` options go in, so a `move` index counts the
game's options (and earlier mods' changes).

#### Picking lines and characters

Name the game's lines and characters by its **internal ids**: they stay the same when the game's wording changes.
Text still works as a fallback, but it is fragile, and Works says so in `UnderRailWorks.log` the first time a pack
picks something by text (with the ids it could have used).

- **Dialog lines and options** (`at`, `option`, `"@name"`): the **node name** from the dialog file. The game's editor
  names each node after the start of its text and a GUID, `::Leave.:: (400dc279-2445-45b4-a642-66f3c7d24328)`;
  write the whole name or **just the GUID** (`"at": "400dc279-2445-45b4-a642-66f3c7d24328"`). `works.dialog <dialog>`
  writes an outline of the dialog with each node's name (`(node ...)` at the end of its line), and `works.content`
  lists every dialog's lines and options under `[dialog lines]`. Works looks for a node with that name or GUID first;
  only when the dialog has none does it look for lines whose text contains what you wrote.
- **Characters** (`loot`'s `character`, the `characterDied` trigger's `character`): a **blueprint path**
  (`"creatures\\rathound"`, as `works.content` lists blueprints; any case) picks exactly the characters made from
  that blueprint (`Character.Blueprint`, without its guess by name). The game records the blueprint for creatures,
  robots and machines (every creature blueprint asks it to); named people placed in the game's maps often carry none
  (the security cameras near Waylon have theirs, Waylon none). Anything without a `\` is a
  character id (`Character.Id`; `"player"` is the player; `works.content`'s `[characters]` lists the game's character
  templates, though many placed NPCs carry no id), or failing that the character's shown name. For named people the
  name is often the only handle there is: expect to check it after a game update.

Why text goes wrong:

- **Game patches reword lines and rename characters.** A typo fixed in an update makes `at` find nothing, and the
  option silently stops appearing.
- **Names are shared.** `"Guard"` is dozens of characters across the game; `"Rathound"` as a name also matches
  Rathound Alpha and the Rathound King (loot matches names containing it), where `"creatures\\rathound"` is the
  plain rathound only.
- **A phrase can be in several lines.** `at` with text adds the option to every line containing it, also ones you
  didn't mean, in the same dialog.
- **Other languages.** The game matches text as loaded: running translated, an English `at` or name finds nothing.

From TheProspector, an option among Big Bret's choices (his conversation's hub, the empty line every greeting leads to:
`works.dialog characters\bigbret1` shows it as `#11 NPC:` with its GUID) while the quest hasn't started, and a line
of the patch that goes back to them:

```json
"dialogPatches": {
  "characters\\bigbret1": {
    "add": [ { "at": "cc52db6f-b76b-41ed-b252-c47bc4027943", "text": "Who's the old man at the north gate?", "goto": "prospector",
               "if": { "quest": "prospector_bandage", "state": "notstarted" } } ],
    "nodes": {
      "prospector": { "text": "Old prospector. Digs in the vents for scrap. Cut himself last week, I hear. Could use a hand.",
        "options": [ { "text": "I'll look in on him.", "goto": "@", "do": [ { "setFlag": "prospector_heard" } ] } ] }
    }
  }
}
```

### placements

A list of characters (or objects) put into the world. A placement is placed every time its zone loads while its
`when` holds, and it is never saved. A placed character that dies or is removed is back on the next visit to the
zone, so use `when` to make it stay away.

| Key | Type | Required | Default | |
|---|---|---|---|---|
| `id` | text | yes | | Unique (global: prefix it) |
| `zone` | text | yes | | The zone's id, like `"LU-SouthGateStation-N"` |
| `area` | text | no | the zone's id | The area in the zone |
| `x`, `y` | whole number | no | 0 | The tile's column and row |
| `blueprint` | text | yes | | What to place: a blueprint from `works.content` |
| `name` | text | no | the blueprint's | Its shown name |
| `dialog` | text | no | the blueprint's | The conversation Talk opens: your pack's `dialogs` name (`"talk"`), another mod's full name (`"othermod/talk"`) or one of the game's (`"characters\\bigbret1"`; `"game:<path>"` works too) |
| `store` | text | no | none | Makes it a merchant with this game store, like `"bigbret"` |
| `friendly` | true/false | no | true | Neutral and passive towards the player; `false` keeps the blueprint's faction |
| `when` | condition | no | always | Present only while this holds (checked when the zone loads) |

```json
"placements": [
  { "id": "prospector_npc", "zone": "LU-SouthGateStation-N", "area": "LU-SouthGateStation-N", "x": 13, "y": 24,
    "blueprint": "creatures\\generichumans\\foundryworker", "name": "Old Prospector", "dialog": "talk" }
]
```

### items

A list of new kinds of item, each a copy of one of the game's items, changed. The new item's path is
`works\<mod id>\<id>` (for `give`, `stores`, `loot`, recipe results) and its code `works.<mod id>.<id>`.

| Key | Type | Required | |
|---|---|---|---|
| `id` | text | yes | Its id within your mod |
| `base` | item path | yes | The game item it copies |
| `icon` | file | no | A picture (PNG or JPEG) in the mod's folder, used as its icon |
| `stats` | object | no | More of the keys below, applied after the ones beside `id` |
| any [item edit key](#item-edit-keys) | | no | `name`, `description`, `value`, ... |

A save keeps only the item's path. Without the mod, the stock game still loads the save (the item shows as
"Unknown" with no stats), and reinstalling the mod brings it back.

```json
"items": [
  { "id": "lucky_pick", "base": "weapons\\boningknife", "name": "Prospector's Lucky Pick",
    "description": "An old pick that never seems to dull.", "value": 450, "stats": { "critChance": 0.15 } }
]
```

### itemEdits

A list of changes to the game's own items, applied whenever the game loads the item's definition. Never saved.
They reach every item made from that path (store stock, loot); a crafted item keeps the stats it was made with.

| Key | Type | Required | |
|---|---|---|---|
| `path` | item path | yes | The item to change |
| any [item edit key](#item-edit-keys) | | no | |

```json
"itemEdits": [ { "path": "consumables\\medicine\\bandage", "description": "Clean cloth strips. The prospector swears by them." } ]
```

#### Item edit keys

Used by `items` (beside `id`, and in `stats`) and `itemEdits`. Weapon keys do nothing on other items, armor keys
do nothing on other items.

| Key | Type | Items | |
|---|---|---|---|
| `name` | text | all | The shown name |
| `description` | text | all | The tooltip's description |
| `value` | number | all | The value of one item in full condition |
| `weight` | number | all | The weight of one item |
| `maxStack` | whole number | all | How many fit in one stack |
| `actionPoints` | whole number | weapons | Action points per attack |
| `critChance` | number | weapons | Critical hit chance as a fraction (`0.1` = 10%) |
| `critDamage` | number | weapons | The critical damage bonus as the game stores it, a fraction |
| `minStrength` | whole number | weapons | The strength it asks for |
| `damage` | list | weapons | Replaces its damage: `[ { "type": "Mechanical", "min": 10, "max": 20 } ]` |
| `armorPenalty` | number | armor | The armor penalty, in percent |
| `resistances` | object | armor | Per damage type, `[threshold, percent]`: `{ "Heat": [5, 20] }` |

Damage types are `Mechanical`, `Heat`, `Cold`, `Electricity`, `Acid`, `Energy` and `Bio` (any case). Any other name is
an error at load and the edit is left out (it used to become Mechanical).

### stores

A list of items added to the game's stores.

| Key | Type | Required | Default | |
|---|---|---|---|---|
| `store` | text | yes | | The store, like `"bigbret"` (any case) |
| `item` | item path | yes | | What to add |
| `count` | whole number | no | 1 | How many (at least 1) |
| `once` | true/false | no | false | `true`: delivered once per game and kept through restocks; `false`: delivered at every restock |

```json
"stores": [ { "store": "bigbret", "item": "works\\theprospector\\lucky_pick", "count": 1, "once": true } ]
```

### loot

A list of items added to what characters and containers carry. Loot is rolled once for each character or container,
when it first appears, and only where the game rolls a loot table. Works rolls with its own random numbers, so the
game's own rolls stay as they were.

| Key | Type | Required | Default | |
|---|---|---|---|---|
| `item` | item path | yes | | What to add |
| `chance` | number | no | 1 | The chance, 0 to 1 |
| `count` | whole number | no | 1 | How many (at least 1) |
| `character` | blueprint path (or id, or text) | no | every character | Only characters made from this blueprint (`"creatures\\rathound"`); without a `\`, those with this template id, or failing that whose name contains it ([fragile](#picking-lines-and-characters)) |
| `container` | true/false | no | false | `true`: containers get it too |

```json
"loot": [ { "character": "creatures\\rathound", "item": "components\\scraps\\fabricscraps", "chance": 0.5, "count": 3 } ]
```

### recipes

A list of crafting recipes, shown in the crafting window while known.

| Key | Type | Required | Default | |
|---|---|---|---|---|
| `id` | text | yes | | Its id within your mod |
| `name` | text | yes | | The shown name |
| `result` | item path | yes | | What it makes |
| `category` | text | no | `Devices` | `Weapons`, `Armor`, `Grenades`, `Ammo`, `Medicine`, `Traps`, `Devices` or `Processing` (any case) |
| `count` | whole number | no | 1 | How many one craft makes |
| `known` | true/false | no | true | Known from the start of a game |
| `slots` | list | no | none | Its components |

A slot:

| Key | Type | Required | Default | |
|---|---|---|---|---|
| `label` | text | yes | | The slot's label |
| `code` | item code | yes, unless `codes` | | The item that fills it |
| `codes` | list of item codes | no | | Any of these fill it (instead of `code`) |
| `skill` | whole number | no | 0 | The crafting skill it needs |
| `count` | whole number | no | 1 | How many |
| `optional` | true/false | no | false | The recipe can be crafted with it empty |

From CampfireCooking:

```json
"recipes": [
  { "id": "hopperSteak", "name": "Cave Hopper Steak", "category": "Processing",
    "result": "consumables\\food\\cavehoppersteak", "count": 1, "known": true,
    "slots": [ { "label": "Cave Hopper Meat", "code": "food.hopperMeat" } ] }
]
```

### statuses

A list of status effects of your mod's own, shown in the status bar like the game's. Apply one with the `effect`
effect, test for it with the `status` condition, react to it with the `statusApplied` trigger: each takes your
status's `id`. Its code (for code mods' `StatusEffects.Apply`, and in `UnderRailWorks-content.txt`) is
`mod:<mod id>:<id>`. A save keeps no trace of it the stock game would need: Works keeps the statuses on characters in
the save's `UnderRailWorks.json` and puts them back when the save loads.

| Key | Type | Required | Default | |
|---|---|---|---|---|
| `id` | text | yes | | Its id within your mod (no `.` or `:`) |
| `icon` | text | yes | | The game's icon name (`"Status.PsiBoost"`, `"Status.Poison"`...) or a picture (PNG or JPEG) in the mod's folder |
| `name` | text | no | the id | The shown name |
| `description` | text | no | none | Its tooltip text |
| `maxStacks` | whole number | no | 1 | How many times it can stack (applying it again adds a stack, up to this) |
| `bonuses` | list | no | none | What it changes while on |

A bonus is `{ "ability": name, "by": n }` (Strength, Dexterity, Agility, Constitution, Perception, Will, Intelligence),
`{ "skill": name, "by": n }` (the game's skill names: Guns, Stealth, Persuasion...; a name the game doesn't have
changes nothing) or `{ "stat": name, "by": n }` (`evasion`, `dodge`, `fortitude`, `resolve`, `initiative`,
`detection`, `health`, `carryCapacity`, `psi`, `psiRegeneration`: the flat values, not the Evasion and Dodge skills).
A negative `by` lowers it.

```json
"statuses": [
  { "id": "focused", "name": "Focused", "description": "Steady hands, sharp eyes.", "icon": "Status.PsiBoost",
    "maxStacks": 2, "bonuses": [ { "skill": "Guns", "by": 5 }, { "ability": "Perception", "by": 1 } ] }
],
"triggers": [
  { "on": "dialogEnded", "dialog": "teacher", "do": [ { "effect": "focused", "turns": 10 } ] }
]
```

A status's behaviour beyond its bonuses (damage each turn, ending early) needs code: a code mod's
`StatusEffects.Ticked` handler, checking the tick's code (`mod:<mod id>:<id>`; the [API](API.md)).

### music

A list of songs: each replaces one of the game's songs or adds a new song id.

| Key | Type | Required | |
|---|---|---|---|
| `replace` | text | this or `add` | The game's song id to play your file instead |
| `add` | text | this or `replace` | A new song id of your mod's (letters, digits, `_`, `-`): the song is `<mod id>/<id>`, lower-cased |
| `file` | file | yes | An `.ogg` file in the mod's folder |

```json
"music": [ { "replace": "Junkyard", "file": "music/junk.ogg" } ]
```

### sounds

A list of the game's sound effects to replace.

| Key | Type | Required | |
|---|---|---|---|
| `id` | text | yes | The game's sound id, like `"Interface.ButtonClick"` |
| `file` | file | yes | A WAV file (16-bit PCM) in the mod's folder |

```json
"sounds": [ { "id": "Interface.ButtonClick", "file": "sounds/click.wav" } ]
```

### triggers

A list of things that happen when an event happens: when the event's filters match and `if` holds, the `do`
effects run.

| Key | Type | Required | Default | |
|---|---|---|---|---|
| `on` | text | yes | | The event (below) |
| `id` | text | with `once` | | The trigger's id within your mod |
| `once` | true/false | no | false | Only the first time in each game (kept as a variable in the save) |
| `if` | condition | no | always | Checked when the event happens |
| `do` | list of effects | no | none | What happens; one effect that fails is logged and the others still run |
| filters | | no | | Depend on the event (below); a filter left out matches anything |

Filters are compared ignoring case.

| Event | Filters | When |
|---|---|---|
| `zoneEntered` | `zone` (zone id), `firstVisit` (true/false) | A zone loaded with the player in it: entering it, or loading a save |
| `questChanged` | `quest` (id), `state` (`NotStarted`, `Active`, `Completed`, `Failed`) | A quest changed state |
| `levelUp` | `level` (fires at this level or above) | The player levelled up |
| `itemAdded` | `item` (item code) | An item went into the player's bag (or a party member's) |
| `equipped` | `item` (item code) | The player put an item into a gear or quick slot |
| `statusApplied` | `status` (status effect code, or one of your [statuses](#statuses) by its id) | A status effect was applied to the player |
| `characterDied` | `character` (a blueprint path, or a template id, or as a fragile fallback the shown name: [Picking lines and characters](#picking-lines-and-characters)) | A character died |
| `dialogEnded` | `dialog` (name: your pack's dialog by its plain name, another's full name, a game dialog's path) | A conversation closed |
| `combatStarted` | none | A fight started |
| `combatEnded` | none | The fight ended |
| `gameLoaded` | none | A save was loaded |
| `newGame` | none | A new game was created, before character creation |

`newGame` comes before the player character exists: effects on the player (`give`, `take`, `giveMoney`,
`takeMoney`, `xp`, `effect`) do nothing there.

```json
"triggers": [
  { "id": "welcome", "on": "zoneEntered", "zone": "LU-SouthGateStation-N", "firstVisit": true, "once": true,
    "do": [ { "say": "Smells like rust and rathounds." } ] },
  { "on": "levelUp", "level": 2, "if": { "not": { "inCombat": true } }, "do": [ { "log": "You feel more experienced." } ] }
]
```

## Conditions

A condition is an object with **one** main key, plus that key's own extra keys. To check several things, put them
in a list under `all` (or `any`). Conditions are used by `if`, `enabledIf`, `hideIf`, `grayIf`, `when` and in
branches.

| Condition | Extra keys | Holds when |
|---|---|---|
| `{ "flag": "name" }` | | The global variable is true. Unset counts as false; `{ "not": { "flag": "name" } }` for one that isn't |
| `{ "atLeast": ["name", 3] }` | | The global whole-number variable is at least 3. Unset counts as 0 |
| `{ "equals": ["name", "text"] }` | | The global text variable equals the text (case matters) |
| `{ "quest": "id" }` | `state` (default `active`) | The quest is `notstarted`, `active`, `completed` or `failed` (any case), as the `questChanged` trigger's `state` |
| `{ "money": 10 }` | | The player has at least 10 charons |
| `{ "has": "med.bandage" }` | `count` (default 1) | The player has that many, in the bag or worn. An item code or path |
| `{ "skill": "Biology", "min": 10 }` | `min` (required) | The player's skill, with bonuses, is at least `min` |
| `{ "ability": "Strength", "min": 6 }` | `min` (required) | The player's base ability (Strength, Dexterity, Agility, Constitution, Perception, Will, Intelligence), with bonuses, is at least `min` |
| `{ "level": 5 }` | | The player is at least level 5 |
| `{ "equipped": "jkkTacticalVest" }` | | The player has an item with this code equipped (any case, as the other item codes) |
| `{ "status": "agilityBoost" }` | | The player has this status effect (the game's code, or one of your [statuses](#statuses) by its id) |
| `{ "zone": "LU-SouthGateStation-N" }` | | The player is in this zone |
| `{ "inCombat": true }` | | A fight is (or isn't) going on |
| `{ "expansion": "Expedition" }` | | The expansion is installed and in use: `"Expedition"` or `"Heavy Duty"` (or their ids, `xpbl` and `xphw`) |
| `{ "not": { ... } }` | | The condition inside doesn't hold |
| `{ "all": [ { ... }, { ... } ] }` | | Every condition in the list holds |
| `{ "any": [ { ... }, { ... } ] }` | | At least one holds |

```json
"if": { "all": [ { "quest": "prospector_bandage", "state": "completed" }, { "not": { "flag": "prospector_paid" } } ] }
```

## Effects

Effects go in `do` lists. Like conditions, each is an object with one main key and its extra keys.

| Effect | Extra keys | Does |
|---|---|---|
| `{ "setFlag": "name" }` | `to` (true/false, default true) | Sets a global true/false variable |
| `{ "setInt": "name", "to": 3 }` | `to` (required) | Sets a global whole-number variable |
| `{ "addInt": "name" }` | `by` (default 1) | Adds to a global whole-number variable (unset counts as 0) |
| `{ "setString": "name", "to": "text" }` | `to` (required) | Sets a global text variable |
| `{ "startQuest": "id" }` | | Starts the quest, with the journal message |
| `{ "completeQuest": "id" }` | | Completes the quest if it is active, with its XP |
| `{ "failQuest": "id" }` | | Fails the quest if it is active |
| `{ "give": "med.bandage" }` | `count` (default 1) | Puts items into the player's bag. An item code or path |
| `{ "take": "med.bandage" }` | `count` (default 1) | Takes items from the player, bag first, then gear (as many as there are). An item code or path |
| `{ "giveMoney": 25 }` | | Gives the player charons |
| `{ "takeMoney": 25 }` | | Takes charons; nothing when the player has fewer |
| `{ "xp": 50 }` | | Gives the player experience |
| `{ "log": "text" }` | | A line in the game's log |
| `{ "say": "text" }` | | Floating text over the player |
| `{ "effect": "agilityBoost" }` | `turns` (default: the effect's own duration; for your own statuses, until removed) | Applies a status effect to the player (the game's code, or one of your [statuses](#statuses) by its id) |

Variables set by effects are the game's global variables, saved with the game: true/false, whole numbers and text
only, so the stock game can still load the save. `works.var <name> [value]` reads or sets one in the console.

## Errors

Works writes what went wrong with a pack to its log, `UnderRailWorks.log` in the game folder's `UnderRailWorks`
folder (the previous run's is `UnderRailWorks.old.log`). Lines about packs start with `content:` and name the file;
an entry's message also gives its number in the section and its `id`. Pack mistakes are logged as warnings
(`[Warn ]`) and don't stop the mod from loading. An entry Works had to leave out (a link to no node, an unknown item,
damage type or trigger event) shows on the mod's card on the Mods screen and counts in the main menu's problems. A key
Works doesn't know (likely a typo; the entry still loads) shows only as a note on the mod's card.

After each file, Works logs how many entries it loaded:

```
12:00:01.234 [Info ] content: TheProspector/content/prospector.json: 9 entries
```

Some of the messages you may see:

```
content: MyPack/content/quests.json: not valid JSON: ...
content: MyPack/content/quests.json: the file must be a JSON object
content: MyPack/content/quests.json: unknown section "quest" (text, quests, dialogs, placements, ...)
content: MyPack/content/quests.json: the quest section must be a list [ ... ]
content: MyPack/content/quests.json: quest 2 ("mypack_crate"): missing "text"
content: MyPack/content/quests.json: quest: unknown key "xpp" (it takes id, group, text, xp, oddityXp)
mods: MyPack: quest mypack.findCrate not added: OtherPack already has a quest with that id
content: MyPack/content/talk.json: dialog "mypack/stranger": dialog mypack/stranger: node hello: "goto": no node "helo"
content: MyPack/content/talk.json: dialog mypack/stranger: node hello: option: unknown key "txt" (it takes text, goto, if, enabledIf, do)
content: MyPack/content/events.json: trigger welcome: unknown key "zon" (it takes id, on, if, do, once, zone, firstVisit)
content: MyPack/content/edits.json: item edit 1: unknown damage type "Laser" (Mechanical, Heat, Cold, Electricity, Acid, Energy, Bio)
content: MyPack/content/talk.json: dialog "mypack/stranger": dialog mypack/stranger has no nodes
content: MyPack/content/events.json: trigger 1: unknown trigger event "zoneEnter" (zoneEntered, questChanged, ...)
content: MyPack/content/events.json: trigger 2: a trigger with "once" needs an "id"
content: MyPack/content/events.json: trigger 3: one condition per object (flag, money): put them in a list under "all"
content: MyPack/content/events.json: trigger 4: "flag" doesn't take to
content: MyPack/content/events.json: trigger 5: unknown effect: giveItem
content: MyPack/content/events.json: trigger 6: "abc" isn't a number
content: MyPack: trigger welcome: an effect failed: ...
```

Dialogs and dialog patches are checked when the pack loads, not when the conversation opens: every `goto`, `next` and
`start` must name a node of the dialog (in a patch, `"@..."` names the game's own line), and every condition and effect
in them is read then. A dialog with a link to no node is left out.

Item paths and codes a pack names (`give`, also inside dialogs, `base`, `stores`, `loot`, recipe results) are
checked when the main menu shows, once the game's item data is there:

```
content: MyPack/content/stores.json: no item "weapons\pistols\nosuch" (an item path or code, as works.content lists them)
content: 1 unknown item path(s) (see above)
```

Mistakes found while the game runs are logged by the part that hit them:

```
dialogs: MyPack's patch of characters\bigbret1 found no line "passed all the test" to add to
dialogs: MyPack's patch of characters\bigbret1 found no option "Bye" on a line "passed all the tests" to change
world: mypack_stranger: no blueprint creatures\nosuch or no area LU-SouthGateStation-N
mods: MyPack: song Junkyard: no file music/junk.ogg
```

Keys an entry doesn't use are reported as warnings (a typo used to be ignored), and so are filters Works' own trigger
events don't read; an event a code mod added takes whatever keys it reads, so those aren't checked.

## Adding your own sections, conditions, effects and events

A code mod can add to the vocabulary that packs use: `ContentPack.AddCondition` and `ContentPack.AddEffect` for new
condition and effect keys, `ContentPack.AddTrigger` for a new `on` event, and `ContentPack.AddSection` for a new
top-level section. A pack then uses them like the built-in ones (the code mod must be loaded; packs load after
every mod's code). Their names are `"<mod id>.<name>"` (`"MyMod.reputation"`; any other name is an
`ArgumentException`), so Works' own names, which have no `.`, and other mods' can never meet them. See
[Content packs in the Cookbook](Cookbook.md#content-packs) for an example, and `ContentPack` in the
[API reference](api/index.md).
