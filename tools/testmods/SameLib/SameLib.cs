// A library two test mods ship in different builds (tools/smoketest/contexts.sh): built twice by build.sh, as
// SameLib 1.0.0.0 (LibUserA's) and SameLib 2.0.0.0 (LibUserB's), each answering its own version. Both must load, each
// mod running its own copy.
using System.Reflection;
#if V2
[assembly: AssemblyVersion("2.0.0.0")]
#else
[assembly: AssemblyVersion("1.0.0.0")]
#endif
namespace SameLib
{
    public static class Lib
    {
#if V2
        public static string Answer() { return "two"; }
#else
        public static string Answer() { return "one"; }
#endif
        // Per copy: two mods sharing one copy would count each other's calls.
        public static int Calls;
    }
}
