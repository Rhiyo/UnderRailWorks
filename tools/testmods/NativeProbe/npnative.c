/* Test only (tools/smoketest/loader.sh): a native 64-bit Windows DLL a mod ships next to its own DLL (built by build.sh
   with MinGW). NativeProbe calls it through DllImport. */
__declspec(dllexport) int np_answer(void) { return 42; }
