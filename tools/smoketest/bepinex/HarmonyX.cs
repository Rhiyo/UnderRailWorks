// tools/smoketest/bepinex.sh: a compile-time stand-in for HarmonyX's 0Harmony (only the members the test plugins use,
// with HarmonyX's signatures; never shipped, never run: in the game every 0Harmony reference gets Works' Harmony).
using System;
using System.Reflection;
[assembly: AssemblyVersion("2.10.1.0")]
namespace HarmonyLib
{
    public class Harmony
    {
        public Harmony(string id) { throw new NotImplementedException(); }
        public string Id { get { throw new NotImplementedException(); } }
        public void PatchAll(Type type) { throw new NotImplementedException(); }
        public void UnpatchSelf() { throw new NotImplementedException(); }
        public static Harmony CreateAndPatchAll(Type type, string harmonyInstanceId = null) { throw new NotImplementedException(); }
        public static void UnpatchID(string harmonyID) { throw new NotImplementedException(); }
        public static void UnpatchAll() { throw new NotImplementedException(); }
    }
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class HarmonyPatch : Attribute { public HarmonyPatch(Type declaringType, string methodName) { } }
    [AttributeUsage(AttributeTargets.Method)]
    public class HarmonyPostfix : Attribute { }
}
