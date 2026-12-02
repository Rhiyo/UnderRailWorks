// WorksVersion (src/Runtime/WorksVersion.cs): parsing, ordering, mod.json "works" and the update check's choice.
// The rules are docs/Versioning.md's: 0.0.1 < 0.0.2-dev.1 < 0.0.2-dev.14 < 0.0.2; "+..." ignored.
using System.Linq;
using UnderRailWorks.Internal;
using Xunit;

public class WorksVersionTests
{
    static WorksVersion V(string s) { var v = WorksVersion.Parse(s); Assert.NotNull(v); return v; }

    [Theory]
    [InlineData("0.0.2", "0.0.2")]
    [InlineData("v0.0.2", "0.0.2")]
    [InlineData(" 1.2 ", "1.2.0")]
    [InlineData("3", "3.0.0")]
    [InlineData("0.0.2-dev.14", "0.0.2-dev.14")]
    [InlineData("0.0.2-dev.14+g638ab07", "0.0.2-dev.14+g638ab07")]
    [InlineData("0.0.2+g638ab07", "0.0.2+g638ab07")]
    public void Parses(string text, string written) { Assert.Equal(written, V(text).ToString()); }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0.9.x")]
    [InlineData("1.3.1.2")]
    [InlineData("0.0.2-")]
    [InlineData("0.0.2-dev..1")]
    [InlineData("0.0.2+")]
    [InlineData("-dev.1")]
    [InlineData("1.-2.0")]
    public void RefusesWhatIsNotAVersion(string text) { Assert.Null(WorksVersion.Parse(text)); }

    // Each one lower than the next.
    [Fact]
    public void Orders()
    {
        var order = new[] { "0.0.0", "0.0.1-dev", "0.0.1-dev.1", "0.0.1-dev.2", "0.0.1-dev.10", "0.0.1-dev.14", "0.0.1", "0.0.2-dev.1", "0.0.2-dev.14", "0.0.2", "0.0.10", "0.1.0", "1.0.0-dev.3", "1.0.0" };
        for (int i = 0; i < order.Length; i++)
            for (int j = 0; j < order.Length; j++)
                Assert.True(V(order[i]).CompareTo(V(order[j])) == i.CompareTo(j), order[i] + " vs " + order[j]);
    }

    [Fact]
    public void IgnoresBuildMetadata()
    {
        Assert.Equal(0, V("0.0.2-dev.14+gaaaaaaa").CompareTo(V("0.0.2-dev.14+gbbbbbbb")));
        Assert.True(V("0.0.2+g1").SameAs(V("0.0.2")));
    }

    [Fact]
    public void SuffixPartsAsSemVerOrdersThem()
    {
        Assert.True(V("1.0.0-alpha").CompareTo(V("1.0.0-alpha.1")) < 0);     // fewer parts lower
        Assert.True(V("1.0.0-alpha.1").CompareTo(V("1.0.0-alpha.beta")) < 0);     // numbers below words
        Assert.True(V("1.0.0-beta.2").CompareTo(V("1.0.0-beta.11")) < 0);     // numbers as numbers
        Assert.True(V("1.0.0-dev.9").CompareTo(V("1.0.0-rc.1")) < 0);     // words in ASCII order
    }

    [Fact]
    public void KnowsDevBuilds()
    {
        Assert.True(V("0.0.2-dev.14+g638ab07").IsDev);
        Assert.True(V("0.0.2-dev").IsDev);
        Assert.False(V("0.0.2").IsDev);
        Assert.False(V("0.0.2-developer").IsDev);
        Assert.False(V("0.0.2-preview.1").IsDev);
        Assert.True(V("0.0.2").IsRelease);
        Assert.Equal("0.0.3", V("0.0.2").NextPatch().ToString());
        Assert.Equal("0.0.2", V("0.0.2-dev.14+gabc").Release().ToString());
        Assert.Equal("0.0.2-dev.14", V("0.0.2-dev.14+gabc").Short());
    }

    // mod.json "works": the lowest Works a mod needs; a dev build satisfies only releases before it.
    [Theory]
    [InlineData("0.0.2", "0.0.1", true)]
    [InlineData("0.0.2", "0.0.2", true)]
    [InlineData("0.0.2", "0.0.3", false)]
    [InlineData("0.0.2-dev.14+g638ab07", "0.0.1", true)]
    [InlineData("0.0.2-dev.14+g638ab07", "0.0.2", false)]
    [InlineData("0.0.2-dev.14+g638ab07", "0.0.2-dev.3", true)]
    [InlineData("0.0.2-dev.14+g638ab07", "0.0.2-dev.14", true)]
    [InlineData("0.0.2-dev.14+g638ab07", "0.0.2-dev.15", false)]
    [InlineData("0.0.2-dev.14", "0.0.2-dev", true)]
    [InlineData("0.0.2", "0.0.2-dev.99", true)]
    public void Satisfies(string have, string need, bool ok) { Assert.Equal(ok, V(have).Satisfies(V(need))); }

    // "0.0.1-dev" in mod.json: every dev build on the way to 0.0.1 and the release itself.
    [Theory]
    [InlineData("0.0.1-dev.1")]
    [InlineData("0.0.1-dev.502+g638ab07")]
    [InlineData("0.0.1")]
    [InlineData("0.0.2-dev.3")]
    public void DevRequirementAllowsDevBuilds(string have) { Assert.True(V(have).Satisfies(V("0.0.1-dev"))); Assert.Null(WorksVersion.TooOld(V("0.0.1-dev"), V(have))); }

    [Fact]
    public void DevRequirementIsBelowItsDevBuilds() { Assert.True(V("0.0.1-dev").CompareTo(V("0.0.1-dev.1")) < 0); Assert.False(V("0.0.0").Satisfies(V("0.0.1-dev"))); }

    // The message a refused mod shows: on a dev build of the release it names, how to allow dev builds.
    [Fact]
    public void TooOldOnADevBuildOfThatRelease()
    {
        Assert.Equal("needs UnderRailWorks 0.0.1 or newer; this is a dev build of 0.0.1 (0.0.1-dev.502): the mod needs the release (or write \"works\": \"0.0.1-dev\" in its mod.json to allow dev builds)",
            WorksVersion.TooOld(V("0.0.1"), V("0.0.1-dev.502+g638ab07")));
    }

    [Fact]
    public void TooOldOtherwise()
    {
        Assert.Equal("needs UnderRailWorks 0.0.3 or newer (this is 0.0.2): update Works", WorksVersion.TooOld(V("0.0.3"), V("0.0.2")));
        Assert.Equal("needs UnderRailWorks 0.0.2 or newer (this is 0.0.1-dev.5, a dev build): update Works", WorksVersion.TooOld(V("0.0.2"), V("0.0.1-dev.5")));
        Assert.Equal("needs UnderRailWorks 0.0.1-dev.9 or newer (this is 0.0.1-dev.5, a dev build): update Works", WorksVersion.TooOld(V("0.0.1-dev.9"), V("0.0.1-dev.5")));
        Assert.Null(WorksVersion.TooOld(V("0.0.1"), V("0.0.1")));
        Assert.Null(WorksVersion.TooOld(null, V("0.0.1")));
    }

    [Fact]
    public void NoRequirementIsAlwaysMet() { Assert.True(V("0.0.1-dev.3").Satisfies(null)); }

    // The update check: a release is offered releases only; a dev build the next release and newer dev builds.
    static string Offered(string have, params string[] published) { var v = WorksVersion.Newest(published, V(have)); return v == null ? null : v.Short(); }

    [Fact]
    public void ReleaseIsNeverOfferedDevBuilds()
    {
        Assert.Null(Offered("0.0.1", "0.0.2-dev.1", "0.0.2-dev.14"));
        Assert.Equal("0.0.2", Offered("0.0.1", "0.0.2-dev.14", "0.0.2", "0.0.3-dev.2"));
        Assert.Null(Offered("0.0.2", "0.0.1", "0.0.2"));
    }

    [Fact]
    public void DevBuildIsOfferedNextReleaseAndNewerDevBuilds()
    {
        Assert.Equal("0.0.2-dev.20", Offered("0.0.2-dev.14+gabc", "0.0.1", "0.0.2-dev.3", "0.0.2-dev.20"));
        Assert.Equal("0.0.2", Offered("0.0.2-dev.14+gabc", "0.0.2-dev.3", "0.0.2-dev.20", "0.0.2"));
        Assert.Equal("0.0.3-dev.1", Offered("0.0.2-dev.14", "0.0.2", "0.0.3-dev.1"));
        Assert.Null(Offered("0.0.2-dev.14", "0.0.1", "0.0.2-dev.14", "0.0.2-dev.9"));
        Assert.Null(Offered("0.0.2-dev.14", "0.0.2-preview.1", "not a version"));     // not a dev build, not a release
    }

    [Fact]
    public void NewestIgnoresWhatIsNotAVersion() { Assert.Null(WorksVersion.Newest(new[] { "latest", "", null }.Where(x => x != null), V("0.0.1"))); }
}
