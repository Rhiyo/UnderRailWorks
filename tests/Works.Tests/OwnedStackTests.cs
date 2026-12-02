// OwnedStack (src/Runtime/OwnedStack.cs): two mods using the same name.
using System.Collections.Generic;
using UnderRailWorks.Internal;
using Xunit;

public class OwnedStackTests
{
    static readonly Dictionary<string, int> Order = new Dictionary<string, int> { { "A", 0 }, { "B", 1 }, { "C", 2 } };
    readonly List<string> logged = new List<string>();
    OwnedStack<string> Make() { return new OwnedStack<string>("texture", m => Order[m], logged.Add); }

    [Fact]
    public void LaterInLoadOrderWinsWhateverTheOrderSet()
    {
        var s = Make();
        Assert.True(s.Set("B", "gui/x", "b"));
        Assert.False(s.Set("A", "gui/x", "a"));     // A set it later, but B is lower in the load order
        string v; Assert.True(s.TryGet("GUI/X", out v)); Assert.Equal("b", v);
        Assert.Equal("B", s.OwnerOf("gui/x"));
    }

    [Fact]
    public void AClashIsLoggedWithBothModsAndTheWinner()
    {
        var s = Make();
        s.Set("A", "k", "a");
        Assert.Empty(logged);
        s.Set("C", "k", "c");
        Assert.Single(logged);
        Assert.Contains("A and C", logged[0]);
        Assert.Contains("C's is used", logged[0]);
    }

    [Fact]
    public void TheLoserComesBackWhenTheWinnerGoes()
    {
        var s = Make();
        s.Set("A", "k", "a"); s.Set("C", "k", "c"); s.Set("A", "other", "x");
        var changed = s.Forget("C");
        Assert.Single(changed);
        Assert.Equal("k", changed[0].Key); Assert.True(changed[0].HasValue); Assert.Equal("a", changed[0].Value); Assert.Equal("A", changed[0].Owner);
        string v; s.TryGet("k", out v); Assert.Equal("a", v);
    }

    [Fact]
    public void ForgettingTheLoserChangesNothingInEffect()
    {
        var s = Make();
        s.Set("A", "k", "a"); s.Set("C", "k", "c");
        Assert.Empty(s.Forget("A"));
        string v; s.TryGet("k", out v); Assert.Equal("c", v);
    }

    [Fact]
    public void TheLastOneGoingLeavesNothing()
    {
        var s = Make();
        s.Set("A", "k", "a");
        var changed = s.Forget("A");
        Assert.Single(changed); Assert.False(changed[0].HasValue);
        Assert.False(s.Contains("k"));
    }

    [Fact]
    public void TheSameModSettingAgainReplacesItsOwn()
    {
        var s = Make();
        s.Set("A", "k", "1"); s.Set("A", "k", "2");
        Assert.Empty(logged);
        string v; s.TryGet("k", out v); Assert.Equal("2", v);
    }
}
