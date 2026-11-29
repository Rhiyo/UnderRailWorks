// UnderRailWorks: the old GameEvents names of events that now live in their area (Items.Using, Trade.Opened...).
// Each is the same hook as its new name, so handlers added through either one run together. For mods built before
// the move; new code uses the new names (the compiler warns on these).
using System;

namespace UnderRailWorks
{
    public static partial class GameEvents
    {
        [Obsolete("Moved: Items.Using")] public static Hook<Action<ItemUse>> ItemUsing { get { return global::UnderRailWorks.Items.Using; } }
        [Obsolete("Moved: Items.Used")] public static Hook<Action<ItemUse>> ItemUsed { get { return global::UnderRailWorks.Items.Used; } }
        [Obsolete("Moved: Crafting.Crafted")] public static Hook<Action<Crafted>> ItemCrafted { get { return global::UnderRailWorks.Crafting.Crafted; } }
        [Obsolete("Moved: Stealing.Stolen")] public static Hook<Action<Theft>> ItemStolen { get { return global::UnderRailWorks.Stealing.Stolen; } }
        [Obsolete("Moved: Stealing.Caught")] public static Hook<Action<Theft>> CaughtStealing { get { return global::UnderRailWorks.Stealing.Caught; } }
        [Obsolete("Moved: Trade.Opening")] public static Hook<Action<TradeStart>> TradeOpening { get { return global::UnderRailWorks.Trade.Opening; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: CharacterCreation.Accepted")] public static Hook<Action<NewCharacter>> CharacterCreated { get { return global::UnderRailWorks.CharacterCreation.Accepted; } }
        [Obsolete("Moved: Containers.Opening")] public static Hook<Action<ContainerOpen>> ContainerOpening { get { return global::UnderRailWorks.Containers.Opening; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: Items.Dropping")] public static Hook<Action<ItemDrop>> ItemDropping { get { return global::UnderRailWorks.Items.Dropping; } }
        [Obsolete("Moved: Containers.ItemTaking")] public static Hook<Action<ItemTake>> ItemTaking { get { return global::UnderRailWorks.Containers.ItemTaking; } }
        [Obsolete("Moved: Dialogs.Starting")] public static Hook<Action<DialogStart>> DialogStarting { get { return global::UnderRailWorks.Dialogs.Starting; } }
        [Obsolete("Moved: Equipment.Equipping")] public static Hook<Action<EquipAttempt>> Equipping { get { return global::UnderRailWorks.Equipment.Equipping; } }
        [Obsolete("Moved: Zones.CharacterLeaving")] public static Hook<Action<ZoneLeave>> CharacterLeavingZone { get { return global::UnderRailWorks.Zones.CharacterLeaving; } }
        [Obsolete("Moved: Combat.WeaponSwitching")] public static Hook<Action<WeaponSwitch>> WeaponSwitching { get { return global::UnderRailWorks.Combat.WeaponSwitching; } }
        [Obsolete("Moved: Crafting.Attempting")] public static Hook<Action<CraftAttempt>> Crafting { get { return global::UnderRailWorks.Crafting.Attempting; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: Progression.LevelUpAccepted")] public static Hook<Action<Character>> LevelUpAccepted { get { return global::UnderRailWorks.Progression.LevelUpAccepted; } }
        [Preview("built for DevTools so far")] [Obsolete("Moved: CharacterCreation.Opened")] public static Hook<Action<CharacterCreation>> CharacterCreationOpened { get { return global::UnderRailWorks.CharacterCreation.Opened; } }
        [Obsolete("Moved: Containers.Opened")] public static Hook<Action<Container, Character, bool>> ContainerOpened { get { return global::UnderRailWorks.Containers.Opened; } }
        [Obsolete("Moved: Containers.ItemTaken")] public static Hook<Action<Container, Item, Character>> ItemTaken { get { return global::UnderRailWorks.Containers.ItemTaken; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: Containers.ItemPut")] public static Hook<Action<Container, Item, Character>> ItemPut { get { return global::UnderRailWorks.Containers.ItemPut; } }
        [Obsolete("Moved: Loot.Generated")] public static Hook<Action<LootTarget>> LootGenerated { get { return global::UnderRailWorks.Loot.Generated; } }
        [Obsolete("Moved: Locks.Attempted")] public static Hook<Action<LockAttempt>> LockAttempted { get { return global::UnderRailWorks.Locks.Attempted; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: Combat.Dying")] public static Hook<Action<DeathAttempt>> Dying { get { return global::UnderRailWorks.Combat.Dying; } }
        [Obsolete("Moved: Equipment.Equipped")] public static Hook<Action<EquipChange>> Equipped { get { return global::UnderRailWorks.Equipment.Equipped; } }
        [Obsolete("Moved: Equipment.Unequipped")] public static Hook<Action<EquipChange>> Unequipped { get { return global::UnderRailWorks.Equipment.Unequipped; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: Notify.FeedLineAdded")] public static Hook<Action<FeedLine>> FeedLineAdded { get { return global::UnderRailWorks.Notify.FeedLineAdded; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: ItemMoves.Splitting")] public static Hook<Action<ItemSplit>> ItemSplitting { get { return global::UnderRailWorks.ItemMoves.Splitting; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: ItemMoves.Moving")] public static Hook<Action<ItemMove>> ItemMoving { get { return global::UnderRailWorks.ItemMoves.Moving; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: Monitors.Viewing")] public static Hook<Action<Character, WorldObject, bool>> MonitorViewing { get { return global::UnderRailWorks.Monitors.Viewing; } }
        [Obsolete("Moved: StatusEffects.Applying")] public static Hook<Action<StatusChange>> StatusApplying { get { return global::UnderRailWorks.StatusEffects.Applying; } }
        [Obsolete("Moved: StatusEffects.Applied")] public static Hook<Action<StatusChange>> StatusApplied { get { return global::UnderRailWorks.StatusEffects.Applied; } }
        [Obsolete("Moved: StatusEffects.Removed")] public static Hook<Action<StatusChange>> StatusRemoved { get { return global::UnderRailWorks.StatusEffects.Removed; } }
        [Obsolete("Moved: Progression.LeveledUp")] public static Hook<Action<int>> LeveledUp { get { return global::UnderRailWorks.Progression.LeveledUp; } }
        [Obsolete("Moved: Combat.Reloading")] public static Hook<Action<Reload>> Reloading { get { return global::UnderRailWorks.Combat.Reloading; } }
        [Obsolete("Moved: Combat.Reloaded")] public static Hook<Action<Reload>> Reloaded { get { return global::UnderRailWorks.Combat.Reloaded; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: Simulation.PlayerOrdering")] public static Hook<Action<PlayerOrder>> PlayerOrdering { get { return global::UnderRailWorks.Simulation.PlayerOrdering; } }
        [Obsolete("Moved: Dialogs.Started")] public static Hook<Action<string, Character>> DialogStarted { get { return global::UnderRailWorks.Dialogs.Started; } }
        [Obsolete("Moved: Dialogs.Ended")] public static Hook<Action<string>> DialogEnded { get { return global::UnderRailWorks.Dialogs.Ended; } }
        [Obsolete("Moved: Inventory.ItemAdded")] public static Hook<Action<Item>> ItemAdded { get { return global::UnderRailWorks.Inventory.ItemAdded; } }
        [Obsolete("Moved: Progression.ExperienceGained")] public static Hook<Action<int>> ExperienceGained { get { return global::UnderRailWorks.Progression.ExperienceGained; } }
        [Obsolete("Moved: Progression.CharacterExperienceGained")] public static Hook<Action<Character, int>> CharacterExperienceGained { get { return global::UnderRailWorks.Progression.CharacterExperienceGained; } }
        [Obsolete("Moved: Quests.Changed")] public static Hook<Action<string, QuestState>> QuestChanged { get { return global::UnderRailWorks.Quests.Changed; } }
        [Obsolete("Moved: Trade.Opened")] public static Hook<Action<Character>> TradeOpened { get { return global::UnderRailWorks.Trade.Opened; } }
        [Obsolete("Moved: CharacterCreation.Exporting")] public static Hook<Action<string>> CharacterExporting { get { return global::UnderRailWorks.CharacterCreation.Exporting; } }
        [Obsolete("Moved: CharacterCreation.Imported")] public static Hook<Action> CharacterImported { get { return global::UnderRailWorks.CharacterCreation.Imported; } }
        [Obsolete("Moved: Party.FollowerArrived")] public static Hook<Action<Character, Character>> FollowerArrived { get { return global::UnderRailWorks.Party.FollowerArrived; } }
        [Obsolete("Moved: Combat.CharacterDied")] public static Hook<Action<Character>> CharacterDied { get { return global::UnderRailWorks.Combat.CharacterDied; } }
        [Obsolete("Moved: Combat.CharacterDying")] public static Hook<Action<Character, Character>> CharacterDying { get { return global::UnderRailWorks.Combat.CharacterDying; } }
        [Obsolete("Moved: Combat.Started")] public static Hook<Action> CombatStarted { get { return global::UnderRailWorks.Combat.Started; } }
        [Obsolete("Moved: Combat.Ended")] public static Hook<Action> CombatEnded { get { return global::UnderRailWorks.Combat.Ended; } }
        [Preview("multiplayer: built for Co-op so far")] [Obsolete("Moved: Dialogs.LineShown")] public static Hook<Action<TalkLine>> ConversationLine { get { return global::UnderRailWorks.Dialogs.LineShown; } }
        [Obsolete("Moved: Traps.Disarming")] public static Hook<Action<TrapDisarm>> TrapDisarming { get { return global::UnderRailWorks.Traps.Disarming; } }
        [Obsolete("Moved: Traps.Disarmed")] public static Hook<Action<TrapDisarmResult>> TrapDisarmed { get { return global::UnderRailWorks.Traps.Disarmed; } }
        [Obsolete("Moved: Traps.Detected")] public static Hook<Action<TrapSpotted>> TrapDetected { get { return global::UnderRailWorks.Traps.Detected; } }
    }
}
