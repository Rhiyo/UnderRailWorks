// ModIni (src/Runtime/ModIni.cs): the line rules of mods' settings files (ModSettings).
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks.Internal;
using Xunit;

public class ModIniTests
{
    static Dictionary<string, string> Read(string text, out int format)
    {
        var d = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
        format = ModIni.Parse(text.Split('\n'), d);
        return d;
    }

    [Fact]
    public void FormatLineReadAndKeptOutOfKeys()
    {
        int format;
        var d = Read("@version=1\n; a comment\n[Section]\nStrength = 75\n# another\nName=x=y\n@future=3\n", out format);
        Assert.Equal(1, format);
        Assert.Equal(new[] { "Strength", "Name" }, d.Keys.ToArray());
        Assert.Equal("x=y", d["name"]);
        Read("Strength=75", out format);
        Assert.Equal(0, format);
    }

    [Fact]
    public void WorksOwnLinesApart()
    {
        // "@" lines (a window's place, "@window.<id>") are Works' own: read apart, never among the mod's keys, and
        // Set writes one without touching the mod's key of the same name.
        var d = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
        var works = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
        ModIni.Parse("@version=1\nwindow.ledger=1,2\n@window.ledger=10,20\n".Split('\n'), d, works);
        Assert.Equal("1,2", d["window.ledger"]);
        Assert.Equal("10,20", works["@window.ledger"]);
        Assert.Equal("1", works["@version"]);
        var lines = ModIni.Set(new[] { "@version=1", "window.ledger=1,2" }, "@window.ledger", "5,6");
        Assert.Equal(new[] { "@version=1", "window.ledger=1,2", "@window.ledger=5,6" }, lines.ToArray());
    }

    [Fact]
    public void LastOfTwoWins()
    {
        int format;
        Assert.Equal("2", Read("A=1\nA=2", out format)["a"]);
        // and Set changes that one, so the change survives the next read
        var lines = ModIni.Set(new[] { "@version=1", "A=1", "A=2" }, "a", "3");
        Assert.Equal(new[] { "@version=1", "A=1", "a=3" }, lines.ToArray());
        Assert.Equal("3", Read(string.Join("\n", lines), out format)["A"]);
    }

    [Fact]
    public void WrittenFilesStartWithTheFormat()
    {
        Assert.StartsWith("@version=1\n; My mod\n", ModIni.WithFormat("; My mod\r\nA=1\r\n"));
        Assert.Equal("@version=1\nA=1", ModIni.WithFormat("@version=1\nA=1"));
        Assert.Equal(new[] { "@version=1", "; c", "A = 1", "B=2" }, ModIni.Set(new[] { "; c", "A = 1" }, "B", "2").ToArray());
        Assert.Equal(new[] { "@version=1", "A=5" }, ModIni.Set(new[] { "@version=1", "A = 1" }, "A", "5").ToArray());
        Assert.Equal(new[] { "@version=1", "; A=1", "A=5" }, ModIni.Set(new[] { "@version=1", "; A=1" }, "A", "5").ToArray());
    }

    [Theory]
    [InlineData("Strength")]
    [InlineData("key.toggle")]
    [InlineData("Panel@1920x1080")]
    public void Keys(string key) { Assert.Null(ModIni.KeyProblem(key)); }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" A")]
    [InlineData("a=b")]
    [InlineData("a\nb")]
    [InlineData(";a")]
    [InlineData("#a")]
    [InlineData("[a]")]
    [InlineData("@version")]
    public void KeysRefused(string key) { Assert.NotNull(ModIni.KeyProblem(key)); }

    [Fact]
    public void Values()
    {
        Assert.Null(ModIni.ValueProblem("a = b; c"));
        Assert.Null(ModIni.ValueProblem(null));
        Assert.NotNull(ModIni.ValueProblem("a\nB=1"));
        Assert.NotNull(ModIni.ValueProblem("a\r"));
    }

    [Theory]
    [InlineData("-20", -20)]
    [InlineData(" 50% ", 50)]
    [InlineData("900", 500)]
    [InlineData("-900", -500)]
    [InlineData("7O", 1)]
    [InlineData("−20", 1)]      // the minus sign some cultures use: not read as -20 on one PC and 1 on another
    [InlineData(null, 1)]
    public void Ints(string text, int expected) { Assert.Equal(expected, ModIni.ParseInt(text, 1, -500, 500)); }
}
