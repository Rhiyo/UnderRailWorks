// Noisemaker: an UnderRailWorks mod (a player's idea). A small gadget that, thrown at a spot, ticks there for a few
// seconds; enemies (and anyone else whose AI follows up noises) within earshot go to see what it was, the way the
// game's own enemies go to check a spot where they half-saw a sneaking player. Throw it with the game's own targeting
// (from a quick slot, like a flare); it's used up. Crafted (Devices: a digital timer and electronic
// scraps) or bought from Big Bret in South Gate Station. Built from Works' API only (Items.Add, Items.Using with
// ItemUse.Tile, Stealth.MakeNoise on Ai.Investigate, Sound.Start, Icons.SetItemIcon, Crafting.AddRecipe,
// Stores.AddRestock, ModConfig).
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using UnderRailWorks;

[assembly: System.Reflection.AssemblyVersion("1.0.0")]

public sealed class NoisemakerConfig : ModConfig
{
    [Header("Noisemaker")]
    [Label("Heard within (tiles)"), Range(3, 25), Tooltip("Characters this close to where it lands go to look (walls don't stop it, as with the game's own noises).")]
    public int Radius = 10;
    [Label("Beeps for (seconds)"), Range(2, 15)]
    public int Seconds = 5;
}

public sealed class Noisemaker : WorksMod
{
    // The game's sound it plays, looped: a charge's timer tick.
    const string Beep = "ExplosiveTick";
    NoisemakerConfig config;
    string path, code;
    SoundHandle sound;
    Point at;
    double left;

    public override void Load()
    {
        config = GetConfig<NoisemakerConfig>();
        // A copy of the flare: thrown at a spot with the game's own targeting and AP cost. Items.Using stops the flare's
        // own throw (no flare is lit) and makes the noise instead.
        path = Items.Add(this, "noisemaker", "devices\\flare", d =>
        {
            d.Name = "Noisemaker";
            d.Description = "A wind-up ticker in a tin. Throw it somewhere: for a few seconds it ticks loudly, and whoever hears it goes to have a look.";
            d.Value = 45;
            d.Weight = 0.3;
        });
        code = "works." + Id + ".noisemaker";     // Items.Add's code for it (Items.Code needs the game's data, not up yet)
        Icons.SetItemIcon(this, code, "noisemaker.png");
        Crafting.AddRecipe(this, "noisemaker", "Noisemaker", "Devices", path,
            RecipeSlot.Item("Digital Timer", "digitalTimer", 15), RecipeSlot.Item("Electronic Scraps", "electronicScraps", 0, 2)).Count = 2;
        Stores.AddRestock(this, "bigbret", path, 3);

        Items.Using.Add(this, Thrown);
        GameEvents.Update.Add(this, Tick);
        GameEvents.ZoneLeaving.Add(this, z => Quiet());
        GameEvents.GameLoaded.Add(this, Quiet);
    }

    void Thrown(ItemUse u)
    {
        if (u.Item == null || u.Item.Code != code) return;
        u.Cancel = true;     // never the flare's own throw
        var who = u.Character;
        if (who == null || u.Tile == null) return;
        if (Combat.InCombat) { if (who.IsPlayer) Notify.OverPlayer("No use in a fight: they're already looking"); return; }
        if (who.Inventory.Take(code, 1, false) < 1) return;
        at = u.Tile.Value;
        Quiet();
        sound = Sound.Start(this, Beep, 1f, loop: true);
        left = config.Seconds;
        var sent = Stealth.MakeNoise(at, config.Radius);
        Log.Info("noisemaker at " + at.X + "," + at.Y + " (radius " + config.Radius + (sound == null ? ", no sound" : "") + "): " + sent.Count + " going to look"
            + (sent.Count > 0 ? ": " + string.Join(", ", sent.Select(c => c.Name).ToArray()) : ""));
    }

    // The ticking fades with the player's distance from it, and stops after Seconds.
    void Tick(double seconds)
    {
        if (sound == null) return;
        left -= seconds;
        var p = World.Player;
        if (left <= 0 || p == null) { Quiet(); return; }
        float d = Vector2.Distance(new Vector2(p.Position.X, p.Position.Y), new Vector2(at.X, at.Y));
        sound.Volume = MathHelper.Clamp(1f - d / 30f, 0.15f, 1f);
    }

    void Quiet()
    {
        if (sound != null) sound.Stop();
        sound = null;
    }
}
