// WorksTest: the low-level members beside intent-level ones (Nov 30 2026, group A2), only while lowlevel.txt is in
// WorksTest's folder (other tests click the main menu and the new-game screen by position):
// - MainMenu.AddButton(..., GameButton.LoadGame, tooltip, availableWhen): "WT after Load" right below Load Game, with
//   a tooltip; "WT unavailable" (availableWhen false: not shown); "WT at the bottom" after Exit; logs "lowlevel: menu
//   <text> clicked".
// - NewGamePage: a heading, a separator, a toggle, a slider, a slider over names, a dropdown (values "apple" /
//   "pear" / "plum", "plum" at first) and a custom row, on the new-game screen's Mods tab;
//   logs "lowlevel: new game ..." with the values after Accept.
// Always: Keybinds.Changed logs "lowlevel: key changed ...", and WorksTest's settings page has a key field for its
// gift key (SettingsPage.KeyField).
//   wt.rebind <key>: Keybind.Rebind on the gift key (e.g. wt.rebind J, wt.rebind None); logs the result.
//   wt.patched: the types the test patchers added to the running game and the entry/patcher test mods' states
//   (tools/smoketest/patchers.sh).
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using UnderRailWorks;

public sealed partial class WorksTest
{
    void LowLevelTest()
    {
        Keybinds.Changed.Add(this, e => Log.Info("lowlevel: key changed " + e.Keybind.Mod + "/" + e.Keybind.Id + " " + e.OldKey + " -> " + e.Key + " (in options " + e.InOptions + "), now " + e.Keybind.Key));
        Func<Keybind> Gift = () => Keybinds.Of(this).FirstOrDefault(k => k.Id == "gift");     // added later in Load
        Commands.Add(this, "wt.rebind", "wt.rebind <key>: Keybind.Rebind on WorksTest's gift key; logs whether the key is its alone", a =>
        {
            Keys key; var gift = Gift();
            if (a.Count == 0 || !Enum.TryParse(a[0], true, out key)) return "usage: wt.rebind <key>";
            bool alone = gift.Rebind(key);
            var r = "rebind " + key + ": alone " + alone + ", now " + gift.Key + ", saved " + Settings.Get("key.gift");
            Log.Info("lowlevel: " + r);
            return r;
        });
        // The general members of Dec 14 2026 (smoke.sh), in a game: the mod running (Mods.Current), this machine's
        // player (World.LocalPlayer, also inside Party.As), Simulation.IsApplying inside and outside Apply, Keybinds.All,
        // a key pressed from code (Keybind.Press: the gift key's handler runs, "unaware key: ..."; its window closed
        // again), a button clicked from code (Ui.Click: "unaware button: ..."; false for something that is no
        // Ui.Button), a WalkTo called off (Character.StopWalk).
        Commands.Add(this, "wt.general", "wt.general: Mods.Current, World.LocalPlayer, Simulation.IsApplying, Keybinds.All, Keybind.Press, Ui.Click, Character.StopWalk, each logged", a =>
        {
            var p = World.Player; var gift = Gift();
            if (p == null || gift == null) return "no player";
            bool inside = false; Simulation.Apply(() => inside = Simulation.IsApplying);
            Log.Info("lowlevel: current mod " + Mods.Current + ", local player " + (World.LocalPlayer == p) + ", applying " + inside + "/" + Simulation.IsApplying + ", all keys have the gift key " + Keybinds.All.Contains(gift));
            bool pressed = gift.Press();
            var w = Ui.Window(this, "gift", "Gift", Ui.S(300), Ui.S(120)); if (w != null) w.Close();     // the one the key's handler opened
            Log.Info("lowlevel: press " + pressed + ", pressed after " + gift.Pressed);
            Log.Info("lowlevel: click " + Ui.Click(giftButton) + ", a label " + Ui.Click(Ui.Label("x")) + ", null " + Ui.Click(null));
            var free = World.FreeTilesNear((int)p.Position.X, (int)p.Position.Y, 3).FirstOrDefault();
            bool ordered = p.WalkTo(free.X, free.Y);
            Log.Info("lowlevel: stop walk " + (ordered == p.StopWalk()) + ", again " + p.StopWalk());
            return "ok";
        });
        SettingsPage.Add(this, p => { p.Heading("Keys (test)"); p.KeyField(Gift(), "Gift key"); }, accepted: () => Log.Info("lowlevel: key page accepted, gift " + Gift().Key));
        // Preloader patchers (tools/smoketest/patchers.sh): the types PatcherTest added (and BadPatcher's, which must be
        // gone with its failure), read from the running game; the mods' states.
        Commands.Add(this, "wt.patched", "wt.patched: types the test patchers added to the game (PatcherTest.Marker, BadPatcher.Marker) and the entry/patcher test mods' states", a =>
        {
            var game = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == "underrail");
            Func<string, string> marker = name =>
            {
                var t = game == null ? null : game.GetType(name, false);
                if (t == null) return name + " absent";
                var text = t.GetMethod("Text");
                return name + " present" + (text != null ? ": " + text.Invoke(null, null) : "");
            };
            var mods = new[] { "PatcherTest", "BadPatcher", "ShiftPatcher", "EntryTest", "EntryBad" }.Select(ModLoader.Find).Where(m => m != null)
                .Select(m => m.Id + " " + (m.Loaded ? "loaded" : m.Enabled ? "not loaded" : "off") + (m.NeedsRestart ? " (needs restart)" : "") + (m.Error != null ? " [" + m.Error + "]" : "") + (m.Warning != null ? " {" + m.Warning + "}" : ""));
            // The running game's Main against the stock underrail.exe's entry point token (CLI header + 20): kept unless a
            // patcher moved the game's own members.
            string tokens = "?";
            try
            {
                var pe = System.IO.File.ReadAllBytes(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "underrail.exe"));
                int h = BitConverter.ToInt32(pe, 0x3C), dirs = h + 24 + (BitConverter.ToUInt16(pe, h + 24) == 0x10b ? 96 : 112), rva = BitConverter.ToInt32(pe, dirs + 14 * 8);
                int sections = BitConverter.ToUInt16(pe, h + 6), table = h + 24 + BitConverter.ToUInt16(pe, h + 20), cli = -1;
                for (int i = 0; i < sections; i++) { int at = table + i * 40, va = BitConverter.ToInt32(pe, at + 12); if (rva >= va && rva < va + BitConverter.ToInt32(pe, at + 8)) cli = rva - va + BitConverter.ToInt32(pe, at + 20); }
                int stock = BitConverter.ToInt32(pe, cli + 20), now = game.EntryPoint.MetadataToken;
                tokens = "Main token 0x" + now.ToString("X8") + (now == stock ? " = stock" : " != stock 0x" + stock.ToString("X8"));
            }
            catch (Exception ex) { tokens = "token check failed: " + ex.Message; }
            var r = marker("PatcherTest.Marker") + "; " + marker("BadPatcher.Marker") + "; " + tokens + "; " + string.Join("; ", mods.ToArray());
            Log.Info("wt.patched: " + r);
            return r;
        });

        if (!System.IO.File.Exists(System.IO.Path.Combine(Info.Folder, "lowlevel.txt"))) return;
        var afterLoad = MainMenu.AddButton(this, "WT after Load", () => Log.Info("lowlevel: menu WT after Load clicked"), MainMenu.GameButton.LoadGame, "WorksTest's tooltip");
        MainMenu.AddButton(this, "WT unavailable", () => Log.Info("lowlevel: menu WT unavailable clicked"), MainMenu.GameButton.LoadGame, null, () => false);
        Log.Info("lowlevel: menu button " + afterLoad.Text + " tooltip " + afterLoad.Tooltip);
        MainMenu.AddButton(this, "WT at the bottom", () => Log.Info("lowlevel: menu WT at the bottom clicked"), MainMenu.GameButton.Exit);
        int clicks = 0;
        NewGamePage.Add(this, p =>
        {
            p.Heading("WorksTest (low level)");
            p.Toggle("wtToggle", "Test toggle", true);
            p.Slider("wtSlider", "Test slider", 0, 50, 5, 20);
            p.Slider("wtNames", "Test names", new[] { "Low", "Mid", "High" }, 1);
            p.Separator();
            p.Choice("wtPick", "Test dropdown", new[] { "Apple", "Pear", "Plum" }, new[] { "apple", "pear", "plum" }, "plum");
            UiElement swatch = null;
            swatch = Ui.Custom(Ui.S(160), Ui.LineHeight + 6, c =>
            {
                c.Fill(c.Bounds, Ui.IsHot(swatch) ? new Color(90, 60, 20) : new Color(40, 30, 15));
                c.Frame(c.Bounds, new Color(200, 120, 30));
                c.Text("clicked " + clicks + "x", c.Bounds.X + 6, c.Bounds.Y + 3, Color.White);
            }, at => { clicks++; Log.Info("lowlevel: new game custom row clicked (" + clicks + ")"); });
            p.Row("Test custom", swatch);
        });
        NewGameOptions.Applied.Add(this, e => Log.Info("lowlevel: new game toggle " + NewGameOptions.Get(this, "wtToggle", -1) + " slider " + NewGameOptions.Get(this, "wtSlider", -1)
            + " names " + NewGameOptions.Get(this, "wtNames", -1) + " pick " + NewGameOptions.Get(this, "wtPick", "none")));
    }
}
