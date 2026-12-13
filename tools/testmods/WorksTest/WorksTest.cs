using System;
// Test-only mod (not shipped): keys that set up game state for testing Works in game.
//   F10: give the player 20 charons (Inventory.AddMoney). F11: 5000 XP. U: trade with the test merchant. J: talk to the prospector (content pack test). F12: the stranger turns hostile. F4: hide the portrait,
//   open the notes. F6: list status effect codes and apply one. Logs every Works event.
using System.Linq;
using Microsoft.Xna.Framework.Input;
using UnderRailWorks;

[assembly: System.Reflection.AssemblyVersion("1.0.0")]

public sealed partial class WorksTest : WorksMod
{
    UiElement giftButton;     // the HUD's Test gift button (Hud.WhenReady, below)
    readonly System.Collections.Generic.HashSet<string> refusalsLogged = new System.Collections.Generic.HashSet<string>();
    Character clone;
    double menuPoll;
    UiWindow dragWindow;
    UiElement staleTip;     // wt.staletip
    string Clone(string path)
    {
        {
            var at = World.Player.Position;
            var t = World.FreeTilesNear((int)at.X, (int)at.Y, 3).FirstOrDefault(p => p.X != (int)at.X || p.Y != (int)at.Y);
            clone = World.SpawnFromCharacterFile(path, t.X, t.Y);
            if (clone == null) return "spawn failed";
            clone.Name = "Clone"; clone.Health = clone.MaxHealth / 3;
            Log.Info("clone at " + clone.Position + " sheet " + clone.HasPlayerSheet + " hp " + clone.Health + "/" + clone.MaxHealth + " player " + clone.IsPlayer);
            return "clone";
        }
    }
    UiTextBox box;
    int detections, instants, suspicions;
    bool failNow;
    string stimPath;
    bool musicOn;
    ModStatus glow;
    AreaTrigger trigger;
    ModFeat grit;
    bool aiHold, block, aiFlee;
    static int updates;
    Character pet; double petLog, autoWait, autoPoll;
    int startX, startY;
    bool statsOn;
    ModBaseAbility luck; ModSkill survival;
    readonly System.Collections.Generic.Queue<string> autorun = new System.Collections.Generic.Queue<string>();
    int aiLogs;
    TimeSpan gameTime;
    bool blockUse;
    public override void PostLoad()
    {
        Log.Info("cross-mod call: " + Mods.Call("WorksTest", "Echo", "hi") + ", typed: " + Mods.Api<TestApi>("WorksTest").Echo("there"));
        // Mods.Call widens numbers (an int for a double parameter); a hook emptied twice (the runtime's shared empty array).
        Action<GameUpdate> probe = u => { };
        for (int round = 0; round < 2; round++) { GameEvents.Update.Add(this, probe); GameEvents.Update.Remove(probe); }
        Log.Info("cross-mod call widened: " + Mods.Call("WorksTest", "Half", 5) + ", hook emptied twice: ok");
        // A hook of a mod's own (an API mod's events): its handlers run when it runs it; nobody else may run it, nor Works' hooks.
        var mine = new Hook<Action<int>>(this, "WorksTest.Ping"); int got = 0;
        mine.Add(this, n => got += n); mine.Run(this, h => h(2)); bool first = mine.RunUntil(this, h => { h(1); return true; });
        GameEvents.Update.Run(this, h => h(null));
        Log.Info("mod hook: ran " + got + ", until " + first + "; Works' hook run by a mod: refused (logged)");
        Commands.Add(this, "wt.text", "wt.text: the main menu's version text, through the game's lookup", a => { var t = Text.Get("ui/MainMenu_Version"); Log.Info("game text: " + t); return t; });
        // The same API through interfaces of our own (no reference to the providing mod): one that fits, one that doesn't.
        var view = Mods.Api<IEchoView>("WorksTest");
        string heard = null; if (view != null) { view.Heard += x => heard = x; view.Loud = true; }
        Log.Info("cross-mod view: " + (view == null ? "null" : view.Echo("view") + ", " + view.Twice(21) + ", " + view.Mood(ViewMood.Happy) + ", loud " + view.Loud + ", heard " + heard)
            + "; wrong view: " + (Mods.Api<IWrongView>("WorksTest") == null ? "null" : "made"));
        // Co-op's API without referencing its DLL: an option on the Host window, and a message both ways.
        Mods.Call("Coop", "AddHostChoice", this, "testchoice", "WorksTest: a test choice", new[] { "One", "Two" }, 1);
        Action<string, string[]> ping = (from, words) => { Log.Info("coop message from " + (from ?? "the host") + ": " + string.Join(" ", words)); if (from != null) Mods.Call("Coop", "SendTo", from, this, "pong", new object[] { "back" }); };
        Mods.Call("Coop", "Handle", this, "ping", ping);
        Mods.Call("Coop", "Handle", this, "pong", ping);
        // A single-player mod's way: "the player" in handlers. In co-op it should be whoever acted.
        Inventory.ItemAdded.Add(this, e => Log.Info("unaware: " + World.Player.Name + " got " + e.Item));
        Containers.Opening.Add(this, e =>
        {
            Log.Info("unaware: " + World.Player.Name + " opens " + e.Container.Name);
            if (Variables.Global.Get<bool>("wt_askbox")) Ui.Confirm(this, "A test", "Search the " + e.Container.Name + "?", () => Log.Info("unaware: " + World.Player.Name + " said yes"), "Yes", "No", () => Log.Info("unaware: " + World.Player.Name + " said no"));
        });
        Progression.XpGained.Add(this, e => Log.Info("unaware: " + World.Player.Name + " gained " + e.Amount + " XP"));
        Commands.Add(this, "wt.coopfree", "wt.coopfree: Co-op's travel-together rule off (a mod replacing it)", a => { var rules = Mods.Api<ICoopRules>("Coop"); rules.TravelTogether = false; return "travel together: " + rules.TravelTogether; });
        var gift = Keybinds.Add(this, "gift", "Test gift", Microsoft.Xna.Framework.Input.Keys.U);
        GameEvents.Update.Add(this, e =>
        {
            if (!gift.Pressed) return;
            var ok = World.Player.Inventory.Add("currency\\StygianCoin", 7);
            var w = Ui.Window(this, "gift", "Gift", Ui.S(300), Ui.S(120));
            Log.Info("unaware key: " + World.Player.Name + " pressed the gift key: coins " + ok + ", window " + (w != null));
        });
        Progression.LeveledUp.Add(this, e => Log.Info("unaware: " + World.Player.Name + " reached level " + e.Level));
        // A copy's refusals (Simulation.Refused), each kind once per mod: "refused: World.Travel for WorksTest".
        Simulation.Refused.Add(this, e => { if (refusalsLogged.Add(e.What + "|" + e.Mod)) Log.Info("refused: " + e.What + " for " + (e.Mod ?? "the game")); });
        // A popup for one player (co-op: shown on that player's machine, the answer's callback run on the host as them).
        Commands.Add(this, "wt.askas", "wt.askas <name>: Ui.Confirm inside Party.As for that character; the answer is logged with World.Player's name", a =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == a[0]) ?? (World.Player != null && World.Player.Name == a[0] ? World.Player : null);
            if (c == null) return "none";
            bool shown = false;
            Party.As(c, () => shown = Ui.Confirm(this, "A test", "Share the rations, " + World.Player.Name + "?", () => Log.Info("unaware: " + World.Player.Name + " said yes"), "Yes", "No", () => Log.Info("unaware: " + World.Player.Name + " said no")));
            Log.Info("askas " + c.Name + ": " + shown);
            return "askas: " + shown;
        });
        Commands.Add(this, "wt.clickgift", "wt.clickgift: Ui.Click on the HUD's Test gift button (as a click on it)", a => { var r = "click gift: " + Ui.Click(giftButton) + ", shown " + Ui.IsShown(giftButton); Log.Info(r); return r; });
        Commands.Add(this, "wt.load", "wt.load <save>: load that save", a => "load: " + SaveGames.Load(a[0]));
        Commands.Add(this, "wt.save", "wt.save <name>: save the game into that folder now", a => { Log.Info("save " + a[0] + ": can save " + SaveGames.CanSave + ", in combat " + Combat.InCombat); return "saved: " + SaveGames.SaveNow(a[0]); });
        Commands.Add(this, "wt.throw", "wt.throw <name> <x> <y>: that character throws its first throwable at a tile", a => { var c = World.Characters.FirstOrDefault(x => x.Name == a[0]); var g = c.Inventory.Items.FirstOrDefault(i => i.Code.Contains("frag")); if (g != null) Log.Info("to belt: " + c.Equipment.ToQuickSlot(g)); g = c.Equipment.QuickSlots.FirstOrDefault(i => i != null && i.Code.Contains("frag")) ?? g; var ok = g != null && c.UseAbility(g.AbilityId, g.Id, new Microsoft.Xna.Framework.Point(int.Parse(a[1]), int.Parse(a[2]))); Log.Info("throw " + (g == null ? "none" : g.ToString()) + ": " + ok); return "throw " + ok; });
        Commands.Add(this, "wt.anger", "wt.anger <name>: that character turns hostile", a => { var c = World.Characters.FirstOrDefault(x => x.Name == a[0]); if (c == null) return "none"; c.SetAttitudeToPlayer(Attitude.Hostile); return "hostile " + c.IsHostile; });
        Commands.Add(this, "wt.hostiles", "wt.hostiles: log who is hostile here", a => { Log.Info("hostiles: " + string.Join(", ", World.Characters.Where(x => x.IsHostile).Select(x => x.Name).ToArray())); return "ok"; });
        Commands.Add(this, "wt.xpto", "wt.xpto <name> <xp>: that character gains XP; logs XP and level", a => { var c = World.Characters.FirstOrDefault(x => x.Name == a[0]); if (c == null) return "none"; if (a.Count > 1) c.GiveXp(int.Parse(a[1]), "test"); Log.Info("xp " + c.Name + ": " + c.Xp + ", level " + c.Level); return "ok"; });
        Commands.Add(this, "wt.fx", "wt.fx <name> [code]: apply a status (none: list them)", a => { var c = World.Characters.FirstOrDefault(x => x.Name == a[0]); if (c == null) return "none"; if (a.Count > 1) StatusEffects.Apply(c, a[1], 3); Log.Info("fx " + c.Name + ": " + string.Join(",", c.StatusEffects.Select(e => e.Code).ToArray())); return "ok"; });
        Hud.WhenReady(this, root => { var b = giftButton = Ui.Button("Test gift", () => { var ok = World.Player.Inventory.Add("currency\\StygianCoin", 7); Log.Info("unaware button: " + World.Player.Name + " clicked Test gift: coins " + ok); }); Hud.AddPart(this, "test_gift", "Test gift", b, HudAnchor.TopRight, 70, 62); });
        Commands.Add(this, "wt.belt", "wt.belt: the player's first bag item onto the belt", a => { var p = World.Player; var i = p.Inventory.Items.FirstOrDefault(); var ok = i != null && p.Equipment.ToQuickSlot(i); Log.Info("belt " + (i == null ? "nothing" : i.ToString()) + ": " + ok); return "belt " + ok; });
        Commands.Add(this, "wt.release", "wt.release <name>: release a controlled character (its AI back)", a => { var c = World.Characters.FirstOrDefault(x => x.Name == a[0]); if (c == null) return "none"; CharacterControl.Release(c); Log.Info("released " + c.Name); return "ok"; });
        Commands.Add(this, "wt.att", "wt.att <a> <b>: a's attitude to b", a => { var x = World.Characters.FirstOrDefault(c => c.Name == a[0]); var y = World.Characters.FirstOrDefault(c => c.Name == a[1]); Log.Info("att " + a[0] + " -> " + a[1] + ": " + (x == null || y == null ? "?" : x.AttitudeTo(y) + " (factions " + x.Faction + " / " + y.Faction + ", passive " + x.Passive + "/" + y.Passive + ")")); return "ok"; });
        Commands.Add(this, "wt.shoot", "wt.shoot <name>: the player attacks the nearest living character whose name contains <name> (Character.Attack)", a =>
        {
            var p = World.Player; if (p == null || a.Count == 0) return "usage: wt.shoot <name>";
            var t = World.Characters.Where(c => !c.IsDead && c != p && c.Name != null && c.Name.IndexOf(a[0], StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(c => Math.Abs(c.Position.X - p.Position.X) + Math.Abs(c.Position.Y - p.Position.Y)).FirstOrDefault();
            return t == null ? "nobody" : "attack " + t.Name + ": " + p.Attack(t);
        });
        Commands.Add(this, "wt.endturn", "wt.endturn: the player's combat turn ends", a => World.Player == null ? "no player" : "end turn: " + World.Player.EndTurn());
        // A bonus from a marked worn item (Stats.Modify + Item.SetValue): Stealth with it on, off, on again.
        Stats.Modify.Add(this, r => { if (r.Character.Equipment.All.Values.Any(i => i.GetValue(this, "blessed") as bool? == true)) r.Add(StatBonus.Skill("Stealth", 5)); });
        Commands.Add(this, "wt.blessed", "wt.blessed: marks the player's armour, then Stealth worn / taken off / worn again", a =>
        {
            var p = World.Player; var armor = p == null ? null : p.Equipment[EquipSlot.Armor];
            if (armor == null) return "no armour";
            int before = p.Skill("Stealth");
            armor.SetValue(this, "blessed", true); Stats.Refresh(p);
            int worn = p.Skill("Stealth");
            var off = p.Equipment.Unequip(EquipSlot.Armor);
            int taken = p.Skill("Stealth");
            bool again = off != null && p.Equipment.Equip(off);
            int back = p.Skill("Stealth");
            var line = "blessed: stealth " + before + ", marked and worn " + worn + ", taken off " + taken + ", worn again (" + again + ") " + back;
            Log.Info(line); return line;
        });
        // StatusChange.Turns set in StatusApplying: the duration doubled for one effect, applied for 3 turns.
        StatusEffects.Applying.Add(this, c => { if (c.Code == longerCode) { Log.Info("longer: " + c.Code + " asked for " + c.Turns + " turns (" + c.Stacks + " stack), doubled"); c.Turns *= 2; } });
        Commands.Add(this, "wt.longer", "wt.longer: a crippled effect on the player for 3 turns with its duration doubled in StatusApplying", a =>
        {
            var p = World.Player; if (p == null) return "no player";
            longerCode = "crippled";
            var r = StatusEffects.Apply(p, longerCode, 3); longerCode = null;
            var line = "longer: " + r + ", now " + string.Join(", ", p.StatusEffects.Select(x => x.Code + " " + x.TurnsLeft.ToString("0.0")));
            Log.Info(line); return line;
        });
        // A mod slot ("charm": anything but money), shown in the inventory window at a place this mod picks.
        charm = EquipmentSlots.Add(this, "charm", "Charm", i => i.Kind != ItemKind.Currency);
        Windows.Opened.Add(this, e =>
        {
            var w = e.Window;
            Log.Info("window opened: " + w.Kind);
            if (w.Kind == Window.Inventory && World.Player != null) { Ui.Add(w.Element, Ui.ItemSlot(charm, World.Player), 16, w.TitleHeight + 8); Log.Info("charm slot placed in the inventory"); }
        });
        Equipment.Equipped.Add(this, e => { if (e.Item != null) Log.Info("equipped: " + e.Item.Name + " on " + e.Character.Name); });
        Equipment.Unequipped.Add(this, e => { if (e.Item != null) Log.Info("unequipped: " + e.Item.Name + " from " + e.Character.Name); });
        Commands.Add(this, "wt.open", "wt.open <window>: opens a game window (Inventory, Notes...)", a => "open " + a[0] + ": " + Windows.Open((Window)Enum.Parse(typeof(Window), a[0], true)));
        Commands.Add(this, "wt.charmof", "wt.charmof <name> [put <item>]: a character's charm slot (a mod slot on someone else)", a =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == a[0]); if (c == null) return "nobody called " + a[0];
            if (a.Count > 2 && a[1] == "put")
            {
                var item = c.Inventory.Items.FirstOrDefault(i => i.Name.IndexOf(a[2], StringComparison.OrdinalIgnoreCase) >= 0);
                Log.Info("charmof put " + (item == null ? "?" : item.Name) + ": " + (item != null && charm.Put(c, item)));
            }
            var now = charm.Get(c);
            var line = "charmof " + c.Name + ": " + (now == null ? "empty" : now.Name) + ", worn list has it " + (now != null && c.Equipment.Worn.Contains(now));
            Log.Info(line); return line;
        });
        Commands.Add(this, "wt.charm", "wt.charm [put <name>|take|coin]: the player's charm slot (a mod slot)", a =>
        {
            var p = World.Player; if (p == null) return "no player";
            if (a.Count > 1 && a[0] == "put")
            {
                var item = p.Inventory.Items.FirstOrDefault(i => i.Name.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0 || i.Code.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0);
                Log.Info("charm put " + (item == null ? "?" : item.Name) + ": " + (item != null && charm.Put(p, item)));
            }
            else if (a.Count > 0 && a[0] == "take") Log.Info("charm take: " + charm.Take(p));
            else if (a.Count > 0 && a[0] == "coin") { var coin = p.Inventory.Items.FirstOrDefault(i => i.Kind == ItemKind.Currency); Log.Info("charm put coin: " + (coin != null && charm.Put(p, coin))); }
            var now = charm.Get(p);
            Log.Info("charm type: " + charm.Mod + "/" + charm.Id + " \"" + charm.Name + "\", fits a coin " + charm.Fits(p.Inventory.Items.FirstOrDefault(i => i.Kind == ItemKind.Currency))
                + ", slot types " + EquipmentSlots.All.Count + ", managed mods folder " + ModLoader.Managed + ", off in a manager " + ModLoader.Mods.Count(m => m.ManagedOff) + ", updates known " + Updates.Available.Count);
            var line = "charm: " + (now == null ? "empty" : now.Name) + ", worn list has it " + (now != null && p.Equipment.Worn.Contains(now)) + ", in bag " + (now != null && p.Inventory.Items.Contains(now))
                + ", bag " + p.Inventory.Items.Count;
            Log.Info(line); return line;
        });
        Commands.Add(this, "wt.put", "wt.put: (tests) Inventory.Put returns the bag's item holding it: a merged stack, or with merge false the item itself; wt.put <name> x y: teleport that character to a tile", a =>
        {
            // (One name, two uses: a second registration of "wt.put" was never reached, and the co-op scripts' "wt.put Mira x y" moved nobody.)
            if (a.Count >= 3) { var who = World.Characters.FirstOrDefault(x => x.Name == a[0]); return who == null ? "none" : "put: " + who.TeleportTo(int.Parse(a[1]), int.Parse(a[2])); }
            var p = World.Player; if (p == null) return "no player";
            p.Inventory.Add("consumables\\medicine\\bandage", 2, false);
            var b = p.Inventory.Items.FirstOrDefault(i => i.Code == "med.bandage");
            if (b == null || !p.Inventory.Remove(b)) return "put: no bandage";
            var merged = p.Inventory.Put(b);
            bool inBag = merged != null && p.Inventory.Items.Contains(merged), passedInBag = p.Inventory.Items.Contains(b);
            var whole = merged != null && p.Inventory.Remove(merged) ? p.Inventory.Put(merged, false) : null;
            var line = "put: merged held in bag " + inBag + ", the passed item in bag " + passedInBag + "; unmerged is the same item " + (whole != null && whole == merged) + ", in bag " + (whole != null && p.Inventory.Items.Contains(whole));
            Log.Info(line); return line;
        });
        Commands.Add(this, "wt.farwalk", "wt.farwalk <name>: (tests) that character walks (Character.WalkTo) to the farthest free tile it can reach within 8 tiles, through free floor", a =>
        {
            var who = a.Count < 1 ? null : World.Characters.FirstOrDefault(x => x.Name == a[0]);
            if (who == null || who.Area == null) return "none";
            var at = new Microsoft.Xna.Framework.Point((int)Math.Round(who.Position.X), (int)Math.Round(who.Position.Y));
            var free = new System.Collections.Generic.HashSet<Microsoft.Xna.Framework.Point>(World.FreeTilesNear(who.Area, at.X, at.Y, 8));
            var steps = new System.Collections.Generic.Dictionary<Microsoft.Xna.Framework.Point, int> { { at, 0 } }; var queue = new System.Collections.Generic.Queue<Microsoft.Xna.Framework.Point>(); queue.Enqueue(at);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var q in new[] { new Microsoft.Xna.Framework.Point(p.X + 1, p.Y), new Microsoft.Xna.Framework.Point(p.X - 1, p.Y), new Microsoft.Xna.Framework.Point(p.X, p.Y + 1), new Microsoft.Xna.Framework.Point(p.X, p.Y - 1) })
                    if (!steps.ContainsKey(q) && free.Contains(q)) { steps[q] = steps[p] + 1; queue.Enqueue(q); }
            }
            var far = steps.OrderByDescending(kv => kv.Value).First();
            var line = "farwalk: " + who.Name + " from " + at.X + "," + at.Y + " to " + far.Key.X + "," + far.Key.Y + " (" + far.Value + " steps): " + (far.Value > 0 && who.WalkTo(far.Key.X, far.Key.Y));
            Log.Info(line); return line;
        });
        Commands.Add(this, "wt.useitem", "wt.useitem <name>: the player uses a bag item whose name contains <name> (Items.Use), then lists its status effects", a =>
        {
            var p = World.Player; var item = p.Inventory.Items.FirstOrDefault(i => i.Name.IndexOf(string.Join(" ", a), StringComparison.OrdinalIgnoreCase) >= 0);
            var line = "useitem " + (item == null ? "?" : item.Name + " uses [" + string.Join(", ", item.Uses) + "]") + ": " + (item != null && Items.Use(p, item)) + "; effects: " + string.Join(", ", p.StatusEffects);
            Log.Info(line); return line;
        });
        Commands.Add(this, "wt.questinfo", "wt.questinfo <id>: whether the game knows a quest, and its state", a =>
        {
            var q = Quests.Info(a[0]); var line = "questinfo " + a[0] + ": " + (q == null ? "unknown" : "known, " + Quests.State(a[0]) + ", journal: " + Quests.JournalText(a[0]));
            Log.Info(line); return line;
        });
        // A second Escape menu action and a row placed after Save, shown only while wt.escbutton has turned them on
        // (the menu grows by two rows).
        EscapeMenu.AddModAction(this, "Test button", () => Log.Info("escape menu: test button clicked"), "WorksTest", () => Variables.Global.Get("wt_escbutton", false));
        // Characters.Spawned (smoke.sh): those added while the zone runs by name; those that came with it counted, logged
        // once the zone has settled.
        int withZone = 0;
        Characters.Spawned.Add(this, e => { if (e.WithZone) withZone++; else Log.Info("characters: spawned " + e.Character.Name + " (with the zone False, player " + e.Character.IsPlayer + ")"); });
        GameEvents.ZoneSettled.Add(this, e => { Log.Info("characters: " + withZone + " came with the zone " + e.Zone); withZone = 0; });
        // World.ObjectUsed (fixes.sh): each use logged with its kind and user.
        World.ObjectUsed.Add(this, e => Log.Info("used: " + e.Kind + " " + e.Object.EntityId.Substring(0, 8) + " by " + (e.Character == null ? "nobody" : e.Character.Name) + (e.Container != null ? " (container)" : "") + (e.Door != null ? " (door)" : "")));
        // Inventory.ItemRemoved / StackChanged (smoke.sh, wt.inv): each logged with the item and the bag's owner.
        Inventory.ItemRemoved.Add(this, e => Log.Info("inventory: removed " + e.Item.Code + " x" + e.Item.Stacks + " from " + e.Character.Name));
        Inventory.StackChanged.Add(this, e => Log.Info("inventory: stack " + e.Item.Code + " " + e.Before + " -> " + e.After + " in " + e.Character.Name + "'s bag"));
        Commands.Add(this, "wt.inv", "wt.inv add|part|whole: (tests) 10 fabric scraps into the player's bag, 4 of them taken, the rest taken", a =>
        {
            const string path = "components\\scraps\\fabricscraps";
            var p = World.Player; var code = Items.Code(path);
            if (p == null || code == null) return "no player or item";
            if (a.Count > 0 && a[0] == "add") { var stack = p.Inventory.Items.FirstOrDefault(i => i.Code == code); if (stack != null) p.Inventory.Take(code, p.Inventory.Count(code), false); return "added " + p.Inventory.Add(path, 10, false); }
            if (a.Count > 0 && a[0] == "part") return "took " + p.Inventory.Take(code, 4, false);
            return "took " + p.Inventory.Take(code, p.Inventory.Count(code), false);
        });
        // The game's screens (menus.sh): each logs that it was built, with its root's width.
        LoadGameScreen.Created.Add(this, e => Log.Info("screen: load game built, in game " + e.InGame + ", width " + e.Root.Width));
        SaveGameScreen.Created.Add(this, e => Log.Info("screen: save game built, width " + e.Root.Width));
        CreditsScreen.Created.Add(this, e => Log.Info("screen: credits built, width " + e.Root.Width));
        EscapeMenu.AddButton(this, "Test row", () => Log.Info("escape menu: test row clicked"), EscapeMenu.GameButton.Save, "WorksTest", () => Variables.Global.Get("wt_escbutton", false));
        Commands.Add(this, "wt.escbutton", "wt.escbutton: shows WorksTest's Escape menu action and its row after Save", a => { Variables.Global.Set("wt_escbutton", true); return "escape button on"; });
        Commands.Add(this, "wt.unclone", "wt.unclone: the clone taken out of the world", a => { var ok = clone != null && World.Despawn(clone); Log.Info("unclone " + ok); return "ok"; });
        Commands.Add(this, "wt.sd", "wt.sd [set]: save data and the version that wrote it; Works' own keys refused by Set and left out of Keys", a =>
        {
            if (a.Count > 0) SaveData.Set("probe", "v" + Info.VersionText);
            Log.Info("savedata probe=" + SaveData.Get<string>("probe") + " writtenBy=" + (SaveData.WrittenBy == null ? "null" : SaveData.WrittenBy.ToString()));
            bool refused = true; foreach (var k in new[] { "works_probe", "NewGame.probe" }) { try { SaveData.Set(k, 1); refused = false; } catch (ArgumentException) { } }
            Log.Info("savedata reserved: Set refused " + refused + ", Keys without Works' " + !SaveData.Keys.Any(SaveData.IsWorksKey) + ", IsWorksKey(newgame.x) " + SaveData.IsWorksKey("newgame.x") + ", IsWorksKey(probe) " + SaveData.IsWorksKey("probe"));
            return "ok";
        });
        Commands.Add(this, "wt.coopping", "wt.coopping: a WorksTest message to the co-op host", a => { Mods.Call("Coop", "SendToHost", this, "ping", new object[] { "hello", "host" }); return "sent"; });
    }
    bool logOutlines, hoverWatch;
    string lastHover;
    internal static WorksTest Me;
    string trackName; double trackLeft;
    static string WithWhat(Character attacker, Item weapon, string ammo)
    { return "; attacker " + (attacker == null ? "-" : attacker.Name) + ", weapon " + (weapon == null ? "-" : weapon.Name + " [" + weapon.Code + "] " + weapon.Kind) + ", ammo " + (ammo ?? "-"); }

    static string longerCode;
    ModSlot charm;
    public override void Load()
    {
        Me = this;
        DrawProbe();
        DrawDebugTest();
        SettingsPageTest();
        ScriptsTest();
        QuestDotTest();
        LogTest();
        LowLevelTest();
        CopyTest();
        ResaveTest();
        CleanupTest();
        StatusEffects.Applying.Add(this, c => { Log.Info("status applying " + c.Code + " on " + (c.Character == null ? "?" : c.Character.Name)); if (c.Code == "Hidden" && SaveData.Get("noHide", false)) c.Cancel(); });
        StatusEffects.Applied.Add(this, c => Log.Info("status applied " + c.Code + " (" + c.Name + ")"));
        StatusEffects.Removed.Add(this, c => Log.Info("status removed " + c.Code + (c.Code == "incapacitated" && Variables.Global.Get<bool>("wt_trace") ? " at " + Environment.StackTrace.Replace("\n", " / ") : "")));
        Progression.LeveledUp.Add(this, e => Log.Info("levelled up to " + e.Level));
        Items.EditDefinition(this, "consumables\\medicine\\bandage", d => { d.Name = "Field Bandage"; d.Value = 99; });
        stimPath = Items.Add(this, "stim", "consumables\\medicine\\bandage", d => { d.Name = "Works Stim"; d.Description = "A test item defined by a mod."; d.Value = 1234; d.Weight = 0.1; });
        Stores.AddRestock(this, "bigbret", stimPath, 3);
        Stores.AddOnce(this, "bigbret", "armor\\jkktacticalvest", 1);
        Loot.Add(this, r => r.Character != null && r.Character.Name.Contains("Rathound"), "components\\scraps\\fabricscraps", 1.0, 7);
        glow = StatusEffects.Add(this, "glow", "Works Glow", "A test status from a mod: +1 to a counter each turn.", "Status.PsiBoost", StatBonus.Dodge(15), StatBonus.Ability("Agility", 1));
        // Lasting damage, as a poison's: each tick (its owner's turn in a fight, every 5 s outside) 5 Bio damage the
        // game's way (Combat.Damage, as its traps and scripts deal it). The game's own poisons, bleeds and burns need the
        // game's types; this ticks and hurts on the same schedule (coop-down.sh).
        var sting = StatusEffects.Add(this, "sting", "Works Sting", "A test status: 5 Bio damage each tick.", "Status.Poison");
        sting.Ticked.Add(this, t => { if (t.Character != null && !t.Character.IsDead) { var before = t.Character.Health; Combat.Damage(t.Character, 5, "Bio", null, false); Log.Info("sting " + t.Character.Name + ": " + before + " -> " + t.Character.Health + ", " + t.TurnsLeft + " turns left"); } });
        Commands.Add(this, "wt.sting", "wt.sting <name> <turns>: the test status Works Sting (5 Bio damage each tick) on that character", a =>
        {
            var c = a.Count < 2 ? null : World.Characters.FirstOrDefault(x => x.Name == a[0]);
            return c == null ? "none" : "sting " + c.Name + ": " + sting.Apply(c, int.Parse(a[1]));
        });
        // A neutral NPC lays a bear trap next to the player (someone else's trap: the player can spot and disarm it).
        Commands.Add(this, "wt.npctrap", "wt.npctrap: a neutral NPC lays a bear trap near the player", args =>
        {
            var p = World.Player; if (p == null) return "no player";
            var tiles = World.FreeTilesNear((int)p.Position.X, (int)p.Position.Y, 3);
            if (tiles.Count < 2) return "no room";
            var npc = World.Spawn("creatures\\generichumans\\foundryworker", tiles[1].X, tiles[1].Y, Side.Neutral);
            if (npc == null) return "no npc";
            npc.Inventory.Add("traps\\beartrap", 1, false);
            var trap = npc.Inventory.Items.FirstOrDefault(i => i.Code != null && i.Code.StartsWith("trap."));
            bool used = trap != null && Items.Use(npc, trap);
            Log.Info("npctrap: npc " + npc.Name + " at " + tiles[1] + ", trap " + (trap != null) + ", used " + used);
            return "used: " + used;
        });
        Commands.Add(this, "wt.npcinv", "wt.npcinv: traps carried by characters near the player", args =>
        {
            var p = World.Player; if (p == null) return "no player";
            var lines = World.CharactersNear(p.Position, 6).Where(c => !c.IsPlayer).Select(c => c.Name + " at " + c.Position + ": " + c.Inventory.Items.Count(i => i.Code != null && i.Code.StartsWith("trap.")) + " traps").ToList();
            Log.Info("npcinv: " + string.Join("; ", lines));
            return string.Join("; ", lines);
        });
        Commands.Add(this, "wt.laytrap", "wt.laytrap: the player lays a bear trap (gives one if needed)", args =>
        {
            var p = World.Player; if (p == null) return "no player";
            if (!p.Inventory.Items.Any(i => i.Code != null && i.Code.StartsWith("trap."))) p.Inventory.Add("traps\\beartrap", 1, false);
            var trap = p.Inventory.Items.FirstOrDefault(i => i.Code != null && i.Code.StartsWith("trap."));
            bool used = Items.Use(p, trap);
            Log.Info("laytrap: used " + used);
            return "used: " + used;
        });
        Commands.Add(this, "wt.gun", "wt.gun: a Beretta 99 in hand and 9 mm rounds in the bag", args =>
        {
            var p = World.Player; if (p == null) return "no player";
            p.Inventory.Add("weapons\\beretta99", 1, false); p.Inventory.Add("ammo\\caliber_5_std", 40, false);
            var gun = p.Inventory.Items.FirstOrDefault(i => i.Code == "wep.beretta99");     // the game spells it "Bieretta 99"
            bool ok = gun != null && p.Equipment.Equip(gun);
            Log.Info("gun: equipped " + ok);
            return "equipped: " + ok;
        });
        Commands.Add(this, "wt.reload", "wt.reload: the player uses the bag's first ammo (the game's reload)", args =>
        {
            var p = World.Player; if (p == null) return "no player";
            var ammo = p.Inventory.Items.FirstOrDefault(i => i.Code != null && i.Code.StartsWith("Ammo.Caliber_5"));
            var gun = p.Equipment[EquipSlot.PrimaryWeapon];
            bool ok = ammo != null && Items.UseOn(p, ammo, gun);     // the ammo's use, on the weapon
            Log.Info("reload command: " + ok + (gun == null ? " (no gun found)" : ""));
            return "used: " + ok;
        });
        // A zone with map traps (lu-b22u: 4 in its first level, found by scanning the map files for trap aspects).
        Commands.Add(this, "wt.b22", "wt.b22: travel to lu-b22u (map traps)", args => "travel: " + World.Travel("lu-b22u", "FromNorth"));
        Commands.Add(this, "wt.traps", "wt.traps: list the zone's traps; go next to the nearest one the player doesn't know", args =>
        {
            var p = World.Player; if (p == null) return "no player";
            var traps = Traps.InZone;
            foreach (var t in traps) Log.Info("trap at " + t.Position + ": detect " + t.DetectDifficulty + ", disarm " + t.DisarmDifficulty + ", known " + t.KnownTo(p) + ", distance " + (int)Microsoft.Xna.Framework.Vector2.Distance(new Microsoft.Xna.Framework.Vector2(t.Position.X, t.Position.Y), new Microsoft.Xna.Framework.Vector2(p.Position.X, p.Position.Y)));
            var near = traps.Where(t => !t.KnownTo(p) && (int)t.Position.Z == (int)p.Position.Z).OrderBy(t => Microsoft.Xna.Framework.Vector2.Distance(new Microsoft.Xna.Framework.Vector2(t.Position.X, t.Position.Y), new Microsoft.Xna.Framework.Vector2(p.Position.X, p.Position.Y))).FirstOrDefault();
            if (near == null) return traps.Count + " traps, none unknown here";
            var tile = World.FreeTilesNear((int)near.Position.X, (int)near.Position.Y, 3).Skip(1).FirstOrDefault();
            bool moved = p.TeleportTo(tile.X, tile.Y);
            Log.Info("traps: " + traps.Count + "; next to the one at " + near.Position + ": " + moved);
            return traps.Count + " traps; teleported " + moved;
        });
        int paceStep = 0;
        Commands.Add(this, "wt.pace", "wt.pace: walk to another free tile near the nearest unknown trap (scans run while moving)", args =>
        {
            var p = World.Player; if (p == null) return "no player";
            var t = Traps.InZone.Where(x => !x.KnownTo(p)).OrderBy(x => Microsoft.Xna.Framework.Vector2.Distance(new Microsoft.Xna.Framework.Vector2(x.Position.X, x.Position.Y), new Microsoft.Xna.Framework.Vector2(p.Position.X, p.Position.Y))).FirstOrDefault();
            if (t == null) return "no unknown trap";
            var tiles = World.FreeTilesNear((int)t.Position.X, (int)t.Position.Y, 3).Skip(1).ToList();
            if (tiles.Count == 0) return "no room";
            var to = tiles[(paceStep++ * 3) % tiles.Count];
            return "walking to " + to + ": " + p.MoveTo(to.X, to.Y);
        });
        Commands.Add(this, "wt.disarm", "wt.disarm: the player disarms the nearest trap", args =>
        {
            var p = World.Player; if (p == null) return "no player";
            var t = Traps.InZone.OrderBy(x => Microsoft.Xna.Framework.Vector2.Distance(new Microsoft.Xna.Framework.Vector2(x.Position.X, x.Position.Y), new Microsoft.Xna.Framework.Vector2(p.Position.X, p.Position.Y))).FirstOrDefault();
            bool ok = t != null && t.Disarm(p);
            Log.Info("disarm command: " + ok);
            return "disarm: " + ok;
        });
        // A hostile gunner next to the player, who takes no damage while wt_god is set: end turns until it reloads.
        Combat.ModifyIncomingDamage.Add(this, d => { if (d.Target.IsPlayer && Variables.Global.Get("wt_god", false)) d.Scale(0); });
        // wt_soft: a tenth of all damage to anyone (a test standing on mines survives them; they still hurt).
        Combat.ModifyIncomingDamage.Add(this, d => { if (Variables.Global.Get("wt_soft", false)) d.Scale(0.1f); });
        Commands.Add(this, "wt.gunner", "wt.gunner: a hostile Ironhead gunner next to the player (player takes no damage)", args =>
        {
            var p = World.Player; if (p == null) return "no player";
            Variables.Global.Set("wt_god", true);
            var t = World.FreeTilesNear((int)p.Position.X, (int)p.Position.Y, 4).Skip(2).FirstOrDefault();
            var g = World.Spawn("creatures\\generichumans\\ironheadgunner", t.X, t.Y, Side.Hostile);
            Log.Info("gunner: " + (g == null ? "none" : g.Name + " at " + t));
            return g == null ? "no gunner" : "spawned " + g.Name;
        });
        Commands.Add(this, "wt.house", "wt.house: travel to the Core City player house", args => "travel: " + World.Travel("cc_ph", "FromOutside"));
        Commands.Add(this, "wt.leave", "wt.leave: travel out of the house to the residential district", args => "travel: " + World.Travel("cc-res", "FromPlayerHouse"));
        Commands.Add(this, "wt.house.set", "wt.house.set <element> <value>: set a house element (applies on the next load of the house)", args => "set: " + PlayerHouse.SetElement(args[0], args.Count > 1 ? args[1] : null));
        Commands.Add(this, "wt.house.info", "wt.house.info: the house's state", args =>
        {
            Log.Info("house: owned " + PlayerHouse.Owned + ", main " + PlayerHouse.Renovated(HouseFloor.Main) + ", upper " + PlayerHouse.Renovated(HouseFloor.Upper) + ", security " + PlayerHouse.SecurityLevel + ", elements " + string.Join(", ", PlayerHouse.Elements.Select(kv => kv.Key + "=" + kv.Value)));
            return "info";
        });
        Commands.Add(this, "wt.money", "wt.money <n>: charons", args => { World.Player.Inventory.AddMoney(int.Parse(args[0])); return "money " + World.Player.Inventory.Money; });
        Commands.Add(this, "wt.jyles", "wt.jyles: Jyles' conversation with the nearest character", args =>
        {
            Commands.CloseConsole();
            var c = World.Characters.Where(x => !x.IsPlayer).OrderBy(x => Microsoft.Xna.Framework.Vector3.Distance(x.Position, World.Player.Position)).FirstOrDefault();
            return "jyles: " + (c != null && Dialogs.Start(c, "characters\\cc_jyles"));
        });
        Commands.Add(this, "wt.talk", "wt.talk <name> <dialog>: open a dialog with the character of that name", args =>
        {
            Commands.CloseConsole();
            var c = World.Characters.FirstOrDefault(x => x.Name == args[0]);
            return "talk: " + (c == null ? "none" : c.Name + " " + Dialogs.Start(c, args[1]));
        });
        Commands.Add(this, "wt.takefrom", "wt.takefrom <id start>: the player takes the first item from that container (as its loot window would)", args =>
        {
            var box = args.Count < 1 ? null : World.Containers.FirstOrDefault(c => c.EntityId.StartsWith(args[0]));
            if (box == null || box.Items.Count == 0) return "nothing there";
            var item = box.Items[0];
            if (!box.TakeAs(World.Player, item)) return "not taken";
            World.Player.Inventory.Put(item);
            return "took " + item + "; left " + box.Items.Count;
        });
        Commands.Add(this, "wt.putin", "wt.putin <id start>: the player puts the first item of their bag into that container (as dragging it in would)", args =>
        {
            var box = args.Count < 1 ? null : World.Containers.FirstOrDefault(c => c.EntityId.StartsWith(args[0]));
            var item = box == null ? null : World.Player.Inventory.Items.FirstOrDefault();
            if (item == null) return "nothing to put";
            if (!World.Player.Inventory.Remove(item) || box.Put(item, World.Player) == null) return "not put";
            return "put " + item + "; items " + box.Items.Count;
        });
        Commands.Add(this, "wt.addto", "wt.addto <id start> <item path>: a stock item into that container", args => { var box = args.Count < 2 ? null : World.Containers.FirstOrDefault(c => c.EntityId.StartsWith(args[0])); return box == null ? "none" : box.Add(args[1]) ? "added; items " + box.Items.Count : "not added"; });
        Commands.Add(this, "wt.boxcount", "wt.boxcount <id start>: how many items that container has here", args => { var box = args.Count < 1 ? null : World.Containers.FirstOrDefault(c => c.EntityId.StartsWith(args[0])); return box == null ? "none" : "items " + box.Items.Count; });
        Commands.Add(this, "wt.containers", "wt.containers: the zone's containers, name and place", args =>
        {
            Log.Info("containers: " + string.Join("; ", World.Containers.Select(c => c.EntityId.Substring(0, 8) + " " + c.Name + " (" + c.Items.Count + ")" + (c.IsOwned ? " owned" : "") + " @" + c.Position.X + "," + c.Position.Y + " " + (c.Area == null ? "?" : c.Area.Name))));
            return "containers";
        });
        Commands.Add(this, "wt.goto", "wt.goto x y: teleport the player to a tile", args => "goto: " + World.Player.TeleportTo(int.Parse(args[0]), int.Parse(args[1])));
        Commands.Add(this, "wt.tiles", "wt.tiles x y r: a map of free floor tiles around x,y (log)", args =>
        {
            int x = int.Parse(args[0]), y = int.Parse(args[1]), r = int.Parse(args[2]);
            var free = new System.Collections.Generic.HashSet<Microsoft.Xna.Framework.Point>(World.FreeTilesNear(x, y, r));
            var sb = new System.Text.StringBuilder("tiles around " + x + "," + y + " (rows y, columns x from " + (x - r) + "):\n");
            for (int ty = y - r; ty <= y + r; ty++)
            {
                sb.Append(ty.ToString().PadLeft(3)).Append(' ');
                for (int tx = x - r; tx <= x + r; tx++) sb.Append(tx == x && ty == y ? 'X' : free.Contains(new Microsoft.Xna.Framework.Point(tx, ty)) ? '.' : '#');
                sb.Append('\n');
            }
            Log.Info(sb.ToString());
            return "tiles";
        });
        Commands.Add(this, "wt.hover", "wt.hover: the character under the mouse", args => { var h = World.Hovered; Log.Info("hovered: " + (h == null ? "none" : h.Name) + " mouse " + Input.Mouse); return "hover"; });
        Commands.Add(this, "wt.outlines", "wt.outlines: next frame, log the outlines (hidden or not) with their character and bounds", args => { logOutlines = true; return "outlines"; });
        WorldDraw.ShaderPassStarting.Add(this, e =>
        {
            if (!logOutlines) return;
            logOutlines = false;
            Log.Info("outlines: " + string.Join("; ", Outlines.All(e.View).Select(kv => { var c = kv.Key.Owner.Entity.Character; return (c == null ? "?" : c.Name) + (kv.Value ? " hidden" : "") + " " + kv.Key.Bounds; })));
        });
        Commands.Add(this, "wt.hoverwatch", "wt.hoverwatch: log the hovered character whenever it changes (every frame, outside the console)", args =>
        {
            if (!hoverWatch) { hoverWatch = true; GameEvents.Update.Add(this, e => { var h = World.Hovered; var n = h == null ? "none" : h.Name; if (n != lastHover) { lastHover = n; Log.Info("hover now: " + n + " mouse " + Input.Mouse); } }); }
            Commands.CloseConsole();
            return "watching";
        });
        Commands.Add(this, "wt.ask", "wt.ask: Ui.Ask", args => { Commands.CloseConsole(); return "ask: " + Ui.Ask(this, "What will you call your dog?", "Rex", t => Log.Info("answered " + t)); });
        Commands.Add(this, "wt.asknum", "wt.asknum: Ui.AskNumber 1-20", args => { Commands.CloseConsole(); return "asknum: " + Ui.AskNumber(this, "How many rations?", 1, 20, 5, n => Log.Info("number " + n)); });
        Commands.Add(this, "wt.confirm", "wt.confirm: Ui.Confirm", args => { Commands.CloseConsole(); return "confirm: " + Ui.Confirm(this, "Release Max", "Give Max back to the Core City Housing Corporation? You won't get your charons back, and this can't be undone.", () => Log.Info("confirmed yes"), onNo: () => Log.Info("confirmed no")); });
        Commands.Add(this, "wt.choose", "wt.choose: Ui.Choose with three buttons", args => { Commands.CloseConsole(); return "choose: " + Ui.Choose(this, "Feeding time", "What do you give Biscuit?", i => Log.Info("chose " + i), "Hopper steak", "Raw meat", "Nothing"); });
        Commands.Add(this, "wt.cook", "wt.cook: 3 Cave Hopper Meat and a Siphoner Tongue, then the crafting window", args =>
        {
            Commands.CloseConsole();
            World.Player.Inventory.Add("consumables\\food\\cavehoppermeat", 3); World.Player.Inventory.Add("components\\bio\\siphonertongue", 1);
            Log.Info("cook: known " + string.Join(", ", Crafting.ModRecipes.Where(k => k.Known && (k.Name.Contains("Steak") || k.Name.Contains("Tongue"))).Select(k => k.Name)) + "; window " + Windows.Open(Window.Crafting));
            return "cook";
        });
        Commands.Add(this, "wt.hurt", "wt.hurt <name> <amount>: damage the first living character whose name contains <name> (Combat.Damage)", args =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == args[0] && !x.IsDead) ?? World.Characters.FirstOrDefault(x => x.Name != null && x.Name.Contains(args[0]) && !x.IsDead);
            if (c == null) return "none";
            var before = c.Health; var name = c.Name; var dealt = Combat.Damage(c, int.Parse(args[1]));
            Log.Info("hurt " + name + ": " + before + " -> " + (c.Area == null ? "gone" : c.Health.ToString()) + " (dealt " + dealt + ")");
            return "hurt";
        });
        // A new zone: Mods\WorksTest\data\Maps\wt_testzone.uz + _L1.uzl, copied into the test copy from a game zone
        // (never committed: game files).
        Zones.Add(this, "wt_testzone", "Works Test Zone", "wa-shop");     // the zone "workstest.wt_testzone"
        Zones.AddExit(this, "toTest", "cc-res", "cc-res", 11, 9, "workstest.wt_testzone", "FromElevator", "Strange hole");
        Zones.AddExit(this, "back", "workstest.wt_testzone", "wa-shop", 2, 3, "cc-res", "FromPlayerHouse", "Way back up");
        Zones.AddEdgeExit(this, "edge", "cc-res", "cc-res", new Microsoft.Xna.Framework.Rectangle(11, 11, 2, 1), "workstest.wt_testzone", "FromElevator");
        Commands.Add(this, "wt.useexit", "wt.useexit <id>: the player uses a WorksTest exit (toTest, back)", args => { Commands.CloseConsole(); return "use: " + World.Use(World.Player, "WorksTest.exit." + args[0]); });
        Commands.Add(this, "wt.zone", "wt.zone: travel to the mod zone workstest.wt_testzone", args => "travel: " + World.Travel("workstest.wt_testzone", "FromElevator"));
        Commands.Add(this, "wt.skill", "wt.skill <name> <n>: set a game skill's base points", args => { World.Player.SetBaseSkill(args[0], int.Parse(args[1])); return args[0] + " " + World.Player.Skill(args[0]); });
        Commands.Add(this, "wt.sneak", "wt.sneak: the player starts sneaking (the game's stealthMode)", args => { Commands.CloseConsole(); return "sneak: " + StatusEffects.Apply(World.Player, "stealthMode"); });
        Commands.Add(this, "wt.gunnerat", "wt.gunnerat x y: a hostile Ironhead gunner at a tile (player takes no damage)", args =>
        {
            Variables.Global.Set("wt_god", true);
            var g = World.Spawn("creatures\\generichumans\\ironheadgunner", int.Parse(args[0]), int.Parse(args[1]), Side.Hostile);
            return "gunner: " + (g == null ? "none" : g.Name);
        });
        Commands.Add(this, "wt.cam", "wt.cam [x y]: log the camera (and move it to x y)", args =>
        {
            if (args.Count >= 2) Camera.Center = new Microsoft.Xna.Framework.Vector2(float.Parse(args[0]), float.Parse(args[1]));
            Log.Info("camera " + Camera.Center + " zoom " + Camera.Zoom + " tile " + Camera.TileWidth + "x" + Camera.TileHeight + " view " + Camera.ViewSize + "; player " + World.Player.Position + " screen " + World.Player.ScreenBounds);
            return "cam";
        });
        Commands.Add(this, "wt.pip", "wt.pip: a window with a live world view 6 tiles from the player", args =>
        {
            Commands.CloseConsole();
            var w = Ui.Window(this, "pip", "Remote view", 440, 300);
            var p = World.Player.Position;
            var view = Ui.WorldView(420, 260, new Microsoft.Xna.Framework.Vector2(p.X + 6, p.Y + 6));
            if (view == null) return "no view";
            Ui.Add(w, view, 10, w.Top + 2);
            return "pip at " + view.Center;
        });
        Commands.Add(this, "wt.areas", "wt.areas: the zone's areas: size, tiles discovered / with anything", args =>
        {
            foreach (var ar in World.ZoneAreas)
            {
                int seen = 0, any = 0;
                for (int x = 0; x < ar.Width; x++) for (int y = 0; y < ar.Height; y++) { if (ar.KindAt(x, y) != TileKind.Nothing) seen++; if (ar.KindAt(x, y, false) != TileKind.Nothing) any++; }
                Log.Info("area " + ar.Name + " " + ar.Width + "x" + ar.Height + ": discovered " + seen + " of " + any);
            }
            return "areas";
        });
        Commands.Add(this, "wt.moveto", "wt.moveto x y: the player walks there", args => { Commands.CloseConsole(); return "walk: " + World.Player.MoveTo(int.Parse(args[0]), int.Parse(args[1])); });
        Commands.Add(this, "wt.blueprints", "wt.blueprints: each character's guessed blueprint", args => { Log.Info("blueprints: " + string.Join("; ", World.Characters.Select(c => c.Name + " -> " + (c.Blueprint ?? "none")))); return "bp"; });
        Commands.Add(this, "wt.grudge", "wt.grudge <name>: Grudges remembers that character (Mods.Call)", args => { var c = World.Characters.FirstOrDefault(x => x.Name == string.Join(" ", args)); return "grudge: " + Mods.Call("Grudges", "Hold", c); });
        Commands.Add(this, "wt.codever", "wt.codever: which build of WorksTest's code is running (reload test)", args => { var r = "code v1, updates seen " + updates; Log.Info(r); return r; });
        GameEvents.Update.Add(this, e => updates++);
        Commands.Add(this, "wt.spawnat", "wt.spawnat x y <blueprint>: a hostile at a tile", args =>
        {
            var c = World.Spawn(args[2], int.Parse(args[0]), int.Parse(args[1]), Side.Hostile);
            Log.Info("spawned at " + args[0] + "," + args[1] + ": " + (c == null ? "none" : c.Name));
            return c == null ? "none" : c.Name;
        });
        Commands.Add(this, "wt.edgehere", "wt.edgehere: an edge exit on the player's tile and around (to the test zone)", args =>
        {
            var p = World.Player.Position;
            Zones.AddEdgeExit(this, "here", World.ZoneId, World.Player.Area.Name, new Microsoft.Xna.Framework.Rectangle((int)p.X - 1, (int)p.Y - 1, 3, 3), "workstest.wt_testzone", "FromElevator");
            return "edge exit at " + p;
        });
        Commands.Add(this, "wt.zoo", "wt.zoo: every character in the zone: position, area, attitude, faction, combat", args =>
        {
            var lines = World.Characters.Select(c => c.Name + " @" + c.Position.X + "," + c.Position.Y + " " + (c.Area == null ? "?" : c.Area.Name) + " " + c.Attitude + " f=" + c.Faction + (c.Passive ? " passive" : "") + (c.IsInCombat ? " COMBAT" : "") + (c.IsDead ? " DEAD" : "")).ToList();
            Log.Info("zoo [" + World.ZoneId + (Combat.InCombat ? ", in combat" : "") + "] " + string.Join("; ", lines));
            return lines.Count + " characters";
        });
        Commands.Add(this, "wt.petplace", "wt.petplace [dx dy name]: a cat placement near the player (re-applied on every load of this zone)", args =>
        {
            var p = World.Player; if (p == null) return "no player";
            int dx = args.Count > 0 ? int.Parse(args[0]) : 3, dy = args.Count > 1 ? int.Parse(args[1]) : 0;
            string name = args.Count > 2 ? args[2] : null;
            World.Place(this, new Placement { Id = "wt_pet_" + dx + "_" + dy + "_" + name, Zone = World.ZoneId, Area = p.Area.Name, X = (int)p.Position.X + dx, Y = (int)p.Position.Y + dy, Blueprint = "creatures\\cat", Name = name });
            return "placed";
        });
        Commands.Add(this, "wt.trapslot", "wt.trapslot: the bag's first trap into quick slot 1", args =>
        {
            var p = World.Player; var trap = p == null ? null : p.Inventory.Items.FirstOrDefault(i => i.Code != null && i.Code.StartsWith("trap."));
            var ok = trap != null && p.Equipment.ToQuickSlot(trap, 0); Log.Info("trapslot: " + ok); return "slotted: " + ok;
        });
        Commands.Add(this, "wt.probe", "wt.probe: which device blueprints are usable", args =>
        {
            var pp = World.Player.Position; var t = World.FreeTilesNear((int)pp.X, (int)pp.Y, 5).Skip(4).FirstOrDefault();
            var found = new System.Collections.Generic.List<string>();
            foreach (var bp in new[] { "objects\\devices\\largelever", "objects\\devices\\levery", "objects\\devices\\sfconsole", "objects\\devices\\sfconsole1", "objects\\devices\\powerplantconsoleoff", "objects\\devices\\powerplantconsoleon" })
            {
                World.Place(this, new Placement { Id = "wt_probe_" + found.Count, Zone = World.ZoneId, Area = World.Player.Area.Name, X = t.X, Y = t.Y, Blueprint = bp, OnUse = who => Log.Info("probe used") });
                found.Add(bp + ": " + World.Use(World.Player, "wt_probe_" + found.Count));
            }
            return string.Join("; ", found);
        });
        grit = Feats.Add(this, "grit", "Works Grit", "A mod feat: you feel tougher. (Requires Strength 3.)", new FeatRequirements { Abilities = { ["Strength"] = 3 } }, null, new[] { StatBonus.Ability("Strength", 2), StatBonus.CarryCapacity(50), StatBonus.Skill("Guns", 10) });
        grit.Gained.Add(this, f => Log.Info("feat gained by " + f.Character.Name));
        Commands.Add(this, "wt.feat", "wt.feat: give the test feat", args => { Commands.CloseConsole(); var before = "Str " + World.Player.Ability("Strength") + " Guns " + World.Player.Skill("Guns"); return before + " -> give: " + Feats.Give(World.Player, grit.Key) + " Str " + World.Player.Ability("Strength") + " Guns " + World.Player.Skill("Guns") + ", has: " + World.Player.HasFeat(grit.Key) + "; feats: " + string.Join(", ", World.Player.Feats); });
        Ai.ChooseTarget.Add(this, c => { if (++aiLogs < 12) Log.Info("ai: " + c.Npc + (c.Npc != null && c.Npc.IsHostile ? " (hostile)" : " (not hostile)") + " targets " + c.Chosen + (c.Chosen != null && c.Chosen.IsPlayer ? " (player)" : "")); return null; });
        Ai.TakingTurn.Add(this, t => { if (aiHold && !t.Npc.Name.Contains("Rathound")) { t.EndTurn = true; if (++aiLogs < 30) Log.Info("ai: held " + t.Npc); } });
        Ai.Acting.Add(this, a => Log.Info("ai: " + a.Npc + " uses " + a.Action + (a.Target is Character ? " on " + ((Character)a.Target).Name : "")));
        Ai.ShouldFlee.Add(this, f => { if (aiFlee && f.Npc.Name.Contains("Rathound")) { if (++aiLogs < 40) Log.Info("ai: rathound flees (game: " + f.Fleeing + ")"); return true; } return null; });
        var wind = Abilities.Add(this, "wind", "Second Wind", "Heals 20 health.", "art/wind.png", cooldown: 3, key: Microsoft.Xna.Framework.Input.Keys.F12);
        wind.Used.Add(this, u => { u.User.Health += 20; Log.Info("ability: second wind, health " + u.User.Health); });
        var zap = Abilities.Add(this, "zap", "Zap", "10 damage to the target.", "art/zap.png", apCost: 15, cooldown: 2, target: AbilityTarget.Character, key: Microsoft.Xna.Framework.Input.Keys.OemQuotes);
        zap.Range = 12;
        bool zapped = false;
        Combat.TurnStarted.Add(this, e => { var c = e.Character; if (!aiHold || zapped || !c.IsPlayer) return; zapped = true;
            Log.Info("turn start: paused " + GameClock.Paused + ", in TB combat " + Combat.InCombat);
            int before = Combat.ActionPoints(c); var why = zap.Use(c); Log.Info("ability in combat: AP " + before + " -> " + Combat.ActionPoints(c) + (why == null ? "" : " (" + why + ")") + "; again: " + zap.Use(c)); });
        zap.Used.Add(this, u => { var target = u.Target; var before = target.Health; var dealt = Combat.Damage(target, 10, "Electricity", u.User); Log.Info("ability: zap " + target.Name + " for " + dealt + ", health " + before + " -> " + target.Health); });
        Commands.Add(this, "wt.recurse", "wt.recurse: a damage handler that deals damage itself (Works must stop the loop)", a =>
        {
            var target = World.Characters.FirstOrDefault(c => !c.IsPlayer && !c.IsDead);
            if (target == null) return "no target";
            int calls = 0;
            Action<IncomingDamage> h = d => { calls++; Combat.Damage(target, 1, "Mechanical", null, false); };
            Combat.ModifyIncomingDamage.Add(this, h);
            try { Combat.Damage(target, 1, "Mechanical", null, false); } finally { Combat.ModifyIncomingDamage.Remove(h); }
            Log.Info("recursion: handler ran " + calls + " times, game alive");
            return "ok";
        });
        Commands.Add(this, "wt.slay", "wt.slay: 500 damage to the nearest live rathound", args =>
        {
            var r = World.Characters.Where(c => c.Name.Contains("Rathound") && !c.IsDead).FirstOrDefault();
            if (r == null) return "no rathound";
            var dealt = Combat.Damage(r, 500, "Mechanical", World.Player);
            Log.Info("slay: " + dealt + " damage, dead " + r.IsDead);
            return "slay " + dealt;
        });
        Commands.Add(this, "wt.flee", "wt.flee: rathounds flee", args => { aiFlee = true; return "fleeing"; });
        Commands.Add(this, "wt.pet", "wt.pet: an allied rathound that follows you", args =>
        {
            var pp = World.Player.Position; var t = World.FreeTilesNear((int)pp.X, (int)pp.Y, 4).Skip(5).FirstOrDefault();
            pet = World.Spawn("creatures\\rathound", t.X, t.Y, Side.Ally);
            if (pet == null) return "no pet";
            pet.Follow(World.Player, 2);
            Log.Info("pet " + pet.Name + " attitude " + pet.Attitude + " faction " + pet.Faction);
            return "pet";
        });
        GameEvents.Update.Add(this, e => { if (pet == null) return; petLog -= e.Seconds; if (petLog > 0) return; petLog = 3;
            Log.Info("pet at " + pet.Position + ", player at " + World.Player.Position + ", dead " + pet.IsDead); });
        var kit = Crafting.AddRecipe(this, "fieldkit", "Works Field Kit", "Medicine", "consumables\\medicine\\healthhypo",
            RecipeSlot.Item("Bandages", "med.bandage", 0, 2), RecipeSlot.Item("Flare", "flare", 0, 1));
        Commands.Add(this, "wt.eat", "wt.eat: eat food from the bag", args =>
        {
            var food = World.Player.Inventory.Items.FirstOrDefault(i => i.Uses.Contains("Food"));
            Log.Info("eat: " + (food == null ? "no food" : food.Name + " uses [" + string.Join(", ", food.Uses) + "], used " + Items.Use(World.Player, food)));
            return "eat";
        });
        Commands.Add(this, "wt.tp", "wt.tp: teleport the player 4 tiles south", args =>
        {
            var p = World.Player; var at = p.Position; startX = (int)Math.Round(at.X); startY = (int)Math.Round(at.Y);
            var ok = p.TeleportTo(startX, startY + 4); Log.Info("teleport " + ok + ": " + at + " -> " + p.Position); return "tp";
        });
        Commands.Add(this, "wt.walk", "wt.walk: walk the player back", args => { var ok = World.Player.MoveTo(startX, startY); Log.Info("walk " + ok + " from " + World.Player.Position); return "walk"; });
        Commands.Add(this, "wt.track", "wt.track <name> <seconds>: that character's position, walking and frame time every frame, into the log", args =>
        {
            trackName = args.Count > 0 ? args[0] : null; trackLeft = args.Count > 1 ? double.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 5;
            return "tracking " + trackName;
        });
        GameEvents.Update.Add(this, e =>
        {
            if (trackName == null) return;
            if ((trackLeft -= e.Seconds) < 0) { trackName = null; Log.Info("track: done"); return; }
            var c = World.Characters.FirstOrDefault(x => x.Name == trackName);
            if (c == null) return;
            var at = c.Position;
            Log.Info(string.Format(System.Globalization.CultureInfo.InvariantCulture, "track: {0:0.000} {1:0.000} {2} dt {3:0.0000}", at.X, at.Y, c.IsWalking ? "walk" : "-", e.Seconds));
        });
        Commands.Add(this, "wt.creationfeat", "wt.creationfeat <name>: on the creation screen, take that feat (CharacterCreation.TakeFeat)", args =>
        {
            var c = CharacterCreation.Current;
            if (c == null) return "not in character creation";
            var name = string.Join(" ", args);
            if (c.FeatPoints == 0) { var f = c.Feats.FirstOrDefault(); if (f != null) return "no feat points (has " + string.Join(", ", c.Feats.ToArray()) + ")"; }
            bool ok = c.TakeFeat(name); c.Refresh();
            return (ok ? "took " : "couldn't take ") + name + "; feats " + string.Join(", ", c.Feats.ToArray()) + "; left " + c.FeatPoints + "; available " + c.FeatsAvailable.Count;
        });
        Commands.Add(this, "wt.reloadof", "wt.reloadof <name>: that character reloads the weapon in hand from its bag (Character.Reload)", args =>
        {
            var c = args.Count > 0 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : null;
            return c == null ? "none" : "reload " + c.Name + ": " + c.Reload();
        });
        // A change inside an item (as a shot fired or wear would be): a value kept on the character's primary weapon, else
        // its bag's first item.
        Commands.Add(this, "wt.itemmark", "wt.itemmark <name> <value>: a value kept on that character's primary weapon (else its first bag item)", args =>
        {
            var c = args.Count > 1 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : null;
            var item = c == null ? null : c.Equipment[EquipSlot.PrimaryWeapon] ?? c.Inventory.Items.FirstOrDefault();
            if (item == null) return "none";
            item.SetValue(this, "wt_mark", args[1]);
            return "marked " + item.Name + " " + args[1];
        });
        Commands.Add(this, "wt.itemmarkof", "wt.itemmarkof [name]: the value wt.itemmark kept (any item of the character's)", args =>
        {
            var c = args.Count > 0 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : World.Player;
            if (c == null) return "none";
            var item = c.Inventory.Items.Concat(c.Equipment.All.Values).FirstOrDefault(i => i.GetValue(this, "wt_mark") != null);
            return "mark " + (item == null ? "(none)" : item.Name + " " + item.GetValue(this, "wt_mark"));
        });
        Commands.Add(this, "wt.ap", "wt.ap <name>: that fighter's AP (as the combat panel shows it)", args =>
        {
            var c = args.Count > 0 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : World.Player;
            return c == null ? "none" : "ap " + c.Name + " " + Combat.ActionPoints(c);
        });
        // As Co-op's ABILITY does for a joiner's item used on an object: the item's ability, the object by its id.
        Commands.Add(this, "wt.useon", "wt.useon <name> <item code> <entity id start>: that character uses the item's ability on that object (a door...)", args =>
        {
            var c = args.Count > 2 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : null;
            var item = c == null ? null : c.Inventory.Items.FirstOrDefault(i => i.Code == args[1]);
            if (item == null) return "no such item";
            var id = World.Doors.Select(d => d.EntityId).Concat(World.Containers.Select(b => b.EntityId)).FirstOrDefault(x => x.StartsWith(args[2]));
            var target = id == null ? null : World.ByEntityId(id);
            if (target == null) return "no such object";
            return "useon " + item.Name + " (" + item.AbilityId + ") on " + id.Substring(0, 8) + ": " + c.UseAbility(item.AbilityId, item.Id, target);
        });
        Commands.Add(this, "wt.skillof", "wt.skillof <name> <skill> <n>: that character's base points in a game skill", args =>
        {
            var c = args.Count > 2 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : null;
            if (c == null) return "none";
            c.SetBaseSkill(args[1], int.Parse(args[2]));
            return "skill " + c.Name + " " + args[1] + " " + c.Skill(args[1]);
        });
        ItemMoves.Moving.Add(this, m => Log.Info("moving " + m.Item.Name + ": " + m.From + " -> " + m.To));
        Commands.Add(this, "wt.places", "wt.places [name]: the places in that character's inventory window (ItemMoves.Places)", args =>
        {
            var c = args.Count > 0 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : World.Player;
            if (c == null) return "none";
            return "places " + c.Name + ": " + string.Join("; ", ItemMoves.Places(c).Select(kv => kv.Key + (kv.Value == null ? "" : " = " + kv.Value.Name)).ToArray());
        });
        Commands.Add(this, "wt.moveplace", "wt.moveplace <name> <n>: the item in gear or quick slot n to the bag, by the key ItemMoves.Places gives (\"slot:<n> <name>\")", args =>
        {
            var c = args.Count > 1 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : null;
            if (c == null) return "none";
            var place = ItemMoves.Places(c).FirstOrDefault(p => p.Key.StartsWith("slot:" + args[1] + " "));
            if (place.Key == null) return "no slot " + args[1];
            var why = ItemMoves.MoveAs(c, place.Key, "bag");
            return "moveplace " + c.Name + " " + place.Key + " (" + (place.Value == null ? "empty" : place.Value.Code) + ") -> bag: " + (why ?? "done");
        });
        Commands.Add(this, "wt.moveas", "wt.moveas <name> <from> <to>: that character moves an item as the player's drag would (ItemMoves.MoveAs)", args =>
        {
            var c = args.Count > 2 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : null;
            if (c == null) return "none";
            var why = ItemMoves.MoveAs(c, args[1], args[2]);
            return "moveas " + c.Name + " " + args[1] + " -> " + args[2] + ": " + (why ?? "done");
        });
        Commands.Add(this, "wt.statsof", "wt.statsof [name]: level, XP, unspent points, skills with points, feats", args =>
        {
            var c = args.Count > 0 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : World.Player;
            if (c == null) return "none";
            return "stats " + c.Name + ": level " + c.Level + ", xp " + c.Xp + ", left " + c.AbilityPoints + "/" + c.SkillPoints + "/" + c.FeatPoints
                + "; skills " + string.Join(",", c.SkillNames.Where(n => c.BaseSkill(n) > 0).Select(n => n + " " + c.BaseSkill(n)).ToArray())
                + "; feats " + string.Join(",", c.Feats.ToArray());
        });
        // On the level-up screen: every point spent (skills 5 at a time in list order, abilities on the first, a feat
        // from the list), then Accept, as a player would.
        Commands.Add(this, "wt.spendall", "wt.spendall: on the level-up screen, spend every point (skills in list order, then a feat) and accept", args =>
        {
            var c = CharacterCreation.LevelUpScreen;
            if (c == null) return "no level-up screen";
            foreach (var a in c.AbilityNames) while (c.AbilityPoints > 0 && c.RaiseAbility(a)) { }
            foreach (var n in c.SkillNames) { if (c.SkillPoints <= 0) break; for (int k = 0; k < 5 && c.SkillPoints > 0; k++) if (!c.RaiseSkill(n)) break; }
            while (c.FeatPoints > 0) { var f = c.FeatsAvailable.FirstOrDefault(); if (f == null || !c.TakeFeat(f)) break; }
            c.Refresh();
            var left = c.AbilityPoints + "/" + c.SkillPoints + "/" + c.FeatPoints;
            c.Accept();
            return "spent, left " + left;
        });
        Commands.Add(this, "wt.locks", "wt.locks: locked doors near the player: id, tile, kind, difficulty, pickable, guarded", args =>
        {
            var p = World.Player.Position;
            Log.Info("locks: " + string.Join("; ", World.Doors.Where(d => d.IsLocked && Math.Abs(d.Position.X - p.X) + Math.Abs(d.Position.Y - p.Y) < 40)
                .Select(d => { var l = d.Lock; return d.EntityId.Substring(0, 8) + " @" + (int)d.Position.X + "," + (int)d.Position.Y + (l == null ? " (no lock)" : " " + l.Kind + " " + l.Difficulty + (l.Pickable ? "" : " key-only") + (l.Guarded ? " guarded" : "")); })
                .Concat(World.Containers.Where(b => b.Lock != null && b.Lock.IsLocked).Select(b => { var l = b.Lock; return b.EntityId.Substring(0, 8) + " " + b.Name + " @" + (int)b.Position.X + "," + (int)b.Position.Y + " " + l.Kind + " " + l.Difficulty + (l.Pickable ? "" : " key-only") + (l.Guarded ? " guarded" : ""); })).ToArray()));
            return "locks";
        });
        Notify.FeedLineAdded.Add(this, e => { var l = e.Line; if (l.Text != null && l.Text.StartsWith("Item ")) Log.Info("feed line: " + l.Text); });
        Commands.Add(this, "wt.objs", "wt.objs: objects with a switch or a lock: id, name, switch, locked (World.Objects)", args =>
        {
            Log.Info("objs: " + string.Join("; ", World.Objects.Select(o => o.EntityId.Substring(0, 8) + " " + o.Name + (o.HasSwitch ? (o.SwitchOn ? " on" : " off") : "") + (o.Lock != null ? (o.Lock.IsLocked ? " locked" : " open") : "")).ToArray()));
            return "objs";
        });
        Commands.Add(this, "wt.objremove", "wt.objremove <id start>: take an object off the map (as destroyed)", args =>
        {
            var id = World.ObjectIds.FirstOrDefault(x => args.Count > 0 && x.StartsWith(args[0]));
            var o = id == null ? null : World.ObjectById(id);
            return o == null ? "none" : "removed " + o.Name + ": " + o.Remove();
        });
        Commands.Add(this, "wt.switch", "wt.switch <id start>: flip that object's switch (WorldObject.SetSwitch: the game's own toggle)", args =>
        {
            var o = World.Objects.FirstOrDefault(x => args.Count > 0 && x.EntityId.StartsWith(args[0]) && x.HasSwitch);
            return o == null ? "none" : "switch " + o.Name + ": " + o.SetSwitch(!o.SwitchOn) + ", now " + (o.SwitchOn ? "on" : "off");
        });
        Commands.Add(this, "wt.objcount", "wt.objcount: how many non-character objects the zone has", args => "objects " + World.ObjectIds.Count);
        // As Co-op's CRAFT on the host: wt.craftas <name> <blueprint id> <slot=item code>... (Crafting.CraftAs).
        Commands.Add(this, "wt.craftas", "wt.craftas <name> <blueprint id> <slot=item code>...: that character crafts as the crafting window would (Crafting.CraftAs)", args =>
        {
            var c = args.Count > 1 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : null;
            if (c == null) return "none";
            var comps = new System.Collections.Generic.Dictionary<string, string>();
            foreach (var a in args.Skip(2)) { var i = a.IndexOf('='); if (i <= 0) continue; var item = c.Inventory.Items.FirstOrDefault(x => x.Code == a.Substring(i + 1)); if (item != null) comps[a.Substring(0, i).Replace('_', ' ')] = ItemMoves.KeyOf(item); }
            var why = Crafting.CraftAs(c, args[1], comps);
            return "craftas " + c.Name + " " + args[1] + ": " + (why ?? "crafted");
        });
        Commands.Add(this, "wt.recipes", "wt.recipes [text]: the game's recipe ids and names (containing text)", args => string.Join("; ", Crafting.All.Where(b => args.Count == 0 || b.Name.Contains(args[0]) || b.Id.Contains(args[0])).Take(20).Select(b => b.Id + "=" + b.Name).ToArray()));
        Commands.Add(this, "wt.use", "wt.use <name> <id start>: that character uses the object (Character.UseObject: walks there and uses it)", args =>
        {
            var c = args.Count > 1 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : null;
            var id = args.Count > 1 ? World.ObjectIds.FirstOrDefault(x => x.StartsWith(args[1])) : null;
            return c == null || id == null ? "none" : "use " + c.Name + " " + id.Substring(0, 8) + ": " + c.UseObject(id);
        });
        Commands.Add(this, "wt.settrap", "wt.settrap <name> <x> <y> [code part]: that character sets its first trap or mine (or the first whose item code contains the part) on a tile (UseAbility)", args =>
        {
            var c = args.Count > 2 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : null;
            var part = args.Count > 3 ? args[3].ToLowerInvariant() : null;
            var t = c == null ? null : c.Inventory.Items.FirstOrDefault(i => i.Code != null && (part != null ? i.Code.ToLowerInvariant().Contains(part) : i.Code.ToLowerInvariant().Contains("trap") || i.Code.ToLowerInvariant().Contains("mine")));
            if (t == null) return "no trap";
            return "settrap " + c.Name + " " + t.Code + " (" + t.AbilityId + "): " + c.UseAbility(t.AbilityId, t.Id, new Microsoft.Xna.Framework.Point(int.Parse(args[1]), int.Parse(args[2])));
        });
        Commands.Add(this, "wt.objnear", "wt.objnear <x> <y> [r]: objects within r tiles (default 1) with ids", args =>
        {
            float x = float.Parse(args[0]), y = float.Parse(args[1]), r = args.Count > 2 ? float.Parse(args[2]) : 1f;
            return string.Join("; ", World.ObjectIds.Select(World.ObjectById).Where(o => o != null && Math.Abs(o.Position.X - x) <= r && Math.Abs(o.Position.Y - y) <= r).Select(o => o.Name + " " + o.EntityId.Substring(0, 8) + " @" + o.Position.X + "," + o.Position.Y).ToArray());
        });
        Commands.Add(this, "wt.objscreen", "wt.objscreen <id start>: where that object is on screen, in pixels (a click there hits it), with its name and lock", args =>
        {
            var id = args.Count == 0 ? null : World.ObjectIds.FirstOrDefault(x => x.StartsWith(args[0]));
            var o = id == null ? null : World.ObjectById(id);
            if (o == null) return "none";
            // Where it was drawn last frame (the middle of its picture), else its map position on screen.
            var drawn = World.ByEntityId(id) == null ? null : World.ByEntityId(id).ScreenBounds;
            var at = World.ToScreen(o.Position);
            var px = drawn != null ? Interface.ToPixels(drawn.Value) : at == null ? (Microsoft.Xna.Framework.Rectangle?)null : Interface.ToPixels(new Microsoft.Xna.Framework.Rectangle((int)at.Value.X, (int)at.Value.Y, 0, 0));
            var l = o.Lock;
            var r = "objscreen " + id.Substring(0, 8) + " " + o.Name + " @" + o.Position.X + "," + o.Position.Y + (l == null ? "" : " " + l.Kind + " " + l.Difficulty + (l.IsLocked ? " locked" : " open")) + ": " + (px == null ? "off screen" : (px.Value.X + px.Value.Width / 2) + " " + (px.Value.Y + px.Value.Height / 2) + (drawn != null ? " (drawn " + px.Value.Width + "x" + px.Value.Height + ")" : " (not drawn: its map position)"));
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.lockjobs", "wt.lockjobs: (a count read from the game's data) how many of the zone's locks have map actions for \"the lock's state changed\", and which", args =>
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            int locks = 0; var with = new System.Collections.Generic.List<string>();
            foreach (var o in World.Objects)
            {
                var l = o.Lock; if (l == null) continue;
                locks++;
                var game = l.GetType().GetField("Game", any).GetValue(l);
                var jobs = game.GetType().GetMethod("l", any, null, Type.EmptyTypes, null).Invoke(game, null) as System.Collections.IList;
                if (jobs != null && jobs.Count > 0) with.Add(o.EntityId.Substring(0, 8) + " " + o.Name + ": " + string.Join(",", jobs.Cast<object>().Select(j => j == null ? "null" : j.GetType().Name).ToArray()));
            }
            var r = "lockjobs: " + locks + " locks, " + with.Count + " with state-changed actions" + (with.Count > 0 ? ": " + string.Join("; ", with.ToArray()) : "");
            Log.Info(r);
            return r;
        });
        Commands.Add(this, "wt.toquick", "wt.toquick <name> <item code>: that item onto the character's quick bar", args =>
        {
            var c = args.Count > 1 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : null;
            var i = c == null ? null : c.Inventory.Items.FirstOrDefault(x => x.Code == args[1]);
            return i == null ? "none" : "toquick " + i.Code + ": " + c.Equipment.ToQuickSlot(i);
        });
        Commands.Add(this, "wt.modoff", "wt.modoff <id>: (main menu) ModLoader.SwitchOff that mod", args =>
        {
            var r = ModLoader.SwitchOff(args[0]);
            Log.Info("modoff " + args[0] + ": " + (r ?? "ok") + ", loaded " + ModLoader.IsLoaded(args[0]));
            return "modoff: " + (r ?? "ok");
        });
        Commands.Add(this, "wt.travelto", "wt.travelto <zone> <entry>: World.Travel there (e.g. lu-southgatestation elevatorEntrance)", args => args.Count < 2 ? "usage" : "travel: " + World.Travel(args[0], args[1]));
        Commands.Add(this, "wt.neutral", "wt.neutral x y <blueprint> [name]: a neutral character at a tile (World.Spawn), named so if a name is given", args =>
        {
            var c = args.Count < 3 ? null : World.Spawn(args[2], int.Parse(args[0]), int.Parse(args[1]), Side.Neutral);
            if (c != null && args.Count > 3) c.Name = args[3];
            Log.Info("neutral at " + (args.Count > 1 ? args[0] + "," + args[1] : "?") + ": " + (c == null ? "none" : c.Name));
            return c == null ? "none" : c.Name;
        });
        Commands.Add(this, "wt.alive", "wt.alive <name>,<name>...: whether each character is in the zone and alive, with its place", args =>
            "alive: " + string.Join("; ", string.Join(" ", args.ToArray()).Split(',').Select(n => n.Trim()).Select(n => { var c = World.Characters.FirstOrDefault(x => x.Name == n); return n + " " + (c == null ? "gone" : c.IsDead ? "dead" : "alive at " + c.Position.X + "," + c.Position.Y + " in " + (c.Area == null ? "?" : c.Area.Name) + " of " + World.ZoneId); }).ToArray()));
        GameEvents.ExpansionsChanged.Add(this, e => Log.Info("expansions changed: in use " + string.Join("+", Expansions.Active.ToArray()) + ", Heavy Duty " + Expansions.HeavyDuty));
        Log.Info("expansions at load: Expedition " + Expansions.Expedition + ", Heavy Duty " + Expansions.HeavyDuty + ", installed " + string.Join("+", Expansions.Installed.ToArray()));
        Commands.Add(this, "wt.expoff", "wt.expoff [ids]: switch these expansions off (main menu only; none: all on)", a => "switched: " + Expansions.SwitchOff(this, a));
        Commands.Add(this, "wt.say", "wt.say <text>: a line in the game's log (Notify.Log)", args => { Notify.Log(string.Join(" ", args), new Microsoft.Xna.Framework.Color(0, 255, 0)); return "said"; });
        Commands.Add(this, "wt.rounds", "wt.rounds [name]: rounds loaded in that character's (or the player's) equipped guns", args =>
        {
            var c = args.Count > 0 ? World.Characters.FirstOrDefault(x => x.Name == args[0]) : World.Player;
            if (c == null) return "none";
            return "rounds " + c.Name + ": " + string.Join(", ", c.Equipment.All.Where(kv => kv.Value.LoadedRounds >= 0).Select(kv => kv.Key + " " + kv.Value.LoadedRounds).ToArray());
        });
        Commands.Add(this, "wt.where", "wt.where", args => { Log.Info("player at " + World.Player.Position); return "where"; });
        Commands.Add(this, "wt.doors", "wt.doors: the doors near the player", args => { var p = World.Player.Position; Log.Info("doors: " + string.Join("; ", World.Doors.Where(d => Math.Abs(d.Position.X - p.X) + Math.Abs(d.Position.Y - p.Y) < 25).Select(d => d.EntityId.Substring(0, 8) + " at " + d.Position + (d.IsOpen ? " open" : " closed") + (d.IsLocked ? " locked" : "")).ToArray())); return "doors"; });
        Commands.Add(this, "wt.exits", "wt.exits: zone exit tiles in this area", args => { Log.Info("exits: " + string.Join(" ", World.ExitTiles.Select(t => t.X + "," + t.Y).ToArray())); return "exits"; });
        Commands.Add(this, "wt.clone", "wt.clone: a copy of the player from a .char, next to it", args =>
        {
            var path = System.IO.Path.Combine(Info.Folder, "clone.char");
            try { if (!World.Player.ExportTo(path)) return "export failed"; } catch (Exception ex) { Log.Info("export: " + (ex.InnerException ?? ex)); return "export threw"; }
            Log.Info("exported " + new System.IO.FileInfo(path).Length + " bytes");
            try { return Clone(path); } catch (Exception ex) { Log.Info("spawn: " + (ex.InnerException ?? ex)); return "spawn threw"; }
        });
        Commands.Add(this, "wt.clonefrom", "wt.clonefrom <path>", args => Clone(args[0]));
        Commands.Add(this, "wt.becomeclone", "wt.becomeclone: the clone becomes the player", args => { var ok = Session.MakePlayer(clone); Log.Info("make player: " + ok + "; player is " + World.Player.Name + " hp " + World.Player.Health); return "ok"; });
        Commands.Add(this, "wt.exit", "wt.exit x y: the player walks to that exit and takes it", args => { var ok = World.Player.TakeExitAt(int.Parse(args[0]), int.Parse(args[1])); Log.Info("take exit: " + ok); return "exit " + ok; });
        Commands.Add(this, "wt.exitoff", "wt.exitoff x y [area]: that exit is switched off, in that area or (none) any (wt.exiton x y [area])", args => { Exits.Disable(this, World.ZoneId, args.Count > 2 ? args[2] : null, int.Parse(args[0]), int.Parse(args[1])); return "off"; });
        Commands.Add(this, "wt.exiton", "wt.exiton x y [area]", args => { Exits.Enable(World.ZoneId, args.Count > 2 ? args[2] : null, int.Parse(args[0]), int.Parse(args[1])); return "on"; });
        Commands.Add(this, "wt.merchants", "wt.merchants: merchants in this zone", args => { Log.Info("merchants: " + string.Join("; ", World.CharactersNear(World.Player.Position, 200).Where(c => c.Merchant != null).Select(c => c.Name + " @" + (int)c.Position.X + "," + (int)c.Position.Y + " (" + c.Merchant.Stock.Count + " items)").ToArray())); return "merchants"; });
        Commands.Add(this, "wt.merchant", "wt.merchant: a merchant (store bigbret) next to the player", args => { var at = World.Player.Position; var t = World.FreeTilesNear((int)at.X, (int)at.Y, 3).Skip(3).FirstOrDefault(); var c = World.Spawn("creatures\\generichumans\\foundryworker", t.X, t.Y, Side.Neutral); c.Name = "Trader"; var shop = c.MakeMerchant("bigbret"); Log.Info("merchant: " + (shop != null) + ", " + (shop == null ? 0 : shop.Stock.Count) + " items"); return "merchant"; });
        Commands.Add(this, "wt.giveto", "wt.giveto <name> <item path> <count>: into that character's bag", args => { var c = World.CharactersNear(World.Player.Position, 200).FirstOrDefault(x => x.Name == args[0]); var ok = c != null && c.Inventory.Add(args[1], int.Parse(args[2])); Log.Info("giveto: " + ok); return "giveto " + ok; });
        Commands.Add(this, "wt.var", "wt.var <name>: log a global variable", args => { var v = Variables.Global.Snapshot(); object o; Log.Info("var " + args[0] + " = " + (v.TryGetValue(args[0], out o) ? o : "(none)")); return "var"; });
        Commands.Add(this, "wt.chat", "wt.chat <name>: the player talks to that character (its own conversation)", args => { var c = World.Characters.FirstOrDefault(x => x.Name == args[0]); return "chat: " + (c != null && World.Player.TalkTo(c)); });
        Commands.Add(this, "wt.toggledoor", "wt.toggledoor <id start>", args => { var d = World.Doors.FirstOrDefault(x => x.EntityId.StartsWith(args[0])); if (d == null) return "none"; d.Toggle(); Log.Info("door " + args[0] + " now " + (d.IsOpen ? "open" : "closed")); return "ok"; });
        Commands.Add(this, "wt.near", "wt.near: characters near the player with map positions and screen boxes", args => { Log.Info("near: " + string.Join("; ", World.CharactersNear(World.Player.Position, 30).Select(c => c.Name + (c.IsDead ? " (dead)" : "") + " at " + c.Position + " screen " + c.ScreenBounds).ToArray())); return "near"; });
        Commands.Add(this, "wt.mark", "wt.mark: markers near and far", args =>
        {
            var at = World.Player.Position;
            Markers.Add(this, "near", World.ZoneId, null, (int)at.X + 3, (int)at.Y + 3, "Near", Microsoft.Xna.Framework.Color.Magenta);
            Markers.Add(this, "far", World.ZoneId, null, (int)at.X + 60, (int)at.Y - 40, "Far", Microsoft.Xna.Framework.Color.Lime);
            Log.Info("markers here: " + string.Join(", ", Markers.Here.Select(m => m.Label + "@" + m.X + "," + m.Y)));
            return "marked";
        });
        CharacterCreation.Exporting.Add(this, e => { CharacterData.Set("exports", CharacterData.Get<double>("exports") + 1); CharacterData.Set("motto", "made in WorksTest"); Log.Info("exporting to " + e.Path); });
        CharacterCreation.Imported.Add(this, e => Log.Info("imported: motto " + CharacterData.Get<string>("motto") + ", exports " + CharacterData.Get<double>("exports")));
        if (System.IO.File.Exists(System.IO.Path.Combine(Info.Folder, "rules.test")))
        {
            CharacterRules.AbilityPointsAtCreation = 8; CharacterRules.AbilityMaxAtCreation = 12; CharacterRules.AbilityMinAtCreation = 1; CharacterRules.SkillPointsAtCreation = 150;
            Log.Info("rules: test rules on");
        }
        luck = CustomStats.AddBaseAbility(this, "luck", "Luck", "Fortune favours you.");
        survival = CustomStats.AddSkill(this, "survival", "Survival", "Foraging, tracking, enduring.", new System.Collections.Generic.Dictionary<string, float> { { "Constitution", 1f }, { "Perception", 0.5f } });
        CustomStats.Changed.Add(this, e => Log.Info("custom stats: Luck " + luck.Value + ", Survival " + survival.Base + " [" + survival.Value + "]"));
        Feats.AddBonuses(this, "nimble", StatBonus.Skill("Stealth", 13));
        Feats.SetRequirements(this, "nimble", new FeatRequirements { Level = 9, Abilities = { ["Agility"] = 12 } });
        Commands.Add(this, "wt.featmod", "wt.featmod", args => { var p = World.Player; Log.Info("feats " + string.Join(",", p.Feats) + "; stealth " + p.Skill("Stealth") + " (base " + p.BaseSkill("Stealth") + "); desc set " + Feats.SetDescription(this, "nimble", "Changed by WorksTest: +13 stealth.")); return "featmod"; });
        Stats.Modify.Add(this, r => { if (statsOn && r.Character.IsPlayer) r.Add(StatBonus.Dodge(7)); });
        Commands.Add(this, "wt.stats", "wt.stats: a skill before/after re-weighting, dodge bonus", args =>
        {
            var p = World.Player;
            var skill = p.SkillNames.FirstOrDefault(n => p.BaseSkill(n) > 0 && n != "Dodge") ?? "Guns";
            Log.Info("stats before: " + string.Join(", ", p.SkillNames.Where(n => p.BaseSkill(n) > 0).Select(n => n + " " + p.BaseSkill(n) + "->" + p.Skill(n))) + "; Int " + p.Ability("Intelligence") + "; defense dodge " + p.Defense.Dodge);
            Stats.Refresh(p);
            Log.Info("stats plain rebuild: defense dodge " + p.Defense.Dodge + ", " + skill + " " + p.Skill(skill));
            Skills.SetAbilities(this, skill, new System.Collections.Generic.Dictionary<string, float> { { "Intelligence", 2f } });
            statsOn = true;
            Stats.Refresh(p);
            Log.Info("stats after: " + skill + " " + p.Skill(skill) + "; defense dodge " + p.Defense.Dodge);
            return "stats";
        });
        Commands.Add(this, "wt.syn", "wt.syn: Stealth gets Melee as a synergy", args =>
        {
            var p = World.Player; var before = p.Skill("Throwing");
            Skills.SetSynergies(this, "Throwing", new System.Collections.Generic.Dictionary<string, float> { { "Melee", 1f } });
            Stats.Refresh(p); Stats.Refresh(p);
            Log.Info("synergy: Throwing " + before + " -> " + p.Skill("Throwing") + " (Melee base " + p.BaseSkill("Melee") + ")");
            return "syn";
        });
        Commands.Add(this, "wt.surv", "wt.surv [n]: show / set Survival", args => { if (args.Count > 0) survival.Base = int.Parse(args[0]); Log.Info("survival now " + survival.Base + " [" + survival.Value + "]"); return "surv"; });
        Commands.Add(this, "wt.setskill", "wt.setskill <name> <n>: a mod skill's points", args => { var sk = CustomStats.Skills.FirstOrDefault(x => x.Name == args[0]); if (sk == null) return "none"; sk.Base = int.Parse(args[1]); Log.Info(sk.Name + " " + sk.Base + " [" + sk.Value + "], Mechanics " + World.Player.Skill("Mechanics")); return "set"; });
        Commands.Add(this, "wt.weapon", "wt.weapon", args => { Log.Info("weapon set: " + (World.Player.UsingSecondaryWeapon ? "secondary" : "primary")); return "w"; });
        Commands.Add(this, "wt.mech", "wt.mech", args => { Log.Info("mechanics " + World.Player.Skill("Mechanics")); return "mech"; });
        Commands.Add(this, "wt.xp", "wt.xp: enough experience for a level", args => { World.Player.GiveXp(5000, "testing"); return "xp"; });
        Commands.Add(this, "wt.gear", "wt.gear: what the player wears and carries", args =>
        {
            var p = World.Player;
            Log.Info("gear: " + string.Join(", ", p.Equipment.All.Select(kv => kv.Key + "=" + kv.Value.Name)) + " | bag: " + string.Join(", ", p.Inventory.Items.Select(i => i.Name + " x" + i.Stacks)));
            return "gear";
        });
        Commands.Add(this, "wt.wear", "wt.wear <name> <item path> [code]: that character puts it on (into its bag first)", args =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == args[0]);
            if (c == null || !c.Inventory.Add(args[1], 1)) return "none";
            var code = args.Count > 2 ? args[2] : null;     // the item code, if known (else the last item in the bag)
            var it = (code == null ? null : c.Inventory.Items.FirstOrDefault(i => i.Code == code)) ?? c.Inventory.Items.LastOrDefault();
            var ok = it != null && c.Equipment.Equip(it);
            Log.Info("wear " + c.Name + " " + args[1] + ": " + ok);
            return "wear " + ok;
        });
        var choices = Dialogs.Add(this, "choices", d => d.Line("start", "Pick one.").Option("First answer.", Dialog.End).Option("Second answer.", Dialog.End));
        Commands.Add(this, "wt.choices", "wt.choices <name>: talking to that character opens a test conversation with two answers", args =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == string.Join(" ", args));
            if (c == null) return "none";
            Dialogs.Override(this, c, choices);
            return "choices for " + c.Name;
        });
        // From then on every line shown is logged with its answers as the window numbers them ("line: ... answers: 1:... | 2:..."),
        // so a script can find the key for an answer by its text.
        bool logLines = false;
        Dialogs.LineShown.Add(this, l =>
        {
            if (!logLines) return;
            Log.Info("line: \"" + (l.Text ?? "").Replace("\r", "").Replace("\n", "/") + "\" answers: " + string.Join(" | ", l.Options.Select((o, n) => (n + 1) + ":" + o.Text + (o.Enabled ? "" : " (greyed)"))));
            Log.Info("line speaker: \"" + l.Speaker + "\"" + (l.SpeakerCharacter == null ? "" : " (" + l.SpeakerCharacter.Name + ")") + ", held by " + (l.Talker == null ? "?" : l.Talker.Name));
        });
        Commands.Add(this, "wt.linelog", "wt.linelog: from now on every conversation line shown is logged with its answers and its speaker's name (as wt.dialogof switches on)", args => { logLines = true; return "lines logged"; });
        Commands.Add(this, "wt.dialogof", "wt.dialogof <name> <dialog>: talking to that character opens that conversation (a game dialog's path, e.g. characters\\bigbret1, or a mod's full name); shown lines are logged with their answers", args =>
        {
            var c = args.Count < 2 ? null : World.Characters.FirstOrDefault(x => x.Name == args[0]);
            if (c == null) return "none";
            logLines = true;
            Dialogs.Override(this, c, args[1]);
            Log.Info("dialogof: " + c.Name + " -> " + args[1]);
            return "dialog of " + c.Name + ": " + args[1];
        });
        Commands.Add(this, "wt.opentrade","wt.opentrade <name>: the player trades with that merchant (Trade.Open)", args =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == string.Join(" ", args));
            return c != null && Trade.Open(c) ? "trading with " + c.Name : "can't trade";
        });
        Commands.Add(this, "wt.unwear", "wt.unwear <name> <slot>: that character takes off what's in the slot (Armor, Helmet...)", args =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == args[0]); EquipSlot slot;
            if (c == null || args.Count < 2 || !Enum.TryParse(args[1], out slot)) return "wt.unwear <name> <slot>";
            var it = c.Equipment.Unequip(slot);
            Log.Info("unwear " + c.Name + " " + slot + ": " + (it == null ? "nothing" : it.Code));
            return it == null ? "nothing" : "off: " + it.Code;
        });
        Commands.Add(this, "wt.closetrade", "wt.closetrade: closes the barter window (Trade.Close)", args =>
        {
            try { return Trade.Close() ? "closed" : "none open"; }
            catch (Exception ex) { Log.Info("closetrade: " + ex); return "failed"; }
        });
        Commands.Add(this, "wt.tomenu", "wt.tomenu: Session.QuitToMainMenu", args => Session.QuitToMainMenu() ? "quitting" : "not in a game");
        Commands.Add(this, "wt.endgame", "wt.endgame: Session.EndGame (only where no game is running: the main menu)", args => World.Player != null ? "in a game: not called" : "endgame: " + Session.EndGame());
        Commands.Add(this, "wt.questcase", "wt.questcase: a stock quest not yet started, started by its id in upper case: Quests.State by any case, then failed by the upper-case id", args =>
        {
            var q = Quests.All.FirstOrDefault(x => !x.FromMod && x.Id != x.Id.ToUpperInvariant() && Quests.State(x.Id) == QuestState.NotStarted);
            if (q == null) return "no quest";
            string up = q.Id.ToUpperInvariant(), low = q.Id.ToLowerInvariant();
            bool started = Quests.Start(up, false);
            var line = "questcase " + q.Id + ": started " + started + ", state " + Quests.State(q.Id) + "/" + Quests.State(up) + "/" + Quests.State(low)
                + ", journal entries " + Quests.Active.Count(x => string.Equals(x, q.Id, StringComparison.OrdinalIgnoreCase)) + " named " + string.Join(",", Quests.Active.Where(x => string.Equals(x, q.Id, StringComparison.OrdinalIgnoreCase)))
                + "; fail " + Quests.Fail(up, false) + ", state " + Quests.State(q.Id) + "/" + Quests.State(up);
            Log.Info(line);
            return line.Substring(line.IndexOf(':') + 2);
        });
        Commands.Add(this, "wt.bagof", "wt.bagof <name>: that character's bag and equipment (item codes)", args =>
        {
            var c = World.Characters.FirstOrDefault(x => x.Name == string.Join(" ", args));
            if (c == null) return "none";
            var bag = c.Inventory.Items.Select(i => i.Code + " x" + i.Stacks + (i.IsQuestItem ? " (quest)" : "")).OrderBy(x => x).ToList();
            var worn = c.Equipment.All.Select(kv => kv.Key + "=" + (kv.Value == null ? "-" : kv.Value.Code)).OrderBy(x => x).ToList();
            Log.Info("bagof " + c.Name + ": " + bag.Count + " items, money " + c.Inventory.Money + "; worn " + string.Join(", ", worn.ToArray()) + "; bag " + string.Join(", ", bag.ToArray()));
            return bag.Count + " items";
        });
        Commands.Add(this, "wt.bag", "wt.bag: the bag's item codes", args => { var t = string.Join(", ", World.Player.Inventory.Items.Select(i => i.Code + " x" + i.Stacks)); Log.Info("bag: " + t); return t; });
        Commands.Add(this, "wt.hold", "wt.hold: NPCs other than rathounds end their turns; spawns a rathound", args =>
        {
            aiHold = true; Commands.CloseConsole();
            var pp = World.Player.Position; var t = World.FreeTilesNear((int)pp.X, (int)pp.Y, 6).Skip(10).FirstOrDefault();
            return "rathound: " + World.Spawn("creatures\\rathound", t.X, t.Y, Side.Hostile);
        });
        GameEvents.ZoneLoaded.Add(this, e =>
        {
            var auto = System.IO.Path.Combine(Info.Folder, "autorun.txt");
            if (!System.IO.File.Exists(auto)) return;
            foreach (var line in System.IO.File.ReadAllLines(auto)) if (line.Trim().Length > 0) autorun.Enqueue(line.Trim());
            System.IO.File.Delete(auto);
        });
        // autorun.txt: console lines, run once the zone is loaded; "wait <seconds>" pauses (game time keeps going).
        GameEvents.Update.Add(this, e =>
        {
            // Also picked up mid-game (checked once a second), for test steps after the load.
            if ((autoPoll -= e.Seconds) <= 0 && World.Player != null)
            {
                autoPoll = 1;
                var auto = System.IO.Path.Combine(Info.Folder, "autorun.txt");
                if (System.IO.File.Exists(auto)) { foreach (var line in System.IO.File.ReadAllLines(auto)) if (line.Trim().Length > 0) autorun.Enqueue(line.Trim()); System.IO.File.Delete(auto); }
            }
            // menurun.txt: the same, picked up on the main menu (no game loaded).
            if (World.Player == null && (menuPoll -= e.Seconds) <= 0)
            {
                menuPoll = 1;
                var menu = System.IO.Path.Combine(Info.Folder, "menurun.txt");
                if (System.IO.File.Exists(menu)) { foreach (var line in System.IO.File.ReadAllLines(menu)) if (line.Trim().Length > 0) autorun.Enqueue(line.Trim()); System.IO.File.Delete(menu); }
            }
            if (autoWait > 0) { autoWait -= e.Seconds; return; }
            while (autorun.Count > 0)
            {
                var line = autorun.Dequeue();
                Log.Info("autorun: " + line);
                if (line.StartsWith("wait ")) { autoWait = double.Parse(line.Substring(5), System.Globalization.CultureInfo.InvariantCulture); return; }
                Commands.Execute(line);
            }
        });
        Trade.Opening.Add(this, e => { if (block) { e.Cancel(); Log.Info("blocked trade with " + e.Merchant); } });
        Containers.Opening.Add(this, e => { if (block) { e.Cancel(); Log.Info("blocked container"); } });
        Combat.WeaponSwitching.Add(this, e => { Log.Info("weapon switch: " + e.Character.Name + " to " + (e.ToSecondary ? "secondary" : "primary") + " (now " + (e.Character.UsingSecondaryWeapon ? "secondary" : "primary") + ")"); if (block && e.Character.IsPlayer) e.Cancel(); });
        Crafting.Attempting.Add(this, e => { if (block) { e.Cancel(); Log.Info("blocked crafting " + (e.Recipe == null ? "?" : e.Recipe.Name)); } });
        Equipment.Equipping.Add(this, e => { if (block) { e.Cancel(); Log.Info("blocked equipping " + e.Item.Name); } });
        Zones.Leaving.Add(this, e => { if (!e.IsPlayer) return; Log.Info((e.Cancelled ? "leaving refused (by an earlier handler): " : "leaving ") + e.From + " for " + e.To + "/" + e.Entry); if (block) { e.Cancel(); Log.Info("blocked leaving"); } });
        Commands.Add(this, "wt.travel", "wt.travel: World.Travel to lu-c1b", args => "travel: " + World.Travel("lu-c1b", "entry"));
        Dialogs.Starting.Add(this, e => { if (block) { e.Cancel(); Log.Info("blocked dialog " + e.Name); } });
        Commands.Add(this, "wt.block", "wt.block: refuse trades, containers, dialogs", args => { block = true; return "blocking"; });
        Commands.Add(this, "wt.unblock", "wt.unblock: stop refusing", args => { block = false; return "not blocking"; });
        Commands.Add(this, "wt.openbox", "wt.openbox <id start>: the player opens that container (Container.Open)", args =>
        {
            var box = args.Count < 1 ? null : World.Containers.FirstOrDefault(c => c.EntityId.StartsWith(args[0]));
            return box == null ? "no such container" : "openbox: " + box.Open();
        });
        Commands.Add(this, "wt.despawnplaced", "wt.despawnplaced <placement id>: World.Despawn on that placement's character", args =>
        {
            var c = args.Count < 1 ? null : World.Placed(args[0]);
            return c == null ? "not there" : "despawn: " + World.Despawn(c);
        });
        Commands.Add(this, "wt.placed", "wt.placed <placement id>: whether that placement's character is in the world", args => "placed " + (args.Count > 0 ? args[0] : "?") + ": " + (args.Count > 0 && World.Placed(args[0]) != null));
        Commands.Add(this, "wt.uiclose", "wt.uiclose: the widgets window, then closed", args =>
        {
            var win = Ui.Window(this, "widgets2", "Widgets", 520, 300);
            var list = Ui.List(200, 200, 20); list.Items = Enumerable.Range(1, 30).Select(i => "Row " + i).ToList(); list.Selected.Add(this, e => Log.Info("closed list selected " + e.Selection));
            Ui.Add(win, list.View, 120, win.Top + 4);
            win.Close();
            return "closed";
        });
        Commands.Add(this, "wt.ui", "wt.ui: a window with the UI widgets", args =>
        {
            var win = Ui.Window(this, "widgets", "Widgets", 520, 300);
            Ui.Add(win, Ui.Image(Assets.Texture(this, "art/pic.png"), 96, 96), 10, win.Top + 4);
            var list = Ui.List(200, 200, 20); list.Items = Enumerable.Range(1, 30).Select(i => "Row " + i).ToList(); list.Selected.Add(this, e => Log.Info("list selected " + e.Selection));
            Ui.Add(win, list.View, 120, win.Top + 4);
            var slider = Ui.Slider(160, 0, 100, 25); slider.Step = 5; slider.Changed.Add(this, s => Log.Info("slider " + s.Value));
            Ui.Add(win, slider.View, 340, win.Top + 30);
            var choice = Ui.Choice(160, new[] { "Easy", "Normal", "Hard" }, 1); choice.Changed.Add(this, c => Log.Info("choice " + c.Index));
            Ui.Add(win, choice.View, 340, win.Top + 70);
            var b = Ui.Button("Hover me", () => { }); Ui.Tooltip(b, "A tooltip from a mod, wrapped if it is long enough to need it.");
            Ui.Add(win, b, 340, win.Top + 110);
            return "window";
        });
        // menus.sh: an element with a tooltip in a game window that the game closes itself. The game's closing takes a
        // window off its screen but leaves its Parent set; such an element counted as shown and its tooltip came up
        // where the window had been (the Escape menu's rows did that). Kept here, so it isn't collected first.
        Commands.Add(this, "wt.staletip", "wt.staletip [check]: (tests) the inventory opened with an element with a tooltip in it (logs its middle); check: is it shown", args =>
        {
            if (args.Count > 0) { var r0 = "stale tip: shown " + (staleTip != null && Ui.IsShown(staleTip)) + ", hot " + (staleTip != null && Ui.IsHot(staleTip)); Log.Info(r0); return r0; }
            if (!Windows.Open(Window.Inventory)) return "stale tip: inventory not opened";
            var inv = Windows.OpenWindows.FirstOrDefault(w => w.Kind == Window.Inventory);
            if (inv == null) return "stale tip: no inventory";
            staleTip = Ui.Custom(120, 60, c => c.Fill(c.Bounds, Microsoft.Xna.Framework.Color.DarkSlateGray));
            Ui.Tooltip(staleTip, "WT stale tip");
            Ui.Add(inv.Element, staleTip, 40, inv.TitleHeight + 120);
            Commands.CloseConsole();
            var b = staleTip.Bounds;
            var r = "stale tip at " + (b.X + b.Width / 2) + "," + (b.Y + b.Height / 2) + ", shown " + Ui.IsShown(staleTip);
            Log.Info(r); return r;
        });
        Commands.Add(this, "wt.drag", "wt.drag [where]: (tests) a window at 200,150 made draggable by its title bar (Ui.Draggable); where: its place now", args =>
        {
            if (args.Count > 0) return dragWindow == null ? "no window" : "drag window at " + dragWindow.X + "," + dragWindow.Y;
            dragWindow = Ui.Window(this, "dragtest", "Drag me", 300, 160);
            Ui.Move(dragWindow, 200, 150);
            var d = Ui.Draggable(dragWindow);
            d.Moved.Add(this, m => Log.Info("drag: moved from " + m.From.X + "," + m.From.Y + " to " + m.To.X + "," + m.To.Y + ", dragging " + m.Draggable.Dragging));
            Commands.CloseConsole();
            var b = dragWindow.Bounds;
            Log.Info("drag: window at " + dragWindow.X + "," + dragWindow.Y + ", title bar " + b.X + "," + b.Y + " " + (b.Width - dragWindow.TitleHeight) + "x" + dragWindow.TitleHeight
                + ", the same draggable again " + (Ui.Draggable(dragWindow) == d));
            return "window";
        });
        Commands.Add(this, "wt.lever", "wt.lever: the player uses the test lever", args => { Commands.CloseConsole(); return "use: " + World.Use(World.Player, "wt_lever"); });
        Commands.Add(this, "wt.glow", "wt.glow: the test status on the player", args => { glow.Apply(World.Player, 40); Commands.CloseConsole(); Log.Info("agility after glow: " + World.Player.Ability("Agility")); return "glow on: " + glow.Has(World.Player); });
        glow.Ticked.Add(this, t => Log.Info("glow tick on " + t.Character.Name + " (" + t.Stacks + ")"));
        RollsTest();
        ActorsTest();
        DialogCraftTest();
        ExtrasTest();
        PlumbingTest();
        NoiseTest();
        KFixTest();
        CoverTest();
        ExamplesTest();
        LoaderTest();
        HooksTest();
        GameEvents.ZoneLoaded.Add(this, e =>
        {
            var pp = World.Player.Position; int px = (int)pp.X, py = (int)pp.Y;
            if (trigger != null) trigger.Remove();
            trigger = Triggers.Add(this, e.Zone, null, new Microsoft.Xna.Framework.Rectangle(px - 1, py - 1, 3, 3), who => Log.Info("trigger: entered by " + who.Name), who => Log.Info("trigger: left by " + who.Name));
            var t = World.FreeTilesNear(px, py, 4).Skip(3).FirstOrDefault();
            World.Place(this, new Placement { Id = "wt_lever", Zone = e.Zone, Area = World.Player.Area.Name, X = t.X, Y = t.Y, Blueprint = "objects\\devices\\lever", OnUse = who => Log.Info("lever used by " + (who == null ? "?" : who.Name)) });
        });
        var song = Music.Add(this, "workstest", "music/test.ogg");     // "workstest/workstest"
        Music.Choosing.Add(this, c => { if (musicOn) c.Song = song; });
        Items.EditTooltip(this, tip => { tip.AddSeparator(); tip.AddValue("Works", tip.Item.Code + (tip.InTrade ? " (trade)" : "")); });
        Log.Info("translation: " + T("hello", "player") + " / missing: " + T("nope"));
        Mods.Provide(this, new TestApi());
        GameEvents.GameLoaded.Add(this, e => Log.Info("order: last"), HookOrder.Last);
        GameEvents.GameLoaded.Add(this, e => Log.Info("order: first"), HookOrder.First);
        GameEvents.GameLoaded.Add(this, e => Log.Info("save data counter after load: " + SaveData.Get("counter", 0) + ", list " + string.Join("|", ((System.Collections.IEnumerable)(SaveData.Get("list") ?? new object[0])).Cast<object>())));
        GameEvents.Update.Add(this, e => { if (failNow) { failNow = false; throw new InvalidOperationException("test failure"); } });
        GameEvents.GameTimeAdvanced.Add(this, e => { gameTime += e.Elapsed; });
        Items.Using.Add(this, u => { Log.Info("using " + u.Item + " (" + u.Action + ") by " + (u.Character == null ? "?" : u.Character.Name) + (blockUse ? ": blocked" : "")); if (blockUse) u.Cancel(); });
        Items.Used.Add(this, u => Log.Info("used " + u.Item.Name + " by " + (u.Character == null ? "?" : u.Character.Name) + " on " + (u.Target ?? "nothing")));
        Crafting.Crafted.Add(this, c => Log.Info("crafted " + (c.Recipe == null ? "?" : c.Recipe.Name) + ": " + string.Join(", ", c.Items.Select(i => i.ToString()))));
        Stealing.Stolen.Add(this, t => Log.Info("stole " + t.Item + " from " + (t.Victim == null ? "?" : t.Victim.Name)));
        Stealing.Caught.Add(this, t => Log.Info("caught stealing from " + (t.Victim == null ? "?" : t.Victim.Name)));
        Stealing.ModifySuspicion.Add(this, t => { if (++suspicions % 60 == 1) Log.Info("suspicion for " + t.Item + ": " + t.Suspicion.ToString("0.00")); });
        if (System.IO.File.Exists(System.IO.Path.Combine(Info.Folder, "art", "menu.png"))) MainMenu.SetBackground(this, "art/menu.png");
        if (System.IO.File.Exists(System.IO.Path.Combine(Info.Folder, "art", "bandage.png"))) Icons.SetItemIcon(this, "med.bandage", "art/bandage.png");
        Stealth.ModifyInstant.Add(this, d => { if (++instants % 20 == 1) Log.Info("instant check: detection " + d.ObserverDetection + " vs stealth " + d.TargetStealth + ": " + d.Instant + " (overridden to false)"); d.Instant = false; });
        Stealth.ModifyDetection.Add(this, d => { if (++detections % 20 == 1) Log.Info("detection of " + (d.Target == null ? "?" : d.Target.Name) + ": detection " + d.ObserverDetection + " vs stealth " + d.TargetStealth + ", " + d.Distance.ToString("0.0") + "/" + d.SightRange.ToString("0") + " tiles, angle " + d.Angle.ToString("0") + ", light " + d.Light.ToString("0.00") + ", rate " + d.Rate.ToString("0.000")); });
        Containers.Opened.Add(this, e => Log.Info("container opened by " + (e.Character == null ? "?" : e.Character.Name) + (e.FirstTime ? " (first time)" : "") + ": " + string.Join(", ", e.Container.Items.Select(i => i.ToString()))));
        Containers.ItemTaken.Add(this, e => Log.Info("taken " + e.Item + " by " + (e.Character == null ? "?" : e.Character.Name)));
        Loot.Generated.Add(this, t => { Log.Info("loot rolled for " + (t.Character != null ? t.Character.Name : "a container") + ": " + string.Join(", ", t.Added.Select(i => i.ToString()))); if (t.Container != null) t.Add("currency\\StygianCoin", 7); });
        Locks.ModifyAttempt.Add(this, a => { Log.Info("lock attempt " + a.Kind + " skill " + a.Skill + "+" + a.ToolBonus + " vs " + a.Lock.Difficulty); a.Bonus += 50; });
        Locks.Attempted.Add(this, a => Log.Info("lock attempt " + (a.Success ? "opened" : "failed") + (a.Character == null ? "" : " (by " + a.Character.Name + ")")));
        Dialogs.Patch(this, "characters\\bigbret1", p =>
        {
            // By the node's GUID (works.dialog characters\bigbret1); the text fallback would be p.AddOption("passed all the tests", ...).
            p.AddOption("02cebdc9-6435-403b-9b92-5665ba71e8f6", "[Works] Heard anything odd lately?", "odd");
            p.Line("odd", "Odd? Some fella swears a mod framework rewired this whole station.", Outcome.SetFlag("wt_patch_seen"))
                .Option("Interesting. Anyway...", "@")
                .Option("Bye.", Dialog.End);
        });
        ContentPack.AddCondition(this, "WorksTest.always", args => () => args.Bool("WorksTest.always"));
        ContentPack.AddEffect(this, "WorksTest.log", args => { var text = args.Text("WorksTest.log"); return () => Log.Info(text); });
        Equipment.Equipped.Add(this, e => Log.Info("equipped " + e.Item.Name + " on " + e.Character.Name));
        Equipment.Unequipped.Add(this, e => Log.Info("unequipped " + e.Item.Name + " from " + e.Character.Name));
        GameEvents.Update.Add(this, e =>
        {
            if (Input.Typing) return;     // the console or a text box has the keyboard
            var p = World.Player;
            if (p == null || !Input.Pressed(Keys.OemQuotes)) return;
            p.Inventory.AddMoney(20);
            Log.Info("gave 20 charons: now " + p.Inventory.Money + ", HP " + p.Health + "/" + p.MaxHealth + ", level " + p.Level + ", XP " + p.Xp
                + ", Strength " + p.Ability("Strength") + ", Persuasion " + p.Skill("Persuasion") + ", feats " + string.Join(",", p.Feats));
        });
        GameEvents.Update.Add(this, e =>
        {
            if (Input.Typing) return;     // the console or a text box has the keyboard: no test hotkeys
            var p = World.Player;
            if (p == null) return;
            if (Input.Pressed(Keys.N))
            {
                var eq = World.Player.Equipment;
                Log.Info("gear: " + string.Join(", ", eq.All.Select(kv => kv.Key + "=" + kv.Value.Name)) + "; quick: " + string.Join(", ", eq.QuickSlots.Select(i => i == null ? "-" : i.Name)));
                var armor = eq.Unequip(EquipSlot.Armor);
                Log.Info("took off " + (armor == null ? "nothing" : armor.Name) + "; put back: " + (armor != null && eq.Equip(World.Player.Inventory.Items.First(i => i.Code == armor.Code))));
            }
            if (Input.Pressed(Keys.V)) { var inv = World.Player.Inventory; inv.Add("armor\\jkktacticalvest", 1); var vest = inv.Items.FirstOrDefault(i => i.Code == "jkkTacticalVest"); Log.Info("vest on: " + (vest != null && World.Player.Equipment.Equip(vest))); }
            if (Input.Pressed(Keys.X)) Log.Info("xp " + World.Player.Xp + " (oddity " + Progression.UsesOdditySystem + "), level " + World.Player.Level + "; next levels cost " + string.Join(", ", Enumerable.Range(2, 5).Select(l => l + ":" + Progression.XpFor(l))));
            if (Input.Pressed(Keys.B) && !Input.Down(Keys.LeftControl)) { var lines = Dialogs.StockLines("characters\\bigbret1"); Log.Info("bigbret1: " + lines.Count + " lines"); foreach (var l in lines.Take(12)) Log.Info("  | " + l.Replace("\n", " ").Substring(0, Math.Min(90, l.Length))); }
            if (Input.Pressed(Keys.H) && !Input.Down(Keys.LeftControl)) Log.Info("bret dialog with the merchant: " + Dialogs.Start(World.Placed("workstest_merchant"), "characters\\bigbret1"));
            if (Input.Pressed(Keys.C) && Input.Down(Keys.LeftShift))
            {
                var pp = World.Player.Position;
                var all = World.Containers.OrderBy(c => Microsoft.Xna.Framework.Vector3.Distance(c.Position, pp)).ToList();
                Log.Info(all.Count + " containers; nearest: " + string.Join("; ", all.Take(4).Select(c => c.Position + " " + c.Items.Count + " items" + (c.Lock != null ? " lock " + c.Lock.Kind + " " + c.Lock.Difficulty + (c.Lock.IsLocked ? " locked" : "") : ""))));
                if (Input.Down(Keys.LeftControl)) { var locked = all.FirstOrDefault(c => c.Lock != null && c.Lock.IsLocked && c.Lock.Difficulty > 0); if (locked != null) Log.Info("pick the lock at " + locked.Position + ": " + locked.Lock.TryPick(World.Player) + ", still locked: " + locked.Lock.IsLocked); }
                if (all.Count > 0) { if (all[0].Items.Count == 0) { all[0].Add("currency\\StygianCoin", 3); all[0].Add("consumables\\medicine\\bandage", 2); } Log.Info("open nearest: " + all[0].Open()); }
            }
            if (Input.Pressed(Keys.S) && Input.Down(Keys.LeftControl)) Log.Info("sneak: " + StatusEffects.Apply(World.Player, "stealthMode", 0));
            if (Input.Pressed(Keys.T) && Input.Down(Keys.LeftControl)) Log.Info("pit master: " + Dialogs.Start(World.Placed("pit_master"), "thepit/master"));
            if (Input.Pressed(Keys.H) && Input.Down(Keys.LeftControl)) { var h = World.Hovered; Log.Info("hovered: " + (h == null ? "nothing" : h.Name + " at " + h.Position) + ", mouse " + Input.Mouse); }
            if (Input.Pressed(Keys.L) && Input.Down(Keys.LeftControl)) { System.IO.File.WriteAllLines(System.IO.Path.Combine(Info.Folder, "loaded.txt"), Assets.Loaded); Log.Info("loaded textures: " + Assets.Loaded.Count); }
            if (Input.Pressed(Keys.E) && Input.Down(Keys.LeftControl)) foreach (var n in new[] { "icons\\systembar", "icons\\meds", "gui\\textures\\systembar", "Portraits\\Male\\ag1_l", "Locale\\Creatures\\pl_ds\\id" }) Log.Info("export " + n + ": " + Assets.Export(n, System.IO.Path.Combine(Info.Folder, "export", n.Replace('\\', '_') + ".png")));
            if (Input.Pressed(Keys.B) && Input.Down(Keys.LeftControl)) Log.Info("bandage: " + World.Player.Inventory.Add("consumables\\medicine\\bandage", 3));
            if (Input.Pressed(Keys.W) && Input.Down(Keys.LeftControl)) { World.Player.Health = World.Player.MaxHealth / 2; Log.Info("wounded to " + World.Player.Health); }
            if (Input.Pressed(Keys.Y) && Input.Down(Keys.LeftControl)) { var b = World.Player.Inventory.Items.FirstOrDefault(i => i.Code == "med.bandage"); Log.Info("use bandage: " + (b != null && Items.Use(World.Player, b))); }
            if (Input.Pressed(Keys.R) && Input.Down(Keys.LeftControl)) { var pp = World.Player.Position; var t = World.FreeTilesNear((int)pp.X, (int)pp.Y, 6).Skip(10).FirstOrDefault(); Log.Info("rathound: " + World.Spawn("creatures\\rathound", t.X, t.Y, Side.Hostile)); }
            if (Input.Pressed(Keys.P) && Input.Down(Keys.LeftControl)) { var pp = World.Player.Position; var v = World.Characters.Where(c => !c.IsPlayer && !c.IsHostile && c.CanTalk).OrderBy(c => (c.Position - pp).Length()).FirstOrDefault(); World.Player.SetBaseSkill("Pickpocketing", 120); Log.Info("pickpocket " + v + ": " + Stealing.Pickpocket(World.Player, v)); }
            if (Input.Pressed(Keys.C) && Input.Down(Keys.LeftControl) && !Input.Down(Keys.LeftShift)) { World.Player.SetBaseSkill("Tailoring", 40); Log.Info("blueprints: " + Crafting.All.Count + ", known " + Crafting.Known.Count + "; learn net: " + Crafting.Learn("throwingNet") + "; scraps: " + World.Player.Inventory.Add("components\\scraps\\fabricscraps", 60) + "; known now " + string.Join(", ", Crafting.Known.Select(k => k.Name))); }
            if (Input.Pressed(Keys.Q) && Input.Down(Keys.LeftControl)) { var b = World.Player.Inventory.Items.FirstOrDefault(i => i.Code == "med.bandage"); Log.Info("bandage " + (b == null ? "none" : b.Name + " [" + Items.DebugKind(b) + "]") + " to quick slot: " + (b != null && World.Player.Equipment.ToQuickSlot(b)) + "; quick: " + string.Join(", ", World.Player.Equipment.QuickSlots.Select(i => i == null ? "-" : i.Name))); }
            if (Input.Pressed(Keys.D) && Input.Down(Keys.LeftControl)) { int c = SaveData.Get("counter", 0) + 1; SaveData.Set("counter", c); SaveData.Set("list", new System.Collections.Generic.List<object> { "a", 2.0, true }); Log.Info("save data counter = " + c); }
            if (Input.Pressed(Keys.F) && Input.Down(Keys.LeftControl)) failNow = true;
            if (Input.Pressed(Keys.N) && Input.Down(Keys.LeftControl)) Log.Info("stim: " + World.Player.Inventory.Add(stimPath, 2) + "; def " + Items.Definition(stimPath).Name + " " + Items.Definition(stimPath).Value + "; bandage " + Items.Definition("consumables\\medicine\\bandage").Name);
            if (Input.Pressed(Keys.M) && Input.Down(Keys.LeftControl)) { musicOn = !musicOn; Log.Info("mod music " + musicOn + "; songs " + Music.Songs.Count + ", sounds " + Sound.Ids.Count); }
            if (Input.Pressed(Keys.F12) && Input.Down(Keys.LeftControl)) Commands.OpenConsole();
            if (Input.Pressed(Keys.Home) && Input.Down(Keys.LeftControl)) { glow.Apply(World.Player, 40); Log.Info("glow on: " + glow.Has(World.Player)); }
            if (Input.Pressed(Keys.G) && Input.Down(Keys.LeftControl)) Log.Info("clock: world " + GameClock.WorldTime + ", turn " + GameClock.TurnTime + " (" + GameClock.Turns.ToString("0.0") + " turns), paused " + GameClock.Paused + ", ticks summed " + gameTime);
            if (Input.Pressed(Keys.U) && Input.Down(Keys.LeftControl)) { blockUse = !blockUse; Log.Info("block item use: " + blockUse); }
            if (Input.Pressed(Keys.O)) Log.Info("content index: " + ContentIndex.Write());
            if (Input.Pressed(Keys.Y)) { SaveData.Set("count", SaveData.Get("count", 0) + 1); Log.Info("mod data count = " + SaveData.Get("count", 0)); }
            if (Input.Pressed(Keys.J) && Input.Down(Keys.LeftControl) && Input.Down(Keys.LeftShift)) { var npc = World.Placed("prospector_npc"); Log.Info("prospector " + (npc == null ? "not placed" : "at " + npc.Position + ", talk: " + Dialogs.Start(npc, "theprospector/talk"))); }
            if (Input.Pressed(Keys.U) && !Input.Down(Keys.LeftControl)) Log.Info("trade with the test merchant: " + Trade.Open(World.Placed("workstest_merchant")));
            if (Input.Pressed(Keys.U)) { p.GiveXp(5000, "test"); Log.Info("XP now " + p.Xp + ", level " + p.Level + ", skill points " + p.SkillPoints + ", ability points " + p.AbilityPoints); }
            if (Input.Pressed(Keys.F12))
            {
                var s = World.Placed("stranger_npc");
                if (s != null) { s.Passive = false; s.SetAttitudeToPlayer(Attitude.Hostile); Log.Info("stranger now " + s.Attitude); }
            }
            if (Input.Pressed(Keys.F4) && box == null)
            {
                var panel = Ui.Panel(320, 50);
                box = Ui.TextBox(300);
                box.Changed.Add(this, b => Log.Info("text box: \"" + b.Text + "\""));
                Ui.Add(panel, box, 10, 10);
                Ui.Add(Hud.Root, panel, 600, 300);
                return;
            }
            if (Input.Pressed(Keys.F4))
            {
                var portrait = Hud.Get(HudPart.PlayerPortrait);
                if (portrait != null) Ui.Show(portrait, !portrait.Visible);
                Log.Info("portrait " + (portrait == null ? "missing" : portrait.Visible ? "shown" : "hidden") + ", action bar at " + (Hud.Get(HudPart.ActionBar) == null ? "?" : Hud.Get(HudPart.ActionBar).Bounds.ToString()) + ", notes opened: " + Windows.Open(Window.Notes));
            }
            if (Input.Pressed(Keys.F6))
            {
                var codes = StatusEffects.Codes;
                Log.Info(codes.Count + " effect codes: " + string.Join(",", codes.Take(60)));
                var code = codes.FirstOrDefault(c => c.ToLowerInvariant().Contains("bleed")) ?? codes.FirstOrDefault();
                if (code != null) Log.Info("apply " + code + ": " + StatusEffects.Apply(p, code, 3) + "; now " + string.Join(", ", p.StatusEffects));
            }
        });
        Combat.TurnStarted.Add(this, e => Log.Info("turn: " + e.Character.Name + " AP " + Combat.ActionPoints(e.Character) + ", round " + Combat.Round));
        Combat.ModifyHitChance.Add(this, h => { if (h.Attacker != null && h.Attacker.IsPlayer) Log.Info("hit chance " + h.Kind + " " + (h.Target == null ? "?" : h.Target.Name) + ": " + h.Chance.ToString("0.00")); });
        Combat.ModifyIncomingDamage.Add(this, d => Log.Info("incoming to " + (d.Target == null ? "?" : d.Target.Name) + " from " + d.AttackerName + ": hit " + d.Hit + ", crit " + d.Critical + ", " + string.Join(" + ", d.Parts) + WithWhat(d.Attacker, d.Weapon, d.Ammo)));
        Combat.AttackResolved.Add(this, o => Log.Info("resolved: " + (o.Target == null ? "?" : o.Target.Name) + " lost " + o.HealthLost + (o.Killed ? " (killed)" : "") + WithWhat(o.Attacker, o.Weapon, o.Ammo)));
        // A test merchant at the north gate (Big Bret's store).
        World.Place(this, new Placement { Id = "workstest_merchant", Zone = "LU-SouthGateStation-N", Area = "LU-SouthGateStation-N", X = 16, Y = 23,
            Blueprint = "creatures\\generichumans\\foundryworker", Name = "Test Merchant", Store = "bigbret" });
        Trade.Opened.Add(this, e => Log.Info("trade with " + (e.Merchant == null ? "?" : e.Merchant.Name) + ": " + (e.Merchant == null ? 0 : e.Merchant.Merchant.Stock.Count) + " items, markup " + (e.Merchant == null ? 0 : e.Merchant.Merchant.Markup)));
        Quests.Changed.Add(this, e => Log.Info("quest " + e.Quest + " -> " + e.State));
        GameEvents.Saved.Add(this, e => Log.Info("saved " + e.Name));
        GameEvents.GameLoaded.Add(this, e => Log.Info("game loaded"));
        int trapScans = 0;
        Traps.ModifyDetection.Add(this, t => { if (t.Character.IsPlayer && trapScans++ < 2) Log.Info("trap detection score " + t.Score + " -> " + (t.Score + 100)); if (t.Character.IsPlayer) t.Score += 100; });
        Traps.Disarming.Add(this, d => { if (Variables.Global.Get("wt_easy", false)) d.Difficulty = 0; Log.Info("disarming: skill " + d.Skill + " vs " + d.Difficulty + (d.OwnTrap ? " (own)" : "")); });
        Traps.DisarmAttempted.Add(this, r => Log.Info("disarmed: " + r.Outcome));
        Combat.Reloading.Add(this, r => { if (!r.Character.IsPlayer && Variables.Global.Get("wt_noreload", false)) { r.Cancel(); Log.Info("reload cancelled for " + r.Character.Name); } });
        Combat.Reloading.Add(this, r => Log.Info("reloading: " + r.Character.Name + " " + (r.Weapon == null ? "?" : r.Weapon.Name) + " with " + (r.Ammo == null ? "-" : r.Ammo.Name)));
        Combat.Reloaded.Add(this, r => Log.Info("reloaded: " + r.Character.Name));
        Traps.Spotted.Add(this, t => Log.Info("trap spotted by " + t.Character.Name + " at " + t.Position + ", detect " + t.DetectDifficulty + ", disarm " + t.DisarmDifficulty));
        GameEvents.ZoneLoaded.Add(this, e => Log.Info("zone " + e.Zone + (e.FirstVisit ? " (first visit)" : "")));
        Dialogs.Started.Add(this, e => Log.Info("dialog " + e.Name + " with " + (e.With == null ? "?" : e.With.Name)));
        Dialogs.Ended.Add(this, e => Log.Info("dialog ended " + e.Name));
        Inventory.ItemAdded.Add(this, e => Log.Info("item added " + e.Item + " (" + e.Item.Code + ")"));
        Progression.XpGained.Add(this, e => Log.Info("XP +" + e.Amount));
        // The fight's start as Works reports it: the turn order the game has rolled by then (Combat.Started); the first
        // "turn:" line comes after it. (Who started it: Co-op's test line "combat started by", mods/Coop/CoopTests.cs.)
        Combat.Started.Add(this, e =>
        {
            var v = Combat.View();
            Log.Info("combat started; order: " + (v == null ? "?" : string.Join(", ", v.Fighters.Select(f => f.Character == null ? "?" : f.Character.Name + " " + f.Character.Initiative).ToArray()))
                + "; first: " + (Combat.Current == null ? "nobody" : Combat.Current.Name));
        });
        Combat.Ended.Add(this, e => Log.Info("combat ended in round " + e.Round + ", in combat " + Combat.InCombat));
        Combat.Died.Add(this, d => Log.Info("died: " + (d.Character == null ? "?" : d.Character.Name + " statuses [" + string.Join(", ", d.Character.StatusEffects.Select(s => s.Code)) + "]")));
        Combat.Dying.Add(this, d => Log.Info("dying: " + d.Character.Name + " killed by " + (d.Killer == null ? "?" : d.Killer.Name) + " statuses [" + string.Join(", ", d.Character.StatusEffects.Select(s => s.Code)) + "]"), HookOrder.Last);
    }
}

public sealed class TestApi
{
    public enum Moods { Sad, Happy }
    public string Echo(string text) { var h = Heard; if (h != null) h(text); return (Loud ? "ECHO " : "echo ") + text; }
    public int Twice(int n) { return n * 2; }
    public double Half(double n) { return n / 2; }
    public Moods Mood(Moods m) { return m == Moods.Happy ? Moods.Sad : Moods.Happy; }
    public bool Loud { get; set; }
    public event System.Action<string> Heard;
}
// How another mod would see TestApi without referencing it.
public enum ViewMood { Sad, Happy }
public interface IEchoView
{
    string Echo(string text);
    int Twice(int n);
    ViewMood Mood(ViewMood m);
    bool Loud { get; set; }
    event System.Action<string> Heard;
}
public interface ICoopRules { bool TravelTogether { get; set; } }
public interface IWrongView { string Echo(string text, int times); }

static class TestExtensions { public static T Also<T>(this T value, System.Action a) { a(); return value; } }

// Settings that depend on others (Options -> Mods -> WorksTest): greyed, hidden, by another mod's presence or setting,
// and OnEdit changing settings (this mod's and Wall Vision's) when Master is ticked.
public enum TestMode { Simple, Custom }
public sealed class WorksTestConfig : ModConfig
{
    [Header("Settings rules (test)")]
    [Label("Master switch")] public bool Master = false;
    [Label("Child amount"), Range(0, 100), Increment(5), EnabledIf("Master")] public int Child = 10;
    [Label("Mode")] public TestMode Mode = TestMode.Simple;
    [Label("Custom size"), Range(0, 50), ShowIf("Mode", "Custom")] public int CustomSize = 5;
    [Label("Only with Game Text"), ShowIfMod("GameText")] public bool WithGameText = true;
    [Label("Only with a missing mod"), EnabledIfMod("NoSuchMod")] public bool WithMissing = false;
    [Label("While Wall Vision's effect is on"), ShowIf("WallVision:ShowCovered")] public bool CrossMod = false;
    [Label("Nickname (text field)")] public string Nickname = "Rook";
    // How often Works called OnChanged (wt.cvsettings).
    public static int ChangedCalls;
    public override void OnChanged() { ChangedCalls++; }
    public override void OnEdit(string field, SettingsEdit edit)
    {
        if (WorksTest.Me != null) WorksTest.Me.Log.Info("settings edit: " + field + " = " + edit.Get(field));
        if (field == "Master" && edit.On("Master")) { edit.Set("Child", 50); edit.Set("WallVision", "ShowCovered", true); }
    }
}
