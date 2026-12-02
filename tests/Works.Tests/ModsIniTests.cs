// ModsIni (src/Runtime/ModsIni.cs): forgetting mods whose folder is gone, and keeping places for mods switched off.
using System;
using System.Collections.Generic;
using System.Linq;
using UnderRailWorks.Internal;
using Xunit;

public class ModsIniTests
{
    static HashSet<string> Set(params string[] ids) { return new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase); }

    [Fact]
    public void AbsentDropped_PresentOffKept_OrderOfTheRestUnchanged()
    {
        var lines = new[] { "; UnderRailWorks: which mods load.", "A=1", "B=0", "Gone=0", "@profile=Mine", "; @order: the order.", "@order=A,Gone,B,C", "Gone2=1" };
        List<string> gone;
        var r = ModsIni.Forget(lines, Set("a", "B", "C"), out gone);     // B is present but off; ids compare ignoring case
        Assert.Equal(new[] { "Gone", "Gone2" }, gone.ToArray());
        Assert.Equal(new[] { "; UnderRailWorks: which mods load.", "A=1", "B=0", "@profile=Mine", "; @order: the order.", "@order=A,B,C" }, r.ToArray());
    }

    [Fact]
    public void NothingAbsent_FileUnchanged()
    {
        var lines = new[] { "A=1", "@order=A,B", "B=0" };
        List<string> gone;
        Assert.Equal(lines, ModsIni.Forget(lines, Set("A", "B"), out gone).ToArray());
        Assert.Empty(gone);
    }

    [Fact]
    public void OrderEmptied_LineAndItsCommentGo()
    {
        List<string> gone;
        var r = ModsIni.Forget(new[] { "X=1", "; @order: the load order.", "@order=X,Y" }, Set(), out gone);
        Assert.Empty(r);
        Assert.Equal(new[] { "X", "Y" }, gone.OrderBy(x => x).ToArray());
    }

    [Fact]
    public void KeepPlaces_ASwitchedOffModKeepsItsPlace()
    {
        // The Mods screen sends the loaded mods only; B (off) follows A as before.
        Assert.Equal(new[] { "A", "B", "C" }, ModsIni.KeepPlaces(new[] { "A", "C" }, new[] { "A", "B", "C" }).ToArray());
        // First in the old order: goes first.
        Assert.Equal(new[] { "B", "C", "A" }, ModsIni.KeepPlaces(new[] { "C", "A" }, new[] { "B", "A", "C" }).ToArray());
        // Follows a mod that is itself kept: after it.
        Assert.Equal(new[] { "A", "B", "C", "D" }, ModsIni.KeepPlaces(new[] { "A", "D" }, new[] { "A", "B", "C", "D" }).ToArray());
        // Ignoring case; a null new order stays null (back to the mods' own); no old order: as given.
        Assert.Equal(new[] { "a", "B" }, ModsIni.KeepPlaces(new[] { "a" }, new[] { "A", "B" }).ToArray());
        Assert.Null(ModsIni.KeepPlaces(null, new[] { "A" }));
        Assert.Equal(new[] { "X" }, ModsIni.KeepPlaces(new[] { "X" }, null).ToArray());
    }
}
