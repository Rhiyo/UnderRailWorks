// SideFile (src/Runtime/SideFile.cs): Works' file beside a save (UnderRailWorks.json) and beside an exported character
// (<name>.char.works.json), written back by an older Works without losing what a newer one added.
using System.Collections.Generic;
using UnderRailWorks.Internal;
using Xunit;

public class SideFileTests
{
    static readonly string[] SaveKeys = { "format", "works", "mods", "versions", "running", "zone" };

    // A file a later Works wrote: a higher format, a key of its own at the root, one inside a mod's section.
    const string Newer = @"{ ""format"": 3, ""works"": ""0.0.9"", ""mods"": { ""a"": { ""x"": 1, ""future"": true } },
        ""versions"": { ""a"": ""1.0.0"" }, ""running"": [""a""], ""zone"": { ""id"": ""a.cave"" },
        ""ledger"": { ""kept"": [1, 2, 3] }, ""flags"": ""yes"" }";

    [Fact]
    public void NewerFileRoundTrip()
    {
        var read = (Dictionary<string, object>)Json.Parse(Newer);
        Assert.Equal(3.0, SideFile.FormatOf(read));
        var mods = (Dictionary<string, object>)read["mods"];     // as SaveFiles.Load keeps the sections
        ((Dictionary<string, object>)mods["a"])["x"] = 2.0;      // a mod changed its data
        var own = new Dictionary<string, object> { { "works", "0.0.1" }, { "mods", mods }, { "versions", new Dictionary<string, object> { { "a", "1.1.0" } } }, { "running", new List<object> { "a" } } };
        var written = SideFile.Merge(read, own, SaveKeys, 1);
        var back = (Dictionary<string, object>)Json.Parse(Json.Write(written));

        Assert.Equal(3.0, SideFile.FormatOf(back));                                    // never lowered
        Assert.Equal("0.0.1", back["works"]);                                          // Works' own keys are this one's
        Assert.Equal("yes", back["flags"]);                                            // a later Works' keys kept
        Assert.Equal(3, ((List<object>)((Dictionary<string, object>)back["ledger"])["kept"]).Count);
        var a = (Dictionary<string, object>)((Dictionary<string, object>)back["mods"])["a"];
        Assert.Equal(2.0, a["x"]);
        Assert.Equal(true, a["future"]);                                                // inside a section too
        Assert.False(back.ContainsKey("zone"));                                         // Works' own key, not written now: gone
        Assert.True(SideFile.HasOthers(read, SaveKeys));
    }

    [Fact]
    public void OlderOrNoFile()
    {
        var own = new Dictionary<string, object> { { "works", "0.0.1" }, { "mods", new Dictionary<string, object>() } };
        var fresh = SideFile.Merge(null, own, SaveKeys, 1);
        Assert.Equal(1.0, SideFile.FormatOf(fresh));
        Assert.Equal(3, fresh.Count);
        Assert.False(SideFile.HasOthers(null, SaveKeys));
        var old = (Dictionary<string, object>)Json.Parse(@"{ ""format"": 1, ""works"": ""0.0.1"", ""mods"": {} }");
        Assert.False(SideFile.HasOthers(old, SaveKeys));
        Assert.Equal(1.0, SideFile.FormatOf(SideFile.Merge(old, own, SaveKeys, 1)));
        Assert.Equal(1.0, SideFile.FormatOf((Dictionary<string, object>)Json.Parse(@"{ ""format"": ""x"" }")));
    }
}
