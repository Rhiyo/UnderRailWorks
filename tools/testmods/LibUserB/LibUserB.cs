// Test mod (tools/smoketest/contexts.sh): ships SameLib.dll (2.0.0.0) beside its own DLL, as LibUserA ships another
// build of it. Each mod's DLLs load in a context of their own, so both run, each on its own copy.
//   libb.answer   what its SameLib says, its assembly version, and how many calls that copy has counted
using UnderRailWorks;

namespace LibUserB
{
    public sealed class LibUserBMod : WorksMod
    {
        public override void Load()
        {
            Commands.Add(this, "libb.answer", "libb.answer: (tests) what LibUserB's SameLib says", a =>
            {
                SameLib.Lib.Calls++;
                var r = "LibUserB: " + SameLib.Lib.Answer() + " " + typeof(SameLib.Lib).Assembly.GetName().Version + " calls " + SameLib.Lib.Calls;
                Log.Info(r);
                return r;
            });
        }
    }
}
