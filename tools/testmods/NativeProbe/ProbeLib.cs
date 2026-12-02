// NativeProbe's library (test): a public type built on one in MissingBase.dll, which the mod doesn't ship, as a library
// with an optional dependency: GetExportedTypes fails on it.
public class ProbeDerived : MissingBase.Base { }
