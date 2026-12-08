// UnderRailWorks start for Windows (.NET Framework): underrail.exe.config names this class as the program's app-domain
// manager, so .NET Framework runs it before the game's own code. When UnderRailWorks' launcher is in the UnderRailWorks
// folder next to the game (<game>\UnderRailWorks\UnderRailLauncher.exe), it starts the launcher (the same arguments, the game folder as working folder), waits for it and exits with its exit
// code: Steam sees the game running the whole time. No launcher, or --vanilla on the command line (a mod manager's
// "start vanilla"), or the launcher exiting with StockGame (a game version Works can't patch): the game runs as it is.
// A launcher that is there but can't be started, or whose .NET runtime doesn't load (the apphost's 0x800080xx exit
// codes): Works' own message box and no game (as mscoree.c), never a silent stock game or .NET's "install .NET" dialog.
// Only the program's first app domain does any of this: one the game makes later is left alone.
// No game file is changed.
// (Under Wine/Proton the config isn't read: mscoree.c does the same there.)
using System;
using System.Diagnostics;
using System.IO;
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

public sealed class UnderRailWorksStart : AppDomainManager
{
    public override void InitializeNewDomain(AppDomainSetup appDomainInfo)
    {
        // .NET Framework runs this for every app domain the process makes: only the first is the game starting. (A later
        // one, in a stock game that runs on in this process, would start the launcher a second time.)
        if (!AppDomain.CurrentDomain.IsDefaultAppDomain()) return;
        bool starting = false;     // the launcher is there and this is the game: a failure from here on is the player's to see
        try
        {
            var dir = AppDomain.CurrentDomain.BaseDirectory;
            // Works' folder: the game folder's UnderRailWorks, or --works-root <folder> (Works kept elsewhere: a mod
            // manager's profile); its launcher runs the game from here.
            var all = Environment.GetCommandLineArgs();
            var root = Path.Combine(dir, "UnderRailWorks");
            for (int i = 1; i < all.Length; i++)
            {
                if (all[i] == "--vanilla") return;
                if (all[i] == "--works-root" && i + 1 < all.Length) root = all[i + 1];
                else if (all[i].StartsWith("--works-root=")) root = all[i].Substring("--works-root=".Length);
            }
            var launcher = Path.Combine(root, "UnderRailLauncher.exe");
            worksRoot = root;
            Environment.SetEnvironmentVariable("UNDERRAILWORKS_GAME_DIR", dir);
            // The program's file, not the command line's first word (which is whatever the caller typed: "underrail"
            // without .exe, a short 8.3 name, another path to it).
            var exe = Path.GetFileName(Process.GetCurrentProcess().MainModule.FileName);
            if (!File.Exists(launcher) || !exe.Equals("underrail.exe", StringComparison.OrdinalIgnoreCase)) return;
            // Which start file started the launcher (it logs it: UNDERRAILWORKS_START in src/Launcher/Launcher.cs).
            Environment.SetEnvironmentVariable("UNDERRAILWORKS_START", "UnderRailWorks.Start.dll");
            starting = true;
            // The apphost's own error dialogs off ("You must install .NET...", which can't help: the runtime is Works'
            // own, in UnderRailWorks\dotnet): its failure codes get Works' message below.
            Environment.SetEnvironmentVariable("DOTNET_DISABLE_GUI_ERRORS", "1");
            // The command line after the program's name exactly as it came (as mscoree.c passes it): split and quoted
            // again, an argument ending in a backslash ("C:\My Mods\") would swallow its closing quote.
            var p = Process.Start(new ProcessStartInfo(launcher, ArgsAfterProgram(Environment.CommandLine)) { UseShellExecute = false, WorkingDirectory = dir });
            EndsWithThis(p);
            p.WaitForExit();
            // The apphost / hostfxr couldn't run the launcher (0x800080xx: its runtime in UnderRailWorks\dotnet missing,
            // incomplete or blocked, a damaged UnderRailLauncher file): said, not passed on as a silent exit code.
            if (HostFailure(p.ExitCode))
            {
                string log = Note("the launcher's .NET runtime didn't start: exit code 0x" + p.ExitCode.ToString("X8"));
                Say("UnderRailWorks couldn't start: the .NET runtime it brings (UnderRailWorks\\dotnet) didn't load (code 0x" + p.ExitCode.ToString("X8")
                    + ").\n\nA file in the UnderRailWorks folder is missing, damaged or was quarantined by an antivirus: extract Works into the game folder again (and restore or allow anything the antivirus removed). Details: " + log);
                Environment.Exit(p.ExitCode);
            }
            // The launcher's "run the stock game" (StockGame in src/Launcher/Launcher.cs: a game version Works can't
            // patch, the player told): return, and .NET Framework runs the game's own Main in this process, unmodded.
            if (p.ExitCode == StockGame) return;
            Environment.Exit(p.ExitCode);
        }
        catch (Exception ex)
        {
            string log = Note(ex.ToString());
            // The launcher couldn't be started (blocked or quarantined by an antivirus, a damaged install...): said, as
            // mscoree.c does, and no game, rather than the stock game starting silently with the player wondering where
            // Works went.
            if (starting)
            {
                Say("UnderRailWorks: its launcher (UnderRailWorks\\UnderRailLauncher.exe) couldn't be started: " + ex.Message
                    + "\n\nIf an antivirus quarantined it, restore it (or extract Works again). Details: " + log);
                Environment.Exit(1);
            }
        }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
    // Works' error message, always ending with how to play without Works.
    static void Say(string text)
    {
        try
        {
            MessageBoxW(IntPtr.Zero, text + "\n\nTo play without Works, move underrail.exe.config out of the game folder (with UnderRailWorks.Start.dll and mscoree.dll).",
                "UnderRailWorks", 0x10 /* MB_ICONERROR */);
        }
        catch { }
    }
    // A line in UnderRailWorks.start.log in Works' folder (as mscoree.c): none when there is no such folder (no file of
    // Works' is left beside the game), started over past 64 KB. Returns the log's path.
    static string worksRoot;     // --works-root's folder, else the game folder's UnderRailWorks
    static string Note(string text)
    {
        string log = "UnderRailWorks.start.log";
        try
        {
            var works = worksRoot ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UnderRailWorks");
            log = Path.Combine(works, "UnderRailWorks.start.log");
            if (!Directory.Exists(works)) return log;
            if (File.Exists(log) && new FileInfo(log).Length > 64 * 1024) File.Delete(log);
            File.AppendAllText(log, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + text + Environment.NewLine);
        }
        catch { }
        return log;
    }
    // The apphost's and hostfxr's own failure codes (0x80008081 to 0x800080FF: no hostfxr or runtime found, a bad
    // runtimeconfig, the apphost not bound to its DLL...). The launcher and the game never exit with these.
    static bool HostFailure(int code) { return ((uint)code & 0xFFFFFF00u) == 0x80008000u; }
    // The command line after the program's own name (quoted or not), as it is: mscoree.c's args_after_program.
    static string ArgsAfterProgram(string line)
    {
        int i = 0;
        if (line.Length > 0 && line[0] == '"') { i = 1; while (i < line.Length && line[i] != '"') i++; if (i < line.Length) i++; }
        else while (i < line.Length && line[i] != ' ' && line[i] != '\t') i++;
        while (i < line.Length && (line[i] == ' ' || line[i] == '\t')) i++;
        return line.Substring(i);
    }

    // The launcher goes into a job object that ends its processes when its last handle closes
    // (JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE): the handle is this process's, so when Steam's Stop (or anything else) ends
    // this underrail.exe, the launcher and the game in it end too, instead of running on with Steam thinking the game
    // stopped. Processes the launcher starts (the Steam helper) are in the job too. As in mscoree.c's start(). A
    // failure (an old Windows refusing a nested job) is logged and the game runs as before.
    static IntPtr job;     // never closed: it closes when this process ends, which is the point
    static void EndsWithThis(Process p)
    {
        try
        {
            job = CreateJobObjectW(IntPtr.Zero, null);
            var info = new JobLimits { LimitFlags = 0x2000 /* JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE */ };
            int size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(JobLimits));
            if (job == IntPtr.Zero || !SetInformationJobObject(job, 9 /* JobObjectExtendedLimitInformation */, ref info, (uint)size) || !AssignProcessToJobObject(job, p.Handle))
                throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
        }
        catch (Exception ex)
        {
            try
            {
                var dir = AppDomain.CurrentDomain.BaseDirectory;
                var works = Path.Combine(dir, "UnderRailWorks");
                File.AppendAllText(Path.Combine(Directory.Exists(works) ? works : dir, "UnderRailWorks.start.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + "the launcher isn't tied to this process (Steam's Stop won't end it): " + ex.Message + Environment.NewLine);
            }
            catch { }
        }
    }
    // JOBOBJECT_EXTENDED_LIMIT_INFORMATION (its BASIC_LIMIT_INFORMATION and IO_COUNTERS inline).
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct JobLimits
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
        public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateJobObjectW(IntPtr attributes, string name);
    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JobLimits info, uint length);
    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    const int StockGame = 0x5753;
}
