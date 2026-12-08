// WorksTest: low-level members for mods, data files, textures, icons, saves, commands and translations (Nov 30 2026,
// group D2; tools/smoketest/plumbing.sh runs them; the mods WtBase, WtNeedsBase (requires WtBase) and WtTranslate
// (i18n/WorksTest/english.json only) and the files under d2/ are made by the script):
//   wt.d2mods (main menu): ModLoader.SwitchOff / SwitchOn with a dependent and a requirement, an unknown mod;
//     SaveProfile / ReadProfile / ApplyProfile / the low-level SaveProfile / Mods.RestoreProfile / DeleteProfile;
//     WtTranslate switched off and on again (WorksTest's T follows).
//   wt.d2game: in a game, switching refused; SaveGames.LoadedFrom; SaveData.Of by id.
//   wt.d2data: DataOverlay.Add of d2/knife.item (the script's copy of a game item file) as a new item file
//     (rules\items\works\d2knife.item); Resolve, ServedBy, Files, Folders; a ".." path refused.
//   wt.d2tex: Assets.Game of a portrait before and after Assets.Replace, Export of it.
//   wt.d2icon: Icons.Add from a texture part on the bag's first item (SetItemIconName), a game icon name on the
//     second, Icons.Replace of the third's game icon; the inventory opened (the script's screenshot).
//   wt.d2cmd: Commands.All. Always: a Commands.Running handler cancels "wt.d2blocked" and changes "wt.d2alias ..." to
//     "wt.d2echo ...".
//   wt.d2i18n: Translations.AddFor (d2/testlang.json as WorksTest's "testlang"), Translations.Text, T (WtTranslate's
//     file wins over WorksTest's own).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

public sealed partial class WorksTest
{
    static string Refused(Action write) { try { write(); return "allowed"; } catch (InvalidOperationException) { return "refused"; } }
    // SaveData.Set keeps a list as its JSON copy (List<object>): Get<T> converts it back.
    string TypedList()
    {
        var d = SaveData.Of(this);
        d.Set("d2list", new List<string> { "a", "b" });
        d.Set("d2map", new Dictionary<string, int> { { "x", 3 } });
        var l = d.Get<List<string>>("d2list"); var arr = d.Get<int[]>("d2list"); var m = d.Get<Dictionary<string, int>>("d2map");
        d.Remove("d2list"); d.Remove("d2map");
        return (l == null ? "null" : string.Join("+", l.ToArray())) + " " + (arr == null ? "no int[]" : "int[]?") + " " + (m == null ? "null" : "x=" + m["x"]);
    }

    void PlumbingTest()
    {
        Func<IEnumerable<string>, string> join = l => l == null ? "" : string.Join(",", l.ToArray());
        Commands.Add(this, "wt.d2mods", "wt.d2mods: (main menu) switching mods and profiles from code", a =>
        {
            var also = new List<string>();
            var r = ModLoader.SwitchOff("WtBase", also);
            Log.Info("d2: off WtBase: " + (r ?? "ok") + ", with " + join(also) + "; loaded " + ModLoader.IsLoaded("WtBase") + "/" + ModLoader.IsLoaded("WtNeedsBase"));
            also.Clear(); r = ModLoader.SwitchOn("WtNeedsBase", also);
            Log.Info("d2: on WtNeedsBase: " + (r ?? "ok") + ", with " + join(also) + "; loaded " + ModLoader.IsLoaded("WtBase") + "/" + ModLoader.IsLoaded("WtNeedsBase"));
            Log.Info("d2: on NoSuchMod: " + ModLoader.SwitchOn("NoSuchMod"));

            Log.Info("d2: saved " + ModLoader.SaveProfile("wt-d2") + ", listed " + ModLoader.Profiles().Contains("wt-d2") + ", has " + ModLoader.HasProfile("WT-D2") + ", current " + ModLoader.CurrentProfile);
            var p = ModLoader.ReadProfile("wt-d2");
            Log.Info("d2: read " + p.Name + ": HudLayout " + p.Switches["HudLayout"] + ", WorksTest " + p.Switches["WorksTest"] + ", order has " + p.Order.Count + ", unknown profile " + (ModLoader.ReadProfile("wt-none") == null ? "null" : "?"));
            ModLoader.SwitchOff("HudLayout");
            r = ModLoader.ApplyProfile("wt-d2");
            Log.Info("d2: applied: " + (r ?? "ok") + "; HudLayout loaded " + ModLoader.IsLoaded("HudLayout") + "; unknown: " + ModLoader.ApplyProfile("wt-none"));
            Log.Info("d2: low-level save " + ModLoader.SaveProfile("wt-d2b", new Dictionary<string, bool> { { "HudLayout", false } }, null) + ", applied " + (ModLoader.ApplyProfile("wt-d2b") ?? "ok") + "; HudLayout loaded " + ModLoader.IsLoaded("HudLayout"));
            Log.Info("d2: restored " + Mods.RestoreProfile("wt-d2") + "; HudLayout loaded " + ModLoader.IsLoaded("HudLayout") + "; wt-d2 kept " + ModLoader.HasProfile("wt-d2") + "; deleted wt-d2b " + ModLoader.DeleteProfile("wt-d2b") + ", again " + ModLoader.DeleteProfile("wt-d2b") + "; current " + (ModLoader.CurrentProfile ?? "null"));

            var before = T("d2.translated");
            ModLoader.SwitchOff("WtTranslate");
            var off = T("d2.translated");
            ModLoader.SwitchOn("WtTranslate");
            Log.Info("d2: translator switched: " + before + " / off: " + off + " / on: " + T("d2.translated"));
            return "d2 mods done";
        });

        GameEvents.GameLoaded.Add(this, e => Log.Info("d2: GameLoaded, loaded from " + (SaveGames.LoadedFrom ?? "null")));
        Commands.Add(this, "wt.d2game", "wt.d2game: switching refused in a game; SaveGames.LoadedFrom; SaveData.Of by id", a =>
        {
            SaveData.Of(this).Set("d2", "mine");
            var other = SaveData.Of("WorksTest");
            Log.Info("d2: in game: off HudLayout: " + ModLoader.SwitchOff("HudLayout") + "; apply: " + ModLoader.ApplyProfile("wt-d2") + "; loaded from " + (SaveGames.LoadedFrom ?? "null") + "; by id read-only " + other.IsReadOnly + ", reads " + other.Get("d2", "?") + ", write " + Refused(() => other.Set("d2", "theirs")) + ", typed " + TypedList());
            return "d2 game";
        });

        Commands.Add(this, "wt.d2data", "wt.d2data: DataOverlay.Add of one file, read back", a =>
        {
            DataOverlay.Add(this, "rules/items/works/d2knife.item", "d2/knife.item");
            var game = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "rules", "items", "works", "d2knife.item");
            var e = DataOverlay.Files.FirstOrDefault(f => f.Mod == Id && f.GamePath.EndsWith("d2knife.item", StringComparison.OrdinalIgnoreCase));
            string refused;
            try { DataOverlay.Add(this, "../escape.item", "d2/knife.item"); refused = "not refused"; } catch (ArgumentException ex) { refused = "refused (" + ex.Message + ")"; }
            Log.Info("d2: data resolve mine " + DataOverlay.Resolve(game).EndsWith(Path.Combine("d2", "knife.item"), StringComparison.OrdinalIgnoreCase) + ", served by " + DataOverlay.ServedBy(game)
                + "; entry " + (e == null ? "none" : e.GamePath + " from folder " + e.FromFolder) + "; files " + DataOverlay.Files.Count + ", folders " + DataOverlay.Folders.Count + "; " + refused);
            return "d2 data";
        });

        Commands.Add(this, "wt.d2tex", "wt.d2tex: Assets.Game before and after a replacement; Export", a =>
        {
            var name = Assets.GameTextures.FirstOrDefault(n => n.StartsWith("Portraits\\", StringComparison.OrdinalIgnoreCase));
            var before = Assets.Game(name);
            Assets.Replace(this, name, "art/feat.png");
            var after = Assets.Game(name);
            var mine = Assets.Texture(this, "art/feat.png");
            var png = Path.Combine(Info.Folder, "d2export.png");
            bool exported = Assets.Export(name, png);
            Log.Info("d2: texture " + name + ": before " + (before == null ? "null" : before.Width + "x" + before.Height) + ", after " + (after == null ? "null" : after.Width + "x" + after.Height)
                + ", the mod's " + ReferenceEquals(after, mine) + "; exported " + exported + " " + (File.Exists(png) ? new FileInfo(png).Length : 0) + " bytes; unknown " + (Assets.Game("no\\such\\texture") == null ? "null" : "?"));
            return "d2 tex";
        });

        Commands.Add(this, "wt.d2icon", "wt.d2icon: icons from a texture, by a game name, a game icon replaced", a =>
        {
            var items = World.Player.Inventory.Items.GroupBy(i => i.Code).Select(g => g.First()).Where(i => i.Definition != null && !string.IsNullOrEmpty(i.Definition.Icon)).Take(3).ToList();
            if (items.Count < 3) return "need 3 kinds of items with icons: " + string.Join("; ", World.Player.Inventory.Items.Select(i => i.Code + "=" + (i.Definition == null ? "no definition" : i.Definition.Icon)).ToArray());
            var tex = Assets.Texture(this, "art/feat.png");
            var name = Icons.Add(this, "d2tex", tex, new Rectangle(0, 0, tex.Width / 2, tex.Height / 2));
            Icons.SetItemIconName(this, items[0].Code, name);
            var third = items[2].Definition.Icon;
            Icons.SetItemIconName(this, items[1].Code, third);
            Icons.Replace(this, third, "art/feat.png");
            Log.Info("d2: icons: " + items[0].Name + " -> " + items[0].Definition.Icon + " (" + (items[0].Definition.Icon == name) + "), " + items[1].Name + " -> " + items[1].Definition.Icon + " (" + (items[1].Definition.Icon == third) + "), " + items[2].Name + "'s " + third + " replaced");
            Windows.Open(Window.Inventory);
            return "d2 icon";
        });

        Commands.Running.Add(this, e =>
        {
            if (e.Line.StartsWith("wt.d2blocked", StringComparison.OrdinalIgnoreCase)) e.Cancel();
            else if (e.Line.StartsWith("wt.d2alias", StringComparison.OrdinalIgnoreCase)) e.Line = "wt.d2echo" + e.Line.Substring("wt.d2alias".Length);
        });
        Commands.Add(this, "wt.d2blocked", "wt.d2blocked: (tests) must never run: Commands.Running cancels it", a => { Log.Info("d2: the blocked command ran"); return "ran"; });
        Commands.Add(this, "wt.d2echo", "wt.d2echo <words>: logs them", a => { Log.Info("d2: echo " + string.Join(" ", a)); return "echo"; });
        Commands.Add(this, "wt.d2cmd", "wt.d2cmd: Commands.All", a =>
        {
            var all = Commands.All;
            var works = all.FirstOrDefault(c => c.Name == "works");
            var mine = all.FirstOrDefault(c => c.Name == "wt.d2cmd");
            Log.Info("d2: commands " + all.Count + "; works by " + (works == null ? "?" : works.Mod) + "; wt.d2cmd by " + (mine == null ? "?" : mine.Mod + ": " + mine.Help) + "; sorted " + all.Select(c => c.Name).SequenceEqual(all.Select(c => c.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)));
            return "d2 cmd";
        });

        Commands.Add(this, "wt.d2i18n", "wt.d2i18n: Translations.AddFor, Text, T", a =>
        {
            Translations.AddFor(this, "WorksTest", "testlang", "d2/testlang.json");
            Log.Info("d2: i18n testlang " + Translations.Text("WorksTest", "testlang", "hello") + "; missing " + (Translations.Text("WorksTest", "english", "d2.none") ?? "null")
                + "; english hello " + Translations.Text("WorksTest", "english", "hello") + "; T " + T("hello", "player") + " / " + T("d2.translated") + " / " + T("d2.none"));
            return "d2 i18n";
        });
    }
}
