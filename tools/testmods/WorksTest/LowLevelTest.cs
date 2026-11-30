// WorksTest: the low-level members beside intent-level ones (Nov 30 2026, group A2), only while lowlevel.txt is in
// WorksTest's folder (other tests click the main menu and the new-game screen by position):
// - MainMenu.AddButton(..., GameButton.LoadGame): "WT after Load" right below Load Game; "WT at the bottom" after Exit;
//   logs "lowlevel: menu <text> clicked".
// - NewGamePage: a heading, a separator, a toggle, a slider, a slider over names and a dropdown, and a custom row, on
//   the new-game screen's Mods tab; logs "lowlevel: new game ..." with the values after Accept.
// Always: Keybinds.Changed logs "lowlevel: key changed ...", and WorksTest's settings page has a key field for its
// gift key (SettingsPage.KeyField).
//   wt.rebind <key>: Keybind.Rebind on the gift key (e.g. wt.rebind J, wt.rebind None); logs the result.
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using UnderRailWorks;

public sealed partial class WorksTest
{
    void LowLevelTest()
    {
        Keybinds.Changed.Add(this, e => Log.Info("lowlevel: key changed " + e.Keybind.ModId + "/" + e.Keybind.KeyId + " " + e.OldKey + " -> " + e.Key + " (in options " + e.InOptions + "), now " + e.Keybind.Key));
        Func<Keybind> Gift = () => Keybinds.Of(Id).FirstOrDefault(k => k.KeyId == "gift");     // added later in Load
        Commands.Add(this, "wt.rebind", "wt.rebind <key>: Keybind.Rebind on WorksTest's gift key; logs whether the key is its alone", a =>
        {
            Keys key; var gift = Gift();
            if (a.Length == 0 || !Enum.TryParse(a[0], true, out key)) return "usage: wt.rebind <key>";
            bool alone = gift.Rebind(key);
            var r = "rebind " + key + ": alone " + alone + ", now " + gift.Key + ", saved " + Settings.Get("key.gift");
            Log.Info("lowlevel: " + r);
            return r;
        });
        SettingsPage.Add(this, p => { p.Heading("Keys (test)"); p.KeyField(Gift(), "Gift key"); }, accepted: () => Log.Info("lowlevel: key page accepted, gift " + Gift().Key));

        if (!System.IO.File.Exists(System.IO.Path.Combine(Info.Folder, "lowlevel.txt"))) return;
        MainMenu.AddButton(this, "WT after Load", () => Log.Info("lowlevel: menu WT after Load clicked"), MainMenu.GameButton.LoadGame);
        MainMenu.AddButton(this, "WT at the bottom", () => Log.Info("lowlevel: menu WT at the bottom clicked"), MainMenu.GameButton.Exit);
        int clicks = 0;
        NewGamePage.Add(this, p =>
        {
            p.Heading("WorksTest (low level)");
            p.Toggle("wtToggle", "Test toggle", true);
            p.Slider("wtSlider", "Test slider", 0, 50, 5, 20);
            p.Slider("wtNames", "Test names", new[] { "Low", "Mid", "High" }, 1);
            p.Separator();
            p.Choice("wtPick", "Test dropdown", new[] { "Apple", "Pear", "Plum" }, 2);
            UiElement swatch = null;
            swatch = Ui.Custom(Ui.S(160), Ui.LineHeight + 6, c =>
            {
                c.Fill(c.Bounds, Ui.IsHot(swatch) ? new Color(90, 60, 20) : new Color(40, 30, 15));
                c.Frame(c.Bounds, new Color(200, 120, 30));
                c.Text("clicked " + clicks + "x", c.Bounds.X + 6, c.Bounds.Y + 3, Color.White);
            }, at => { clicks++; Log.Info("lowlevel: new game custom row clicked (" + clicks + ")"); });
            p.Row("Test custom", swatch);
        });
        NewGameOptions.Applied.Add(this, () => Log.Info("lowlevel: new game toggle " + NewGameOptions.Get(this, "wtToggle", -1) + " slider " + NewGameOptions.Get(this, "wtSlider", -1)
            + " names " + NewGameOptions.Get(this, "wtNames", -1) + " pick " + NewGameOptions.Get(this, "wtPick", -1)));
    }
}
