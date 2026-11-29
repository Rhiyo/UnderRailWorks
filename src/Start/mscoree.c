/* UnderRailWorks start for Wine/Proton: a stand-in for mscoree.dll in the game folder, used for underrail.exe only (a
 * per-program Wine setting: HKCU\Software\Wine\AppDefaults\underrail.exe\DllOverrides "mscoree"="native,builtin").
 * The stock underrail.exe is a .NET program: Windows/Wine start it through mscoree's _CorExeMain. Here, when the
 * program is underrail.exe and UnderRailWorks' launcher is next to it, it starts the launcher instead (the same
 * command-line arguments, the game folder as working folder), waits for it and exits with its exit code: Steam sees
 * the game running the whole time. Anything else, or no launcher: Wine's own mscoree. No game file is changed.
 * --works-root <folder> on the command line: the launcher in that folder (a mod manager's profile) instead of the game
 * folder's; the game folder goes to it as UNDERRAILWORKS_GAME_DIR.
 * Built with i686-w64-mingw32-gcc (the game is a 32-bit program). */
#include <windows.h>
#include <wchar.h>

typedef int (WINAPI *CorExeMain)(void);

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
    if (_wcsicmp(name, L"underrail.exe") != 0) return run_builtin();
    *slash = 0;
    wchar_t root[MAX_PATH];
    if (!works_root(GetCommandLineW(), root, MAX_PATH)) wcscpy(root, dir);
    _snwprintf(launcher, MAX_PATH, L"%ls\\UnderRailLauncher.exe", root);
    if (GetFileAttributesW(launcher) == INVALID_FILE_ATTRIBUTES) return run_builtin();

    const wchar_t *rest = args_after_program(GetCommandLineW());
    size_t len = wcslen(launcher) + wcslen(rest) + 4;
    wchar_t *cmd = (wchar_t *)HeapAlloc(GetProcessHeap(), 0, len * sizeof(wchar_t));
    if (!cmd) return run_builtin();
    _snwprintf(cmd, len, L"\"%ls\" %ls", launcher, rest);

    SetEnvironmentVariableW(L"UNDERRAILWORKS_GAME_DIR", dir);     /* the launcher (in root) runs the game from here */
    STARTUPINFOW si; PROCESS_INFORMATION pi;
    ZeroMemory(&si, sizeof si); si.cb = sizeof si; ZeroMemory(&pi, sizeof pi);
    if (!CreateProcessW(launcher, cmd, NULL, NULL, FALSE, 0, NULL, dir, &si, &pi))
    {
        MessageBoxW(NULL, L"UnderRailWorks: its launcher (UnderRailLauncher.exe) couldn't be started.", L"UnderRailWorks", MB_ICONERROR);
        return 1;
    }
    WaitForSingleObject(pi.hProcess, INFINITE);
    DWORD code = 1;
    GetExitCodeProcess(pi.hProcess, &code);
    CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
    ExitProcess(code);
    return (int)code;
}

BOOL WINAPI DllMain(HINSTANCE h, DWORD reason, LPVOID reserved) { (void)h; (void)reason; (void)reserved; return TRUE; }
