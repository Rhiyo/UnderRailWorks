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
| `works.mod on\|off <mod id>` | switch a mod on or off now, with what it requires or what requires it. Refused in a game, so in the console (open only in a game) it always is: switch mods on the main menu's Mods screen; this command is for test runs' main-menu commands |
| `works.mods` | the mods and their state |
| `works.patches [owner]` | Harmony patches on the game by owner (Works, each mod), or one owner's patched methods |
| `works.perf [seconds]` | time each mod's handlers for a while (default 10 s), then list the busiest (also in the log) |
| `works.reload` | re-reads mods' pictures, texture packs, translations and settings; works.reload <mod id>: also loads its code again; works.reload code: every mod whose DLL changed |
| `works.spawn <blueprint> [hostile]` | next to the player (gone when you leave) |
| `works.var <name> [value]` | read or write a global variable (saved) |
| `works.view` | the world view's place and size on screen, the camera's centre and zoom |

## For testing and debugging

Used by Works' own tests, or to look into a problem. The ones marked *test runs only* exist only in a test run (`UNDERRAILWORKS_TEST=1`): otherwise the console doesn't know them and `works` doesn't list them.

| Command | What it does |
|---|---|
| `works.accept <name>` | in character creation, name the character and accept it as it is *(test runs only)* |
| `works.armorcheck` | the game's faction-armour conditions (CAU, Tchortist, not Gray Army) as they answer now, and for the player alone *(test runs only)* |
| `works.body <name>` | a character's footprint and size (debugging) |
| `works.crp` | the combat manager's state *(test runs only)* |
| `works.findtext <text>` | controls showing that text, with their parents' types and their middle on screen (pixels) *(test runs only)* |
| `works.memory <name>` | whom an NPC's AI has noticed (debugging) |
| `works.newgame` | on the main menu, character creation for a new game (default rules); works.accept <name> starts it *(test runs only)* |
| `works.online [info\|host <n>\|members\|friends\|self <text>\|leave]` | Steam / GOG play-together (testing) |
| `works.partyrule <name> <on\|off>` | hold one of the party rules on for Works, or let Works' hold go (Party.SetRule: TriggersCountMembers, Safeguards...) *(test runs only)* |
| `works.reactions` | NPC AI steps that look at the player, and how often they reacted to another party member *(test runs only)* |
| `works.saveconfig <hotkey> <key>` | binds one of the game's actions to a key and saves the game's settings (config.dat) with the game's own writer, as Accept in its options does *(test runs only)* |
| `works.screenof <name>` | the character's place on screen in pixels (its middle) *(test runs only)* |
| `works.screenofid <id start>` | a door's, container's or character's place on screen in pixels *(test runs only)* |
| `works.split` | the game's own split-stack popup (for comparing Ui.AskNumber) *(test runs only)* |
| `works.tooltip` | the tooltip showing now *(test runs only)* |
| `works.tradeaccept` | presses Trade in the open barter window, without the balance check *(test runs only)* |
| `works.tradebuy <item code> [stacks]` | in the open barter window, the merchant's item into its offer *(test runs only)* |
| `works.tradeoffer <item code> [stacks]` | your item into your offer *(test runs only)* |
| `works.uisize <Auto\|Classic\|Small\|Large\|Huge>` | sets the game's interface size as the Options screen does (saved, the interface laid out again) *(test runs only)* |
| `works.usables [radius]` | usable objects near the player: id, name, kind, tile *(test runs only)* |
