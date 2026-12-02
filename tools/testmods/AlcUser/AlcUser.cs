// Test mod (tools/smoketest/contexts.sh): references AlcBase.dll directly (requires AlcBase in mod.json).
//   alcuser.check   what the AlcBase code it's bound to says: the same as alcbase.hello (the running AlcBase's) when
//                   it runs against AlcBase's current code
using UnderRailWorks;

namespace AlcUser
{
    public sealed class AlcUserMod : WorksMod
    {
        public override void Load()
        {
            Commands.Add(this, "alcuser.check", "alcuser.check: (tests) AlcUser bound to the AlcBase Works runs", a =>
            {
                var r = "AlcUser sees " + AlcBase.Api.Hello();
                Log.Info(r);
                return r;
            });
        }
    }
}
