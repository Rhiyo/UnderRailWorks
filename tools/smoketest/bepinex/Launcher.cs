// tools/smoketest/bepinex.sh: a minimal launcher mod, built like the stock game's (an exe that loads underrail, patches
// it and starts it through Assembly.EntryPoint). Works runs its Main inside the game and answers the start.
using System;
using System.IO;
using System.Reflection;

namespace WtLauncher
{
    static class Program
    {
        static void Main(string[] args)
        {
            var game = Assembly.Load("underrail");
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wtlauncher.txt"), "ran " + (game.GetType("tb") != null) + " " + typeof(tb).Name);
            game.EntryPoint.Invoke(null, new object[] { args });
        }
    }
}
