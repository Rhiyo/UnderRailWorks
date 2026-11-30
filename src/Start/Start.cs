// UnderRailWorks start for Windows (.NET Framework): underrail.exe.config names this class as the program's app-domain
// manager, so .NET Framework runs it before the game's own code. When UnderRailWorks' launcher is next to the game, it
// starts the launcher (the same arguments, the game folder as working folder), waits for it and exits with its exit
// code: Steam sees the game running the whole time. No launcher, or --vanilla on the command line (a mod manager's
// "start vanilla"): the game runs as it is. No game file is changed.
// (Under Wine/Proton the config isn't read: mscoree.c does the same there.)
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

public sealed class UnderRailWorksStart : AppDomainManager
{
    public override void InitializeNewDomain(AppDomainSetup appDomainInfo)
    {
        try
        {
            var dir = AppDomain.CurrentDomain.BaseDirectory;
            // --works-root <folder>: Works kept elsewhere (a mod manager's profile); its launcher runs the game from here.
            var all = Environment.GetCommandLineArgs();
            var root = dir;
            for (int i = 1; i < all.Length; i++)
            {
                if (all[i] == "--vanilla") return;
                if (all[i] == "--works-root" && i + 1 < all.Length) root = all[i + 1];
                else if (all[i].StartsWith("--works-root=")) root = all[i].Substring("--works-root=".Length);
            }
            var launcher = Path.Combine(root, "UnderRailLauncher.exe");
            Environment.SetEnvironmentVariable("UNDERRAILWORKS_GAME_DIR", dir);
            var exe = Path.GetFileName(Environment.GetCommandLineArgs()[0]);
            if (!File.Exists(launcher) || !exe.Equals("underrail.exe", StringComparison.OrdinalIgnoreCase)) return;
            var args = string.Join(" ", Environment.GetCommandLineArgs().Skip(1).Select(Quote).ToArray());
            var p = Process.Start(new ProcessStartInfo(launcher, args) { UseShellExecute = false, WorkingDirectory = dir });
            p.WaitForExit();
            Environment.Exit(p.ExitCode);
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UnderRailWorks.start.log"), ex.ToString()); } catch { }
        }
    }
    static string Quote(string a) { return a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0 ? a : "\"" + a.Replace("\"", "\\\"") + "\""; }
}
