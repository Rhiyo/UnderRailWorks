// WorksTest: members the released mods use (HUD Layout, Movable Windows, Wall Vision, Dev Tools) that no test reached
// (build/api-coverage.txt, Dec 2 2026). Lines start "cv: ". tools/smoketest/menus.sh runs them.
//   Hud.Created / Hud.Destroyed / Hud.PartAdded and CharacterCreation.Opened: logged (HudBuilt.Root, HudPartAdd.Part,
//     CreationOpened.Screen with CharacterCreation.Current, Name, SkillNames, BaseSkill, Feats).
//   wt.cvui (in a game): a label (Ui.Label, Ui.TextWidth) added as a HUD part (Hud.AddPart: Hud.ModParts, HudModPart's
//     Key, Name, Anchor, DefaultX/Y, Element), moved (Ui.Move: UiElement.X/Y/Height), its place written and restored
//     (Ui.Place, Ui.AnchorOfPlace, Ui.Restore), Ui.KeepInside off screen, Ui.SetColor, Ui.ToFront, a drag begun with
//     the button up (UiDrag.Begin, Keep, Element, Update: false), Hud.Exists, Hud.AnchorOf, Input.Wheel and
//     Input.MousePressed, the inventory opened (Windows.OpenWindows, OpenWindow.StaysOpen) and closed.
//   wt.cvsettings: WorksMod.Settings (ModSettings.Set, Keys, Path), WorksSettings.Get, the mod's config read again
//     (ModConfig.Reload: Changes and its OnChanged).
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class WorksTest
{
    UiElement cvLabel;
    UiPanel cvPanel;
    UiTextBox cvBox;

    void CoverTest()
    {
        Hud.Created.Add(this, e => Log.Info("cv: hud built, root " + (e.Root == null ? "null" : e.Root.Width + "x" + e.Root.Height)));
        Hud.Destroyed.Add(this, e => Log.Info("cv: hud gone, exists " + Hud.Exists));
        Hud.PartAdded.Add(this, e => Log.Info("cv: part added: " + (e.Part == null ? "null" : e.Part.Name)));
        CharacterCreation.Opened.Add(this, e =>
        {
            var c = e.Screen;
            var skill = c.SkillNames.FirstOrDefault();
            Log.Info("cv: creation opened: current " + (CharacterCreation.Current != null) + ", name \"" + c.Name + "\", " + c.SkillNames.Count + " skills, "
                + (skill ?? "none") + " " + (skill == null ? 0 : c.BaseSkill(skill)) + ", feats " + c.Feats.Count);
        });

        Commands.Add(this, "wt.cvui", "wt.cvui: a HUD part placed, moved, restored, dragged; the inventory's StaysOpen (CoverTest.cs)", a =>
        {
            Commands.CloseConsole();
            if (cvLabel == null)
            {
                cvLabel = Ui.Label("Cover test", 200);
                Hud.AddPart(this, "cover_test", "Cover test", cvLabel, HudAnchor.TopLeft, 100, 120);
            }
            var part = Hud.ModParts.FirstOrDefault(p => p.Name == "Cover test");
            var r = "hud " + Hud.Exists + "; text width " + Ui.TextWidth("Cover test");
            r += part == null ? "; no part" : "; part " + part.Key + " at " + part.Anchor + " " + part.DefaultX + "," + part.DefaultY + ", element " + ReferenceEquals(part.Element, cvLabel);
            Ui.Move(cvLabel, 150, 140);
            r += "; moved to " + cvLabel.X + "," + cvLabel.Y + " (height " + cvLabel.Height + ")";
            var place = Ui.Place(cvLabel);
            Ui.Move(cvLabel, 0, 0);
            var back = Ui.Restore(cvLabel, place);
            r += "; place " + place + " (" + Ui.AnchorOfPlace(place) + "), restored " + back + " to " + cvLabel.X + "," + cvLabel.Y;
            var inside = Ui.KeepInside(cvLabel, -500, -500);
            r += "; kept inside " + inside.X + "," + inside.Y;
            Ui.SetColor(cvLabel, Color.Orange);
            Ui.ToFront(cvLabel);
            var drag = UiDrag.Begin(cvLabel);
            bool kept = false;
            drag.Keep = (e, at) => { kept = true; return at; };
            r += "; drag of the label " + ReferenceEquals(drag.Element, cvLabel) + ", update " + drag.Update();
            r += "; feed anchored " + Hud.AnchorOf(HudPart.Feed) + "; wheel " + Input.Wheel + ", left pressed " + Input.MousePressed(MouseButton.Left);
            Windows.Open(Window.Inventory);
            var inv = Windows.OpenWindows.FirstOrDefault(w => w.Kind == Window.Inventory);
            if (inv == null) r += "; inventory not open";
            else { bool was = inv.StaysOpen; inv.StaysOpen = true; r += "; inventory stays open " + was + " -> " + inv.StaysOpen; inv.StaysOpen = was; }
            Windows.Close(Window.Inventory);
            r += "; open windows " + Windows.OpenWindows.Count + (kept ? " (Keep asked)" : "");
            Log.Info("cv: ui: " + r);
            return "cvui";
        });

        // The Rules screen alone (Session.ChooseNewGameRules): the Mods tab's values reach the callback; no game starts,
        // so NewGameOptions.Applied doesn't run for it.
        Commands.Add(this, "wt.cvrules", "wt.cvrules: (main menu) the Rules screen alone; logs the rules chosen (CoverTest.cs)", a =>
            "rules screen " + Session.ChooseNewGameRules(r => Log.Info("cv: rules chosen: " + (r == null ? "none (Back)" : r.Difficulty + ", " + r.Experience + ", mods "
                + string.Join(" ", r.ModValues.OrderBy(kv => kv.Key).Select(kv => kv.Key + "=" + kv.Value).ToArray())))));

        // UiPanel.Clear: the children taken off no longer count as shown. A text box made before it is put on a screen
        // (wt.cvbox1, then a frame, then wt.cvbox2 adds it): polled again once it is on one (Works' list of live boxes,
        // read by reflection: a count only).
        Commands.Add(this, "wt.cvpanel", "wt.cvpanel: a panel's child, then the panel cleared (CoverTest.cs)", a =>
        {
            if (cvPanel == null) { cvPanel = Ui.Panel(220, 80); Hud.AddPart(this, "cover_panel", "Cover panel", cvPanel, HudAnchor.TopRight, 10, 200); }
            var child = Ui.Label("child", 100);
            Ui.Add(cvPanel, child, 4, 4);
            bool before = Ui.IsShown(child);
            cvPanel.Clear();
            var r = "child shown " + before + ", after Clear " + Ui.IsShown(child);
            Log.Info("cv: panel: " + r);
            return r;
        });
        Commands.Add(this, "wt.cvbox1", "wt.cvbox1: a text box made, not on a screen yet (CoverTest.cs)", a => { cvBox = Ui.TextBox(120); return "box made"; });
        Commands.Add(this, "wt.cvbox2", "wt.cvbox2: the box put on the panel (CoverTest.cs)", a => { Ui.Add(cvPanel, cvBox, 4, 30); return "box added"; });
        Commands.Add(this, "wt.cvbox3", "wt.cvbox3: whether Works polls the box (CoverTest.cs)", a =>
        {
            var live = typeof(UiTextBox).GetField("Live", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null) as System.Collections.IList;
            var r = "box on a screen " + Ui.IsShown(cvBox) + ", polled " + (live != null && live.Contains(cvBox));
            Log.Info("cv: box: " + r);
            return r;
        });

        Commands.Add(this, "wt.cvsettings", "wt.cvsettings: the mod's settings file, Works' settings, its config read again (CoverTest.cs)", a =>
        {
            var s = Settings;
            s.Set("cvKey", "42");
            var cfg = GetConfig<WorksTestConfig>();
            int before = cfg.Changes, changed = WorksTestConfig.ChangedCalls;
            cfg.Reload();
            var r = "cvKey " + s.Keys.Contains("cvKey") + " = " + s.Get("cvKey") + ", file " + System.IO.Path.GetFileName(s.Path)
                + "; Works' Log = " + WorksSettings.Get("Log") + "; config changes " + before + " -> " + cfg.Changes + ", OnChanged " + (WorksTestConfig.ChangedCalls - changed);
            Log.Info("cv: settings: " + r);
            return "cvsettings";
        });
    }
}
