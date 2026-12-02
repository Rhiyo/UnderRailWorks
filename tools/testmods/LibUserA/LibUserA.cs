// Test mod (tools/smoketest/contexts.sh): ships SameLib.dll (1.0.0.0) beside its own DLL, as LibUserB ships another
// build of it. Each mod's DLLs load in a context of their own, so both run, each on its own copy.
//   liba.answer   what its SameLib says, its assembly version, and how many calls that copy has counted
using UnderRailWorks;

namespace LibUserA
{
    public sealed class LibUserAMod : WorksMod
    {
        public override void Load()
        {
            Commands.Add(this, "liba.answer", "liba.answer: (tests) what LibUserA's SameLib says", a =>
            {
                SameLib.Lib.Calls++;
                var r = "LibUserA: " + SameLib.Lib.Answer() + " " + typeof(SameLib.Lib).Assembly.GetName().Version + " calls " + SameLib.Lib.Calls;
                Log.Info(r);
                return r;
            });
        }
    }
}
