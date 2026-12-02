// Test mod (tools/smoketest/loader.sh): startsOff, so the test switches it on from the main menu and its code is loaded
// from memory (no Assembly.Location), as for any mod switched on in a session, reloaded or loaded with HotReload.
//   gp.stash     puts a GuardProbe.Probe into the game's global variables (saved with the game), by reflection: the
//                public Variables only take plain values, as mods should
//   gp.unstash   takes it out again
// A save in between must be refused by Works' SaveGuard (the stock game couldn't load it), with the type named.
using System;
using System.Reflection;
using UnderRailWorks;

namespace GuardProbe
{
    [Serializable]
    public sealed class Probe { public string Note = "a mod's object in the save"; }

    public sealed class GuardProbeMod : WorksMod
    {
        const string Name = "gp_probe";
        public override void Load()
        {
            Log.Info("loaded from " + (string.IsNullOrEmpty(typeof(Probe).Assembly.Location) ? "memory" : "a file"));
            Commands.Add(this, "gp.stash", "gp.stash: (tests) a GuardProbe object into the game's global variables", a =>
            {
                var source = typeof(Variables).GetField("source", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Variables.Global) as Delegate;
                var props = source == null ? null : source.DynamicInvoke();
                if (props == null) return "no game loaded";
                props.GetType().GetProperty("Item", new[] { typeof(string) }).SetValue(props, new Probe(), new object[] { Name });
                return "stashed: " + Variables.Global.Has(Name);
            });
            Commands.Add(this, "gp.unstash", "gp.unstash: (tests) takes it out again", a => { Variables.Global.Remove(Name); return "unstashed: " + !Variables.Global.Has(Name); });
        }
    }
}
