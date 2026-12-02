// Test mod (tools/smoketest/loader.sh): its folder also holds npnative.dll (native, not .NET: Works mustn't load it
// as code) and ProbeLib.dll (a library whose public type derives from one in MissingBase.dll, which isn't shipped: its
// types can't be listed, so it mustn't be searched for entry points, or fail the mod). startsOff: switched on in the
// session, its code comes from memory, where .NET's own DllImport search has no folder to look in.
using System.Runtime.InteropServices;
using UnderRailWorks;

public sealed class NativeProbe : WorksMod
{
    [DllImport("npnative")] static extern int np_answer();

    public override void Load()
    {
        Log.Info("native answer " + np_answer() + " (code from " + (string.IsNullOrEmpty(typeof(NativeProbe).Assembly.Location) ? "memory" : "a file") + ")");
    }
}
