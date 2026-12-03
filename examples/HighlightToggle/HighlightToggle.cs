// Highlight Toggle: an UnderRailWorks mod. The game highlights (creature outlines, usable objects) only while the
// Highlight key is held; this makes a press of that key switch highlighting on, and the next press off again. The key
// is the one the player bound in Options -> Controls (Keybinds.GameKey("Highlight"), Tab by default), read every
// update, so a rebind applies at once. While the toggle is off, holding the key works as stock (the game's own read);
// while it is on, Highlight.Request keeps highlighting on. Settings (Options -> Works): start each game with it on,
// and a short notice over the player when it switches. Built from Works' API only (Highlight, Keybinds, Input,
// GameEvents, Notify, ModConfig).
using System;
using UnderRailWorks;

[assembly: System.Reflection.AssemblyVersion("1.0.0")]

public sealed class HighlightToggleConfig : ModConfig
{
    [Header("Highlight Toggle")]
    [Label("Start each game with highlighting on"), Tooltip("When a game is loaded or started, highlighting starts switched on (as if you had pressed the Highlight key once).")]
    public bool StartOn = false;
    [Label("Show a notice when toggled"), Tooltip("A short \"Highlighting on\" / \"Highlighting off\" over your character when you press the key.")]
    public bool Notice = true;
}

public sealed class HighlightToggle : WorksMod
{
    HighlightToggleConfig config;
    bool on;

    public override void Load()
    {
        config = GetConfig<HighlightToggleConfig>();
        Highlight.Request(this, () => on);
        GameEvents.GameStarted.Add(this, e => { on = config.StartOn; if (on) Log.Info("HighlightToggle: highlighting on (start of game)"); });
        GameEvents.Update.Add(this, e => Tick());
    }

    void Tick()
    {
        if (!Hud.Exists || Input.Typing) return;
        var key = Keybinds.GameKey("Highlight");
        if (key == Microsoft.Xna.Framework.Input.Keys.None || !Input.Pressed(key)) return;
        on = !on;
        Log.Info("HighlightToggle: highlighting " + (on ? "on" : "off") + " (" + key + ")");
        if (config.Notice) Notify.OverPlayer(on ? "Highlighting on" : "Highlighting off");
    }
}
