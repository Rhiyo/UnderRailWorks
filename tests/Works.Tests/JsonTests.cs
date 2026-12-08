// Json (src/Runtime/Json.cs): strict JSON (RFC 8259) plus a leading byte order mark; errors name line and column.
using System;
using System.Collections.Generic;
using UnderRailWorks.Internal;
using Xunit;

public class JsonTests
{
    [Fact]
    public void ReadsJson()
    {
        var o = (Dictionary<string, object>)Json.Parse("{ \"a\": [1, -2.5, 3e2, 0, -0.5E-1], \"b\": \"x\\ny\\u00e9\\/\", \"c\": true, \"d\": null, \"e\": {} }");
        Assert.Equal(new List<object> { 1.0, -2.5, 300.0, 0.0, -0.05 }, (List<object>)o["a"]);
        Assert.Equal("x\ny\u00e9/", o["b"]);
        Assert.Equal(true, o["c"]);
        Assert.Null(o["d"]);
        Assert.Equal("x", ((Dictionary<string, object>)Json.Parse("{\"Id\":\"x\"}"))["id"]);
    }

    [Fact]
    public void ByteOrderMark() { Assert.Equal(1.0, Json.Parse("\uFEFF[1]") is List<object> l ? l[0] : null); }

    [Fact]
    public void WritesWhatItReads()
    {
        var v = new Dictionary<string, object> { { "s", "a\"b\\c\n\t\u0001" }, { "n", 1.1 }, { "l", new List<object> { true, null } } };
        var back = (Dictionary<string, object>)Json.Parse(Json.Write(v));
        Assert.Equal("a\"b\\c\n\t\u0001", back["s"]);
        Assert.Equal(1.1, back["n"]);
    }

    [Theory]
    [InlineData("{\"a\":\"x\ny\"}", "line break")]          // a raw line break inside a string
    [InlineData("\"\\q\"", "isn't a JSON escape")]
    [InlineData("\"\\u12\"", "four hex digits")]
    [InlineData("[+1]", "unexpected '+'")]
    [InlineData("[.5]", "unexpected '.'")]
    [InlineData("[01]", "can't start with 0")]
    [InlineData("[1.]", "decimal point")]
    [InlineData("[1e]", "exponent")]
    [InlineData("[-]", "needs a digit")]
    [InlineData("[1,]", "unexpected ']'")]                   // trailing comma
    [InlineData("{\"a\":1,}", "expected a key")]
    [InlineData("{a:1}", "expected a key")]
    [InlineData("// c\n{}", "unexpected '/'")]               // comments aren't JSON
    [InlineData("{} x", "after the JSON value")]
    [InlineData("[True]", "unexpected 'T'")]
    [InlineData("\u00a0[]", "unexpected")]                   // only JSON's four whitespace characters
    public void RefusesWhatIsntJson(string text, string why)
    {
        var e = Assert.Throws<FormatException>(() => Json.Parse(text));
        Assert.Contains(why, e.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{\"id\": \"X\",")]
    [InlineData("{\"id\"")]
    [InlineData("{\"id\":")]
    [InlineData("[1")]
    [InlineData("\"abc")]
    [InlineData("\"abc\\")]
    [InlineData("tru")]
    public void TruncatedSaysUnexpectedEnd(string text)
    {
        var e = Assert.Throws<FormatException>(() => Json.Parse(text));
        Assert.Contains("unexpected end", e.Message);
        Assert.Contains("line 1, column", e.Message);
    }

    [Fact]
    public void LineAndColumn()
    {
        var e = Assert.Throws<FormatException>(() => Json.Parse("{\n  \"a\": 1,\n  \"b\": x\n}"));
        Assert.EndsWith("at line 3, column 8", e.Message);
    }

    [Fact]
    public void DepthLimited()
    {
        Assert.NotNull(Json.Parse(new string('[', Json.MaxDepth) + new string(']', Json.MaxDepth)));
        var e = Assert.Throws<FormatException>(() => Json.Parse(new string('[', 100000)));
        Assert.Contains("nested deeper", e.Message);
    }
}
