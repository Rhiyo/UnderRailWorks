// The smallest UnderRailWorks mod: a line in the log when it loads, a message over the player on arriving in a zone,
// and a console command ("helloworks.where", in the console that the ` key opens) that says where the player is.
using UnderRailWorks;

public sealed class HelloWorks : WorksMod
{
    // Runs once when Works loads the mod. Everything is registered with `this`, so Works can remove it again when the
    // mod is switched off or reloaded.
    public override void Load()
    {
        Log.Info("hello from HelloWorks");     // UnderRailWorks\UnderRailWorks.log: "mods: HelloWorks: hello from HelloWorks"

        // Every time the player arrives in a zone (also after loading a save).
        GameEvents.ZoneLoaded.Add(this, e =>
        {
            Log.Info("arrived in " + e.Zone + (e.FirstVisit ? " (first visit)" : ""));
            Notify.OverPlayer(e.FirstVisit ? "Somewhere new." : "Back again.");
        });

        // A console command: returns the line the console prints. Named after the mod, so it never hides one of the game's.
        Commands.Add(this, "helloworks.where", "helloworks.where: says where you are", args =>
        {
            var player = World.Player;
            if (player == null) return "Hello! (no game running: load a save first)";
            var p = player.Position;
            return "Hello, " + player.Name + ": zone " + World.ZoneId + ", area " + player.Area?.Name + ", tile " + (int)p.X + ", " + (int)p.Y;
        });
    }
}
