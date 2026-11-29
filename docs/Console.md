# Console commands

The game's console opens with the `` ` `` key (the one left of 1). Works adds these commands; mods add their own with `Commands.Add` (see the [Cookbook](Cookbook.md)). `works` in the console lists every command Works and the mods added, with its help. Generated from the commands' own help texts by `tools/apidoc/apidoc.py`.

## For players and modders

| Command | What it does |
|---|---|
| `works` | every console command Works and the mods added |
| `works.charcheck <file.char> [expansion ids...]` | what that character has that a game with only those expansions doesn't |
| `works.config <mod> [setting] [value]` | a mod's settings, one setting, or set it (as Accept in Options -> Works) |
| `works.content` | writes UnderRailWorks-content.txt (item paths, blueprints, stores...) |
| `works.dialog <name>` | writes an outline of a game dialog (lines, conditions, effects), e.g. works.dialog characters\cc_jyles |
| `works.drawstats` | what mods' drawing did since the last call (layers coloured, routed and drawn by mods, tile marks) |
| `works.drawtrace [frames]` | the next frames of the world step by step (every layer, who coloured, routed or drew it, post-processing) into drawtrace.txt |
| `works.export` | export the player character (for a new game's Import) |
| `works.gamecode <name> [member] \| of <scrambled type> \| check` | the game's code under stable names (GameCode) |
| `works.give <item path> [count]` | into the player's bag |
| `works.health` | versions, parts that didn't start, patch errors, mods with problems (for bug reports) |
| `works.mod on\|off <mod id>` | switch a mod on or off now (main menu only; what it requires, or what requires it, too) |
| `works.mods` | the mods and their state |
| `works.patches [owner]` | Harmony patches on the game by owner (Works, each mod), or one owner's patched methods |
| `works.perf [seconds]` | time each mod's handlers for a while (default 10 s), then list the busiest (also in the log) |
| `works.reload` | re-reads mods' pictures, texture packs, translations and settings; works.reload <mod id>: also loads its code again; works.reload code: every mod whose DLL changed |
| `works.spawn <blueprint> [hostile]` | next to the player (gone when you leave) |
| `works.var <name> [value]` | read or write a global variable (saved) |
| `works.view` | the world view's place and size on screen, the camera's centre and zoom |

## For testing and debugging

Used by Works' own tests, or to look into a problem.

| Command | What it does |
|---|---|
| `works.accept <name>` | in character creation, name the character and accept it as it is |
| `works.armorcheck` | the game's faction-armour conditions (CAU, Tchortist, not Gray Army) as they answer now, and for the player alone |
| `works.body <name>` | a character's footprint and size (debugging) |
| `works.crp` | the combat manager's state |
| `works.findtext <text>` | controls showing that text, with their parents' types and their middle on screen (pixels) |
| `works.memory <name>` | whom an NPC's AI has noticed (debugging) |
| `works.newgame` | on the main menu, character creation for a new game (default rules); works.accept <name> starts it |
| `works.online [info\|host <n>\|members\|friends\|self <text>\|leave]` | Steam / GOG play-together (testing) |
| `works.partyrule <name> <on\|off>` | set one of Party's bool switches (TriggersCountMembers, Safeguards...) |
| `works.reactions` | NPC AI steps that look at the player, and how often they reacted to another party member |
| `works.saveconfig <hotkey> <key>` | binds one of the game's actions to a key and saves the game's settings (config.dat) with the game's own writer, as Accept in its options does |
| `works.screenof <name>` | the character's place on screen in pixels (its middle) |
| `works.screenofid <id start>` | a door's, container's or character's place on screen in pixels |
| `works.split` | the game's own split-stack popup (for comparing Ui.AskNumber) |
| `works.tooltip` | the tooltip showing now |
| `works.tradeaccept` | presses Trade in the open barter window, without the balance check (tests) |
| `works.tradebuy <item code> [stacks]` | in the open barter window, the merchant's item into its offer (tests) |
| `works.tradeoffer <item code> [stacks]` | your item into your offer (tests) |
| `works.uisize <Auto\|Classic\|Small\|Large\|Huge>` | sets the game's interface size as the Options screen does (saved, the interface laid out again) |
| `works.usables [radius]` | usable objects near the player: id, name, kind, tile |
