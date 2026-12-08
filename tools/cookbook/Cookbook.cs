// The UnderRailWorks cookbook: short, complete examples, one per API area. This file is compiled by build.sh as a mod
// (never shipped), so every example here builds against the current API; tools/cookbook/cookbook.py turns the
// "#region" blocks into docs/Cookbook.md. Each region is a method of the mod below: call what you need from Load().
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using UnderRailWorks;

public sealed class CookbookConfig : ModConfig
{
    [Header("Cookbook")]
    [Label("Bonus damage (%)"), Range(0, 100), Increment(5)] public int Bonus = 10;
    [Label("Price factor"), Range(0.5f, 2f), Increment(0.1f)] public double Prices = 1.0;
    [Label("Greeting")] public bool Greet = true;
}

public sealed class Cookbook : WorksMod
{
    CookbookConfig config;

    public override void Load()
    {
        config = GetConfig<CookbookConfig>();
        // Test only: `cookbook` in the console runs every example and logs which threw.
        Commands.Add(this, "cookbook", "cookbook: run every example (test copy only)", args =>
        {
            var failed = new System.Collections.Generic.List<string>();
            foreach (var m in GetType().GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly)
                .Where(m => m.ReturnType == typeof(void) && m.GetParameters().Length == 0 && !m.Name.StartsWith("<")))
                try { m.Invoke(this, null); Log.Info("example ok: " + m.Name); }
                catch (Exception ex) { failed.Add(m.Name); Log.Info("example FAILED: " + m.Name + ": " + (ex.InnerException ?? ex).Message); }
            return failed.Count == 0 ? "all examples ran" : "failed: " + string.Join(", ", failed);
        });
    }

    #region Expansions: switch a feature on or off with the player's expansions
    void ExpansionsExample()
    {
        // Works in Load too. Has() takes names or the game's ids ("Expedition" / "xpbl", "Heavy Duty" / "xphw").
        if (Expansions.Expedition) Log.Info("Expedition is here: its parts of this mod are on");
        if (!Expansions.Has("Heavy Duty")) Log.Info("no Heavy Duty: leaving out what needs it");
        // Co-op can switch an expansion off for a session (on the main menu): follow it.
        GameEvents.ExpansionsChanged.Add(this, e => Log.Info("expansions in use now: " + string.Join(", ", Expansions.Active.Select(Expansions.Name).ToArray())));
        // A mod that can't do without one says so in mod.json instead: "expansions": ["Expedition"] (not loaded otherwise).
    }
    #endregion

    #region Logging: your mod's lines in UnderRailWorks.log, at a level
    void LoggingExample()
    {
        // Each line gets the time, the level and "mods: <your id>". UnderRailWorks.ini's Log= sets the most detailed
        // level written (info by default); errors are always written. Players send this file with bug reports.
        Log.Info("started");                                 // what happened
        Log.Warn("no save data yet, using defaults");        // went wrong, carrying on
        Log.Error("couldn't read my file");                  // failed
        if (Log.IsDebug) Log.Debug("zone " + World.ZoneId + ", " + World.Characters.Count() + " characters");     // details, built only when written
        // Low level: any level and source, and every line as it's written (on the game's thread, once a frame).
        WorksLog.Written.Add(this, line => { if (line.Level == LogLevel.Error && line.Source != "mods: " + Id) Notify.Log("error in the log: " + line.Source); });
    }
    #endregion

    #region Settings: a ModConfig class becomes the mod's page in Options -> Works and its settings file (UnderRailWorks/config/<id>.ini)
    void SettingsExample()
    {
        var c = GetConfig<CookbookConfig>();          // fields: bool -> tick box, enum -> dropdown, int/double -> slider
        c.Changed.Add(this, e => Log.Info("bonus is now " + c.Bonus));
    }
    #endregion

    #region Settings page: rows of the mod's own (SettingsPage), when a ModConfig class can't say it
    void SettingsPageExample()
    {
        // build runs each time Options opens; keyed rows show and save the mod's settings file (Settings.Get reads it).
        SettingsPage.Add(this, page =>
        {
            page.Heading("Markers");
            page.Toggle("marks", "Show markers", true);
            page.Slider("size", "Marker size", 1, 10, 1, 4);
            page.When("size", enabled: () => page.Get("marks") == "1", shown: null);     // greyed while the box is off
            page.TextField("label", "Marker label", "X");
            // A row with an element of the mod's own: Ui.Custom with a click gets each left press on it.
            page.Row("Colour", Ui.Custom(Ui.S(120), Ui.LineHeight + 6, cv => cv.Fill(cv.Bounds, Color.Orange), at => Log.Info("clicked at " + at)));
            page.Section("Advanced", more => more.Toggle("debug", "Log every marker", false));     // folds open on a click
        }, accepted: () => Log.Info("markers: " + Settings.Get("marks") + ", size " + Settings.Get("size")));
    }
    #endregion

    #region Equipment slots: a slot type of the mod's own, and a slot element the mod places itself
    void EquipmentSlotsExample()
    {
        // What fits (here: anything but money). An item in it is worn: its bonuses count, Equipped/Unequipped fire,
        // Equipment.Worn has it. Saves keep it in the bag for the stock game; Works puts it back in the slot on load.
        var charm = EquipmentSlots.Add(this, "charm", "Charm", item => item.Kind != ItemKind.Currency);
        // Where it shows is up to the mod: here, the inventory window's top-left corner whenever the window opens.
        Windows.Opened.Add(this, e =>
        {
            var w = e.Window;
            if (w.Kind == Window.Inventory && World.Player != null) Ui.Add(w.Element, Ui.ItemSlot(charm, World.Player), 16, w.TitleHeight + 8);
        });
        // From code: charm.Put(player, item) (from the bag), charm.Take(player) (into the bag), charm.Get(player).
    }
    #endregion

    #region Keys: registered keys appear in Options -> Controls, are checked against the game's, and skip typing
    void Keys_()
    {
        var key = Keybinds.Add(this, "hello", "Say hello", Keys.F11);
        GameEvents.Update.Add(this, e => { if (key.Pressed) Notify.OverPlayer(T("hello")); });
    }
    #endregion

    #region Per-save data: plain values (strings, numbers, bools, lists, dictionaries) kept with each save
    void PerSave()
    {
        Combat.Died.Add(this, e =>
        {
            if (!e.Character.IsHostile) return;
            SaveData.Set("kills", SaveData.Get<double>("kills") + 1);
        });
    }
    #endregion

    #region Events: react to the game (all handlers are isolated: one failing doesn't stop the others)
    void Events()
    {
        // The game as a whole is in GameEvents: a new game, a load, zones, saving, each update.
        GameEvents.GameLoaded.Add(this, e => Log.Info("loaded, zone " + World.ZoneId));
        GameEvents.GameStarted.Add(this, e => Log.Info("another game: reset per-game state"));     // new game or load
        GameEvents.ZoneLoaded.Add(this, e => { if (e.FirstVisit) Notify.Log("New place: " + e.Zone); });
        // Everything else is in its area's class: Items.Used, Trade.Opened, Combat.Started, Dialogs.Started...
        Items.Used.Add(this, use => { if (use.Character.IsPlayer) Log.Info("used " + use.Item.Name); });
        Combat.Started.Add(this, e => Log.Info("a fight started"));
        Combat.ModifyIncomingDamage.Add(this, d => { if (!d.Target.IsPlayer) d.Scale(1 + config.Bonus / 100f); });
        // The attacker and the weapon: +20% for the player's pistols (an NPC's weapon may have no item code: match by
        // name or kind).
        Combat.ModifyIncomingDamage.Add(this, d => { if (d.Attacker != null && d.Attacker.IsPlayer && d.Weapon != null && d.Weapon.Name.Contains("Pistol")) d.Scale(1.2f); });
    }
    #endregion

    #region Refusing things: cancellable events (trade, containers, dialogs, crafting, equipping, leaving a zone)
    void Refuse()
    {
        Equipment.Equipping.Add(this, e => { if (e.Item.Kind == ItemKind.Armor && e.Character.Ability("Strength") < 4) { e.Cancel(); Notify.OverPlayer("Too heavy"); } });
        Zones.Leaving.Add(this, e => { if (e.IsPlayer && Combat.InCombat) e.Cancel(); });
    }
    #endregion

    #region Items: edit the game's items, define new ones, sell them, drop them
    void ItemsExample()
    {
        Items.EditDefinition(this, "consumables\\medicine\\bandage", d => d.Value *= 2);
        var path = Items.Add(this, "stim", "consumables\\medicine\\healthhypo", d => { d.Name = "Field Stim"; d.Value = 300; });
        Stores.AddRestock(this, "bigbret", path, 2);
        Loot.Add(this, r => r.Character != null && r.Character.Blueprint == "creatures\\rathound", path, 0.1, 1);
        Items.EditTooltip(this, tip => { if (tip.Item.Uses.Contains("Food")) tip.AddLine("Tasty."); });
    }
    #endregion

    #region Crafting: a recipe in the game's crafting window (known per save)
    void Recipes()
    {
        var r = Crafting.AddRecipe(this, "kit", "Field Kit", "Medicine", "consumables\\medicine\\healthhypo",
            RecipeSlot.Item("Bandages", "med.bandage", 10, 2), RecipeSlot.Item("Flare", "flare"));
        r.KnownByDefault = false;
        Quests.Changed.Add(this, e => { if (e.State == QuestState.Completed) r.Learn(); });
        // Or the mod's code makes the result: here a health hypo of its own that remembers who made it.
        Crafting.AddRecipe(this, "tonic", "Strong Tonic", "Medicine", c =>
        {
            var item = Items.Create("consumables\\medicine\\healthhypo");
            item.MakeUnique();
            item.Definition.Name = "Strong Tonic";
            item.Definition.Code = "cookbook.strongtonic";     // its own code, or it stacks with stock hypos
            item.SetValue(this, "crafter", c.Crafter == null ? "" : c.Crafter.Name);
            return item;
        }, RecipeSlot.Item("Bandages", "med.bandage", 20, 3));
    }
    #endregion

    #region Dialogs: patch one of the game's conversations (an option by text, or any line and option directly)
    void DialogPatchExample()
    {
        Dialogs.Patch(this, "characters\\bigbret1", p =>
        {
            // Intent-level: an option on a stock line, leading to a line of the mod's own. The line is picked by the GUID
            // in its node name (works.dialog characters\bigbret1 shows it), which survives rewording and other languages.
            p.AddOption("02cebdc9-6435-403b-9b92-5665ba71e8f6", "Heard anything odd lately?", "odd");
            // Fragile fallback: the line's text (logged as such; breaks when the game rewords it):
            //   p.AddOption("passed all the tests", "Heard anything odd lately?", "odd");
            p.Line("odd", "Nothing worth your coin.").Option("Fair enough.", "@");
            // Low-level: the loaded lines and options themselves (this opening's copy only, never saved).
            foreach (var line in p.StockLines.Where(l => l.Text.Contains("Bret")))
            {
                var options = line.Options;
                if (options.Count > 1) options[options.Count - 1].Index = 0;                  // the last option first
                foreach (var o in options.Where(o => o.Text.Contains("discount"))) o.HideWhen(Condition.Flag("bret_angry"));
            }
        });
    }
    #endregion

    #region Status effects and feats: with the game's own stat bonuses (never in the game's save files)
    void StatusAndFeats()
    {
        var focus = StatusEffects.Add(this, "focus", "Focused", "+10 Guns.", "Status.PsiBoost", StatBonus.Skill("Guns", 10));
        var feat = Feats.Add(this, "steady", "Steady Hands", "+5 Guns, +5 Dodge.", new FeatRequirements { Level = 3 }, null,
            new[] { StatBonus.Skill("Guns", 5), StatBonus.Dodge(5) });
        Combat.Started.Add(this, e => { if (World.Player.HasFeat(feat.Key)) focus.Apply(World.Player, 3); });
    }
    #endregion

    #region Abilities: an icon on the mod's ability bar, AP cost, cooldown, a target under the mouse
    void Ability()
    {
        var shove = Abilities.Add(this, "shove", "Shove", "8 damage to the target.", "art/shove.png", apCost: 15, cooldown: 2,
            target: AbilityTarget.Character, key: Keys.F11);
        shove.Range = 1;
        shove.Used.Add(this, u => Combat.Damage(u.Target, 8, "Mechanical", u.User));
    }
    #endregion

    #region Characters: spawn, allies, following, moving
    void CharactersExample()
    {
        var p = World.Player.Position;
        var tile = World.FreeTilesNear((int)p.X, (int)p.Y, 3).FirstOrDefault();
        var dog = World.Spawn("creatures\\dog", tile.X, tile.Y, Side.Ally);     // fights the player's enemies
        if (dog != null) dog.Follow(World.Player, 2);
        // World.Spawn(..., Side.PlayerOnly): fights the player only (the station's guards stay out of it).
        // c.MoveTo(x, y) walks, c.TeleportTo(x, y) places; World.Despawn(c) removes a spawn.
    }
    #endregion

    #region AI: who NPCs target, what they do, whether they flee
    void AiExample()
    {
        Ai.ChooseTarget.Add(this, c => c.Npc.Name.Contains("Rathound") ? World.Player : null);
        Ai.Acting.Add(this, a => { if (a.Action == "Throw" && !Combat.InCombat) a.Cancel(); });
        Ai.ShouldFlee.Add(this, f => f.Npc.Health < f.Npc.MaxHealth * 0.2f ? (bool?)true : null);
    }
    #endregion

    #region Noises: send NPCs to look at a spot (a distraction), as the game's enemies check where they half-saw you
    void NoiseExample()
    {
        // Intent-level: everyone within 10 tiles of a spot in the player's area who follows up noises goes to look.
        var spot = World.HoveredTile;
        if (spot != null) foreach (var c in Stealth.MakeNoise(spot.Value, 10)) Log.Info(c.Name + " goes to look");
        // Low-level: one NPC, with your own rules for who hears it.
        var guard = World.Characters.FirstOrDefault(c => c.IsHostile && Ai.CanInvestigate(c));
        if (guard != null && Ai.Investigate(guard, new Point(40, 22))) Log.Info(guard.Name + " heads to " + Ai.InvestigatingAt(guard));
        // Where a thrown item is aimed: ItemUse.Tile in Items.Using (a grenade, a flare, or a mod's item copied from one).
        Items.Using.Add(this, u => { if (u.Item.Code == "flare" && u.Tile != null) Log.Info("a flare thrown at " + u.Tile.Value); });
        // Where it lands, after the throw and the flight: Items.Landing (so far the flare's throw). Cancel replaces the
        // flare's own landing (its burning flare and light) with yours.
        Items.Landing.Add(this, u => { if (u.Item.Code == "flare" && u.Tile != null) { u.Cancel(); Stealth.MakeNoise(u.Tile.Value, 6); } });
    }
    #endregion

    #region Objects and effects: a prop put on the map for a while, the game's sparks and explosions played at a spot
    void ObjectsAndEffectsExample()
    {
        var spot = World.HoveredTile;
        if (spot == null) return;
        // Intent-level: a prop in the middle of a tile, blocking nothing (walked over, seen and shot through), on top
        // of whatever is there. Never saved; gone with the zone, or when you Remove it.
        var charge = World.SpawnObject("objects\\explosives\\tnt-active", spot.Value);
        // Intent-level: one run of an effect's animation in the middle of a tile (VisualEffects.Names lists them).
        VisualEffects.PlayAt("empblast", spot.Value);
        // Low-level: any area of the current zone, an exact map position (here a little above the floor), the
        // blueprint's own blocking kept; the effect looped for 2 seconds.
        var area = World.Player.Area;
        var bucket = World.SpawnObject("objects\\items\\bucket", area, new Vector3(spot.Value.X + 0.2f, spot.Value.Y + 0.2f, 0), true);
        VisualEffects.Play("electricity", area, new Vector3(spot.Value.X + 0.5f, spot.Value.Y + 0.5f, 0.2f), 0, 2);
        // Gone with a zap: the game's short-circuit sound and electricity where it was.
        if (charge != null && charge.Remove()) { Sound.Play("ShortCircuited"); VisualEffects.PlayAt("electricitycreep", spot.Value); }
        if (bucket != null) bucket.Remove();
    }
    #endregion

    #region UI: windows, lists, sliders, tooltips, HUD parts that layout mods can move
    void UiExample()
    {
        var win = Ui.Window(this, "notes", "Notes", 320, 260);
        var list = Ui.List(300, 160, 20);
        list.Items = new[] { "First", "Second" }.ToList();
        list.Selected.Add(this, e => Log.Info("picked " + e.Selection));
        Ui.Add(win, list.View, 10, win.Top + 4);
        Ui.Draggable(win).Moved.Add(this, m => Log.Info("notes window moved to " + m.To));     // dragged by its title bar
        var slider = Ui.Slider(200, 0, 100, 50);
        Ui.Tooltip(slider.View, "How much.");
        Ui.Add(win, slider.View, 10, win.Top + 190);
        Hud.WhenReady(this, root =>     // now if the HUD is there, and on every rebuild (Hud.Created: rebuilds only)
        {
            var badge = Ui.Custom(80, 20, c => c.Text("Hi!", c.Bounds.X + 4, c.Bounds.Y + 2, Color.White));
            Hud.AddPart(this, "badge", "Badge", badge, HudAnchor.TopRight, 10, 120);
        });
        var readout = HudText.Add(this, "readout", "Readout", HudAnchor.TopRight, 10, 150);     // lines of text; survives HUD rebuilds
        GameEvents.Update.Add(this, e => { var p = World.Player; readout.Show(p == null ? null : new HudLines().Add("HP " + (int)p.Health).Add(Text.Count(3, "turn"), Color.Orange)); });
    }
    #endregion

    #region Drawing in the world: tile marks on the floor, tints on characters, labels at map positions. These combine with every other mod's (and Wall Vision's keyhole); the layer-by-layer hooks are for Wall Vision-style effects (docs/Drawing.md)
    TileMarks range;
    void DrawingExample()
    {
        // Tiles within 3 of the player, marked; Replace swaps the whole set (call it when the range changes).
        range = new TileMarks(this);
        GameEvents.Update.Add(this, e =>
        {
            var p = World.Player;
            if (p == null) { range.Clear(); return; }
            int px = (int)Math.Floor(p.Position.X), py = (int)Math.Floor(p.Position.Y);
            range.Replace(Enumerable.Range(-3, 7).SelectMany(dx => Enumerable.Range(-3, 7).Select(dy => new Point(px + dx, py + dy))), Color.SkyBlue * 0.5f);
        });
        // Hostile characters tinted red; colours are premultiplied, so a fade is colour * alpha.
        WorldDraw.LayerColor.Add(this, e =>
        {
            var c = e.Layer.Entity.Character;
            if (c != null && c.IsHostile) e.Color = new Color(e.Color.R, (byte)(e.Color.G * 0.6f), (byte)(e.Color.B * 0.6f), e.Color.A);
        });
        // The player's light: a warm glow on them alone (every thing's light passes through Lights.Modify each frame).
        Lights.Modify.Add(this, light =>
        {
            if (light.InSight && light.Object.Character != null && light.Object.Character.IsPlayer) light.Color = new Color(255, 230, 190);
        });
        // A decal on the floor under the player, drawn in the tile's extras step (so it lies under what stands on it).
        WorldDraw.TileExtrasDrawn.Add(this, e =>
        {
            var p = World.Player;
            if (p != null && e.Tile.Location == new Point((int)Math.Floor(p.Position.X), (int)Math.Floor(p.Position.Y)))
                TileMarks.Draw(e.View, e.Context, e.Tile.Location, Color.Gold * 0.4f, TileMarkStyle.Outline);
        });
        // Text at a map position, over the world (Ui.Overlay draws above it each frame).
        Ui.Overlay(canvas =>
        {
            var p = World.Player; var at = p == null ? null : World.ToScreen(p.Position);
            if (at != null) canvas.Text("here", (int)at.Value.X, (int)at.Value.Y, Color.White);
        });
    }
    #endregion

    #region Map markers: places on the Minimap (per save)
    void MarkersExample()
    {
        Markers.Add(this, "cache", World.ZoneId, null, 20, 14, "Hidden cache", Color.Gold);
        // Markers.Remove(this, "cache") when found.
    }
    #endregion

    #region Console commands: typed in the game's console (`), also callable with Commands.Execute
    void ConsoleExample()
    {
        Commands.Add(this, "kills", "kills: hostiles killed in this game", args => "kills: " + SaveData.Get<double>("kills"));
        // Every line before it runs (typed or Commands.Execute): refuse one, or run another line instead.
        Commands.Running.Add(this, line =>
        {
            if (line.Line.StartsWith("playerGiveXp", StringComparison.OrdinalIgnoreCase) && Hud.Exists) line.Cancel();
            else if (line.Line == "k") line.Line = "kills";
        });
    }
    #endregion

    #region Named scripts: code the game's data runs by name (script jobs in dialogs, triggers and usable objects, item uses)
    void NamedScriptExample()
    {
        // Data that names "cookbook.reward" (a campaign's dialog, an item's use) runs this; start the name with your mod's id.
        Scripts.Add(this, "cookbook.reward", call =>
        {
            var who = call.Subject;     // the target, else the initiator
            if (who != null && who.IsPlayer) Notify.Log("Reward: " + call.Int("xp", 100) + " XP");
        });
    }
    #endregion

    #region Files, icons and translations: one game data file from the mod's folder, an icon cut from a texture, another mod translated
    void FilesExample()
    {
        // One file laid over the game's data (as if it sat in Mods/<mod>/data/); add it in Load, before the game reads it.
        DataOverlay.Add(this, "rules/items/works/mytool.item", "items/mytool.item");
        // An icon from part of a texture (here one of the game's, as it draws it now), shown for an item code.
        var atlas = Assets.Game("Icons\\armors");
        if (atlas != null) Icons.SetItemIconName(this, "myArmor", Icons.Add(this, "myArmor", atlas, new Rectangle(0, 0, 33, 33)));
        // Another mod's texts in a language it doesn't ship (no code needed: i18n/<mod id>/<language>.json does the same).
        Translations.AddFor(this, "SomeMod", "srpski", "translations/somemod-srpski.json");
    }
    #endregion

    #region Character rules: points at creation and per level, the ability range at creation
    void RulesExample()
    {
        CharacterRules.AbilityPointsAtCreation = 7;     // the game: 5
        CharacterRules.AbilityMaxAtCreation = 12;       // the game: 10
        CharacterRules.SkillPointsPerLevel = 45;        // the game: 40
    }
    #endregion

    #region Stat formulas: bonuses during the game's stat rebuild, skill weights, the game's feats
    void StatFormulas()
    {
        Stats.Modify.Add(this, r => { if (r.Character.IsPlayer && r.Character.Ability("Strength") >= 8) r.Add(StatBonus.CarryCapacity(25)); });
        // A bonus while a marked item is worn (the game rebuilds stats on every equip and unequip, so this follows the
        // gear). The mark is kept in the item itself (Item.SetValue: saved with it, the stock game ignores it).
        Stats.Modify.Add(this, r => { if (r.Character.Equipment.All.Values.Any(i => i.GetValue(this, "blessed") as bool? == true)) r.Add(StatBonus.Skill("Stealth", 5)); });
        Skills.SetAbilities(this, "Throwing", new System.Collections.Generic.Dictionary<string, float> { { "Dexterity", 1f }, { "Strength", 0.5f } });
        Feats.AddBonuses(this, "nimble", StatBonus.Skill("Stealth", 5));
        Feats.SetRequirements(this, "nimble", new FeatRequirements { Level = 4, Abilities = { ["Agility"] = 8 } });
    }
    #endregion

    #region New abilities and skills: an "Other" tab on the character screen, points from the game's counters
    void NewStats()
    {
        var luck = CustomStats.AddBaseAbility(this, "luck", "Luck", "Fortune favours you.");
        var survival = CustomStats.AddSkill(this, "survival", "Survival", "Foraging and tracking.",
            new System.Collections.Generic.Dictionary<string, float> { { "Constitution", 1f }, { luck.Id, 0.5f } });
        Stats.Modify.Add(this, r => { if (r.Character.IsPlayer) r.Add(StatBonus.Health(survival.Value / 5)); });
    }
    #endregion

    #region Exported characters: data that travels with an export into a new game
    void Exports()
    {
        CharacterCreation.Exporting.Add(this, e => CharacterData.Set("title", "the Hunter"));
        CharacterCreation.Imported.Add(this, e => Notify.OverPlayer("Welcome back, " + CharacterData.Get<string>("title")));
    }
    #endregion

    #region Traps: change a disarm attempt's difficulty or stop it, see how it went, adjust detection
    void TrapsExample()
    {
        Traps.Disarming.Add(this, d => { if (d.Character.IsPlayer) d.Difficulty -= 5; });     // this attempt only
        Traps.DisarmAttempted.Add(this, r => { if (r.Outcome == DisarmOutcome.Recovered) Notify.OverPlayer("Got it back"); });
        Traps.ModifyDetection.Add(this, t => { if (t.Character.IsPlayer) t.Score += 10; });
    }
    #endregion

    #region Sounds: a looping sound you control (pause, volume, stop), following one of the game's volume sliders
    SoundHandle hum;
    void Sounds()
    {
        hum = Sound.Start(this, "AcidBlob", 0.6f, loop: true, kind: SoundKind.Ambient);     // null: unknown id
        Combat.Started.Add(this, e => { if (hum != null) hum.Pause(); });
        Combat.Ended.Add(this, e => { if (hum != null) { hum.Resume(); hum.Volume = 0.3f; } });
        // Stopped by Works if the mod is reloaded or switched off; hum.Stop() to stop it yourself.
    }
    #endregion

    #region Content packs: a section, a trigger event and a condition of your own for data mods
    void PackVocabulary()
    {
        // A mod's names for packs are "<mod id>.<name>" (Works' own and other mods' can never meet them).
        // In a pack: "MyMod.bounties": [ { "id": "rat", "reward": 50, "if": { "level": 3 } } ]
        ContentPack.AddSection(this, Id + ".bounties", s => s.Each("bounty", b =>
        {
            var when = b.Has("if") ? ContentPack.ParseCondition(b.Raw("if"), s.Where + ", bounty " + b.Text("id")) : null;
            Log.Info("bounty " + b.Text("id") + " for " + b.Int("reward") + (when != null && !when.Holds() ? " (not yet)" : ""));
        }));
        // In a pack: { "on": "MyMod.lockOpened", "do": [ { "xp": 10 } ] }
        ContentPack.AddTrigger(this, Id + ".lockOpened", t => Locks.Attempted.Add(t.Mod, a => { if (a.Success) t.Fire(); }));
        foreach (var effect in ContentPack.ParseEffects("[ { \"giveMoney\": 5 }, { \"log\": \"Found 5 charons.\" } ]", "my code")) effect.Apply();
    }
    #endregion

    #region Other mods: offer an API, call another's (optional dependencies stay optional)
    public interface IGreeter { string Greet(string name); }
    sealed class Greeter : IGreeter { public string Greet(string name) { return "Hello, " + name; } }
    void CrossMod()
    {
        Mods.Provide(this, new Greeter());
        var other = Mods.Api<IGreeter>("SomeOtherMod");
        if (other != null) Log.Info(other.Greet("asd"));
    }
    #endregion
}

#region Settings that depend on others: greyed out or hidden by another setting (this mod's or another mod's) or by whether a mod is loaded, and OnEdit changing settings while the player edits (live on the Options page, saved with Accept)
public enum Glow { Off, Soft, Custom }
public sealed class LightsConfig : ModConfig
{
    [Header("Lights")]
    [Label("Lights on")] public bool Lights = true;
    [Label("Brightness"), Range(0, 100), EnabledIf("Lights")] public int Brightness = 60;     // greyed while Lights is off
    [Label("Glow")] public Glow Glow = Glow.Soft;
    [Label("Glow size"), Range(1, 20), ShowIf("Glow", "Custom")] public int GlowSize = 4;     // only shown for Custom
    [Label("Show lights on the minimap"), ShowIfMod("Minimap")] public bool OnMinimap = true;     // only if Minimap is loaded
    [Label("Outline lit characters"), EnabledIf("WallVision:ShowCovered")] public bool Outline;  // another mod's setting

    // Switching the lights on brings the brightness up if it was at 0; another mod's settings can be set the same way.
    public override void OnEdit(string field, SettingsEdit edit)
    {
        if (field == "Lights" && edit.On("Lights") && edit.Get("Brightness") == "0") edit.Set("Brightness", 60);
    }
}
#endregion
