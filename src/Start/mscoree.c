/* UnderRailWorks start for Wine/Proton: a stand-in for mscoree.dll in the game folder (Wine/Proton doesn't read
 * underrail.exe.config, which starts Works on Windows). The stock underrail.exe is a .NET program: Windows/Wine start it
 * through mscoree's _CorExeMain, and Wine takes this mscoree.dll from the game folder by itself (measured Nov 30 2026:
 * GE-Proton 11, Valve's Proton 10.0 and 11.0; no launch option needed). For underrail.exe with UnderRailWorks'
 * launcher in the UnderRailWorks folder next to it (<game>\UnderRailWorks\UnderRailLauncher.exe), it starts the launcher
 * instead (the same command-line arguments, the game folder as working folder), waits for it and exits with its exit
 * code: Steam sees the game running the whole time.
 * Other .NET programs in the game folder get this file too (a save editor, a stock-game mod's launcher, BepInEx's
 * launcher). Handing them to Wine's own mscoree in this process (run_builtin) fails under Wine Mono (it looks for its
 * class library in the wrong place; measured Dec 1 2026 with the Steam helper, which died without answering), so each
 * is started again while this file is renamed aside, as the stock game is (run_aside), outside the job (a launcher that
 * starts the game and exits must not take the game with it). Works still keeps every .NET program of its own out of
 * the game folder: the Steam helper is in the UnderRailWorks folder, where no stand-in is.
 * The stock game instead (no Works): with --vanilla on the command line (a mod manager's "start vanilla"), when the
 * launcher exits with STOCK_GAME (a game version Works can't patch: the launcher told the player), or when
 * there is no launcher (a mod manager left these files in the game folder and the game was started from Steam, or Works
 * was removed but this file wasn't). Wine Mono can't run the game from here (the same reason as above), so
 * underrail.exe is started again while this file is renamed aside (mscoree.dll.stock), so Wine gives that process its
 * own mscoree; it is put back as soon as the game has loaded that (run_stock). No game file is changed.
 * --works-root <folder> on the command line: the launcher in that folder (a mod manager's profile) instead of the game
 * folder's UnderRailWorks; the game folder goes to it as UNDERRAILWORKS_GAME_DIR, and UNDERRAILWORKS_START=mscoree.dll
 * says which start file started it (the launcher logs both).
 * A launcher that can't be started, or whose .NET runtime doesn't load (the apphost's 0x800080xx exit codes): Works'
 * own message (what may be missing, how to play without Works), as Start.cs; the apphost's own dialogs are off.
 * What it did goes to UnderRailWorks.start.log in Works' folder (nowhere when there is none: no file of Works' is left
 * beside the game), started over when it passes 64 KB (it gets lines at every start and is never deleted otherwise).
 * Built with i686-w64-mingw32-gcc (the game is a 32-bit program). */
#include <windows.h>
#include <wchar.h>
#include <psapi.h>

typedef int (WINAPI *CorExeMain)(void);

/* The launcher's exit code for "run the stock game" (StockGame in src/Launcher/Launcher.cs and src/Start/Start.cs). */
#define STOCK_GAME 0x5753

/* Where UnderRailWorks.start.log goes: Works' folder once _CorExeMain knows it (when it exists); none: not written. */
static wchar_t logdir[MAX_PATH];

/* A line in UnderRailWorks.start.log (what the start did, for bug reports). */
static void note(const wchar_t *fmt, const wchar_t *a, DWORD n)
{
    wchar_t path[MAX_PATH + 32], line[2048];
    if (!logdir[0]) return;     /* no Works folder: nothing to report to, and no file of Works' left in the game folder */
    _snwprintf(path, MAX_PATH + 31, L"%ls\\UnderRailWorks.start.log", logdir);
    path[MAX_PATH + 31] = 0;
    _snwprintf(line, 2047, fmt, a ? a : L"", n); line[2047] = 0;
    HANDLE f = CreateFileW(path, GENERIC_WRITE, FILE_SHARE_READ, NULL, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    if (f == INVALID_HANDLE_VALUE) return;
    LARGE_INTEGER size;
    if (GetFileSizeEx(f, &size) && size.QuadPart > 64 * 1024) SetEndOfFile(f);     /* at 0: started over */
    SetFilePointer(f, 0, NULL, FILE_END);
    char buf[4096]; int len = WideCharToMultiByte(CP_UTF8, 0, line, -1, buf, sizeof buf - 2, NULL, NULL);
    if (len > 0) { buf[len - 1] = '\n'; DWORD w; WriteFile(f, buf, len, &w, NULL); }
    CloseHandle(f);
}

static int run_builtin(void)
{
    wchar_t sys[MAX_PATH];
    UINT n = GetSystemDirectoryW(sys, MAX_PATH);
    if (n == 0 || n > MAX_PATH - 16) return 1;
    wcscat(sys, L"\\mscoree.dll");
    HMODULE real = LoadLibraryW(sys);
    CorExeMain main = real ? (CorExeMain)GetProcAddress(real, "_CorExeMain") : NULL;
    if (!main) { MessageBoxW(NULL, L"UnderRailWorks: Wine's mscoree.dll couldn't be loaded.", L"UnderRailWorks", MB_ICONERROR); return 1; }
    return main();
}

/* The job every process this file starts goes into: it ends them all when its last handle closes
 * (JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE), and that handle is this process's (never closed), so when Steam's Stop (or
 * anything else) ends this underrail.exe, the launcher or the stock game it started ends too, with what they started
 * (the Steam helper). As Start.cs's EndsWithThis on Windows. NULL: no job (logged; the game runs as before). */
static HANDLE job;

static HANDLE kill_on_close_job(void)
{
    if (job) return job;
    HANDLE j = CreateJobObjectW(NULL, NULL);
    JOBOBJECT_EXTENDED_LIMIT_INFORMATION info;
    ZeroMemory(&info, sizeof info);
    info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
    if (!j || !SetInformationJobObject(j, JobObjectExtendedLimitInformation, &info, sizeof info))
    {
        note(L"no job object for the processes started%ls (error %lu): Steam's Stop won't end them", L"", GetLastError());
        if (j) CloseHandle(j);
        return NULL;
    }
    return job = j;
}

/* Starts exe with the command line cmd in dir, inside the job when in_job (started suspended, put in the job, then
 * resumed, so nothing it starts escapes it); FALSE: it couldn't be started. */
static BOOL start(const wchar_t *exe, wchar_t *cmd, const wchar_t *dir, PROCESS_INFORMATION *pi, BOOL in_job)
{
    STARTUPINFOW si;
    ZeroMemory(&si, sizeof si); si.cb = sizeof si; ZeroMemory(pi, sizeof *pi);
    if (!CreateProcessW(exe, cmd, NULL, NULL, FALSE, CREATE_SUSPENDED, NULL, dir, &si, pi)) return FALSE;
    HANDLE j = in_job ? kill_on_close_job() : NULL;
    if (j && !AssignProcessToJobObject(j, pi->hProcess))
        note(L"couldn't put the started process in the job%ls (error %lu): Steam's Stop won't end it", L"", GetLastError());
    ResumeThread(pi->hThread);
    return TRUE;
}

/* Waits for the process to end and returns its exit code (the caller exits with it: Steam sees the game running the
 * whole time). */
static int wait_for(PROCESS_INFORMATION *pi)
{
    WaitForSingleObject(pi->hProcess, INFINITE);
    DWORD code = 1;
    GetExitCodeProcess(pi->hProcess, &code);
    CloseHandle(pi->hThread); CloseHandle(pi->hProcess);
    return (int)code;
}

/* The process has a module named mscoree.dll loaded (Wine's, as this file is out of the way while it starts). */
static BOOL has_mscoree(HANDLE process)
{
    HMODULE mods[512]; DWORD bytes = 0;
    if (!K32EnumProcessModules(process, mods, sizeof mods, &bytes)) return FALSE;
    for (DWORD i = 0; i < bytes / sizeof(HMODULE) && i < 512; i++)
    {
        wchar_t name[MAX_PATH];
        if (K32GetModuleBaseNameW(process, mods[i], name, MAX_PATH) && _wcsicmp(name, L"mscoree.dll") == 0) return TRUE;
    }
    return FALSE;
}

static HINSTANCE self;     /* this DLL (DllMain) */

/* A program started again while this file is moved aside (renamed mscoree.dll.stock), so Wine gives that process its
 * own mscoree; put back as soon as the program has loaded it (or after 60 s, or when it ended), so the game folder is as
 * it was. (Wine reads WINEDLLOVERRIDES for a new process from the environment it was started with, not from the
 * Windows environment passed to it: an override set here doesn't reach the program, measured.) The same command line
 * and folder; this process waits and exits with its exit code.
 * The stock game (stock: TRUE): underrail.exe without Works, in the job (Steam's Stop ends it). UNDERRAILWORKS_STOCK
 * marks that process: should this file be loaded there anyway, it says so instead of starting the game again and
 * again. Another .NET program in the folder (stock: FALSE): outside the job (a launcher that starts the game and exits
 * must not take the game with it); UNDERRAILWORKS_ASIDE=<its path> marks it the same way, so an underrail.exe it
 * starts in turn still starts Works. */
static int run_aside(const wchar_t *exe, const wchar_t *dir, const wchar_t *why, BOOL stock)
{
    static const wchar_t failStock[] = L"UnderRailWorks: the game couldn't be started without Works.\n\nTo play without Works, move mscoree.dll, underrail.exe.config and UnderRailWorks.Start.dll out of the game folder.";
    wchar_t failOther[MAX_PATH + 512];
    _snwprintf(failOther, MAX_PATH + 511, L"UnderRailWorks: %ls couldn't be started beside UnderRailWorks' mscoree.dll.\n\nDetails: UnderRailWorks.start.log. To run it, move mscoree.dll out of its folder for a moment (put it back to play with Works).", exe);
    failOther[MAX_PATH + 511] = 0;
    const wchar_t *fail = stock ? failStock : failOther;
    wchar_t marked[MAX_PATH];
    DWORD m = GetEnvironmentVariableW(stock ? L"UNDERRAILWORKS_STOCK" : L"UNDERRAILWORKS_ASIDE", marked, MAX_PATH);
    if (m > 0 && (stock || (m < MAX_PATH && _wcsicmp(marked, exe) == 0)))
    {
        note(L"%ls couldn't be started: Wine loaded this mscoree.dll again", exe, 0);
        MessageBoxW(NULL, fail, L"UnderRailWorks", MB_ICONERROR);
        return 1;
    }
    note(stock ? L"starting the stock game (%ls)" : L"starting %ls with Wine's own mscoree (another .NET program beside the game)", why, 0);
    wchar_t me[MAX_PATH], aside[MAX_PATH + 8];
    if (!GetModuleFileNameW(self, me, MAX_PATH)) return 1;
    _snwprintf(aside, MAX_PATH + 8, L"%ls.stock", me); aside[MAX_PATH + 7] = 0;
    if (!MoveFileExW(me, aside, MOVEFILE_REPLACE_EXISTING))
    {
        DWORD err = GetLastError();
        note(L"couldn't move %ls aside (error %lu)", me, err);
        MessageBoxW(NULL, fail, L"UnderRailWorks", MB_ICONERROR);
        return 1;
    }
    SetEnvironmentVariableW(stock ? L"UNDERRAILWORKS_STOCK" : L"UNDERRAILWORKS_ASIDE", stock ? L"1" : exe);
    const wchar_t *line = GetCommandLineW();
    wchar_t *cmd = (wchar_t *)HeapAlloc(GetProcessHeap(), 0, (wcslen(line) + 1) * sizeof(wchar_t));
    PROCESS_INFORMATION pi;
    BOOL started = cmd && (wcscpy(cmd, line), start(exe, cmd, dir, &pi, stock));
    DWORD err = GetLastError();
    if (started)
        for (int i = 0; i < 600 && !has_mscoree(pi.hProcess); i++)
            if (WaitForSingleObject(pi.hProcess, 100) == WAIT_OBJECT_0) break;
    if (!MoveFileExW(aside, me, MOVEFILE_REPLACE_EXISTING)) note(L"couldn't put %ls back", me, 0);
    if (!started)
    {
        note(L"%ls couldn't be started (error %lu)", exe, err);
        MessageBoxW(NULL, fail, L"UnderRailWorks", MB_ICONERROR);
        return 1;
    }
    int code = wait_for(&pi);
    ExitProcess((UINT)code);
    return code;
}
static int run_stock(const wchar_t *exe, const wchar_t *dir, const wchar_t *why) { return run_aside(exe, dir, why, TRUE); }

/* --vanilla on the command line (as its own argument): the stock game, as a mod manager's "start vanilla" asks. */
static int vanilla(const wchar_t *args)
{
    for (const wchar_t *p = wcsstr(args, L"--vanilla"); p; p = wcsstr(p + 1, L"--vanilla"))
    {
        int starts = p == args || p[-1] == L' ' || p[-1] == L'\t' || p[-1] == L'"';
        wchar_t after = p[9];
        if (starts && (after == 0 || after == L' ' || after == L'\t' || after == L'"')) return 1;
    }
    return 0;
}

/* The command line after the program's own name (quoted or not). */
static const wchar_t *args_after_program(const wchar_t *cmd)
{
    if (*cmd == L'"') { cmd++; while (*cmd && *cmd != L'"') cmd++; if (*cmd) cmd++; }
    else while (*cmd && *cmd != L' ' && *cmd != L'\t') cmd++;
    while (*cmd == L' ' || *cmd == L'\t') cmd++;
    return cmd;
}

/* --works-root <folder> (or --works-root=<folder>, quoted or not) on the command line: Works kept elsewhere (a mod
 * manager's profile). Copies the folder into out; returns 0 when there is none. */
static int works_root(const wchar_t *cmd, wchar_t *out, size_t size)
{
    const wchar_t *p = wcsstr(cmd, L"--works-root");
    if (!p) return 0;
    p += 12;
    if (*p == L'=') p++; else while (*p == L' ' || *p == L'\t') p++;
    size_t n = 0;
    if (*p == L'"') { p++; while (*p && *p != L'"' && n + 1 < size) out[n++] = *p++; }
    else while (*p && *p != L' ' && *p != L'\t' && n + 1 < size) out[n++] = *p++;
    out[n] = 0;
    while (n > 0 && (out[n - 1] == L'\\' || out[n - 1] == L'/')) out[--n] = 0;
    /* A Linux path (r2modman under Proton passes those): Wine's Z: drive. */
    if (out[0] == L'/' && n + 3 < size) { memmove(out + 2, out, (n + 1) * sizeof(wchar_t)); out[0] = L'Z'; out[1] = L':'; for (wchar_t *c = out; *c; c++) if (*c == L'/') *c = L'\\'; }
    return n > 0;
}

__declspec(dllexport) int WINAPI _CorExeMain(void)
{
    wchar_t exe[MAX_PATH], dir[MAX_PATH], launcher[MAX_PATH];
    if (!GetModuleFileNameW(NULL, exe, MAX_PATH)) return run_builtin();
    wcscpy(dir, exe);
    wchar_t *slash = wcsrchr(dir, L'\\');
    if (!slash) return run_builtin();
    const wchar_t *name = slash + 1;
    if (_wcsicmp(name, L"underrail.exe") != 0)
    {
        /* Another .NET program: started again with Wine's own mscoree (run_aside), its folder as this file's. Logged
         * beside it only when Works' folder is there (the game folder's UnderRailWorks). */
        wchar_t here[MAX_PATH], works[MAX_PATH + 16];
        if (GetModuleFileNameW(self, here, MAX_PATH)) { wchar_t *s2 = wcsrchr(here, L'\\'); if (s2) *s2 = 0; }
        else here[0] = 0;
        _snwprintf(works, MAX_PATH + 15, L"%ls\\UnderRailWorks", here); works[MAX_PATH + 15] = 0;
        DWORD wa = GetFileAttributesW(works);
        if (here[0] && wa != INVALID_FILE_ATTRIBUTES && (wa & FILE_ATTRIBUTE_DIRECTORY) && wcslen(works) < MAX_PATH) wcscpy(logdir, works);
        *slash = 0;
        return run_aside(exe, dir, name, FALSE);
    }
    *slash = 0;
    const wchar_t *rest = args_after_program(GetCommandLineW());
    /* Works' folder: --works-root's, else the game folder's UnderRailWorks (its start log goes there). */
    wchar_t root[MAX_PATH];
    if (!works_root(GetCommandLineW(), root, MAX_PATH)) { _snwprintf(root, MAX_PATH, L"%ls\\UnderRailWorks", dir); root[MAX_PATH - 1] = 0; }
    DWORD attributes = GetFileAttributesW(root);
    if (attributes != INVALID_FILE_ATTRIBUTES && (attributes & FILE_ATTRIBUTE_DIRECTORY)) wcscpy(logdir, root);
    if (vanilla(rest)) return run_stock(exe, dir, L"--vanilla");
    _snwprintf(launcher, MAX_PATH, L"%ls\\UnderRailLauncher.exe", root); launcher[MAX_PATH - 1] = 0;
    if (GetFileAttributesW(launcher) == INVALID_FILE_ATTRIBUTES)
    {
        note(L"no UnderRailLauncher.exe in %ls (Works not here: a mod manager's files, or Works removed but this mscoree.dll wasn't)", root, 0);
        return run_stock(exe, dir, L"no launcher");
    }

    size_t len = wcslen(launcher) + wcslen(rest) + 4;
    wchar_t *cmd = (wchar_t *)HeapAlloc(GetProcessHeap(), 0, len * sizeof(wchar_t));
    if (!cmd) return run_builtin();
    _snwprintf(cmd, len, L"\"%ls\" %ls", launcher, rest);

    SetEnvironmentVariableW(L"UNDERRAILWORKS_GAME_DIR", dir);     /* the launcher (in root) runs the game from here */
    SetEnvironmentVariableW(L"UNDERRAILWORKS_START", L"mscoree.dll");     /* which start file started it (the launcher logs it) */
    /* The apphost's own error dialogs off ("You must install .NET...", which can't help: the runtime is Works' own, in
     * UnderRailWorks\dotnet): its failure codes get Works' message below. */
    SetEnvironmentVariableW(L"DOTNET_DISABLE_GUI_ERRORS", L"1");
    PROCESS_INFORMATION pi;
    if (!start(launcher, cmd, dir, &pi, TRUE))
    {
        DWORD err = GetLastError();
        note(L"%ls couldn't be started (error %lu)", launcher, err);
        wchar_t text[1024];
        _snwprintf(text, 1023, L"UnderRailWorks: its launcher (UnderRailWorks\\UnderRailLauncher.exe) couldn't be started (error %lu).\n\n"
            L"If an antivirus quarantined it, restore it (or extract Works again). Details: UnderRailWorks.start.log in the UnderRailWorks folder.\n\n"
            L"To play without Works, move mscoree.dll, underrail.exe.config and UnderRailWorks.Start.dll out of the game folder.", err);
        text[1023] = 0;
        MessageBoxW(NULL, text, L"UnderRailWorks", MB_ICONERROR);
        return 1;
    }
    int code = wait_for(&pi);
    /* The apphost / hostfxr couldn't run the launcher (0x80008081 to 0x800080FF: its runtime in UnderRailWorks\dotnet
     * missing, incomplete or blocked, a damaged UnderRailLauncher file): said, not passed on as a silent exit code. */
    if (((DWORD)code & 0xFFFFFF00u) == 0x80008000u)
    {
        note(L"the launcher's .NET runtime didn't start%ls: exit code 0x%08lX", L"", (DWORD)code);
        wchar_t text[1024];
        _snwprintf(text, 1023, L"UnderRailWorks couldn't start: the .NET runtime it brings (UnderRailWorks\\dotnet) didn't load (code 0x%08lX).\n\n"
            L"A file in the UnderRailWorks folder is missing or damaged: extract Works into the game folder again. Details: UnderRailWorks.start.log in the UnderRailWorks folder.\n\n"
            L"To play without Works, move mscoree.dll, underrail.exe.config and UnderRailWorks.Start.dll out of the game folder.", (DWORD)code);
        text[1023] = 0;
        MessageBoxW(NULL, text, L"UnderRailWorks", MB_ICONERROR);
        ExitProcess((UINT)code);
    }
    /* The launcher's "run the stock game" (StockGame in src/Launcher/Launcher.cs: a game version Works can't patch, the
     * player told): the stock game, as for --vanilla. */
    if (code == STOCK_GAME) return run_stock(exe, dir, L"a game version Works can't patch");
    ExitProcess((UINT)code);
    return code;
}

BOOL WINAPI DllMain(HINSTANCE h, DWORD reason, LPVOID reserved) { (void)reserved; if (reason == DLL_PROCESS_ATTACH) self = h; return TRUE; }
