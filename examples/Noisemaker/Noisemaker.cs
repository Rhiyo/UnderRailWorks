// Noisemaker: an UnderRailWorks mod (a player's idea). A small gadget that, thrown at a spot, ticks there for a few
// seconds; enemies (and anyone else whose AI follows up noises) within earshot go to see what it was, the way the
// game's own enemies go to check a spot where they half-saw a sneaking player. Throw it with the game's own targeting
// (from a quick slot, like a flare: AP, animation, flight); it ticks where it lands, and it's used up. Crafted
// (Devices: a digital timer and electronic scraps) or bought from Big Bret in South Gate Station. While it ticks it
// lies where it landed (a small charge with a blinking light, blocking nothing); then it shorts out in a burst of
// electricity and is gone. Several can tick at once, on the same tile too. Built from Works' API only (Items.Add,
// Items.Landing with ItemUse.Tile, Stealth.MakeNoise on Ai.Investigate, Sound.Start, World.SpawnObject,
// VisualEffects.Play, Icons.SetItemIcon, Crafting.AddRecipe, Stores.AddRestock, ModConfig).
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
    // What lies on the tile while it ticks: the game's armed charge (a small box with a blinking red light). It never
    // reaches a save: Works keeps World.SpawnObject's objects out of saves and drops them with the zone.
    const string Device = "objects\\explosives\\tnt-active";
    // How it ends: the game's electricity effects (the bolts of a shock, and its crackle on the floor) and its
    // short-circuit sound.
    const string Bolts = "electricity", Crackle = "electricitycreep", Zap = "ShortCircuited";
    const double BoltSeconds = 1.5, CrackleSeconds = 2;
    NoisemakerConfig config;
    string path, code;

    // One thrown Noisemaker, ticking where it landed.
    sealed class Ticking { public Point At; public SoundHandle Sound; public WorldObject Device; public double Left; }
    readonly System.Collections.Generic.List<Ticking> ticking = new System.Collections.Generic.List<Ticking>();

    public override void Load()
    {
        config = GetConfig<NoisemakerConfig>();
        // A copy of the flare: thrown at a spot with the game's own targeting, AP cost, animation and flight. Where it
        // lands, Items.Landing stops the flare's own landing (no flare is lit) and the ticking starts instead.
        path = Items.Add(this, "noisemaker", "devices\\flare", d =>
        {
            d.Name = "Noisemaker";
            d.Description = "A wind-up ticker in a tin. Throw it somewhere: for a few seconds it ticks loudly, and whoever hears it goes to have a look.";
            d.Value = 45;
            d.Weight = 0.3;
        });
        code = Items.CodeOf(this, "noisemaker");     // the code Items.Add gave it (Items.Code(path) needs the game's data, not up yet)
        Icons.SetItemIcon(this, code, "noisemaker.png");
        Crafting.AddRecipe(this, "noisemaker", "Noisemaker", "Devices", path,
            RecipeSlot.Item("Digital Timer", "digitalTimer", 15), RecipeSlot.Item("Electronic Scraps", "electronicScraps", 0, 2)).Count = 2;
        Stores.AddRestock(this, "bigbret", path, 3);

        Items.Landing.Add(this, Landed);
        GameEvents.Update.Add(this, e => Tick(e.Seconds));
        // Leaving the zone or loading a game: all quiet (Works has already taken the devices off the map). Not for a
        // leave another mod refused (Cancelled: the player stays, the devices go on); asked last, so every veto is in.
        Zones.Leaving.Add(this, z => { if (z.IsPlayer && !z.Cancelled) StopAll("zone left"); }, HookOrder.Last);
        GameEvents.GameLoaded.Add(this, e => StopAll("game loaded"));
    }

    void Landed(ItemUse u)
    {
        if (u.Item == null || u.Item.Code != code || u.Tile == null) return;
        u.Cancel();     // never the flare's own landing (its light, its burning)
        var t = new Ticking { At = u.Tile.Value, Left = config.Seconds };
        t.Sound = Sound.Start(this, Beep, 1f, loop: true);
        // On the tile with whatever is already there (a character, a bag, another Noisemaker): it blocks nothing.
        t.Device = World.SpawnObject(Device, t.At);
        if (t.Device != null) t.Device.Name = "Noisemaker";
        ticking.Add(t);
        Volume(t);
        var sent = Stealth.MakeNoise(t.At, config.Radius);
        Log.Info("noisemaker landed at " + t.At.X + "," + t.At.Y + " (radius " + config.Radius + (t.Sound == null ? ", no sound" : "") + (t.Device == null ? ", no device" : "") + "): " + sent.Count + " going to look"
            + (sent.Count > 0 ? ": " + string.Join(", ", sent.Select(c => c.Name).ToArray()) : "") + "; ticking " + ticking.Count);
    }

    // Each one ticks for Seconds, fading with the player's distance from it; then it shorts out.
    void Tick(double seconds)
    {
        if (ticking.Count == 0) return;
        if (World.Player == null) { StopAll("no player"); return; }
        foreach (var t in ticking.ToList())
        {
            t.Left -= seconds;
            if (t.Left > 0) { Volume(t); continue; }
            ticking.Remove(t);
            if (t.Sound != null) t.Sound.Stop();
            var area = World.Player.Area;
            var middle = new Vector3(t.At.X + 0.5f, t.At.Y + 0.5f, 0);
            bool bolts = VisualEffects.Play(Bolts, area, middle + new Vector3(0, 0, 0.2f), 0, BoltSeconds);
            bool crackle = VisualEffects.Play(Crackle, area, middle, 0, CrackleSeconds);
            Sound.Play(Zap, Heard(t.At));
            bool removed = t.Device != null && t.Device.Remove();
            Log.Info("noisemaker shorted out at " + t.At.X + "," + t.At.Y + ": effects " + bolts + "/" + crackle + ", device removed " + removed + "; ticking " + ticking.Count);
        }
    }

    // How loud it is where the player stands: full next to it, fading over 30 tiles (never below 0.15).
    static float Heard(Point at)
    {
        var p = World.Player;
        if (p == null) return 0.15f;
        float d = Vector2.Distance(new Vector2(p.Position.X, p.Position.Y), new Vector2(at.X, at.Y));
        return MathHelper.Clamp(1f - d / 30f, 0.15f, 1f);
    }

    static void Volume(Ticking t) { if (t.Sound != null) t.Sound.Volume = Heard(t.At); }

    void StopAll(string why)
    {
        if (ticking.Count == 0) return;
        foreach (var t in ticking)
        {
            if (t.Sound != null) t.Sound.Stop();
            if (t.Device != null) t.Device.Remove();
        }
        Log.Info("noisemaker: " + why + ": " + ticking.Count + " stopped, sounds playing " + ticking.Count(t => t.Sound != null && t.Sound.IsPlaying) + ", devices on the map " + ticking.Count(t => t.Device != null && World.ObjectIds.Contains(t.Device.EntityId)));
        ticking.Clear();
    }
}
