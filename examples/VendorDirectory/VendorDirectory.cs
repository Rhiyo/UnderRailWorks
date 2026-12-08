// Vendor Directory: an UnderRailWorks mod. Press the key (default F6) for a list of every merchant in the current zone,
// nearest first, with how many items they had when you last traded and a Trade button: within reach by default, or
// from anywhere in the zone if "Trade from anywhere" is on. Built from Works' API only (World.Characters,
// Character.Merchant, Merchant.Stock, Trade.Open, Trade.Opened, Ui, Variables).
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using UnderRailWorks;

[assembly: System.Reflection.AssemblyVersion("1.1.0")]

public sealed class VendorDirectoryConfig : ModConfig
{
    [Header("Vendor Directory")]
    [Label("Trade from anywhere in the zone"), Tooltip("Off: the Trade button only works within reach of the merchant.")] public bool Remote = false;
    [Label("Reach (tiles)"), Range(2, 20)] public int Reach = 6;
}


public sealed class VendorDirectory : WorksMod
{
    VendorDirectoryConfig config;
    Keybind listKey;
    UiElement hud;
    UiWindow panel;
    UiRows rows;
    int shownCount = -1;
    double sinceRefresh;

    public override void Load()
    {
        config = GetConfig<VendorDirectoryConfig>();
        listKey = Keybinds.Add(this, "list", "Vendor list", Keys.F6);
        Hud.Created.Add(this, e => { hud = e.Root; panel = null; });
        Hud.Destroyed.Add(this, e => hud = null);     // back to the main menu
        Trade.Opened.Add(this, e =>
        {
            var merchant = e.Merchant;
            if (merchant != null && merchant.Merchant != null && Variables.Global.Available) Variables.Global.Set("vendordirectory." + merchant.EntityId, merchant.Merchant.Stock.Count);
        });
        GameEvents.ZoneLoaded.Add(this, e => Close());
        GameEvents.Update.Add(this, e =>
        {
            if (hud == null) return;
            if (listKey.Pressed) { if (panel == null) Show(); else Close(); }
            sinceRefresh += e.Seconds;
            if (panel != null && sinceRefresh > 1) Show();     // distances change as the player walks
        });
    }

    void Close() { if (panel != null) panel.Close(); }

    void Show()
    {
        sinceRefresh = 0;
        var player = World.Player;
        if (player == null) return;
        // Hostile merchants don't trade; neither does anyone during a fight.
        var merchants = World.Characters.Where(c => c.Merchant != null && !c.IsPlayer && !c.IsHostile && !c.IsDead)
            .OrderBy(c => (c.Position - player.Position).Length()).ToList();
        int w = Ui.S(460);
        // The window stays; its rows are rebuilt (a rebuilt window would swallow a click on Trade).
        if (panel == null || shownCount != merchants.Count)
        {
            Close();
            panel = Ui.Window(this, "vendors", "Vendors in this zone" + (config.Remote ? " (trading from anywhere)" : ""), w, 40 + Math.Max(1, merchants.Count) * Ui.S(30));
            if (panel == null) return;
            Log.Info("listed " + merchants.Count + " merchant(s)" + (merchants.Count == 0 ? "" : ", nearest " + merchants[0].Name));
            panel.Closed.Add(this, e => { panel = null; rows = null; shownCount = -1; });
            shownCount = merchants.Count;
            rows = UiRows.In(panel, 10, panel.Top + 4, panel.Width - 20, Ui.S(28));
        }
        rows.Clear();
        if (merchants.Count == 0) rows.Add("No merchants here.");
        foreach (var m in merchants)
        {
            var merchant = m;
            int tiles = (int)Math.Round((m.Position - player.Position).Length());
            int seen = Variables.Global.Get("vendordirectory." + m.EntityId, -1);
            bool canTrade = (config.Remote || tiles <= config.Reach) && !Combat.InCombat;
            rows.Add(m.Name + "  -  " + Text.Count(tiles, "tile") + (seen >= 0 ? ", " + Text.Count(seen, "item") + " last time" : ", not visited"), null,
                canTrade ? UiRows.Button("Trade", () => { Close(); Trade.Open(merchant); }) : null);
        }
        Ui.Resize(panel, panel.Width, Math.Max(panel.Height, rows.Bottom + 8));
    }

}
