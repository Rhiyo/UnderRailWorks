// UpdateKey (src/Runtime/UpdateKeys.cs): mod.json updateKeys, checked before they go into a URL, and release tags.
using System.Collections.Generic;
using UnderRailWorks.Internal;
using Xunit;

public class UpdateKeysTests
{
    static UpdateKey Ok(string text) { string why; var k = UpdateKey.Parse(text, out why); Assert.True(k != null, why); return k; }
    static void Bad(string text) { string why; Assert.Null(UpdateKey.Parse(text, out why)); Assert.False(string.IsNullOrEmpty(why)); }

    [Fact]
    public void GitHubRepo() { var k = Ok("GitHub:Rhiyo/UnderRailWorks"); Assert.True(k.GitHub); Assert.Equal("Rhiyo/UnderRailWorks", k.Repo); Assert.Equal("v", k.Prefix); Assert.Equal("https://github.com/Rhiyo/UnderRailWorks/releases/latest", k.Page); }

    [Fact]
    public void GitHubWithPrefixAndDev() { var k = Ok("GitHub:owner/repo.name@Wall_Vision+dev"); Assert.Equal("Wall_Vision-v", k.Prefix); Assert.True(k.Dev); Assert.Equal("owner/repo.name", k.Repo); Assert.Equal("https://github.com/owner/repo.name/releases", k.Page); }

    [Fact]
    public void DevOrPrefixGetTheList()
    {
        Assert.Equal("https://github.com/Rhiyo/UnderRailWorks/releases", Ok("GitHub:Rhiyo/UnderRailWorks+dev").Page);
        Assert.Equal("https://github.com/Rhiyo/UnderRailWorks/releases", Ok("GitHub:Rhiyo/UnderRailWorks@WallVision").Page);
    }

    [Fact]
    public void Nexus() { var k = Ok("Nexus:123"); Assert.True(k.Nexus); Assert.Equal(123, k.NexusId); }

    [Theory]
    [InlineData("GitHub:owner/../../users")]
    [InlineData("GitHub:owner/repo/extra")]
    [InlineData("GitHub:owner/..")]
    [InlineData("GitHub:own er/repo")]
    [InlineData("GitHub:-owner/repo")]
    [InlineData("GitHub:owner/repo?x=1")]
    [InlineData("GitHub:owner/repo#frag")]
    [InlineData("GitHub:owner/repo@bad/prefix")]
    [InlineData("GitHub:owner")]
    [InlineData("Nexus:12a")]
    [InlineData("Nexus:-1")]
    [InlineData("Nexus:")]
    [InlineData("Thunderstore:x")]
    [InlineData("")]
    [InlineData(null)]
    public void RefusedBeforeAnyUrl(string text) { Bad(text); }

    static Dictionary<string, object> R(string tag, bool pre = false, bool draft = false) { return new Dictionary<string, object> { { "tag_name", tag }, { "prerelease", pre }, { "draft", draft } }; }

    [Fact]
    public void VersionsSkipDraftsAndPrereleasesAndOtherPrefixes()
    {
        var releases = new List<object> { R("v1.2.0"), R("v1.3.0", pre: true), R("v9.0.0", draft: true), R("Other-v5.0.0"), R("v1.10.0") };
        var k = Ok("GitHub:a/b");
        Assert.Equal(new[] { "1.2.0", "1.10.0" }, k.Versions(releases));
        Assert.Equal("1.10.0", UpdateKey.Highest(k.Versions(releases)));
        Assert.Equal(new[] { "5.0.0" }, Ok("GitHub:a/b@Other").Versions(releases));
        Assert.Contains("1.3.0", Ok("GitHub:a/b+dev").Versions(releases));
    }
}
