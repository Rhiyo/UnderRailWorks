// Test mod: compiled against another UnderRailWorks.dll (the stand-in in tools/testmods/NeedsNewer, AssemblyVersion
// 9.9.9.0) and asking for an older Works in mod.json, but using only what this Works has. It must load: its reference
// to UnderRailWorks 9.9.9.0 is answered with this Works (ModLoader's AssemblyResolve), and what it uses is checked
// member by member (ModCheck), not by the number.
using UnderRailWorks;
public sealed class OldButFine : WorksMod
{
    public override void Load() { }
}
