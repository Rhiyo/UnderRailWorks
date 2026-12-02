// Test mod (tools/smoketest/contexts.sh): a mod whose DLL another mod (AlcUser) references directly, as a C# project
// reference does. Reloaded or switched off and on, AlcUser must run against its current code, not the old one.
using UnderRailWorks;

namespace AlcBase
{
    public static class Api
    {
        // Set by each load of this DLL (a reloaded copy has its own).
        public static long LoadedAt;
        public static string Hello() { return "AlcBase " + LoadedAt; }
    }

    public sealed class AlcBaseMod : WorksMod
    {
        public override void Load()
        {
            Api.LoadedAt = System.DateTime.UtcNow.Ticks;
            //   alcbase.hello   what the running AlcBase says (AlcUser's alcuser.check must say the same)
            Commands.Add(this, "alcbase.hello", "alcbase.hello: (tests) what the running AlcBase says", a => Api.Hello());
            //   alcbase.where   the file and line of an exception thrown in its code ("AlcBase.cs:line 30"): its .pdb was
            //                   loaded with it, also from memory after a reload
            Commands.Add(this, "alcbase.where", "alcbase.where: (tests) file and line of an exception in AlcBase's code", a =>
            {
                try { throw new System.InvalidOperationException("where"); }
                catch (System.Exception ex) { var m = System.Text.RegularExpressions.Regex.Match(ex.StackTrace ?? "", @"[^\\/]+\.cs:line \d+"); return m.Success ? m.Value : "no line: " + ex.StackTrace; }
            });
        }
        //   alcbase.failnext   its next PostLoad throws (a flag file in its folder, read by the next load of its code):
        //                      after works.reload AlcBase, AlcUser (which requires it) must stop too
        public override void PostLoad()
        {
            var flag = System.IO.Path.Combine(Info.Folder, "postload-fail.txt");
            if (System.IO.File.Exists(flag)) { System.IO.File.Delete(flag); throw new System.InvalidOperationException("test: PostLoad fails"); }
            Commands.Add(this, "alcbase.failnext", "alcbase.failnext: (tests) its next PostLoad throws", a => { System.IO.File.WriteAllText(flag, "fail"); return "the next PostLoad fails"; });
        }
    }
}
