// ModIds (src/Runtime/ModIds.cs): the rules for mod ids, shared by Works' loader and the launcher's run of mods' patchers.
using UnderRailWorks.Internal;
using Xunit;

public class ModIdsTests
{
    [Theory]
    [InlineData("WallVision")]
    [InlineData("a")]
    [InlineData("9lives")]
    [InlineData("my_mod")]
    [InlineData("my-mod")]
    [InlineData("Ui")]
    [InlineData("CONSOLE")]
    [InlineData("COM10")]
    [InlineData("LPT0")]
    public void Valid(string id) { Assert.Null(ModIds.Problem(id)); Assert.Null(ModIds.Refused(id)); }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("my.mod")]
    [InlineData("my mod")]
    [InlineData("my:mod")]
    [InlineData("my/mod")]
    [InlineData("my\\mod")]
    [InlineData("_mod")]
    [InlineData("-mod")]
    [InlineData("modé")]
    [InlineData("CON")]
    [InlineData("con")]
    [InlineData("Nul")]
    [InlineData("PRN")]
    [InlineData("AUX")]
    [InlineData("COM1")]
    [InlineData("com9")]
    [InlineData("LPT1")]
    [InlineData("lpt9")]
    public void Malformed(string id) { Assert.NotNull(ModIds.Problem(id)); Assert.NotNull(ModIds.Refused(id)); }

    [Fact]
    public void Length()
    {
        Assert.Null(ModIds.Problem(new string('a', 64)));
        Assert.NotNull(ModIds.Problem(new string('a', 65)));
    }

    [Theory]
    [InlineData("Works")]
    [InlineData("works")]
    [InlineData("profiles")]
    [InlineData("TOKENS")]
    [InlineData("UnderRailWorks")]
    [InlineData("underrailworksExtra")]
    [InlineData("game")]
    [InlineData("UnderRail")]
    [InlineData("BepInEx")]
    [InlineData("Harmony")]
    [InlineData("steam")]
    [InlineData("GOG")]
    [InlineData("galaxy")]
    [InlineData("FNA")]
    [InlineData("player")]
    [InlineData("all")]
    [InlineData("None")]
    public void Reserved(string id) { Assert.Null(ModIds.Problem(id)); Assert.True(ModIds.Reserved(id)); Assert.Contains("reserved", ModIds.Refused(id)); }

    // --- Names written into saves ----------------------------------------------------------------------------------

    [Fact]
    public void PackNames()
    {
        Assert.Equal("mymod.met_bob", ModIds.PackName("met_bob", "MyMod"));
        Assert.Equal("othermod.met_bob", ModIds.PackName("OtherMod.met_bob", "MyMod"));
        Assert.Equal("talked.to.bob", ModIds.PackName("talked.to.bob", "MyMod"));     // mod "talked", its "to.bob"
        Assert.Equal("global_xpbl_x", ModIds.PackName("game:global_xpbl_x", "MyMod"));
        Assert.Equal("met_bob", ModIds.PackName("met_bob", null));
        Assert.Null(ModIds.PackName(null, "MyMod"));
    }

    [Theory]
    [InlineData(".x")]
    [InlineData("x.")]
    [InlineData("my mod.x")]
    [InlineData("_x.y")]
    [InlineData("CON.x")]
    public void PackNamesRefused(string name) { Assert.Throws<System.FormatException>(() => ModIds.PackName(name, "MyMod")); }

    [Fact]
    public void ModIdLowerCased()
    {
        Assert.Equal(ModIds.Qualified("MyMod", "x"), ModIds.Qualified("mymod", "x"));
        Assert.Equal("works.mymod.stim", ModIds.ItemCode("MyMod", "stim"));
        Assert.Equal("works\\mymod\\stim", ModIds.ItemPath("MyMod", "stim"));
        Assert.Equal("mod:mymod:focused", ModIds.StatusCode("MyMod", "focused"));
        Assert.Equal("mymod:charm", ModIds.SlotKey("MyMod", "charm"));
        Assert.Equal("works_once:mymod:welcome", ModIds.OnceRecord("MyMod", "welcome"));
        Assert.Equal(ModIds.FeatKey("MyMod", "PackRat"), ModIds.FeatKey("mymod", "packrat"));
    }

    [Fact]
    public void FeatKeys()
    {
        Assert.Equal("mod_wallvision__packrat", ModIds.FeatKey("WallVision", "packrat"));
        Assert.Equal("mod_my_2dmod__pack_5frat", ModIds.FeatKey("my-mod", "pack_rat"));
        // Pairs the old key ("mod_<mod>_<id>", non-alphanumerics as '_') made meet.
        var keys = new[] { ModIds.FeatKey("a_b", "c"), ModIds.FeatKey("a", "b_c"), ModIds.FeatKey("a-b", "c"), ModIds.FeatKey("a", "b-c"),
            ModIds.FeatKey("a_", "_b"), ModIds.FeatKey("a", "__b"), ModIds.FeatKey("a__", "b"), ModIds.FeatKey("ClashA_feat", "one"), ModIds.FeatKey("ClashA", "feat_one"),
            ModIds.FeatKey("a", "b\u00e9"), ModIds.FeatKey("a", "b_e9") };
        Assert.Equal(keys.Length, new System.Collections.Generic.HashSet<string>(keys).Count);
        foreach (var k in keys) Assert.Matches("^mod_[a-z0-9_]+$", k);
    }

    [Theory]
    [InlineData("stim")]
    [InlineData("pack_rat")]
    [InlineData("Lucky-Pick2")]
    public void ContentIds(string id) { Assert.Null(ModIds.ContentIdProblem(id)); Assert.Equal(id, ModIds.CheckContentId("item", id)); }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a.b")]
    [InlineData("a:b")]
    [InlineData("a\\b")]
    [InlineData("a/b")]
    [InlineData("a b")]
    [InlineData("a\tb")]
    public void ContentIdsRefused(string id) { Assert.NotNull(ModIds.ContentIdProblem(id)); Assert.Throws<System.ArgumentException>(() => ModIds.CheckContentId("item", id)); }

    // --- mod.json values -------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Other", "Other", null)]
    [InlineData(" Other ", "Other", null)]
    [InlineData("Other >= 1.2", "Other", "1.2.0.0")]
    [InlineData("Other>=v1.2.3", "Other", "1.2.3.0")]
    [InlineData("Other@1.2.0-beta", "Other", "1.2.0.0")]
    [InlineData("Other@1.2", "Other", "1.2.0.0")]     // '@' means at least, as ">="
    [InlineData("Other >= 1.2.3.4", "Other", "1.2.3.4")]
    [InlineData("Other >= 2-dev.3", "Other", "2.0.0.0")]
    public void Dependencies(string text, string id, string min)
    {
        string got; System.Version v;
        Assert.Null(ModIds.ParseDependency(text, out got, out v));
        Assert.Equal(id, got);
        Assert.Equal(min, v == null ? null : v.ToString());
    }

    [Theory]
    [InlineData("Other < 2.0")]
    [InlineData("Other > 1.0")]
    [InlineData("Other >= ")]
    [InlineData("Other@latest")]
    [InlineData("Other == 1.0")]
    [InlineData("")]
    [InlineData(">= 1.0")]
    [InlineData("my.mod")]
    [InlineData("Other >= 1.2 < 2")]          // a range: refused, never read with the bound dropped
    [InlineData("Other >= 1.2, < 2.0")]
    [InlineData("Other >= 1.2 || 2.0")]
    [InlineData("Other@^1.2")]
    [InlineData("Other >= 1.2+build")]
    [InlineData("Other >= 1.2.3.4.5")]
    [InlineData("Other >= 1.2-")]
    [InlineData("Other >= 1..2")]
    [InlineData("Other >= 1.2.")]
    [InlineData("Other >= 1.2-beta 2")]
    public void DependenciesRefused(string text)
    {
        string id; System.Version v;
        Assert.NotNull(ModIds.ParseDependency(text, out id, out v));
        Assert.Null(id);
    }

    // Mods' versions compare as SemVer and Works' own: a suffix is lower than the same numbers without one.
    [Theory]
    [InlineData("1.2.0-beta", "1.2.0", -1)]
    [InlineData("1.2.0", "1.2.0-beta", 1)]
    [InlineData("1.2", "1.2.0", 0)]
    [InlineData("1.2.0-beta.2", "1.2.0-beta.10", -1)]
    [InlineData("1.2.0-beta.10", "1.2.0-rc.1", -1)]
    [InlineData("1.2.0-rc.1", "1.1.9", 1)]
    [InlineData("0.0.1-dev.1", "0.0.1", -1)]
    [InlineData("1.2.0-beta+abc", "1.2.0-beta", 0)]
    public void VersionsCompared(string a, string b, int expected)
    {
        Assert.Equal(expected, ModIds.Compare(ModIds.ParseVersion(a), ModIds.PreOf(a), ModIds.ParseVersion(b), ModIds.PreOf(b)));
    }

    [Fact]
    public void DependencyKeepsSuffix()
    {
        string id, pre; System.Version v;
        Assert.Null(ModIds.ParseDependency("Other >= 1.2.0-beta", out id, out v, out pre));
        Assert.Equal("beta", pre);
        Assert.True(ModIds.Compare(ModIds.ParseVersion("1.2.0-rc.1"), "rc.1", v, pre) >= 0);
        Assert.True(ModIds.Compare(ModIds.ParseVersion("1.2.0-alpha"), "alpha", v, pre) < 0);
        Assert.Null(ModIds.ParseDependency("Other >= 1.2.0", out id, out v, out pre));
        Assert.Null(pre);
    }

    [Fact]
    public void HighestUpdateRanksReleaseAboveBeta()
    {
        Assert.Equal("1.3.0", UpdateKey.Highest(new[] { "1.3.0-beta", "1.3.0", "1.2.9" }));
        Assert.Equal("1.3.0-rc.1", UpdateKey.Highest(new[] { "1.3.0-beta", "1.3.0-rc.1", "1.2.9" }));
    }
}
