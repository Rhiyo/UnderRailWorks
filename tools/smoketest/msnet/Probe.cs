// The probe of tools/smoketest/msnet.sh: which runtime runs a .NET Framework program in the Wine prefix, and whether
// XNA 4.0 is installed. Prints "clr: Microsoft ..." or "clr: Mono ..." and one "xna: ok ..." line per XNA assembly the
// game uses. msnet.sh goes on only with Microsoft's CLR and all three: on Wine Mono its checks would test nothing new.
using System;
using System.Reflection;

static class Probe
{
    static int Main()
    {
        bool mono = Type.GetType("Mono.Runtime") != null;
        Console.WriteLine("clr: " + (mono ? "Mono" : "Microsoft") + " " + Environment.Version + ", mscorlib " + typeof(object).Assembly.Location);
        try
        {
            var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full");
            Console.WriteLine("framework: " + (k == null ? "not installed" : k.GetValue("Version") + " (release " + k.GetValue("Release") + ")"));
        }
        catch (Exception e) { Console.WriteLine("framework: " + e.Message); }
        foreach (var n in new[] { "Microsoft.Xna.Framework", "Microsoft.Xna.Framework.Graphics", "Microsoft.Xna.Framework.Game" })
            try { Console.WriteLine("xna: ok " + Assembly.Load(n + ", Version=4.0.0.0, Culture=neutral, PublicKeyToken=842cf8be1de50553").Location); }
            catch (Exception e) { Console.WriteLine("xna: missing " + n + ": " + e.GetType().Name); }
        return mono ? 1 : 0;
    }
}
