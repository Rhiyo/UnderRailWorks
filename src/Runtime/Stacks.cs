// UnderRailWorks: OwnedStack (OwnedStack.cs) with Works' load order and log.
using System;
using System.Collections.Generic;

namespace UnderRailWorks.Internal
{
    static class Stacks
    {
        internal static OwnedStack<T> Make<T>(string what, IEqualityComparer<string> keys = null) { return new OwnedStack<T>(what, Rank, line => Log.Write(line), keys); }
        // Works' own entries first, then mods in load order; a mod being loaded now (not placed yet) after the others.
        internal static int Rank(string mod)
        {
            if (string.IsNullOrEmpty(mod) || mod == "UnderRailWorks") return int.MinValue;
            var m = ModLoader.Find(mod);
            return m == null || m.LoadIndex < 0 ? int.MaxValue : m.LoadIndex;
        }
    }
}
