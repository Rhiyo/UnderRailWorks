# Example mods

Mods kept as code to learn from. Each uses only Works' public API (namespace `UnderRailWorks`, documented in
[docs/API.md](../docs/API.md)), except StableNames and GameText, which show the exception route of patching the game
by its stable names (GameCode). `./build.sh` builds them into `build/Mods`, for testing; they are not released. Copy
one from there into the game's `Mods` folder, or build it yourself as in [Your first
mod](https://rhiyo.github.io/UnderRailWorks/FirstMod/): the examples have no project file, so copy `MyMod.csproj`
from the template into the example's folder and set `<AssemblyName>` to its id (GameText and StableNames also need `<UseHarmony>true</UseHarmony>`). Each folder has a README with what it teaches and how to try
it.

## Start here

Simplest first.

| Example | What it shows | Main API |
|---|---|---|
| [HelloWorks](HelloWorks) | A log line, a zone event, a message, a console command | `WorksMod`, `GameEvents.ZoneLoaded`, `Notify`, `Commands.Add` |
| [HelloUI](HelloUI) | Settings from a class, a panel on the HUD | `ModConfig`, `Hud.Created`, `Ui.Panel`, `Keybinds.Add` |
| [HelloQuest](HelloQuest) | A quest and a conversation in code | `Quests.Add`, `Dialogs.Add`, `Condition`, `Outcome` |
| [TheStranger](TheStranger) | A new character in an existing map, with a quest | `World.Place`, `Dialogs.Add`, `Quests` |
| [CampfireCooking](CampfireCooking) | A content pack (JSON, no code): two recipes | `content/recipes.json` |
| [TheProspector](TheProspector) | A content pack: character, quest, dialog patch, item, store, loot | `content/prospector.json` |
| [Hunger](Hunger) | A survival rule: game time, food, status effects, a HUD meter | `GameEvents.GameTimeAdvanced`, `StatusEffects.Add`, `SaveData` |
| [Noisemaker](Noisemaker) | A new throwable item that sends NPCs to investigate | `Items.Add`, `Items.Landing`, `Stealth.MakeNoise`, `Sound` |
| [Minimap](Minimap) | A large HUD mod: the area, characters, markers, a large map | `Area.KindAt`, `World.Visible`, `Ui.Custom`, `Hud.AddPart` |

## Interface and HUD

| Example | What it shows | Main API |
|---|---|---|
| [StatusBoard](StatusBoard) | Health, status effects and turn info as text | `HudText`, `Character.StatusEffects`, `Combat` |
| [QuestTracker](QuestTracker) | Active quests on the HUD | `Quests.Active`, `Quests.JournalText`, `Hud.AddPart` |
| [Scanner](Scanner) | A readout of the creature under the mouse | `World.Hovered`, `Character.Resistances`, `HudText` |
| [ShotBreakdown](ShotBreakdown) | What range and darkness cost your shot, by the cursor | `Combat.ShotBreakdown`, `Ui.Custom`, `Input.Mouse` |
| [CollectorsChecklist](CollectorsChecklist) | Every oddity, studied or not | `Items.All`, `Progression.StudiedOddities`, `Ui.List` |
| [WorkbenchPlanner](WorkbenchPlanner) | Every known recipe and what it still needs | `Crafting.Plans`, `Ui.List` |
| [AfterActionReport](AfterActionReport) | A summary window after each fight | `Combat.AttackResolved`, `Combat.Ended`, `Ui.Window` |
| [SurveyPins](SurveyPins) | Notes pinned to the map, shown on the Minimap | `Markers`, `World.HoveredTile`, `Ui.Ask` |
| [HighlightToggle](HighlightToggle) | The Highlight key (Tab) as a toggle instead of held | `Highlight.Request`, `Keybinds.GameKey`, `Input.Pressed` |

## Items and trade

| Example | What it shows | Main API |
|---|---|---|
| [FairTrade](FairTrade) | Merchants' prices as two settings | `Prices.ModifyBuying`, `Prices.ModifySelling` |
| [FieldMedic](FieldMedic) | Uses a bandage or hypo after a fight | `Items.Use`, `Combat.Ended`, `Assets.Sound` |
| [PackMule](PackMule) | Junk marks in tooltips, offered in one click | `Items.Hovered`, `Items.EditTooltip`, `Trade.Offer` |
| [Loadouts](Loadouts) | Three gear sets per game | `Character.Equipment`, `UiRows`, `SaveData` |
| [VendorDirectory](VendorDirectory) | Every merchant in the zone, with a Trade button | `World.Characters`, `Trade.Open`, `UiRows` |
| [MerchantLedger](MerchantLedger) | Merchants' stock written down, searchable | `Trade.Opened`, `Merchant.Stock`, `Ui.TextBox` |
| [WatchfulEyes](WatchfulEyes) | Warns who would see a theft | `Containers.Opened`, `Container.Witnesses`, `Locks.ModifyAttempt` |

## Combat and AI

| Example | What it shows | Main API |
|---|---|---|
| [DifficultyDial](DifficultyDial) | Damage, hit chance, AP and detection as settings | `Combat.ModifyIncomingDamage`, `Combat.ModifyHitChance`, `Stealth.ModifyDetection` |
| [Gauntlet](Gauntlet) | Challenges chosen on the new-game screen | `NewGameOptions`, `SaveData.Of`, `Prices.ModifyBuying` |
| [Ambushes](Ambushes) | Creature packs waiting in places you've been | `GameEvents.ZoneLoaded`, `World.Spawn`, `Side.PlayerOnly` |
| [Grudges](Grudges) | Enemies who got away come back later | `Character.Blueprint`, `World.Spawn`, `Mods.Provide` |
| [ThePit](ThePit) | Waves of creatures for charons | `World.Place`, `World.Spawn`, `Combat.Died`, `HudText` |
| [BountyHunter](BountyHunter) | An ability, a status effect and a feat | `Abilities.Add`, `StatusEffects.Add`, `Feats.Add`, `Combat.Dying` |
| [Beastmaster](Beastmaster) | An ability that calls an ally | `Abilities.Add`, `World.Spawn` with `Side.Ally`, `Character.Follow` |
| [StealthLens](StealthLens) | Where enemies would notice you sneaking | `Stealth.Notice`, `Stealth.NoticesAt`, `TileMarks`, `Ui.Overlay` |

## Characters and progression

| Example | What it shows | Main API |
|---|---|---|
| [CharacterBuilder](CharacterBuilder) | Character-creation and level-up numbers as settings | `CharacterRules` |
| [Pacing](Pacing) | XP needed, XP earned, extra points per level | `Progression.ModifyXpNeeded`, `Progression.ModifyLevelPoints` |
| [Scavenger](Scavenger) | A new skill that adds salvage to loot | `CustomStats.AddSkill`, `Loot.Add`, `Stats.Modify` |
| [NeuralReallocation](NeuralReallocation) | A character who resets your skills or abilities | `Character.SetBaseSkill`, `Character.SetBaseAbility`, `Dialogs.Add` |
| [ContractBoard](ContractBoard) | Generated jobs as real quests | `Quests`, `Dialogs.Add`, `Text.Set`, `Variables.Global` |
| [HousePets](HousePets) | Pets for your house, from a game conversation | `Dialogs.Patch`, `PlayerHouse`, `World.Place`, `Ui.Ask` |
| [WordGetsAround](WordGetsAround) | Characters comment on what you've done | `Character.Say`, `World.Visible`, a static library API |

## World and drawing

| Example | What it shows | Main API |
|---|---|---|
| [Hologram](Hologram) | The player drawn as a hologram: a drawing "look" | `WorldDraw.DrawLayer`, `LayerKind` |
| [Lantern](Lantern) | The game's lighting replaced by its own | `Lights`, `WorldDraw.LayerColor`, `WorldDraw.PostProcess` |

## Mod-to-mod APIs

| Example | What it shows | Main API |
|---|---|---|
| [GameText](GameText) | An API mod: one Harmony patch offered to other mods as a hook | `Mods.Provide`, `Hook<T>` |
| [GameTextUser](GameTextUser) | Uses GameText without referencing its DLL | `Mods.Api<T>`, `mod.json` `requires`, `PostLoad` |

## Patching the game

| Example | What it shows | Main API |
|---|---|---|
| [StableNames](StableNames) | The exception route: a Harmony patch by stable name, for what the API doesn't have | `GameCode.Method`, `OnLoad(Harmony, Action<string>)` |
