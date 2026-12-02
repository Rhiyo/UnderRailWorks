// GameBuilds.Decide (src/Installer/GameBuilds.cs): which game exes the launcher builds the patched game for.
using System.Collections.Generic;
using Xunit;

public class GameBuildsTests
{
    static readonly Dictionary<string, string> Known = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase) { { "AAAA", "UnderRail 1.3.1.2 (Steam)" } };
    static readonly string[] Versions = { "1.3.1.2" };

    [Fact]
    public void KnownBuildIsPatched()
    {
        var v = GameBuilds.Decide("aaaa", "1.3.1.2", Known, Versions);
        Assert.True(v.Ok);
        Assert.Contains("Steam", v.Note);
    }

    [Fact]
    public void UnknownExeOfSupportedVersionIsPatchedWithANote()
    {
        var v = GameBuilds.Decide("BBBB", "1.3.1.2", Known, Versions);
        Assert.True(v.Ok);
        Assert.Contains("not in Works' list", v.Note);
        Assert.Contains("BBBB", v.Note);
    }

    [Fact]
    public void OtherVersionIsRefused()
    {
        var v = GameBuilds.Decide("BBBB", "1.3.2.0", Known, Versions);
        Assert.False(v.Ok);
        Assert.Contains("UnderRail 1.3.2.0", v.Why);
        Assert.Contains("supports 1.3.1.2", v.Why);
    }

    [Fact]
    public void UnreadableVersionIsRefused()
    {
        var v = GameBuilds.Decide("BBBB", null, Known, Versions);
        Assert.False(v.Ok);
        Assert.Contains("unknown version", v.Why);
    }

    [Fact]
    public void KnownBuildWinsEvenWhenVersionUnreadable()
    {
        Assert.True(GameBuilds.Decide("AAAA", null, Known, Versions).Ok);
    }

    [Fact]
    public void TheShippedListHasTheSteamBuild()
    {
        Assert.True(GameBuilds.Decide("0046fd2c81955dff092f2cf00d1f60f8", "1.3.1.2").Ok);
    }
}
