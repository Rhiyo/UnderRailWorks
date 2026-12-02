// A starting point: a line in Works' log, a setting, a key, a translated message, per-save data.
using Microsoft.Xna.Framework.Input;
using UnderRailWorks;

// The mod's settings: Works keeps them in UnderRailWorks\config\MyMod.ini and shows them in Options -> Works.
public sealed class MyModConfig : ModConfig
{
    [Header("My Mod")]
    [Label("Greet on load")] public bool Greet = true;
}

public sealed class MyMod : WorksMod
{
    MyModConfig config;
    Keybind key;

    // Runs once when Works loads the mod (and again after a hot reload). Register everything here, with `this`.
    public override void Load()
    {
        Log.Info("loaded");     // UnderRailWorks\UnderRailWorks.log: "[Info ] mods: MyMod: loaded"
        config = GetConfig<MyModConfig>();
        key = Keybinds.Add(this, "hello", "Say hello", Keys.None);     // the player binds it in Options -> Controls
        GameEvents.GameLoaded.Add(this, e =>
        {
            int loads = SaveData.Get("loads", 0) + 1;      // kept with the save
            SaveData.Set("loads", loads);
            Log.Info("a saved game loaded, " + loads + " times so far");
            if (config.Greet) Notify.Log(T("welcome", loads));     // the game's chat log, in the player's language
        });
        GameEvents.Update.Add(this, e => { if (key.Pressed) Notify.OverPlayer(T("hello")); });
    }
}
