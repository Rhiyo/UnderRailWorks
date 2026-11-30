// WorksTest: a settings page of its own (SettingsPage) beside its ModConfig's rows, in Options -> Works -> WorksTest:
// a heading, a toggle, a slider greyed while the toggle is off (When), a text row, a custom row that takes clicks
// (Ui.Custom with a click), a separator and a note, and a folding section with a tick box, a text field and a row shown only while that box is
// ticked. Logs "settings page: ..." for edits, clicks, Accept and the values saved.
//   wt.settingspage: logs the page's values as settings.ini holds them.
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class WorksTest
{
    int pageClicks;
    void SettingsPageTest()
    {
        SettingsPage.Add(this, p =>
        {
            p.Heading("Settings page (test)");
            p.Toggle("PageGlow", "Page toggle", true);
            p.Slider("PageSize", "Page slider (greyed while the toggle is off)", 0, 20, 2, 6);
            p.When("PageSize", () => p.Get("PageGlow") == "1", null);
            p.Text("Page text", "a value shown, not edited");
            UiElement swatch = null;
            swatch = Ui.Custom(Ui.S(200), Ui.LineHeight + 6, c =>
            {
                bool hot = Ui.IsHot(swatch);
                c.Fill(c.Bounds, hot ? new Color(90, 60, 20) : new Color(40, 30, 15));
                c.Frame(c.Bounds, new Color(200, 120, 30));
                c.Text("clicked " + pageClicks + "x", c.Bounds.X + 6, c.Bounds.Y + 3, Color.White);
            }, at => { pageClicks++; Log.Info("settings page: custom row clicked at " + at.X + "," + at.Y + " (" + pageClicks + ")"); });
            p.Row("Custom row", swatch);
            p.Separator();
            p.Note("A note (SettingsPage.Note): grey text across the page, wrapped onto as many lines as it needs, under a separator (SettingsPage.Separator).");
            p.Section("Page section (folds)", s =>
            {
                s.Toggle("PageMore", "Show more", false);
                s.TextField("PageName", "Page text field", "Ada");
                s.Text("Shown while Show more", "this row folds away");
                s.When("Shown while Show more", null, () => s.Get("PageMore") == "1");
            });
        },
        accepted: () => Log.Info("settings page: accepted, " + PageValues()),
        edited: (key, edit) => Log.Info("settings page: edit " + key + " = " + edit.Get(key)));
        Commands.Add(this, "wt.settingspage", "wt.settingspage: WorksTest's own settings page's values, as settings.ini holds them", a => { var v = PageValues(); Log.Info("settings page: " + v); return v; });
    }
    string PageValues()
    {
        return "PageGlow=" + Settings.Get("PageGlow") + " PageSize=" + Settings.Get("PageSize") + " PageMore=" + Settings.Get("PageMore") + " PageName=" + Settings.Get("PageName")
            + " Nickname=" + Settings.Get("Nickname");
    }
}
