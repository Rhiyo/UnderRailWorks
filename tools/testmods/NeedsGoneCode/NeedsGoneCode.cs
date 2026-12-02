// Test: a mod asking for game code by a stable name this game's map doesn't have (T08069 is the game's main class;
// NoSuchMethod isn't one of its members): ModCheck refuses it by name before it loads.
using UnderRailWorks;

public sealed class NeedsGoneCode : WorksMod
{
    public override void Load() { var m = GameCode.Method("T08069", "NoSuchMethod"); Log.Info("loaded anyway: " + m); }
}
